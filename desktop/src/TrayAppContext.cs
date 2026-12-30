using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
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
#if HOME
        private readonly TipServer _server;
        private readonly TipHandler _tip;
#else
        private readonly KeyboardHook _hook;
#endif
        private readonly NotifyIcon _trayIcon;
        private readonly Timer _fgWatchTimer;
        private readonly Timer _housekeepingTimer;
        private IntPtr _lastFocusHwnd = IntPtr.Zero;
        private bool _mouseWasDown = false;
        private int _housekeepingTicks = 0;
        private GuideForm _guideForm;

        private readonly ToolStripMenuItem _miMode;
        private readonly ToolStripMenuItem _miEnable;
        private readonly ToolStripMenuItem _miJyutping;
#if !HOME
        private readonly ToolStripMenuItem _miAutoStart;
#endif
        private readonly ToolStripMenuItem _miKeyGuide;
        private readonly ToolStripMenuItem _miFullWidthPunct;
#if HOME
        private readonly ToolStripMenuItem _miGameMode;
        private bool _gameModeApplied;
#endif

        private SettingsForm _settingsForm;
        private IntPtr _lastForegroundHwnd = IntPtr.Zero;
        private IntPtr _currentIconHandle = IntPtr.Zero;
        private bool _isRefreshing = false;

        public TrayAppContext(bool openedByPerson)
        {
            _dict = new DictManager();
            _dict.LoadAllFromDisk();

            _engine = new InputEngine(_dict);
#if HOME
            _gameModeApplied = _dict.Settings.GameMode;
            if (_gameModeApplied)
            {
                _engine.SetEnabled(false);
            }
#endif
            _candidateForm = new CandidateForm(_engine, _dict);
            _toastForm = new StatusToastForm(_dict);

#if HOME
            _tip = new TipHandler(_engine);
#endif
            _engine.CommitText += HandleCommitText;
            _engine.StateChanged += HandleEngineStateChanged;
            _engine.ModeChanged += HandleModeChanged;

            _fgWatchTimer = new Timer();
            // Short enough to notice a mouse click while suggestions are showing.
            _fgWatchTimer.Interval = 40;
            _fgWatchTimer.Tick += HandleForegroundWatchTick;

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new ChromeMenuRenderer(delegate { return Theme.Chrome(_dict.Settings); });
            menu.Font = new Font("Microsoft JhengHei UI", 9.5f);

            ToolStripMenuItem title = new ToolStripMenuItem("T5 " + Program.EditionName);
            title.Enabled = false;
            menu.Items.Add(title);
            menu.Items.Add(new ToolStripSeparator());

            _miMode = new ToolStripMenuItem("中 T5 / EN  (Shift)");
            _miMode.Click += delegate(object s, EventArgs e) { _engine.ToggleChineseMode(); };
            menu.Items.Add(_miMode);

            _miEnable = new ToolStripMenuItem("啟用 T5  (Alt+Shift+T)");
            _miEnable.Click += delegate(object s, EventArgs e) { _engine.ToggleEnabled(); };
            menu.Items.Add(_miEnable);

            _miJyutping = new ToolStripMenuItem("粵拼模式  (Alt+Shift+J)");
            _miJyutping.Click += delegate(object s, EventArgs e) { _engine.ToggleInputMethod(); };
            menu.Items.Add(_miJyutping);

#if HOME
            _miGameMode = new ToolStripMenuItem("遊戲模式");
            _miGameMode.Checked = _dict.Settings.GameMode;
            _miGameMode.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.GameMode = !_dict.Settings.GameMode;
                _dict.SaveSettings();
                ApplyGameMode();
                SyncSettingsChecks();
            };
            menu.Items.Add(_miGameMode);
