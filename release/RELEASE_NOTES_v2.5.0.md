# 術科題目轉圖片 v2.5.0

輸出前可以先預覽並調整切割位置，也可以直接轉換 Word 檔、中途取消轉換。

## 下載

- Windows 10 (2004 以上) / 11 x64：`PdfQuestionSplitter_v2.5.0_win-x64.zip`
- macOS 14 以上（Apple Silicon）：`PdfQuestionSplitter_v2.5.0_osx-arm64.zip`

解壓縮後即可執行，不需另外安裝 .NET。

## 新功能

- **預覽與調整**：輸出前先查看每題的切割線，可以拖曳位置、修改題號與題目名稱、新增或刪除題目，或設定某一題不輸出
- **直接加入 Word 檔**（`.docx`、`.doc`）：Windows 需安裝 Microsoft Word 或 [LibreOffice](https://www.libreoffice.org/)，macOS 需安裝 LibreOffice；只轉換 PDF 則不需要。原始檔不會修改
- **取消轉換**：轉換中按「取消轉換」就會停止，已輸出的圖片會保留；轉換中關閉視窗時會先詢問

## 改善

- 掃描檔的「試題」被 OCR 認成「战題」時，也能找到題目
- macOS：命令列轉換失敗時，不再把紀錄寫進 App 裡（會讓 App 的簽章失效）

## 注意事項

- 頁碼和題目內容排在同一列時不會移除，以免切到題目
- 掃描檔的題目名稱仍可能有少數錯字（題目內容不受影響）
- Windows 處理掃描檔時，需安裝「中文(繁體，台灣)」語言；沒有安裝時可能會改成每頁輸出一張圖片
- macOS 版沒有經過 Apple 公證，第一次開啟若被擋下，請到「系統設定 → 隱私權與安全性」按「強制打開」
- 用 LibreOffice 轉換 Word 檔時，排版可能與 Word 略有不同；需要完全一致時，請先用 Word 另存成 PDF
