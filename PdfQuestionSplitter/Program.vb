Imports System.IO
Imports System.Threading
Imports Avalonia

''' <summary>
''' 程式進入點。沒有參數時開啟視窗；也可用命令列批次執行（不開視窗）：
'''   PdfQuestionSplitter --out 輸出資料夾 [--dpi 150] [--nosub] [--dump] 檔案或資料夾 ...
''' </summary>
Public Module Program

    Private Const Usage As String =
        "命令列用法：PdfQuestionSplitter --out 輸出資料夾 [--dpi 150] [--nosub] [--dump] 檔案或資料夾 ..."

    ''' <summary>視窗開啟時要先顯示在紀錄區的訊息</summary>
    Friend StartupMessage As String = ""

    <STAThread>
    Public Function Main(args As String()) As Integer
        If args.Length > 0 Then
            Dim options = ParseArguments(args)
            If options IsNot Nothing Then Return RunBatch(options)
            ' 參數不完整：顯示用法，並照常開啟視窗
            Console.Error.WriteLine(Usage)
            StartupMessage = Usage
        End If
        Return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args)
    End Function

    ' Avalonia 設計工具也會呼叫這個函式，請勿移除
    Public Function BuildAvaloniaApp() As AppBuilder
        Return AppBuilder.Configure(Of App)().UsePlatformDetect().LogToTrace()
    End Function

    Private Function ParseArguments(args As String()) As ConversionOptions
        Dim options As New ConversionOptions()
        Dim inputs As New List(Of String)
        Dim i = 0
        While i < args.Length
            Dim hasValue = i + 1 < args.Length
            Select Case args(i).ToLowerInvariant()
                Case "--out"
                    If hasValue Then i += 1 : options.OutputRoot = args(i)
                Case "--dpi"
                    Dim v As Integer
                    If hasValue AndAlso Integer.TryParse(args(i + 1), v) Then options.Dpi = v
                    If hasValue Then i += 1
                Case "--nosub" : options.SubFolder = False
                Case "--dump" : options.DumpOcr = True
                Case Else : inputs.Add(args(i))
            End Select
            i += 1
        End While
        If options.OutputRoot = "" OrElse inputs.Count = 0 Then Return Nothing

        options.Dpi = Math.Max(ConversionOptions.MinDpi, Math.Min(ConversionOptions.MaxDpi, options.Dpi))
        options.Files = InputFiles.Collect(inputs)
        Return options
    End Function

    Private Function RunBatch(options As ConversionOptions) As Integer
        Dim converter As New Converter() With {.Log = Sub(msg) Console.WriteLine(msg)}
        Dim result As ConversionResult
        Using cancel As New CancellationTokenSource()
            ' 按 Ctrl+C 時先停止轉換並清掉暫存檔，再結束
            Dim stopHandler As ConsoleCancelEventHandler =
                Sub(sender, e)
                    e.Cancel = True
                    cancel.Cancel()
                End Sub
            AddHandler Console.CancelKeyPress, stopHandler
            result = converter.RunAsync(options, cancel.Token).GetAwaiter().GetResult()
            RemoveHandler Console.CancelKeyPress, stopHandler
        End Using
        If result.Success Then Return 0
        ' macOS 的 .app 裡不能新增檔案，否則簽章會失效；紀錄已顯示在終端機
        If result.Canceled OrElse OperatingSystem.IsMacOS() Then Return 1

        ' 失敗時（例如輸出資料夾無法建立）把紀錄寫到程式旁邊，方便查看
        Try
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "轉換紀錄_最後一次.txt"), result.LogText, Text.Encoding.UTF8)
        Catch
        End Try
        Return 1
    End Function

End Module
