using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class SettingsForm : Form
    {
        private readonly DictManager _dict;
        private readonly Action _onRefreshRequested;
        private readonly Func<bool> _isRefreshing;
        private readonly Action _onSettingsChanged;

        private readonly List<Button> _tabs = new List<Button>();
        private readonly List<Panel> _pages = new List<Panel>();
        private readonly Dictionary<Button, Func<bool>> _choices = new Dictionary<Button, Func<bool>>();
        private readonly Dictionary<Button, Color> _swatches = new Dictionary<Button, Color>();

        private readonly List<Button> _sizeButtons = new List<Button>();
        private readonly List<Button> _themeButtons = new List<Button>();
        private readonly List<Button> _panelSwatchButtons = new List<Button>();
        private readonly List<Button> _accentSwatchButtons = new List<Button>();
        private readonly List<Label> _keyLeftLabels = new List<Label>();
        private readonly List<Label> _keyRightLabels = new List<Label>();

        private float _dpiScale = 1.0f;
        private Font _uiFont;
        private Font _boldFont;
        private bool _layoutReady = false;
        private bool _inLayout = false;
        private int _page = 0;

        private Button _closeBtn;
        private Label _progressLabel;

        // Page 0: Look
        private PictureBox _preview;
        private Label _sizeLbl;
        private Label _themeLbl;
        private Label _panelLbl;
        private Label _accentLbl;
        private Button _morePanelBtn;
        private Button _accentDefaultBtn;
        private Button _moreAccentBtn;
        private CheckBox _nextStrokeCheck;
        private CheckBox _keyGuideCheck;

        // Page 1: Typing
        private CheckBox _relatedNumCheck;
        private CheckBox _jyutCheck;
        private Label _jyutHintLbl;
        private Label _relatedHintLbl;
        private CheckBox _punctCheck;
        private CheckBox _swapCheck;
        private Label _swapHintLbl;
#if HOME
        private CheckBox _gameCheck;
        private Label _gameHintLbl;
#else
        private CheckBox _autoCheck;
        private Label _autoHintLbl;
#endif
        private CheckBox _learnCheck;
        private Label _learnHintLbl;
        private Button _clearLearnBtn;
        private Label _keysTitleLbl;

        // Page 2: Words
        private Label _charLbl;
        private Label _codeLbl;
        private Label _jyutLbl;
        private TextBox _charBox;
        private TextBox _codeBox;
        private TextBox _jyutBox;
        private Button _addBtn;
        private ListBox _userList;
        private Label _emptyHint;
        private Button _removeBtn;
        private Button _importBtn;

        // Page 3: Dictionary
        private Label _dictTitleLbl;
        private Label _metaLabel;
        private Button _refreshBtn;
        private Label _dictHintLbl;

        private InputEngine _previewEngine;
        private CandidateRenderer _previewRenderer;

        public bool DialogOpen { get; private set; }

        private static readonly int[] PanelSwatches = new int[] { 0x1F2A44, 0x1E3A2F, 0x3B2A4A, 0x4A3426, 0xF3E9D2, 0xDCEBFA, 0xF8E1E7 };
        private static readonly int[] AccentSwatches = new int[] { 0x1D5FBF, 0x1F7A4D, 0x6B3FA0, 0xD6336C, 0xF08C00, 0xFFD23F };

        // The character box accepts T5 input; the other boxes need plain keys.
        public bool WantsChineseInput
        {
            get { return ActiveControl == _charBox && _charBox.Visible; }
        }

        public SettingsForm(DictManager dict, Action onRefreshRequested, Func<bool> isRefreshing, Action onSettingsChanged)
        {
            _onSettingsChanged = onSettingsChanged;
            _dict = dict;
            _onRefreshRequested = onRefreshRequested;
            _isRefreshing = isRefreshing;

            _dpiScale = ResolveDpiScale();
            _uiFont = new Font("Microsoft JhengHei UI", 13.0f * _dpiScale, FontStyle.Regular, GraphicsUnit.Pixel);
            _boldFont = new Font("Microsoft JhengHei UI", 13.0f * _dpiScale, FontStyle.Bold, GraphicsUnit.Pixel);

            AutoScaleMode = AutoScaleMode.None;
            SuspendLayout();
            BuildUi();
            _layoutReady = true;
            ResumeLayout(false);

            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int initW = Math.Min(S(540), Math.Max(S(420), wa.Width - S(40)));
            int initH = Math.Min(S(540), Math.Max(S(420), wa.Height - S(40)));
            MinimumSize = new Size(Math.Min(S(460), wa.Width - S(20)), Math.Min(S(440), wa.Height - S(20)));
            ClientSize = new Size(initW, initH);

            LayoutAll();
            ShowPage(0);
            RefreshView();
        }

        private int S(int dip)
        {
            return Math.Max(1, (int)Math.Round(dip * _dpiScale));
        }

        private float ResolveDpiScale()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                float s = NativeMethods.GetMonitorDpiScaleForWindow(fg);
                if (s >= 0.75f)
                {
                    return s;
                }
            }
            try
            {
                using (Graphics g = CreateGraphics())
                {
                    if (g.DpiX > 0)
                    {
                        return g.DpiX / 96.0f;
                    }
                }
            }
            catch
            {
            }
            return 1.0f;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutAll();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_layoutReady && WindowState != FormWindowState.Minimized)
            {
                LayoutAll();
            }
        }

        private void BuildUi()
        {
            Text = "T5 筆畫輸入法 — 設定";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            AutoScroll = false;
            Font = _uiFont;

            string[] names = new string[] { "外觀", "打字", "自訂字", "字典" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Button tab = MakeButton(this, names[i]);
                tab.Click += delegate(object sender, EventArgs e) { ShowPage(index); };
                _tabs.Add(tab);
                _choices[tab] = delegate { return _page == index; };

                Panel page = new Panel();
                page.AutoScroll = true;
                Controls.Add(page);
                _pages.Add(page);
            }

            BuildLookPage(_pages[0]);
            BuildTypingPage(_pages[1]);
            BuildWordsPage(_pages[2]);
            BuildDictionaryPage(_pages[3]);

            _progressLabel = MakeLabel(this, string.Empty, "muted");
            _progressLabel.AutoSize = false;
            _progressLabel.TextAlign = ContentAlignment.MiddleLeft;

            _closeBtn = MakeButton(this, "關閉");
            _closeBtn.Click += delegate(object sender, EventArgs e) { Close(); };
            CancelButton = _closeBtn;
        }

        private void BuildLookPage(Panel page)
        {
            _preview = new PictureBox();
            _preview.SizeMode = PictureBoxSizeMode.Zoom;
            page.Controls.Add(_preview);

            _sizeLbl = MakeLabel(page, "大小", null);
            string[] sizes = new string[] { "小", "中", "大" };
            for (int i = 0; i < sizes.Length; i++)
            {
                int value = i;
                Button b = AddChoice(page, sizes[i],
                    delegate { return _dict.Settings.UiSize == value; },
                    delegate { _dict.Settings.UiSize = value; });
                _sizeButtons.Add(b);
            }

            _themeLbl = MakeLabel(page, "主題", null);
            string[] themes = new string[] { "跟隨系統", "深色", "淺色", "自訂" };
            for (int i = 0; i < themes.Length; i++)
            {
                int value = i;
                Button b = AddChoice(page, themes[i],
                    delegate { return _dict.Settings.Theme == value; },
                    delegate { _dict.Settings.Theme = value; });
                _themeButtons.Add(b);
            }

            _panelLbl = MakeLabel(page, "面板顏色", null);
            foreach (int rgb in PanelSwatches)
            {
                int chosen = rgb;
                Button b = AddSwatch(page, chosen, "面板顏色",
                    delegate { return _dict.Settings.Theme == Theme.CustomSetting && _dict.Settings.PanelColor == chosen; },
                    delegate { UsePanelColor(chosen); });
                _panelSwatchButtons.Add(b);
            }
            _morePanelBtn = MakeButton(page, "其他…");
            _morePanelBtn.Click += delegate(object sender, EventArgs e)
            {
                PickColor(Theme.FromRgb(_dict.Settings.PanelColor), delegate(int rgb) { UsePanelColor(rgb); ApplySettings(); });
            };

            _accentLbl = MakeLabel(page, "選字顏色", null);
            _accentDefaultBtn = AddChoice(page, "預設",
                delegate { return _dict.Settings.AccentColor < 0; },
                delegate { _dict.Settings.AccentColor = -1; });
            foreach (int rgb in AccentSwatches)
            {
                int chosen = rgb;
                Button b = AddSwatch(page, chosen, "選字顏色",
                    delegate { return _dict.Settings.AccentColor == chosen; },
                    delegate { _dict.Settings.AccentColor = chosen; });
                _accentSwatchButtons.Add(b);
            }
            _moreAccentBtn = MakeButton(page, "其他…");
            _moreAccentBtn.Click += delegate(object sender, EventArgs e)
            {
                PickColor(Theme.Resolve(_dict.Settings).Accent, delegate(int rgb) { _dict.Settings.AccentColor = rgb; ApplySettings(); });
            };

            _nextStrokeCheck = AddCheck(page, "候選字下面顯示下一筆", _dict.Settings.ShowNextStroke,
                delegate(bool on) { _dict.Settings.ShowNextStroke = on; });
            _keyGuideCheck = AddCheck(page, "顯示按鍵提示", _dict.Settings.ShowKeyGuide,
                delegate(bool on) { _dict.Settings.ShowKeyGuide = on; });
        }

        private void BuildTypingPage(Panel page)
        {
            _jyutCheck = AddCheck(page, "粵拼模式", _dict.Settings.Jyutping,
                delegate(bool on) { _dict.Settings.Jyutping = on; });
            _jyutHintLbl = MakeLabel(page, "用英文字母打粵拼，不用聲調，例如 ngo = 我。按 Alt+Shift+J 隨時切換。", "muted");

            _relatedNumCheck = AddCheck(page, "用數字鍵 1–9 選關聯詞", _dict.Settings.RelatedNumberKeys,
                delegate(bool on) { _dict.Settings.RelatedNumberKeys = on; });
            _relatedHintLbl = MakeLabel(page, "顯示關聯詞時如要輸入數字，請先按 Esc。", "muted");

            _swapCheck = AddCheck(page, "上下兩排按鍵對調（macOS 筆劃習慣）", _dict.Settings.SwapKeyRows,
                delegate(bool on) { _dict.Settings.SwapKeyRows = on; ShowKeyRows(); });
            _swapHintLbl = MakeLabel(page, "", "muted");

            _punctCheck = AddCheck(page, "全形標點符號", _dict.Settings.FullWidthPunctuation,
                delegate(bool on) { _dict.Settings.FullWidthPunctuation = on; });

#if HOME
            _gameCheck = AddCheck(page, "遊戲模式", _dict.Settings.GameMode,
                delegate(bool on) { _dict.Settings.GameMode = on; });
            _gameHintLbl = MakeLabel(page, "平時暫停。按 Alt+Shift+T 才打字；按 Enter 或 Esc 後自動暫停。", "muted");
#else
            _autoCheck = AddCheck(page, "登入 Windows 時自動啟動", AutoStart.IsOn(AutoStart.RunKey),
                delegate(bool on) { AutoStart.Set(AutoStart.RunKey, on, Application.ExecutablePath); });
            _autoHintLbl = MakeLabel(page, "重新開機後不用自己開啟。刪除資料夾前請先取消。", "muted");
#endif

            _learnCheck = AddCheck(page, "記住我選過的字", _dict.Settings.Learning,
                delegate(bool on) { _dict.Settings.Learning = on; });
            _learnHintLbl = MakeLabel(page, "只儲存在此電腦。", "muted");
            _clearLearnBtn = MakeButton(page, "清除記錄");
            _clearLearnBtn.Click += HandleClearClick;

            _keysTitleLbl = MakeLabel(page, "按鍵", "bold");
            string[,] keys = new string[,]
            {
                { "", "一 丨 丿 丶 乙 ＊（或 Numpad 7 8 9 4 5 6）" },
                { "Space / 1–9", "選字" },
                { "PgUp / PgDn", "翻頁" },
                { "Backspace / Esc", "刪一筆 / 取消" },
                { "Shift", "中 / 英" },
                { "Alt+Shift+J", "筆畫 / 粵拼" },
                { "`", "標點；再按切換 Emoji" },
                { "Alt+Shift+T", "暫停 / 啟用" }
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                _keyLeftLabels.Add(MakeLabel(page, keys[i, 0], null));
                _keyRightLabels.Add(MakeLabel(page, keys[i, 1], "muted"));
            }
            ShowKeyRows();
        }

        // Keeps the key list and its hint in step with the chosen layout.
        private void ShowKeyRows()
        {
            bool swap = _dict.Settings.SwapKeyRows;
            if (_keyLeftLabels.Count > 0)
            {
                string[] letters = new string[6];
                for (int i = 0; i < letters.Length; i++)
                {
                    letters[i] = InputEngine.StrokeLetter((char)('1' + i), swap).ToString();
                }
                _keyLeftLabels[0].Text = string.Join(" ", letters);
            }
            _swapHintLbl.Text = swap
                ? "J K L = 一 丨 丿，U I O = 丶 乙 ＊。Numpad 不變。"
                : "U I O = 一 丨 丿，J K L = 丶 乙 ＊。";
        }

        private void BuildWordsPage(Panel page)
        {
            _charLbl = MakeLabel(page, "單一個字", "muted");
            _codeLbl = MakeLabel(page, "編碼（自動）", "muted");
            _jyutLbl = MakeLabel(page, "粵拼", "muted");

            _charBox = MakeField(page);
            _charBox.MaxLength = 2; // Allow surrogate pairs
            _charBox.TextChanged += HandleCharChanged;
            _codeBox = MakeField(page);
            _jyutBox = MakeField(page);

            _addBtn = MakeButton(page, "加入");
            _addBtn.Tag = "primary";
            _addBtn.Click += HandleAddClick;

            _userList = new ListBox();
            _userList.IntegralHeight = false;
            _userList.BorderStyle = BorderStyle.FixedSingle;
            _userList.Tag = "field";
            _userList.Font = _uiFont;
            _userList.SelectedIndexChanged += delegate(object sender, EventArgs e) { _removeBtn.Enabled = _userList.SelectedIndex >= 0; };
            page.Controls.Add(_userList);

            _emptyHint = MakeLabel(page, "尚未有自訂字。請在上方輸入一個字。", "hint");

            _removeBtn = MakeButton(page, "刪除所選");
            _removeBtn.Click += HandleRemoveClick;
            _importBtn = MakeButton(page, "匯入 JSON…");
            _importBtn.Click += HandleImportClick;
        }

        private void BuildDictionaryPage(Panel page)
        {
            _dictTitleLbl = MakeLabel(page, "目前字典", "bold");
            _metaLabel = MakeLabel(page, string.Empty, null);
            _metaLabel.AutoSize = false;
            _metaLabel.UseMnemonic = false;

            _refreshBtn = MakeButton(page, "更新字典");
            _refreshBtn.Tag = "primary";
            _refreshBtn.Click += HandleRefreshClick;

            _dictHintLbl = MakeLabel(page, "超過 7 天會自動更新。如下載不完整，會保留原有字典。", "muted");
        }

        private void LayoutAll()
        {
            if (!_layoutReady || _inLayout)
            {
                return;
            }
            _inLayout = true;
            SuspendLayout();
            try
            {
                int w = ClientSize.Width;
                int h = ClientSize.Height;
                int pad = S(16);
                int innerW = Math.Max(S(300), w - pad * 2);

                // Top tabs
                int tabGap = S(6);
                int tabH = S(32);
                int tabY = S(12);
                int tabW = (innerW - tabGap * (_tabs.Count - 1)) / _tabs.Count;
                for (int i = 0; i < _tabs.Count; i++)
                {
                    int x = pad + i * (tabW + tabGap);
                    int bw = (i == _tabs.Count - 1) ? (pad + innerW - x) : tabW;
                    _tabs[i].SetBounds(x, tabY, bw, tabH);
                }

                // Bottom bar
                int closeH = S(32);
                int closeY = h - pad - closeH;
                _closeBtn.SetBounds(pad, closeY, innerW, closeH);
                _progressLabel.SetBounds(pad, closeY - S(24), innerW, S(20));

                // Page containers
                int pageTop = tabY + tabH + S(10);
                int pageH = Math.Max(S(180), _progressLabel.Top - pageTop - S(6));
                for (int i = 0; i < _pages.Count; i++)
                {
                    _pages[i].SetBounds(0, pageTop, w, pageH);
                }

                LayoutLookPage(_pages[0], pad);
                LayoutTypingPage(_pages[1], pad);
                LayoutWordsPage(_pages[2], pad);
                LayoutDictionaryPage(_pages[3], pad);
            }
            finally
            {
                ResumeLayout(true);
                _inLayout = false;
            }
        }

        private void LayoutLookPage(Panel page, int pad)
        {
            int pageW = Math.Max(S(280), page.ClientSize.Width - pad * 2);
            _preview.SetBounds(pad, S(4), pageW, S(108));

            int labelW = S(78);
            int ctrlX = pad + labelW;
            int ctrlW = Math.Max(S(200), pageW - labelW);
            int btnH = S(30);
            int gap = S(6);
            int y = _preview.Bottom + S(14);

            // Size row: 小 / 中 / 大
            _sizeLbl.SetBounds(pad, y + S(5), labelW - S(6), S(20));
            int sizeBtnW = Math.Min(S(92), (ctrlW - gap * 2) / 3);
            for (int i = 0; i < _sizeButtons.Count; i++)
            {
                _sizeButtons[i].SetBounds(ctrlX + i * (sizeBtnW + gap), y, sizeBtnW, btnH);
            }
            y += btnH + S(12);

            // Theme row: 跟隨系統 / 深色 / 淺色 / 自訂
            _themeLbl.SetBounds(pad, y + S(5), labelW - S(6), S(20));
            float[] weights = new float[] { 1.35f, 0.9f, 0.9f, 0.9f };
            float totalWeight = 4.05f;
            int availThemeW = ctrlW - gap * 3;
            int tx = ctrlX;
            for (int i = 0; i < _themeButtons.Count; i++)
            {
                int bw = (i == _themeButtons.Count - 1)
                    ? (ctrlX + ctrlW - tx)
                    : Math.Max(S(46), (int)Math.Floor(availThemeW * weights[i] / totalWeight));
                _themeButtons[i].SetBounds(tx, y, bw, btnH);
                tx += bw + gap;
            }
            y += btnH + S(14);

            // Panel color row: 7 swatches + 其他…
            _panelLbl.SetBounds(pad, y + S(5), labelW - S(6), S(20));
            int moreW = Math.Min(S(62), Math.Max(S(50), ctrlW / 5));
            int swCount = _panelSwatchButtons.Count;
            int swGap = S(5);
            int swSize = Math.Max(S(20), Math.Min(S(28), (ctrlW - moreW - swGap * swCount) / swCount));
            int sx = ctrlX;
            for (int i = 0; i < swCount; i++)
            {
                _panelSwatchButtons[i].SetBounds(sx, y + (btnH - swSize) / 2, swSize, swSize);
                sx += swSize + swGap;
            }
            int morePanelW = Math.Max(S(48), ctrlX + ctrlW - sx);
            _morePanelBtn.SetBounds(sx, y, morePanelW, btnH);
            y += btnH + S(14);

            // Accent color row: 預設 + 6 swatches + 其他…
            _accentLbl.SetBounds(pad, y + S(5), labelW - S(6), S(20));
            int defW = Math.Min(S(54), Math.Max(S(44), ctrlW / 6));
            _accentDefaultBtn.SetBounds(ctrlX, y, defW, btnH);
            int ax = ctrlX + defW + swGap;
            int aCount = _accentSwatchButtons.Count;
            int aAvail = ctrlX + ctrlW - ax - moreW - swGap;
            int aSize = Math.Max(S(20), Math.Min(S(28), (aAvail - swGap * (aCount - 1)) / aCount));
            for (int i = 0; i < aCount; i++)
            {
                _accentSwatchButtons[i].SetBounds(ax, y + (btnH - aSize) / 2, aSize, aSize);
                ax += aSize + swGap;
            }
            int moreAccentW = Math.Max(S(48), ctrlX + ctrlW - ax);
            _moreAccentBtn.SetBounds(ax, y, moreAccentW, btnH);
            y += btnH + S(18);

            // Checkboxes
            _nextStrokeCheck.Location = new Point(pad, y);
            y += _nextStrokeCheck.Height + S(10);
            _keyGuideCheck.Location = new Point(pad, y);
            y += _keyGuideCheck.Height + S(10);

            page.AutoScrollMinSize = new Size(0, y);
        }

        private void LayoutTypingPage(Panel page, int pad)
        {
            int pageW = Math.Max(S(280), page.ClientSize.Width - pad * 2);
            int y = S(8);

            _jyutCheck.Location = new Point(pad, y);
            y += _jyutCheck.Height + S(4);
            _jyutHintLbl.MaximumSize = new Size(Math.Max(S(180), pageW - S(20)), 0);
            _jyutHintLbl.Location = new Point(pad + S(20), y);
            y += _jyutHintLbl.Height + S(16);

            _relatedNumCheck.Location = new Point(pad, y);
            y += _relatedNumCheck.Height + S(4);
            _relatedHintLbl.MaximumSize = new Size(Math.Max(S(180), pageW - S(20)), 0);
            _relatedHintLbl.Location = new Point(pad + S(20), y);
            y += _relatedHintLbl.Height + S(16);

            _swapCheck.Location = new Point(pad, y);
            y += _swapCheck.Height + S(4);
            _swapHintLbl.MaximumSize = new Size(Math.Max(S(180), pageW - S(20)), 0);
            _swapHintLbl.Location = new Point(pad + S(20), y);
            y += _swapHintLbl.Height + S(16);

            _punctCheck.Location = new Point(pad, y);
            y += _punctCheck.Height + S(16);

#if HOME
            _gameCheck.Location = new Point(pad, y);
            y += _gameCheck.Height + S(4);
            _gameHintLbl.MaximumSize = new Size(Math.Max(S(180), pageW - S(20)), 0);
            _gameHintLbl.Location = new Point(pad + S(20), y);
            y += _gameHintLbl.Height + S(16);
#else
            _autoCheck.Location = new Point(pad, y);
            y += _autoCheck.Height + S(4);
            _autoHintLbl.MaximumSize = new Size(Math.Max(S(180), pageW - S(20)), 0);
            _autoHintLbl.Location = new Point(pad + S(20), y);
            y += _autoHintLbl.Height + S(16);
#endif

            int clearW = S(96);
            int clearH = S(30);
            _clearLearnBtn.SetBounds(pad + pageW - clearW, y, clearW, clearH);
            _learnCheck.Location = new Point(pad, y);
            y += Math.Max(_learnCheck.Height, S(22)) + S(4);
            _learnHintLbl.MaximumSize = new Size(Math.Max(S(140), pageW - clearW - S(28)), 0);
            _learnHintLbl.Location = new Point(pad + S(20), y);
            y = Math.Max(y + _learnHintLbl.Height, _clearLearnBtn.Bottom) + S(20);

            _keysTitleLbl.Location = new Point(pad, y);
            y += _keysTitleLbl.Height + S(8);

            int leftColW = S(122);
            int rightX = pad + leftColW + S(8);
            int rightW = Math.Max(S(140), pageW - leftColW - S(8));
            for (int i = 0; i < _keyLeftLabels.Count; i++)
            {
                _keyLeftLabels[i].Location = new Point(pad, y);
                _keyRightLabels[i].MaximumSize = new Size(rightW, 0);
                _keyRightLabels[i].Location = new Point(rightX, y);
                int rowH = Math.Max(_keyLeftLabels[i].Height, _keyRightLabels[i].Height);
                y += rowH + S(8);
            }

            page.AutoScrollMinSize = new Size(0, y + S(8));
        }

        private void LayoutWordsPage(Panel page, int pad)
        {
            int pageW = Math.Max(S(280), page.ClientSize.Width - pad * 2);
            int gap = S(8);
            int charW = S(68);
            int addW = S(68);
            int remW = Math.Max(S(120), pageW - charW - addW - gap * 3);
            int codeW = (int)Math.Round(remW * 0.55f);
            int jyutW = Math.Max(S(50), remW - codeW);

            int xChar = pad;
            int xCode = xChar + charW + gap;
            int xJyut = xCode + codeW + gap;
            int xAdd = xJyut + jyutW + gap;

            int lblY = S(6);
            int fieldY = lblY + S(20);
            int fieldH = S(28);

            _charLbl.Location = new Point(xChar, lblY);
            _codeLbl.Location = new Point(xCode, lblY);
            _jyutLbl.Location = new Point(xJyut, lblY);

            _charBox.SetBounds(xChar, fieldY, charW, fieldH);
            _codeBox.SetBounds(xCode, fieldY, codeW, fieldH);
            _jyutBox.SetBounds(xJyut, fieldY, jyutW, fieldH);
            _addBtn.SetBounds(xAdd, fieldY - S(1), Math.Max(S(56), pad + pageW - xAdd), fieldH + S(2));

            int listTop = fieldY + fieldH + S(12);
            int btnH = S(30);
            int listH = Math.Max(S(120), page.ClientSize.Height - listTop - btnH - S(16));
            _userList.SetBounds(pad, listTop, pageW, listH);
            _emptyHint.Location = new Point(pad + S(12), listTop + S(12));
            _emptyHint.MaximumSize = new Size(Math.Max(S(120), pageW - S(24)), 0);

            int btnY = listTop + listH + S(10);
            _removeBtn.SetBounds(pad, btnY, S(104), btnH);
            _importBtn.SetBounds(pad + S(112), btnY, S(118), btnH);

            page.AutoScrollMinSize = new Size(0, btnY + btnH + S(6));
        }

        private void LayoutDictionaryPage(Panel page, int pad)
        {
            int pageW = Math.Max(S(280), page.ClientSize.Width - pad * 2);
            int y = S(8);

            _dictTitleLbl.Location = new Point(pad, y);
            y += _dictTitleLbl.Height + S(8);

            Size metaSz = TextRenderer.MeasureText(_metaLabel.Text, _uiFont,
                new Size(pageW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int metaH = Math.Max(S(96), metaSz.Height + S(10));
            _metaLabel.SetBounds(pad, y, pageW, metaH);
            y += metaH + S(12);

            _refreshBtn.SetBounds(pad, y, pageW, S(36));
            y += S(36) + S(12);

            _dictHintLbl.MaximumSize = new Size(pageW, 0);
            _dictHintLbl.Location = new Point(pad, y);
            y += _dictHintLbl.Height + S(8);

            page.AutoScrollMinSize = new Size(0, y);
        }

        private Button MakeButton(Control parent, string text)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.Font = _uiFont;
            b.UseMnemonic = false;
            parent.Controls.Add(b);
            return b;
        }

        private Label MakeLabel(Control parent, string text, string role)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Tag = role;
            l.Font = (role == "bold") ? _boldFont : _uiFont;
            parent.Controls.Add(l);
            return l;
        }

        private TextBox MakeField(Control parent)
        {
            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.FixedSingle;
            box.Font = _uiFont;
            box.Tag = "field";
            parent.Controls.Add(box);
            return box;
        }

        private Button AddChoice(Control parent, string text, Func<bool> isChosen, Action choose)
        {
            Button b = MakeButton(parent, text);
            _choices[b] = isChosen;
            b.Click += delegate(object sender, EventArgs e)
            {
                choose();
                ApplySettings();
            };
            return b;
        }

        private Button AddSwatch(Control parent, int rgb, string what, Func<bool> isChosen, Action choose)
        {
            Button b = MakeButton(parent, string.Empty);
            b.AccessibleName = what + " #" + rgb.ToString("X6");
            _swatches[b] = Theme.FromRgb(rgb);
            _choices[b] = isChosen;
            b.Click += delegate(object sender, EventArgs e)
            {
                choose();
                ApplySettings();
            };
            return b;
        }

        // Called when the tray menu changes an option that is also shown here.
        public void SyncChecks()
        {
            _keyGuideCheck.Checked = _dict.Settings.ShowKeyGuide;
            _jyutCheck.Checked = _dict.Settings.Jyutping;
            _punctCheck.Checked = _dict.Settings.FullWidthPunctuation;
#if HOME
            _gameCheck.Checked = _dict.Settings.GameMode;
#else
            _autoCheck.Checked = AutoStart.IsOn(AutoStart.RunKey);
#endif
        }

        private CheckBox AddCheck(Control parent, string text, bool value, Action<bool> apply)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.Checked = value;
            box.AutoSize = true;
            box.Font = _uiFont;
            box.CheckedChanged += delegate(object sender, EventArgs e)
            {
                apply(box.Checked);
                ApplySettings();
            };
            parent.Controls.Add(box);
            return box;
        }

        private void ShowPage(int index)
        {
            _page = index;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = i == index;
            }
            _progressLabel.Text = string.Empty;
            ApplyTheme();
            LayoutAll();
        }

        private void ApplyTheme()
        {
            Theme t = Theme.Chrome(_dict.Settings);
            BackColor = t.Surface;
            ForeColor = t.Text;
            ApplyTheme(this, t);
            Invalidate(true);
        }

        private void ApplyTheme(Control parent, Theme t)
        {
            foreach (Control c in parent.Controls)
            {
                string role = c.Tag as string;
                Button b = c as Button;
                if (b != null)
                {
                    StyleButton(b, t);
                }
                else if (role == "field")
                {
                    c.BackColor = t.Field;
                    c.ForeColor = t.Text;
                }
                else if (role == "hint")
                {
                    c.BackColor = t.Field;
                    c.ForeColor = t.Muted;
                }
                else if (role == "muted")
                {
                    c.ForeColor = t.Muted;
                }
                else if (!(c is PictureBox))
                {
                    c.ForeColor = t.Text;
                }
                ApplyTheme(c, t);
            }
        }

        private void StyleButton(Button b, Theme t)
        {
            Func<bool> isChosen;
            bool on = _choices.TryGetValue(b, out isChosen) && isChosen();
            Color swatch;
            if (_swatches.TryGetValue(b, out swatch))
            {
                b.BackColor = swatch;
                b.FlatAppearance.MouseOverBackColor = swatch;
                b.FlatAppearance.BorderColor = on ? t.Text : t.ChipBorder;
                b.FlatAppearance.BorderSize = on ? 3 : 1;
                b.Text = on ? "✓" : string.Empty;
                b.Padding = Padding.Empty;
                b.ForeColor = Theme.Contrast(swatch, Color.White) >= Theme.Contrast(swatch, Color.Black) ? Color.White : Color.Black;
                return;
            }

            bool primary = (b.Tag as string) == "primary";
            bool filled = on || primary;
            b.BackColor = filled ? t.Accent : t.Chip;
            b.ForeColor = filled ? t.OnAccent : t.Text;
            b.FlatAppearance.MouseOverBackColor = filled ? t.Accent : t.Hover;
            bool faint = filled && !t.AccentStandsOut;
            b.FlatAppearance.BorderColor = faint ? t.Text : (filled ? t.Accent : t.ChipBorder);
            b.FlatAppearance.BorderSize = faint ? 2 : 1;
        }

        private void UsePanelColor(int rgb)
        {
            _dict.Settings.PanelColor = rgb;
            _dict.Settings.Theme = Theme.CustomSetting;
        }

        private void PickColor(Color current, Action<int> use)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = current;
                DialogOpen = true;
                try
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        use(dlg.Color.ToArgb() & 0xFFFFFF);
                    }
                }
                finally
                {
                    DialogOpen = false;
                }
            }
        }

        private void UpdatePreview()
        {
            if (_previewEngine == null)
            {
                _previewEngine = new InputEngine(_dict);
                _previewRenderer = new CandidateRenderer(_previewEngine, _dict);
            }
            _previewEngine.ResetTransientState();
            _previewEngine.HandleKeyDown(0x69, false, false, false, false); // 丿 (numpad: same in both layouts)
            _previewEngine.HandleKeyDown(0x67, false, false, false, false); // 一

            Size size;
            using (Graphics g = CreateGraphics())
            {
                size = _previewRenderer.Layout(g, _dpiScale);
            }
            Bitmap picture = new Bitmap(size.Width, size.Height);
            using (Graphics g = Graphics.FromImage(picture))
            {
                _previewRenderer.Paint(g, size, -1, false);
            }
            Image old = _preview.Image;
            _preview.Image = picture;
            if (old != null)
            {
                old.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_previewRenderer != null) _previewRenderer.Dispose();
                if (_preview != null && _preview.Image != null) _preview.Image.Dispose();
                if (_uiFont != null) _uiFont.Dispose();
                if (_boldFont != null) _boldFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private void ApplySettings()
        {
            _dict.SaveSettings();
            ApplyTheme();
            UpdatePreview();
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged();
            }
        }

        private void Tell(string message)
        {
            DialogOpen = true;
            try
            {
                ThemedDialog.Tell(this, _dict.Settings, message);
            }
            finally
            {
                DialogOpen = false;
            }
        }

        private bool Confirm(string message, string yes, string no)
        {
            DialogOpen = true;
            try
            {
                return ThemedDialog.Confirm(this, _dict.Settings, message, yes, no);
            }
            finally
            {
                DialogOpen = false;
            }
        }

        private void HandleClearClick(object sender, EventArgs e)
        {
            if (Confirm("確定清除所有學習記錄？清除後無法復原。", "清除", "取消"))
            {
                _dict.Learned.Clear();
                _progressLabel.Text = "已清除學習記錄。";
                UpdatePreview();
            }
        }

        private void HandleCharChanged(object sender, EventArgs e)
        {
            string ch = _charBox.Text.Trim();
            if (!UnicodeHelper.IsSingleCodePoint(ch))
            {
                return;
            }
            List<DictEntry> known = _dict.EntriesFor(ch);
            if (known.Count > 0)
            {
                _codeBox.Text = known[0].Code;
                _jyutBox.Text = known[0].Jyutping;
                _progressLabel.Text = "已自動填入筆畫編碼，請按「加入」。";
            }
            else
            {
                _codeBox.Text = string.Empty;
                _jyutBox.Text = string.Empty;
                _progressLabel.Text = "字典沒有此字，請自行輸入編碼（1 至 5）。";
            }
        }

        public void SetProgressMessage(string msg, bool isBusy)
        {
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(delegate { SetProgressMessage(msg, isBusy); }));
                return;
            }
            _progressLabel.Text = msg ?? string.Empty;
            _refreshBtn.Enabled = !isBusy;
        }

        public void RefreshView()
        {
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshView));
                return;
            }

            UpdatePreview();
            _metaLabel.Text = _dict.FormatMetaSummary();
            _refreshBtn.Enabled = !(_isRefreshing != null && _isRefreshing());

            _userList.Items.Clear();
            List<DictEntry> list = _dict.GetUserDictCopy();
            for (int i = 0; i < list.Count; i++)
            {
                DictEntry e = list[i];
                string jyut = string.IsNullOrEmpty(e.Jyutping) ? string.Empty : "  (" + e.Jyutping + ")";
                _userList.Items.Add(string.Format("{0}   [{1}]{2}", e.Char, e.Code, jyut));
            }
            _emptyHint.Visible = list.Count == 0;
            if (list.Count == 0)
            {
                _emptyHint.BringToFront();
            }
            _removeBtn.Enabled = false;
            LayoutDictionaryPage(_pages[3], S(16));
        }

        private void HandleRefreshClick(object sender, EventArgs e)
        {
            if (_onRefreshRequested != null)
            {
                _onRefreshRequested();
            }
        }

        private void HandleAddClick(object sender, EventArgs e)
        {
            string ch = _charBox.Text.Trim();
            string code = _codeBox.Text.Trim();
            string jyut = _jyutBox.Text.Trim();

            if (!UnicodeHelper.IsSingleCodePoint(ch))
            {
                Tell("請輸入 1 個字。");
                return;
            }
            if (!UnicodeHelper.IsValidStrokeCode(code))
            {
                Tell("筆畫編碼只可以包含數字 1 至 5。");
                return;
            }

            if (_dict.AddUserWord(ch, code, jyut))
            {
                _charBox.Text = string.Empty;
                _codeBox.Text = string.Empty;
                _jyutBox.Text = string.Empty;
                _charBox.Focus();
                RefreshView();
            }
        }

        private void HandleRemoveClick(object sender, EventArgs e)
        {
            int idx = _userList.SelectedIndex;
            if (idx < 0)
            {
                return;
            }
            _dict.RemoveUserWord(idx);
            RefreshView();
        }

        private void HandleImportClick(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*";
                dlg.Title = "匯入自訂字庫 JSON";
                DialogOpen = true;
                DialogResult picked = dlg.ShowDialog(this);
                DialogOpen = false;
                if (picked != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    string jsonText = File.ReadAllText(dlg.FileName, Encoding.UTF8);
                    int count = _dict.ImportUserDictJson(jsonText);
                    RefreshView();
                    Tell(string.Format("已加入 {0} 個自訂字。", count));
                }
                catch (Exception ex)
                {
                    Tell("JSON 格式錯誤：" + ex.Message);
                }
            }
        }
    }
}
