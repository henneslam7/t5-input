using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    // The tray menu, drawn in the same colours as the rest of the program.
    public class ChromeMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly Func<Theme> _theme;

        public ChromeMenuRenderer(Func<Theme> theme)
        {
            _theme = theme;
            RoundedEdges = false;
        }

        private static void Fill(Graphics g, Color color, Rectangle r)
        {
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillRectangle(b, r);
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            Fill(e.Graphics, _theme().Surface, e.AffectedBounds);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            Fill(e.Graphics, _theme().Surface, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen p = new Pen(_theme().Border))
            {
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Theme t = _theme();
            bool hot = e.Item.Selected && e.Item.Enabled;
            Fill(e.Graphics, hot ? t.Accent : t.Surface, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Theme t = _theme();
            e.TextColor = !e.Item.Enabled ? t.Muted : (e.Item.Selected ? t.OnAccent : t.Text);
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Theme t = _theme();
            Color color = e.Item.Selected && e.Item.Enabled ? t.OnAccent : t.Mark;
            Rectangle r = e.ImageRectangle;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(color, Math.Max(2f, r.Height / 8f)))
            {
                e.Graphics.DrawLines(p, new Point[]
                {
                    new Point(r.Left + r.Width / 5, r.Top + r.Height / 2),
                    new Point(r.Left + r.Width * 2 / 5, r.Top + r.Height * 7 / 10),
                    new Point(r.Left + r.Width * 4 / 5, r.Top + r.Height * 3 / 10)
                });
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (Pen p = new Pen(_theme().Divider))
            {
                int y = e.Item.Height / 2;
                e.Graphics.DrawLine(p, 8, y, e.Item.Width - 8, y);
            }
        }
    }

    public static class TrayArt
    {
        // chinese: filled with your highlight colour; EN and paused are grey.
        public static Bitmap DrawIcon(bool enabled, bool chinese, Theme theme)
        {
            const int size = 32;
            Color dark = Color.FromArgb(36, 36, 39);
            bool filled = enabled && chinese;
            string glyph = !enabled ? "暫" : (chinese ? "中" : "EN");
            Color bg = filled ? theme.Accent : dark;
            Color fg = !enabled ? Color.FromArgb(140, 138, 132) : (filled ? theme.OnAccent : Color.FromArgb(240, 238, 232));
            Color border = !enabled ? Color.FromArgb(90, 88, 84) : (filled ? theme.Accent : Color.FromArgb(170, 167, 160));
            // A very dark highlight would vanish into a dark taskbar.
            if (filled && Theme.Contrast(theme.Accent, dark) < 2.0)
            {
                border = Color.FromArgb(240, 238, 232);
            }

            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (GraphicsPath path = Rounded(new Rectangle(1, 1, size - 3, size - 3), 7))
                using (SolidBrush b = new SolidBrush(bg))
                using (Pen p = new Pen(border, 2f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }

                using (Font f = new Font("Microsoft JhengHei UI", glyph.Length == 1 ? 18f : 14f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (SolidBrush tb = new SolidBrush(fg))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    g.DrawString(glyph, f, tb, new RectangleF(-2, 1, size + 4, size), sf);
                }
            }
            return bmp;
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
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
    }

    // Replaces the standard Windows message box.
    public class ThemedDialog : Form
    {
        public ThemedDialog(AppSettings settings, string message, string yesText, string noText)
        {
            Theme t = Theme.Chrome(settings);
            SuspendLayout();

            Text = "T5 筆畫輸入法";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = t.Surface;
            ForeColor = t.Text;
            Font = new Font("Microsoft JhengHei UI", 10f);

            // Measured at the real DPI, then stored in 96-DPI units like the rest.
            float scale;
            Size measured;
            using (Graphics g = CreateGraphics())
            {
                scale = g.DpiX / 96f;
                measured = TextRenderer.MeasureText(g, message, Font, new Size((int)(324 * scale), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
            int textH = Math.Max(24, (int)Math.Ceiling(measured.Height / scale) + 6);
            ClientSize = new Size(360, textH + 90);

            Panel stripe = new Panel();
            stripe.BackColor = t.Mark;
            stripe.Location = new Point(0, 0);
            stripe.Size = new Size(360, 3);
            Controls.Add(stripe);

            Label label = new Label();
            label.Text = message;
            label.UseMnemonic = false;
            label.Location = new Point(18, 22);
            label.Size = new Size(324, textH);
            Controls.Add(label);

            int y = textH + 40;
            bool question = noText != null;
            Button yes = MakeButton(yesText, question ? 140 : 246, y, t, !question);
            yes.DialogResult = DialogResult.Yes;
            Button safe = yes;
            if (question)
            {
                // The answer that changes nothing is the default.
                Button no = MakeButton(noText, 246, y, t, true);
                no.DialogResult = DialogResult.No;
                safe = no;
            }
            AcceptButton = safe;
            CancelButton = safe;
            ActiveControl = safe;

            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
        }

        private Button MakeButton(string text, int x, int y, Theme t, bool primary)
        {
            Button b = new Button();
            b.Text = text;
            b.UseMnemonic = false;
            b.FlatStyle = FlatStyle.Flat;
            b.Location = new Point(x, y);
            b.Size = new Size(96, 32);
            b.BackColor = primary ? t.Accent : t.Chip;
            b.ForeColor = primary ? t.OnAccent : t.Text;
            b.FlatAppearance.BorderColor = primary ? t.Accent : t.ChipBorder;
            b.FlatAppearance.MouseOverBackColor = primary ? t.Accent : t.Hover;
            Controls.Add(b);
            return b;
        }

        public static void Tell(IWin32Window owner, AppSettings settings, string message)
        {
            Run(owner, settings, message, "確定", null);
        }

        public static bool Confirm(IWin32Window owner, AppSettings settings, string message, string yesText, string noText)
        {
            return Run(owner, settings, message, yesText, noText) == DialogResult.Yes;
        }

        private static DialogResult Run(IWin32Window owner, AppSettings settings, string message, string yesText, string noText)
        {
            using (ThemedDialog d = new ThemedDialog(settings, message, yesText, noText))
            {
                d.StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                d.ShowInTaskbar = owner == null;
                return d.ShowDialog(owner);
            }
        }
    }
}
