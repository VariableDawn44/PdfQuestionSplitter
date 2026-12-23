Imports System.Threading
Imports Avalonia
Imports Avalonia.Automation
Imports Avalonia.Controls
Imports Avalonia.Interactivity
Imports Avalonia.Markup.Xaml
Imports Avalonia.Media.Imaging
Imports Avalonia.Platform
Imports Avalonia.Threading
Imports PDFtoImage
Imports SkiaSharp

''' <summary>預覽與調整頁面：檢查每題的範圍、修改題號與名稱，再輸出圖片</summary>
Public Class PreviewView
    Inherits UserControl

    Private WithEvents btnBack As Button
    Private WithEvents btnExport As Button
    Private WithEvents cmbFiles As ComboBox
    Private WithEvents btnAdd As Button
    Private WithEvents btnReset As Button
    Private WithEvents btnZoomIn As Button
    Private WithEvents btnZoomOut As Button
    Private WithEvents scrollBody As ScrollViewer
    Private ReadOnly grdBody As Grid
    Private WithEvents scrollPages As ScrollViewer
    Private WithEvents editor As CutEditor
    Private ReadOnly pnlPages As Control
    Private ReadOnly lstQuestions As StackPanel
    Private ReadOnly lblNote As TextBlock
    Private ReadOnly lblPages As TextBlock

    Private Const NarrowWidth As Double = 580   ' 比這個窄時，題目清單改排到頁面上方
    Private Shared ReadOnly ZoomLevels As Double() = {1, 1.5, 2, 3}
    Private _zoom As Integer = 0
    Private _file As PreviewFile
    Private _render As CancellationTokenSource

    ''' <summary>按「返回」</summary>
    Public Event Closed()
    ''' <summary>按「輸出圖片」</summary>
    Public Event ExportRequested()

    Public Sub New()
        AvaloniaXamlLoader.Load(Me)
        btnBack = Me.FindControl(Of Button)("btnBack")
        btnExport = Me.FindControl(Of Button)("btnExport")
        cmbFiles = Me.FindControl(Of ComboBox)("cmbFiles")
        btnAdd = Me.FindControl(Of Button)("btnAdd")
        btnReset = Me.FindControl(Of Button)("btnReset")
        btnZoomIn = Me.FindControl(Of Button)("btnZoomIn")
        btnZoomOut = Me.FindControl(Of Button)("btnZoomOut")
        pnlPages = Me.FindControl(Of Control)("pnlPages")
        lstQuestions = Me.FindControl(Of StackPanel)("lstQuestions")
        lblNote = Me.FindControl(Of TextBlock)("lblNote")
        lblPages = Me.FindControl(Of TextBlock)("lblPages")
        scrollPages = Me.FindControl(Of ScrollViewer)("scrollPages")
        editor = Me.FindControl(Of CutEditor)("editor")
        scrollBody = Me.FindControl(Of ScrollViewer)("scrollBody")
        grdBody = Me.FindControl(Of Grid)("grdBody")
        UpdateZoomButtons()
    End Sub

    Public Sub ShowFiles(files As List(Of PreviewFile))
        cmbFiles.ItemsSource = files
        cmbFiles.SelectedIndex = 0
    End Sub

    ''' <summary>離開頁面時釋放頁面圖片</summary>
    Public Sub Clear()
        cmbFiles.ItemsSource = Nothing
        ShowFile(Nothing)
    End Sub

    Private Sub cmbFiles_SelectionChanged(sender As Object, e As SelectionChangedEventArgs) Handles cmbFiles.SelectionChanged
        ShowFile(TryCast(cmbFiles.SelectedItem, PreviewFile))
    End Sub

    Private Sub ShowFile(file As PreviewFile)
        If file Is _file Then Return
        _render?.Cancel()
        _render = Nothing
        _file = file
        editor.Show(file?.Plan)
        lstQuestions.Children.Clear()
        If file Is Nothing Then Return
        lblPages.Text = $"共 {file.Plan.Pages.Count} 頁"
        FitPages()
        scrollPages.Offset = New Vector(0, 0)
        RefreshList()
        If file.Plan.Questions.Count > 0 Then SelectQuestion(file.Plan.Questions(0))
        _render = New CancellationTokenSource()
        LoadImages(file, _render.Token)
    End Sub

    ' 在背景逐頁轉成圖片，先完成的先顯示
    Private Async Sub LoadImages(file As PreviewFile, token As CancellationToken)
        ' 頁數很多時降低解析度，避免用掉太多記憶體
        Dim dpi = If(file.Plan.Pages.Count > 40, 72, 130)
        Try
            Await Task.Run(
                Sub()
                    Dim index = 0
                    For Each image In Conversion.ToImages(file.Pdf, options:=New RenderOptions(Dpi:=dpi, BackgroundColor:=SKColors.White))
                        Using image
                            If token.IsCancellationRequested Then Return
                            Dim page = index
                            Dim bitmap As New Bitmap(PixelFormat.Bgra8888, AlphaFormat.Opaque, image.GetPixels(),
                                                     New PixelSize(image.Width, image.Height), New Vector(96, 96), image.RowBytes)
                            Dispatcher.UIThread.Post(
                                Sub()
                                    If token.IsCancellationRequested Then bitmap.Dispose() Else editor.SetImage(page, bitmap)
                                End Sub)
                        End Using
                        index += 1
                    Next
                End Sub)
        Catch ex As Exception
            If Not token.IsCancellationRequested Then lblPages.Text = "無法顯示頁面：" & ex.Message
        End Try
    End Sub

    ' ===== 題目清單 =====

    Private Sub RefreshList()
        lstQuestions.Children.Clear()
        For Each q In _file.Plan.Questions
            lstQuestions.Children.Add(CreateRow(q))
        Next
        UpdateNote()
    End Sub

    Private Sub UpdateNote()
        Dim questions = _file.Plan.Questions
        Dim count = questions.Where(Function(q) q.Included).Count()
        lblNote.Text = If(questions.Count = 0, "找不到題目標題，會每頁輸出一張圖片。可以按「新增題目」自行切割。", $"會輸出 {count} 張圖片")
        btnReset.IsEnabled = _file.Plan.IsModified
    End Sub

    Private Function CreateRow(q As Question) As Control
        Dim include As New CheckBox() With {.IsChecked = q.Included, .MinWidth = 0, .Tag = q}
        ToolTip.SetTip(include, "輸出這一題")
        Dim number As New TextBox() With {.Text = q.Number.ToString(), .MinWidth = 0, .Width = 44, .MaxLength = 2, .Tag = q}
        Dim title As New TextBox() With {.Text = q.Title, .MinWidth = 0, .MaxLength = 60, .PlaceholderText = "題目名稱", .Tag = q}
        Dim remove As New Button() With {.Content = "✕"}
        ToolTip.SetTip(remove, "刪除這一題，內容併入前一題")
        SetRowNames(q, include, number, title, remove)

        AddHandler include.IsCheckedChanged,
            Sub()
                q.Included = include.IsChecked.GetValueOrDefault()
                Changed()
            End Sub
        AddHandler number.TextChanged,
            Sub()
                Dim n As Integer
                If Not Integer.TryParse(number.Text, n) OrElse n < 1 OrElse n = q.Number Then Return
                q.Number = n
                SetRowNames(q, include, number, title, remove)
                Changed()
            End Sub
        AddHandler number.LostFocus, Sub() number.Text = q.Number.ToString()   ' 輸入的不是數字時還原
        AddHandler title.TextChanged,
            Sub()
                If If(title.Text, "") = q.Title Then Return
                q.Title = If(title.Text, "")
                Changed()
            End Sub
        AddHandler remove.Click,
            Sub()
                _file.Plan.Remove(q)
                RefreshList()
                editor.RefreshQuestions()
            End Sub

        Dim row As New Grid() With {.ColumnDefinitions = New ColumnDefinitions("Auto,Auto,*,Auto"), .ColumnSpacing = 6, .Tag = q}
        Dim column = 0
        For Each c In New Control() {include, number, title, remove}
            Grid.SetColumn(c, column)
            row.Children.Add(c)
            column += 1
        Next
        ' 點選或用 Tab 移到這一列時，頁面捲動到這一題
        AddHandler row.GotFocus, Sub() editor.SetSelected(q, scrollTo:=True)
        Return row
    End Function

    Private Shared Sub SetRowNames(q As Question, include As Control, number As Control, title As Control, remove As Control)
        AutomationProperties.SetName(include, $"輸出第 {q.Number} 題")
        AutomationProperties.SetName(number, $"第 {q.Number} 題的題號")
        AutomationProperties.SetName(title, $"第 {q.Number} 題的名稱")
        AutomationProperties.SetName(remove, $"刪除第 {q.Number} 題")
    End Sub

    Private Sub Changed()
        UpdateNote()
        editor.RefreshQuestions()
    End Sub

    Private Sub SelectQuestion(q As Question)
        editor.SetSelected(q, scrollTo:=False)
        lstQuestions.Children.FirstOrDefault(Function(r) r.Tag Is q)?.BringIntoView()
    End Sub

    Private Sub editor_QuestionSelected(q As Question) Handles editor.QuestionSelected
        SelectQuestion(q)
    End Sub

    Private Sub editor_QuestionMoved() Handles editor.QuestionMoved
        UpdateNote()
    End Sub

    Private Sub btnAdd_Click(sender As Object, e As RoutedEventArgs) Handles btnAdd.Click
        Dim q = _file.Plan.Add(editor.VisibleCenter())
        If q Is Nothing Then
            lblNote.Text = "這裡離其他切割線太近，請捲動到別的位置再新增。"
            Return
        End If
        RefreshList()
        editor.RefreshQuestions()
        SelectQuestion(q)
    End Sub

    Private Sub btnReset_Click(sender As Object, e As RoutedEventArgs) Handles btnReset.Click
        _file.Plan.Reset()
        RefreshList()
        editor.RefreshQuestions()
    End Sub

    ' ===== 版面 =====

    Private Sub scrollBody_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles scrollBody.SizeChanged
        Dim narrow = e.NewSize.Width < NarrowWidth
        grdBody.ColumnDefinitions = New ColumnDefinitions(If(narrow, "*", "2*,3*"))
        grdBody.RowDefinitions = New RowDefinitions(If(narrow, "2*,3*", "*"))
        grdBody.ColumnSpacing = 14
        grdBody.RowSpacing = 10
        Grid.SetColumn(pnlPages, If(narrow, 0, 1))
        Grid.SetRow(pnlPages, If(narrow, 1, 0))
        If Not narrow Then grdBody.ColumnDefinitions(0).MaxWidth = 420
        Dim minHeight = If(narrow, 460, 260)
        grdBody.Height = Math.Max(minHeight, e.NewSize.Height)
        ' 需要捲動時，右邊留空間給捲軸
        grdBody.Margin = New Thickness(0, 0, If(e.NewSize.Height < minHeight, 18, 0), 0)
    End Sub

    Private Sub scrollPages_SizeChanged(sender As Object, e As SizeChangedEventArgs) Handles scrollPages.SizeChanged
        FitPages()
    End Sub

    Private Sub FitPages()
        editor.SetPageWidth(Math.Floor((scrollPages.Bounds.Width - 18) * ZoomLevels(_zoom)))   ' 18：捲軸的寬度
    End Sub

    Private Sub btnZoomIn_Click(sender As Object, e As RoutedEventArgs) Handles btnZoomIn.Click
        SetZoom(_zoom + 1)
    End Sub

    Private Sub btnZoomOut_Click(sender As Object, e As RoutedEventArgs) Handles btnZoomOut.Click
        SetZoom(_zoom - 1)
    End Sub

    Private Sub SetZoom(level As Integer)
        _zoom = level
        UpdateZoomButtons()
        FitPages()
    End Sub

    Private Sub UpdateZoomButtons()
        btnZoomOut.IsEnabled = _zoom > 0
        btnZoomIn.IsEnabled = _zoom < ZoomLevels.Length - 1
    End Sub

    Private Sub btnBack_Click(sender As Object, e As RoutedEventArgs) Handles btnBack.Click
        RaiseEvent Closed()
    End Sub

    Private Sub btnExport_Click(sender As Object, e As RoutedEventArgs) Handles btnExport.Click
        RaiseEvent ExportRequested()
    End Sub

End Class
