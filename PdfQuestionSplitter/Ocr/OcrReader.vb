Imports SkiaSharp

''' <summary>OCR 辨識出的一行文字（像素座標）</summary>
Public Class OcrTextLine
    Public Text As String
    Public Left As Integer
    Public Top As Integer
    Public Bottom As Integer
End Class

''' <summary>使用作業系統內建的 OCR 辨識文字</summary>
Public MustInherit Class OcrReader

    Public MustOverride Function RecognizeAsync(image As SKBitmap) As Task(Of List(Of OcrTextLine))

    ''' <summary>依作業系統建立對應的 OCR</summary>
    Public Shared Function Create() As OcrReader
#If WINDOWS_OCR Then
        Return New WindowsOcrReader()
#Else
        If OperatingSystem.IsMacOS() Then Return New MacOcrReader()
        If OperatingSystem.IsWindows() Then
            Throw New PlatformNotSupportedException("這是 macOS 版的程式，請改用 Windows 版（net10.0-windows10.0.19041.0）。")
        End If
        Throw New PlatformNotSupportedException("目前只支援 Windows 與 macOS 內建的 OCR。")
#End If
    End Function

End Class
