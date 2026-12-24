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
        private const int FormW = 460;
        private const int Pad = 16;
        private const int InnerW = FormW - Pad * 2;

        private readonly DictManager _dict;
        private readonly Action _onRefreshRequested;
        private readonly Func<bool> _isRefreshing;
        private readonly Action _onSettingsChanged;

        private readonly List<Button> _tabs = new List<Button>();
        private readonly List<Panel> _pages = new List<Panel>();
        // Each segmented or swatch button knows how to tell whether it is the one in use.
        private readonly Dictionary<Button, Func<bool>> _choices = new Dictionary<Button, Func<bool>>();
        private readonly Dictionary<Button, Color> _swatches = new Dictionary<Button, Color>();
        private int _page = 0;

        private Label _metaLabel;
        private Button _refreshBtn;
        private Label _progressLabel;
        private TextBox _charBox;
        private TextBox _codeBox;
        private TextBox _jyutBox;
        private ListBox _userList;
        private Label _emptyHint;
        private Button _removeBtn;
        private PictureBox _preview;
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

            SuspendLayout();
            BuildUi();
            // Positions above are for 96 DPI; scale them on larger displays.
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            ShowPage(0);
            RefreshView();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            int tallest = Screen.FromControl(this).WorkingArea.Height - 20;
            if (Height > tallest)
            {
                Height = tallest;
                Top = Screen.FromControl(this).WorkingArea.Top + 10;
            }
        }

        private void BuildUi()
        {
            Text = "T5 筆畫輸入法 — 設定";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScroll = true;
            ClientSize = new Size(FormW, 524);
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Regular);

            string[] names = new string[] { "外觀", "打字", "自訂字", "字典" };
            int tabW = InnerW / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Button tab = MakeButton(this, names[i], Pad + i * tabW, 12, tabW - 4, 32);
                tab.Click += delegate(object sender, EventArgs e) { ShowPage(index); };
                _tabs.Add(tab);
                _choices[tab] = delegate { return _page == index; };

                Panel page = new Panel();
                page.Location = new Point(0, 52);
                page.Size = new Size(FormW, 402);
                Controls.Add(page);
                _pages.Add(page);
            }

            BuildLookPage(_pages[0]);
            BuildTypingPage(_pages[1]);
            BuildWordsPage(_pages[2]);
            BuildDictionaryPage(_pages[3]);

            _progressLabel = MakeLabel(this, string.Empty, Pad, 460, "muted");
            _progressLabel.AutoSize = false;
            _progressLabel.Size = new Size(InnerW, 20);

            Button close = MakeButton(this, "關閉", Pad, 484, InnerW, 30);
            close.Click += delegate(object sender, EventArgs e) { Close(); };
            CancelButton = close;
        }

        private void BuildLookPage(Panel page)
        {
            _preview = new PictureBox();
            _preview.Location = new Point(Pad, 4);
            _preview.Size = new Size(InnerW, 100);
            _preview.SizeMode = PictureBoxSizeMode.Zoom;
            page.Controls.Add(_preview);

            const int left = Pad + 72;

            MakeLabel(page, "大小", Pad, 118, null);
            string[] sizes = new string[] { "小", "中", "大" };
            for (int i = 0; i < sizes.Length; i++)
            {
                int value = i;
                AddChoice(page, sizes[i], left + i * 66, 112, 62,
                    delegate { return _dict.Settings.UiSize == value; },
                    delegate { _dict.Settings.UiSize = value; });
            }

            MakeLabel(page, "主題", Pad, 158, null);
            string[] themes = new string[] { "跟 Windows", "深色", "淺色", "自訂" };
            int[] widths = new int[] { 96, 66, 66, 66 };
            int x = left;
            for (int i = 0; i < themes.Length; i++)
            {
                int value = i;
                AddChoice(page, themes[i], x, 152, widths[i],
                    delegate { return _dict.Settings.Theme == value; },
                    delegate { _dict.Settings.Theme = value; });
                x += widths[i] + 4;
            }

            MakeLabel(page, "面板顏色", Pad, 200, null);
            x = left;
            foreach (int rgb in PanelSwatches)
            {
                int chosen = rgb;
                AddSwatch(page, x, 194, chosen, "面板顏色",
                    delegate { return _dict.Settings.Theme == Theme.CustomSetting && _dict.Settings.PanelColor == chosen; },
                    delegate { UsePanelColor(chosen); });
                x += 34;
            }
            Button morePanel = MakeButton(page, "其他…", x + 2, 194, Pad + InnerW - x - 2, 28);
            morePanel.Click += delegate(object sender, EventArgs e)
            {
                PickColor(Theme.FromRgb(_dict.Settings.PanelColor), delegate(int rgb) { UsePanelColor(rgb); ApplySettings(); });
            };

            MakeLabel(page, "揀字顏色", Pad, 242, null);
            AddChoice(page, "預設", left, 236, 52,
                delegate { return _dict.Settings.AccentColor < 0; },
                delegate { _dict.Settings.AccentColor = -1; });
            x = left + 56;
            foreach (int rgb in AccentSwatches)
            {
                int chosen = rgb;
                AddSwatch(page, x, 236, chosen, "揀字顏色",
                    delegate { return _dict.Settings.AccentColor == chosen; },
                    delegate { _dict.Settings.AccentColor = chosen; });
                x += 34;
            }
            Button moreAccent = MakeButton(page, "其他…", x + 2, 236, Pad + InnerW - x - 2, 28);
            moreAccent.Click += delegate(object sender, EventArgs e)
            {
                PickColor(Theme.Resolve(_dict.Settings).Accent, delegate(int rgb) { _dict.Settings.AccentColor = rgb; ApplySettings(); });
            };

            AddCheck(page, 290, "候選字下面顯示下一筆", _dict.Settings.ShowNextStroke,
                delegate(bool on) { _dict.Settings.ShowNextStroke = on; });
            AddCheck(page, 320, "顯示按鍵提示", _dict.Settings.ShowKeyGuide,
                delegate(bool on) { _dict.Settings.ShowKeyGuide = on; });
        }

        private void BuildTypingPage(Panel page)
        {
            AddCheck(page, 8, "數字鍵 1–9 揀關聯詞", _dict.Settings.RelatedNumberKeys,
                delegate(bool on) { _dict.Settings.RelatedNumberKeys = on; });
            MakeLabel(page, "關聯詞出現嗰陣想打數字，先撳 Esc。", Pad + 20, 32, "muted");

            AddCheck(page, 66, "全形標點符號", _dict.Settings.FullWidthPunctuation,
                delegate(bool on) { _dict.Settings.FullWidthPunctuation = on; });

            AddCheck(page, 100, "記住我揀過嘅字", _dict.Settings.Learning,
                delegate(bool on) { _dict.Settings.Learning = on; });
            MakeLabel(page, "只存喺呢部電腦。", Pad + 20, 124, "muted");
            Button clear = MakeButton(page, "清除記錄", Pad + InnerW - 100, 102, 100, 30);
            clear.Click += HandleClearClick;

            MakeLabel(page, "按鍵", Pad, 170, "bold");
            string[,] keys = new string[,]
            {
                { "U I O J K L", "一 丨 丿 丶 乙 ＊（或者 Numpad 7 8 9 4 5 6）" },
                { "Space / 1–9", "揀字" },
                { "PgUp / PgDn", "翻頁" },
                { "Backspace / Esc", "刪一筆 / 取消" },
                { "Shift", "中 / 英" },
                { "`", "標點；再撳轉 Emoji" },
                { "Alt+Shift+T", "暫停 / 啟用" }
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                MakeLabel(page, keys[i, 0], Pad, 196 + i * 27, null);
                MakeLabel(page, keys[i, 1], Pad + 124, 196 + i * 27, "muted");
            }
        }

        private void BuildWordsPage(Panel page)
        {
            MakeLabel(page, "字（打一個）", Pad, 6, "muted");
            MakeLabel(page, "編碼（自動）", Pad + 90, 6, "muted");
            MakeLabel(page, "粵拼", Pad + 228, 6, "muted");

            _charBox = MakeField(page, Pad, 28, 80);
            _charBox.MaxLength = 2; // Allow surrogate pairs
            _charBox.TextChanged += HandleCharChanged;
            _codeBox = MakeField(page, Pad + 90, 28, 128);
            _jyutBox = MakeField(page, Pad + 228, 28, 110);

            Button add = MakeButton(page, "加入", Pad + InnerW - 70, 26, 70, 30);
            add.Tag = "primary";
            add.Click += HandleAddClick;

            _userList = new ListBox();
            _userList.Location = new Point(Pad, 70);
            _userList.Size = new Size(InnerW, 280);
            _userList.IntegralHeight = false;
            _userList.BorderStyle = BorderStyle.FixedSingle;
            _userList.Tag = "field";
            _userList.SelectedIndexChanged += delegate(object sender, EventArgs e) { _removeBtn.Enabled = _userList.SelectedIndex >= 0; };
            page.Controls.Add(_userList);

            _emptyHint = MakeLabel(page, "仲未有自訂字。喺上面打一個字就得。", Pad + 12, 84, "hint");

            _removeBtn = MakeButton(page, "刪除所選", Pad, 362, 110, 30);
            _removeBtn.Click += HandleRemoveClick;
            Button import = MakeButton(page, "匯入 JSON…", Pad + 118, 362, 120, 30);
            import.Click += HandleImportClick;
        }

        private void BuildDictionaryPage(Panel page)
        {
            MakeLabel(page, "目前字典", Pad, 8, "bold");
            _metaLabel = MakeLabel(page, string.Empty, Pad, 36, null);
            _metaLabel.AutoSize = false;
            _metaLabel.Size = new Size(InnerW, 120);
            _metaLabel.UseMnemonic = false;

            _refreshBtn = MakeButton(page, "更新字典", Pad, 166, InnerW, 36);
            _refreshBtn.Tag = "primary";
            _refreshBtn.Click += HandleRefreshClick;

            MakeLabel(page, "過咗 7 日會自動更新。下載唔齊就保留原本字典。", Pad, 212, "muted");
        }

        private Button MakeButton(Control parent, string text, int x, int y, int w, int h)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.UseMnemonic = false;
            parent.Controls.Add(b);
            return b;
        }

        private Label MakeLabel(Control parent, string text, int x, int y, string role)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.AutoSize = true;
            l.Tag = role;
            if (role == "bold")
            {
                l.Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
            }
            parent.Controls.Add(l);
            return l;
        }

        private TextBox MakeField(Control parent, int x, int y, int w)
        {
            TextBox box = new TextBox();
            box.Location = new Point(x, y);
            box.Size = new Size(w, 26);
            box.BorderStyle = BorderStyle.FixedSingle;
            box.Tag = "field";
            parent.Controls.Add(box);
            return box;
        }

        private void AddChoice(Control parent, string text, int x, int y, int w, Func<bool> isChosen, Action choose)
        {
            Button b = MakeButton(parent, text, x, y, w, 28);
            _choices[b] = isChosen;
            b.Click += delegate(object sender, EventArgs e)
            {
                choose();
                ApplySettings();
            };
        }

        private void AddSwatch(Control parent, int x, int y, int rgb, string what, Func<bool> isChosen, Action choose)
        {
            Button b = MakeButton(parent, string.Empty, x, y, 28, 28);
            b.AccessibleName = what + " #" + rgb.ToString("X6");
            _swatches[b] = Theme.FromRgb(rgb);
            _choices[b] = isChosen;
            b.Click += delegate(object sender, EventArgs e)
            {
                choose();
                ApplySettings();
            };
        }

        private void AddCheck(Control parent, int y, string text, bool value, Action<bool> apply)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.Checked = value;
            box.AutoSize = true;
            box.Location = new Point(Pad, y);
            box.CheckedChanged += delegate(object sender, EventArgs e)
            {
                apply(box.Checked);
                ApplySettings();
            };
            parent.Controls.Add(box);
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
        }

        // This window is plain light or dark, following the candidate window.
        private Theme WindowTheme()
        {
            Theme panel = Theme.Resolve(_dict.Settings);
            bool light = Theme.Contrast(panel.Surface, Color.Black) > Theme.Contrast(panel.Surface, Color.White);
            return light ? Theme.Light : Theme.Dark;
        }

        private void ApplyTheme()
        {
            Theme t = WindowTheme();
            // The default red is only swapped out on the candidate panel itself,
            // where it may not show; this window keeps it.
            Theme chosen = _dict.Settings.AccentColor < 0 ? t : Theme.Resolve(_dict.Settings);
            BackColor = t.Surface;
            ForeColor = t.Text;
            ApplyTheme(this, t, chosen);
            Invalidate(true);
        }

        private void ApplyTheme(Control parent, Theme t, Theme chosen)
        {
            foreach (Control c in parent.Controls)
            {
                string role = c.Tag as string;
                Button b = c as Button;
                if (b != null)
                {
                    StyleButton(b, t, chosen);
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
                ApplyTheme(c, t, chosen);
            }
        }

        private void StyleButton(Button b, Theme t, Theme chosen)
        {
            Func<bool> isChosen;
            bool on = _choices.TryGetValue(b, out isChosen) && isChosen();
            Color swatch;
            if (_swatches.TryGetValue(b, out swatch))
            {
                b.BackColor = swatch;
                b.FlatAppearance.MouseOverBackColor = swatch;
                // A thick ring and a tick mark the colour in use.
                b.FlatAppearance.BorderColor = on ? t.Text : t.ChipBorder;
                b.FlatAppearance.BorderSize = on ? 3 : 1;
                b.Text = on ? "✓" : string.Empty;
                b.Padding = Padding.Empty;
                b.ForeColor = Theme.Contrast(swatch, Color.White) >= Theme.Contrast(swatch, Color.Black) ? Color.White : Color.Black;
                return;
            }

            bool primary = (b.Tag as string) == "primary";
            bool filled = on || primary;
            b.BackColor = filled ? chosen.Accent : t.Chip;
            b.ForeColor = filled ? chosen.OnAccent : t.Text;
            b.FlatAppearance.MouseOverBackColor = filled ? chosen.Accent : t.Hover;
            bool faint = filled && Theme.Contrast(chosen.Accent, t.Surface) < 2.0;
            b.FlatAppearance.BorderColor = faint ? t.Text : (filled ? chosen.Accent : t.ChipBorder);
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

        // A sample candidate window, drawn with the current look.
        private void UpdatePreview()
        {
            if (_previewEngine == null)
            {
                _previewEngine = new InputEngine(_dict);
                _previewRenderer = new CandidateRenderer(_previewEngine, _dict);
            }
            // Re-typed each time so a freshly downloaded dictionary shows up.
            _previewEngine.ResetTransientState();
            _previewEngine.HandleKeyDown(0x4F, false, false, false, false); // 丿
            _previewEngine.HandleKeyDown(0x55, false, false, false, false); // 一

            Size size;
            using (Graphics g = CreateGraphics())
            {
                size = _previewRenderer.Layout(g, g.DpiX / 96f);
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

        private void HandleClearClick(object sender, EventArgs e)
        {
            DialogResult answer = MessageBox.Show(this, "清除晒學過嘅字？清咗就搵唔返。", "T5 筆畫輸入法",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer == DialogResult.Yes)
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
                _progressLabel.Text = "已自動填筆畫編碼，撳「加入」就得。";
            }
            else
            {
                _codeBox.Text = string.Empty;
                _jyutBox.Text = string.Empty;
                _progressLabel.Text = "字典冇呢個字，請自己輸入編碼（1 至 5）。";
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
                MessageBox.Show(this, "請輸入 1 個字。", "T5 筆畫輸入法", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!UnicodeHelper.IsValidStrokeCode(code))
            {
                MessageBox.Show(this, "筆畫編碼只可以包含數字 1 至 5。", "T5 筆畫輸入法", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    MessageBox.Show(this, string.Format("已加入 {0} 個自訂字。", count), "T5 筆畫輸入法",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "JSON 格式錯誤：" + ex.Message, "T5 筆畫輸入法",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
