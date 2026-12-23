Imports System.IO
Imports System.Text
Imports System.Threading
Imports PDFtoImage.Exceptions

''' <summary>一次轉換的設定</summary>
Public Class ConversionOptions
    Public Const MinDpi As Integer = 100
    Public Const MaxDpi As Integer = 300

    Public Property Files As New List(Of String)
    Public Property OutputRoot As String = ""
    Public Property Dpi As Integer = 150
    ''' <summary>每個 PDF 各建一個子資料夾</summary>
    Public Property SubFolder As Boolean = True
    ''' <summary>輸出 OCR 結果（除錯用）</summary>
    Public Property DumpOcr As Boolean = False
End Class

Public Class ConversionResult
    Public Property Success As Boolean
    ''' <summary>輸出資料夾無法建立時的說明，其餘情況為空字串</summary>
    Public Property OutputError As String = ""
    ''' <summary>使用者中途取消</summary>
    Public Property Canceled As Boolean
    Public Property LogText As String = ""
End Class

''' <summary>收集與排序 PDF 與 Word 檔案</summary>
Public Module InputFiles

    ''' <summary>展開資料夾、只留下 PDF 與 Word 檔，並依年度數字排序（99 會排在 100 前面）</summary>
    Public Function Collect(paths As IEnumerable(Of String)) As List(Of String)
        Dim files As New List(Of String)
        For Each p In paths
            If Directory.Exists(p) Then
                files.AddRange(FromFolder(p))
            ElseIf IsSupported(p) Then
                files.Add(p)
            End If
        Next
        Return files.Distinct().OrderBy(Function(f) SortKey(f), StringComparer.CurrentCulture).ToList()
    End Function

    ' 同一份試題同時有 PDF 和 Word 時只用 PDF，才不會重複輸出
    Private Function FromFolder(folder As String) As IEnumerable(Of String)
        Dim found = Directory.GetFiles(folder).Where(AddressOf IsSupported).ToList()
        Dim pdfNames = found.Where(Function(f) Not WordConverter.IsWordFile(f)).
            Select(Function(f) Path.GetFileNameWithoutExtension(f)).ToHashSet(StringComparer.OrdinalIgnoreCase)
        Return found.Where(Function(f) Not WordConverter.IsWordFile(f) OrElse Not pdfNames.Contains(Path.GetFileNameWithoutExtension(f)))
    End Function

    Private Function IsSupported(filePath As String) As Boolean
        ' ~$ 開頭的是 Word 開啟檔案時的暫存檔，._ 開頭的是 macOS 的附屬檔
        Dim name = Path.GetFileName(filePath)
        If name.StartsWith("~$") OrElse name.StartsWith("._") Then Return False
        Return name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) OrElse WordConverter.IsWordFile(name)
    End Function

    Private Function SortKey(f As String) As String
        Dim prefix = QuestionExtractor.GetPrefix(f)
        Dim n As Integer
        Return If(Integer.TryParse(prefix, n), n.ToString("D5"), prefix)
    End Function

End Module

''' <summary>預覽過的檔案</summary>
Public Class PreviewFile
    Public Sub New(filePath As String, modified As Date, pdf As Byte(), plan As ExamPlan)
        Me.FilePath = filePath
        Me.Modified = modified
        Me.Pdf = pdf
        Me.Plan = plan
    End Sub

    Public ReadOnly Property FilePath As String
    ''' <summary>預覽時檔案的修改時間；檔案變動後要重新辨識</summary>
    Public ReadOnly Property Modified As Date
    Public ReadOnly Property Pdf As Byte()
    Public ReadOnly Property Plan As ExamPlan

    Public Overrides Function ToString() As String
        Return Path.GetFileName(FilePath)
    End Function
End Class

''' <summary>批次轉換多個 PDF 或 Word 檔（視窗與命令列共用）</summary>
Public Class Converter

    Private ReadOnly _logText As New StringBuilder()

    ''' <summary>訊息輸出（可能在背景執行緒呼叫）</summary>
    Public Property Log As Action(Of String)
    ''' <summary>每完成一個檔案呼叫一次，傳入已完成的數量（可能在背景執行緒呼叫）</summary>
    Public Property FileCompleted As Action(Of Integer)

    Private ReadOnly _plans As New Dictionary(Of String, PreviewFile)

    ''' <summary>輸出圖片。預覽時調整過的檔案會套用調整。取消時會在目前這一頁或這一題完成後停止，已輸出的圖片會保留</summary>
    Public Async Function RunAsync(options As ConversionOptions, Optional token As CancellationToken = Nothing) As Task(Of ConversionResult)
        _logText.Clear()
        If options.Files.Count = 0 Then
            AppendLog("沒有可轉換的 PDF 或 Word 檔案。")
            Return New ConversionResult() With {.LogText = _logText.ToString()}
        End If

        ' 先確認輸出資料夾可以建立（路徑錯誤時不要讓程式當掉）
        Dim outRoot = options.OutputRoot
        Try
            outRoot = Path.GetFullPath(outRoot)
            Directory.CreateDirectory(outRoot)
        Catch ex As Exception
            AppendLog("✖ 無法建立輸出資料夾：" & ex.Message)
            Return New ConversionResult() With {.OutputError = ex.Message, .LogText = _logText.ToString()}
        End Try

        Dim extractor = CreateExtractor(options)
        Dim outputs As New List(Of String)
        Dim counts = Await ForEachFileAsync(options.Files,
            Async Function(f, word) As Task
                Dim prefix = QuestionExtractor.GetPrefix(f)
                Dim outDir = outRoot
                If options.SubFolder Then
                    Dim n As Integer
                    outDir = Path.Combine(outRoot, If(Integer.TryParse(prefix, n), prefix & "年", prefix))
                End If
                Dim saved = FindPreview(f, options.Dpi)
                If saved IsNot Nothing Then AppendLog(If(saved.Plan.IsModified, "  套用預覽時的調整", "  使用預覽時的辨識結果"))
                Dim pdf = If(saved?.Pdf, Await ReadPdfAsync(f, word, token))
                Await extractor.ProcessAsync(pdf, saved?.Plan, prefix, outDir, outputs, token)
            End Function, token).ConfigureAwait(False)

        AppendLog("")
        AppendLog($"{If(counts.Canceled, "已取消", "完成")}：{counts.Ok}/{options.Files.Count} 個檔案，共輸出 {outputs.Count} 張圖片 → {outRoot}")
        Try
            File.WriteAllText(Path.Combine(outRoot, "轉換紀錄.txt"), _logText.ToString(), Encoding.UTF8)
        Catch
        End Try
        Return New ConversionResult() With {.Success = counts.Ok = options.Files.Count, .Canceled = counts.Canceled, .LogText = _logText.ToString()}
    End Function

    ''' <summary>辨識每個檔案的題目，供預覽與調整；已經預覽過且沒有變動的檔案會沿用先前的調整。取消時傳回 Nothing</summary>
    Public Async Function PreviewAsync(options As ConversionOptions, token As CancellationToken) As Task(Of List(Of PreviewFile))
        _logText.Clear()
        Dim extractor = CreateExtractor(options)
        Dim result As New List(Of PreviewFile)
        Dim counts = Await ForEachFileAsync(options.Files,
            Async Function(f, word) As Task
                Dim item = FindPreview(f, options.Dpi)
                If item Is Nothing Then
                    Dim modified = File.GetLastWriteTimeUtc(f)
                    Dim pdf = Await ReadPdfAsync(f, word, token)
                    item = New PreviewFile(f, modified, pdf, Await extractor.AnalyzeAsync(pdf, token))
                    _plans(f) = item
                End If
                AppendLog($"  找到 {item.Plan.Questions.Count} 題")
                result.Add(item)
            End Function, token).ConfigureAwait(False)
        AppendLog("")
        AppendLog(If(counts.Canceled, "已取消預覽", $"可以預覽 {counts.Ok}/{options.Files.Count} 個檔案"))
        Return If(counts.Canceled, Nothing, result)
    End Function

    Private Function FindPreview(f As String, dpi As Integer) As PreviewFile
        Dim item As PreviewFile = Nothing
        If Not _plans.TryGetValue(f, item) Then Return Nothing
        Return If(item.Plan.Dpi = dpi AndAlso item.Modified = File.GetLastWriteTimeUtc(f), item, Nothing)
    End Function

    Private Function CreateExtractor(options As ConversionOptions) As QuestionExtractor
        Return New QuestionExtractor() With {.Dpi = options.Dpi, .DumpOcr = options.DumpOcr, .Log = AddressOf AppendLog}
    End Function

    Private Async Function ReadPdfAsync(f As String, word As WordConverter, token As CancellationToken) As Task(Of Byte())
        Return File.ReadAllBytes(If(WordConverter.IsWordFile(f), Await word.ToPdfAsync(f, AddressOf AppendLog, token), f))
    End Function

    ''' <summary>依序處理每個檔案；一個檔案失敗時記錄原因並繼續下一個</summary>
    Private Async Function ForEachFileAsync(files As List(Of String), work As Func(Of String, WordConverter, Task),
                                            token As CancellationToken) As Task(Of (Ok As Integer, Canceled As Boolean))
        Dim ok = 0, done = 0
        Using word As New WordConverter()
            For Each f In files
                AppendLog($"【{Path.GetFileName(f)}】")
                Try
                    ' 在背景執行緒處理，畫面才不會卡住
                    Await Task.Run(
                        Async Function() As Task
                            token.ThrowIfCancellationRequested()
                            Await work(f, word)
                        End Function).ConfigureAwait(False)
                    ok += 1
                Catch ex As Exception
                    ' 非同步函式不要用 Catch … When：最佳化編譯後，條件裡的變數可能讀不到正確的值
                    If token.IsCancellationRequested Then Return (ok, True)
                    AppendLog("  ✖ 失敗：" & FriendlyError(ex))
                End Try
                done += 1
                FileCompleted?.Invoke(done)
            Next
        End Using
        Return (ok, False)
    End Function

    Private Sub AppendLog(msg As String)
        _logText.AppendLine(msg)
        Log?.Invoke(msg)
    End Sub

    ''' <summary>把常見的錯誤轉成看得懂的說明</summary>
    Private Shared Function FriendlyError(ex As Exception) As String
        If TypeOf ex Is FileNotFoundException OrElse TypeOf ex Is DirectoryNotFoundException Then Return "找不到檔案。"
        If TypeOf ex Is PdfPasswordProtectedException Then Return "PDF 有密碼保護，無法開啟。"
        If TypeOf ex Is PdfException Then Return "無法開啟 PDF（檔案可能損毀、加密，或不是 PDF 檔）。"
        If ex.HResult = &H80070020 Then Return "檔案正被其他程式使用中。"
        Return ex.Message
    End Function

End Class
