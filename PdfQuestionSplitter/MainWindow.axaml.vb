Imports System.Collections.ObjectModel
Imports System.IO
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
    Private WithEvents btnOpenOut As Button
    Private WithEvents btnDownload As Button
    Private WithEvents btnDismiss As Button
    Private WithEvents btnCheckUpdate As Button
    Private WithEvents mnuThemeSystem As MenuItem
    Private WithEvents mnuThemeLight As MenuItem
    Private WithEvents mnuThemeDark As MenuItem
    Private ReadOnly pnlUpdate As Border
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
    Private _busy As Boolean = False      ' 轉換中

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
        btnOpenOut = Me.FindControl(Of Button)("btnOpenOut")
        btnDownload = Me.FindControl(Of Button)("btnDownload")
        btnDismiss = Me.FindControl(Of Button)("btnDismiss")
        btnCheckUpdate = Me.FindControl(Of Button)("btnCheckUpdate")
        mnuThemeSystem = Me.FindControl(Of MenuItem)("mnuThemeSystem")
        mnuThemeLight = Me.FindControl(Of MenuItem)("mnuThemeLight")
        mnuThemeDark = Me.FindControl(Of MenuItem)("mnuThemeDark")
        pnlUpdate = Me.FindControl(Of Border)("pnlUpdate")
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

        lblVersion.Text = $"版本 {UpdateChecker.CurrentVersion}"
        ApplyTheme()
        lstFiles.ItemsSource = _files
        DragDrop.AddDragOverHandler(lstFiles, AddressOf lstFiles_DragOver)
        DragDrop.AddDropHandler(lstFiles, AddressOf lstFiles_Drop)
        If startupMessage <> "" Then AppendLog(startupMessage)
    End Sub

    ' 轉換中關閉視窗會中斷輸出，所以先擋下來（系統關機時不擋）
    Private Async Sub MainWindow_Closing(sender As Object, e As WindowClosingEventArgs) Handles Me.Closing
        If _busy AndAlso e.CloseReason <> WindowCloseReason.OSShutdown Then
            e.Cancel = True
            Await ShowMessageAsync("正在轉換中，請等待完成後再關閉。")
        End If
    End Sub

    ' ===== 依視窗大小調整版面 =====

    Private Const NarrowWidth As Double = 580       ' 比這個窄時，按鈕改排到清單下方
    Private Const TwoColumnWidth As Double = 440    ' 比這個窄時，按鈕排成兩列
    Private Const WideContentHeight As Double = 460    ' 內容至少要有的高度，不夠時捲動
    Private Const NarrowContentHeight As Double = 520

    Private Sub scroll_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles scroll.SizeChanged
        Dim width = e.NewSize.Width
        Dim narrow = width < NarrowWidth
        DockPanel.SetDock(pnlFileButtons, If(narrow, Dock.Bottom, Dock.Right))
        pnlFileButtons.Columns = If(Not narrow, 1, If(width < TwoColumnWidth, 2, 4))

        ' 清單那一列至少要放得下按鈕，紀錄區至少留幾行
        grdMain.RowDefinitions(1).MinHeight = If(Not narrow, 155, If(width < TwoColumnWidth, 170, 130))
        grdMain.RowDefinitions(6).MinHeight = 90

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

    Private Sub mnuTheme_Click(sender As Object, e As RoutedEventArgs) Handles mnuThemeSystem.Click, mnuThemeLight.Click, mnuThemeDark.Click
        _settings.Theme = CStr(DirectCast(sender, MenuItem).Tag)
        ApplyTheme()
        _settings.Save()
    End Sub

    ''' <summary>套用外觀設定（對整個程式，訊息視窗也會一起變），並勾選對應的選項</summary>
    Private Sub ApplyTheme()
        Dim theme = ThemeVariant.Default   ' 跟隨系統
        Dim item = mnuThemeSystem
        Select Case _settings.Theme
            Case "Light" : theme = ThemeVariant.Light : item = mnuThemeLight
            Case "Dark" : theme = ThemeVariant.Dark : item = mnuThemeDark
        End Select
        Avalonia.Application.Current.RequestedThemeVariant = theme
        item.IsChecked = True
    End Sub

    ' ===== 檢查更新 =====

    ' 開啟程式時自動檢查；沒有網路等失敗情況不打擾使用者
    Private Async Sub MainWindow_Opened(sender As Object, e As EventArgs) Handles Me.Opened
        FitToScreen()
        Await CheckUpdateAsync(manual:=False)
    End Sub

    Private Async Sub btnCheckUpdate_Click(sender As Object, e As RoutedEventArgs) Handles btnCheckUpdate.Click
        Await CheckUpdateAsync(manual:=True)
    End Sub

    Private Async Function CheckUpdateAsync(manual As Boolean) As Task
        Dim current = $"版本 {UpdateChecker.CurrentVersion}"
        btnCheckUpdate.IsEnabled = False
        If manual Then lblVersion.Text = current & "（檢查中…）"
        Try
            Dim newer = Await UpdateChecker.FindNewerVersionAsync()
            If newer IsNot Nothing Then
                lblUpdate.Text = $"有新版本 {newer} 可以下載（目前是 {UpdateChecker.CurrentVersion}）"
                pnlUpdate.IsVisible = True
                lblVersion.Text = current
            Else
                lblVersion.Text = current & "（已是最新版）"
            End If
        Catch ex As Exception
            lblVersion.Text = If(manual, current & "（無法檢查更新，請確認網路連線）", current)
        Finally
            btnCheckUpdate.IsEnabled = True
        End Try
    End Function

    Private Async Sub btnDownload_Click(sender As Object, e As RoutedEventArgs) Handles btnDownload.Click
        Await Launcher.LaunchUriAsync(UpdateChecker.DownloadPage)
    End Sub

    Private Sub btnDismiss_Click(sender As Object, e As RoutedEventArgs) Handles btnDismiss.Click
        pnlUpdate.IsVisible = False
    End Sub

    ' ===== 加入 / 移除 PDF =====

    Private Async Sub btnAddFiles_Click(sender As Object, e As RoutedEventArgs) Handles btnAddFiles.Click
        Dim picked = Await StorageProvider.OpenFilePickerAsync(New FilePickerOpenOptions() With {
            .Title = "選擇術科 PDF 檔案",
            .AllowMultiple = True,
            .FileTypeFilter = {FilePickerFileTypes.Pdf}})
        AddFiles(LocalPaths(picked))
    End Sub

    Private Async Sub btnAddFolder_Click(sender As Object, e As RoutedEventArgs) Handles btnAddFolder.Click
        Dim folder = Await PickFolderAsync("選擇含有術科 PDF 的資料夾（會加入資料夾內所有 PDF）", "")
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
        Dim accept = Not _busy AndAlso e.DataTransfer.Contains(DataFormat.File)
        e.DragEffects = If(accept, DragDropEffects.Copy, DragDropEffects.None)
    End Sub

    Private Sub lstFiles_Drop(sender As Object, e As DragEventArgs)
        If _busy Then Return
        Dim items = e.DataTransfer.TryGetFiles()
        If items IsNot Nothing Then AddFiles(LocalPaths(items))
    End Sub

    Private Sub AddFiles(paths As IEnumerable(Of String))
        Try
            For Each f In PdfFiles.Collect(paths)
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
        If _files.Count = 0 Then
            Await ShowMessageAsync("請先加入術科 PDF 檔案。")
            Return
        End If
        If OutputPath = "" Then
            Await BrowseOutputAsync()
            If OutputPath = "" Then Return
        End If

        Dim options As New ConversionOptions() With {
            .Files = _files.ToList(),
            .OutputRoot = OutputPath,
            .Dpi = CInt(If(numDpi.Value, 150D)),
            .SubFolder = chkSubFolder.IsChecked.GetValueOrDefault()}
        Dim converter As New Converter() With {
            .Log = Sub(msg) Dispatcher.UIThread.Post(Sub() AppendLog(msg)),
            .FileCompleted = Sub(n) Dispatcher.UIThread.Post(Sub() progress.Value = n)}

        txtLog.Text = ""
        progress.Maximum = options.Files.Count
        progress.Value = 0
        SetBusy(True)
        Dim result As ConversionResult
        Try
            result = Await converter.RunAsync(options)
        Finally
            SetBusy(False)
        End Try
        If result.OutputError <> "" Then Await ShowMessageAsync("無法建立輸出資料夾：" & result.OutputError)
    End Sub

    Private Sub SetBusy(busy As Boolean)
        _busy = busy
        For Each c In New Control() {pnlFileButtons, pnlOptions, txtOut, btnBrowseOut, btnStart}
            c.IsEnabled = Not busy
        Next
        Cursor = If(busy, New Cursor(StandardCursorType.AppStarting), Cursor.Default)
    End Sub

    Private Sub AppendLog(msg As String)
        txtLog.Text &= msg & Environment.NewLine
        txtLog.CaretIndex = txtLog.Text.Length   ' 捲動到最後一行
    End Sub

    ''' <summary>簡單的訊息視窗（Avalonia 沒有內建 MessageBox）</summary>
    Private Async Function ShowMessageAsync(message As String) As Task
        Dim ok As New Button() With {
            .Content = "確定", .IsDefault = True, .IsCancel = True, .MinWidth = 80,
            .HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            .HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center}
        Dim panel As New StackPanel() With {.Margin = New Avalonia.Thickness(20), .Spacing = 16}
        panel.Children.Add(New TextBlock() With {.Text = message, .TextWrapping = Avalonia.Media.TextWrapping.Wrap})
        panel.Children.Add(ok)
        Dim dialog As New Window() With {
            .Title = Title, .Content = panel, .FontFamily = FontFamily,
            .SizeToContent = SizeToContent.WidthAndHeight, .MinWidth = 280, .MaxWidth = 480,
            .CanResize = False, .ShowInTaskbar = False,
            .WindowStartupLocation = WindowStartupLocation.CenterOwner}
        AddHandler ok.Click, Sub() dialog.Close()
        Await dialog.ShowDialog(Me)
    End Function

End Class
