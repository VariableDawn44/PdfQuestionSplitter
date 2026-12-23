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

''' <summary>批次轉換多個 PDF 或 Word 檔（視窗與命令列共用）</summary>
Public Class Converter

    Private ReadOnly _logText As New StringBuilder()

    ''' <summary>訊息輸出（可能在背景執行緒呼叫）</summary>
    Public Property Log As Action(Of String)
    ''' <summary>每完成一個檔案呼叫一次，傳入已完成的數量（可能在背景執行緒呼叫）</summary>
    Public Property FileCompleted As Action(Of Integer)

    ''' <summary>取消時會在目前這一頁或這一題完成後停止，已輸出的圖片會保留</summary>
    Public Async Function RunAsync(options As ConversionOptions, Optional token As CancellationToken = Nothing) As Task(Of ConversionResult)
        _logText.Clear()
        Dim files = options.Files
        If files.Count = 0 Then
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

        Dim extractor As New QuestionExtractor() With {
            .Dpi = options.Dpi, .DumpOcr = options.DumpOcr, .Log = AddressOf AppendLog}
        Dim ok = 0, done = 0, canceled = False
        Dim outputs As New List(Of String)

        Using word As New WordConverter()
            For Each f In files
                AppendLog($"【{Path.GetFileName(f)}】")
                Dim outDir = outRoot
                If options.SubFolder Then
                    Dim prefix = QuestionExtractor.GetPrefix(f)
                    Dim n As Integer
                    outDir = Path.Combine(outRoot, If(Integer.TryParse(prefix, n), prefix & "年", prefix))
                End If
                Try
                    ' 在背景執行緒處理，畫面才不會卡住
                    Await Task.Run(
                        Async Function() As Task
                            token.ThrowIfCancellationRequested()
                            Dim pdf = If(WordConverter.IsWordFile(f), Await word.ToPdfAsync(f, AddressOf AppendLog, token), f)
                            Await extractor.ProcessAsync(pdf, QuestionExtractor.GetPrefix(f), outDir, outputs, token)
                        End Function).ConfigureAwait(False)
                    ok += 1
                Catch ex As OperationCanceledException When token.IsCancellationRequested
                    canceled = True
                    Exit For
                Catch ex As Exception
                    AppendLog("  ✖ 失敗：" & FriendlyError(ex))
                End Try
                done += 1
                FileCompleted?.Invoke(done)
            Next
        End Using

        AppendLog("")
        AppendLog($"{If(canceled, "已取消", "完成")}：{ok}/{files.Count} 個檔案，共輸出 {outputs.Count} 張圖片 → {outRoot}")
        Try
            File.WriteAllText(Path.Combine(outRoot, "轉換紀錄.txt"), _logText.ToString(), Encoding.UTF8)
        Catch
        End Try
        Return New ConversionResult() With {.Success = ok = files.Count, .Canceled = canceled, .LogText = _logText.ToString()}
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
