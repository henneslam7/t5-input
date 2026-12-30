// The installer's window: welcome, progress, then how to start typing.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace T5Setup
{
    public class SetupForm : Form
    {
        // The app's light palette.
        private static readonly Color Surface = Color.FromArgb(252, 251, 248);
        private static readonly Color Ink = Color.FromArgb(26, 26, 28);
        private static readonly Color Muted = Color.FromArgb(92, 89, 84);
        private static readonly Color Red = Color.FromArgb(168, 28, 28);
        private static readonly Color Chip = Color.FromArgb(243, 241, 236);
        private static readonly Color ChipBorder = Color.FromArgb(204, 200, 191);

        private const int PageWidth = 520;
        private const int PageHeight = 500;
        private const int HeaderHeight = 92;
        private const int Pad = 28;

        private readonly float _scale;
        private readonly Panel _body = new Panel();
        private ProgressBar _bar;
        private Label _step;
        private bool _busy;

        public SetupForm(bool uninstall)
        {
            using (Graphics g = CreateGraphics())
            {
                _scale = g.DpiX / 96f;
            }
            AutoScaleMode = AutoScaleMode.None;
            Text = "T5 筆畫輸入法 安裝程式";
            Font = MakeFont(14, FontStyle.Regular);
            BackColor = Surface;
            ForeColor = Ink;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(PageWidth), S(PageHeight));
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch (Exception)
            {
                // The default icon will do.
            }

            _body.SetBounds(0, S(HeaderHeight), S(PageWidth), S(PageHeight - HeaderHeight));
            Controls.Add(_body);

            if (uninstall) ShowRemove();
            else ShowWelcome();
        }

        private int S(int dip)
        {
            return (int)Math.Round(dip * _scale);
        }

        private Font MakeFont(int dip, FontStyle style)
        {
            return new Font("Microsoft JhengHei UI", dip * _scale, style, GraphicsUnit.Pixel);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush red = new SolidBrush(Red))
            {
                g.FillRectangle(red, 0, 0, ClientSize.Width, S(HeaderHeight));
            }
            Rectangle badge = new Rectangle(S(Pad), S(20), S(52), S(52));
            using (GraphicsPath path = Rounded(badge, S(12)))
            using (Brush light = new SolidBrush(Surface))
            {
                g.FillPath(light, path);
            }
            TextRenderer.DrawText(g, "中", MakeFont(30, FontStyle.Bold), badge, Red,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "T5 筆畫輸入法", MakeFont(22, FontStyle.Bold), new Point(S(Pad + 66), S(20)), Color.White);
            TextRenderer.DrawText(g, "家用版 " + Application.ProductVersion, MakeFont(13, FontStyle.Regular),
                new Point(S(Pad + 68), S(52)), Color.FromArgb(246, 220, 220));
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ---------- Pages ----------

        private void ShowWelcome()
        {
            bool installed = Installer.IsInstalled;
            Clear();
            int y = Heading(installed ? "T5 已經安裝" : "歡迎安裝");
            y = Paragraph("用五種筆畫或粵拼打繁體中文，安裝後在其他程式都可以使用。", y, Ink, 14);
            y = Paragraph((installed ? "更新" : "安裝") + "程式會：", y + 4, Ink, 14);
            y = Paragraph("•  複製程式到 " + Installer.Target + "\n"
                + "•  向 Windows 註冊 T5 輸入法\n"
                + "•  登入 Windows 時自動啟動 T5\n"
                + "•  在「開始」功能表加入捷徑\n"
                + "•  將 T5 加到你的輸入法清單\n"
                + "•  令圖示固定顯示在工作列（Windows 11）", y - 4, Ink, 14);
            Paragraph("隨時可在 Windows「設定」→「應用程式」移除。\n這是早期版本。遊戲的反作弊系統可能不接受第三方程式。", y + 4, Muted, 12);

            Button go = AddButton(installed ? "更新" : "安裝", 0, true, delegate { Run(false); });
            if (installed) AddButton("移除", 1, false, delegate { ShowRemove(); });
            else CancelButton = AddButton("取消", 1, false, delegate { Close(); });
            AcceptButton = go;
            ActiveControl = go;
        }

        private void ShowRemove()
        {
            Clear();
            int y = Heading("移除 T5");
            Paragraph("會移除 T5 輸入法及其捷徑。\n\n你的自訂字及學習記錄會保留，日後重新安裝仍可使用。", y, Ink, 14);
            AddButton("移除", 0, true, delegate { Run(true); });
            Button keep = AddButton("取消", 1, false, delegate { Close(); });
            AcceptButton = keep;
            CancelButton = keep;
            ActiveControl = keep;
        }

        private void ShowProgress(bool uninstall)
        {
            Clear();
            int y = Heading(uninstall ? "正在移除…" : "正在安裝…");
            _step = new Label();
            _step.ForeColor = Muted;
            _step.SetBounds(S(Pad), y, S(PageWidth - Pad * 2), S(26));
            _body.Controls.Add(_step);
            _bar = new ProgressBar();
            _bar.SetBounds(S(Pad), y + S(34), S(PageWidth - Pad * 2), S(14));
            _body.Controls.Add(_bar);
        }

        public void ShowDone(string note)
        {
            Clear();
            int y = Heading("安裝完成 ✓");
            y = Step("1", "按 Win + Space", "揀「T5 筆畫輸入法」。清單沒有的話，請登出後再登入。", y);
            y = Step("2", "開始打字", "U I O J K L = 一 丨 丿 丶 乙 ＊\nShift 切換中英　Alt + Shift + J 粵拼", y);
            y = Step("3", "更改設定", "在右下角紅色「中」圖示按右鍵。", y);
            if (note != null)
            {
                Paragraph(note, y, Red, 12);
            }

            CheckBox start = new CheckBox();
            start.Text = "立即啟動 T5";
            start.Checked = true;
            start.AutoSize = true;
            start.Location = new Point(S(Pad), S(PageHeight - HeaderHeight - 70));
            _body.Controls.Add(start);

            CheckBox tutorial = new CheckBox();
            tutorial.Text = "顯示使用教學";
            tutorial.Checked = true;
            tutorial.AutoSize = true;
            tutorial.Location = new Point(S(Pad), S(PageHeight - HeaderHeight - 42));
            _body.Controls.Add(tutorial);

            Button done = AddButton("完成", 0, true, delegate
            {
                Installer.ChooseTutorial(tutorial.Checked);
                if (start.Checked)
                {
                    // Through Explorer, so that T5 does not run as administrator.
                    Process.Start("explorer.exe", "\"" + Installer.AppPath + "\"");
                }
                Close();
            });
            AcceptButton = done;
            ActiveControl = done;
        }

        private void ShowMessage(string heading, string text)
        {
            Clear();
            int y = Heading(heading);
            Paragraph(text, y, Ink, 14);
            Button close = AddButton("關閉", 0, true, delegate { Close(); });
            AcceptButton = close;
            CancelButton = close;
            ActiveControl = close;
        }

        // ---------- Parts ----------

        private void Clear()
        {
            AcceptButton = null;
            CancelButton = null;
            List<Control> old = new List<Control>();
            foreach (Control c in _body.Controls) old.Add(c);
            _body.Controls.Clear();
            // Later, as this may run from one of these buttons.
            if (IsHandleCreated) BeginInvoke((MethodInvoker)delegate { foreach (Control c in old) c.Dispose(); });
        }

        private int Heading(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = MakeFont(20, FontStyle.Bold);
            label.SetBounds(S(Pad), S(18), S(PageWidth - Pad * 2), S(34));
            _body.Controls.Add(label);
            return S(60);
        }

        // Adds wrapped text at `y` and returns where the next part goes.
        private int Paragraph(string text, int y, Color colour, int size)
        {
            Label label = new Label();
            label.Text = text;
            label.ForeColor = colour;
            label.Font = MakeFont(size, FontStyle.Regular);
            label.UseMnemonic = false;
            label.AutoSize = true;
            label.MaximumSize = new Size(S(PageWidth - Pad * 2), 0);
            label.Location = new Point(S(Pad), y);
            _body.Controls.Add(label);
            return y + label.PreferredHeight + S(8);
        }

        private int Step(string number, string title, string text, int y)
        {
            Label badge = new Label();
            badge.Text = number;
            badge.Font = MakeFont(15, FontStyle.Bold);
            badge.TextAlign = ContentAlignment.MiddleCenter;
            badge.BackColor = Red;
            badge.ForeColor = Color.White;
            badge.SetBounds(S(Pad), y + S(2), S(28), S(28));
            _body.Controls.Add(badge);

            Label head = new Label();
            head.Text = title;
            head.Font = MakeFont(16, FontStyle.Bold);
            head.SetBounds(S(Pad + 42), y, S(PageWidth - Pad * 2 - 42), S(28));
            _body.Controls.Add(head);

            Label body = new Label();
            body.Text = text;
            body.ForeColor = Muted;
            body.UseMnemonic = false;
            body.AutoSize = true;
            body.MaximumSize = new Size(S(PageWidth - Pad * 2 - 42), 0);
            body.Location = new Point(S(Pad + 42), y + S(30));
            _body.Controls.Add(body);
            return y + S(30) + body.PreferredHeight + S(20);
        }

        // Buttons sit bottom right; place 0 is the rightmost.
        private Button AddButton(string text, int place, bool primary, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = primary ? Red : Chip;
            b.ForeColor = primary ? Color.White : Ink;
            b.FlatAppearance.BorderColor = primary ? Red : ChipBorder;
            b.SetBounds(S(PageWidth - Pad - 120 - place * 132), S(PageHeight - HeaderHeight - 66), S(120), S(40));
            b.Click += click;
            _body.Controls.Add(b);
            return b;
        }

        // ---------- Work ----------

        private void Run(bool uninstall)
        {
            ShowProgress(uninstall);
            _busy = true;
            Thread worker = new Thread(delegate()
            {
                string note = null;
                Exception failure = null;
                try
                {
                    Action<int, string> report = delegate(int percent, string text)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _bar.Value = percent;
                            _step.Text = text;
                        });
                    };
                    if (uninstall) Installer.Uninstall(report);
                    else note = Installer.Install(report);
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
                BeginInvoke((MethodInvoker)delegate
                {
                    _busy = false;
                    if (failure != null) ShowMessage(uninstall ? "未能完成移除" : "未能完成安裝", failure.Message);
                    else if (uninstall) ShowMessage("已移除", "T5 已經移除。有部分檔案可能要重新開機後才會刪除。");
                    else ShowDone(note);
                });
            });
            worker.SetApartmentState(ApartmentState.STA);
            worker.IsBackground = true;
            worker.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }

    internal static class Program
    {
        // T5Input-Home-Setup.exe [/uninstall] [/quiet]
        [STAThread]
        private static int Main(string[] args)
        {
            bool uninstall = false, quiet = false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "/uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                if (string.Equals(arg, "/quiet", StringComparison.OrdinalIgnoreCase)) quiet = true;
            }

            if (quiet)
            {
                string log = Path.Combine(Path.GetTempPath(), "T5Setup.log");
                try
                {
                    Action<int, string> report = delegate { };
                    string note = null;
                    if (uninstall) Installer.Uninstall(report);
                    else note = Installer.Install(report);
                    File.WriteAllText(log, note ?? "OK", Encoding.UTF8);
                    return note == null ? 0 : 2;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(log, ex.ToString(), Encoding.UTF8);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!Environment.Is64BitOperatingSystem)
            {
                MessageBox.Show("T5 家用版需要 64 位元的 Windows 10 或 11。", "T5 筆畫輸入法");
                return 1;
            }
            Application.Run(new SetupForm(uninstall));
            return 0;
        }
    }
}
