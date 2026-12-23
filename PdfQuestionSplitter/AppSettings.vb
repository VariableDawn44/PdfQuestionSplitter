Imports System.IO
Imports System.Text.Json

''' <summary>使用者設定，存放在個人的應用程式資料夾。讀寫失敗時使用預設值，不影響程式執行。</summary>
Public Class AppSettings

    ''' <summary>外觀：System（跟隨系統）、Light（淺色）、Dark（深色）</summary>
    Public Property Theme As String = "System"

    ''' <summary>預設輸出資料夾，空白表示未設定</summary>
    Public Property OutputFolder As String = ""
    Public Property Dpi As Integer = 150
    Public Property SubFolder As Boolean = True
    Public Property OpenFolderWhenDone As Boolean = False
    Public Property AutoCheckUpdate As Boolean = True

    Public Property RememberWindowSize As Boolean = False
    ''' <summary>上次關閉時的視窗大小，0 表示沒有記錄</summary>
    Public Property WindowWidth As Double = 0
    Public Property WindowHeight As Double = 0

    ''' <summary>還原所有預設值</summary>
    Public Sub Reset()
        Dim defaults As New AppSettings()
        For Each p In GetType(AppSettings).GetProperties(Reflection.BindingFlags.Public Or Reflection.BindingFlags.Instance)
            p.SetValue(Me, p.GetValue(defaults))
        Next
    End Sub

    Private Shared ReadOnly Property FilePath As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "PdfQuestionSplitter", "settings.json")
        End Get
    End Property

    Public Shared Function Load() As AppSettings
        Try
            If File.Exists(FilePath) Then
                Dim loaded = If(JsonSerializer.Deserialize(Of AppSettings)(File.ReadAllText(FilePath)), New AppSettings())
                loaded.OutputFolder = If(loaded.OutputFolder, "")
                loaded.Dpi = Math.Clamp(loaded.Dpi, 100, 300)
                Return loaded
            End If
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is JsonException
        End Try
        Return New AppSettings()
    End Function

    ''' <summary>傳回是否儲存成功</summary>
    Public Function Save() As Boolean
        Try
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath))
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Me))
            Return True
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            Return False
        End Try
    End Function

End Class
