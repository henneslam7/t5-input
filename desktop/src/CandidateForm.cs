using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class CandidateForm : Form
    {
        private class HitItem
        {
            public Rectangle Bounds;
            public int Index;
            public bool IsRelated;
            public int NumWidth;
        }

        private const string FooterHintText = "U一 I丨 O丿 J丶 K乙 L＊ · Space選字 · PgUp/Dn翻頁 · Esc取消";
        private const string PunctFooterHintText = "1-9/Space選取 · PgUp/Dn翻頁 · Tab/`切Emoji · Esc取消";

        private readonly InputEngine _engine;
        private readonly DictManager _dict;
        private readonly List<HitItem> _hits = new List<HitItem>();
        private float _dpiScale = 1.0f;
        private float _fontScale = -1.0f;
        private int _relatedLabelWidth = 28;
        private int _relatedEscWidth = 20;

        private int HeaderHeight
        {
            get { return S(22); }
        }

        private int FooterHeight
        {
            get { return S(16); }
        }

        private int S(int dip)
        {
            return Math.Max(1, (int)Math.Round(dip * _dpiScale));
        }

        private int _hoverIndex = -1;
        private bool _hoverIsRelated = false;
        private bool _isDragging = false;
        private Point _dragStartScreen;
        private Point _dragStartForm;
        private bool _hasMovedWhileDragging = false;
        private Rectangle _headerBounds = Rectangle.Empty;
        private Rectangle _tabPunctBounds = Rectangle.Empty;
        private Rectangle _tabEmojiBounds = Rectangle.Empty;

        private readonly Color _colPrimary = Color.FromArgb(158, 14, 14);      // #9E0E0E Blood Red
        private readonly Color _colAccent = Color.FromArgb(158, 14, 14);       // #9E0E0E Blood Red
        private readonly Color _colBorder = Color.FromArgb(158, 14, 14);       // #9E0E0E Blood Red
        private readonly Color _colSurface = Color.FromArgb(4, 4, 4);          // #040404 Void Black
        private readonly Color _colHeaderBg = Color.FromArgb(14, 14, 14);      // #0E0E0E Elevated Black
        private readonly Color _colDivider = Color.FromArgb(36, 34, 32);       // #242220 Warm Dark Divider
        private readonly Color _colText = Color.FromArgb(232, 228, 216);       // #E8E4D8 Bone White
        private readonly Color _colMuted = Color.FromArgb(150, 148, 142);      // #96948E Muted Gray
        private readonly Color _colHover = Color.FromArgb(26, 25, 24);         // #1A1918 Dark Hover
        private readonly Color _colGold = Color.FromArgb(196, 30, 30);         // Crimson ★ on Void Black
        private readonly Color _colGoldLight = Color.FromArgb(232, 228, 216);  // #E8E4D8 Bone White ★ on Blood Red
        private readonly Color _colEssayBg = Color.FromArgb(20, 20, 19);       // #141413 Dark Chip
        private readonly Color _colEssayBorder = Color.FromArgb(62, 60, 56);   // #3E3C38 Muted Border
        private readonly Color _colCantoBg = Color.FromArgb(38, 7, 7);         // #260707 Blood-Tinted Chip
        private readonly Color _colCantoBorder = Color.FromArgb(158, 14, 14);  // #9E0E0E Blood Red Border
        private readonly Color _colCantoText = Color.FromArgb(232, 228, 216);  // #E8E4D8 Bone White

        private Font _strokeFont;
        private Font _codeFont;
        private Font _charFont;
        private Font _emojiFont;
        private Font _jyutFont;
        private Font _numFont;
        private Font _footerFont;
        private Font _relatedFont;
        private Font _labelFont;

        public CandidateForm(InputEngine engine, DictManager dict)
        {
            _engine = engine;
            _dict = dict;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = _colSurface;
            Cursor = Cursors.Default;

            // Force handle creation so BeginInvoke works from the start.
            IntPtr h = Handle;
            if (h == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to create CandidateForm handle.");
            }
            _dpiScale = ResolveTargetDpiScale();
            EnsureFontsForScale(_dpiScale);
        }

        private void EnsureFontsForScale(float scale)
        {
            if (Math.Abs(scale - _fontScale) < 0.01f && _strokeFont != null)
            {
                return;
            }
            DisposeFonts();
            _strokeFont = new Font("Microsoft JhengHei UI", 16.5f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            _codeFont = new Font("Consolas", 11.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            _charFont = new Font("Microsoft JhengHei UI", 20.0f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            _emojiFont = new Font("Segoe UI Emoji", 18.0f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            _jyutFont = new Font("Segoe UI", 9.6f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            _numFont = new Font("Consolas", 10.0f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            _footerFont = new Font("Microsoft JhengHei UI", 10.0f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            _relatedFont = new Font("Microsoft JhengHei UI", 14.0f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
            _labelFont = new Font("Microsoft JhengHei UI", 10.7f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            _fontScale = scale;
        }

        private void DisposeFonts()
        {
            if (_strokeFont != null) { _strokeFont.Dispose(); _strokeFont = null; }
            if (_codeFont != null) { _codeFont.Dispose(); _codeFont = null; }
            if (_charFont != null) { _charFont.Dispose(); _charFont = null; }
            if (_emojiFont != null) { _emojiFont.Dispose(); _emojiFont = null; }
            if (_jyutFont != null) { _jyutFont.Dispose(); _jyutFont = null; }
            if (_numFont != null) { _numFont.Dispose(); _numFont = null; }
            if (_footerFont != null) { _footerFont.Dispose(); _footerFont = null; }
            if (_relatedFont != null) { _relatedFont.Dispose(); _relatedFont = null; }
            if (_labelFont != null) { _labelFont.Dispose(); _labelFont = null; }
        }

        private float ResolveTargetDpiScale()
        {
            AppSettings settings = _dict.Settings;
            if (settings.UsePinnedPosition && settings.PinnedX.HasValue && settings.PinnedY.HasValue)
            {
                return NativeMethods.GetMonitorDpiScaleForPoint(settings.PinnedX.Value, settings.PinnedY.Value);
            }
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                return NativeMethods.GetMonitorDpiScaleForWindow(fg);
            }
            return NativeMethods.GetMonitorDpiScaleForWindow(Handle);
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
                    | NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                return;
            }
            base.WndProc(ref m);
        }

        public void SyncWithEngine()
        {
            bool composing = !string.IsNullOrEmpty(_engine.InputBuffer) || _engine.IsPickerOpen;
            bool hasRelated = !composing && _engine.RelatedWords.Count > 0;

            if (!composing && !hasRelated)
            {
                _hits.Clear();
                _hoverIndex = -1;
                if (Visible)
                {
                    Hide();
                }
                return;
            }

            _dpiScale = ResolveTargetDpiScale();
            EnsureFontsForScale(_dpiScale);

            if (composing)
            {
                LayoutComposing();
            }
            else
            {
                LayoutRelated();
            }

            PositionNearActiveCaret();
            if (!Visible)
            {
                NativeMethods.ShowTopmostNoActivate(Handle);
            }
            else
            {
                NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            }
            Invalidate();
        }

        private void LayoutComposing()
        {
            _hits.Clear();
            bool showFooter = _dict.Settings.ShowKeyGuide;
            List<DictEntry> cands = _engine.Candidates;
            int pageOffset = _engine.PageOffset;
            int pageCount = Math.Min(InputEngine.PageSize, Math.Max(0, cands.Count - pageOffset));

            int headerH = HeaderHeight;
            int footerH = FooterHeight;
            int cardW = S(38);
            int cardH = S(43);
            int gap = S(3);
            int padX = S(6);
            int padY = S(5);

            int minW = S(255);
            if (showFooter)
            {
                string hint = _engine.IsPickerOpen ? PunctFooterHintText : FooterHintText;
                using (Graphics g = CreateGraphics())
                {
                    Size footerSz = TextRenderer.MeasureText(g, hint, _footerFont,
                        new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
                    minW = Math.Max(minW, footerSz.Width + S(14));
                }
            }

            int contentW = pageCount > 0 ? (pageCount * cardW + (pageCount - 1) * gap) : minW - padX * 2;
            int totalW = Math.Max(minW, contentW + padX * 2);
            int totalH = headerH + padY + cardH + padY + (showFooter ? footerH : 0);

            Size = new Size(totalW, totalH);
            _headerBounds = new Rectangle(0, 0, totalW, headerH);

            if (pageCount > 0)
            {
                int x = padX;
                int y = headerH + padY;
                for (int i = 0; i < pageCount; i++)
                {
                    HitItem item = new HitItem();
                    item.Bounds = new Rectangle(x, y, cardW, cardH);
                    item.Index = pageOffset + i;
                    item.IsRelated = false;
                    item.NumWidth = 0;
                    _hits.Add(item);
                    x += cardW + gap;
                }
            }
        }

        private void LayoutRelated()
        {
            _hits.Clear();
            List<AssocEntry> words = _engine.RelatedWords;
            int padX = S(7);
            int padY = S(5);
            int rowH = S(23);
            int gap = S(4);
            TextFormatFlags measureFlags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            using (Graphics g = CreateGraphics())
            {
                Size labelSz = TextRenderer.MeasureText(g, "關聯:", _labelFont,
                    new Size(int.MaxValue, int.MaxValue), measureFlags);
                _relatedLabelWidth = labelSz.Width + S(4);

                int x = padX + _relatedLabelWidth;
                for (int i = 0; i < words.Count; i++)
                {
                    string rest = UnicodeHelper.GetAfterFirstCodePoint(words[i].Word);
                    string numStr = (i + 1).ToString();
                    Size numSz = TextRenderer.MeasureText(g, numStr, _numFont,
                        new Size(int.MaxValue, int.MaxValue), measureFlags);
                    Size textSz = TextRenderer.MeasureText(g, rest, _relatedFont,
                        new Size(int.MaxValue, int.MaxValue), measureFlags);
                    int numW = numSz.Width;
                    int chipW = Math.Max(S(34), S(6) + numW + S(3) + textSz.Width + S(7));

                    HitItem item = new HitItem();
                    item.Bounds = new Rectangle(x, padY, chipW, rowH);
                    item.Index = i;
                    item.IsRelated = true;
                    item.NumWidth = numW;
                    _hits.Add(item);
                    x += chipW + gap;
                }

                Size escSz = TextRenderer.MeasureText(g, "Esc", _codeFont,
                    new Size(int.MaxValue, int.MaxValue), measureFlags);
                _relatedEscWidth = escSz.Width + S(4);

                int totalW = x + _relatedEscWidth + S(7);
                int totalH = rowH + padY * 2;
                Size = new Size(totalW, totalH);
                _headerBounds = new Rectangle(0, 0, totalW, totalH);
            }
        }

        public void PositionNearActiveCaret()
        {
            if (_isDragging)
            {
                return;
            }

            AppSettings settings = _dict.Settings;
            if (settings.UsePinnedPosition && settings.PinnedX.HasValue && settings.PinnedY.HasValue)
            {
                Point pinned = new Point(settings.PinnedX.Value, settings.PinnedY.Value);
                Screen s = Screen.FromPoint(pinned);
                Location = ClampToWorkArea(pinned.X, pinned.Y, Width, Height, s.WorkingArea);
                return;
            }

            IntPtr fg = NativeMethods.GetForegroundWindow();
            Rectangle workArea = Screen.PrimaryScreen.WorkingArea;
            if (fg != IntPtr.Zero)
            {
                NativeMethods.RECT fgRect;
                if (NativeMethods.GetWindowRect(fg, out fgRect))
                {
                    Rectangle winRect = Rectangle.FromLTRB(fgRect.left, fgRect.top, fgRect.right, fgRect.bottom);
                    workArea = Screen.FromRectangle(winRect).WorkingArea;

                    uint pid;
                    uint threadId = NativeMethods.GetWindowThreadProcessId(fg, out pid);
                    NativeMethods.GUITHREADINFO gui = new NativeMethods.GUITHREADINFO();
                    gui.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO));

                    if (threadId != 0 && NativeMethods.GetGUIThreadInfo(threadId, ref gui) && gui.hwndCaret != IntPtr.Zero)
                    {
                        int caretH = gui.rcCaret.bottom - gui.rcCaret.top;
                        if (caretH > 0)
                        {
                            NativeMethods.POINT pt;
                            pt.x = gui.rcCaret.left;
                            pt.y = gui.rcCaret.bottom;
                            if (NativeMethods.ClientToScreen(gui.hwndCaret, ref pt))
                            {
                                bool inside = pt.x >= winRect.Left - 10 && pt.x <= winRect.Right + 10
                                    && pt.y >= winRect.Top - 10 && pt.y <= winRect.Bottom + 10;
                                if (inside)
                                {
                                    int targetX = pt.x;
                                    int targetY = pt.y + 6;
                                    if (targetY + Height > workArea.Bottom)
                                    {
                                        targetY = (pt.y - caretH) - Height - 6;
                                    }
                                    Location = ClampToWorkArea(targetX, targetY, Width, Height, workArea);
                                    return;
                                }
                            }
                        }
                    }
                }
            }

            // Fallback: bottom-center of active monitor, comfortably above taskbar
            int fallbackX = workArea.Left + (workArea.Width - Width) / 2;
            int fallbackY = workArea.Bottom - Height - 18;
            Location = ClampToWorkArea(fallbackX, fallbackY, Width, Height, workArea);
        }

        private static Point ClampToWorkArea(int x, int y, int w, int h, Rectangle area)
        {
            int cx = x;
            int cy = y;
            if (cx + w > area.Right - 4) cx = area.Right - w - 4;
            if (cx < area.Left + 4) cx = area.Left + 4;
            if (cy + h > area.Bottom - 4) cy = area.Bottom - h - 4;
            if (cy < area.Top + 4) cy = area.Top + 4;
            return new Point(cx, cy);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            g.Clear(_colSurface);

            bool composing = !string.IsNullOrEmpty(_engine.InputBuffer) || _engine.IsPickerOpen;
            if (composing)
            {
                PaintComposing(g);
            }
            else if (_engine.RelatedWords.Count > 0)
            {
                PaintRelated(g);
            }

            using (Pen borderPen = new Pen(_colBorder, 1.5f))
            {
                g.DrawRectangle(borderPen, 0.75f, 0.75f, Width - 1.5f, Height - 1.5f);
            }
        }

        private void PaintComposing(Graphics g)
        {
            int headerH = HeaderHeight;
            int footerH = FooterHeight;

            using (SolidBrush headerBrush = new SolidBrush(_colHeaderBg))
            {
                g.FillRectangle(headerBrush, 0, 0, Width, headerH);
            }
            using (Pen divPen = new Pen(_colPrimary, 1f))
            {
                g.DrawLine(divPen, 0, headerH, Width, headerH);
            }

            List<DictEntry> cands = _engine.Candidates;
            bool isPicker = _engine.IsPickerOpen;
            bool isEmoji = _engine.IsEmojiMode;
            string rightInfo;
            if (cands.Count > 0)
            {
                int start = _engine.PageOffset + 1;
                int end = Math.Min(cands.Count, _engine.PageOffset + InputEngine.PageSize);
                rightInfo = isPicker
                    ? string.Format("({0}-{1}/{2})", start, end, cands.Count)
                    : string.Format("{0}  ({1}-{2}/{3})", _engine.InputBuffer, start, end, cands.Count);
            }
            else
            {
                rightInfo = isPicker ? string.Empty : _engine.InputBuffer;
            }

            Size rightSz = TextRenderer.MeasureText(g, rightInfo, _codeFont,
                new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
            int rightW = Math.Max(S(34), rightSz.Width + S(4));
            int strokesW = Math.Max(S(30), Width - rightW - S(14));

            if (isPicker)
            {
                TextFormatFlags tabFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                Size punctSz = TextRenderer.MeasureText(g, "標點", _labelFont, new Size(int.MaxValue, int.MaxValue), tabFlags);
                Size emojiSz = TextRenderer.MeasureText(g, "Emoji", _labelFont, new Size(int.MaxValue, int.MaxValue), tabFlags);
                int tabH = headerH - S(6);
                int tabY = S(3);
                _tabPunctBounds = new Rectangle(S(6), tabY, punctSz.Width + S(12), tabH);
                _tabEmojiBounds = new Rectangle(_tabPunctBounds.Right + S(4), tabY, emojiSz.Width + S(12), tabH);

                DrawPickerTab(g, _tabPunctBounds, "標點", !isEmoji, tabFlags);
                DrawPickerTab(g, _tabEmojiBounds, "Emoji", isEmoji, tabFlags);
            }
            else
            {
                _tabPunctBounds = Rectangle.Empty;
                _tabEmojiBounds = Rectangle.Empty;
                string icons = InputEngine.FormatStrokeIcons(_engine.InputBuffer);
                TextRenderer.DrawText(g, icons, _strokeFont,
                    new Rectangle(S(6), S(1), strokesW, headerH - S(2)),
                    _colText, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }

            TextRenderer.DrawText(g, rightInfo, _codeFont,
                new Rectangle(Width - rightW - S(6), S(1), rightW, headerH - S(2)),
                _colMuted, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            if (cands.Count == 0)
            {
                string emptyMsg = _dict.DictEntryCount == 0
                    ? "字典未載入 — 請去系統列設定下載"
                    : "無配對 No match";
                TextRenderer.DrawText(g, emptyMsg, _labelFont,
                    new Rectangle(S(6), headerH + S(5), Width - S(12), S(43)),
                    _colMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else
            {
                int cardRadius = S(4);
                for (int i = 0; i < _hits.Count; i++)
                {
                    HitItem hit = _hits[i];
                    Rectangle r = hit.Bounds;
                    DictEntry entry = cands[hit.Index];
                    bool isSelected = (hit.Index == _engine.SelectionIndex);
                    bool isHovered = (!_hoverIsRelated && _hoverIndex == hit.Index);

                    using (GraphicsPath path = CreateRoundedRect(r, cardRadius))
                    {
                        if (isSelected)
                        {
                            using (SolidBrush b = new SolidBrush(_colAccent))
                            {
                                g.FillPath(b, path);
                            }
                        }
                        else if (isHovered)
                        {
                            using (SolidBrush b = new SolidBrush(_colHover))
                            {
                                g.FillPath(b, path);
                            }
                        }
                    }

                    Color charColor = _colText;
                    Color jyutColor = isSelected ? Color.FromArgb(218, 212, 200) : _colMuted;
                    Color numColor = isSelected ? Color.FromArgb(200, 186, 178) : Color.FromArgb(120, 118, 112);

                    if (hit.Index == 0)
                    {
                        Color starColor = isSelected ? _colGoldLight : _colGold;
                        TextRenderer.DrawText(g, "★", _jyutFont,
                            new Rectangle(r.Left + S(2), r.Top + S(1), S(9), S(10)),
                            starColor, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                    }

                    string displayNum = (i + 1).ToString();
                    TextRenderer.DrawText(g, displayNum, _numFont,
                        new Rectangle(r.Right - S(10), r.Top + S(1), S(9), S(10)),
                        numColor, TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.NoPrefix);

                    bool hasJyut = !string.IsNullOrEmpty(entry.Jyutping);
                    int charTop = r.Top + S(7);
                    int charH = hasJyut ? S(23) : (r.Height - S(10));
                    TextRenderer.DrawText(g, entry.Char, isEmoji ? _emojiFont : _charFont,
                        new Rectangle(r.Left + S(1), charTop, r.Width - S(2), charH),
                        charColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                    if (hasJyut)
                    {
                        TextRenderer.DrawText(g, entry.Jyutping, _jyutFont,
                            new Rectangle(r.Left + S(1), r.Bottom - S(13), r.Width - S(2), S(12)),
                            jyutColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
            }

            if (_dict.Settings.ShowKeyGuide)
            {
                int footerY = Height - footerH;
                using (SolidBrush fb = new SolidBrush(_colHeaderBg))
                {
                    g.FillRectangle(fb, 0, footerY, Width, footerH);
                }
                using (Pen divPen = new Pen(_colDivider, 1f))
                {
                    g.DrawLine(divPen, 0, footerY, Width, footerY);
                }
                TextRenderer.DrawText(g, isPicker ? PunctFooterHintText : FooterHintText,
                    _footerFont, new Rectangle(S(6), footerY, Width - S(12), footerH),
                    _colMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawPickerTab(Graphics g, Rectangle bounds, string text, bool active, TextFormatFlags flags)
        {
            if (active)
            {
                using (GraphicsPath path = CreateRoundedRect(bounds, S(4)))
                using (SolidBrush b = new SolidBrush(_colAccent))
                {
                    g.FillPath(b, path);
                }
            }
            TextRenderer.DrawText(g, text, _labelFont, bounds, active ? _colText : _colMuted, flags);
        }

        private void PaintRelated(Graphics g)
        {
            TextFormatFlags drawFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            TextRenderer.DrawText(g, "關聯:", _labelFont,
                new Rectangle(S(7), 0, _relatedLabelWidth, Height), _colMuted, drawFlags);

            int chipRadius = S(4);
            List<AssocEntry> words = _engine.RelatedWords;
            for (int i = 0; i < _hits.Count; i++)
            {
                HitItem hit = _hits[i];
                Rectangle r = hit.Bounds;
                AssocEntry entry = words[hit.Index];
                bool isCanto = (entry.Source == "canto");
                bool isHovered = (_hoverIsRelated && _hoverIndex == hit.Index);

                Color bg = isCanto
                    ? (isHovered ? Color.FromArgb(66, 11, 11) : _colCantoBg)
                    : (isHovered ? Color.FromArgb(36, 34, 32) : _colEssayBg);
                Color bd = isCanto ? _colCantoBorder : _colEssayBorder;
                Color fg = isCanto ? _colCantoText : _colText;

                using (GraphicsPath path = CreateRoundedRect(r, chipRadius))
                {
                    using (SolidBrush b = new SolidBrush(bg))
                    {
                        g.FillPath(b, path);
                    }
                    using (Pen p = new Pen(bd, 1f))
                    {
                        g.DrawPath(p, path);
                    }
                }

                string numStr = (i + 1).ToString();
                string rest = UnicodeHelper.GetAfterFirstCodePoint(entry.Word);
                int numX = r.Left + S(6);
                int textX = numX + hit.NumWidth + S(3);
                int textW = Math.Max(S(8), r.Right - textX - S(4));

                TextRenderer.DrawText(g, numStr, _numFont,
                    new Rectangle(numX, r.Top, hit.NumWidth + S(2), r.Height),
                    _colMuted, drawFlags);

                TextRenderer.DrawText(g, rest, _relatedFont,
                    new Rectangle(textX, r.Top, textW, r.Height),
                    fg, drawFlags);
            }

            TextRenderer.DrawText(g, "Esc", _codeFont,
                new Rectangle(Width - _relatedEscWidth - S(6), 0, _relatedEscWidth, Height),
                _colMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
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

        private HitItem HitTest(Point pt)
        {
            for (int i = 0; i < _hits.Count; i++)
            {
                if (_hits[i].Bounds.Contains(pt))
                {
                    return _hits[i];
                }
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_isDragging)
            {
                Point cur = Cursor.Position;
                int dx = cur.X - _dragStartScreen.X;
                int dy = cur.Y - _dragStartScreen.Y;
                if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)
                {
                    _hasMovedWhileDragging = true;
                }
                Location = new Point(_dragStartForm.X + dx, _dragStartForm.Y + dy);
                return;
            }

            HitItem hit = HitTest(e.Location);
            bool overTab = _tabPunctBounds.Contains(e.Location) || _tabEmojiBounds.Contains(e.Location);
            int newIdx = hit != null ? hit.Index : -1;
            bool newRel = hit != null && hit.IsRelated;
            if (newIdx != _hoverIndex || newRel != _hoverIsRelated)
            {
                _hoverIndex = newIdx;
                _hoverIsRelated = newRel;
                Cursor = (hit != null || overTab) ? Cursors.Hand : (_headerBounds.Contains(e.Location) ? Cursors.SizeAll : Cursors.Default);
                Invalidate();
            }
            else if (hit == null)
            {
                Cursor = overTab ? Cursors.Hand : (_headerBounds.Contains(e.Location) ? Cursors.SizeAll : Cursors.Default);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            HitItem hit = HitTest(e.Location);
            if (hit != null)
            {
                if (hit.IsRelated)
                {
                    _engine.CommitRelatedAt(hit.Index);
                }
                else
                {
                    _engine.CommitCandidateAt(hit.Index);
                }
                return;
            }

            if (_tabPunctBounds.Contains(e.Location))
            {
                _engine.SwitchPickerMode(false);
                return;
            }
            if (_tabEmojiBounds.Contains(e.Location))
            {
                _engine.SwitchPickerMode(true);
                return;
            }

            if (_headerBounds.Contains(e.Location))
            {
                _isDragging = true;
                _hasMovedWhileDragging = false;
                _dragStartScreen = Cursor.Position;
                _dragStartForm = Location;
                Capture = true;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isDragging)
            {
                _isDragging = false;
                Capture = false;
                if (_hasMovedWhileDragging)
                {
                    AppSettings s = _dict.Settings;
                    s.UsePinnedPosition = true;
                    s.PinnedX = Left;
                    s.PinnedY = Top;
                    _dict.SaveSettings();
                    _dpiScale = ResolveTargetDpiScale();
                    EnsureFontsForScale(_dpiScale);
                    SyncWithEngine();
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (_headerBounds.Contains(e.Location) && HitTest(e.Location) == null)
            {
                AppSettings s = _dict.Settings;
                s.UsePinnedPosition = false;
                s.PinnedX = null;
                s.PinnedY = null;
                _dict.SaveSettings();
                PositionNearActiveCaret();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeFonts();
            }
            base.Dispose(disposing);
        }
    }
}
