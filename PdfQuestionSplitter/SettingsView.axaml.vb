Imports System.IO
Imports Avalonia.Controls
Imports Avalonia.Interactivity
Imports Avalonia.Markup.Xaml
Imports Avalonia.Platform.Storage

''' <summary>設定頁面。變更後立即儲存，並用 Changed 通知主視窗套用。</summary>
Public Class SettingsView
    Inherits UserControl

    Private WithEvents btnBack As Button
    Private WithEvents tabs As TabControl
    Private WithEvents chkRememberSize As CheckBox
    Private WithEvents chkOpenWhenDone As CheckBox
    Private WithEvents btnReset As Button
    Private WithEvents optSystem As RadioButton
    Private WithEvents optLight As RadioButton
    Private WithEvents optDark As RadioButton
    Private WithEvents btnBrowseDefault As Button
    Private WithEvents btnClearDefault As Button
    Private WithEvents numDefaultDpi As NumericUpDown
    Private WithEvents chkDefaultSubFolder As CheckBox
    Private WithEvents btnCheckNow As Button
    Private WithEvents btnGetUpdate As Button
    Private WithEvents chkAutoUpdate As CheckBox
    Private WithEvents btnWebsite As Button
    Private WithEvents btnReport As Button
    Private WithEvents btnPrivacy As Button
    Private WithEvents btnLicenses As Button
    Private ReadOnly txtDefaultOut As TextBox
    Private ReadOnly lblUpdateStatus As TextBlock
    Private ReadOnly lblSaveError As TextBlock

    Private _settings As New AppSettings()
    Private _loading As Boolean = False   ' 把設定填入畫面時，不當成使用者的變更

    ''' <summary>按下返回</summary>
    Public Event Closed()
    ''' <summary>設定已變更；setting 是 AppSettings 的屬性名稱</summary>
    Public Event Changed(setting As String)
    Public Event CheckUpdateRequested()
    Public Event DownloadRequested()

    ''' <summary>選擇資料夾（標題、起始位置），由主視窗提供</summary>
    Public Property PickFolder As Func(Of String, String, Task(Of String))

    Public Sub New()
        AvaloniaXamlLoader.Load(Me)
        btnBack = Me.FindControl(Of Button)("btnBack")
        tabs = Me.FindControl(Of TabControl)("tabs")
        chkRememberSize = Me.FindControl(Of CheckBox)("chkRememberSize")
        chkOpenWhenDone = Me.FindControl(Of CheckBox)("chkOpenWhenDone")
        btnReset = Me.FindControl(Of Button)("btnReset")
        optSystem = Me.FindControl(Of RadioButton)("optSystem")
        optLight = Me.FindControl(Of RadioButton)("optLight")
        optDark = Me.FindControl(Of RadioButton)("optDark")
        txtDefaultOut = Me.FindControl(Of TextBox)("txtDefaultOut")
        btnBrowseDefault = Me.FindControl(Of Button)("btnBrowseDefault")
        btnClearDefault = Me.FindControl(Of Button)("btnClearDefault")
        numDefaultDpi = Me.FindControl(Of NumericUpDown)("numDefaultDpi")
        chkDefaultSubFolder = Me.FindControl(Of CheckBox)("chkDefaultSubFolder")
        lblUpdateStatus = Me.FindControl(Of TextBlock)("lblUpdateStatus")
        btnCheckNow = Me.FindControl(Of Button)("btnCheckNow")
        btnGetUpdate = Me.FindControl(Of Button)("btnGetUpdate")
        chkAutoUpdate = Me.FindControl(Of CheckBox)("chkAutoUpdate")
        btnWebsite = Me.FindControl(Of Button)("btnWebsite")
        btnReport = Me.FindControl(Of Button)("btnReport")
        btnPrivacy = Me.FindControl(Of Button)("btnPrivacy")
        btnLicenses = Me.FindControl(Of Button)("btnLicenses")
        lblSaveError = Me.FindControl(Of TextBlock)("lblSaveError")
        Me.FindControl(Of TextBlock)("lblAboutVersion").Text = $"版本 {UpdateChecker.CurrentVersion}"
    End Sub

    ''' <summary>指定要顯示與修改的設定</summary>
    Public Sub ShowSettings(settings As AppSettings)
        _settings = settings
        _loading = True
        chkRememberSize.IsChecked = settings.RememberWindowSize
        chkOpenWhenDone.IsChecked = settings.OpenFolderWhenDone
        optSystem.IsChecked = settings.Theme <> "Light" AndAlso settings.Theme <> "Dark"
        optLight.IsChecked = settings.Theme = "Light"
        optDark.IsChecked = settings.Theme = "Dark"
        txtDefaultOut.Text = settings.OutputFolder
        numDefaultDpi.Value = settings.Dpi
        chkDefaultSubFolder.IsChecked = settings.SubFolder
        chkAutoUpdate.IsChecked = settings.AutoCheckUpdate
        _loading = False
    End Sub

    ''' <summary>顯示更新檢查的狀態，與主畫面一致</summary>
    Public Sub ShowUpdateStatus(text As String, checking As Boolean, hasUpdate As Boolean)
        lblUpdateStatus.Text = text
        btnCheckNow.IsEnabled = Not checking
        btnGetUpdate.IsVisible = hasUpdate
    End Sub

    ''' <summary>記錄使用者的選擇，之後不再詢問</summary>
    Public Sub SetAutoCheckUpdate(enabled As Boolean)
        _settings.AutoCheckUpdate = enabled
        _settings.AutoCheckUpdateAsked = True
        ShowSettings(_settings)
        Commit(NameOf(AppSettings.AutoCheckUpdate))
    End Sub

    Private Sub Commit(setting As String)
        lblSaveError.IsVisible = Not _settings.Save()
        RaiseEvent Changed(setting)
    End Sub

    ' 視窗較窄時，分類改排在上方
    Private Sub SettingsView_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles Me.SizeChanged
        tabs.TabStripPlacement = If(e.NewSize.Width < 520, Dock.Top, Dock.Left)
    End Sub

    Private Sub btnBack_Click(sender As Object, e As RoutedEventArgs) Handles btnBack.Click
        RaiseEvent Closed()
    End Sub

    ' ===== 各項設定 =====

    Private Sub Check_Changed(sender As Object, e As RoutedEventArgs) Handles chkRememberSize.IsCheckedChanged,
            chkOpenWhenDone.IsCheckedChanged, chkDefaultSubFolder.IsCheckedChanged, chkAutoUpdate.IsCheckedChanged
        If _loading Then Return
        Dim checked = DirectCast(sender, CheckBox).IsChecked.GetValueOrDefault()
        If sender Is chkRememberSize Then
            _settings.RememberWindowSize = checked
            Commit(NameOf(AppSettings.RememberWindowSize))
        ElseIf sender Is chkOpenWhenDone Then
            _settings.OpenFolderWhenDone = checked
            Commit(NameOf(AppSettings.OpenFolderWhenDone))
        ElseIf sender Is chkDefaultSubFolder Then
            _settings.SubFolder = checked
            Commit(NameOf(AppSettings.SubFolder))
        Else
            SetAutoCheckUpdate(checked)
        End If
    End Sub

    Private Sub Theme_Changed(sender As Object, e As RoutedEventArgs) Handles optSystem.IsCheckedChanged,
            optLight.IsCheckedChanged, optDark.IsCheckedChanged
        If _loading OrElse Not DirectCast(sender, RadioButton).IsChecked.GetValueOrDefault() Then Return
        _settings.Theme = If(sender Is optLight, "Light", If(sender Is optDark, "Dark", "System"))
        Commit(NameOf(AppSettings.Theme))
    End Sub

    Private Sub numDefaultDpi_ValueChanged(sender As Object, e As NumericUpDownValueChangedEventArgs) Handles numDefaultDpi.ValueChanged
        If _loading OrElse Not e.NewValue.HasValue Then Return
        _settings.Dpi = CInt(e.NewValue.Value)
        Commit(NameOf(AppSettings.Dpi))
    End Sub

    Private Async Sub btnBrowseDefault_Click(sender As Object, e As RoutedEventArgs) Handles btnBrowseDefault.Click
        Dim folder = Await PickFolder("選擇預設的輸出資料夾", _settings.OutputFolder)
        If folder <> "" Then SetOutputFolder(folder)
    End Sub

    Private Sub btnClearDefault_Click(sender As Object, e As RoutedEventArgs) Handles btnClearDefault.Click
        SetOutputFolder("")
    End Sub

    Private Sub SetOutputFolder(folder As String)
        txtDefaultOut.Text = folder
        _settings.OutputFolder = folder
        Commit(NameOf(AppSettings.OutputFolder))
    End Sub

    Private Sub btnReset_Click(sender As Object, e As RoutedEventArgs) Handles btnReset.Click
        _settings.Reset()
        ShowSettings(_settings)
        Commit("")   ' 全部重新套用
    End Sub

    ' ===== 更新與關於 =====

    Private Sub btnCheckNow_Click(sender As Object, e As RoutedEventArgs) Handles btnCheckNow.Click
        RaiseEvent CheckUpdateRequested()
    End Sub

    Private Sub btnGetUpdate_Click(sender As Object, e As RoutedEventArgs) Handles btnGetUpdate.Click
        RaiseEvent DownloadRequested()
    End Sub

    Private Async Sub btnWebsite_Click(sender As Object, e As RoutedEventArgs) Handles btnWebsite.Click
        Await TopLevel.GetTopLevel(Me).Launcher.LaunchUriAsync(New Uri("https://github.com/VariableDawn44/PdfQuestionSplitter"))
    End Sub

    Private Async Sub btnReport_Click(sender As Object, e As RoutedEventArgs) Handles btnReport.Click
        Await TopLevel.GetTopLevel(Me).Launcher.LaunchUriAsync(New Uri("https://github.com/VariableDawn44/PdfQuestionSplitter/issues"))
    End Sub

    ' 說明文件隨程式一起發布，沒有網路也能開啟
    Private Async Sub btnPrivacy_Click(sender As Object, e As RoutedEventArgs) Handles btnPrivacy.Click
        Await TopLevel.GetTopLevel(Me).Launcher.LaunchFileInfoAsync(New FileInfo(Path.Combine(AppContext.BaseDirectory, "PRIVACY.txt")))
    End Sub

    Private Async Sub btnLicenses_Click(sender As Object, e As RoutedEventArgs) Handles btnLicenses.Click
        Await TopLevel.GetTopLevel(Me).Launcher.LaunchDirectoryInfoAsync(New DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "licenses")))
    End Sub

End Class
