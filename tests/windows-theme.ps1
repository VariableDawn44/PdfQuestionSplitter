# 用滑鼠操作「設定 → 外觀」：切成深色 → 重新開啟仍是深色 → 切成淺色 → 改回跟隨系統
param([string]$App, [string]$Out)
$ErrorActionPreference = 'Stop'
. $PSScriptRoot/windows-common.ps1
Add-Type -Namespace Native -Name Mouse -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, System.UIntPtr extra);
'@
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$settings = Join-Path $env:APPDATA 'PdfQuestionSplitter/settings.json'

function Click-On($Element) {
    $r = $Element.Current.BoundingRectangle
    [Native.Mouse]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 300
    [Native.Mouse]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [Native.Mouse]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 700
}
# 選單是另一個視窗，所以從桌面往下找
function Find-Menu([string]$Id) {
    Wait-For "選單項目 $Id" {
        $A::RootElement.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($A::ProcessIdProperty, $process.Id)) |
            ForEach-Object { Find $_ $Id } | Select-Object -First 1
    }
}
function Select-Theme([string]$Name) {
    Click-On (Find $window 'btnSettings')
    Click-On (Find-Menu 'mnuTheme')
    $item = Find-Menu "mnuTheme$Name"
    Save-Screen "選單_$Name"
    Click-On $item
    $saved = (Get-Content $settings -Raw | ConvertFrom-Json).Theme
    if ($saved -ne $Name) { throw "設定檔存的是 $saved（應為 $Name）" }
}
# 視窗左側空白處的顏色
function Assert-Background([string]$Color, [string]$What) {
    $r = $window.Current.BoundingRectangle
    $bitmap = [System.Drawing.Bitmap]::new(1, 1)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen([int]$r.X + 16, [int]($r.Y + $r.Height / 2), 0, 0, $bitmap.Size)
    $actual = '{0:x2}{1:x2}{2:x2}' -f $bitmap.GetPixel(0, 0).R, $bitmap.GetPixel(0, 0).G, $bitmap.GetPixel(0, 0).B
    $graphics.Dispose(); $bitmap.Dispose()
    if ($actual -ne $Color) { throw "${What}：背景是 #$actual（應為 #$Color）" }
    Write-Host "✔ ${What}：背景 #$actual"
}
function Close-App {
    $process.CloseMainWindow() | Out-Null
    if (-not $process.WaitForExit(10000)) { throw '視窗關不掉' }
}

$exe = (Resolve-Path $App).Path
$process = Start-Process $exe -PassThru
try {
    $window = Get-MainWindow
    Start-Sleep 3
    Select-Theme 'Dark'
    Assert-Background '202020' '切成深色'
    Close-App

    $process = Start-Process $exe -PassThru
    $window = Get-MainWindow
    Start-Sleep 3
    Save-Screen '重新開啟'
    Assert-Background '202020' '重新開啟後仍是深色'
    Select-Theme 'Light'
    Assert-Background 'ffffff' '切成淺色'
    Select-Theme 'System'
    Write-Host '✔ 改回跟隨系統'
    Close-App
}
catch {
    Save-Screen '失敗'
    throw
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
}