#else
            AutoStart.Refresh(AutoStart.RunKey, Application.ExecutablePath);
            _miAutoStart = new ToolStripMenuItem("登入 Windows 時自動啟動");
            _miAutoStart.Click += delegate(object s, EventArgs e)
            {
                bool on = !AutoStart.IsOn(AutoStart.RunKey);
                bool done = AutoStart.Set(AutoStart.RunKey, on, Application.ExecutablePath);
                _toastForm.ShowToast(!done ? "Windows 不允許更改自動啟動" : (on ? "自動啟動：開" : "自動啟動：關"),
                    ToastKind.Neutral, 1400);
                UpdateTrayVisuals();
                SyncSettingsChecks();
            };
            menu.Items.Add(_miAutoStart);
#endif

            menu.Items.Add(new ToolStripSeparator());

            _miKeyGuide = new ToolStripMenuItem("顯示按鍵提示");
            _miKeyGuide.Checked = _dict.Settings.ShowKeyGuide;
            _miKeyGuide.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.ShowKeyGuide = !_dict.Settings.ShowKeyGuide;
                _miKeyGuide.Checked = _dict.Settings.ShowKeyGuide;
                _dict.SaveSettings();
                _candidateForm.SyncWithEngine();
                SyncSettingsChecks();
            };
            menu.Items.Add(_miKeyGuide);

            _miFullWidthPunct = new ToolStripMenuItem("全形標點符號");
            _miFullWidthPunct.Checked = _dict.Settings.FullWidthPunctuation;
            _miFullWidthPunct.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.FullWidthPunctuation = !_dict.Settings.FullWidthPunctuation;
                _miFullWidthPunct.Checked = _dict.Settings.FullWidthPunctuation;
                _dict.SaveSettings();
                SyncSettingsChecks();
                _toastForm.ShowToast(_dict.Settings.FullWidthPunctuation ? "全形標點：開" : "全形標點：關",
                    _dict.Settings.FullWidthPunctuation ? ToastKind.Active : ToastKind.Neutral, 950);
            };
            menu.Items.Add(_miFullWidthPunct);

            ToolStripMenuItem miResetPos = new ToolStripMenuItem("重設候選視窗位置");
            miResetPos.Click += delegate(object s, EventArgs e)
            {
                _dict.Settings.UsePinnedPosition = false;
                _dict.Settings.PinnedX = null;
                _dict.Settings.PinnedY = null;
                _dict.SaveSettings();
                _toastForm.ShowToast("候選視窗已重設", ToastKind.Active, 1100);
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

#if HOME
            if (openedByPerson)
            {
                SetupChoice.Apply(_dict.Settings, Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "T5Input"));
            }
#endif
            if (openedByPerson && !_dict.Settings.GuideSeen)
            {
                ShowFirstGuide();
            }

#if HOME
            KeepTrayIconVisible();

            // Keys arrive from the text service, so there is no keyboard hook.
            _server = new TipServer(delegate(TipRequest request)
            {
                if (request.Type == TipHandler.Key)
                {
                    _candidateForm.ProgramCaret = request.Caret;
                }
                return _tip.Handle(request, ShouldBypassHook());
            });
            if (!_server.Start())
            {
                _toastForm.ShowToast("T5 無法啟動輸入法服務", ToastKind.Neutral, 2500);
            }
#else
            _hook = new KeyboardHook(_engine, ShouldBypassHook);
            _hook.Install();
