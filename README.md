# 術科題目轉圖片 (PdfQuestionSplitter)

把工科技藝競賽「05 電腦軟體設計」的術科 PDF 或 Word 檔，依題目（試題1、題目二、第三題…）切割，每一題輸出成一張長圖片。

介面使用 [Avalonia UI](https://avaloniaui.net/)，可在 Windows 與 macOS 執行。

## 需求

- Windows 10 (2004 以上) / 11 x64，處理掃描檔時需安裝「中文(繁體，台灣)」語言（用於 Windows 內建 OCR 辨識題目標題）
- 或 Apple Silicon 的 Mac，macOS 14 以上（使用 macOS 內建 OCR，不需另外安裝）
- 轉換 Word 檔（`.docx`、`.doc`）不需要另外安裝軟體，程式已內附 [LibreOffice](https://www.libreoffice.org/)；Windows 有安裝 Microsoft Word 時會優先使用

從 [Releases](https://github.com/VariableDawn44/PdfQuestionSplitter/releases) 下載的版本已包含 .NET，不需另外安裝。

## 使用方式

1. 執行 `PdfQuestionSplitter.exe`（Windows）或 `PdfQuestionSplitter.app`（macOS）。
2. 按「加入檔案…」或「加入資料夾…」，也可以直接把檔案拖曳到清單。
3. 按「選擇資料夾…」指定輸出位置，再按「開始轉換」；想先檢查切割位置時，改按「預覽與調整」。轉換中可以按「取消轉換」，已輸出的圖片會保留。
4. 輸出檔名例如 `114_Q5_加權框融合(Weighted Boxes Fusion, WBF).png`，並產生 `轉換紀錄.txt`。

macOS 版沒有經過 Apple 公證，第一次開啟若被擋下，請到「系統設定 → 隱私權與安全性」按「強制打開」。

## 預覽與調整

按「預覽與調整」會先辨識題目，再顯示整份試題和每題的切割線，確認後按「輸出圖片」：

- 拖曳切割線（或點選後按 ↑、↓ 鍵，加 Shift 移動較多）調整每題開始的位置；放開時會避開文字，不會把字切成兩半
- 修改題號與題目名稱，圖片的檔名會跟著改
- 「新增題目」會在目前畫面中央加一條切割線；「✕」刪除一題，內容併入前一題
- 取消勾選的題目不會輸出；灰色的部分是不會輸出的範圍

調整只保留到關閉程式為止，期間按「開始轉換」也會套用；更改解析度或檔案內容後會重新辨識。

## 設定

按右下角的「設定」開啟設定頁面，變更會立即套用並儲存：

- **一般**：記住視窗大小、轉換完成後開啟輸出資料夾、還原所有預設值
- **外觀**：跟隨系統、淺色或深色
- **輸出**：預設的輸出資料夾、解析度，以及是否各建子資料夾
- **更新**：立即檢查更新、是否在開啟程式時自動檢查
- **關於**：版本、專案頁面、隱私權說明與第三方授權

設定存放在 `%APPDATA%\PdfQuestionSplitter`（Windows）或 `~/Library/Application Support/PdfQuestionSplitter`（macOS）。

## 檢查更新

第一次開啟時會詢問是否要自動檢查更新；同意後，每次開啟視窗會向 GitHub 查詢最新版本（可在設定中更改），有新版時在視窗上方顯示「前往下載」；也可以按右下角的「檢查更新」。程式只會查詢版本，不會自動下載或安裝；沒有網路時不影響使用。命令列模式不會檢查更新。

## 隱私權

所有轉換都在你的電腦上進行，不會上傳試題。唯一會自動進行的連線是上述的檢查更新，而且要你同意才會開啟；GitHub 會收到你的 IP 位址與程式版本。詳見 [隱私權說明](PRIVACY.md)。

## 從原始碼建置

需要 .NET 10 SDK 以上（Visual Basic）。

```
# Windows
dotnet run --project PdfQuestionSplitter -f net10.0-windows10.0.19041.0
# macOS
dotnet run --project PdfQuestionSplitter -f net10.0
```

`./publish.sh`（在 macOS 上執行，需要 `brew install msitools`）會下載官方的 LibreOffice，並在 `release/` 產生兩個平台的壓縮檔。從原始碼直接執行時沒有內附 LibreOffice，會使用電腦上安裝的版本。

## 命令列批次模式

```
PdfQuestionSplitter.exe --out 輸出資料夾 [--dpi 150] [--nosub] [--dump] 檔案或資料夾 ...
```

| 參數 | 說明 |
|---|---|
| `--out` | 輸出資料夾（必填） |
| `--dpi` | 解析度，100～300，預設 150 |
| `--nosub` | 不要依年度建立子資料夾 |
| `--dump` | 另外輸出讀到的文字與位置（除錯用） |

命令列模式不會開啟視窗。macOS 的執行檔在 `PdfQuestionSplitter.app/Contents/MacOS/PdfQuestionSplitter`。

結束代碼：全部成功為 0，有任何失敗或中途取消（Ctrl+C）為 1。

## 運作方式

1. Word 檔先用 Microsoft Word（Windows 有安裝時）或內附的 LibreOffice 轉成暫存的 PDF（原始檔不會修改，暫存檔用完就刪除）。
2. PDFium（[PDFtoImage](https://github.com/sungaila/PDFtoImage)）將每頁轉成圖片。
3. 先讀取 PDF 內建的文字，找出題目標題的位置；掃描檔或讀到的標題有缺漏時，改用作業系統內建的 OCR（Windows：`Windows.Media.Ocr`，macOS：Vision）。
4. 從一題標題切到下一題標題，跨頁時上下拼接，並去除頁碼與空白邊。頁碼除了看文字，也會看位置：至少半數頁面的頁尾在相同的左右位置都有數字大小的內容，就當作頁碼。

## 已知限制

- 用 LibreOffice 轉換 Word 檔時，排版和字型可能與 Word 略有不同；需要完全一致時，請先用 Word 另存成 PDF。
- 資料夾中有檔名相同的 PDF 和 Word 檔時，只會加入 PDF。
- 掃描檔的題目名稱來自 OCR，少數字可能辨識錯誤（題目內容不受影響）。
- 頁碼和題目內容排在同一列時不會移除（例如 106 年第 1 頁），以免切到題目。
- 原始試題沒有寫題目名稱時（例如 111 年第 6 題），檔名只有題號。

## 授權

本專案以 MIT License 授權，詳見 [LICENSE](LICENSE)。發布的壓縮檔包含的第三方元件與授權全文列在 [licenses](licenses/README.txt)。

本程式不提供試題，也不授予試題的任何權利。轉換與分享前，請自行確認有權使用該份試題。
