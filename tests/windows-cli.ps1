# 用命令列轉換範例試題，檢查題數、題目名稱與圖片高度
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$pdf = Join-Path $PSScriptRoot '200_sample.pdf'
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

# 程式是視窗類型，接上管線 PowerShell 才會等它結束
& (Resolve-Path $App).Path --out $Out --dump $pdf | Out-File (Join-Path $Out 'log.txt')
if ($LASTEXITCODE -ne 0) { throw "程式結束代碼 $LASTEXITCODE" }

# 高度是 macOS 版的結果；內容被切掉或併入別題時會差很多
$expected = @(
    @{ Title = '巴斯卡三角形';   Height = 1390 }
    @{ Title = '最短配送路線';   Height = 1597 }
    @{ Title = '資料封包重組器'; Height = 455 }
    @{ Title = '霍夫曼編碼';     Height = 1582 }
    @{ Title = '共享停車位';     Height = 421 }
    @{ Title = '邊緣偵測';       Height = 1599 }
)
$images = @(Get-ChildItem $Out -Recurse -Filter *.png)
$failed = $images.Count -ne $expected.Count
Write-Host "共 $($images.Count) 張圖片（應為 $($expected.Count)）"
for ($i = 0; $i -lt $expected.Count; $i++) {
    $want = $expected[$i]
    $file = $images | Where-Object Name -Like "200_Q$($i + 1)*" | Select-Object -First 1
    if (-not $file) { Write-Host "✖ 缺少第 $($i + 1) 題"; $failed = $true; continue }
    $bitmap = [System.Drawing.Image]::FromFile($file.FullName)
    $height = $bitmap.Height
    $bitmap.Dispose()
    $ok = [Math]::Abs($height - $want.Height) -le 25
    if (-not $ok) { $failed = $true }
    Write-Host "$(if ($ok) { '✔' } else { '✖' }) $($file.Name)：高 $height（macOS $($want.Height)）"
    # 題目名稱來自 OCR，可能有錯字，只提醒
    if ($file.Name -notlike "*$($want.Title)*") { Write-Host "::warning::第 $($i + 1) 題的名稱與預期不同：$($file.Name)" }
}
if ($failed) {
    Get-ChildItem $Out -Recurse -Filter *OCR.txt | Get-Content -Encoding utf8 | Write-Host
    throw '命令列測試失敗'
}
