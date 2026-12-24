using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class StatusToastForm : Form
    {
        private readonly Timer _hideTimer;
        private Font _font;
        private float _fontScale = -1.0f;
        private string _message = string.Empty;
        private Color _bgColor = Color.FromArgb(158, 14, 14);

        public StatusToastForm()
        {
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

        public void ShowToast(string message, Color bgColor, int durationMs)
        {
            _message = message ?? string.Empty;
            _bgColor = bgColor;

            IntPtr fg = NativeMethods.GetForegroundWindow();
            float scale = fg != IntPtr.Zero
                ? NativeMethods.GetMonitorDpiScaleForWindow(fg)
                : NativeMethods.GetMonitorDpiScaleForWindow(Handle);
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
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(_bgColor);

            using (GraphicsPath borderPath = CreateRoundedRect(new Rectangle(1, 1, Width - 3, Height - 3), Math.Max(2, Height / 2 - 1)))
            using (Pen borderPen = new Pen(Color.FromArgb(158, 14, 14), 1.5f))
            {
                g.DrawPath(borderPen, borderPath);
            }

            TextRenderer.DrawText(g, _message, _font, new Rectangle(0, 0, Width, Height),
                Color.FromArgb(232, 228, 216), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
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
