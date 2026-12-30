# T5 筆畫輸入法（T5 Stroke Input）

免費的粵語／繁體中文筆畫輸入法。只分五種筆畫，識寫就識打。提供 Windows 版（免安裝）及 Chrome 擴充功能。

*A free stroke-based input method for Cantonese and Traditional Chinese, with Jyutping hints and next-word suggestions. Available as a portable Windows app and a Chrome extension.*

⬇️ **[下載 Windows 版（解壓縮即用）](https://github.com/henneslam7/t5-input/releases/latest/download/T5Input-Windows.zip)**

☕ **喜歡這個輸入法？[以 PayMe 或 AlipayHK 支持作者](#支持作者--support-the-author)**

<img src="docs/windows-panel.png" alt="Windows 版候選視窗：打了兩筆後顯示候選字、粵拼及下一筆" width="403">

*Windows 版候選視窗（示意圖）*

<img src="docs/screenshot.png" alt="Chrome 擴充功能的打字視窗，顯示候選字、粵拼及下一筆" width="300">

*Chrome 擴充功能*

## 目錄

- [功能](#功能)
- [打字方法](#打字方法)
- [Windows 版](#windows-版)
- [家用版（安裝版）](#家用版安裝版)
- [Chrome 擴充功能](#chrome-擴充功能)
- [自訂字](#自訂字)
- [常見問題](#常見問題)
- [私隱](#私隱)
- [字典](#字典)
- [開發者](#開發者)
- [Code signing policy](#code-signing-policy)
- [授權](#授權--license)
- [支持作者](#支持作者--support-the-author)

## 功能

Windows 版分兩款：**公司版**免安裝；**家用版**安裝後會成為 Windows 的其中一個輸入法。

| 功能 | 公司版（免安裝） | 家用版（安裝） | Chrome 擴充功能 |
| --- | :---: | :---: | :---: |
| 五種筆畫輸入，附粵拼及下一筆提示 | ✓ | ✓ | ✓ |
| 按粵語用字頻率排序，記住你常選的字 | ✓ | ✓ | ✓ |
| 關聯詞（用數字鍵續打） | ✓ | ✓ | ✓ |
| 上下兩排按鍵對調（macOS 習慣） | ✓ | ✓ | ✓ |
| 粵拼輸入（不用聲調，可打詞語） | ✓ | ✓ | ✓ |
| 自訂字、匯入 JSON | ✓ | ✓ | ✓ |
| 大小、主題、面板顏色、選字顏色 | ✓ | ✓ | ✓ |
| 直接在其他程式打字 | ✓ | ✓ | — |
| 出現在 Windows 輸入法清單（`Win` + `Space`） | — | ✓ | — |
| 遊戲模式 | — | ✓ | — |
| 全形標點、標點及 Emoji 選擇器 | ✓ | ✓ | — |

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

Windows 版使用 Numpad 時需開啟 `Num Lock`。

**用慣 macBook 筆劃？** 在「設定」→「打字」開啟「上下兩排按鍵對調」，即 `J` `K` `L` = 一 丨 丿，`U` `I` `O` = 丶 乙 ＊。Numpad 不變。

例子：十 = `U` `I`，人 = `O` `J`，大 = `U` `O` `J`，口 = `I` `K` `U`。

### 粵拼模式

不記得筆順時可改用粵拼。按 `Alt` + `Shift` + `J` 切換筆畫／粵拼（Chrome 亦可按視窗上方的「筆畫／粵拼」按鈕）。

- 用英文字母打粵拼，**不用聲調**：`ngo` = 我、`ngodei` = 我哋、`mgoi` = 唔該。
- 按 `Space` 或 `1`–`9` 選字。
- 一次打幾個字亦可：選了前面的字，餘下的字母會繼續提供候選。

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
| `Alt` + `Shift` + `T` | Windows 版：暫停／啟用。Chrome：開啟／關閉浮動視窗 |
| `Alt` + `Shift` + `J` | 切換筆畫／粵拼 |
| `Ctrl` + `Enter` | 複製並清空（Chrome） |

### 關聯詞

選字後會顯示「關聯」列，按 `1`–`9` 或用滑鼠點選。約 6 秒沒有選擇便會收起。

顯示關聯詞時如要輸入數字，請先按 `Esc`，或在設定中關閉「用數字鍵 1–9 選關聯詞」。

## Windows 版

適用於 64 位元的 Windows 10／11。以下是**公司版**：不用安裝，一般使用亦不需要管理員權限。安裝版見[家用版](#家用版安裝版)。

### 開始使用

**[⬇️ 下載 T5Input-Windows.zip](https://github.com/henneslam7/t5-input/releases/latest/download/T5Input-Windows.zip)**

1. 下載上面的 ZIP，然後解壓縮。
2. 開啟 `T5Input-Portable` 資料夾，雙擊 `T5Input.exe`。
3. 右下角系統列會出現紅色「中」圖示（可能收在 `^` 內，可拖出來），即可打字。第一次開啟會顯示使用教學。ZIP 內已附字典。

注意：

- 程式沒有數碼簽署，Windows 可能顯示 SmartScreen 警告。確認檔案下載自本專案後，可按「其他資訊」→「仍要執行」。
- 程式使用鍵盤 hook 接收按鍵。在公司電腦使用前，請先向 IT 部門查詢。
- 舊版本及檔案的 SHA-256 見 [Releases](https://github.com/henneslam7/t5-input/releases) 頁面。

### 防毒軟件攔截下載

程式未有數碼簽署，而輸入法需要讀取鍵盤按鍵，部分防毒軟件可能因此發出病毒警告。遇到警告時：

- 不要關閉防毒軟件，也不要在查清楚前強行保留或開啟檔案。
- 到 [Issues](https://github.com/henneslam7/t5-input/issues) 告訴我防毒軟件名稱及偵測名稱（Windows 安全性 →「病毒與威脅防護」→「保護記錄」）。
- 公司電腦請交給 IT 部門處理。
- 亦可改用不需要執行 `.exe` 的 [Chrome 擴充功能](#chrome-擴充功能)。

### 開機自動啟動

公司版預設不會自動啟動。要重新開機後自動開啟：右鍵系統列圖示 →「**登入 Windows 時自動啟動**」（「設定」→「打字」亦可）。不需要管理員權限。刪除資料夾前請先取消；公司電腦的保安軟件可能會提示或阻止。

### 系統列圖示

- **左鍵：** 切換中／英；暫停時則重新啟用。
- **右鍵：** 「設定…」、「使用教學」、「立即更新字典」、「重設候選視窗位置」、「退出 T5 輸入法」等。

拖曳候選視窗的標題列可固定位置；雙擊標題列回復跟隨游標。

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

如開了自動啟動，先在選單取消。然後從系統列選單按「退出 T5 輸入法」，再刪除整個資料夾。字典、自訂字及設定都在 `t5-data` 資料夾內。

## 家用版（安裝版）

> **尚未發佈**，目前可下載的只有公司版。以下是家用版的說明。
>
> 早期版本。如某個程式打字不正常，請切換回其他輸入法。

T5 會成為 Windows 的其中一個輸入法，候選字視窗及設定與公司版相同。安裝及移除需要管理員權限；安裝程式會先列出所有改動，確認後才進行。

1. 推出後，下載 [Releases](https://github.com/henneslam7/t5-input/releases) 頁面的 `T5Input-Home-Setup.exe`。
2. 雙擊開啟，在管理員提示按「是」，再按「安裝」。安裝前會列出所有改動。
3. 按 `Win` + `Space` 選「T5 筆畫輸入法」。如清單沒有，請登出後再登入。第一次啟動會打開使用教學。

設定在右下角系統列的紅色「中」圖示（右鍵 →「設定…」）。Windows 11 上會自動固定在工作列；如仍收在 `^` 內，可直接拖出來。

移除：Windows「設定」→「應用程式」→「T5 筆畫輸入法（家用版）」→「解除安裝」。自訂字及學習記錄會保留。

程式及 DLL 沒有數碼簽署，Windows 可能顯示 SmartScreen 警告（按「其他資訊」→「仍要執行」）。開啟了 Smart App Control 的電腦會阻擋安裝。

### 遊戲模式

只限家用版。讓遊戲中的按鍵不受輸入法影響，只在需要打中文時啟用。在系統列選單或「設定」→「打字」開啟。

1. 平時 T5 處於暫停狀態，按鍵全部交給遊戲。
2. 按 `Enter` 開啟遊戲聊天框，再按 `Alt` + `Shift` + `T` 啟用 T5。
3. 打完字按 `Enter` 送出（或按 `Esc` 取消），T5 會自動暫停。

> **請留意：** T5 是第三方程式。部分遊戲的反作弊系統（例如《英雄聯盟》的 Vanguard）可能不接受，**不保證不會被封號**。不確定時，請先向遊戲公司查詢。遊戲模式不會隱藏 T5，亦不會降低封號風險。全螢幕獨佔模式下可能看不到候選字，可改用無邊框視窗模式；個別遊戲亦可能不接收輸入的字。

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

開啟「設定」→「自訂字」，輸入一個字，筆畫編碼及粵拼會自動填寫，按「加入」。字典沒有的字，請自行輸入編碼。

亦可匯入 JSON 檔案。編碼以 `1` 至 `5` 代表一、丨、丿、丶、乙，`jyutping` 可省略：

```json
[
  { "char": "十", "code": "12", "jyutping": "sap6" }
]
```

## 常見問題

**沒有候選字，或顯示「尚未載入字典」**
連接網絡後，到「設定」→「字典」按「更新字典」。

**字母沒有變成筆畫**
檢查 `Caps Lock` 是否開啟、是否處於「中」模式，以及 Windows 版是否已暫停（`Alt` + `Shift` + `T`）。

**同時使用 Windows 版和 Chrome 擴充功能時，擴充功能收不到筆畫**
Windows 版會先接收按鍵。使用擴充功能前，請按 `Alt` + `Shift` + `T` 暫停 Windows 版。

**Windows 版無法在某些視窗打字**
如該視窗以系統管理員身分執行，`T5Input.exe` 亦需以系統管理員身分執行。

**Chrome 顯示找不到資訊清單**
選錯了資料夾。請選擇直接包含 `manifest.json` 的那一層。

**Chrome 的 `Alt` + `Shift` + `T` 沒有反應**
到 `chrome://extensions/shortcuts` 檢查或重新設定快速鍵。如 Windows 版正在執行，這組按鍵會由 Windows 版使用。

## 私隱

- 學習記錄只儲存在你的電腦（`t5-data\learned.tsv`）或瀏覽器，不會上載。可在設定中關閉或清除。
- 程式只會連線到 `raw.githubusercontent.com` 下載字典：第一次使用、超過 7 天自動更新，以及按「更新字典」時。不會傳送你打的字或個人資料。

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

> 申請中：目前下載的檔案仍未簽名。（Application pending. Current downloads are not signed yet.）

- Committers and reviewers: [henneslam7](https://github.com/henneslam7)
- Approvers: [henneslam7](https://github.com/henneslam7)

**Privacy policy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it, with one exception: it downloads open-source dictionary data from `raw.githubusercontent.com` on first use, when that data is more than 7 days old, and on request. No typed text or personal data is sent. GitHub's [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement) covers those downloads.

## 字典

字典在執行時下載，不包含在原始碼內。超過 7 天會自動更新；如下載不完整，會保留原有字典。

來源為以下開源專案，詳情見 [`THIRD_PARTY_LICENSES.txt`](desktop/THIRD_PARTY_LICENSES.txt)：

- [rime-stroke](https://github.com/rime/rime-stroke)（LGPL-3.0）
- [rime-cantonese](https://github.com/rime/rime-cantonese)（CC BY 4.0）
- [rime-essay](https://github.com/rime/rime-essay)（LGPL-3.0）

## 開發者

| 位置 | 內容 |
| --- | --- |
| `desktop/` | Windows 版（C#，WinForms） |
| `desktop/home/` | 家用版的 TSF 輸入法 DLL（C++） |
| `desktop/setup/` | 家用版的安裝程式（C#） |
| 最外層資料夾 | Chrome 擴充功能（Manifest V3，不需 build） |
| `docs/` | 本頁使用的圖片 |

**發佈新版本：** 修改 `desktop/VERSION` 後推送到 `main`。GitHub Actions 會在 Windows 上編譯、執行自我測試，通過後建立 Release。

**自行編譯：** 右鍵按 `desktop/build.ps1` →「以 PowerShell 執行」，使用 Windows 內置的編譯器，不必另外安裝工具。如視窗關閉後沒有出現 `T5Input.exe`，在 PowerShell 執行以查看錯誤訊息。

在 `desktop` 資料夾的 PowerShell 執行：

```powershell
# 編譯
.\build.ps1

# 自我測試，結果寫入 test.log
Start-Process .\T5Input.exe -ArgumentList '--self-test','test.log' -Wait

# 製作附有字典的免安裝 ZIP（輸出到 release 資料夾）
Start-Process .\T5Input.exe -ArgumentList '--download-dict' -Wait
.\package.ps1

# 製作家用版安裝程式（需要 Visual Studio C++ 工具）
.\package-home.ps1
```

## 授權 / License

本專案的原始碼以 [MIT License](LICENSE) 授權。字典資料屬各自的來源專案，按其授權使用（見[字典](#字典)）。

## 支持作者 / Support the author

這個輸入法免費使用。如果它幫到你，歡迎以 **PayMe** 或 **AlipayHK** 支持作者，金額隨意。

This input method is free. If it helps you, you can support the author with **PayMe** or **AlipayHK** (Hong Kong). Any amount is welcome.

- PayMe：<https://qr.payme.hsbc.com.hk/1/Mbm3kaUcJrX5ZskEPLkD19>
- AlipayHK：<https://render.alipay.com/p/yuyan/180020010001270667/landing/income.html?qrcode=https://qr.alipay.hk/281004010499h87n7QoFn7O9c330nTwv4qml>

用手機按以上連結，或掃描 QR code：

| PayMe | AlipayHK |
| :---: | :---: |
| <img src="docs/payme-qr.png" alt="PayMe QR code，用作支持 T5 筆畫輸入法作者" width="260"> | <img src="docs/alipayhk-qr.png" alt="AlipayHK QR code，用作支持 T5 筆畫輸入法作者" width="260"> |
