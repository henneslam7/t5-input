# T5 筆畫輸入法（T5 Stroke Input）

免費的粵語／繁體中文筆畫輸入法，只用五種筆畫打字。提供 Windows 版（免安裝）及 Chrome 擴充功能。

*A free Cantonese / Traditional Chinese stroke input method. Portable Windows app and Chrome extension.*

☕ **喜歡這個輸入法？[以 PayMe 或 AlipayHK 支持作者](#支持作者--support-the-author)**

<img src="docs/screenshot.png" alt="T5 筆畫輸入法的候選字視窗，顯示粵拼及下一筆" width="360">

## 功能

- 五種筆畫：一、丨、丿、丶、乙，另有萬用符 ＊
- 不必打完整個字，看到便可選
- 候選字附粵拼及下一筆提示
- 按粵語用字頻率排序，亦會記住你常選的字
- 關聯詞：選字後按數字鍵續打
- 全形標點及 Emoji
- 面板顏色和選字顏色可自行更改

## 按鍵

| 按鍵 | 作用 |
| --- | --- |
| `U` `I` `O` `J` `K` `L` | 一　丨　丿　丶　乙　＊ |
| `Space`／`1`–`9` | 選字 |
| `Backspace`／`Esc` | 刪一筆／取消 |
| 按一下 `Shift` | 切換中／英 |
| `Alt` + `Shift` + `T` | 暫停／啟用（Windows 版） |

## Windows 版

1. 在本頁按綠色的 **Code** → **Download ZIP**，然後解壓縮。
2. 開啟 `desktop` 資料夾，右鍵按 `build.ps1` →「以 PowerShell 執行」。此步驟使用 Windows 內置的編譯器，不必另外安裝工具。
3. 雙擊 `T5Input.exe`。右下角系統列會出現紅色「中」圖示。第一次執行需要上網下載字典。

注意：

- 程式沒有數碼簽署，Windows 可能顯示 SmartScreen 警告。
- 程式使用鍵盤 hook 接收按鍵。在公司電腦使用前，請先向 IT 部門查詢。

詳細說明見 [`desktop/README.txt`](desktop/README.txt)。

## Chrome 擴充功能

擴充功能在自己的視窗內打字。打完按「複製清空」，再貼到需要的地方。它不會直接在網頁的輸入框打字。

### 安裝

1. 在本頁按綠色的 **Code** → **Download ZIP**，然後解壓縮。
2. 把解壓縮後的 `t5-input-main` 資料夾放在固定位置。安裝後不要刪除或移動它。
3. 在 Chrome 網址列輸入 `chrome://extensions`，按 Enter。
4. 開啟右上角的「開發人員模式」。
5. 按「載入未封裝項目」，選擇內有 `manifest.json` 的那個資料夾。
6. 按工具列的拼圖圖示，再按「T5 筆畫輸入法」旁的圖釘，把圖示固定在工具列。
7. 按 T5 圖示開始使用。第一次使用需要上網下載字典，請稍候。

### 使用

- 用 `U` `I` `O` `J` `K` `L` 打筆畫，按 `Space` 或 `1`–`9` 選字。
- 按 📌 或 `Alt` + `Shift` + `T` 開啟浮動視窗。

### 更新

下載新版本，解壓縮後覆蓋原有資料夾的內容，再到 `chrome://extensions` 按「T5 筆畫輸入法」的重新載入按鈕。請沿用同一個資料夾位置，否則設定和學習記錄不會保留。

## 私隱

學習記錄只儲存在你的電腦或瀏覽器，不會上載。程式只會連線到 `raw.githubusercontent.com` 下載字典。

## 字典來源

字典在執行時下載，來自以下開源專案。詳情見 [`THIRD_PARTY_LICENSES.txt`](desktop/THIRD_PARTY_LICENSES.txt)。

- [rime-stroke](https://github.com/rime/rime-stroke)（LGPL-3.0）
- [rime-cantonese](https://github.com/rime/rime-cantonese)（CC BY 4.0）
- [rime-essay](https://github.com/rime/rime-essay)（LGPL-3.0）

## 支持作者 / Support the author

這個輸入法免費使用。如果它幫到你，歡迎以 **PayMe** 或 **AlipayHK** 支持作者，金額隨意。

This input method is free. If it helps you, you can support the author with **PayMe** or **AlipayHK** (Hong Kong). Any amount is welcome.

- PayMe：<https://qr.payme.hsbc.com.hk/1/Mbm3kaUcJrX5ZskEPLkD19>
- AlipayHK：<https://render.alipay.com/p/yuyan/180020010001270667/landing/income.html?qrcode=https://qr.alipay.hk/281004010499h87n7QoFn7O9c330nTwv4qml>

用手機按以上連結，或掃描 QR code：

| PayMe | AlipayHK |
| :---: | :---: |
| <img src="docs/payme-qr.png" alt="PayMe QR code，用作支持 T5 筆畫輸入法作者" width="260"> | <img src="docs/alipayhk-qr.png" alt="AlipayHK QR code，用作支持 T5 筆畫輸入法作者" width="260"> |
