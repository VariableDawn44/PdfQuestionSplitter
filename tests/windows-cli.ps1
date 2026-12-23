# 用命令列轉換範例試題，檢查題數、題目名稱與圖片高度
# 200_sample.pdf 有內建文字（題目名稱必須完全正確）；201_scan.pdf 只有圖片，會用到 OCR
# 202_word.docx 會先用 LibreOffice 轉成 PDF，排版隨字型而不同，所以不檢查高度
param([string]$App, [string]$Out, [string]$Pdf = '200_sample.pdf')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
[Console]::OutputEncoding = [Text.Encoding]::UTF8   # 紀錄才不會變成問號

$source = Join-Path $PSScriptRoot $Pdf
$prefix = $Pdf.Substring(0, 3)
$scan = $Pdf -like '*scan*'
$word = $Pdf -like '*.docx'
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

# 程式是視窗類型，接上管線 PowerShell 才會等它結束
& (Resolve-Path $App).Path --out $Out --dump $source | Out-File (Join-Path $Out 'log.txt')
if ($LASTEXITCODE -ne 0) { throw "程式結束代碼 $LASTEXITCODE" }

# 已逐張確認內容完整、頁碼已移除時的高度；內容被切掉、併入別題或留下頁碼時會不同
$expected = @(
    @{ Title = '設計一支巴斯卡三角形程式';   Height = 1302 }
    @{ Title = '最短配送路線(Shortest Delivery Path)';   Height = 1511 }
    @{ Title = '資料封包重組器'; Height = 453 }
    @{ Title = '霍夫曼編碼(Huffman encoding)';     Height = 1040 }
    @{ Title = '共享停車位';     Height = 420 }
    @{ Title = '影像處理之邊緣偵測';       Height = 512 }
)
$images = @(Get-ChildItem $Out -Recurse -Filter *.png)
$failed = $images.Count -ne $expected.Count
Write-Host "共 $($images.Count) 張圖片（應為 $($expected.Count)）"
for ($i = 0; $i -lt $expected.Count; $i++) {
    $want = $expected[$i]
    $file = $images | Where-Object Name -Like "${prefix}_Q$($i + 1)_*" | Select-Object -First 1
    if (-not $file) { Write-Host "✖ 缺少第 $($i + 1) 題"; $failed = $true; continue }
    $bitmap = [System.Drawing.Image]::FromFile($file.FullName)
    $height = $bitmap.Height
    $bitmap.Dispose()
    $ok = $word -or [Math]::Abs($height - $want.Height) -le 10
    if (-not $ok) { $failed = $true }
    Write-Host "$(if ($ok) { '✔' } else { '✖' }) $($file.Name)：高 $height（應為 $($want.Height)）"
    if ($file.BaseName -ne "${prefix}_Q$($i + 1)_$($want.Title)") {
        # OCR 可能有錯字，只提醒；內建文字則必須正確
        Write-Host "$(if ($scan) { '::warning::' } else { '✖ ' })第 $($i + 1) 題的名稱與預期不同：$($file.Name)"
        if (-not $scan) { $failed = $true }
    }
}
$source = Get-Content (Join-Path $Out '轉換紀錄.txt') -Encoding utf8 -Raw
if (($source -like '*（OCR）*') -ne $scan) { Write-Host '✖ 讀取文字的方式與預期不同'; $failed = $true }
if ($failed) {
    Get-ChildItem $Out -Recurse -Filter *OCR.txt | Get-Content -Encoding utf8 | Write-Host
    throw '命令列測試失敗'
}
