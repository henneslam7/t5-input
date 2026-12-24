using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class SettingsForm : Form
    {
        private readonly DictManager _dict;
        private readonly Action _onRefreshRequested;
        private readonly Func<bool> _isRefreshing;

        private TextBox _metaBox;
        private Button _refreshBtn;
        private Label _progressLabel;
        private TextBox _charBox;
        private TextBox _codeBox;
        private TextBox _jyutBox;
        private Button _addBtn;
        private ListBox _userList;
        private Button _removeBtn;
        private Button _importBtn;
        private Button _closeBtn;
        private readonly Action _onSettingsChanged;
        private ComboBox _themeBox;
        private PictureBox _preview;
        private InputEngine _previewEngine;
        private CandidateRenderer _previewRenderer;

        public bool DialogOpen { get; private set; }

        private static readonly int[] PanelSwatches = new int[] { 0x1F2A44, 0x1E3A2F, 0x3B2A4A, 0x4A3426, 0xF3E9D2, 0xDCEBFA, 0xF8E1E7 };
        private static readonly int[] AccentSwatches = new int[] { 0x1D5FBF, 0x1F7A4D, 0x6B3FA0, 0xD6336C, 0xF08C00, 0xFFD23F };

        // The character box accepts T5 input; the other boxes need plain keys.
        public bool WantsChineseInput
        {
            get { return ActiveControl == _charBox; }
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
            Color voidBlack = Color.FromArgb(4, 4, 4);        // #040404
            Color bloodRed = Color.FromArgb(158, 14, 14);     // #9E0E0E
            Color boneWhite = Color.FromArgb(232, 228, 216);  // #E8E4D8
            Color mutedGray = Color.FromArgb(150, 148, 142);  // #96948E
            Color surfaceDark = Color.FromArgb(17, 17, 16);   // #111110
            Color btnDark = Color.FromArgb(24, 24, 23);       // #181817
            Color borderDark = Color.FromArgb(68, 66, 62);    // #44423E

            Text = "T5 筆畫輸入法 — 字典設定";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScroll = true;
            ClientSize = new Size(464, 964);
            BackColor = voidBlack;
            ForeColor = boneWhite;
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Regular);

            int pad = 16;
            int innerW = ClientSize.Width - pad * 2 - SystemInformation.VerticalScrollBarWidth;
            int y = pad;

            Panel accentBar = new Panel();
            accentBar.BackColor = bloodRed;
            accentBar.Location = new Point(0, 0);
            accentBar.Size = new Size(ClientSize.Width, 3);
            Controls.Add(accentBar);

            Label lblDict = new Label();
            lblDict.Text = "目前字典 Current dictionary";
            lblDict.Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
            lblDict.ForeColor = boneWhite;
            lblDict.Location = new Point(pad, y);
            lblDict.AutoSize = true;
            Controls.Add(lblDict);
            y += 24;

            _metaBox = new TextBox();
            _metaBox.Multiline = true;
            _metaBox.ReadOnly = true;
            _metaBox.TabStop = false;
            _metaBox.BackColor = surfaceDark;
            _metaBox.ForeColor = boneWhite;
            _metaBox.BorderStyle = BorderStyle.FixedSingle;
            _metaBox.Location = new Point(pad, y);
            _metaBox.Size = new Size(innerW, 104);
            Controls.Add(_metaBox);
            y += 112;

            _refreshBtn = new Button();
            _refreshBtn.Text = "更新字典 Update dictionary";
            _refreshBtn.BackColor = bloodRed;
            _refreshBtn.ForeColor = boneWhite;
            _refreshBtn.FlatStyle = FlatStyle.Flat;
            _refreshBtn.FlatAppearance.BorderSize = 0;
            _refreshBtn.Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
            _refreshBtn.Location = new Point(pad, y);
            _refreshBtn.Size = new Size(innerW, 34);
            _refreshBtn.Click += HandleRefreshClick;
            Controls.Add(_refreshBtn);
            y += 38;

            _progressLabel = new Label();
            _progressLabel.ForeColor = Color.FromArgb(215, 55, 55);
            _progressLabel.Location = new Point(pad, y);
            _progressLabel.Size = new Size(innerW, 20);
            Controls.Add(_progressLabel);
            y += 26;

            Label lblCustom = new Label();
            lblCustom.Text = "自訂字 Custom words";
            lblCustom.Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
            lblCustom.ForeColor = boneWhite;
            lblCustom.Location = new Point(pad, y);
            lblCustom.AutoSize = true;
            Controls.Add(lblCustom);
            y += 24;

            string[] headings = new string[] { "字（打一個）", "編碼 1-5（自動）", "粵拼" };
            int[] columns = new int[] { 0, 80, 215 };
            for (int i = 0; i < headings.Length; i++)
            {
                Label head = new Label();
                head.Text = headings[i];
                head.ForeColor = mutedGray;
                head.Font = new Font("Microsoft JhengHei UI", 8.5f);
                head.Location = new Point(pad + columns[i], y);
                head.AutoSize = true;
                Controls.Add(head);
            }
            y += 19;

            _charBox = new TextBox();
            _charBox.Location = new Point(pad, y);
            _charBox.Size = new Size(70, 26);
            _charBox.MaxLength = 2; // Allow surrogate pairs
            _charBox.BackColor = surfaceDark;
            _charBox.ForeColor = boneWhite;
            _charBox.BorderStyle = BorderStyle.FixedSingle;
            _charBox.TextChanged += HandleCharChanged;
            Controls.Add(_charBox);

            _codeBox = new TextBox();
            _codeBox.Location = new Point(pad + 80, y);
            _codeBox.Size = new Size(125, 26);
            _codeBox.BackColor = surfaceDark;
            _codeBox.ForeColor = boneWhite;
            _codeBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_codeBox);

            _jyutBox = new TextBox();
            _jyutBox.Location = new Point(pad + 215, y);
            _jyutBox.Size = new Size(100, 26);
            _jyutBox.BackColor = surfaceDark;
            _jyutBox.ForeColor = boneWhite;
            _jyutBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_jyutBox);

            _addBtn = new Button();
            _addBtn.Text = "加";
            _addBtn.BackColor = bloodRed;
            _addBtn.ForeColor = boneWhite;
            _addBtn.FlatStyle = FlatStyle.Flat;
            _addBtn.FlatAppearance.BorderSize = 0;
            _addBtn.Location = new Point(pad + innerW - 56, y - 1);
            _addBtn.Size = new Size(56, 28);
            _addBtn.Click += HandleAddClick;
            Controls.Add(_addBtn);
            y += 34;

            _userList = new ListBox();
            _userList.Location = new Point(pad, y);
            _userList.Size = new Size(innerW, 96);
            _userList.BackColor = surfaceDark;
            _userList.ForeColor = boneWhite;
            _userList.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_userList);
            y += 102;

            _removeBtn = new Button();
            _removeBtn.Text = "刪除所選";
            _removeBtn.BackColor = btnDark;
            _removeBtn.ForeColor = boneWhite;
            _removeBtn.FlatStyle = FlatStyle.Flat;
            _removeBtn.FlatAppearance.BorderColor = borderDark;
            _removeBtn.FlatAppearance.BorderSize = 1;
            _removeBtn.Location = new Point(pad, y);
            _removeBtn.Size = new Size(100, 28);
            _removeBtn.Click += HandleRemoveClick;
            Controls.Add(_removeBtn);

            _importBtn = new Button();
            _importBtn.Text = "匯入 JSON…";
            _importBtn.BackColor = btnDark;
            _importBtn.ForeColor = boneWhite;
            _importBtn.FlatStyle = FlatStyle.Flat;
            _importBtn.FlatAppearance.BorderColor = borderDark;
            _importBtn.FlatAppearance.BorderSize = 1;
            _importBtn.Location = new Point(pad + 108, y);
            _importBtn.Size = new Size(118, 28);
            _importBtn.Click += HandleImportClick;
            Controls.Add(_importBtn);
            y += 40;

            Label lblLook = new Label();
            lblLook.Text = "外觀同打字 Options";
            lblLook.Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
            lblLook.Location = new Point(pad, y);
            lblLook.AutoSize = true;
            Controls.Add(lblLook);
            y += 26;

            AppSettings current = _dict.Settings;
            AddCombo(pad, y, "大小", new string[] { "小", "中", "大" }, current.UiSize,
                delegate(int i) { _dict.Settings.UiSize = i; });
            _themeBox = AddCombo(pad + 190, y, "主題", new string[] { "跟 Windows", "深色", "淺色", "自訂顏色" }, current.Theme,
                delegate(int i) { _dict.Settings.Theme = i; });
            y += 34;

            Label lblColor = new Label();
            lblColor.Text = "面板顏色";
            lblColor.Location = new Point(pad, y + 4);
            lblColor.AutoSize = true;
            Controls.Add(lblColor);

            int swatchX = pad + 70;
            foreach (int rgb in PanelSwatches)
            {
                int chosen = rgb;
                Button swatch = new Button();
                swatch.FlatStyle = FlatStyle.Flat;
                swatch.BackColor = Theme.FromRgb(chosen);
                swatch.FlatAppearance.BorderColor = mutedGray;
                swatch.Location = new Point(swatchX, y);
                swatch.Size = new Size(26, 26);
                swatch.AccessibleName = "面板顏色 #" + chosen.ToString("X6");
                swatch.Click += delegate(object sender, EventArgs e) { UsePanelColor(chosen); };
                Controls.Add(swatch);
                swatchX += 31;
            }

            Button moreColors = new Button();
            moreColors.Text = "其他顏色…";
            moreColors.BackColor = btnDark;
            moreColors.ForeColor = boneWhite;
            moreColors.FlatStyle = FlatStyle.Flat;
            moreColors.FlatAppearance.BorderColor = borderDark;
            moreColors.Location = new Point(swatchX + 2, y - 1);
            moreColors.Size = new Size(pad + innerW - swatchX - 2, 28);
            moreColors.Click += HandleMoreColors;
            Controls.Add(moreColors);
            y += 34;

            Label lblAccent = new Label();
            lblAccent.Text = "揀字顏色";
            lblAccent.Location = new Point(pad, y + 4);
            lblAccent.AutoSize = true;
            Controls.Add(lblAccent);

            int accentX = pad + 70;
            foreach (int rgb in AccentSwatches)
            {
                int chosen = rgb;
                Button swatch = new Button();
                swatch.FlatStyle = FlatStyle.Flat;
                swatch.BackColor = Theme.FromRgb(chosen);
                swatch.FlatAppearance.BorderColor = mutedGray;
                swatch.Location = new Point(accentX, y);
                swatch.Size = new Size(26, 26);
                swatch.AccessibleName = "揀字顏色 #" + chosen.ToString("X6");
                swatch.Click += delegate(object sender, EventArgs e) { UseAccentColor(chosen); };
                Controls.Add(swatch);
                accentX += 31;
            }

            Button defaultAccent = new Button();
            defaultAccent.Text = "預設";
            defaultAccent.BackColor = btnDark;
            defaultAccent.ForeColor = boneWhite;
            defaultAccent.FlatStyle = FlatStyle.Flat;
            defaultAccent.FlatAppearance.BorderColor = borderDark;
            defaultAccent.Location = new Point(accentX + 2, y - 1);
            defaultAccent.Size = new Size(48, 28);
            defaultAccent.Click += delegate(object sender, EventArgs e) { UseAccentColor(-1); };
            Controls.Add(defaultAccent);

            Button moreAccent = new Button();
            moreAccent.Text = "其他…";
            moreAccent.BackColor = btnDark;
            moreAccent.ForeColor = boneWhite;
            moreAccent.FlatStyle = FlatStyle.Flat;
            moreAccent.FlatAppearance.BorderColor = borderDark;
            moreAccent.Location = new Point(accentX + 54, y - 1);
            moreAccent.Size = new Size(pad + innerW - accentX - 54, 28);
            moreAccent.Click += HandleMoreAccent;
            Controls.Add(moreAccent);
            y += 34;

            _preview = new PictureBox();
            _preview.Location = new Point(pad, y);
            _preview.Size = new Size(innerW, 100);
            _preview.SizeMode = PictureBoxSizeMode.Zoom;
            Controls.Add(_preview);
            y += 106;
            UpdatePreview();

            AddCheck(pad, y, "候選字下面顯示下一筆", current.ShowNextStroke,
                delegate(bool on) { _dict.Settings.ShowNextStroke = on; });
            y += 26;
            AddCheck(pad, y, "數字鍵 1–9 揀關聯詞（打數字前撳 Esc）", current.RelatedNumberKeys,
                delegate(bool on) { _dict.Settings.RelatedNumberKeys = on; });
            y += 26;
            AddCheck(pad, y, "記住我揀過嘅字（只存本機）", current.Learning,
                delegate(bool on) { _dict.Settings.Learning = on; });

            Button clearBtn = new Button();
            clearBtn.Text = "清除記錄";
            clearBtn.BackColor = btnDark;
            clearBtn.ForeColor = boneWhite;
            clearBtn.FlatStyle = FlatStyle.Flat;
            clearBtn.FlatAppearance.BorderColor = borderDark;
            clearBtn.Location = new Point(pad + innerW - 100, y - 4);
            clearBtn.Size = new Size(100, 28);
            clearBtn.Click += delegate(object sender, EventArgs e)
            {
                _dict.Learned.Clear();
                _progressLabel.Text = "已清除學習記錄";
                MessageBox.Show(this, "已清除學習記錄。", "T5 筆畫輸入法", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            Controls.Add(clearBtn);
            y += 36;

            Label lblGuide = new Label();
            lblGuide.Text = "U/Num7=一　I/Num8=丨　O/Num9=丿\r\nJ/Num4=丶　K/Num5=乙　L/Num6=＊\r\nShift 中/英　Alt+Shift+T 暫停\r\n` 標點（再撳 ` 或 Tab 轉 Emoji）";
            lblGuide.ForeColor = mutedGray;
            lblGuide.BackColor = Color.FromArgb(14, 14, 14);
            lblGuide.BorderStyle = BorderStyle.FixedSingle;
            lblGuide.Padding = new Padding(8);
            lblGuide.Location = new Point(pad, y);
            lblGuide.Size = new Size(innerW, 96);
            Controls.Add(lblGuide);
            y += 106;

            _closeBtn = new Button();
            _closeBtn.Text = "關閉 Close";
            _closeBtn.BackColor = btnDark;
            _closeBtn.ForeColor = boneWhite;
            _closeBtn.FlatStyle = FlatStyle.Flat;
            _closeBtn.FlatAppearance.BorderColor = borderDark;
            _closeBtn.FlatAppearance.BorderSize = 1;
            _closeBtn.Location = new Point(pad, y);
            _closeBtn.Size = new Size(innerW, 34);
            _closeBtn.Click += delegate(object sender, EventArgs e) { Close(); };
            Controls.Add(_closeBtn);
        }

        private void UsePanelColor(int rgb)
        {
            _dict.Settings.PanelColor = rgb;
            _dict.Settings.Theme = Theme.CustomSetting;
            _themeBox.SelectedIndex = Theme.CustomSetting;
            ApplySettings();
        }

        private void UseAccentColor(int rgb)
        {
            _dict.Settings.AccentColor = rgb;
            ApplySettings();
        }

        private void HandleMoreColors(object sender, EventArgs e)
        {
            PickColor(Theme.FromRgb(_dict.Settings.PanelColor), UsePanelColor);
        }

        private void HandleMoreAccent(object sender, EventArgs e)
        {
            PickColor(Theme.Resolve(_dict.Settings).Accent, UseAccentColor);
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
            if (_preview == null)
            {
                return;
            }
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

        private ComboBox AddCombo(int x, int y, string label, string[] items, int selected, Action<int> apply)
        {
            Label l = new Label();
            l.Text = label;
            l.Location = new Point(x, y + 4);
            l.AutoSize = true;
            Controls.Add(l);

            ComboBox box = new ComboBox();
            box.DropDownStyle = ComboBoxStyle.DropDownList;
            box.Items.AddRange(items);
            box.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, selected));
            box.Location = new Point(x + 42, y);
            box.Size = new Size(120, 26);
            box.SelectedIndexChanged += delegate(object sender, EventArgs e)
            {
                apply(box.SelectedIndex);
                ApplySettings();
            };
            Controls.Add(box);
            return box;
        }

        private void AddCheck(int x, int y, string text, bool value, Action<bool> apply)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.Checked = value;
            box.AutoSize = true;
            box.Location = new Point(x, y);
            box.CheckedChanged += delegate(object sender, EventArgs e)
            {
                apply(box.Checked);
                ApplySettings();
            };
            Controls.Add(box);
        }

        private void ApplySettings()
        {
            _dict.SaveSettings();
            UpdatePreview();
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged();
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
                _progressLabel.Text = "已自動填筆畫編碼，撳「加」就得。";
            }
            else
            {
                _codeBox.Text = string.Empty;
                _jyutBox.Text = string.Empty;
                _progressLabel.Text = "字典冇呢個字，請自己輸入編碼。";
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
            UpdatePreview();
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshView));
                return;
            }

            _metaBox.Text = _dict.FormatMetaSummary();
            _refreshBtn.Enabled = !(_isRefreshing != null && _isRefreshing());

            _userList.Items.Clear();
            List<DictEntry> list = _dict.GetUserDictCopy();
            for (int i = 0; i < list.Count; i++)
            {
                DictEntry e = list[i];
                string jyut = string.IsNullOrEmpty(e.Jyutping) ? string.Empty : "  (" + e.Jyutping + ")";
                _userList.Items.Add(string.Format("{0}   [{1}]{2}", e.Char, e.Code, jyut));
            }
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
