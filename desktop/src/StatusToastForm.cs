using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public enum ToastKind
    {
        Active,   // something is on or has worked: your highlight colour
        Neutral,  // EN, paused, off
        Error
    }

    public class StatusToastForm : Form
    {
        private readonly Timer _hideTimer;
        private Font _font;
        private float _fontScale = -1.0f;
        private string _message = string.Empty;
        private ToastKind _kind = ToastKind.Active;
        private readonly DictManager _dict;

        public StatusToastForm(DictManager dict)
        {
            _dict = dict;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            EnsureFontForScale(1.0f);

            _hideTimer = new Timer();
            _hideTimer.Interval = 950;
            _hideTimer.Tick += delegate(object sender, EventArgs e)
            {
                _hideTimer.Stop();
                Hide();
            };

            IntPtr h = Handle;
            if (h == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to create StatusToastForm handle.");
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE
                    | NativeMethods.WS_EX_TOPMOST
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        private void EnsureFontForScale(float scale)
        {
            if (Math.Abs(scale - _fontScale) < 0.01f && _font != null)
            {
                return;
            }
            if (_font != null)
            {
                _font.Dispose();
            }
            _font = new Font("Microsoft JhengHei UI", 14.0f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            _fontScale = scale;
        }

        public void ShowToast(string message, ToastKind kind, int durationMs)
        {
            _message = message ?? string.Empty;
            _kind = kind;

            IntPtr fg = NativeMethods.GetForegroundWindow();
            float scale = fg != IntPtr.Zero
                ? NativeMethods.GetMonitorDpiScaleForWindow(fg)
                : NativeMethods.GetMonitorDpiScaleForWindow(Handle);
            scale *= CandidateRenderer.SizeFactor(_dict.Settings.UiSize);
            EnsureFontForScale(scale);

            Size textSz = TextRenderer.MeasureText(_message, _font);
            int w = Math.Max((int)Math.Round(68 * scale), textSz.Width + (int)Math.Round(20 * scale));
            int h = Math.Max((int)Math.Round(24 * scale), textSz.Height + (int)Math.Round(12 * scale));
            Size = new Size(w, h);

            using (GraphicsPath regionPath = CreateRoundedRect(new Rectangle(0, 0, w, h), h / 2))
            {
                Region = new Region(regionPath);
            }

            Rectangle area = (fg != IntPtr.Zero ? Screen.FromHandle(fg) : Screen.PrimaryScreen).WorkingArea;
            int margin = (int)Math.Round(14 * scale);
            Location = new Point(area.Right - w - margin, area.Bottom - h - margin);

            _hideTimer.Stop();
            _hideTimer.Interval = durationMs > 0 ? durationMs : 950;
            _hideTimer.Start();

            NativeMethods.ShowTopmostNoActivate(Handle);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            DrawToast(e.Graphics, Size, _message, _kind, Theme.Chrome(_dict.Settings), _font);
        }

        // No Windows API calls, so it can also be drawn to an image for previews.
        public static void DrawToast(Graphics g, Size size, string message, ToastKind kind, Theme t, Font font)
        {
            Color bg = kind == ToastKind.Active ? t.Accent : (kind == ToastKind.Error ? Theme.Light.Accent : t.Header);
            Color fg = kind == ToastKind.Active ? t.OnAccent : (kind == ToastKind.Error ? Color.White : t.Text);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(bg);

            using (GraphicsPath borderPath = CreateRoundedRect(new Rectangle(1, 1, size.Width - 3, size.Height - 3), Math.Max(2, size.Height / 2 - 1)))
            using (Pen borderPen = new Pen(t.Border, 1.5f))
            {
                g.DrawPath(borderPen, borderPath);
            }

            TextRenderer.DrawText(g, message, font, new Rectangle(0, 0, size.Width, size.Height),
                fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hideTimer.Dispose();
                if (_font != null)
                {
                    _font.Dispose();
                    _font = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
