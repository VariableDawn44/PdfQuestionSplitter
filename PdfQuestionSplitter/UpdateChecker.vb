Imports System.Net.Http
Imports System.Net.Http.Headers
Imports System.Reflection
Imports System.Text.Json

''' <summary>到 GitHub Releases 查詢是否有新版本（只查詢，不會自動下載或安裝）</summary>
Public Module UpdateChecker

    Private Const LatestApi As String = "https://api.github.com/repos/VariableDawn44/PdfQuestionSplitter/releases/latest"

    ''' <summary>下載頁（固定網址，不使用伺服器回傳的連結）</summary>
    Public ReadOnly DownloadPage As New Uri("https://github.com/VariableDawn44/PdfQuestionSplitter/releases/latest")

    ''' <summary>目前程式的版本，例如 2.1.0</summary>
    Public ReadOnly Property CurrentVersion As Version
        Get
            Dim v = Assembly.GetExecutingAssembly().GetName().Version
            Return New Version(v.Major, v.Minor, v.Build)
        End Get
    End Property

    ''' <summary>傳回比目前更新的版本；已是最新版時傳回 Nothing。連線失敗或逾時會擲出例外。</summary>
    Public Async Function FindNewerVersionAsync() As Task(Of Version)
        Using client As New HttpClient() With {.Timeout = TimeSpan.FromSeconds(10)}
            client.DefaultRequestHeaders.UserAgent.Add(New ProductInfoHeaderValue("PdfQuestionSplitter", CurrentVersion.ToString()))
            client.DefaultRequestHeaders.Accept.Add(New MediaTypeWithQualityHeaderValue("application/vnd.github+json"))
            Dim json = Await client.GetStringAsync(LatestApi).ConfigureAwait(False)
            Using doc = JsonDocument.Parse(json)
                Dim latest = ParseTag(doc.RootElement.GetProperty("tag_name").GetString())
                Return If(latest > CurrentVersion, latest, Nothing)
            End Using
        End Using
    End Function

    ''' <summary>v2.1.0 → 2.1.0（一律補成三段才能正確比較）</summary>
    Private Function ParseTag(tag As String) As Version
        Dim v As Version = Nothing
        If Not Version.TryParse(If(tag, "").TrimStart("v"c, "V"c), v) Then Throw New FormatException($"無法辨識的版本號：{tag}")
        Return New Version(v.Major, v.Minor, Math.Max(0, v.Build))
    End Function

End Module
