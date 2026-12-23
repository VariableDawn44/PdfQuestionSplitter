Imports Avalonia
Imports Avalonia.Automation
Imports Avalonia.Controls
Imports Avalonia.Controls.Shapes
Imports Avalonia.Input
Imports Avalonia.Media
Imports Avalonia.Media.Imaging
Imports Avalonia.Threading
Imports Avalonia.VisualTree

''' <summary>顯示整份試題的頁面，並在每題開始的位置畫一條可以拖曳的切割線</summary>
Public Class CutEditor
    Inherits Canvas

    Private Const PageGap As Double = 10
    Private Const LineHeight As Double = 26   ' 可以按住拖曳的高度
    Private Shared ReadOnly DimBrush As New SolidColorBrush(Color.FromArgb(150, 110, 110, 110))
    Private Shared ReadOnly LineBrush As New SolidColorBrush(Color.FromRgb(200, 30, 30))
    Private Shared ReadOnly SelectedBrush As New SolidColorBrush(Color.FromRgb(0, 95, 184))

    Private _plan As ExamPlan
    Private ReadOnly _images As New List(Of Image)
    Private ReadOnly _dims As New List(Of Rectangle)
    Private ReadOnly _lines As New Dictionary(Of Question, Panel)
    Private _scale As Double = 1
    Private _selected As Question

    Private _dragging As Question
    Private _dragOffset As Double
    Private _dragPoint As Point           ' 相對於捲動區
    Private WithEvents _scrollTimer As New DispatcherTimer() With {.Interval = TimeSpan.FromMilliseconds(30)}

    ''' <summary>使用者點選或開始拖曳切割線</summary>
    Public Event QuestionSelected(q As Question)
    ''' <summary>切割線移動完成</summary>
    Public Event QuestionMoved()

    Public Sub New()
        ClipToBounds = True
    End Sub

    Private ReadOnly Property Scroller As ScrollViewer
        Get
            Return Me.FindAncestorOfType(Of ScrollViewer)()
        End Get
    End Property

    ' ===== 顯示內容 =====

    ''' <summary>換一份試題；頁面圖片稍後用 SetImage 放進來</summary>
    Public Sub Show(plan As ExamPlan)
        _dragging = Nothing
        _scrollTimer.Stop()
        _selected = Nothing
        Children.Clear()
        _lines.Clear()
        _dims.Clear()
        For Each img In _images
            Dim old = TryCast(img.Source, IDisposable)
            img.Source = Nothing
            old?.Dispose()
        Next
        _images.Clear()
        _plan = plan
        If plan Is Nothing Then Return
        For i = 0 To plan.Pages.Count - 1
            Dim back As New Rectangle() With {.Fill = Brushes.White}
            Dim img As New Image() With {.Stretch = Stretch.Fill, .IsHitTestVisible = False}
            RenderOptions.SetBitmapInterpolationMode(img, BitmapInterpolationMode.HighQuality)
            AutomationProperties.SetName(img, $"第 {i + 1} 頁")
            _images.Add(img)
            Children.Add(back)
            Children.Add(img)
        Next
        RefreshQuestions()
    End Sub

    Public Sub SetImage(pageIndex As Integer, source As Bitmap)
        _images(pageIndex).Source = source
    End Sub

    ''' <summary>題目新增、刪除或修改後重畫切割線</summary>
    Public Sub RefreshQuestions()
        For Each line In _lines.Values
            Children.Remove(line)
        Next
        _lines.Clear()
        For Each q In _plan.Questions
            Dim line = CreateLine(q)
            _lines.Add(q, line)
            Children.Add(line)
        Next
        If _selected IsNot Nothing AndAlso Not _lines.ContainsKey(_selected) Then _selected = Nothing
        UpdateColors()
        Relayout()
    End Sub

    Public Sub SetSelected(q As Question, scrollTo As Boolean)
        _selected = q
        UpdateColors()
        If q Is Nothing OrElse Not scrollTo OrElse Scroller Is Nothing Then Return
        ' 版面還沒排好時（剛顯示頁面）等一下再捲動
        Dispatcher.UIThread.Post(
            Sub()
                If _plan Is Nothing OrElse Not _lines.ContainsKey(q) Then Return
                Scroller.Offset = New Vector(Scroller.Offset.X, Math.Max(0, YOf(q.PageIndex, q.Top) - 40))
            End Sub, DispatcherPriority.Background)
    End Sub

    ''' <summary>目前畫面中央在整份試題中的位置</summary>
    Public Function VisibleCenter() As Integer
        Return PositionAt(Scroller.Offset.Y + Math.Min(Scroller.Viewport.Height, Height) / 2)
    End Function

    Private Function CreateLine(q As Question) As Panel
        Dim label As New Border() With {
            .CornerRadius = New CornerRadius(4), .Padding = New Thickness(8, 1), .Margin = New Thickness(0, 0, 4, 0),
            .HorizontalAlignment = Layout.HorizontalAlignment.Right, .VerticalAlignment = Layout.VerticalAlignment.Center,
            .Child = New TextBlock() With {
                .Foreground = Brushes.White, .FontSize = 13, .TextTrimming = TextTrimming.CharacterEllipsis,
                .Text = $"↕ Q{q.Number} {q.Title}" & If(q.Included, "", "（不輸出）")}}
        Dim line As New Panel() With {
            .Height = LineHeight, .Background = Brushes.Transparent, .Focusable = True,
            .Cursor = New Cursor(StandardCursorType.SizeNorthSouth), .Tag = q}
        line.Children.Add(New Rectangle() With {.Height = 2, .VerticalAlignment = Layout.VerticalAlignment.Center})
        line.Children.Add(label)
        AutomationProperties.SetName(line, $"第 {q.Number} 題的切割線")
        AddHandler line.PointerPressed, AddressOf Line_PointerPressed
        AddHandler line.PointerMoved, AddressOf Line_PointerMoved
        AddHandler line.PointerReleased, Sub() EndDrag()
        AddHandler line.PointerCaptureLost, Sub() EndDrag()
        AddHandler line.KeyDown, AddressOf Line_KeyDown
        AddHandler line.GotFocus,
            Sub()
                If _selected IsNot q Then RaiseEvent QuestionSelected(q)
            End Sub
        Return line
    End Function

    Private Sub UpdateColors()
        For Each pair In _lines
            Dim brush = If(pair.Key Is _selected, SelectedBrush, LineBrush)
            DirectCast(pair.Value.Children(0), Rectangle).Fill = brush
            DirectCast(pair.Value.Children(1), Border).Background = brush
            pair.Value.ZIndex = If(pair.Key Is _selected, 2, 1)
        Next
    End Sub

    ' ===== 排版 =====

    ''' <summary>依寬度縮放頁面</summary>
    Public Sub SetPageWidth(value As Double)
        If _plan Is Nothing OrElse value <= 0 Then Return
        Dim newScale = value / _plan.Pages.Max(Function(p) p.Width)
        If Math.Abs(newScale - _scale) < 0.0001 AndAlso Not Double.IsNaN(Height) AndAlso Width = value Then Return
        ' 縮放後仍看著同一個位置
        Dim top = If(Double.IsNaN(Height) OrElse Scroller Is Nothing, 0, PositionAt(Scroller.Offset.Y))
        Dim atTop = Scroller Is Nothing OrElse Scroller.Offset.Y <= 0
        _scale = newScale
        Width = value
        Relayout()
        If Not atTop Then
            Dim y = YOf(top)
            Dispatcher.UIThread.Post(Sub() Scroller.Offset = New Vector(Scroller.Offset.X, y), DispatcherPriority.Background)
        End If
    End Sub

    Private Sub Relayout()
        If _plan Is Nothing OrElse Double.IsNaN(Width) Then Return
        For i = 0 To _plan.Pages.Count - 1
            For Each c In {Children(i * 2), Children(i * 2 + 1)}
                c.Width = _plan.Pages(i).Width * _scale
                c.Height = _plan.Pages(i).Height * _scale
                SetTop(c, YOf(i, 0))
            Next
        Next
        Height = YOf(_plan.Pages.Count - 1, _plan.Pages.Last().Height)
        LayoutQuestions()
    End Sub

    Private Sub LayoutQuestions()
        For Each pair In _lines
            pair.Value.Width = Width
            DirectCast(pair.Value.Children(1), Border).MaxWidth = Math.Max(60, Width * 0.6)
            SetTop(pair.Value, YOf(pair.Key.PageIndex, pair.Key.Top) - LineHeight / 2)
        Next

        ' 不會輸出的範圍：第一題之前、設為不輸出的題目、頁碼
        For Each r In _dims
            Children.Remove(r)
        Next
        _dims.Clear()
        If _plan.Questions.Count = 0 Then Return
        For i = 0 To _plan.Pages.Count - 1
            Dim page = _plan.Pages(i)
            Dim bottom = Math.Min(page.ContentBottom, page.Height)
            AddDim(i, 0, page.ContentTop)
            AddDim(i, bottom, page.Height)
            Dim y = page.ContentTop
            Dim pageIndex = i
            Dim active = _plan.Questions.LastOrDefault(Function(q) q.PageIndex < pageIndex)
            For Each q In _plan.Questions.Where(Function(x) x.PageIndex = pageIndex)
                If active Is Nothing OrElse Not active.Included Then AddDim(i, y, Math.Min(q.Top, bottom))
                y = Math.Max(y, q.Top)
                active = q
            Next
            If active Is Nothing OrElse Not active.Included Then AddDim(i, y, bottom)
        Next
    End Sub

    Private Sub AddDim(pageIndex As Integer, top As Integer, bottom As Integer)
        If bottom <= top Then Return
        Dim r As New Rectangle() With {
            .Fill = DimBrush, .IsHitTestVisible = False,
            .Width = _plan.Pages(pageIndex).Width * _scale, .Height = (bottom - top) * _scale}
        SetTop(r, YOf(pageIndex, top))
        _dims.Add(r)
        Children.Add(r)
    End Sub

    Private Function YOf(pageIndex As Integer, top As Integer) As Double
        Return _plan.PositionOf(pageIndex, top) * _scale + pageIndex * PageGap
    End Function

    Private Function YOf(position As Integer) As Double
        Dim page = 0
        While page < _plan.Pages.Count - 1 AndAlso position >= _plan.Pages(page).Height
            position -= _plan.Pages(page).Height
            page += 1
        End While
        Return YOf(page, position)
    End Function

    Private Function PositionAt(y As Double) As Integer
        For i = 0 To _plan.Pages.Count - 1
            Dim pageHeight = _plan.Pages(i).Height
            If y < pageHeight * _scale OrElse i = _plan.Pages.Count - 1 Then
                Return _plan.PositionOf(i, CInt(Math.Clamp(y / _scale, 0, pageHeight)))
            End If
            y = Math.Max(0, y - pageHeight * _scale - PageGap)
        Next
        Return 0
    End Function

    ' ===== 拖曳與鍵盤 =====

    Private Sub Line_PointerPressed(sender As Object, e As PointerPressedEventArgs)
        If Not e.GetCurrentPoint(Me).Properties.IsLeftButtonPressed Then Return
        Dim line = DirectCast(sender, Panel)
        Dim q = DirectCast(line.Tag, Question)
        e.Handled = True
        e.PreventGestureRecognition()   ' 觸控時拖曳切割線，而不是捲動
        e.Pointer.Capture(line)
        line.Focus()
        _dragOffset = e.GetPosition(Me).Y - YOf(q.PageIndex, q.Top)
        _dragPoint = e.GetPosition(Scroller)
        _dragging = q
    End Sub

    Private Sub Line_PointerMoved(sender As Object, e As PointerEventArgs)
        If _dragging Is Nothing Then Return
        Dim p = e.GetPosition(Scroller)
        ' 只是點一下（手有點晃動）時不移動，也不捲動
        If Not _scrollTimer.IsEnabled AndAlso Math.Abs(p.Y - _dragPoint.Y) < 3 Then Return
        _dragPoint = p
        _scrollTimer.Start()
        DragTo(e.GetPosition(Me).Y)
    End Sub

    Private Sub DragTo(y As Double)
        _plan.MoveTo(_dragging, PositionAt(y - _dragOffset))
        LayoutQuestions()
    End Sub

    ' 拖曳到上下邊緣時自動捲動，才能移到其他頁
    Private Sub _scrollTimer_Tick(sender As Object, e As EventArgs) Handles _scrollTimer.Tick
        If _dragging Is Nothing OrElse Scroller Is Nothing Then Return
        Const edge = 36
        Dim over = If(_dragPoint.Y < edge, _dragPoint.Y - edge, Math.Max(0, _dragPoint.Y - (Scroller.Viewport.Height - edge)))
        If over = 0 Then Return
        Dim limit = Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height)
        Dim y = Math.Clamp(Scroller.Offset.Y + Math.Clamp(over, -edge, edge) * 0.5, 0, limit)
        If y = Scroller.Offset.Y Then Return
        Scroller.Offset = New Vector(Scroller.Offset.X, y)
        DragTo(_dragPoint.Y + y)
    End Sub

    Private Sub EndDrag()
        If _dragging Is Nothing Then Return
        Dim q = _dragging
        _dragging = Nothing
        If Not _scrollTimer.IsEnabled Then Return   ' 沒有移動
        _scrollTimer.Stop()
        _plan.SnapToBlank(q)
        LayoutQuestions()
        RaiseEvent QuestionMoved()
    End Sub

    Private Sub Line_KeyDown(sender As Object, e As KeyEventArgs)
        If e.Key <> Key.Up AndAlso e.Key <> Key.Down Then Return
        Dim q = DirectCast(DirectCast(sender, Panel).Tag, Question)
        Dim distance = Math.Max(1, _plan.Dpi \ If(e.KeyModifiers.HasFlag(KeyModifiers.Shift), 5, 50))
        _plan.MoveTo(q, _plan.PositionOf(q) + If(e.Key = Key.Up, -distance, distance))
        LayoutQuestions()
        e.Handled = True
        RaiseEvent QuestionMoved()
    End Sub

End Class
