Imports System.Buffers.Binary
Imports System.IO
Imports SkiaSharp

''' <summary>存成 PNG，並寫入解析度（SkiaSharp 本身不會寫，少了它貼到 Word 時大小會不對）</summary>
Public Module PngFile

    Private Const HeaderLength As Integer = 33   ' PNG 簽章 8 + IHDR 區塊 25

    Public Sub Save(bitmap As SKBitmap, path As String, dpi As Integer)
        Dim png As Byte()
        Using encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            If encoded Is Nothing Then Throw New IOException("無法產生 PNG 圖片。")
            png = encoded.ToArray()
        End Using
        Using fs = File.Create(path)
            fs.Write(png, 0, HeaderLength)
            Dim chunk = PhysChunk(dpi)
            fs.Write(chunk, 0, chunk.Length)
            fs.Write(png, HeaderLength, png.Length - HeaderLength)
        End Using
    End Sub

    ''' <summary>pHYs 區塊：每公尺像素數</summary>
    Private Function PhysChunk(dpi As Integer) As Byte()
        Dim perMeter = CInt(Math.Round(dpi / 0.0254))
        Dim c(20) As Byte
        WriteInt(c, 0, 9)
        Text.Encoding.ASCII.GetBytes("pHYs").CopyTo(c, 4)
        WriteInt(c, 8, perMeter)
        WriteInt(c, 12, perMeter)
        c(16) = 1   ' 單位：公尺
        Dim crc = Crc32(c, 4, 13)
        For i = 0 To 3
            c(17 + i) = CByte((crc >> (24 - 8 * i)) And &HFFUI)
        Next
        Return c
    End Function

    Private Sub WriteInt(buffer As Byte(), offset As Integer, value As Integer)
        BinaryPrimitives.WriteInt32BigEndian(buffer.AsSpan(offset, 4), value)
    End Sub

    Private Function Crc32(data As Byte(), offset As Integer, count As Integer) As UInteger
        Dim crc = &HFFFFFFFFUI
        For i = offset To offset + count - 1
            crc = crc Xor data(i)
            For bit = 1 To 8
                crc = If((crc And 1UI) <> 0UI, (crc >> 1) Xor &HEDB88320UI, crc >> 1)
            Next
        Next
        Return Not crc
    End Function

End Module
