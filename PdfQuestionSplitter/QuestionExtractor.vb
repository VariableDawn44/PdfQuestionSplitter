Imports System.IO
Imports System.Text.RegularExpressions
Imports System.Threading
Imports PDFtoImage
Imports SkiaSharp

''' <summary>
''' 將術科 PDF 依「試題1 / 題目二 / 第三題」等標題切割，每一題輸出成一張長圖片。
''' 使用 PDFium 轉圖並讀取 PDF 內建的文字；掃描檔等讀不到標題的檔案，改用作業系統內建的 OCR 辨識。
''' </summary>
Public Class QuestionExtractor

    ''' <summary>一頁的影像與辨識結果</summary>
    Private Class PageData
        Public Image As SKBitmap
        Public Gray As Byte()          ' 灰階值，用來找出有內容的範圍
        Public Width As Integer
        Public Height As Integer
        Public Lines As New List(Of OcrTextLine)
        Public FooterTop As Integer     ' 頁尾頁碼的上緣（由各頁位置判斷），沒有時是頁高
        Public ContentTop As Integer    ' 扣除頁首頁碼後的內容上緣
        Public ContentBottom As Integer ' 扣除頁尾頁碼後的內容下緣
    End Class

    ''' <summary>找標題的結果</summary>
    Private Class HeadingResult
        Public ReadOnly Items As New List(Of Question)
        Public ReadOnly Warnings As New List(Of String)
        Public ReadOnly Property IsComplete As Boolean
            Get
                Return Items.Count > 0 AndAlso Warnings.Count = 0
            End Get
        End Property
    End Class

    ''' <summary>一題在某一頁上的範圍</summary>
    Private Class Segment
        Public PageIndex As Integer
        Public Rect As SKRectI
    End Class

    ''' <summary>灰階值低於這個數字就算有內容</summary>
    Private Const InkThreshold As Byte = 200

    ''' <summary>輸出解析度（每英吋像素）</summary>
    Public Property Dpi As Integer = 150

    ''' <summary>是否輸出 OCR 辨識結果（除錯用）</summary>
    Public Property DumpOcr As Boolean = False

    ''' <summary>訊息輸出</summary>
    Public Property Log As Action(Of String)

    ' 標題格式：試題1：、題目二:、試題 6：、第三題：……（OCR 偶爾會繁簡混用，例如「試题」，或把「試」認成「战」）
    Private Shared ReadOnly HeadingRegex As New Regex(
        "^(?:(?:[試试战戰][題题]|[題题]目)(?<n>[0-9０-９lI|]{1,2}|[一二三四五六七八九十]{1,2})[題题]?|第(?<n>[0-9０-９]{1,2}|[一二三四五六七八九十]{1,2})[題题])(?<c>[:：;；、.．])?(?<t>.*)$")
    ' 只有題號的標題：6：共享停車位(16 分)
    Private Shared ReadOnly NumberOnlyHeadingRegex As New Regex("^(?<n>[0-9]{1,2})[:：]+(?<t>.+)$")
    ' 配分：(17 分)
    Private Shared ReadOnly ScoreRegex As New Regex("[(（]\s*\d+\s*分.*$")
    ' 頁碼：1、- 1 -、第1頁、1/12、第1頁，共12頁
    Private Shared ReadOnly PageNumberRegex As New Regex("^[-－—]?第?\d{1,3}頁?([,，/／共]+\d{1,3}頁?)?[-－—]?$")

    ' 不能當檔名的字元（固定用 Windows 的規則，macOS 輸出的檔案才能拿到 Windows 使用）
    Private Shared ReadOnly InvalidNameChars As Char() =
        Path.GetInvalidFileNameChars().Union("\/:*?""<>|").ToArray()

    ''' <summary>
    ''' 處理一個 PDF：依題目切割並存成圖片，每輸出一張就加入 outputs。
    ''' prefix 是輸出檔名的開頭（見 GetPrefix）；plan 是使用者調整過的切割方式，Nothing 時由程式辨識。
    ''' </summary>
    Public Async Function ProcessAsync(pdf As Byte(), plan As ExamPlan, prefix As String, outDir As String,
                                       outputs As List(Of String), token As CancellationToken) As Task
        Dim pages = LoadPages(pdf, token)
        Try
            If plan Is Nothing Then plan = Await CreatePlanAsync(pages, pdf, token)
            Directory.CreateDirectory(outDir)
            If DumpOcr Then SaveOcrText(pages, Path.Combine(outDir, prefix & "_OCR.txt"))
            SaveImages(pages, plan, prefix, outDir, outputs, token)
        Finally
            DisposeImages(pages)
        End Try
    End Function

    ''' <summary>只辨識題目，不輸出圖片（預覽用）</summary>
    Public Async Function AnalyzeAsync(pdf As Byte(), token As CancellationToken) As Task(Of ExamPlan)
        Dim pages = LoadPages(pdf, token)
        Try
            Return Await CreatePlanAsync(pages, pdf, token)
        Finally
            DisposeImages(pages)
        End Try
    End Function

    Private Async Function CreatePlanAsync(pages As List(Of PageData), pdf As Byte(), token As CancellationToken) As Task(Of ExamPlan)
        Dim result = Await RecognizeAsync(pages, pdf, token)
        For Each w In result.Warnings
            Log?.Invoke(w)
        Next
        If result.Items.Count = 0 Then Log?.Invoke("  ⚠ 找不到題目標題，改成每一頁輸出一張圖片")
        Dim info = pages.Select(
            Function(pd) New PageInfo() With {
                .Width = pd.Width, .Height = pd.Height, .ContentTop = pd.ContentTop, .ContentBottom = pd.ContentBottom,
                .InkRows = Enumerable.Range(0, pd.Height).Select(Function(y) HasInk(pd, y)).ToArray()}).ToList()
        Return New ExamPlan(Dpi, info, result.Items)
    End Function

    Private Sub SaveImages(pages As List(Of PageData), plan As ExamPlan, prefix As String, outDir As String,
                           outputs As List(Of String), token As CancellationToken)
        Dim questions = plan.Questions
        If questions.Count = 0 Then
            For i = 0 To pages.Count - 1
                token.ThrowIfCancellationRequested()
                Dim f = Path.Combine(outDir, $"{prefix}_第{i + 1}頁.png")
                PngFile.Save(pages(i).Image, f, Dpi)
                outputs.Add(f)
            Next
            Return
        End If

        Dim names As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For k = 0 To questions.Count - 1
            token.ThrowIfCancellationRequested()
            Dim q = questions(k)
            If Not q.Included Then Continue For
            Dim segs = GetSegments(pages, plan, q, If(k < questions.Count - 1, questions(k + 1), Nothing))
            If segs.Count = 0 Then
                Log?.Invoke($"  ⚠ 第 {q.Number} 題沒有內容，略過")
                Continue For
            End If

            Dim title = CleanFileName(q.Title)
            Dim baseName = $"{prefix}_Q{q.Number}" & If(title <> "", "_" & title, "")
            Dim name = baseName
            Dim copy = 2
            While Not names.Add(name)   ' 手動改成相同的題號與名稱時，不要互相覆蓋
                name = $"{baseName}_{copy}"
                copy += 1
            End While
            Dim f = Path.Combine(outDir, name & ".png")
            SaveStitched(pages, segs, f)
            outputs.Add(f)

            Dim firstPage = segs.First().PageIndex + 1
            Dim lastPage = segs.Last().PageIndex + 1
            Dim pageText = If(firstPage = lastPage, $"第 {firstPage} 頁", $"第 {firstPage}～{lastPage} 頁")
            Log?.Invoke($"  Q{q.Number} {title}（{pageText}）→ {Path.GetFileName(f)}")
        Next
    End Sub

    Private Shared Sub SaveOcrText(pages As List(Of PageData), file As String)
        Dim sb As New System.Text.StringBuilder()
        For p = 0 To pages.Count - 1
            sb.AppendLine($"===== 第 {p + 1} 頁 =====")
            For Each ln In pages(p).Lines
                sb.AppendLine($"[{ln.Left},{ln.Top}] {ln.Text}")
            Next
        Next
        IO.File.WriteAllText(file, sb.ToString(), System.Text.Encoding.UTF8)
    End Sub

    Private Shared Sub DisposeImages(pages As List(Of PageData))
        For Each p In pages
            p.Image.Dispose()
        Next
    End Sub

    ''' <summary>檔名前綴：檔名開頭是年度（例如 114_術科題目.pdf）就用年度，否則用檔名</summary>
    Public Shared Function GetPrefix(filePath As String) As String
        Dim baseName = Path.GetFileNameWithoutExtension(filePath)
        Dim m = Regex.Match(baseName, "^(\d{2,3})(?!\d)")
        Return If(m.Success, m.Groups(1).Value, baseName)
    End Function

    ' ---------------------------------------------------------------
    '  1. PDF 每頁轉成圖片並讀取文字
    ' ---------------------------------------------------------------
    Private Function LoadPages(pdf As Byte(), token As CancellationToken) As List(Of PageData)
        Dim pages As New List(Of PageData)
        Try
            For Each image In Conversion.ToImages(pdf, options:=New RenderOptions(Dpi:=Dpi, BackgroundColor:=SKColors.White))
                Dim pd As New PageData() With {.Image = image, .Width = image.Width, .Height = image.Height}
                pages.Add(pd)
                pd.Gray = ToGray(image)
                token.ThrowIfCancellationRequested()
            Next
        Catch
            ' 讀到一半失敗時，釋放已經讀進來的頁面圖片
            DisposeImages(pages)
            Throw
        End Try
        FindFooterNumbers(pages)
        Return pages
    End Function

    ''' <summary>
    ''' 用位置找出頁尾的頁碼（小字的頁碼 OCR 常常認不出來）：每頁最下面的內容如果只有數字大小、
    ''' 與上方內容分開，而且至少半數頁面都出現在相同的左右位置，就當作頁碼。
    ''' </summary>
    Private Sub FindFooterNumbers(pages As List(Of PageData))
        For Each pd In pages
            pd.FooterTop = pd.Height
        Next
        Dim marks = pages.Select(Function(pd) LowestMark(pd, Dpi * 0.12)).ToList()
        Dim numbers = marks.Where(Function(m) m.HasValue AndAlso IsCommon(m.Value, marks)).Select(Function(m) m.Value).ToList()
        If numbers.Count = 0 Then Return

        For i = 0 To pages.Count - 1
            Dim m = marks(i)
            ' 已確定這份試題有頁碼，頁碼緊貼上方圖片的頁面也要找出來
            If Not m.HasValue Then m = LowestMark(pages(i), Dpi * 0.02)
            If m.HasValue AndAlso numbers.Any(Function(n) IsSimilar(n, m.Value)) Then pages(i).FooterTop = m.Value.Top
        Next
    End Sub

    Private Function IsCommon(mark As SKRectI, marks As List(Of SKRectI?)) As Boolean
        Dim count = marks.Where(Function(o) o.HasValue AndAlso IsSimilar(o.Value, mark)).Count()
        Return count >= 3 AndAlso count * 2 >= marks.Count
    End Function

    ''' <summary>大小與左右位置是否相同（掃描時會上下移動，所以不比較高低）</summary>
    Private Function IsSimilar(a As SKRectI, b As SKRectI) As Boolean
        Return Math.Abs(a.MidX - b.MidX) <= Dpi * 0.15 AndAlso Math.Abs(a.Height - b.Height) <= Dpi * 0.04
    End Function

    ''' <summary>一頁最下面的內容；大小或位置不像頁碼，或上方 minGap 內還有內容時，傳回 Nothing</summary>
    Private Function LowestMark(pd As PageData, minGap As Double) As SKRectI?
        Dim speck = Dpi * 0.035
        Dim edge = CInt(pd.Width * 0.04)   ' 掃描時左右邊緣常有黑線，不列入
        Dim mark As SKRectI? = Nothing
        Dim band As SKRectI? = Nothing     ' 目前這一段連續有內容的列
        For y = pd.Height - 1 To CInt(pd.Height * 0.7) Step -1
            Dim left = -1, right = -1
            For x = edge To pd.Width - edge - 1
                If pd.Gray(y * pd.Width + x) < InkThreshold Then
                    If left < 0 Then left = x
                    right = x
                End If
            Next
            If left >= 0 Then
                band = If(band.HasValue,
                    New SKRectI(Math.Min(band.Value.Left, left), y, Math.Max(band.Value.Right, right + 1), band.Value.Bottom),
                    New SKRectI(left, y, right + 1, y + 1))
                Dim isSpeck = band.Value.Width < speck AndAlso band.Value.Height < speck
                ' 頁碼上方太近的地方還有內容，表示它是題目的一部分
                If mark.HasValue AndAlso Not isSpeck Then Return Nothing
            ElseIf band.HasValue Then
                Dim b = band.Value
                band = Nothing
                If Not mark.HasValue AndAlso (b.Width >= speck OrElse b.Height >= speck) Then
                    If b.Height < Dpi * 0.05 OrElse b.Height > Dpi * 0.16 OrElse b.Width > Dpi * 0.4 OrElse
                       b.Left < pd.Width * 0.35 OrElse b.Top < pd.Height * 0.75 Then Return Nothing
                    mark = b
                End If
            End If
            If mark.HasValue AndAlso mark.Value.Top - y > minGap Then Return mark
        Next
        Return Nothing
    End Function

    ''' <summary>
    ''' 先用 PDF 內建的文字找標題；有缺漏（掃描檔、亂碼、部分頁面是圖片）才用 OCR，
    ''' 並採用找到較多題的一種。
    ''' </summary>
    Private Async Function RecognizeAsync(pages As List(Of PageData), pdf As Byte(), token As CancellationToken) As Task(Of HeadingResult)
        Dim textLines As New List(Of List(Of OcrTextLine))
        Using reader As New PdfTextReader(pdf)
            For i = 0 To pages.Count - 1
                textLines.Add(reader.ReadLines(i, pages(i).Width, pages(i).Height))
            Next
        End Using
        Dim fromText = UseLines(pages, textLines)
        If fromText.IsComplete AndAlso textLines.All(Function(x) x.Count > 0) Then
            Log?.Invoke($"  已讀取 {pages.Count} 頁（PDF 內建文字）")
            Return fromText
        End If

        Dim ocrLines As New List(Of List(Of OcrTextLine))
        Try
            Dim ocr = OcrReader.Create()
            For Each pd In pages
                token.ThrowIfCancellationRequested()
                ocrLines.Add(Await ocr.RecognizeAsync(pd.Image))
                Log?.Invoke($"  已讀取第 {ocrLines.Count}/{pages.Count} 頁（OCR）")
            Next
        Catch ex As Exception
            If fromText.Items.Count = 0 OrElse token.IsCancellationRequested Then Throw
            Log?.Invoke("  ⚠ 無法使用 OCR，只用 PDF 內建文字：" & ex.Message)
            Return fromText
        End Try
        Dim fromOcr = UseLines(pages, ocrLines)
        If fromOcr.Items.Count > fromText.Items.Count OrElse fromText.Items.Count = 0 Then Return fromOcr
        Return UseLines(pages, textLines)
    End Function

    Private Function UseLines(pages As List(Of PageData), lines As List(Of List(Of OcrTextLine))) As HeadingResult
        For i = 0 To pages.Count - 1
            pages(i).Lines = lines(i)
            MergeRowLines(pages(i))
            FindPageNumberArea(pages(i))
        Next
        Return FindHeadings(pages)
    End Function

    ''' <summary>
    ''' 同一列有時會被拆成兩段（例如「試題六」和「派屈網路的模擬(17 分)」），
    ''' 把高度重疊的文字段依左右順序合併成一行。
    ''' </summary>
    Private Shared Sub MergeRowLines(pd As PageData)
        Dim merged As New List(Of OcrTextLine)
        For Each ln In pd.Lines.OrderBy(Function(x) x.Top)
            Dim h = ln.Bottom - ln.Top
            Dim row = merged.FirstOrDefault(
                Function(r) Math.Min(r.Bottom, ln.Bottom) - Math.Max(r.Top, ln.Top) > 0.5 * Math.Min(h, r.Bottom - r.Top))
            If row Is Nothing Then
                merged.Add(New OcrTextLine With {.Text = ln.Text, .Left = ln.Left, .Top = ln.Top, .Bottom = ln.Bottom})
            Else
                row.Text = If(ln.Left < row.Left, ln.Text & " " & row.Text, row.Text & " " & ln.Text)
                row.Left = Math.Min(row.Left, ln.Left)
                row.Top = Math.Min(row.Top, ln.Top)
                row.Bottom = Math.Max(row.Bottom, ln.Bottom)
            End If
        Next
        pd.Lines = merged
    End Sub

    ''' <summary>
    ''' 頁首、頁尾若只有頁碼就排除。只看整頁最上面和最下面的一行，而且必須在中間或右側，
    ''' 以免把靠左的範例輸出（例如「11」）當成頁碼，切掉題目內容。
    ''' </summary>
    Private Shared Sub FindPageNumberArea(pd As PageData)
        pd.ContentTop = 0
        pd.ContentBottom = If(pd.FooterTop < pd.Height, pd.FooterTop - 2, pd.Height)
        If pd.Lines.Count = 0 Then Return

        Dim first = pd.Lines.OrderBy(Function(x) x.Top).First()
        Dim last = pd.Lines.OrderBy(Function(x) x.Bottom).Last()
        If last.Top > pd.Height * 0.88 AndAlso IsPageNumber(last, pd) Then pd.ContentBottom = Math.Min(pd.ContentBottom, last.Top - 2)
        If first.Bottom < pd.Height * 0.08 AndAlso IsPageNumber(first, pd) Then pd.ContentTop = first.Bottom + 2
    End Sub

    Private Shared Function IsPageNumber(ln As OcrTextLine, pd As PageData) As Boolean
        Return ln.Left > pd.Width * 0.35 AndAlso PageNumberRegex.IsMatch(Normalize(ln.Text).Replace(" ", ""))
    End Function

    ' ---------------------------------------------------------------
    '  2. 找出題目標題
    ' ---------------------------------------------------------------
    Private Function FindHeadings(pages As List(Of PageData)) As HeadingResult
        Dim result As New HeadingResult()
        Dim found = result.Items
        Dim last = 0
        Dim expected = 0
        For p = 0 To pages.Count - 1
            Dim pd = pages(p)
            For Each ln In pd.Lines.OrderBy(Function(x) x.Top)
                If ln.Left > pd.Width * 0.35 Then Continue For   ' 標題在左側
                Dim text = Normalize(ln.Text)
                Dim compact = text.Replace(" ", "")

                ' 試卷說明中的「本試卷共六題」→ 記下應有題數
                Dim mc = Regex.Match(compact, "共([0-9]{1,2}|[一二三四五六七八九十]{1,2})[題题]")
                If mc.Success AndAlso expected = 0 Then expected = ParseNumber(mc.Groups(1).Value)

                Dim n As Integer
                Dim title As String
                Dim m = HeadingRegex.Match(compact)
                If m.Success Then
                    n = ParseNumber(m.Groups("n").Value)
                    ' 要有冒號或配分，避免抓到內文
                    If Not m.Groups("c").Success AndAlso Not ScoreRegex.IsMatch(text) Then Continue For
                    title = TitleFromLine(text)
                Else
                    ' 「試題」二字被排版到別處時，只剩「6：共享停車位(16 分)」：必須是下一題號且有配分
                    Dim m2 = NumberOnlyHeadingRegex.Match(compact)
                    If Not m2.Success OrElse Not ScoreRegex.IsMatch(text) Then Continue For
                    n = CInt(m2.Groups("n").Value)
                    If n <> last + 1 Then Continue For
                    title = ScoreRegex.Replace(Regex.Replace(text, "^\s*\d{1,2}(\s*[:：])+\s*", ""), "")
                End If
                If n <= last OrElse n > 20 Then Continue For
                If n > last + 1 Then result.Warnings.Add($"  ⚠ 沒有找到第 {last + 1} 題的標題（可能併入前一題的圖片）")

                Dim h As New Question()
                h.Number = n
                h.Title = CleanTitle(title)
                h.PageIndex = p
                h.Top = FindCutAbove(pd, ln.Top)
                found.Add(h)
                last = n
            Next
        Next
        If expected > 0 AndAlso last < expected AndAlso found.Count > 0 Then
            result.Warnings.Add($"  ⚠ 試卷說明共 {expected} 題，只找到 {found.Count} 題的標題，請檢查最後一張圖片")
        End If
        Return result
    End Function

    ''' <summary>從原始行文字取出標題（保留英文單字間的空白）</summary>
    Private Shared Function TitleFromLine(text As String) As String
        Dim m = Regex.Match(text, "^\s*(?:[試试战戰]\s*[題题]|[題题]\s*目|第)\s*(?:[0-9０-９lI|]{1,2}|[一二三四五六七八九十]{1,2})\s*[題题]?\s*[:：;；、.．]?\s*(.*)$")
        Dim t = If(m.Success, m.Groups(1).Value, text)
        t = ScoreRegex.Replace(t, "")
        Return t.Trim(" "c, ":"c, "："c, "-"c)
    End Function

    ''' <summary>OCR 的中文字之間常有空白，把中文字旁的空白去掉，英文單字間的空白保留</summary>
    Private Shared Function Normalize(s As String) As String
        s = Regex.Replace(s, "(?<=[^\x00-\x7F])\s+|\s+(?=[^\x00-\x7F])", "")
        Return Regex.Replace(s, "\s{2,}", " ").Trim()
    End Function

    Private Shared Function ParseNumber(s As String) As Integer
        s = s.Replace("l", "1").Replace("I", "1").Replace("|", "1")
        Dim digits = ""
        For Each ch In s
            If ch >= "０"c AndAlso ch <= "９"c Then
                digits &= ChrW(AscW(ch) - AscW("０"c) + AscW("0"c))
            ElseIf Char.IsDigit(ch) Then
                digits &= ch
            End If
        Next
        If digits <> "" Then Return CInt(digits)

        Const cn = "一二三四五六七八九"
        If s = "十" Then Return 10
        If s.StartsWith("十") Then Return 10 + cn.IndexOf(s(1)) + 1
        If s.Length = 2 AndAlso s(1) = "十"c Then Return (cn.IndexOf(s(0)) + 1) * 10
        Return cn.IndexOf(s(0)) + 1
    End Function

    ''' <summary>標題整理成可以當檔名的文字</summary>
    Private Shared Function CleanTitle(t As String) As String
        ' 修正常見的 OCR 英文誤認
        t = Regex.Replace(t, "(?<=[A-Za-z])I(?=[a-z])", "l")      ' PIanning → Planning、ProbIem → Problem
        t = Regex.Replace(t, "\blm(?=[a-z])", "Im")               ' lmage → Image
        t = Regex.Replace(t, "(?<=[A-Za-z])[。о](?=[A-Za-z])", "o") ' enc。ding → encoding
        t = Regex.Replace(t, "\s*（", "(").Replace("）", ")")    ' macOS OCR 會輸出全形括號
        t = Regex.Replace(t, "([(（])\s+", "$1")                  ' ( Huffman → (Huffman
        t = Regex.Replace(t, "\s+([)）])", "$1")
        t = Regex.Replace(t, "(?<=[a-z])Ⅱ", "il")                 ' EmaⅡ → Email
        t = t.Replace("嚣", "器").Replace("眗", "的").Replace("旳", "的").Replace("𨍭", "轉").Replace("题", "題")   ' macOS OCR 常見的誤認
        t = t.Replace("幂", "冪").Replace("·", "").Replace("・", "")
        t = t.Trim(" "c, ":"c, "："c, "-"c).TrimStart("."c, "．"c, "、"c).TrimEnd("。"c, "."c)
        Return CleanFileName(t)
    End Function

    Private Shared Function CleanFileName(t As String) As String
        For Each ch In InvalidNameChars
            t = t.Replace(ch, "_"c)
        Next
        t = t.Trim()
        If t.Length > 60 Then t = t.Substring(0, 60).Trim()
        Return t
    End Function

    ' ---------------------------------------------------------------
    '  3. 切割範圍並拼接成長圖
    ' ---------------------------------------------------------------
    Private Function GetSegments(pages As List(Of PageData), plan As ExamPlan, q As Question, nextQuestion As Question) As List(Of Segment)
        Dim endPage = If(nextQuestion Is Nothing, pages.Count - 1, nextQuestion.PageIndex)
        Dim segs As New List(Of Segment)

        For p = q.PageIndex To endPage
            Dim pd = pages(p)
            Dim top = plan.Pages(p).ContentTop
            If p = q.PageIndex Then top = Math.Max(top, q.Top)
            Dim bottom = plan.Pages(p).ContentBottom
            If nextQuestion IsNot Nothing AndAlso p = nextQuestion.PageIndex Then
                bottom = Math.Min(bottom, nextQuestion.Top)
            End If
            If bottom - top < 4 Then Continue For

            Dim r = InkBounds(pd, top, bottom)
            If r.HasValue Then
                Dim sg As New Segment()
                sg.PageIndex = p
                sg.Rect = r.Value
                segs.Add(sg)
            End If
        Next
        Return segs
    End Function

    ''' <summary>
    ''' 決定標題上方的切割位置：通常留一點空白；若前一題的內容緊貼標題，就切在兩者之間的空白列，
    ''' 避免把前一題的最後一行切成兩半。
    ''' </summary>
    Private Function FindCutAbove(pd As PageData, headingTop As Integer) As Integer
        Dim pad = CInt(Dpi * 0.08)
        Dim limit = Math.Max(0, headingTop - pad)
        Dim y = Math.Min(headingTop, pd.Height - 1)
        ' 文字的上緣可能落在標題筆畫裡，先往上走到空白列
        While y > limit AndAlso HasInk(pd, y)
            y -= 1
        End While
        If y <= limit Then Return limit   ' 找不到空白（例如左側有整條直線）
        While y > limit AndAlso Not HasInk(pd, y - 1)
            y -= 1
        End While
        Return y
    End Function

    Private Shared Function HasInk(pd As PageData, y As Integer) As Boolean
        Dim count = 0
        For i = y * pd.Width To (y + 1) * pd.Width - 1
            If pd.Gray(i) < InkThreshold Then
                count += 1
                If count >= 2 Then Return True
            End If
        Next
        Return False
    End Function

    ''' <summary>在指定的上下範圍內找出有內容（深色像素）的區域</summary>
    Private Function InkBounds(pd As PageData, top As Integer, bottom As Integer) As SKRectI?
        Dim minX = Integer.MaxValue, maxX = -1, minY = -1, maxY = -1
        For y = Math.Max(0, top) To Math.Min(pd.Height, bottom) - 1
            Dim rowStart = y * pd.Width
            Dim count = 0, rowMin = -1, rowMax = -1
            For x = 0 To pd.Width - 1
                If pd.Gray(rowStart + x) < InkThreshold Then
                    count += 1
                    If rowMin < 0 Then rowMin = x
                    rowMax = x
                End If
            Next
            If count >= 2 Then
                If minY < 0 Then minY = y
                maxY = y
                minX = Math.Min(minX, rowMin)
                maxX = Math.Max(maxX, rowMax)
            End If
        Next
        If minY < 0 Then Return Nothing

        Dim margin = CInt(Dpi * 0.1)
        Dim l = Math.Max(0, minX - margin)
        Dim t = Math.Max(Math.Max(0, top), minY - margin)
        Dim r = Math.Min(pd.Width, maxX + margin)
        Dim b = Math.Min(Math.Min(pd.Height, bottom), maxY + margin)
        Return New SKRectI(l, t, r, b)
    End Function

    Private Sub SaveStitched(pages As List(Of PageData), segs As List(Of Segment), file As String)
        Dim gap = CInt(Dpi * 0.1)
        Dim left = segs.Min(Function(s) s.Rect.Left)
        Dim right = segs.Max(Function(s) s.Rect.Right)
        Dim width = right - left
        Dim height = segs.Sum(Function(s) s.Rect.Height) + gap * (segs.Count - 1)

        Using bmp As New SKBitmap(New SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque))
            Using canvas As New SKCanvas(bmp)
                canvas.Clear(SKColors.White)
                Dim y = 0
                For Each s In segs
                    Dim img = pages(s.PageIndex).Image
                    Dim w = Math.Min(width, img.Width - left)
                    If w > 0 Then   ' 頁面比其他頁窄時可能沒有可畫的範圍
                        canvas.DrawBitmap(img, SKRect.Create(left, s.Rect.Top, w, s.Rect.Height), SKRect.Create(0, y, w, s.Rect.Height))
                    End If
                    y += s.Rect.Height + gap
                Next
            End Using
            PngFile.Save(bmp, file, Dpi)
        End Using
    End Sub

    Private Shared Function ToGray(bmp As SKBitmap) As Byte()
        If bmp.ColorType <> SKColorType.Bgra8888 AndAlso bmp.ColorType <> SKColorType.Rgba8888 Then
            Throw New NotSupportedException($"不支援的圖片格式：{bmp.ColorType}")
        End If
        Dim w = bmp.Width, h = bmp.Height
        Dim stride = bmp.RowBytes
        Dim raw = bmp.Bytes
        Dim red = If(bmp.ColorType = SKColorType.Bgra8888, 2, 0)

        Dim gray(w * h - 1) As Byte
        For y = 0 To h - 1
            Dim row = y * stride
            For x = 0 To w - 1
                Dim i = row + x * 4
                gray(y * w + x) = CByte((raw(i + red) * 299 + raw(i + 1) * 587 + raw(i + 2 - red) * 114) \ 1000)
            Next
        Next
        Return gray
    End Function

End Class
