# 隱私權說明

最後更新：2026-12-23　｜　[English](#privacy-notice-english)

「術科題目轉圖片」(PdfQuestionSplitter) 由 GitHub 使用者 [VariableDawn44](https://github.com/VariableDawn44) 開發，免費提供，沒有廣告，也沒有使用分析工具。

## 重點

- 試題（PDF、Word）、圖片與辨識出的文字都只在你的電腦上處理，本程式不會上傳。
- 只有在你同意後，本程式才會自動連線到 GitHub 查詢最新版本，隨時可以關閉。
- 開發者沒有架設伺服器，不會收到你的 IP 位址、檔案或使用紀錄。

## 檢查更新

第一次開啟時，本程式會詢問是否要自動檢查更新；選擇之前不會自動連線。同意後，每次開啟視窗時會連線到 `api.github.com` 讀取最新的版本號。不論是否同意，你都可以按「檢查更新」手動查詢。

每次查詢時，GitHub 會收到：

- 你的 IP 位址與連線時間（任何網路連線都會有）
- 本程式的名稱與版本，例如 `PdfQuestionSplitter/2.4.0`

不會傳送檔名、檔案內容、設定、帳號或裝置識別碼。用途只有判斷是否有新版本。GitHub 可能在美國及其他國家處理這些資料，保存期間與你的權利請見 [GitHub 隱私權聲明](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement)。

**如何更改：**在「設定 → 更新」勾選或取消「開啟程式時自動檢查更新」。關閉後不影響其他功能。按「還原所有預設值」會關閉自動檢查，並重新詢問。命令列模式不會檢查更新。

按下「前往下載」、「GitHub 專案頁面」或「回報問題」時，會用你的瀏覽器開啟 GitHub 網站，之後適用 GitHub 的隱私權聲明。

## 存在你電腦上的資料

| 內容 | 位置 | 如何刪除 |
|---|---|---|
| 設定（外觀、預設輸出資料夾、視窗大小等） | Windows：`%APPDATA%\PdfQuestionSplitter`<br>macOS：`~/Library/Application Support/PdfQuestionSplitter` | 刪除該資料夾 |
| 題目圖片與 `轉換紀錄.txt`（含試題檔名與輸出資料夾路徑） | 你選擇的輸出資料夾 | 直接刪除檔案 |
| 轉換 Word 檔時的複本與暫存 PDF | 系統的暫存資料夾（`PdfQuestionSplitter_` 開頭） | 轉換結束後自動刪除；程式異常結束時可能留下，可直接刪除 |
| 使用 `--dump` 時的 `_OCR.txt`（讀到的文字） | 輸出資料夾 | 直接刪除檔案 |
| 命令列模式失敗時的 `轉換紀錄_最後一次.txt`（只有 Windows） | 程式所在的資料夾 | 直接刪除檔案 |

資料夾路徑可能包含你的電腦使用者名稱。把紀錄檔交給別人前，請先檢查內容。刪除程式不會自動刪除以上資料。

## 作業系統的功能

- 文字辨識使用 Windows 或 macOS 內建的 OCR。
- 程式異常結束時，Windows 或 macOS 可能依**你的系統設定**，把當機報告送給 Microsoft 或 Apple；Windows 版內含的 .NET 也會提供當機資訊給 Windows 錯誤報告。開發者不會主動取得這些報告，你可以在系統的隱私權設定中調整。

## 轉換 Word 檔

轉換 Word 檔時，本程式會在你的電腦上啟動內附的 LibreOffice；Windows 有安裝 Microsoft Word 時會優先使用 Word。轉換都在你的電腦上進行。本程式會停用巨集，並設定內附的 LibreOffice 不檢查更新、不載入文件連結的外部內容。Microsoft Word 不是本程式的一部分，它是否連線（例如傳送使用狀況，或下載文件中連結的外部圖片）取決於 Word 的設定與隱私權政策。

## 回報問題

GitHub 的問題回報是**公開**的。請不要貼上個人資料、密碼，或你無權公開的試題。需要附上紀錄時，請先移除路徑中的使用者名稱。你可以在 GitHub 上編輯自己的內容；需要協助刪除時，請在該問題留言。

## 未成年人

本程式不要求註冊，也不會詢問年齡、姓名或聯絡方式。

## 你的權利與聯絡方式

開發者沒有保存你的個人資料，因此通常沒有資料可供查詢、更正或刪除；存在你電腦上的資料由你自行控制。GitHub 持有的資料請向 GitHub 提出。你也可以向所在地的個人資料保護主管機關申訴。

對本說明有疑問，請到 [Issues](https://github.com/VariableDawn44/PdfQuestionSplitter/issues) 提出（公開，請勿附上個人資料）。

## 變更

本說明有變更時會更新上方日期，修改紀錄可在 GitHub 查看。若日後新增會傳送資料的功能，會先更新本說明。

---

# Privacy notice (English)

Last updated: 2026-12-23

PdfQuestionSplitter is developed by GitHub user [VariableDawn44](https://github.com/VariableDawn44). It is free, has no ads and contains no analytics.

**Summary**

- Exam files (PDF, Word), images and recognised text are processed only on your computer. The app does not upload them.
- The app checks GitHub for new versions automatically only if you agree, and you can turn this off at any time.
- The developer runs no server and does not receive your IP address, files or usage records.

**Update check.** On first launch the app asks whether to check for updates automatically; it makes no automatic connection until you choose. If you agree, it contacts `api.github.com` to read the latest version number each time the window opens. You can also check manually at any time. On each check, GitHub receives your IP address, the time of the request, and the app's name and version (for example `PdfQuestionSplitter/2.4.0`). No file names, file contents, settings, account or device identifiers are sent. The only purpose is to tell you whether a newer version exists. GitHub may process this data in the United States and other countries; for retention and your rights, see the [GitHub Privacy Statement](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement). To turn it off, open 設定 (Settings) → 更新 (Updates) and clear 開啟程式時自動檢查更新. Everything else keeps working. Command-line mode never checks for updates. Download, project page and report buttons open GitHub in your browser.

**Data on your computer.** Settings are stored in `%APPDATA%\PdfQuestionSplitter` (Windows) or `~/Library/Application Support/PdfQuestionSplitter` (macOS). Images and a log (`轉換紀錄.txt`, containing exam file names and the output path) are written to the output folder you choose. `--dump` also writes the recognised text there. On Windows, if command-line mode fails, a log is written next to the program. Paths may contain your user name, so check a log before sharing it. Deleting these files removes the data; removing the app does not delete them.

**Word files.** To convert a Word file, the app starts the bundled LibreOffice on your computer; on Windows, Microsoft Word is used instead when it is installed. Conversion happens on your computer. The app disables macros and configures the bundled LibreOffice not to check for updates or load external content linked in a document. Microsoft Word is not part of this app; whether it connects to the internet (for example to send usage data or load linked images) depends on its own settings and privacy policy. A copy of the file and a temporary PDF are kept in the system temp folder (`PdfQuestionSplitter_…`) and deleted when the conversion ends; they may remain if the app crashes.

**Operating system features.** Text recognition uses the OCR built into Windows or macOS. If the app crashes, Windows or macOS may send a crash report to Microsoft or Apple depending on **your system settings**; on Windows, the included .NET runtime also supplies crash information to Windows Error Reporting. The developer does not actively obtain these reports.

**Reporting problems.** GitHub issues are **public**. Do not post personal data, passwords, or exam papers you are not allowed to publish.

**Minors.** The app needs no registration and does not ask for age, name or contact details.

**Your rights and contact.** The developer holds no personal data about you, so there is normally nothing to access, correct or erase. For data held by GitHub, contact GitHub. You may also complain to your local data protection authority. Questions: [Issues](https://github.com/VariableDawn44/PdfQuestionSplitter/issues) (public).

**Changes.** The date above changes when this notice does, and its history is on GitHub. If a feature that sends data is added, this notice will be updated first.
