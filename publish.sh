#!/bin/bash
# 產生 GitHub Release 用的壓縮檔（在 macOS 上執行，需要 msitools）：
#   release/PdfQuestionSplitter_v版本_win-x64.zip
#   release/PdfQuestionSplitter_v版本_osx-arm64.zip（.app）
set -euo pipefail
cd "$(dirname "$0")"

project=PdfQuestionSplitter/PdfQuestionSplitter.vbproj
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$project")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p release

name="PdfQuestionSplitter_v$version"
dotnet publish "$project" -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained \
  -p:DebugType=none -o "$work/$name"
rm -f "$work/$name"/*.pdb   # 原生函式庫的除錯符號，執行時用不到
./office.sh win "$work/$name/LibreOffice"
rm -f "release/${name}_win-x64.zip"
(cd "$work" && zip -qry - "$name") > "release/${name}_win-x64.zip"

# 確認實際附帶的每個套件與版本都列在 licenses/README.txt，避免更新套件後漏改授權文件
grep -q "^LibreOffice .* $(sed -n 's/^version=//p' office.sh) " licenses/README.txt || { echo "licenses/README.txt 的 LibreOffice 版本不符"; exit 1; }
check_licenses() {
  local dir=$1 missing=0 id ver
  for f in LICENSE.txt PRIVACY.txt licenses/README.txt; do
    [ -s "$dir/$f" ] || { echo "缺少 $f"; missing=1; }
  done
  while IFS=/ read -r id ver; do
    case "$id" in
      PdfQuestionSplitter) continue ;;
      runtimepack.*) id=${id#runtimepack.}; id=${id%.win-x64}; id=${id%.osx-arm64} ;;
      Avalonia.Angle.*) ;;
      Avalonia*) id=Avalonia ;;
      SkiaSharp*) id=SkiaSharp ;;
      HarfBuzzSharp*) id=HarfBuzzSharp ;;
      bblanchon.PDFium*) id=bblanchon.PDFium ;;
    esac
    awk -v id="$id" -v ver="$ver" '$1 == id && index($0, " " ver " ") { ok = 1 } END { exit !ok }' \
      licenses/README.txt || { echo "licenses/README.txt 沒有列出 $id $ver"; missing=1; }
  done < <(sed -n '/"libraries": {/,$ s:^    "\([^"]*/[^"]*\)"\: {$:\1:p' "$dir/PdfQuestionSplitter.deps.json")
  return $missing
}
check_licenses "$work/$name"

app="$work/PdfQuestionSplitter.app"
mkdir -p "$app/Contents/MacOS"
dotnet publish "$project" -c Release -f net10.0 -r osx-arm64 --self-contained \
  -p:DebugType=none -o "$app/Contents/MacOS"
check_licenses "$app/Contents/MacOS"
cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>PdfQuestionSplitter</string>
  <key>CFBundleDisplayName</key><string>術科題目轉圖片</string>
  <key>CFBundleIdentifier</key><string>io.github.variabledawn44.pdfquestionsplitter</string>
  <key>CFBundleExecutable</key><string>PdfQuestionSplitter</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$version</string>
  <key>CFBundleVersion</key><string>$version</string>
  <key>CFBundleDevelopmentRegion</key><string>zh-Hant</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
codesign --force --deep --sign - "$app"
# LibreOffice 在簽署之後才放進來，外層再簽一次（不用 --deep），才不會蓋掉它的官方簽章
mkdir -p "$app/Contents/Resources"
./office.sh mac "$app/Contents/Resources"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
signature=$(codesign -dv "$app/Contents/Resources/LibreOffice.app" 2>&1)
[[ $signature == *TeamIdentifier=7P5S3ZLCN7* ]] || { echo "LibreOffice 的官方簽章不見了"; exit 1; }
rm -f "release/${name}_osx-arm64.zip"
ditto -c -k --keepParent "$app" "release/${name}_osx-arm64.zip"

ls -lh release/*.zip
