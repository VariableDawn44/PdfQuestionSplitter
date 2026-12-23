#!/bin/bash
# 取得要內附的 LibreOffice（轉換 Word 檔用），由 publish.sh 與 GitHub Actions 呼叫：
#   office.sh win 目的資料夾    → 目的資料夾/program/soffice.exe，只留下轉檔需要的檔案
#   office.sh mac 目的資料夾    → 目的資料夾/LibreOffice.app，完全不修改，才能保留官方簽章
# 從官方網站下載並核對 SHA-256，下載的檔案會留著下次使用。
# 在 macOS 上解開 Windows 安裝檔需要 msitools（brew install msitools）。
set -euo pipefail

version=26.8.4
base=https://download.documentfoundation.org/libreoffice/stable/$version
cache=${OFFICE_CACHE:-$HOME/Library/Caches/PdfQuestionSplitter-build}
platform=$1
dest=$2
mkdir -p "$cache" "$dest"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

download() {   # 路徑 SHA-256
  local file=$cache/${1##*/}
  if [ ! -f "$file" ]; then
    curl -sSfL --retry 3 -o "$file.part" "$base/$1"
    mv "$file.part" "$file"
  fi
  local actual
  actual=$( (command -v sha256sum >/dev/null && sha256sum < "$file" || shasum -a 256 < "$file") | cut -d' ' -f1)
  [ "$actual" = "$2" ] || { echo "$file 的 SHA-256 不符" >&2; exit 1; }
}

if [ "$platform" = mac ]; then
  name=LibreOffice_${version}_MacOS_aarch64.dmg
  download "mac/aarch64/$name" f12ba7fd6704a3c18b0db57aeccdb6b2e7f5dd324226450866ac2c5ceaf0c5ae
  hdiutil attach -quiet -nobrowse -readonly -mountpoint "$work/dmg" "$cache/$name"
  trap 'hdiutil detach -quiet "$work/dmg"; rm -rf "$work"' EXIT
  ditto "$work/dmg/LibreOffice.app" "$dest/LibreOffice.app"
  codesign --verify --deep --strict "$dest/LibreOffice.app"
  exit
fi

# 解開安裝檔很慢，整理好的結果留著，腳本沒有修改時直接使用
ready=$cache/win-$(cksum < "$0" | cut -d' ' -f1)
if [ -d "$ready" ]; then
  cp -R "$ready/." "$dest"
  exit
fi

name=LibreOffice_${version}_Win_x86-64.msi
download "win/x86_64/$name" ee44cbdb322e78eb730ccc4f6a3363443f71918b8ac7970dd3297a44da4588db
if command -v msiextract >/dev/null; then
  msiextract -C "$work/msi" "$cache/$name" >/dev/null &
  # 安裝檔裡有 x64、ARM64、x86 三套同名的 Visual C++ 執行階段，msiextract 會讓它們互相覆蓋，
  # 所以另外依內部名稱取出 x64 版
  mkdir "$work/cab" "$work/runtime"
  msiinfo extract "$cache/$name" libreoffice1.cab > "$work/office.cab"
  gcab -x -n -C "$work/cab" "$work/office.cab" >/dev/null
  wait $!
  for f in "$work"/cab/*140*.dll_amd64.*; do
    n=${f##*/}
    cp "$f" "$work/runtime/${n%%_amd64.*}"
  done
  runtime=$work/runtime
else
  MSYS_NO_PATHCONV=1 msiexec /a "$(cygpath -w "$cache/$name")" /qn TARGETDIR="$(cygpath -w "$work")\\msi"
  runtime=$work/msi/System64
fi
root=$(dirname "$(dirname "$(find "$work/msi" -name soffice.bin)")")
cp -R "$root/." "$dest"

# 沒有安裝 Visual C++ 執行階段的電腦也要能用
cp "$runtime"/*140*.dll "$dest/program/"
# 試題常用字型的替代字型（寬度相同，排版才不會跑掉）
fonts=$(dirname "$(find "$work/msi" -name Carlito-Regular.ttf | head -1)")
cp "$fonts"/{Carlito,Caladea,Liberation}*.ttf "$dest/program/resource/common/fonts/"

cd "$dest"
# 字典、說明、圖庫、範本、圖示、Python，以及更新程式
rm -rf Fonts System System64 *.msi help readmes share/{extensions,gallery,template,wizards,Scripts,firebird,autotext,wordbook,tipoftheday,xpdfimport} \
  share/config/images_*.zip program/{python-core-*,python*,xpdfimport.exe,updater*,update_service*,mar.exe,quickstart.exe}
# 只留英文與繁體中文的介面文字
find program/resource -mindepth 1 -maxdepth 1 -type d ! -name common ! -name 'en*' ! -name 'zh_TW' -exec rm -rf {} +
find share/registry \( -name '*angpack*.xcd' -o -name 'registry_*.xcd' \) ! -name '*en-US.xcd' ! -name '*zh-TW.xcd' -delete
for f in program/{soffice.exe,soffice.bin,vcruntime140.dll,vcruntime140_1.dll,msvcp140.dll,swlo.dll} \
         program/resource/common/fonts/{opens___,Carlito-Regular,LiberationSerif-Regular}.ttf \
         share/registry/{main,Langpack-en-US}.xcd LICENSE.html NOTICE; do
  [ -s "$f" ] || { echo "內附的 LibreOffice 缺少 $f" >&2; exit 1; }
done
# 每個程式檔都必須是 x64（PE 標頭的機器類型為 8664）
for f in program/soffice.bin program/*140*.dll; do
  offset=$(od -An -tu4 -j60 -N4 "$f" | tr -d ' ')
  machine=$(od -An -tx2 -j$((offset + 4)) -N2 "$f" | tr -d ' ')
  [ "$machine" = 8664 ] || { echo "$f 不是 x64（$machine）" >&2; exit 1; }
done
cp -R . "$ready.part"
mv "$ready.part" "$ready"
