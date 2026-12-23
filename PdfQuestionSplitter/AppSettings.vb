Imports System.IO
Imports System.Text.Json

''' <summary>使用者設定，存放在個人的應用程式資料夾。讀寫失敗時使用預設值，不影響程式執行。</summary>
Public Class AppSettings

    ''' <summary>外觀：System（跟隨系統）、Light（淺色）、Dark（深色）</summary>
    Public Property Theme As String = "System"

    Private Shared ReadOnly Property FilePath As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "PdfQuestionSplitter", "settings.json")
        End Get
    End Property

    Public Shared Function Load() As AppSettings
        Try
            If File.Exists(FilePath) Then
                Return If(JsonSerializer.Deserialize(Of AppSettings)(File.ReadAllText(FilePath)), New AppSettings())
            End If
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is JsonException
        End Try
        Return New AppSettings()
    End Function

    Public Sub Save()
        Try
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath))
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Me))
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
        End Try
    End Sub

End Class
