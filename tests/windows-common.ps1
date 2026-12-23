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
# 用「加入檔案…」的系統對話框加入檔案，並等檔案出現在清單
function Add-WithDialog($Window, [string[]]$Paths) {
    # 按下後會等到對話框關閉才返回，所以用另一個執行緒按
    $button = Find $Window 'btnAddFiles'
    Start-ThreadJob { $b = $using:button; $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } | Out-Null
    Wait-For '檔案對話框' {
        $A::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::ClassNameProperty, '#32770')) |
            Where-Object { $_.Current.ProcessId -eq $process.Id } | Select-Object -First 1
    } | Out-Null
    # 對話框開啟時游標就在檔名欄位，直接貼上路徑再按 Enter
    # （PowerShell 7 的 UI Automation 認不出傳統對話框裡的輸入框，所以不從那裡找）
    Start-Sleep 2
    Set-Clipboard $(if ($Paths.Count -eq 1) { $Paths[0] } else { ($Paths | ForEach-Object { "`"$_`"" }) -join ' ' })
    [System.Windows.Forms.SendKeys]::SendWait('^v')
    Start-Sleep 1
    Save-Screen '2_選擇檔案'
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    Wait-For '清單中的檔案' {
        $Window.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, $Paths[0]))
    } | Out-Null
}
