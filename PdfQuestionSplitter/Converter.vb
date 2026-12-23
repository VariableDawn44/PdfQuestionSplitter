Imports System.IO
Imports System.Text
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
    Public Property LogText As String = ""
End Class

''' <summary>收集與排序 PDF 檔案</summary>
Public Module PdfFiles

    Private ReadOnly PdfSearch As New EnumerationOptions() With {.MatchCasing = MatchCasing.CaseInsensitive}

    ''' <summary>展開資料夾、只留下 PDF，並依年度數字排序（99 會排在 100 前面）</summary>
    Public Function Collect(paths As IEnumerable(Of String)) As List(Of String)
        Dim files As New List(Of String)
        For Each p In paths
            If Directory.Exists(p) Then
                files.AddRange(Directory.GetFiles(p, "*.pdf", PdfSearch))
            ElseIf p.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) Then
                files.Add(p)
            End If
        Next
        Return files.Distinct().OrderBy(Function(f) SortKey(f), StringComparer.CurrentCulture).ToList()
    End Function

    Private Function SortKey(f As String) As String
        Dim prefix = QuestionExtractor.GetPrefix(f)
        Dim n As Integer
        Return If(Integer.TryParse(prefix, n), n.ToString("D5"), prefix)
    End Function

End Module

''' <summary>批次轉換多個 PDF（視窗與命令列共用）</summary>
Public Class Converter

    Private ReadOnly _logText As New StringBuilder()

    ''' <summary>訊息輸出（可能在背景執行緒呼叫）</summary>
    Public Property Log As Action(Of String)
    ''' <summary>每完成一個檔案呼叫一次，傳入已完成的數量（可能在背景執行緒呼叫）</summary>
    Public Property FileCompleted As Action(Of Integer)

    Public Async Function RunAsync(options As ConversionOptions) As Task(Of ConversionResult)
        _logText.Clear()
        Dim files = options.Files
        If files.Count = 0 Then
            AppendLog("沒有可轉換的 PDF 檔案。")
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
        Dim ok = 0, done = 0, imageCount = 0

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
                Dim outputs = Await Task.Run(Function() extractor.ProcessAsync(f, outDir)).ConfigureAwait(False)
                imageCount += outputs.Count
                ok += 1
            Catch ex As Exception
                AppendLog("  ✖ 失敗：" & FriendlyError(ex))
            End Try
            done += 1
            FileCompleted?.Invoke(done)
        Next

        AppendLog("")
        AppendLog($"完成：{ok}/{files.Count} 個 PDF，共輸出 {imageCount} 張圖片 → {outRoot}")
        Try
            File.WriteAllText(Path.Combine(outRoot, "轉換紀錄.txt"), _logText.ToString(), Encoding.UTF8)
        Catch
        End Try
        Return New ConversionResult() With {.Success = ok = files.Count, .LogText = _logText.ToString()}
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
