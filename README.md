# T5 筆畫輸入法（T5 Stroke Input）

免費的粵語／繁體中文筆畫輸入法，只用五種筆畫打字。提供 Windows 版（免安裝）及 Chrome 擴充功能。

*A free Cantonese / Traditional Chinese stroke input method. Portable Windows app and Chrome extension.*

☕ **喜歡這個輸入法？[以 PayMe 或 AlipayHK 支持作者](#支持作者--support-the-author)**

<img src="docs/screenshot.png" alt="T5 筆畫輸入法的候選字視窗，顯示粵拼及下一筆" width="360">

## 功能

| 功能 | Windows 版 | Chrome 擴充功能 |
| --- | :---: | :---: |
| 五種筆畫輸入，附粵拼及下一筆提示 | ✓ | ✓ |
| 按粵語用字頻率排序，記住你常選的字 | ✓ | ✓ |
| 關聯詞（用數字鍵續打） | ✓ | ✓ |
| 自訂字、匯入 JSON | ✓ | ✓ |
| 大小、主題、面板顏色、選字顏色 | ✓ | ✓ |
| 直接在任何程式打字 | ✓ | — |
| 全形標點 | ✓ | — |
| 標點及 Emoji 選擇器 | ✓ | — |

## 打字方法

按書寫筆順打筆畫。不必打完整個字，看到要的字便可選。

| 按鍵 | 筆畫 | Numpad |
| :---: | --- | :---: |
| `U` | 一（橫） | `7` |
| `I` | 丨（直） | `8` |
| `O` | 丿（撇） | `9` |
| `J` | 丶（點、捺） | `4` |
| `K` | 乙（折） | `5` |
| `L` | ＊（不確定的筆畫） | `6` |

例子：十 = `U` `I`，人 = `O` `J`，大 = `U` `O` `J`，口 = `I` `K` `U`。

### 常用按鍵

| 按鍵 | 作用 |
| --- | --- |
| `Space`／`Enter` | 選取高亮的字 |
| `1`–`9` | 直接選字 |
| 方向鍵、`-`、`=` | 移動高亮 |
| `PgUp`／`PgDn` | 翻頁（Windows 版） |
| `Backspace` | 刪一筆 |
| `Esc` | 取消候選字或關聯詞 |
| 按一下 `Shift` | 切換中／英 |
| `Caps Lock` 開啟時 | 字母照常輸入英文 |
| `Alt` + `Shift` + `T` | Windows 版：暫停／啟用。Chrome 版：開啟／關閉浮動視窗 |
| `Ctrl` + `Enter` | 複製並清空（Chrome 版） |

### 關聯詞

選字後會顯示「關聯」列，按 `1`–`9` 或用滑鼠點選。約 6 秒沒有選擇便會收起。顯示關聯詞時如要輸入數字，請先按 `Esc`，或在設定中關閉「用數字鍵 1–9 選關聯詞」。

## Windows 版

### 安裝

1. 在本頁按綠色的 **Code** → **Download ZIP**，然後解壓縮。
2. 開啟 `desktop` 資料夾，右鍵按 `build.ps1` →「以 PowerShell 執行」。此步驟使用 Windows 內置的編譯器，不必另外安裝工具。
3. 雙擊 `T5Input.exe`。右下角系統列會出現紅色「中」圖示。第一次執行需要上網下載字典。

注意：

- 程式沒有數碼簽署，Windows 可能顯示 SmartScreen 警告。確認檔案來自本專案後，可按「其他資訊」→「仍要執行」。
- 程式使用鍵盤 hook 接收按鍵。在公司電腦使用前，請先向 IT 部門查詢。
- 如要在「以系統管理員身分執行」的視窗內打字，`T5Input.exe` 亦需以系統管理員身分執行。

### 使用

- 左鍵按系統列圖示：切換中／英。
- 右鍵按系統列圖示：「設定…」、「使用教學」、「立即更新字典」、「重設候選視窗位置」、「退出 T5 輸入法」。
- 拖曳候選視窗的標題列可固定位置；雙擊標題列回復跟隨游標。

### 標點及 Emoji

| 按鍵 | 輸出 | 按鍵 | 輸出 |
| :---: | :---: | :---: | :---: |
| `,` | ， | `Shift` + `1` | ！ |
| `.` | 。 | `Shift` + `/` | ？ |
| `;` | ； | `Shift` + `;` | ： |
| `\` | 、 | `Shift` + `9`／`0` | （） |
| `[`／`]` | 「」 | `Shift` + `,`／`.` | 《》 |

按 `` ` ``（`Tab` 上方）開啟常用標點，再按一次轉到 Emoji，按 `Esc` 關閉。

### 移除

從系統列選單按「退出 T5 輸入法」，然後刪除整個資料夾。字典、自訂字及設定都在 `t5-data` 資料夾內。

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

- 在文字框打筆畫和選字。
- 按 📌 開啟浮動視窗，可一直放在畫面旁邊。
- 按 ⚙ 開啟設定（外觀、打字、自訂字、字典）。

### 更新

下載新版本，解壓縮後覆蓋原有資料夾的內容，再到 `chrome://extensions` 按「T5 筆畫輸入法」的重新載入按鈕。請沿用同一個資料夾位置，否則設定和學習記錄不會保留。

### 移除

在 `chrome://extensions` 按「移除」。自訂字和學習記錄會一併刪除。

## 自訂字

開啟「設定」→「自訂字」，輸入一個字，筆畫編碼及粵拼會自動填寫，按「加入」。

## 常見問題

- **沒有候選字，或顯示「尚未載入字典」：** 連接網絡後，到「設定」→「字典」按「更新字典」。
- **Chrome 顯示找不到資訊清單：** 選錯了資料夾。請選擇直接包含 `manifest.json` 的那一層。
- **字母沒有變成筆畫：** 檢查 `Caps Lock` 是否開啟，以及是否處於「中」模式。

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
