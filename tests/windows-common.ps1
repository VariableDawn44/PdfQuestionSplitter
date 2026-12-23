# 視窗測試共用的函式；使用呼叫端的 $process（受測程式）與 $Out（截圖資料夾）
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes

$A = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
function Wait-For([string]$What, [scriptblock]$Test, [int]$Seconds = 30) {
    $end = (Get-Date).AddSeconds($Seconds)
    do {
        $value = & $Test
        if ($value) { return $value }
        if ($process.HasExited) { throw "程式意外結束（代碼 $($process.ExitCode)），正在等：$What" }
        Start-Sleep -Milliseconds 300
    } while ((Get-Date) -lt $end)
    throw "等不到：$What"
}
function Find($Parent, [string]$Id) {
    $Parent.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::AutomationIdProperty, $Id))
}
function Press($Element) { $Element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Value($Element) { $Element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern) }
function Save-Screen([string]$Name) {
    $size = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = [System.Drawing.Bitmap]::new($size.Width, $size.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try { $graphics.CopyFromScreen(0, 0, 0, 0, $bitmap.Size); $bitmap.Save((Join-Path $Out "$Name.png")) }
    finally { $graphics.Dispose(); $bitmap.Dispose() }
}
function Get-MainWindow {
    Wait-For '主視窗' {
        $process.Refresh()
        if ($process.MainWindowHandle -ne 0) { $A::FromHandle($process.MainWindowHandle) }
    }
}
