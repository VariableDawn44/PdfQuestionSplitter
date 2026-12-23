''' <summary>一題的題號、名稱與開始位置；結束位置就是下一題的開始位置</summary>
Public Class Question
    Public Property Number As Integer
    Public Property Title As String = ""
    Public Property PageIndex As Integer
    ''' <summary>在這一頁上的開始位置（像素，解析度與 ExamPlan.Dpi 相同）</summary>
    Public Property Top As Integer
    ''' <summary>False 時不輸出這一題的圖片</summary>
    Public Property Included As Boolean = True

    Public Function Clone() As Question
        Return DirectCast(MemberwiseClone(), Question)
    End Function
End Class

''' <summary>一頁的大小與內容範圍（像素）</summary>
Public Class PageInfo
    Public Property Width As Integer
    Public Property Height As Integer
    ''' <summary>扣除頁首頁碼後的內容上緣</summary>
    Public Property ContentTop As Integer
    ''' <summary>扣除頁尾頁碼後的內容下緣</summary>
    Public Property ContentBottom As Integer
    ''' <summary>每一列有沒有內容</summary>
    Public Property InkRows As Boolean()
End Class

''' <summary>一份試題的切割方式：先由程式辨識，再讓使用者在預覽頁面調整</summary>
Public Class ExamPlan
    Private ReadOnly _original As List(Of Question)
    Private _questions As List(Of Question)

    Public Sub New(dpi As Integer, pages As List(Of PageInfo), questions As IEnumerable(Of Question))
        Me.Dpi = dpi
        Me.Pages = pages
        _original = questions.Select(Function(q) q.Clone()).ToList()
        Reset()
    End Sub

    Public ReadOnly Property Dpi As Integer
    Public ReadOnly Property Pages As List(Of PageInfo)

    ''' <summary>依位置排列的題目；沒有題目時每頁輸出一張圖片</summary>
    Public ReadOnly Property Questions As IReadOnlyList(Of Question)
        Get
            Return _questions
        End Get
    End Property

    ''' <summary>使用者是否調整過</summary>
    Public ReadOnly Property IsModified As Boolean
        Get
            Return _questions.Count <> _original.Count OrElse
                _questions.Zip(_original).Any(Function(x) x.First.Number <> x.Second.Number OrElse x.First.Title <> x.Second.Title OrElse
                    x.First.PageIndex <> x.Second.PageIndex OrElse x.First.Top <> x.Second.Top OrElse Not x.First.Included)
        End Get
    End Property

    ''' <summary>還原成程式辨識的結果</summary>
    Public Sub Reset()
        _questions = _original.Select(Function(q) q.Clone()).ToList()
    End Sub

    Public Sub Remove(q As Question)
        _questions.Remove(q)
    End Sub

    ''' <summary>在指定位置新增一題，題號接續前一題；離其他題太近、放不下時傳回 Nothing</summary>
    Public Function Add(position As Integer) As Question
        Dim index = _questions.FindIndex(Function(x) PositionOf(x) > position)
        If index < 0 Then index = _questions.Count
        Dim low = If(index > 0, PositionOf(_questions(index - 1)) + MinGap, 0)
        Dim high = If(index < _questions.Count, PositionOf(_questions(index)), TotalHeight) - MinGap
        If low > high Then Return Nothing
        Dim q As New Question() With {.Number = If(index > 0, _questions(index - 1).Number + 1, 1)}
        _questions.Insert(index, q)
        MoveTo(q, position)
        SnapToBlank(q)
        Return q
    End Function

    ' ===== 位置：把所有頁面由上往下接起來計算 =====

    ''' <summary>兩題的開始位置至少要相隔的距離</summary>
    Private ReadOnly Property MinGap As Integer
        Get
            Return Dpi \ 5
        End Get
    End Property

    Private ReadOnly Property TotalHeight As Integer
        Get
            Return Pages.Sum(Function(p) p.Height)
        End Get
    End Property

    Public Function PositionOf(q As Question) As Integer
        Return PositionOf(q.PageIndex, q.Top)
    End Function

    Public Function PositionOf(pageIndex As Integer, top As Integer) As Integer
        Return Pages.Take(pageIndex).Sum(Function(p) p.Height) + top
    End Function

    ''' <summary>移動一題的開始位置，但不能越過前後的題目</summary>
    Public Sub MoveTo(q As Question, position As Integer)
        Dim index = _questions.IndexOf(q)
        Dim low = If(index > 0, PositionOf(_questions(index - 1)) + MinGap, 0)
        Dim high = If(index < _questions.Count - 1, PositionOf(_questions(index + 1)), TotalHeight) - MinGap
        If low > high Then Return   ' 前後已經沒有空間
        position = Math.Clamp(position, low, high)
        Dim page = 0
        While page < Pages.Count - 1 AndAlso position >= Pages(page).Height
            position -= Pages(page).Height
            page += 1
        End While
        q.PageIndex = page
        q.Top = position
    End Sub

    ''' <summary>切割位置落在文字上時，移到最近的空白列，才不會把字切成兩半</summary>
    Public Sub SnapToBlank(q As Question)
        Dim rows = Pages(q.PageIndex).InkRows
        If q.Top >= rows.Length OrElse Not rows(q.Top) Then Return
        For distance = 1 To CInt(Dpi * 0.15)
            For Each y In {q.Top - distance, q.Top + distance}
                If y >= 0 AndAlso y < rows.Length AndAlso Not rows(y) Then
                    MoveTo(q, PositionOf(q.PageIndex, y))
                    Return
                End If
            Next
        Next
    End Sub

End Class
