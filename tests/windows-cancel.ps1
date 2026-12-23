# 轉換中取消 → 可以重新開始 → 轉換中關閉視窗並確認取消
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/windows-common.ps1
New-Item -ItemType Directory -Force "$Out/pdf" | Out-Null
$Out = (Resolve-Path $Out).Path
$folder = Join-Path $Out 'images'
# 複製多份，才來得及在轉換完之前取消（檔案對話框的檔名欄位最多約 260 字，放不下更多檔案）
$paths = 301..303 | ForEach-Object {
    Copy-Item (Join-Path $PSScriptRoot '200_sample.pdf') "$Out/pdf/$_.pdf"
    Join-Path $Out "pdf\$_.pdf"
}
$all = $paths.Count * 6

function Start-Conversion {
    Press (Find $window 'btnStart')
    Wait-For '取消按鈕' { $b = Find $window 'btnCancel'; if ($b -and $b.Current.IsEnabled) { $b } }
}

# 解析度調高，轉換才會夠久
$settings = Join-Path $env:APPDATA 'PdfQuestionSplitter/settings.json'
New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
'{"AutoCheckUpdateAsked":true,"Dpi":300}' | Set-Content $settings

$process = Start-Process (Resolve-Path $App).Path -PassThru
try {
    $window = Get-MainWindow
    Start-Sleep 3
    Add-WithDialog $window $paths
    (Value (Find $window 'txtOut')).SetValue($folder)
    $log = Find $window 'txtLog'

    $cancel = Start-Conversion
    Press $cancel
    Save-Screen '3_取消'
    Wait-For '取消完成' { (Value $log).Current.Value -like '*已取消：*' } | Out-Null
    $count = @(Get-ChildItem $folder -Recurse -Filter *.png -ErrorAction Ignore).Count
    if ($count -ge $all) { throw "取消後仍全部輸出（$count 張）" }
    Write-Host "✔ 取消轉換，已輸出 $count/$all 張"
    if (-not (Find $window 'btnStart')) { throw '取消後不能重新開始' }

    Start-Conversion | Out-Null
    $process.CloseMainWindow() | Out-Null
    $confirm = Wait-For '確認視窗' {
        $window.FindFirst($Scope::Subtree, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, '取消並關閉'))
        $A::RootElement.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($A::ProcessIdProperty, $process.Id)) |
            ForEach-Object { $_.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, '取消並關閉')) }
    }
    Save-Screen '4_確認關閉'
    Press @($confirm)[0]
    if (-not $process.WaitForExit(15000)) { throw '確認後沒有關閉' }
    Write-Host "✔ 轉換中確認取消並關閉（代碼 $($process.ExitCode)）"
}
catch {
    if ($log -and -not $process.HasExited) { Write-Host (Value $log).Current.Value }
    Save-Screen '失敗'
    throw
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
    Remove-Item $settings -ErrorAction Ignore
}
