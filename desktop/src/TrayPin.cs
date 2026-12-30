// Windows 11 hides a new tray icon behind "^". This asks for T5's to stay on the
// taskbar. The registry values are Windows' own and are not documented, so a
// future Windows may ignore them; then the icon just stays where Windows put it.
#if HOME
using System;
using System.IO;
using Microsoft.Win32;

namespace T5InputDesktop
{
    // The installer's last page asks whether to show the tutorial, and leaves the
    // answer in this file.
    public static class SetupChoice
    {
        public const string FileName = "guide-choice";

        public static void Apply(AppSettings settings, string folder)
        {
            try
            {
                string path = Path.Combine(folder, FileName);
                if (File.Exists(path))
                {
                    settings.GuideSeen = File.ReadAllText(path).Trim() == "0";
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // Without the answer, the tutorial shows once as usual.
            }
        }
    }

    public static class TrayPin
    {
        public const string NotifyIconSettings = @"Control Panel\NotifyIconSettings";

        // False until Windows has made an entry for this program's icon.
        public static bool Promote(string rootPath, string exePath)
        {
            // Windows writes "Program Files" as a folder ID, so compare the end of the path.
            string[] parts = exePath.Split(new char[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return false;
            }
            string tail = "\\" + parts[parts.Length - 2] + "\\" + parts[parts.Length - 1];

            bool found = false;
            try
            {
                using (RegistryKey root = Registry.CurrentUser.OpenSubKey(rootPath))
                {
                    if (root == null)
                    {
                        return false;
                    }
                    foreach (string name in root.GetSubKeyNames())
                    {
                        using (RegistryKey icon = root.OpenSubKey(name, true))
                        {
                            string path = icon == null ? null : icon.GetValue("ExecutablePath") as string;
                            if (path != null && path.EndsWith(tail, StringComparison.OrdinalIgnoreCase))
                            {
                                icon.SetValue("IsPromoted", 1, RegistryValueKind.DWord);
                                found = true;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                return false; // only a convenience: never stop T5 over it
            }
            return found;
        }
    }
}
#endif