#endif

            if (_dict.DictEntryCount == 0)
            {
                _toastForm.ShowToast("T5 首次下載字典中…", ToastKind.Neutral, 2200);
                StartDictionaryRefresh(false);
            }
            else
            {
                WarmCache();
                string ready = "T5 已就緒 (中 T5)";
#if HOME
                if (!_engine.IsEnabled)
                {
                    ready = "T5 已就緒（遊戲模式）";
                }
#endif
                _toastForm.ShowToast(ready, ToastKind.Active, 1100);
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
#if HOME
            if (_tip.Collect(text))
            {
                return; // goes back to the text service with the reply
            }
#endif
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
                SyncSettingsChecks();
                _toastForm.ShowToast(toastText, isEnabled && isChinese ? ToastKind.Active : ToastKind.Neutral, 900);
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
#if !HOME
            _miAutoStart.Checked = AutoStart.IsOn(AutoStart.RunKey);
#endif
            bool enabled = _engine.IsEnabled;
            bool chinese = _engine.IsChineseMode;

            using (Bitmap art = TrayArt.DrawIcon(enabled, chinese, _dict.Settings.Jyutping, Theme.Chrome(_dict.Settings)))
            {
                IntPtr handle = art.GetHicon();
                _trayIcon.Icon = Icon.FromHandle(handle);
                if (_currentIconHandle != IntPtr.Zero)
                {
                    NativeMethods.DestroyIcon(_currentIconHandle);
                }
                _currentIconHandle = handle;
            }

            _trayIcon.Text = !enabled
                ? "T5 筆畫輸入法 — 已暫停 (Alt+Shift+T 恢復)"
                : (chinese
                    ? "T5 筆畫輸入法 — 中 T5 (Shift 切換 EN)"
                    : "T5 筆畫輸入法 — EN (Shift 切換中文)");

            _miMode.Checked = enabled && chinese;
            _miMode.Enabled = enabled;
            _miEnable.Checked = enabled;
            _miJyutping.Checked = _dict.Settings.Jyutping;
            _miJyutping.Enabled = enabled;
            _miEnable.Text = enabled ? "啟用中 (Alt+Shift+T 暫停)" : "已暫停 (Alt+Shift+T 啟用)";
        }

        // The tutorial opens by itself the first time, once start-up has finished.
        private void ShowFirstGuide()
        {
            _dict.Settings.GuideSeen = true;
            _dict.SaveSettings();
            Timer timer = new Timer();
            timer.Interval = 600;
            timer.Tick += delegate(object s, EventArgs e)
            {
                timer.Stop();
                timer.Dispose();
                OpenGuide();
            };
            timer.Start();
        }

#if HOME
        // Once, after Windows has first seen the icon, move it out from behind "^".
        // Only once, so that the user can hide it again.
        private void KeepTrayIconVisible()
        {
            if (_dict.Settings.TrayPinned)
            {
                return;
            }
            int attempts = 0;
            Timer timer = new Timer();
            timer.Interval = 1500;
            timer.Tick += delegate(object s, EventArgs e)
            {
                attempts++;
                bool done = TrayPin.Promote(TrayPin.NotifyIconSettings, Application.ExecutablePath);
                if (done)
                {
                    // Show the icon again so that Windows reads the new setting.
                    _trayIcon.Visible = false;
                    _trayIcon.Visible = true;
                    _dict.Settings.TrayPinned = true;
                    _dict.SaveSettings();
                }
                if (done || attempts >= 20)
                {
                    timer.Stop();
                    timer.Dispose();
                }
            };
            timer.Start();
        }

        // Turning game mode on pauses T5 at once; turning it off brings T5 back.
        private void ApplyGameMode()
        {
            bool on = _dict.Settings.GameMode;
            _miGameMode.Checked = on;
            if (on == _gameModeApplied)
            {
                return;
            }
            _gameModeApplied = on;
            _engine.SetEnabled(!on);
            _toastForm.ShowToast(on ? "遊戲模式：開" : "遊戲模式：關", on ? ToastKind.Neutral : ToastKind.Active, 1100);
        }
#endif

        private void SyncSettingsChecks()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.SyncChecks();
            }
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
#if HOME
                    ApplyGameMode();
#endif
                    _candidateForm.SyncWithEngine();
                    UpdateTrayVisuals();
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
                            ToastKind.Active, 1800);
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
                            _toastForm.ShowToast(_dict.DictEntryCount > 0 ? "更新失敗，沿用原有字典" : "字典下載失敗",
                                ToastKind.Error, 2200);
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
#if HOME
            _server.Dispose();
#else
            _hook.Dispose();
#endif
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
