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

        public SettingsForm(DictManager dict, Action onRefreshRequested, Func<bool> isRefreshing)
        {
            _dict = dict;
            _onRefreshRequested = onRefreshRequested;
            _isRefreshing = isRefreshing;

            BuildUi();
            RefreshView();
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
            Width = 480;
            Height = 560;
            BackColor = voidBlack;
            ForeColor = boneWhite;
            Font = new Font("Microsoft JhengHei UI", 9.5f, FontStyle.Regular);

            int pad = 16;
            int innerW = ClientSize.Width - pad * 2;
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
            _metaBox.BackColor = surfaceDark;
            _metaBox.ForeColor = boneWhite;
            _metaBox.BorderStyle = BorderStyle.FixedSingle;
            _metaBox.Location = new Point(pad, y);
            _metaBox.Size = new Size(innerW, 92);
            Controls.Add(_metaBox);
            y += 100;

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

            _charBox = new TextBox();
            _charBox.Location = new Point(pad, y);
            _charBox.Size = new Size(70, 26);
            _charBox.MaxLength = 2; // Allow surrogate pairs
            _charBox.BackColor = surfaceDark;
            _charBox.ForeColor = boneWhite;
            _charBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_charBox);

            Label lblCharHint = new Label();
            lblCharHint.Text = "字";
            lblCharHint.ForeColor = mutedGray;
            lblCharHint.Location = new Point(pad + 74, y + 4);
            lblCharHint.AutoSize = true;
            Controls.Add(lblCharHint);

            _codeBox = new TextBox();
            _codeBox.Location = new Point(pad + 98, y);
            _codeBox.Size = new Size(125, 26);
            _codeBox.BackColor = surfaceDark;
            _codeBox.ForeColor = boneWhite;
            _codeBox.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_codeBox);

            Label lblCodeHint = new Label();
            lblCodeHint.Text = "編碼(1-5)";
            lblCodeHint.ForeColor = mutedGray;
            lblCodeHint.Location = new Point(pad + 227, y + 4);
            lblCodeHint.AutoSize = true;
            Controls.Add(lblCodeHint);

            _jyutBox = new TextBox();
            _jyutBox.Location = new Point(pad + 294, y);
            _jyutBox.Size = new Size(76, 26);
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
            y += 38;

            Label lblGuide = new Label();
            lblGuide.Text = "筆畫：U/Num7=一  I/Num8=丨  O/Num9=丿  J/Num4=丶  K/Num5=乙  L/Num6=＊\r\n切換中英：Shift　啟用/暫停：Alt+Shift+T　` 標點表（再按 ` 或 Tab 切 Emoji）";
            lblGuide.ForeColor = mutedGray;
            lblGuide.BackColor = Color.FromArgb(14, 14, 14);
            lblGuide.BorderStyle = BorderStyle.FixedSingle;
            lblGuide.Padding = new Padding(8);
            lblGuide.Location = new Point(pad, y);
            lblGuide.Size = new Size(innerW, 54);
            Controls.Add(lblGuide);
            y += 66;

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
                if (dlg.ShowDialog(this) != DialogResult.OK)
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
