using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class HitItem
    {
        public Rectangle Bounds;
        public int Index;
        public bool IsRelated;
        public int NumWidth;
    }

    // Layout and drawing of the candidate window. No Windows API calls, so it can
    // also be rendered to an image for previews.
    public class CandidateRenderer : IDisposable
    {
        private const string StrokeHint = " · 小格=下一筆 · Space選字 · Esc取消";
        private const string PlainHint = " · Space選字 · PgUp/Dn翻頁 · Esc取消";
        private const string PickerHint = "1-9/Space選取 · PgUp/Dn翻頁 · Tab/`切換Emoji · Esc取消";

        private readonly InputEngine _engine;
        private readonly DictManager _dict;

        public readonly List<HitItem> Hits = new List<HitItem>();
        public Rectangle HeaderBounds = Rectangle.Empty;
        public Rectangle TabPunctBounds = Rectangle.Empty;
        public Rectangle TabEmojiBounds = Rectangle.Empty;

        private float _scale = 1.0f;
        private float _fontScale = -1.0f;
        private int _relatedLabelWidth;
        private int _escWidth;

        private Font _strokeFont;
        private Font _codeFont;
        private Font _charFont;
        private Font _emojiFont;
        private Font _jyutFont;
        private Font _numFont;
        private Font _footerFont;
        private Font _relatedFont;
        private Font _relatedLabelFont;
        private Font _relatedNumFont;
        private Font _relatedEscFont;
        private Font _labelFont;
        private Font _nextFont;

        public CandidateRenderer(InputEngine engine, DictManager dict)
        {
            _engine = engine;
            _dict = dict;
        }

        public static float SizeFactor(int uiSize)
        {
            if (uiSize == 0) return 0.85f;
            if (uiSize == 2) return 1.25f;
            return 1.0f;
        }

        private int S(int dip)
        {
            return Math.Max(1, (int)Math.Round(dip * _scale));
        }

        private bool Composing
        {
            get { return !string.IsNullOrEmpty(_engine.InputBuffer) || _engine.IsPickerOpen; }
        }

        private bool ShowNext
        {
            get { return _dict.Settings.ShowNextStroke && !_engine.IsPickerOpen && !_dict.Settings.Jyutping; }
        }

        // Works out the window size and clickable areas for the current state.
        public Size Layout(Graphics g, float dpiScale)
        {
            _scale = dpiScale * SizeFactor(_dict.Settings.UiSize);
            EnsureFonts();
            Hits.Clear();
            TabPunctBounds = Rectangle.Empty;
            TabEmojiBounds = Rectangle.Empty;
            return Composing ? LayoutComposing(g) : LayoutRelated(g);
        }

        private Size Measure(Graphics g, string text, Font font)
        {
            return TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private string FooterText
        {
            get
            {
                if (_engine.IsPickerOpen) return PickerHint;
                if (_dict.Settings.Jyutping) return "粵拼（不用聲調） · Space選字 · PgUp/Dn翻頁 · Esc取消";
                return InputEngine.KeyHint(_dict.Settings.SwapKeyRows) + (ShowNext ? StrokeHint : PlainHint);
            }
        }

        private Size LayoutComposing(Graphics g)
        {
            bool showFooter = _dict.Settings.ShowKeyGuide;
            List<DictEntry> cands = _engine.Candidates;
            int pageOffset = _engine.PageOffset;
            int pageCount = Math.Min(InputEngine.PageSize, Math.Max(0, cands.Count - pageOffset));

            int headerH = S(23);
            int footerH = S(17);
            int cardW = S(41);
            int cardH = S(ShowNext ? 58 : 45);
            int gap = S(3);
            int pad = S(5);

            int minW = S(260);
            if (showFooter)
            {
                minW = Math.Max(minW, Measure(g, FooterText, _footerFont).Width + S(14));
            }

            // Words and their 粵拼 need wider cards than one character does.
            int[] widths = new int[pageCount];
            for (int i = 0; i < pageCount; i++)
            {
                DictEntry entry = cands[pageOffset + i];
                widths[i] = cardW;
                if (!_engine.IsPickerOpen && _dict.Settings.Jyutping)
                {
                    int text = Math.Max(Measure(g, entry.Char, _charFont).Width, Measure(g, entry.Jyutping, _jyutFont).Width);
                    widths[i] = Math.Max(cardW, text + S(6));
                }
            }

            // Long words wrap onto a second row so the window stays on screen.
            int maxRow = S(560);
            int x = pad;
            int top = headerH + pad;
            int contentW = pageCount > 0 ? 0 : minW - pad * 2;
            for (int i = 0; i < pageCount; i++)
            {
                if (x > pad && x + widths[i] > pad + maxRow)
                {
                    x = pad;
                    top += cardH + gap;
                }
                HitItem item = new HitItem();
                item.Bounds = new Rectangle(x, top, widths[i], cardH);
                item.Index = pageOffset + i;
                Hits.Add(item);
                contentW = Math.Max(contentW, x + widths[i] - pad);
                x += widths[i] + gap;
            }

            int totalW = Math.Max(minW, contentW + pad * 2);
            int totalH = top + cardH + pad + (showFooter ? footerH : 0);
            HeaderBounds = new Rectangle(0, 0, totalW, headerH);

            if (_engine.IsPickerOpen)
            {
                int tabH = headerH - S(4);
                TabPunctBounds = new Rectangle(S(6), S(2), Measure(g, "標點", _labelFont).Width + S(12), tabH);
                TabEmojiBounds = new Rectangle(TabPunctBounds.Right + S(4), S(2), Measure(g, "Emoji", _labelFont).Width + S(12), tabH);
            }
            return new Size(totalW, totalH);
        }

        private Size LayoutRelated(Graphics g)
        {
            List<AssocEntry> words = _engine.RelatedWords;
            bool numbers = _dict.Settings.RelatedNumberKeys;
            int pad = S(7);
            int rowH = S(32);
            int gap = S(4);

            _relatedLabelWidth = Measure(g, "關聯", _relatedLabelFont).Width + S(6);
            int x = pad + _relatedLabelWidth;
            for (int i = 0; i < words.Count; i++)
            {
                int numW = numbers ? Measure(g, (i + 1).ToString(), _relatedNumFont).Width + S(3) : 0;
                int textW = Measure(g, words[i].Rest, _relatedFont).Width;
                HitItem item = new HitItem();
                item.Bounds = new Rectangle(x, pad, Math.Max(S(38), S(7) + numW + textW + S(8)), rowH);
                item.Index = i;
                item.IsRelated = true;
                item.NumWidth = numW;
                Hits.Add(item);
                x += item.Bounds.Width + gap;
            }

            _escWidth = Measure(g, "Esc", _relatedEscFont).Width + S(4);
            Size size = new Size(x + _escWidth + S(7), rowH + pad * 2);
            HeaderBounds = new Rectangle(0, 0, size.Width, size.Height);
            return size;
        }

        public void Paint(Graphics g, Size size, int hoverIndex, bool hoverIsRelated)
        {
            Theme t = Theme.Resolve(_dict.Settings);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(t.Surface);

            if (Composing)
            {
                PaintComposing(g, t, size, hoverIsRelated ? -1 : hoverIndex);
            }
            else if (_engine.RelatedWords.Count > 0)
            {
                PaintRelated(g, t, size, hoverIsRelated ? hoverIndex : -1);
            }

            using (Pen border = new Pen(t.Border, 1f))
            {
                g.DrawRectangle(border, 0, 0, size.Width - 1, size.Height - 1);
            }
        }

        private static void Text(Graphics g, string text, Font font, Rectangle r, Color color, TextFormatFlags align)
        {
            TextRenderer.DrawText(g, text, font, r, color,
                align | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        private void PaintComposing(Graphics g, Theme t, Size size, int hover)
        {
            int headerH = S(23);
            using (SolidBrush b = new SolidBrush(t.Header))
            {
                g.FillRectangle(b, 0, 0, size.Width, headerH);
            }
            using (Pen p = new Pen(t.Divider, 1f))
            {
                g.DrawLine(p, 0, headerH, size.Width, headerH);
            }

            List<DictEntry> cands = _engine.Candidates;
            bool picker = _engine.IsPickerOpen;
            string info = picker || _dict.Settings.Jyutping ? string.Empty : _engine.InputBuffer;
            if (cands.Count > 0)
            {
                string range = string.Format("{0}-{1}/{2}", _engine.PageOffset + 1,
                    Math.Min(cands.Count, _engine.PageOffset + InputEngine.PageSize), cands.Count);
                info = picker || _dict.Settings.Jyutping ? range : info + "   " + range;
            }
            Text(g, info, _codeFont, new Rectangle(size.Width / 2, 0, size.Width / 2 - S(7), headerH), t.Muted, TextFormatFlags.Right);

            if (picker)
            {
                PaintTab(g, t, TabPunctBounds, "標點", !_engine.IsEmojiMode);
                PaintTab(g, t, TabEmojiBounds, "Emoji", _engine.IsEmojiMode);
            }
            else
            {
                Text(g, _dict.Settings.Jyutping ? _engine.InputBuffer : InputEngine.FormatStrokeIcons(_engine.InputBuffer), _strokeFont,
                    new Rectangle(S(7), 0, size.Width * 2 / 3, headerH), t.Text, TextFormatFlags.Left);
            }

            if (cands.Count == 0)
            {
                string empty = _dict.DictEntryCount == 0 || (_dict.Settings.Jyutping && _dict.JyutpingCount == 0)
                    ? "尚未載入字典 — 請到系統列設定下載" : "沒有相符的字，按 Backspace 修改";
                Text(g, empty, _labelFont, new Rectangle(S(6), headerH, size.Width - S(12), S(54)), t.Muted, TextFormatFlags.HorizontalCenter);
            }
            else
            {
                for (int i = 0; i < Hits.Count; i++)
                {
                    PaintCard(g, t, Hits[i], i, cands[Hits[i].Index], hover);
                }
            }

            if (_dict.Settings.ShowKeyGuide)
            {
                int footerH = S(17);
                int y = size.Height - footerH;
                using (SolidBrush b = new SolidBrush(t.Header))
                {
                    g.FillRectangle(b, 0, y, size.Width, footerH);
                }
                Text(g, FooterText, _footerFont, new Rectangle(S(5), y, size.Width - S(10), footerH), t.Muted, TextFormatFlags.HorizontalCenter);
            }
        }

        private void PaintCard(Graphics g, Theme t, HitItem hit, int slot, DictEntry entry, int hover)
        {
            Rectangle r = hit.Bounds;
            bool selected = hit.Index == _engine.SelectionIndex;
            if (selected || hover == hit.Index)
            {
                using (GraphicsPath path = RoundedRect(r, S(4)))
                using (SolidBrush b = new SolidBrush(selected ? t.Accent : t.Hover))
                {
                    g.FillPath(b, path);
                }
                if (selected)
                {
                    OutlineIfFaint(g, t, r);
                }
            }
            Color main = selected ? t.OnAccent : t.Text;
            Color sub = selected ? t.OnAccent : t.Muted;

            Text(g, (slot + 1).ToString(), _numFont, new Rectangle(r.Left + S(3), r.Top + S(1), S(11), S(11)), sub, TextFormatFlags.Left);
            bool plainPicker = !ShowNext && string.IsNullOrEmpty(entry.Jyutping);
            Rectangle charRect = plainPicker
                ? new Rectangle(r.Left, r.Top + S(8), r.Width, r.Height - S(11))
                : new Rectangle(r.Left, r.Top + S(7), r.Width, S(25));
            Text(g, entry.Char, _engine.IsEmojiMode ? _emojiFont : _charFont,
                charRect, main, TextFormatFlags.HorizontalCenter);
            if (!string.IsNullOrEmpty(entry.Jyutping))
            {
                Text(g, entry.Jyutping, _jyutFont, new Rectangle(r.Left, r.Top + S(32), r.Width, S(12)), sub, TextFormatFlags.HorizontalCenter);
            }

            if (!ShowNext)
            {
                return;
            }
            int typed = _engine.InputBuffer.Length;
            Rectangle box = new Rectangle(r.Left + (r.Width - S(16)) / 2, r.Top + S(44), S(16), S(12));
            if (entry.Code.Length > typed)
            {
                using (GraphicsPath path = RoundedRect(box, S(3)))
                using (Pen p = new Pen(selected ? t.OnAccent : t.ChipBorder, 1f))
                {
                    g.DrawPath(p, path);
                }
                Text(g, InputEngine.GetStrokeIcon(entry.Code[typed]), _nextFont, box, main, TextFormatFlags.HorizontalCenter);
            }
            else
            {
                // All strokes of this character have been typed.
                using (SolidBrush b = new SolidBrush(selected ? t.OnAccent : t.Mark))
                {
                    g.FillEllipse(b, r.Left + r.Width / 2 - S(2), r.Top + S(48), S(5), S(5));
                }
            }
        }

        private void OutlineIfFaint(Graphics g, Theme t, Rectangle r)
        {
            if (t.AccentStandsOut)
            {
                return;
            }
            using (GraphicsPath path = RoundedRect(r, S(5)))
            using (Pen p = new Pen(t.Text, S(2)))
            {
                g.DrawPath(p, path);
            }
        }

        private void PaintTab(Graphics g, Theme t, Rectangle r, string label, bool active)
        {
            if (active)
            {
                using (GraphicsPath path = RoundedRect(r, S(4)))
                using (SolidBrush b = new SolidBrush(t.Accent))
                {
                    g.FillPath(b, path);
                }
                OutlineIfFaint(g, t, r);
            }
            Text(g, label, _labelFont, r, active ? t.OnAccent : t.Muted, TextFormatFlags.HorizontalCenter);
        }

        private void PaintRelated(Graphics g, Theme t, Size size, int hover)
        {
            Text(g, "關聯", _relatedLabelFont, new Rectangle(S(7), 0, _relatedLabelWidth, size.Height), t.Muted, TextFormatFlags.Left);
            List<AssocEntry> words = _engine.RelatedWords;
            for (int i = 0; i < Hits.Count; i++)
            {
                HitItem hit = Hits[i];
                Rectangle r = hit.Bounds;
                AssocEntry entry = words[hit.Index];
                using (GraphicsPath path = RoundedRect(r, S(5)))
                {
                    using (SolidBrush b = new SolidBrush(hover == hit.Index ? t.Hover : t.Chip))
                    {
                        g.FillPath(b, path);
                    }
                    using (Pen p = new Pen(t.ChipBorder, 1f))
                    {
                        g.DrawPath(p, path);
                    }
                }
                if (entry.Source == "mine")
                {
                    using (SolidBrush b = new SolidBrush(t.Mark))
                    {
                        g.FillRectangle(b, r.Left + S(5), r.Bottom - S(3), r.Width - S(10), S(2));
                    }
                }
                if (hit.NumWidth > 0)
                {
                    Text(g, (i + 1).ToString(), _relatedNumFont, new Rectangle(r.Left + S(6), r.Top, hit.NumWidth, r.Height), t.Muted, TextFormatFlags.Left);
                }
                int textX = r.Left + S(7) + hit.NumWidth;
                Text(g, entry.Rest, _relatedFont, new Rectangle(textX, r.Top, r.Right - textX - S(3), r.Height),
                    entry.Source == "essay" ? t.Muted : t.Text, TextFormatFlags.Left);
            }
            Text(g, "Esc", _relatedEscFont, new Rectangle(size.Width - _escWidth - S(6), 0, _escWidth, size.Height), t.Muted, TextFormatFlags.Right);
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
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

        private void EnsureFonts()
        {
            if (Math.Abs(_scale - _fontScale) < 0.01f && _strokeFont != null)
            {
                return;
            }
            Dispose();
            _strokeFont = MakeFont("Microsoft JhengHei UI", 16f, FontStyle.Bold);
            _codeFont = MakeFont("Consolas", 11f, FontStyle.Regular);
            _charFont = MakeFont("Microsoft JhengHei UI", 21f, FontStyle.Regular);
            _emojiFont = MakeFont("Segoe UI Emoji", 18.5f, FontStyle.Regular);
            _jyutFont = MakeFont("Segoe UI", 10f, FontStyle.Regular);
            _numFont = MakeFont("Consolas", 9.5f, FontStyle.Bold);
            _footerFont = MakeFont("Microsoft JhengHei UI", 10f, FontStyle.Regular);
            _relatedFont = MakeFont("Microsoft JhengHei UI", 18f, FontStyle.Regular);
            _relatedLabelFont = MakeFont("Microsoft JhengHei UI", 13f, FontStyle.Bold);
            _relatedNumFont = MakeFont("Consolas", 11.5f, FontStyle.Bold);
            _relatedEscFont = MakeFont("Consolas", 13f, FontStyle.Regular);
            _labelFont = MakeFont("Microsoft JhengHei UI", 11f, FontStyle.Bold);
            _nextFont = MakeFont("Microsoft JhengHei UI", 9.5f, FontStyle.Bold);
            _fontScale = _scale;
        }

        private Font MakeFont(string family, float px, FontStyle style)
        {
            return new Font(family, px * _scale, style, GraphicsUnit.Pixel);
        }

        public void Dispose()
        {
            Font[] fonts = new Font[] { _strokeFont, _codeFont, _charFont, _emojiFont, _jyutFont, _numFont, _footerFont, _relatedFont, _relatedLabelFont, _relatedNumFont, _relatedEscFont, _labelFont, _nextFont };
            foreach (Font f in fonts)
            {
                if (f != null) f.Dispose();
            }
            _strokeFont = null;
        }
    }
}
