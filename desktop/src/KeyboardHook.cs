using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace T5InputDesktop
{
    public class KeyboardHook : IDisposable
    {
        private readonly InputEngine _engine;
        private readonly Func<bool> _shouldBypass;
        private readonly NativeMethods.LowLevelKeyboardProc _proc;
        private readonly HashSet<int> _suppressedVks = new HashSet<int>();

        // Keys whose key-down reached the program, so their key-up must too.
        private readonly HashSet<int> _passedVks = new HashSet<int>();

        private IntPtr _hookId = IntPtr.Zero;
        private int _mousePressesAtShift = 0;
        private bool _shiftDown = false;
        private bool _shiftInterrupted = false;
        private bool _disposed = false;

        public KeyboardHook(InputEngine engine, Func<bool> shouldBypass)
        {
            _engine = engine;
            _shouldBypass = shouldBypass;
            _proc = new NativeMethods.LowLevelKeyboardProc(HookCallback);
        }

        public void Install()
        {
            if (_hookId != IntPtr.Zero)
            {
                return;
            }
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr hMod = NativeMethods.GetModuleHandle(curModule.ModuleName);
                _hookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, hMod, 0);
            }
        }

        public void Uninstall()
        {
            if (_hookId != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
            _suppressedVks.Clear();
            _passedVks.Clear();
        }

        private static bool MouseIsDown()
        {
            return NativeMethods.IsKeyDown(NativeMethods.VK_LBUTTON)
                || NativeMethods.IsKeyDown(NativeMethods.VK_RBUTTON)
                || NativeMethods.IsKeyDown(NativeMethods.VK_MBUTTON);
        }

        private static int CountMousePresses()
        {
            NativeMethods.WasPressed(NativeMethods.VK_LBUTTON);
            NativeMethods.WasPressed(NativeMethods.VK_RBUTTON);
            NativeMethods.WasPressed(NativeMethods.VK_MBUTTON);
            return NativeMethods.MousePresses;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    bool isKeyDown = (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN);
                    bool isKeyUp = (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP);

                    KBDLLHOOKSTRUCT_Wrapper info = ReadHookStruct(lParam);
                    if ((info.Flags & NativeMethods.LLKHF_INJECTED) != 0)
                    {
                        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                    }

                    int vk = (int)info.VkCode;

                    if (isKeyUp)
                    {
                        // A held key can be passed first and swallowed later, or
                        // the other way round. Only swallow the key-up if the
                        // program never saw the key go down.
                        bool passed = _passedVks.Remove(vk);
                        if (_suppressedVks.Remove(vk) && !passed)
                        {
                            return new IntPtr(1);
                        }
                    }

                    bool ctrl = NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_LCONTROL)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_RCONTROL);
                    bool alt = ((info.Flags & NativeMethods.LLKHF_ALTDOWN) != 0)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_MENU)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_LMENU)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_RMENU);
                    bool win = NativeMethods.IsKeyDown(NativeMethods.VK_LWIN)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN);
                    bool shift = NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_LSHIFT)
                        || NativeMethods.IsKeyDown(NativeMethods.VK_RSHIFT);

                    // Alt+Shift+J switches between strokes and 粵拼
                    if (isKeyDown && vk == 0x4A && alt && shift && !ctrl && !win && _engine.IsEnabled)
                    {
                        _shiftInterrupted = true;
                        _suppressedVks.Add(vk);
                        _engine.ToggleInputMethod();
                        return new IntPtr(1);
                    }

                    // Global hotkey: Alt+Shift+T toggles IME enabled/paused
                    if (isKeyDown && vk == 0x54 && alt && shift && !ctrl && !win)
                    {
                        _shiftInterrupted = true;
                        _suppressedVks.Add(vk);
                        _engine.ToggleEnabled();
                        return new IntPtr(1);
                    }

                    bool bypassed = (_shouldBypass != null && _shouldBypass());
                    if (bypassed)
                    {
                        _shiftDown = false;
                        _shiftInterrupted = true;
                        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                    }

                    // Clean Shift tap toggles Chinese / English mode
                    if (vk == NativeMethods.VK_LSHIFT || vk == NativeMethods.VK_RSHIFT || vk == NativeMethods.VK_SHIFT)
                    {
                        if (isKeyDown)
                        {
                            if (!_shiftDown)
                            {
                                if (!ctrl && !alt && !win)
                                {
                                    _shiftDown = true;
                                    _shiftInterrupted = MouseIsDown();
                                    _mousePressesAtShift = CountMousePresses();
                                }
                                else
                                {
                                    _shiftInterrupted = true;
                                }
                            }
                        }
                        else if (isKeyUp)
                        {
                            // Shift+click selects text; it is not a tap.
                            if (_shiftDown && !_shiftInterrupted && _engine.IsEnabled
                                && CountMousePresses() == _mousePressesAtShift)
                            {
                                _engine.ToggleChineseMode();
                            }
                            _shiftDown = false;
                            _shiftInterrupted = false;
                        }
                        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
                    }

                    if (isKeyDown && _shiftDown)
                    {
                        _shiftInterrupted = true;
                    }

                    if (isKeyDown)
                    {
                        _engine.CapsLockOn = NativeMethods.IsToggledOn(NativeMethods.VK_CAPITAL);
                        bool suppress = _engine.HandleKeyDown(vk, ctrl, alt, win, shift);
                        if (suppress)
                        {
                            _suppressedVks.Add(vk);
                            return new IntPtr(1);
                        }
                        _passedVks.Add(vk);
                    }
                }
                catch
                {
                    // Never allow an exception to escape a low-level Windows hook.
                }
            }

            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private struct KBDLLHOOKSTRUCT_Wrapper
        {
            public uint VkCode;
            public uint Flags;
        }

        private static KBDLLHOOKSTRUCT_Wrapper ReadHookStruct(IntPtr lParam)
        {
            NativeMethods.KBDLLHOOKSTRUCT data =
                (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
            KBDLLHOOKSTRUCT_Wrapper w;
            w.VkCode = data.vkCode;
            w.Flags = data.flags;
            return w;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                Uninstall();
                _disposed = true;
            }
        }
    }
}
