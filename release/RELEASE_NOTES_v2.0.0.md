# 術科題目轉圖片 v2.0.0

介面改用 Avalonia UI，新增 macOS 版。

## 下載

- Windows 10 (2004 以上) / 11 x64：`PdfQuestionSplitter_v2.0.0_win-x64.zip`
- macOS 14 以上（Apple Silicon）：`PdfQuestionSplitter_v2.0.0_osx-arm64.zip`

解壓縮後即可執行，不需另外安裝 .NET。

## 變更

- 介面由 WinForms 改為 Avalonia UI，支援深色模式
- 新增 macOS 版，使用 macOS 內建 OCR
- PDF 轉圖改用 PDFium，切題規則與 v1.0.0 相同
- 命令列批次模式不再開啟視窗，直接在終端機顯示紀錄

## 注意事項

- Windows 需安裝「中文(繁體，台灣)」語言，內建 OCR 才能辨識題目標題
- macOS 版沒有經過 Apple 公證，第一次開啟若被擋下，請到「系統設定 → 隱私權與安全性」按「強制打開」
- 已在 macOS 上以自製的範例 PDF 測試；Windows 版只確認可以建置，尚未實機測試。若有問題可改用 v1.0.0
- 檔名中的題目名稱來自 OCR，少數字可能辨識錯誤（圖片內容不受影響）
