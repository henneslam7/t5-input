using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class CandidateForm : Form
    {
        private readonly InputEngine _engine;
        private readonly DictManager _dict;
        private readonly CandidateRenderer _renderer;

        private int _hoverIndex = -1;
        private bool _hoverIsRelated = false;
        private bool _isDragging = false;
        private Point _dragStartScreen;
        private Point _dragStartForm;
        private bool _hasMovedWhileDragging = false;
        private int _lastSelfClick = 0;

        public CandidateForm(InputEngine engine, DictManager dict)
        {
            _engine = engine;
            _dict = dict;
            _renderer = new CandidateRenderer(engine, dict);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Default;

            // Force handle creation so BeginInvoke works from the start.
            IntPtr h = Handle;
            if (h == IntPtr.Zero)
            {
                throw new InvalidOperationException("Failed to create CandidateForm handle.");
            }
        }

        // True if a click at this screen point belongs to the candidate window,
        // including just after a click that changed the window's size.
        public bool OwnsClickAt(Point screenPoint)
        {
            return Bounds.Contains(screenPoint) || unchecked(Environment.TickCount - _lastSelfClick) < 400;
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
            if (!composing && _engine.RelatedWords.Count == 0)
            {
                _renderer.Hits.Clear();
                _hoverIndex = -1;
                if (Visible)
                {
                    Hide();
                }
                return;
            }

            using (Graphics g = CreateGraphics())
            {
                Size = _renderer.Layout(g, ResolveTargetDpiScale());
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

#if HOME
        // Where the program says its caret is, in screen pixels.
        public Rectangle ProgramCaret { get; set; }
#endif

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

#if HOME
            if (ProgramCaret.Height > 0)
            {
                Rectangle area = Screen.FromRectangle(ProgramCaret).WorkingArea;
                int y = ProgramCaret.Bottom + 6;
                if (y + Height > area.Bottom)
                {
                    y = ProgramCaret.Top - Height - 6;
                }
                Location = ClampToWorkArea(ProgramCaret.Left, y, Width, Height, area);
                return;
            }
#endif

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
            _renderer.Paint(e.Graphics, ClientSize, _hoverIndex, _hoverIsRelated);
        }

        private HitItem HitTest(Point pt)
        {
            foreach (HitItem item in _renderer.Hits)
            {
                if (item.Bounds.Contains(pt))
                {
                    return item;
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
            bool overTab = _renderer.TabPunctBounds.Contains(e.Location) || _renderer.TabEmojiBounds.Contains(e.Location);
            int newIdx = hit != null ? hit.Index : -1;
            bool newRel = hit != null && hit.IsRelated;
            if (newIdx != _hoverIndex || newRel != _hoverIsRelated)
            {
                _hoverIndex = newIdx;
                _hoverIsRelated = newRel;
                Cursor = (hit != null || overTab) ? Cursors.Hand : (_renderer.HeaderBounds.Contains(e.Location) ? Cursors.SizeAll : Cursors.Default);
                Invalidate();
            }
            else if (hit == null)
            {
                Cursor = overTab ? Cursors.Hand : (_renderer.HeaderBounds.Contains(e.Location) ? Cursors.SizeAll : Cursors.Default);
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
            _lastSelfClick = Environment.TickCount;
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

            if (_renderer.TabPunctBounds.Contains(e.Location))
            {
                _engine.SwitchPickerMode(false);
                return;
            }
            if (_renderer.TabEmojiBounds.Contains(e.Location))
            {
                _engine.SwitchPickerMode(true);
                return;
            }

            if (_renderer.HeaderBounds.Contains(e.Location))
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
                    SyncWithEngine();
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (_renderer.HeaderBounds.Contains(e.Location) && HitTest(e.Location) == null)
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
                _renderer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
