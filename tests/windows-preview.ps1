# 預覽與調整：開啟預覽 → 改名稱、刪除一題、一題不輸出 → 輸出 → 檢查檔名
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/windows-common.ps1
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$folder = Join-Path $Out 'images'
function Find-Name([string]$Name) {
    $window.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, $Name))
}

$process = Start-Process (Resolve-Path $App).Path -PassThru
try {
    $window = Get-MainWindow
    Start-Sleep 3
    Add-WithDialog $window @(Join-Path $PSScriptRoot '200_sample.pdf')
    (Value (Find $window 'txtOut')).SetValue($folder)

    Press (Find $window 'btnPreview')
    $title = Wait-For '預覽頁面' { Find-Name '第 1 題的名稱' } 60
    Start-Sleep 2
    Save-Screen '3_預覽'
    if ((Value $title).Current.Value -ne '設計一支巴斯卡三角形程式') { throw "題目名稱不對：$((Value $title).Current.Value)" }
    Write-Host '✔ 預覽頁面顯示辨識結果'

    (Value $title).SetValue('改過的名稱')
    Press (Find-Name '刪除第 3 題')
    (Find-Name '輸出第 6 題').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Start-Sleep 1
    Save-Screen '4_調整後'
    Press (Find $window 'btnExport')
    $log = Wait-For '主畫面' { Find $window 'txtLog' }
    Wait-For '轉換完成' { (Value $log).Current.Value -like '*完成：*' } 60 | Out-Null
    Save-Screen '5_輸出完成'
    Write-Host (Value $log).Current.Value

    $names = @(Get-ChildItem $folder -Recurse -Filter *.png | Sort-Object Name | ForEach-Object { $_.BaseName -replace '^(200_Q\d+).*?(改過的名稱)?$', '$1$2' })
    $want = '200_Q1改過的名稱,200_Q2,200_Q4,200_Q5'
    if (($names -join ',') -ne $want) { throw "輸出的圖片不對：$($names -join ',')（應為 $want）" }
    Write-Host '✔ 依調整結果輸出'
    $process.CloseMainWindow() | Out-Null
    if (-not $process.WaitForExit(10000)) { throw '視窗關不掉' }
}
catch {
    Save-Screen '失敗'
    throw
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
}
