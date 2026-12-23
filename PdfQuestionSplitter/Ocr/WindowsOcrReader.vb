#If WINDOWS_OCR Then
Imports System.Runtime.InteropServices.WindowsRuntime
Imports SkiaSharp
Imports Windows.Graphics.Imaging
Imports Windows.Media.Ocr

''' <summary>Windows 內建 OCR（Windows.Media.Ocr）</summary>
Public Class WindowsOcrReader
    Inherits OcrReader

    Private ReadOnly _engine As OcrEngine

    Public Sub New()
        _engine = OcrEngine.TryCreateFromLanguage(New Windows.Globalization.Language("zh-Hant-TW"))
        If _engine Is Nothing Then _engine = OcrEngine.TryCreateFromUserProfileLanguages()
        If _engine Is Nothing Then
            Throw New InvalidOperationException("這台電腦沒有可用的 Windows OCR 語言，請在 Windows 設定中安裝「中文(繁體，台灣)」語言套件。")
        End If
    End Sub

    Public Overrides Async Function RecognizeAsync(image As SKBitmap) As Task(Of List(Of OcrTextLine))
        ' 太大時先縮小，再把座標放大回來
        Dim scale = Math.Min(1.0, CDbl(OcrEngine.MaxImageDimension) / Math.Max(image.Width, image.Height))
        Dim info As New SKImageInfo(CInt(Math.Floor(image.Width * scale)), CInt(Math.Floor(image.Height * scale)),
                                    SKColorType.Bgra8888, SKAlphaType.Premul)
        Dim lines As New List(Of OcrTextLine)
        Using scaled As New SKBitmap(info)
            If Not image.ScalePixels(scaled, New SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) Then
                Throw New InvalidOperationException("無法準備 OCR 用的圖片。")
            End If
            Using sb = SoftwareBitmap.CreateCopyFromBuffer(scaled.Bytes.AsBuffer(), BitmapPixelFormat.Bgra8,
                                                           info.Width, info.Height, BitmapAlphaMode.Premultiplied)
                Dim result = Await _engine.RecognizeAsync(sb)
                For Each ln In result.Lines
                    If ln.Words.Count = 0 Then Continue For
                    lines.Add(New OcrTextLine() With {
                        .Text = ln.Text,
                        .Left = CInt(ln.Words.Min(Function(w) w.BoundingRect.X) / scale),
                        .Top = CInt(ln.Words.Min(Function(w) w.BoundingRect.Y) / scale),
                        .Bottom = CInt(ln.Words.Max(Function(w) w.BoundingRect.Y + w.BoundingRect.Height) / scale)})
                Next
            End Using
        End Using
        Return lines
    End Function

End Class
#End If
