Imports System.Runtime.InteropServices
Imports System.Text

''' <summary>
''' 讀取 PDF 內建的文字與位置（直接呼叫 PDFtoImage 附帶的 PDFium）。掃描檔沒有內建文字，會得到空的結果。
''' PDFium 不能同時在多個執行緒使用，呼叫時不可同時轉圖。
''' </summary>
Public NotInheritable Class PdfTextReader
    Implements IDisposable

    Private _data As GCHandle     ' PDFium 使用期間，檔案內容不能被搬移
    Private _document As IntPtr

    Public Sub New(pdf As Byte())
        FPDF_InitLibrary()        ' 已經初始化過時不會有作用
        _data = GCHandle.Alloc(pdf, GCHandleType.Pinned)
        _document = FPDF_LoadMemDocument64(_data.AddrOfPinnedObject(), CType(pdf.Length, UIntPtr), IntPtr.Zero)
    End Sub

    ''' <summary>讀出一頁的文字，座標換算成 width × height 的圖片像素</summary>
    Public Function ReadLines(pageIndex As Integer, width As Integer, height As Integer) As List(Of OcrTextLine)
        Dim lines As New List(Of OcrTextLine)
        If _document = IntPtr.Zero Then Return lines
        Dim page = FPDF_LoadPage(_document, pageIndex)
        If page = IntPtr.Zero Then Return lines
        Dim textPage = FPDFText_LoadPage(page)
        Try
            If textPage = IntPtr.Zero Then Return lines
            Dim text As New StringBuilder()
            Dim current As OcrTextLine = Nothing
            For i = 0 To FPDFText_CountChars(textPage) - 1
                Dim code = FPDFText_GetUnicode(textPage, i)
                If code = 13 OrElse code = 10 Then
                    AddLine(lines, current, text)
                    current = Nothing
                    Continue For
                End If
                Dim ch = ToText(code)
                If ch = "" Then Continue For
                If String.IsNullOrWhiteSpace(ch) Then
                    text.Append(" "c)
                    Continue For
                End If

                Dim l, r, b, t As Double
                If FPDFText_GetCharBox(textPage, i, l, r, b, t) = 0 Then Continue For
                Dim x1, y1, x2, y2 As Integer
                FPDF_PageToDevice(page, 0, 0, width, height, 0, l, t, x1, y1)
                FPDF_PageToDevice(page, 0, 0, width, height, 0, r, b, x2, y2)
                If current Is Nothing Then
                    current = New OcrTextLine() With {.Left = Integer.MaxValue, .Top = Integer.MaxValue, .Bottom = Integer.MinValue}
                End If
                current.Left = Math.Min(current.Left, Math.Min(x1, x2))
                current.Top = Math.Min(current.Top, Math.Min(y1, y2))
                current.Bottom = Math.Max(current.Bottom, Math.Max(y1, y2))
                text.Append(ch)
            Next
            AddLine(lines, current, text)
        Finally
            If textPage <> IntPtr.Zero Then FPDFText_ClosePage(textPage)
            FPDF_ClosePage(page)
        End Try
        Return lines
    End Function

    Private Shared Sub AddLine(lines As List(Of OcrTextLine), line As OcrTextLine, text As StringBuilder)
        If line IsNot Nothing Then
            line.Text = text.ToString().Trim()
            lines.Add(line)
        End If
        text.Clear()
    End Sub

    Private Shared Function ToText(code As UInteger) As String
        If code < 32 OrElse code > &H10FFFFUI Then Return ""
        If code >= &HD800UI AndAlso code <= &HF8FFUI Then Return ""   ' 代理字元與自訂字元（例如項目符號）
        Dim s = Char.ConvertFromUtf32(CInt(code))
        ' 有些 PDF 會把常用字存成外觀相同的部首或相容字，換回一般的字
        If (code >= &H2E80UI AndAlso code <= &H2FDFUI) OrElse (code >= &HF900UI AndAlso code <= &HFAFFUI) Then
            s = s.Normalize(NormalizationForm.FormKC)
        End If
        Return s
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
        If _document <> IntPtr.Zero Then FPDF_CloseDocument(_document)
        _document = IntPtr.Zero
        If _data.IsAllocated Then _data.Free()
    End Sub

    ' ===== PDFium =====
    Private Const Pdfium As String = "pdfium"

    <DllImport(Pdfium)> Private Shared Sub FPDF_InitLibrary()
    End Sub
    <DllImport(Pdfium)> Private Shared Function FPDF_LoadMemDocument64(data As IntPtr, size As UIntPtr, password As IntPtr) As IntPtr
    End Function
    <DllImport(Pdfium)> Private Shared Sub FPDF_CloseDocument(document As IntPtr)
    End Sub
    <DllImport(Pdfium)> Private Shared Function FPDF_LoadPage(document As IntPtr, index As Integer) As IntPtr
    End Function
    <DllImport(Pdfium)> Private Shared Sub FPDF_ClosePage(page As IntPtr)
    End Sub
    <DllImport(Pdfium)> Private Shared Function FPDF_PageToDevice(page As IntPtr, startX As Integer, startY As Integer,
        sizeX As Integer, sizeY As Integer, rotate As Integer, pageX As Double, pageY As Double,
        ByRef deviceX As Integer, ByRef deviceY As Integer) As Integer
    End Function
    <DllImport(Pdfium)> Private Shared Function FPDFText_LoadPage(page As IntPtr) As IntPtr
    End Function
    <DllImport(Pdfium)> Private Shared Sub FPDFText_ClosePage(textPage As IntPtr)
    End Sub
    <DllImport(Pdfium)> Private Shared Function FPDFText_CountChars(textPage As IntPtr) As Integer
    End Function
    <DllImport(Pdfium)> Private Shared Function FPDFText_GetUnicode(textPage As IntPtr, index As Integer) As UInteger
    End Function
    <DllImport(Pdfium)> Private Shared Function FPDFText_GetCharBox(textPage As IntPtr, index As Integer,
        ByRef left As Double, ByRef right As Double, ByRef bottom As Double, ByRef top As Double) As Integer
    End Function

End Class
