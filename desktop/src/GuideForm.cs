using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    // Practice window opened on demand from the tray menu. You type into it with the real input method.
    public class GuideForm : Form
    {
        private static readonly string[] Targets = new string[] { "十", "人", "口", "大", "我" };

        private readonly DictManager _dict;
        private readonly float _dpiScale;
        private readonly Font _uiFont;
        private readonly Font _targetFont;
        private readonly Font _boxFont;
        private readonly Label _intro;
        private readonly Label _target;
        private readonly Label _hint;
        private readonly TextBox _box;
        private readonly Button _closeBtn;
        private readonly Timer _refresh;
        private bool _layoutReady = false;
        private int _step = 0;

#if HOME
        private const int ExtraLine = 24; // for the "choose T5 first" line
#else
        private const int ExtraLine = 0;
#endif

        public GuideForm(DictManager dict)
        {
            _dict = dict;
            Theme t = Theme.Resolve(dict.Settings);

            IntPtr fg = NativeMethods.GetForegroundWindow();
            _dpiScale = fg != IntPtr.Zero ? NativeMethods.GetMonitorDpiScaleForWindow(fg) : 1.0f;
            if (_dpiScale < 0.75f) _dpiScale = 1.0f;

            _uiFont = new Font("Microsoft JhengHei UI", 13.5f * _dpiScale, FontStyle.Regular, GraphicsUnit.Pixel);
            _targetFont = new Font("Microsoft JhengHei UI", 32.0f * _dpiScale, FontStyle.Bold, GraphicsUnit.Pixel);
            _boxFont = new Font("Microsoft JhengHei UI", 22.0f * _dpiScale, FontStyle.Regular, GraphicsUnit.Pixel);

            AutoScaleMode = AutoScaleMode.None;
            Text = "T5 筆畫輸入法 — 使用教學";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            BackColor = t.Surface;
            ForeColor = t.Text;
            Font = _uiFont;

            _intro = new Label();
            _intro.Font = _uiFont;
            bool swap = dict.Settings.SwapKeyRows;
            _intro.Text =
#if HOME
                "請先按 Win + Space 選「T5 筆畫輸入法」。\r\n"
#else
                string.Empty
#endif
                + "按書寫筆順輸入，只分五種筆畫：\r\n\r\n"
                + Key('1', swap) + " = 一 橫　　" + Key('2', swap) + " = 丨 直　　" + Key('3', swap) + " = 丿 撇\r\n"
                + Key('4', swap) + " = 丶 點/捺　" + Key('5', swap) + " = 乙 折　　" + Key('6', swap) + " = ＊ 不確定\r\n\r\n"
                + "不必打完：看到要的字，按 Space 或數字鍵。\r\n"
                + "按一下 Shift 切換中英；Alt+Shift+T 暫停；Alt+Shift+J 切換筆畫／粵拼。";
            Controls.Add(_intro);

            _target = new Label();
            _target.Font = _targetFont;
            Controls.Add(_target);

            _hint = new Label();
            _hint.Font = _uiFont;
            _hint.ForeColor = t.Muted;
            Controls.Add(_hint);

            _box = new TextBox();
            _box.Font = _boxFont;
            _box.BackColor = t.Field;
            _box.ForeColor = t.Text;
            _box.BorderStyle = BorderStyle.FixedSingle;
            _box.TextChanged += HandleTextChanged;
            Controls.Add(_box);

            _closeBtn = new Button();
            _closeBtn.Text = "略過";
            _closeBtn.Font = _uiFont;
            _closeBtn.FlatStyle = FlatStyle.Flat;
            _closeBtn.BackColor = t.Chip;
            _closeBtn.ForeColor = t.Text;
            _closeBtn.FlatAppearance.BorderColor = t.ChipBorder;
            _closeBtn.Click += delegate(object s, EventArgs e) { Close(); };
            Controls.Add(_closeBtn);

            _refresh = new Timer();
            _refresh.Interval = 1000;
            _refresh.Tick += delegate(object s, EventArgs e) { ShowStep(); };
            _refresh.Start();

            MinimumSize = new Size(S(420), S(390 + ExtraLine));
            ClientSize = new Size(S(480), S(430 + ExtraLine));
            _layoutReady = true;
            LayoutAll();

            ShowStep();
            Shown += delegate(object s, EventArgs e) { _box.Focus(); };
        }

        private int S(int dip)
        {
            return Math.Max(1, (int)Math.Round(dip * _dpiScale));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_layoutReady && WindowState != FormWindowState.Minimized)
            {
                LayoutAll();
            }
        }

        private void LayoutAll()
        {
            int pad = S(20);
            int innerW = Math.Max(S(260), ClientSize.Width - pad * 2);
            int y = S(16);

            _intro.SetBounds(pad, y, innerW, S(148 + ExtraLine));
            y = _intro.Bottom + S(10);

            _target.SetBounds(pad, y, innerW, S(54));
            y = _target.Bottom + S(6);

            _hint.SetBounds(pad, y, innerW, S(64));
            y = _hint.Bottom + S(8);

            _box.SetBounds(pad, y, innerW, S(42));
            int btnW = S(104);
            int btnH = S(34);
            _closeBtn.SetBounds(pad + innerW - btnW, ClientSize.Height - pad - btnH, btnW, btnH);
        }

        private void HandleTextChanged(object sender, EventArgs e)
        {
            if (_step < Targets.Length && _box.Text.Contains(Targets[_step]))
            {
                _step++;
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
                _hint.Text = "現在可在任何程式打字。如要重看：右鍵按系統列圖示 →「使用教學」。";
                _closeBtn.Text = "開始使用";
                return;
            }
            string ch = Targets[_step];
            _target.Text = string.Format("({0}/{1})  打：{2}", _step + 1, Targets.Length, ch);
            _hint.Text = Describe(_dict, ch);
        }

        public static string Describe(DictManager dict, string ch)
        {
            if (dict.Settings.Jyutping)
            {
                return "此教學用筆畫，請先按 Alt+Shift+J 切換到筆畫。";
            }
            List<DictEntry> codes = dict.EntriesFor(ch);
            if (codes.Count == 0)
            {
                return "正在下載字典，請稍候…";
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
            string text = "筆順：" + InputEngine.FormatStrokeIcons(code) + "\r\n按 " + Keys(code.Substring(0, enough), dict.Settings.SwapKeyRows);
            return enough < code.Length
                ? text + " 便可看到「" + ch + "」，不必打完。"
                : text + " 後選「" + ch + "」。";
        }

        private static string Key(char digit, bool swap)
        {
            return InputEngine.StrokeLetter(digit, swap).ToString();
        }

        private static string Keys(string code, bool swap)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char d in code)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(InputEngine.StrokeLetter(d, swap));
            }
            return sb.ToString();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _refresh.Dispose();
                if (_uiFont != null) _uiFont.Dispose();
                if (_targetFont != null) _targetFont.Dispose();
                if (_boxFont != null) _boxFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
