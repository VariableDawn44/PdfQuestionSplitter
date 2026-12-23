#!/bin/bash
# 產生 GitHub Release 用的壓縮檔（在 macOS 上執行）：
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
rm -f "release/${name}_win-x64.zip"
(cd "$work" && zip -qry - "$name") > "release/${name}_win-x64.zip"

app="$work/PdfQuestionSplitter.app"
mkdir -p "$app/Contents/MacOS"
dotnet publish "$project" -c Release -f net10.0 -r osx-arm64 --self-contained \
  -p:DebugType=none -o "$app/Contents/MacOS"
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
rm -f "release/${name}_osx-arm64.zip"
ditto -c -k --keepParent "$app" "release/${name}_osx-arm64.zip"

ls -lh release/*.zip
