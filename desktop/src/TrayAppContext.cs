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
            _fgWatchTimer.Interval = 250;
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

            ToolStripMenuItem miSettings = new ToolStripMenuItem("字典設定與自訂字…");
            miSettings.Click += delegate(object s, EventArgs e) { OpenSettings(); };
            menu.Items.Add(miSettings);

            ToolStripMenuItem miUpdate = new ToolStripMenuItem("立即更新字典");
            miUpdate.Click += delegate(object s, EventArgs e) { StartDictionaryRefresh(); };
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
                StartDictionaryRefresh();
            }
            else if (_dict.NeedsWeeklyRefresh())
            {
                StartDictionaryRefresh();
            }
            else
            {
                _toastForm.ShowToast("T5 已就緒 (中 T5)", Color.FromArgb(158, 14, 14), 1100);
            }
        }

        private bool ShouldBypassHook()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == _settingsForm.Handle)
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
            Action sync = delegate
            {
                _candidateForm.SyncWithEngine();
                if (_candidateForm.Visible)
                {
                    _lastForegroundHwnd = NativeMethods.GetForegroundWindow();
                    _fgWatchTimer.Start();
                }
                else
                {
                    _fgWatchTimer.Stop();
                }
            };

            if (_candidateForm.InvokeRequired)
            {
                _candidateForm.BeginInvoke(sync);
            }
            else
            {
                sync();
            }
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
            if (!_candidateForm.Visible)
            {
                _fgWatchTimer.Stop();
                return;
            }
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero && _lastForegroundHwnd != IntPtr.Zero && fg != _lastForegroundHwnd)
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
            _settingsForm = new SettingsForm(_dict, StartDictionaryRefresh, delegate { return _isRefreshing; });
            _settingsForm.FormClosed += delegate(object s, FormClosedEventArgs e)
            {
                _settingsForm = null;
            };
            _settingsForm.Show();
        }

        private void StartDictionaryRefresh()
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
                        _toastForm.ShowToast("字典下載失敗", Color.FromArgb(196, 24, 24), 2200);
                    }));
                }
            });
        }

        protected override void ExitThreadCore()
        {
            _fgWatchTimer.Stop();
            _fgWatchTimer.Dispose();
            _hook.Dispose();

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
