Imports System.Collections.ObjectModel
Imports System.IO
Imports System.Threading
Imports Avalonia.Controls
Imports Avalonia.Controls.Primitives
Imports Avalonia.Input
Imports Avalonia.Interactivity
Imports Avalonia.Markup.Xaml
Imports Avalonia.Platform.Storage
Imports Avalonia.Styling
Imports Avalonia.Threading

''' <summary>術科題目轉圖片：把術科 PDF 依題目切割，每題輸出一張長圖片。</summary>
Public Class MainWindow
    Inherits Window

    ' Avalonia 只會替 C# 產生控制項欄位，VB 要自己宣告並在建構函式中取得
    Private WithEvents lstFiles As ListBox
    Private WithEvents btnAddFiles As Button
    Private WithEvents btnAddFolder As Button
    Private WithEvents btnRemove As Button
    Private WithEvents btnClear As Button
    Private WithEvents btnBrowseOut As Button
    Private WithEvents btnStart As Button
    Private WithEvents btnCancel As Button
    Private WithEvents btnPreview As Button
    Private WithEvents btnOpenOut As Button
    Private WithEvents btnDownload As Button
    Private WithEvents btnDismiss As Button
    Private WithEvents btnCheckUpdate As Button
    Private WithEvents btnAskYes As Button
    Private WithEvents btnAskNo As Button
    Private WithEvents btnSettings As Button
    Private WithEvents viewSettings As SettingsView
    Private WithEvents viewPreview As PreviewView
    Private ReadOnly pnlHome As Panel
    Private ReadOnly pnlUpdate As Border
    Private ReadOnly pnlAskUpdate As Border
    Private ReadOnly lblUpdate As TextBlock
    Private ReadOnly lblVersion As TextBlock
    Private WithEvents scroll As ScrollViewer
    Private ReadOnly grdMain As Grid
    Private ReadOnly pnlFileButtons As UniformGrid
    Private ReadOnly pnlOptions As Panel
    Private ReadOnly txtOut As TextBox
    Private ReadOnly txtLog As TextBox
    Private ReadOnly numDpi As NumericUpDown
    Private ReadOnly chkSubFolder As CheckBox
    Private ReadOnly progress As ProgressBar

    Private ReadOnly _files As New ObservableCollection(Of String)
    Private ReadOnly _settings As AppSettings = AppSettings.Load()
    Private ReadOnly _converter As Converter   ' 會記住預覽時的調整，所以每次轉換都用同一個
    Private _cancel As CancellationTokenSource   ' 轉換中才有
    Private _closeWhenStopped As Boolean = False

    Public Sub New()
        Me.New("")
    End Sub

    Public Sub New(startupMessage As String)
        AvaloniaXamlLoader.Load(Me)
        lstFiles = Me.FindControl(Of ListBox)("lstFiles")
        btnAddFiles = Me.FindControl(Of Button)("btnAddFiles")
        btnAddFolder = Me.FindControl(Of Button)("btnAddFolder")
        btnRemove = Me.FindControl(Of Button)("btnRemove")
        btnClear = Me.FindControl(Of Button)("btnClear")
        btnBrowseOut = Me.FindControl(Of Button)("btnBrowseOut")
        btnStart = Me.FindControl(Of Button)("btnStart")
        btnCancel = Me.FindControl(Of Button)("btnCancel")
        btnPreview = Me.FindControl(Of Button)("btnPreview")
        btnOpenOut = Me.FindControl(Of Button)("btnOpenOut")
        btnDownload = Me.FindControl(Of Button)("btnDownload")
        btnDismiss = Me.FindControl(Of Button)("btnDismiss")
        btnCheckUpdate = Me.FindControl(Of Button)("btnCheckUpdate")
        btnSettings = Me.FindControl(Of Button)("btnSettings")
        viewSettings = Me.FindControl(Of SettingsView)("viewSettings")
        viewPreview = Me.FindControl(Of PreviewView)("viewPreview")
        pnlHome = Me.FindControl(Of Panel)("pnlHome")
        pnlUpdate = Me.FindControl(Of Border)("pnlUpdate")
        pnlAskUpdate = Me.FindControl(Of Border)("pnlAskUpdate")
        btnAskYes = Me.FindControl(Of Button)("btnAskYes")
        btnAskNo = Me.FindControl(Of Button)("btnAskNo")
        lblUpdate = Me.FindControl(Of TextBlock)("lblUpdate")
        lblVersion = Me.FindControl(Of TextBlock)("lblVersion")
        pnlFileButtons = Me.FindControl(Of UniformGrid)("pnlFileButtons")
        scroll = Me.FindControl(Of ScrollViewer)("scroll")
        grdMain = Me.FindControl(Of Grid)("grdMain")
        pnlOptions = Me.FindControl(Of Panel)("pnlOptions")
        txtOut = Me.FindControl(Of TextBox)("txtOut")
        txtLog = Me.FindControl(Of TextBox)("txtLog")
        numDpi = Me.FindControl(Of NumericUpDown)("numDpi")
        chkSubFolder = Me.FindControl(Of CheckBox)("chkSubFolder")
        progress = Me.FindControl(Of ProgressBar)("progress")

        _converter = New Converter() With {
            .Log = Sub(msg) Dispatcher.UIThread.Post(Sub() AppendLog(msg)),
            .FileCompleted = Sub(n) Dispatcher.UIThread.Post(Sub() progress.Value = n)}

        ShowUpdateStatus("")
        viewSettings.PickFolder = AddressOf PickFolderAsync
        viewSettings.ShowSettings(_settings)
        ApplySettings("")
        RestoreWindowSize()
        lstFiles.ItemsSource = _files
        DragDrop.AddDragOverHandler(lstFiles, AddressOf lstFiles_DragOver)
        DragDrop.AddDropHandler(lstFiles, AddressOf lstFiles_Drop)
        If startupMessage <> "" Then AppendLog(startupMessage)
    End Sub

    ' 轉換中關閉視窗要先確認，並等目前的步驟停下來才關閉（系統關機時不擋）
    Private Async Sub MainWindow_Closing(sender As Object, e As WindowClosingEventArgs) Handles Me.Closing
        If _cancel Is Nothing OrElse e.CloseReason = WindowCloseReason.OSShutdown Then Return
        e.Cancel = True
        If Not Await ShowMessageAsync("正在轉換中，要取消轉換並關閉嗎？已輸出的圖片會保留。", "取消並關閉", "繼續轉換") Then Return
        If _cancel Is Nothing Then   ' 回答之前就轉換完了
            Close()
        Else
            _closeWhenStopped = True
            CancelConversion()
        End If
    End Sub

    ' ===== 依視窗大小調整版面 =====

    Private Const NarrowWidth As Double = 580       ' 比這個窄時，按鈕改排到清單下方
    Private Const TwoColumnWidth As Double = 440    ' 比這個窄時，按鈕排成兩列
    Private Const WideContentHeight As Double = 480    ' 內容至少要有的高度，不夠時捲動
    Private Const NarrowContentHeight As Double = 580

    Private Sub scroll_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles scroll.SizeChanged
        Dim width = e.NewSize.Width
        Dim narrow = width < NarrowWidth
        DockPanel.SetDock(pnlFileButtons, If(narrow, Dock.Bottom, Dock.Right))
        pnlFileButtons.Columns = If(Not narrow, 1, If(width < TwoColumnWidth, 2, 4))

        ' 清單那一列至少要放得下按鈕，紀錄區至少留幾行
        grdMain.RowDefinitions(1).MinHeight = If(Not narrow, 155, If(width < TwoColumnWidth, 170, 130))
        grdMain.RowDefinitions(7).MinHeight = 90

        Dim minHeight = If(narrow, NarrowContentHeight, WideContentHeight)
        grdMain.Height = Math.Max(minHeight, e.NewSize.Height)
        ' 需要捲動時，右邊留空間給捲軸
        grdMain.Margin = New Avalonia.Thickness(0, 0, If(e.NewSize.Height < minHeight, 18, 0), 0)
    End Sub

    ' 螢幕較小（例如筆電放大到 150%）時，縮小視窗讓它完整顯示在螢幕內
    Private Sub FitToScreen()
        Dim screen = Screens.ScreenFromWindow(Me)
        If screen Is Nothing Then Return
        Dim area = screen.WorkingArea
        Dim frame = If(FrameSize, ClientSize)
        Dim maxWidth = area.Width / screen.Scaling - (frame.Width - ClientSize.Width)
        Dim maxHeight = area.Height / screen.Scaling - (frame.Height - ClientSize.Height)
        If ClientSize.Width <= maxWidth AndAlso ClientSize.Height <= maxHeight Then Return

        Dim fitted As New Avalonia.Size(Math.Max(MinWidth, Math.Min(ClientSize.Width, maxWidth)),
                                        Math.Max(MinHeight, Math.Min(ClientSize.Height, maxHeight)))
        Dim outerWidth = (fitted.Width + frame.Width - ClientSize.Width) * screen.Scaling
        Width = fitted.Width
        Height = fitted.Height
        Position = New Avalonia.PixelPoint(area.X + CInt(Math.Max(0, (area.Width - outerWidth) / 2)), area.Y)
    End Sub

    ' ===== 設定 =====

    Private Sub btnSettings_Click(sender As Object, e As RoutedEventArgs) Handles btnSettings.Click
        pnlHome.IsVisible = False
        viewSettings.IsVisible = True
        viewSettings.Focus()   ' 接著按 Tab 會從設定頁面開始
    End Sub

    ' 由視窗處理，不論焦點在哪裡都能按 Esc 返回
    Private Sub MainWindow_KeyDown(sender As Object, e As KeyEventArgs) Handles Me.KeyDown
        If e.Key <> Key.Escape Then Return
        If viewSettings.IsVisible Then
            viewSettings_Closed()
        ElseIf viewPreview.IsVisible Then
            viewPreview_Closed()
        Else
            Return
        End If
        e.Handled = True
    End Sub

    Private Sub viewSettings_Closed() Handles viewSettings.Closed
        viewSettings.IsVisible = False
        pnlHome.IsVisible = True
        btnSettings.Focus()
    End Sub

    ''' <summary>套用設定；setting 是有變更的屬性，空白表示全部</summary>
    Private Sub ApplySettings(setting As String) Handles viewSettings.Changed
        Dim all = setting = ""
        If all OrElse setting = NameOf(AppSettings.Theme) Then
            ' 對整個程式設定，訊息視窗也會一起變
            Avalonia.Application.Current.RequestedThemeVariant =
                If(_settings.Theme = "Light", ThemeVariant.Light, If(_settings.Theme = "Dark", ThemeVariant.Dark, ThemeVariant.Default))
        End If
        If all OrElse setting = NameOf(AppSettings.OutputFolder) Then txtOut.Text = _settings.OutputFolder
        If all OrElse setting = NameOf(AppSettings.Dpi) Then numDpi.Value = _settings.Dpi
        If all OrElse setting = NameOf(AppSettings.SubFolder) Then chkSubFolder.IsChecked = _settings.SubFolder
        If all OrElse setting = NameOf(AppSettings.AutoCheckUpdate) Then pnlAskUpdate.IsVisible = Not _settings.AutoCheckUpdateAsked
    End Sub

    Private Sub RestoreWindowSize()
        If Not _settings.RememberWindowSize OrElse _settings.WindowWidth <= 0 OrElse _settings.WindowHeight <= 0 Then Return
        Width = Math.Max(MinWidth, _settings.WindowWidth)
        Height = Math.Max(MinHeight, _settings.WindowHeight)
    End Sub

    Private Sub MainWindow_Closed(sender As Object, e As EventArgs) Handles Me.Closed
        If Not _settings.RememberWindowSize OrElse WindowState <> WindowState.Normal Then Return
        _settings.WindowWidth = ClientSize.Width
        _settings.WindowHeight = ClientSize.Height
        _settings.Save()
    End Sub

    ' ===== 檢查更新 =====

    ' 使用者同意後，開啟程式時才會自動檢查；沒有網路等失敗情況不打擾使用者
    Private Async Sub MainWindow_Opened(sender As Object, e As EventArgs) Handles Me.Opened
        FitToScreen()
        If _settings.AutoCheckUpdate Then Await CheckUpdateAsync(manual:=False)
    End Sub

    Private Async Sub btnAskYes_Click(sender As Object, e As RoutedEventArgs) Handles btnAskYes.Click
        viewSettings.SetAutoCheckUpdate(True)
        Await CheckUpdateAsync(manual:=True)
    End Sub

    Private Sub btnAskNo_Click(sender As Object, e As RoutedEventArgs) Handles btnAskNo.Click
        viewSettings.SetAutoCheckUpdate(False)
    End Sub

    Private Async Sub btnCheckUpdate_Click(sender As Object, e As RoutedEventArgs) Handles btnCheckUpdate.Click
        Await CheckUpdateAsync(manual:=True)
    End Sub

    Private Async Sub viewSettings_CheckUpdateRequested() Handles viewSettings.CheckUpdateRequested
        Await CheckUpdateAsync(manual:=True)
    End Sub

    Private Sub ShowUpdateStatus(note As String, Optional checking As Boolean = False, Optional hasUpdate As Boolean = False)
        Dim current = $"版本 {UpdateChecker.CurrentVersion}"
        btnCheckUpdate.IsEnabled = Not checking
        lblVersion.Text = current & If(hasUpdate, "", note)
        viewSettings.ShowUpdateStatus(current & note, checking, hasUpdate)
    End Sub

    Private Async Function CheckUpdateAsync(manual As Boolean) As Task
        ShowUpdateStatus(If(manual, "（檢查中…）", ""), checking:=True)
        Try
            Dim newer = Await UpdateChecker.FindNewerVersionAsync()
            If newer IsNot Nothing Then
                lblUpdate.Text = $"有新版本 {newer} 可以下載（目前是 {UpdateChecker.CurrentVersion}）"
                pnlUpdate.IsVisible = True
                ShowUpdateStatus($"（有新版本 {newer}）", hasUpdate:=True)
            Else
                ShowUpdateStatus("（已是最新版）")
            End If
        Catch ex As Exception
            ShowUpdateStatus(If(manual, "（無法檢查更新，請確認網路連線）", ""))
        End Try
    End Function

    Private Async Sub btnDownload_Click(sender As Object, e As RoutedEventArgs) Handles btnDownload.Click
        Await OpenDownloadPageAsync()
    End Sub

    Private Async Sub viewSettings_DownloadRequested() Handles viewSettings.DownloadRequested
        Await OpenDownloadPageAsync()
    End Sub

    Private Async Function OpenDownloadPageAsync() As Task
        Await Launcher.LaunchUriAsync(UpdateChecker.DownloadPage)
    End Function

    Private Sub btnDismiss_Click(sender As Object, e As RoutedEventArgs) Handles btnDismiss.Click
        pnlUpdate.IsVisible = False
    End Sub

    ' ===== 加入 / 移除檔案 =====

    Private Async Sub btnAddFiles_Click(sender As Object, e As RoutedEventArgs) Handles btnAddFiles.Click
        Dim picked = Await StorageProvider.OpenFilePickerAsync(New FilePickerOpenOptions() With {
            .Title = "選擇術科 PDF 或 Word 檔案",
            .AllowMultiple = True,
            .FileTypeFilter = {New FilePickerFileType("PDF 與 Word 檔案") With {
                .Patterns = {"*.pdf", "*.docx", "*.doc"},
                .AppleUniformTypeIdentifiers = {"com.adobe.pdf", "org.openxmlformats.wordprocessingml.document", "com.microsoft.word.doc"}}}})
        AddFiles(LocalPaths(picked))
    End Sub

    Private Async Sub btnAddFolder_Click(sender As Object, e As RoutedEventArgs) Handles btnAddFolder.Click
        Dim folder = Await PickFolderAsync("選擇含有術科試題的資料夾（會加入資料夾內所有 PDF 與 Word 檔）", "")
        If folder <> "" Then AddFiles({folder})
    End Sub

    Private Sub btnRemove_Click(sender As Object, e As RoutedEventArgs) Handles btnRemove.Click
        For Each f In lstFiles.SelectedItems.Cast(Of String)().ToList()
            _files.Remove(f)
        Next
    End Sub

    Private Sub btnClear_Click(sender As Object, e As RoutedEventArgs) Handles btnClear.Click
        _files.Clear()
    End Sub

    Private Sub lstFiles_DragOver(sender As Object, e As DragEventArgs)
        Dim accept = _cancel Is Nothing AndAlso e.DataTransfer.Contains(DataFormat.File)
        e.DragEffects = If(accept, DragDropEffects.Copy, DragDropEffects.None)
    End Sub

    Private Sub lstFiles_Drop(sender As Object, e As DragEventArgs)
        If _cancel IsNot Nothing Then Return
        Dim items = e.DataTransfer.TryGetFiles()
        If items IsNot Nothing Then AddFiles(LocalPaths(items))
    End Sub

    Private Sub AddFiles(paths As IEnumerable(Of String))
        Try
            For Each f In InputFiles.Collect(paths)
                If Not _files.Contains(f) Then _files.Add(f)
            Next
        Catch ex As Exception When TypeOf ex Is IOException OrElse TypeOf ex Is UnauthorizedAccessException
            AppendLog("✖ 無法讀取資料夾：" & ex.Message)
        End Try
    End Sub

    Private Shared Function LocalPaths(items As IEnumerable(Of IStorageItem)) As List(Of String)
        Return items.Select(Function(x) x.TryGetLocalPath()).Where(Function(p) p IsNot Nothing).ToList()
    End Function

    ' ===== 輸出資料夾 =====

    Private Async Sub btnBrowseOut_Click(sender As Object, e As RoutedEventArgs) Handles btnBrowseOut.Click
        Await BrowseOutputAsync()
    End Sub

    Private Async Function BrowseOutputAsync() As Task
        Dim folder = Await PickFolderAsync("選擇圖片要輸出的資料夾", OutputPath)
        If folder <> "" Then txtOut.Text = folder
    End Function

    Private Async Sub btnOpenOut_Click(sender As Object, e As RoutedEventArgs) Handles btnOpenOut.Click
        If OutputPath <> "" AndAlso Directory.Exists(OutputPath) Then
            Await Launcher.LaunchDirectoryInfoAsync(New DirectoryInfo(OutputPath))
        Else
            Await ShowMessageAsync("輸出資料夾還不存在。")
        End If
    End Sub

    Private ReadOnly Property OutputPath As String
        Get
            Return If(txtOut.Text, "").Trim()
        End Get
    End Property

    Private Async Function PickFolderAsync(title As String, startPath As String) As Task(Of String)
        Dim options As New FolderPickerOpenOptions() With {.Title = title}
        If startPath <> "" AndAlso Directory.Exists(startPath) Then
            options.SuggestedStartLocation = Await StorageProvider.TryGetFolderFromPathAsync(Path.GetFullPath(startPath))
        End If
        Return If(LocalPaths(Await StorageProvider.OpenFolderPickerAsync(options)).FirstOrDefault(), "")
    End Function

    ' ===== 開始轉換 =====

    Private Async Sub btnStart_Click(sender As Object, e As RoutedEventArgs) Handles btnStart.Click
        Await ConvertAsync()
    End Sub

    Private Async Function ConvertAsync() As Task
        If Not Await HasFilesAsync() Then Return
        If OutputPath = "" Then
            Await BrowseOutputAsync()
            If OutputPath = "" Then Return
        End If
        Dim options = GetOptions()
        Dim result = Await RunBusyAsync(Function(token) _converter.RunAsync(options, token))
        If _closeWhenStopped Then
            Close()
        ElseIf result.OutputError <> "" Then
            Await ShowMessageAsync("無法建立輸出資料夾：" & result.OutputError)
        ElseIf Not result.Canceled AndAlso _settings.OpenFolderWhenDone AndAlso Directory.Exists(options.OutputRoot) Then
            Await Launcher.LaunchDirectoryInfoAsync(New DirectoryInfo(options.OutputRoot))
        End If
    End Function

    Private Async Function HasFilesAsync() As Task(Of Boolean)
        If _files.Count > 0 Then Return True
        Await ShowMessageAsync("請先加入術科 PDF 或 Word 檔案。")
        Return False
    End Function

    Private Function GetOptions() As ConversionOptions
        Return New ConversionOptions() With {
            .Files = _files.ToList(),
            .OutputRoot = OutputPath,
            .Dpi = CInt(If(numDpi.Value, 150D)),
            .SubFolder = chkSubFolder.IsChecked.GetValueOrDefault()}
    End Function

    ''' <summary>執行轉換或辨識；期間停用其他按鈕，並可以取消</summary>
    Private Async Function RunBusyAsync(Of T)(work As Func(Of CancellationToken, Task(Of T))) As Task(Of T)
        txtLog.Text = ""
        progress.Maximum = _files.Count
        progress.Value = 0
        _cancel = New CancellationTokenSource()
        SetBusy(True)
        Try
            Return Await work(_cancel.Token)
        Finally
            _cancel.Dispose()
            _cancel = Nothing
            SetBusy(False)
        End Try
    End Function

    ' ===== 預覽與調整 =====

    Private Async Sub btnPreview_Click(sender As Object, e As RoutedEventArgs) Handles btnPreview.Click
        If Not Await HasFilesAsync() Then Return
        Dim options = GetOptions()
        Dim files = Await RunBusyAsync(Function(token) _converter.PreviewAsync(options, token))
        If _closeWhenStopped Then
            Close()
        ElseIf files IsNot Nothing AndAlso files.Count > 0 Then
            viewSettings.IsVisible = False
            pnlHome.IsVisible = False
            viewPreview.IsVisible = True
            viewPreview.ShowFiles(files)
            viewPreview.Focus()
        End If
    End Sub

    Private Sub viewPreview_Closed() Handles viewPreview.Closed
        viewPreview.IsVisible = False
        viewPreview.Clear()
        pnlHome.IsVisible = True
        btnPreview.Focus()
    End Sub

    Private Async Sub viewPreview_ExportRequested() Handles viewPreview.ExportRequested
        viewPreview_Closed()
        Await ConvertAsync()
    End Sub

    Private Sub btnCancel_Click(sender As Object, e As RoutedEventArgs) Handles btnCancel.Click
        CancelConversion()
    End Sub

    Private Sub CancelConversion()
        btnCancel.IsEnabled = False
        btnCancel.Content = "正在取消…"
        _cancel.Cancel()
    End Sub

    Private Async Sub SetBusy(busy As Boolean)
        For Each c In New Control() {pnlFileButtons, pnlOptions, txtOut, btnBrowseOut, btnStart, btnPreview}
            c.IsEnabled = Not busy
        Next
        Cursor = If(busy, New Cursor(StandardCursorType.AppStarting), Cursor.Default)
        btnStart.IsVisible = Not busy
        btnCancel.IsVisible = busy
        btnCancel.Content = "取消轉換"
        btnCancel.IsEnabled = False
        If Not busy Then Return
        ' 兩顆按鈕在同一個位置，稍後才能按，避免連按兩下「開始轉換」變成取消
        Dim current = _cancel
        Await Task.Delay(600)
        If current Is _cancel AndAlso Not current.IsCancellationRequested Then btnCancel.IsEnabled = True
    End Sub

    Private Sub AppendLog(msg As String)
        txtLog.Text &= msg & Environment.NewLine
        txtLog.CaretIndex = txtLog.Text.Length   ' 捲動到最後一行
    End Sub

    ''' <summary>
    ''' 簡單的訊息視窗（Avalonia 沒有內建 MessageBox）。按 okText 傳回 True；
    ''' 有 cancelText 時多一顆按鈕（也是預設按鈕），按它、按 Esc 或關閉視窗都傳回 False。
    ''' </summary>
    Private Async Function ShowMessageAsync(message As String, Optional okText As String = "確定", Optional cancelText As String = "") As Task(Of Boolean)
        Dim ok As New Button() With {
            .Content = okText, .IsDefault = cancelText = "", .IsCancel = cancelText = "", .MinWidth = 80,
            .HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center}
        Dim panel As New StackPanel() With {.Margin = New Avalonia.Thickness(20), .Spacing = 16}
        panel.Children.Add(New TextBlock() With {.Text = message, .TextWrapping = Avalonia.Media.TextWrapping.Wrap})
        Dim buttons As New StackPanel() With {
            .Orientation = Avalonia.Layout.Orientation.Horizontal, .Spacing = 8,
            .HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right}
        buttons.Children.Add(ok)
        panel.Children.Add(buttons)
        Dim dialog As New Window() With {
            .Title = Title, .Content = panel, .FontFamily = FontFamily,
            .SizeToContent = SizeToContent.WidthAndHeight, .MinWidth = 280, .MaxWidth = 480,
            .CanResize = False, .ShowInTaskbar = False,
            .WindowStartupLocation = WindowStartupLocation.CenterOwner}
        AddHandler ok.Click, Sub() dialog.Close(True)
        If cancelText <> "" Then
            Dim cancel As New Button() With {
                .Content = cancelText, .IsDefault = True, .IsCancel = True, .MinWidth = 80,
                .HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center}
            AddHandler cancel.Click, Sub() dialog.Close(False)
            buttons.Children.Add(cancel)
        End If
        Return Await dialog.ShowDialog(Of Boolean)(Me)
    End Function

End Class
