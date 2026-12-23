Option Strict Off   ' 用晚期繫結操作 Word，不需要安裝或附帶 Office 的元件

Imports System.ComponentModel
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Threading

''' <summary>
''' 把 Word 檔轉成暫存的 PDF。Windows 有安裝 Microsoft Word 時優先使用，否則用程式內附的 LibreOffice；
''' 原始檔案以唯讀方式開啟，不會修改。一批轉換共用一個物件，用完要 Dispose 才會刪除暫存檔。
''' </summary>
Public Class WordConverter
    Implements IDisposable

    Private Const TimeoutSeconds As Integer = 180

    Private ReadOnly _tempDir As String = Path.Combine(Path.GetTempPath(), "PdfQuestionSplitter_" & Guid.NewGuid().ToString("N"))
    Private _count As Integer = 0

    Public Shared Function IsWordFile(filePath As String) As Boolean
        Return filePath.EndsWith(".docx", StringComparison.OrdinalIgnoreCase) OrElse
               filePath.EndsWith(".doc", StringComparison.OrdinalIgnoreCase)
    End Function

    ''' <summary>傳回暫存 PDF 的路徑</summary>
    Public Async Function ToPdfAsync(wordPath As String, log As Action(Of String), token As CancellationToken) As Task(Of String)
        CheckFormat(wordPath)
        ' 用簡單的檔名複製一份：不會鎖住原始檔，也避免特殊字元造成問題
        _count += 1
        Dim folder = Path.Combine(_tempDir, _count.ToString())
        Directory.CreateDirectory(folder)
        Dim source = Path.Combine(folder, "source" & Path.GetExtension(wordPath).ToLowerInvariant())
        Dim pdf = Path.Combine(folder, "source.pdf")
        File.Copy(wordPath, source)
        File.SetAttributes(source, FileAttributes.Normal)

        Dim office = FindLibreOffice()
        If OperatingSystem.IsWindows() Then
            Dim wordType = Type.GetTypeFromProgID("Word.Application")
            If wordType IsNot Nothing Then
                Try
                    log?.Invoke("  正在用 Microsoft Word 轉成 PDF…")
                    ConvertWithWord(wordType, source, pdf)
                    If File.Exists(pdf) Then Return pdf
                    Throw New IOException("Word 沒有產生 PDF。")
                Catch ex As Exception
                    If office = "" OrElse token.IsCancellationRequested Then Throw
                    log?.Invoke("  ⚠ Microsoft Word 無法轉換，改用 LibreOffice：" & ex.Message)
                End Try
            End If
        End If
        token.ThrowIfCancellationRequested()
        If office = "" Then
            Throw New InvalidOperationException("找不到內附的 LibreOffice，無法轉換 Word 檔。請重新解壓縮完整的程式，或自行安裝 LibreOffice。")
        End If
        log?.Invoke("  正在用 LibreOffice 轉成 PDF…")
        Await ConvertWithLibreOfficeAsync(office, source, folder, token).ConfigureAwait(False)
        If Not File.Exists(pdf) Then Throw New IOException("LibreOffice 無法轉換這個檔案（可能損毀或有密碼保護）。")
        Return pdf
    End Function

    ' LibreOffice 認不出格式時會當成純文字開啟，輸出一堆亂碼，所以先檢查是不是完整的 Word 檔
    Private Shared Sub CheckFormat(wordPath As String)
        Dim content As Byte()
        Using fs As New FileStream(wordPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
            content = New Byte(CInt(fs.Length) - 1) {}
            fs.ReadExactly(content)
        End Using
        Dim signature = Convert.ToHexString(content, 0, Math.Min(4, content.Length))
        Dim valid = False
        Select Case signature
            Case "504B0304", "7B5C7274"   ' .docx（ZIP）、存成 .doc 的 RTF
                valid = True
            Case "D0CF11E0"               ' .doc（OLE），裡面一定有名為 WordDocument 的資料流
                ' 有密碼的 .docx 也是 OLE，內容放在 EncryptedPackage
                If ContainsName(content, "EncryptedPackage") Then Throw New InvalidDataException("Word 檔有密碼保護，無法開啟。")
                valid = ContainsName(content, "WordDocument")
        End Select
        If Not valid Then Throw New InvalidDataException("無法開啟 Word 檔（檔案可能損毀，或不是 Word 檔）。")
    End Sub

    Private Shared Function ContainsName(content As Byte(), name As String) As Boolean
        Return content.AsSpan().IndexOf(Text.Encoding.Unicode.GetBytes(name)) >= 0
    End Function

    Private Shared Sub ConvertWithWord(wordType As Type, source As String, pdf As String)
        Dim word As Object = Nothing
        Dim doc As Object = Nothing
        Try
            word = Activator.CreateInstance(wordType)
            word.Visible = False
            word.DisplayAlerts = 0
            word.AutomationSecurity = 3   ' 停用巨集
            ' 給一個不會對的密碼：有密碼保護時會直接失敗，而不是跳出看不見的輸入視窗
            doc = word.Documents.Open(FileName:=source, ConfirmConversions:=False, ReadOnly:=True,
                                      AddToRecentFiles:=False, PasswordDocument:="-", Visible:=False)
            doc.ExportAsFixedFormat(OutputFileName:=pdf, ExportFormat:=17)
        Finally
            Try
                If doc IsNot Nothing Then doc.Close(SaveChanges:=0)
            Catch ex As COMException
            End Try
            Try
                If word IsNot Nothing Then word.Quit(SaveChanges:=0)
            Catch ex As COMException
            End Try
            If doc IsNot Nothing Then Marshal.FinalReleaseComObject(doc)
            If word IsNot Nothing Then Marshal.FinalReleaseComObject(word)
        End Try
    End Sub

    Private Async Function ConvertWithLibreOfficeAsync(office As String, source As String, folder As String, token As CancellationToken) As Task
        Dim info As New ProcessStartInfo(office) With {
            .UseShellExecute = False, .CreateNoWindow = True,
            .RedirectStandardOutput = True, .RedirectStandardError = True}
        ' 使用自己的設定資料夾，LibreOffice 已經開啟時也能轉換，也不會動到使用者的設定
        Dim profileDir = Path.Combine(_tempDir, "profile")
        WriteOfficeSettings(profileDir)
        Dim profile = New Uri(profileDir).AbsoluteUri
        For Each a In {"-env:UserInstallation=" & profile, "--headless", "--norestore",
                       "--convert-to", "pdf", "--outdir", folder, source}
            info.ArgumentList.Add(a)
        Next
        Using p = Process.Start(info), timeout = CancellationTokenSource.CreateLinkedTokenSource(token)
            timeout.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds))
            ' 讀掉輸出，避免緩衝區滿了之後停住
            Dim output = p.StandardOutput.ReadToEndAsync()
            Dim errors = p.StandardError.ReadToEndAsync()
            Try
                Await p.WaitForExitAsync(timeout.Token).ConfigureAwait(False)
            Catch ex As OperationCanceledException
                Try
                    p.Kill(entireProcessTree:=True)
                    p.WaitForExit(5000)
                Catch killError As Exception When TypeOf killError Is InvalidOperationException OrElse TypeOf killError Is Win32Exception
                End Try
                token.ThrowIfCancellationRequested()
                Throw New TimeoutException($"LibreOffice 超過 {TimeoutSeconds} 秒沒有完成。")
            End Try
        End Using
    End Function

    ''' <summary>不執行巨集、不檢查更新，也不載入文件連結的外部內容（例如網路圖片）</summary>
    Private Shared Sub WriteOfficeSettings(profileDir As String)
        Dim file = Path.Combine(profileDir, "user", "registrymodifications.xcu")
        If IO.File.Exists(file) Then Return
        Directory.CreateDirectory(Path.GetDirectoryName(file))
        Const scripting = "/org.openoffice.Office.Common/Security/Scripting"
        Dim items = {
            (scripting, "MacroSecurityLevel", "3"),
            (scripting, "DisableMacrosExecution", "true"),
            (scripting, "BlockUntrustedRefererLinks", "true"),
            ("/org.openoffice.Office.Jobs/Jobs/org.openoffice.Office.Jobs:Job['UpdateCheck']/Arguments", "AutoCheckEnabled", "false")}
        Dim xml As New Text.StringBuilder()
        xml.AppendLine("<?xml version=""1.0"" encoding=""UTF-8""?>")
        xml.AppendLine("<oor:items xmlns:oor=""http://openoffice.org/2001/registry"" xmlns:xs=""http://www.w3.org/2001/XMLSchema"" xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"">")
        For Each item In items
            xml.AppendLine($"<item oor:path=""{item.Item1}""><prop oor:name=""{item.Item2}"" oor:op=""fuse""><value>{item.Item3}</value></prop></item>")
        Next
        xml.AppendLine("</oor:items>")
        IO.File.WriteAllText(file, xml.ToString())
    End Sub

    ''' <summary>先用程式內附的 LibreOffice；從原始碼執行等沒有內附的情況，才找電腦上安裝的</summary>
    Private Shared Function FindLibreOffice() As String
        Dim candidates As New List(Of String)
        Dim appDir = AppContext.BaseDirectory
        If OperatingSystem.IsWindows() Then
            candidates.Add(Path.Combine(appDir, "LibreOffice", "program", "soffice.exe"))
            For Each root In {Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86}
                candidates.Add(Path.Combine(Environment.GetFolderPath(root), "LibreOffice", "program", "soffice.exe"))
            Next
        Else
            ' 執行檔在 .app/Contents/MacOS，LibreOffice 在 .app/Contents/Resources
            candidates.Add(Path.GetFullPath(Path.Combine(appDir, "..", "Resources", "LibreOffice.app", "Contents", "MacOS", "soffice")))
            Dim home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            For Each root In {"/Applications", Path.Combine(home, "Applications")}
                candidates.Add(Path.Combine(root, "LibreOffice.app/Contents/MacOS/soffice"))
            Next
        End If
        Return If(candidates.FirstOrDefault(AddressOf File.Exists), "")
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        Try
            If Directory.Exists(_tempDir) Then Directory.Delete(_tempDir, recursive:=True)
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub

End Class
