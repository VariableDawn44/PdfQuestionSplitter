# 實際操作視窗：檢查更新 → 加入 PDF（系統檔案對話框）→ 開始轉換
# -Images 是應輸出的圖片數，0 表示不檢查
param([string]$App, [string]$Out, [int]$Images = 6, [string]$Pdf = '200_sample.pdf',
      # 指定時先把視窗縮成這個大小，並檢查按鈕位置與捲動
      [int]$Width = 0, [int]$Height = 0)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes

$A = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$pdfPath = Join-Path $PSScriptRoot $Pdf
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

    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $bounds = $window.Current.BoundingRectangle
    Write-Host "視窗 $bounds，螢幕可用範圍 $screen"
    # 視窗外框有看不見的邊界，容許少許誤差
    if ($bounds.Top -lt $screen.Top - 10 -or $bounds.Bottom -gt $screen.Bottom + 10) { throw '視窗超出螢幕' }
    Write-Host '✔ 視窗完整顯示在螢幕內'

    if ($Width) {
        $window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern).Resize($Width, $Height)
        Start-Sleep 1
        $bounds = $window.Current.BoundingRectangle
        if ($bounds.Width -gt $Width + 5) { throw "視窗沒有縮小：$bounds" }
        $list = (Find $window 'lstFiles').Current.BoundingRectangle
        foreach ($id in 'btnAddFiles', 'btnAddFolder', 'btnRemove', 'btnClear') {
            $r = (Find $window $id).Current.BoundingRectangle
            if ($r.Right -gt $bounds.Right -or $r.Top -lt $list.Bottom) { throw "$id 沒有排在清單下方：$r" }
        }
        Save-Screen '1_縮小'
        Write-Host '✔ 縮小後按鈕排在清單下方'

        $scroll = (Find $window 'scroll').GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
        if (-not $scroll.Current.VerticallyScrollable) { throw '視窗太矮時不能捲動' }
        $scroll.SetScrollPercent(-1, 100)
        Start-Sleep 1
        Save-Screen '1_捲動到底'
        $r = (Find $window 'txtLog').Current.BoundingRectangle
        if ($r.Bottom -gt $bounds.Bottom) { throw "捲到底仍看不到紀錄區：$r" }
        Write-Host '✔ 可以捲動到最下面'
    }

    Press (Find $window 'btnCheckUpdate')
    # GitHub 的查詢次數上限由整台機器共用，查不到時只提醒
    Wait-For '更新檢查結果' { $version.Current.Name -notlike '*檢查中*' } | Out-Null
    $banner = Find $window 'lblUpdate'
    Write-Host "✔ 檢查更新：$($version.Current.Name) $($banner.Current.Name)"
    if ($version.Current.Name -like '*無法檢查*') { Write-Host '::warning::這次無法連到 GitHub 查詢版本' }

    # 按下後會等到對話框關閉才返回，所以用另一個執行緒按
    $button = Find $window 'btnAddFiles'
    $job = Start-ThreadJob { $b = $using:button; $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
    Wait-For '檔案對話框' {
        $A::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::ClassNameProperty, '#32770')) |
            Where-Object { $_.Current.ProcessId -eq $process.Id } | Select-Object -First 1
    } | Out-Null
    # 對話框開啟時游標就在檔名欄位，直接貼上路徑再按 Enter
    # （PowerShell 7 的 UI Automation 認不出傳統對話框裡的輸入框，所以不從那裡找）
    Start-Sleep 2
    Set-Clipboard $pdfPath
    [System.Windows.Forms.SendKeys]::SendWait('^v')
    Start-Sleep 1
    Save-Screen '2_選擇檔案'
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    Wait-For '清單中的 PDF' {
        $window.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, $pdfPath))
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
