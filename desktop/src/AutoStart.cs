// Portable edition only: an opt-in "start T5 when I sign in" entry for this user.
// Needs no administrator rights. The home edition's installer does its own.
#if !HOME
using System;
using Microsoft.Win32;

namespace T5InputDesktop
{
    public static class AutoStart
    {
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "T5InputPortable";

        public static bool IsOn(string keyPath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath))
                {
                    return key != null && key.GetValue(Name) != null;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        // False when Windows would not let us change it.
        public static bool Set(string keyPath, bool on, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
                {
                    // --background: start quietly, without the tutorial.
                    if (on) key.SetValue(Name, "\"" + exePath + "\" --background");
                    else key.DeleteValue(Name, false);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // The folder may have been moved since the option was ticked.
        public static void Refresh(string keyPath, string exePath)
        {
            if (IsOn(keyPath))
            {
                Set(keyPath, true, exePath);
            }
        }
    }
}
#endif
