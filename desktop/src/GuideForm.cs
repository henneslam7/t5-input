using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    // First-run practice window. You type into it with the real input method.
    public class GuideForm : Form
    {
        private static readonly string[] Targets = new string[] { "十", "人", "口", "大", "我" };

        private readonly DictManager _dict;
        private readonly Label _target;
        private readonly Label _hint;
        private readonly TextBox _box;
        private readonly Button _closeBtn;
        private readonly Timer _refresh;
        private int _step = 0;

        public GuideForm(DictManager dict)
        {
            _dict = dict;
            Theme t = Theme.Resolve(dict.Settings.Theme);
            SuspendLayout();

            Text = "T5 筆畫輸入法 — 使用教學";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(480, 440);
            BackColor = t.Surface;
            ForeColor = t.Text;
            Font = new Font("Microsoft JhengHei UI", 10f);

            Label intro = new Label();
            intro.Text = "每個字按書寫筆順打，只分五種筆畫：\r\n\r\n"
                + "U = 一 橫　　I = 丨 直　　O = 丿 撇\r\n"
                + "J = 丶 點/捺　K = 乙 折　　L = ＊ 唔肯定\r\n\r\n"
                + "唔使打晒：見到個字就撳 Space 或者數字。\r\n"
                + "撳一下 Shift 轉中英；Alt+Shift+T 暫停。";
            intro.Location = new Point(20, 16);
            intro.Size = new Size(440, 150);
            Controls.Add(intro);

            _target = new Label();
            _target.Font = new Font("Microsoft JhengHei UI", 26f, FontStyle.Bold);
            _target.Location = new Point(20, 176);
            _target.Size = new Size(440, 58);
            Controls.Add(_target);

            _hint = new Label();
            _hint.ForeColor = t.Muted;
            _hint.Location = new Point(20, 240);
            _hint.Size = new Size(440, 66);
            Controls.Add(_hint);

            _box = new TextBox();
            _box.Font = new Font("Microsoft JhengHei UI", 18f);
            _box.BackColor = t.Field;
            _box.ForeColor = t.Text;
            _box.BorderStyle = BorderStyle.FixedSingle;
            _box.Location = new Point(20, 314);
            _box.Size = new Size(440, 40);
            _box.TextChanged += HandleTextChanged;
            Controls.Add(_box);

            _closeBtn = new Button();
            _closeBtn.Text = "略過";
            _closeBtn.FlatStyle = FlatStyle.Flat;
            _closeBtn.BackColor = t.Chip;
            _closeBtn.ForeColor = t.Text;
            _closeBtn.FlatAppearance.BorderColor = t.ChipBorder;
            _closeBtn.Location = new Point(360, 386);
            _closeBtn.Size = new Size(100, 34);
            _closeBtn.Click += delegate(object s, EventArgs e) { Close(); };
            Controls.Add(_closeBtn);

            // The dictionary may still be downloading on first run.
            _refresh = new Timer();
            _refresh.Interval = 1000;
            _refresh.Tick += delegate(object s, EventArgs e) { ShowStep(); };
            _refresh.Start();

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);

            ShowStep();
            Shown += delegate(object s, EventArgs e) { _box.Focus(); };
        }

        private void HandleTextChanged(object sender, EventArgs e)
        {
            if (_step < Targets.Length && _box.Text.Contains(Targets[_step]))
            {
                _step++;
                // Clearing inside TextChanged is deferred so the input finishes first.
                BeginInvoke(new Action(delegate
                {
                    _box.Clear();
                    ShowStep();
                }));
            }
        }

        private void ShowStep()
        {
            if (_step >= Targets.Length)
            {
                _target.Text = "完成！";
                _hint.Text = "而家可以喺任何程式打字。想再睇：右鍵系統列圖示 →「使用教學」。";
                _closeBtn.Text = "開始用";
                return;
            }
            string ch = Targets[_step];
            _target.Text = string.Format("({0}/{1})  打：{2}", _step + 1, Targets.Length, ch);
            _hint.Text = Describe(_dict, ch);
        }

        public static string Describe(DictManager dict, string ch)
        {
            List<DictEntry> codes = dict.EntriesFor(ch);
            if (codes.Count == 0)
            {
                return "字典下載緊，等一陣…";
            }
            string code = codes[0].Code;
            int enough = code.Length;
            for (int n = 1; n < code.Length; n++)
            {
                List<DictEntry> page = dict.LookupAndRank(code.Substring(0, n), InputEngine.PageSize);
                if (page.Exists(delegate(DictEntry e) { return e.Char == ch; }))
                {
                    enough = n;
                    break;
                }
            }
            string text = "筆順：" + InputEngine.FormatStrokeIcons(code) + "\r\n撳 " + Keys(code.Substring(0, enough));
            return enough < code.Length
                ? text + " 就已經見到「" + ch + "」，唔使打晒。"
                : text + " 之後揀「" + ch + "」。";
        }

        private static string Keys(string code)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char d in code)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append("UIOJK"[d - '1']);
            }
            return sb.ToString();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _refresh.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
