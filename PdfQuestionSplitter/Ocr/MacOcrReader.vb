#If Not WINDOWS_OCR Then
Imports System.Runtime.InteropServices
Imports SkiaSharp

''' <summary>
''' macOS 內建 OCR（Vision 的 VNRecognizeTextRequest）。
''' 直接透過 Objective-C 執行階段呼叫，不需要安裝 macOS workload。
''' </summary>
Public Class MacOcrReader
    Inherits OcrReader

    Private Const ObjC As String = "/usr/lib/libobjc.A.dylib"
    Private Const VisionPath As String = "/System/Library/Frameworks/Vision.framework/Vision"

    <StructLayout(LayoutKind.Sequential)>
    Private Structure CGRect
        Public X As Double
        Public Y As Double
        Public Width As Double
        Public Height As Double
    End Structure

    ' objc_msgSend 必須依實際的參數型別分別宣告
    <DllImport(ObjC)>
    Private Shared Function objc_getClass(<MarshalAs(UnmanagedType.LPUTF8Str)> name As String) As IntPtr
    End Function
    <DllImport(ObjC)>
    Private Shared Function sel_registerName(<MarshalAs(UnmanagedType.LPUTF8Str)> name As String) As IntPtr
    End Function
    <DllImport(ObjC, EntryPoint:="objc_msgSend")>
    Private Shared Function Send(obj As IntPtr, sel As IntPtr) As IntPtr
    End Function
    <DllImport(ObjC, EntryPoint:="objc_msgSend")>
    Private Shared Function Send(obj As IntPtr, sel As IntPtr, a As IntPtr) As IntPtr
    End Function
    <DllImport(ObjC, EntryPoint:="objc_msgSend")>
    Private Shared Function Send(obj As IntPtr, sel As IntPtr, a As IntPtr, b As IntPtr) As IntPtr
    End Function
    <DllImport(ObjC, EntryPoint:="objc_msgSend")>
    Private Shared Function SendPerform(obj As IntPtr, sel As IntPtr, requests As IntPtr, ByRef err As IntPtr) As Byte
    End Function
    <DllImport(ObjC, EntryPoint:="objc_msgSend")>
    Private Shared Function SendRect(obj As IntPtr, sel As IntPtr) As CGRect
    End Function
    ' Intel Mac 傳回大型結構時要用 _stret 版本
    <DllImport(ObjC, EntryPoint:="objc_msgSend_stret")>
    Private Shared Sub SendRectStret(ByRef result As CGRect, obj As IntPtr, sel As IntPtr)
    End Sub

    Public Sub New()
        NativeLibrary.Load(VisionPath)
    End Sub

    Public Overrides Function RecognizeAsync(image As SKBitmap) As Task(Of List(Of OcrTextLine))
        Return Task.Run(Function() Recognize(image))
    End Function

    Private Shared Function Recognize(image As SKBitmap) As List(Of OcrTextLine)
        Dim png As Byte()
        Using encoded = image.Encode(SKEncodedImageFormat.Png, 100)
            png = encoded.ToArray()
        End Using

        Dim lines As New List(Of OcrTextLine)
        Dim pool = Send(objc_getClass("NSAutoreleasePool"), Sel("new"))
        Dim request = IntPtr.Zero, handler = IntPtr.Zero
        Dim pin = GCHandle.Alloc(png, GCHandleType.Pinned)
        Try
            Dim data = Send(objc_getClass("NSData"), Sel("dataWithBytes:length:"), pin.AddrOfPinnedObject(), New IntPtr(png.Length))

            request = Send(objc_getClass("VNRecognizeTextRequest"), Sel("new"))
            Send(request, Sel("setRecognitionLevel:"), IntPtr.Zero)   ' 0 = accurate
            Dim languages = Send(objc_getClass("NSMutableArray"), Sel("array"))
            Send(languages, Sel("addObject:"), NSString("zh-Hant"))
            Send(languages, Sel("addObject:"), NSString("en-US"))
            Send(request, Sel("setRecognitionLanguages:"), languages)

            handler = Send(Send(objc_getClass("VNImageRequestHandler"), Sel("alloc")), Sel("initWithData:options:"),
                           data, Send(objc_getClass("NSDictionary"), Sel("dictionary")))
            Dim err = IntPtr.Zero
            Dim requests = Send(objc_getClass("NSArray"), Sel("arrayWithObject:"), request)
            If SendPerform(handler, Sel("performRequests:error:"), requests, err) = 0 Then
                Dim reason = If(err = IntPtr.Zero, "", FromNSString(Send(err, Sel("localizedDescription"))))
                Throw New InvalidOperationException("macOS 文字辨識失敗：" & reason)
            End If

            Dim results = Send(request, Sel("results"))
            For i = 0 To Send(results, Sel("count")).ToInt32() - 1
                Dim observation = Send(results, Sel("objectAtIndex:"), New IntPtr(i))
                Dim best = Send(Send(observation, Sel("topCandidates:"), New IntPtr(1)), Sel("firstObject"))
                If best = IntPtr.Zero Then Continue For
                ' boundingBox 是 0～1 的比例，原點在左下角
                Dim box = GetRect(observation, Sel("boundingBox"))
                lines.Add(New OcrTextLine() With {
                    .Text = FromNSString(Send(best, Sel("string"))),
                    .Left = CInt(box.X * image.Width),
                    .Top = CInt((1 - box.Y - box.Height) * image.Height),
                    .Bottom = CInt((1 - box.Y) * image.Height)})
            Next
        Finally
            If handler <> IntPtr.Zero Then Send(handler, Sel("release"))
            If request <> IntPtr.Zero Then Send(request, Sel("release"))
            Send(pool, Sel("drain"))
            pin.Free()
        End Try
        Return lines
    End Function

    Private Shared Function Sel(name As String) As IntPtr
        Return sel_registerName(name)
    End Function

    Private Shared Function GetRect(obj As IntPtr, selector As IntPtr) As CGRect
        If RuntimeInformation.ProcessArchitecture <> Architecture.X64 Then Return SendRect(obj, selector)
        Dim r As CGRect
        SendRectStret(r, obj, selector)
        Return r
    End Function

    Private Shared Function NSString(s As String) As IntPtr
        Dim utf8 = Marshal.StringToCoTaskMemUTF8(s)
        Try
            Return Send(objc_getClass("NSString"), Sel("stringWithUTF8String:"), utf8)
        Finally
            Marshal.FreeCoTaskMem(utf8)
        End Try
    End Function

    Private Shared Function FromNSString(s As IntPtr) As String
        Return If(Marshal.PtrToStringUTF8(Send(s, Sel("UTF8String"))), "")
    End Function

End Class
#End If
