using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace T5InputDesktop
{
    public class TrayAppContext : ApplicationContext
    {
        private readonly DictManager _dict;
        private readonly InputEngine _engine;
        private readonly CandidateForm _candidateForm;
        private readonly StatusToastForm _toastForm;
        private readonly KeyboardHook _hook;
        private readonly NotifyIcon _trayIcon;
        private readonly Timer _fgWatchTimer;
        private readonly Timer _housekeepingTimer;
        private IntPtr _lastFocusHwnd = IntPtr.Zero;
        private bool _mouseWasDown = false;
        private int _housekeepingTicks = 0;
        private GuideForm _guideForm;

        private readonly ToolStripMenuItem _miMode;
        private readonly ToolStripMenuItem _miEnable;
        private readonly ToolStripMenuItem _miKeyGuide;
        private readonly ToolStripMenuItem _miFullWidthPunct;

        private SettingsForm _settingsForm;
        private IntPtr _lastForegroundHwnd = IntPtr.Zero;
        private IntPtr _currentIconHandle = IntPtr.Zero;
        private bool _isRefreshing = false;

        public TrayAppContext()
        {
            _dict = new DictManager();
            _dict.LoadAllFromDisk();

            _engine = new InputEngine(_dict);
            _candidateForm = new CandidateForm(_engine, _dict);
            _toastForm = new StatusToastForm();

            _engine.CommitText += HandleCommitText;
            _engine.StateChanged += HandleEngineStateChanged;
            _engine.ModeChanged += HandleModeChanged;

            _fgWatchTimer = new Timer();
            // Short enough to notice a mouse click while suggestions are showing.
            _fgWatchTimer.Interval = 40;
            _fgWatchTimer.Tick += HandleForegroundWatchTick;

            ContextMenuStrip menu = new ContextMenuStrip();

            _miMode = new ToolStripMenuItem("中 T5 / EN  (Shift)");
            _miMode.Click += delegate(object s, EventArgs e) { _engine.ToggleChineseMode(); };
            menu.Items.Add(_miMode);

            _miEnable = new ToolStripMenuItem("啟用 T5  (Alt+Shift+T)");
            _miEnable.Click += delegate(object s, EventArgs e) { _engine.ToggleEnabled(); };
            menu.Items.Add(_miEnable);

            menu.Items.Add(new ToolStripSeparator());

            _miKeyGuide = new ToolStripMenuItem("顯示按鍵提示");
            _miKeyGuide.Checked = _dict.Settings.ShowKeyGuide;
            _miKeyGuide.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.ShowKeyGuide = !_dict.Settings.ShowKeyGuide;
                _miKeyGuide.Checked = _dict.Settings.ShowKeyGuide;
                _dict.SaveSettings();
                _candidateForm.SyncWithEngine();
            };
            menu.Items.Add(_miKeyGuide);

            _miFullWidthPunct = new ToolStripMenuItem("全形標點符號");
            _miFullWidthPunct.Checked = _dict.Settings.FullWidthPunctuation;
            _miFullWidthPunct.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.FullWidthPunctuation = !_dict.Settings.FullWidthPunctuation;
                _miFullWidthPunct.Checked = _dict.Settings.FullWidthPunctuation;
                _dict.SaveSettings();
                _toastForm.ShowToast(_dict.Settings.FullWidthPunctuation ? "全形標點：開" : "全形標點：關",
                    _dict.Settings.FullWidthPunctuation ? Color.FromArgb(158, 14, 14) : Color.FromArgb(18, 18, 18), 950);
            };
            menu.Items.Add(_miFullWidthPunct);

            ToolStripMenuItem miResetPos = new ToolStripMenuItem("重設候選窗位置");
            miResetPos.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.UsePinnedPosition = false;
                _dict.Settings.PinnedX = null;
                _dict.Settings.PinnedY = null;
                _dict.SaveSettings();
                _toastForm.ShowToast("候選窗已重設", Color.FromArgb(158, 14, 14), 1100);
            };
            menu.Items.Add(miResetPos);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miSettings = new ToolStripMenuItem("設定…");
            miSettings.Click += delegate(object s, EventArgs e) { OpenSettings(); };
            menu.Items.Add(miSettings);

            ToolStripMenuItem miGuide = new ToolStripMenuItem("使用教學");
            miGuide.Click += delegate(object s, EventArgs e) { OpenGuide(); };
            menu.Items.Add(miGuide);

            ToolStripMenuItem miUpdate = new ToolStripMenuItem("立即更新字典");
            miUpdate.Click += delegate(object s, EventArgs e) { StartDictionaryRefresh(false); };
            menu.Items.Add(miUpdate);

            ToolStripMenuItem miOpenData = new ToolStripMenuItem("開啟資料夾 (t5-data)");
            miOpenData.Click += delegate(object s, EventArgs e)
            {
                try
                {
                    Process.Start("explorer.exe", _dict.DataDir);
                }
                catch
                {
                }
            };
            menu.Items.Add(miOpenData);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miExit = new ToolStripMenuItem("退出 T5 輸入法");
            miExit.Click += delegate(object s, EventArgs e) { ExitThread(); };
            menu.Items.Add(miExit);

            _trayIcon = new NotifyIcon();
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (_engine.IsEnabled)
                    {
                        _engine.ToggleChineseMode();
                    }
                    else
                    {
                        _engine.SetEnabled(true);
                    }
                }
            };

            UpdateTrayVisuals();

            _hook = new KeyboardHook(_engine, ShouldBypassHook);
            _hook.Install();

            if (_dict.DictEntryCount == 0)
            {
                _toastForm.ShowToast("T5 首次下載字典中…", Color.FromArgb(110, 10, 10), 2200);
                StartDictionaryRefresh(false);
            }
            else
            {
                WarmCache();
                _toastForm.ShowToast("T5 已就緒 (中 T5)", Color.FromArgb(158, 14, 14), 1100);
                if (_dict.NeedsWeeklyRefresh())
                {
                    StartDictionaryRefresh(true);
                }
            }

            _housekeepingTimer = new Timer();
            _housekeepingTimer.Interval = 15000;
            _housekeepingTimer.Tick += delegate(object s, EventArgs e)
            {
                _dict.Learned.SaveIfDirty();
                // Every 6 hours, check whether the weekly update is due.
                if (++_housekeepingTicks >= 1440)
                {
                    _housekeepingTicks = 0;
                    if (_dict.NeedsWeeklyRefresh())
                    {
                        StartDictionaryRefresh(true);
                    }
                }
            };
            _housekeepingTimer.Start();

            if (!_dict.Settings.GuideSeen)
            {
                _dict.Settings.GuideSeen = true;
                _dict.SaveSettings();
                OpenGuide();
            }
        }

        private void WarmCache()
        {
            Task.Run(delegate { _dict.WarmLookupCache(InputEngine.MaxLookupResults); });
        }

        private void OpenGuide()
        {
            if (_guideForm != null && !_guideForm.IsDisposed)
            {
                _guideForm.Activate();
                return;
            }
            _engine.ResetTransientState();
            _guideForm = new GuideForm(_dict);
            _guideForm.Show();
            _guideForm.Activate();
        }

        private bool ShouldBypassHook()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                // Its colour and file pickers need plain keys too.
                if (_settingsForm.DialogOpen)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(fg, out pid);
                    return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
                }
                // Chinese input stays on in the "custom word" character box.
                if (fg == _settingsForm.Handle && !_settingsForm.WantsChineseInput)
                {
                    return true;
                }
            }
            return false;
        }

        private void HandleCommitText(string text)
        {
            if (_candidateForm.IsDisposed)
            {
                return;
            }
            _candidateForm.BeginInvoke(new Action(delegate
            {
                NativeMethods.SendUnicodeText(text);
            }));
        }

        private void HandleEngineStateChanged()
        {
            if (_candidateForm.IsDisposed)
            {
                return;
            }
            // Always queued, so drawing never delays the keyboard hook.
            _candidateForm.BeginInvoke(new Action(delegate
            {
                _candidateForm.SyncWithEngine();
                if (_candidateForm.Visible || _engine.HasContext)
                {
                    _lastForegroundHwnd = NativeMethods.GetForegroundWindow();
                    _lastFocusHwnd = FocusedControl(_lastForegroundHwnd);
                    if (!_fgWatchTimer.Enabled)
                    {
                        _mouseWasDown = IsMouseDown();
                        _fgWatchTimer.Start();
                    }
                }
                else
                {
                    _fgWatchTimer.Stop();
                }
            }));
        }

        private static IntPtr FocusedControl(IntPtr foreground)
        {
            uint pid;
            uint thread = NativeMethods.GetWindowThreadProcessId(foreground, out pid);
            NativeMethods.GUITHREADINFO gui = new NativeMethods.GUITHREADINFO();
            gui.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO));
            return thread != 0 && NativeMethods.GetGUIThreadInfo(thread, ref gui) ? gui.hwndFocus : IntPtr.Zero;
        }

        private static bool IsMouseDown()
        {
            // Not short-circuited: each call also clears that button's "tapped" flag.
            bool left = NativeMethods.WasPressed(NativeMethods.VK_LBUTTON);
            bool right = NativeMethods.WasPressed(NativeMethods.VK_RBUTTON);
            bool middle = NativeMethods.WasPressed(NativeMethods.VK_MBUTTON);
            return left || right || middle;
        }

        private void HandleModeChanged(string toastText, bool isChinese, bool isEnabled)
        {
            if (_candidateForm.IsDisposed)
            {
                return;
            }
            _candidateForm.BeginInvoke(new Action(delegate
            {
                UpdateTrayVisuals();
                Color bg = !isEnabled
                    ? Color.FromArgb(18, 18, 18)
                    : (isChinese ? Color.FromArgb(158, 14, 14) : Color.FromArgb(18, 18, 18));
                _toastForm.ShowToast(toastText, bg, 900);
            }));
        }

        private void HandleForegroundWatchTick(object sender, EventArgs e)
        {
            _engine.ExpireIfIdle();
            if (!_candidateForm.Visible && !_engine.HasContext)
            {
                _fgWatchTimer.Stop();
                return;
            }

            // Stale suggestions must not survive moving somewhere else.
            IntPtr fg = NativeMethods.GetForegroundWindow();
            bool moved = fg != IntPtr.Zero && _lastForegroundHwnd != IntPtr.Zero && fg != _lastForegroundHwnd;
            if (!moved && fg != IntPtr.Zero && _lastFocusHwnd != IntPtr.Zero)
            {
                IntPtr focus = FocusedControl(fg);
                moved = focus != IntPtr.Zero && focus != _lastFocusHwnd;
            }
            bool down = IsMouseDown();
            if (down && !_mouseWasDown)
            {
                NativeMethods.POINT p;
                if (NativeMethods.GetCursorPos(out p) && !_candidateForm.OwnsClickAt(new Point(p.x, p.y)))
                {
                    moved = true;
                }
            }
            _mouseWasDown = down;
            if (moved)
            {
                _engine.ResetTransientState();
            }
        }

        private void UpdateTrayVisuals()
        {
            bool enabled = _engine.IsEnabled;
            bool chinese = _engine.IsChineseMode;

            string glyph = !enabled ? "暫" : (chinese ? "中" : "EN");
            Color bg = !enabled
                ? Color.FromArgb(18, 18, 18)
                : (chinese ? Color.FromArgb(158, 14, 14) : Color.FromArgb(18, 18, 18));
            Color fg = !enabled
                ? Color.FromArgb(150, 148, 142)
                : Color.FromArgb(232, 228, 216);
            Color border = !enabled
                ? Color.FromArgb(74, 72, 68)
                : (chinese ? Color.FromArgb(158, 14, 14) : Color.FromArgb(150, 148, 142));

            Icon newIcon = CreateTrayIcon(glyph, bg, fg, border);
            _trayIcon.Icon = newIcon;

            _trayIcon.Text = !enabled
                ? "T5 筆畫輸入法 — 已暫停 (Alt+Shift+T 恢復)"
                : (chinese
                    ? "T5 筆畫輸入法 — 中 T5 (Shift 切換 EN)"
                    : "T5 筆畫輸入法 — EN (Shift 切換中文)");

            _miMode.Checked = enabled && chinese;
            _miMode.Enabled = enabled;
            _miEnable.Checked = enabled;
            _miEnable.Text = enabled ? "啟用中 (Alt+Shift+T 暫停)" : "已暫停 (Alt+Shift+T 啟用)";
        }

        private Icon CreateTrayIcon(string text, Color bgColor, Color fgColor, Color borderColor)
        {
            int size = 32;
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (GraphicsPath path = CreateRoundedRect(new Rectangle(1, 1, size - 2, size - 2), 7))
                using (SolidBrush b = new SolidBrush(bgColor))
                using (Pen p = new Pen(borderColor, 1.5f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }

                float fontSize = text.Length == 1 ? 16.5f : 11.5f;
                using (Font f = new Font("Microsoft JhengHei UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (StringFormat sf = new StringFormat())
                using (SolidBrush tb = new SolidBrush(fgColor))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, f, tb, new RectangleF(0, 1, size, size), sf);
                }

                IntPtr newHIcon = bmp.GetHicon();
                Icon icon = Icon.FromHandle(newHIcon);
                if (_currentIconHandle != IntPtr.Zero)
                {
                    NativeMethods.DestroyIcon(_currentIconHandle);
                }
                _currentIconHandle = newHIcon;
                return icon;
            }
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

        private void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshView();
                _settingsForm.Activate();
                return;
            }

            _engine.ResetTransientState();
            _settingsForm = new SettingsForm(_dict,
                delegate { StartDictionaryRefresh(false); },
                delegate { return _isRefreshing; },
                delegate
                {
                    _miKeyGuide.Checked = _dict.Settings.ShowKeyGuide;
                    _miFullWidthPunct.Checked = _dict.Settings.FullWidthPunctuation;
                    _candidateForm.SyncWithEngine();
                });
            _settingsForm.FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                _settingsForm = null;
            };
            _settingsForm.Show();
        }

        // quiet: an automatic update; say nothing unless it succeeds.
        private void StartDictionaryRefresh(bool quiet)
        {
            if (_isRefreshing)
            {
                return;
            }
            _isRefreshing = true;

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.SetProgressMessage("準備下載…", true);
            }

            Task.Run(async delegate
            {
                try
                {
                    DictMeta meta = await _dict.RefreshDictionaryAsync(delegate(string msg)
                    {
                        if (_settingsForm != null && !_settingsForm.IsDisposed)
                        {
                            _settingsForm.SetProgressMessage(msg, true);
                        }
                    }).ConfigureAwait(false);

                    _candidateForm.BeginInvoke(new Action(delegate
                    {
                        _isRefreshing = false;
                        WarmCache();
                        if (_settingsForm != null && !_settingsForm.IsDisposed)
                        {
                            _settingsForm.RefreshView();
                            _settingsForm.SetProgressMessage("✓ 字典已更新", false);
                        }
                        _toastForm.ShowToast(string.Format("字典已更新 ({0:N0} 字)", meta.CharCount),
                            Color.FromArgb(158, 14, 14), 1800);
                    }));
                }
                catch (Exception ex)
                {
                    _candidateForm.BeginInvoke(new Action(delegate
                    {
                        _isRefreshing = false;
                        if (_settingsForm != null && !_settingsForm.IsDisposed)
                        {
                            _settingsForm.SetProgressMessage("失敗：" + ex.Message, false);
                        }
                        if (!quiet)
                        {
                            _toastForm.ShowToast(_dict.DictEntryCount > 0 ? "更新失敗，照用原本字典" : "字典下載失敗",
                                Color.FromArgb(196, 24, 24), 2200);
                        }
                    }));
                }
            });
        }

        protected override void ExitThreadCore()
        {
            _fgWatchTimer.Stop();
            _fgWatchTimer.Dispose();
            _housekeepingTimer.Stop();
            _housekeepingTimer.Dispose();
            _hook.Dispose();
            _dict.Learned.SaveIfDirty();
            if (_guideForm != null && !_guideForm.IsDisposed)
            {
                _guideForm.Close();
            }

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
                _settingsForm.Dispose();
            }

            _candidateForm.Dispose();
            _toastForm.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();

            if (_currentIconHandle != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_currentIconHandle);
                _currentIconHandle = IntPtr.Zero;
            }

            base.ExitThreadCore();
        }
    }
}
