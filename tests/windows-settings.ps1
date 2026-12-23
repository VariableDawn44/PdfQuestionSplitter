# 用滑鼠操作設定頁面：切成深色、改預設值 → 重新開啟後沿用 → 切成淺色 → 還原預設值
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
function Open-Page([string]$Tab) {
    if (-not (Find $window 'btnBack')) { Click-On (Find $window 'btnSettings') }
    Click-On (Wait-For "設定分類 $Tab" { Find $window "tab$Tab" })
}
function Assert-Saved([string]$Name, $Expected) {
    $saved = (Get-Content $settings -Raw | ConvertFrom-Json).$Name
    if ($saved -ne $Expected) { throw "設定檔的 $Name 是 $saved（應為 $Expected）" }
}
function Select-Theme([string]$Name) {
    Open-Page 'Appearance'
    Click-On (Find $window "opt$Name")
    Assert-Saved 'Theme' $Name
}
function Is-Checked([string]$Id) {
    (Find $window $Id).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On'
}
# 視窗左側空白處的顏色
function Assert-Background([string]$Color, [string]$What) {
    $r = $window.Current.BoundingRectangle
    $bitmap = [System.Drawing.Bitmap]::new(1, 1)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen([int]$r.X + 8, [int]($r.Y + $r.Height / 2), 0, 0, $bitmap.Size)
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
    if (-not (Find $window 'btnAskNo')) { throw '第一次開啟沒有詢問是否自動檢查更新' }
    if ((Find $window 'lblVersion').Current.Name -like '*（*') { throw '同意之前就檢查了更新' }
    Click-On (Find $window 'btnAskNo')
    Assert-Saved 'AutoCheckUpdateAsked' $true
    Assert-Saved 'AutoCheckUpdate' $false
    if (Find $window 'btnAskNo') { throw '選擇後仍顯示詢問' }
    Write-Host '✔ 第一次開啟先詢問，選擇後不再顯示'
    Click-On (Find $window 'btnSettings')
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    Start-Sleep -Milliseconds 700
    if (Find $window 'btnBack') { throw '按 Esc 沒有返回主畫面' }
    Write-Host '✔ 按 Esc 返回主畫面'
    Select-Theme 'Dark'
    Assert-Background '202020' '切成深色'
    foreach ($tab in 'General', 'Appearance', 'Update', 'About', 'Output') {
        Open-Page $tab
        Save-Screen "設定_$tab"
    }
    Click-On (Find $window 'chkDefaultSubFolder')
    Assert-Saved 'SubFolder' $false
    Click-On (Find $window 'btnBack')
    if (Is-Checked 'chkSubFolder') { throw '預設值沒有套用到主畫面' }
    Write-Host '✔ 預設值已套用到主畫面'
    Close-App

    $process = Start-Process $exe -PassThru
    $window = Get-MainWindow
    Start-Sleep 3
    Save-Screen '重新開啟'
    if (Find $window 'btnAskNo') { throw '重新開啟後又詢問一次' }
    Assert-Background '202020' '重新開啟後仍是深色'
    if (Is-Checked 'chkSubFolder') { throw '重新開啟後沒有沿用預設值' }
    Write-Host '✔ 重新開啟後沿用預設值'
    Select-Theme 'Light'
    Assert-Background 'ffffff' '切成淺色'
    Open-Page 'General'
    Click-On (Find $window 'btnReset')
    Assert-Saved 'Theme' 'System'
    Assert-Saved 'SubFolder' $true
    Write-Host '✔ 還原所有預設值'
    Close-App
}
catch {
    Save-Screen '失敗'
    throw
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
}
