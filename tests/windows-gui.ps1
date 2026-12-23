# 實際操作視窗：檢查更新 → 加入 PDF（系統檔案對話框）→ 開始轉換
# -Images 是應輸出的圖片數，0 表示不檢查
param([string]$App, [string]$Out, [int]$Images = 6)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes

$A = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$pdf = Join-Path $PSScriptRoot '200_sample.pdf'
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$folder = Join-Path $Out 'images'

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

$process = Start-Process (Resolve-Path $App).Path -PassThru
try {
    $window = Wait-For '主視窗' {
        $process.Refresh()
        if ($process.MainWindowHandle -ne 0) { $A::FromHandle($process.MainWindowHandle) }
    }
    $version = Wait-For '版本文字' { Find $window 'lblVersion' }
    Start-Sleep 3
    Save-Screen '1_開啟'
    Write-Host "✔ 視窗已開啟：$($version.Current.Name)"

    Press (Find $window 'btnCheckUpdate')
    # GitHub 的查詢次數上限由整台機器共用，查不到時只提醒
    Wait-For '更新檢查結果' { $version.Current.Name -notlike '*檢查中*' } | Out-Null
    $banner = Find $window 'lblUpdate'
    Write-Host "✔ 檢查更新：$($version.Current.Name) $($banner.Current.Name)"
    if ($version.Current.Name -like '*無法檢查*') { Write-Host '::warning::這次無法連到 GitHub 查詢版本' }

    # 按下後會等到對話框關閉才返回，所以用另一個執行緒按
    $button = Find $window 'btnAddFiles'
    $job = Start-ThreadJob { $b = $using:button; $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
    $dialog = Wait-For '檔案對話框' {
        $A::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::ClassNameProperty, '#32770')) |
            Where-Object { $_.Current.ProcessId -eq $process.Id } | Select-Object -First 1
    }
    $name = Wait-For '檔名欄位' {
        $dialog.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::AutomationIdProperty, '1148')) |
            Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Edit } | Select-Object -First 1
    }
    (Value $name).SetValue($pdf)
    Save-Screen '2_選擇檔案'
    Press ($dialog.FindFirst($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($A::AutomationIdProperty, '1')))
    Wait-For '清單中的 PDF' {
        $window.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, $pdf))
    } | Out-Null
    Write-Host '✔ 已用檔案對話框加入 PDF'

    (Value (Find $window 'txtOut')).SetValue($folder)
    Press (Find $window 'btnStart')
    $log = Find $window 'txtLog'
    Wait-For '轉換完成' { (Value $log).Current.Value -like '*完成：*' } 120 | Out-Null
    Start-Sleep 1
    Save-Screen '3_轉換完成'
    Write-Host (Value $log).Current.Value
    $count = @(Get-ChildItem $folder -Recurse -Filter *.png -ErrorAction Ignore).Count
    if ($Images -and $count -ne $Images) { throw "視窗轉換輸出 $count 張圖片（應為 $Images）" }
    Write-Host "✔ 視窗轉換輸出 $count 張圖片"

    $process.CloseMainWindow() | Out-Null
    if (-not $process.WaitForExit(10000)) { throw '視窗關不掉' }
    Write-Host "✔ 正常關閉（代碼 $($process.ExitCode)）"
}
catch {
    Save-Screen '失敗'
    throw
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
}
