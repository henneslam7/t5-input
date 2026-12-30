// What installing and removing the home edition does to the computer.
// The program files travel inside this exe as the resource "payload.zip".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace T5Setup
{
    public static class Installer
    {
        // Language and the text service's IDs; the same as in home/T5Ids.h.
        public const string Tip = "0C04:{6F0B8A4E-2C1D-4B7A-9A53-1E7D4C882B91}{B3D2E917-58A4-4F0C-863E-7A15C9D0642F}";
        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "T5InputHome";
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\T5InputHome";
        private const uint RemoveTip = 1;          // ILOT_UNINSTALL
        private const int DeleteAtRestart = 4;     // MOVEFILE_DELAY_UNTIL_REBOOT

        [DllImport("input.dll", CharSet = CharSet.Unicode)]
        private static extern bool InstallLayoutOrTip(string layoutOrTip, uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string from, string to, int flags);

        public static string Target
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "T5Input"); }
        }

        public static string AppPath
        {
            get { return Path.Combine(Target, "T5Input.exe"); }
        }

        private static string StartMenu
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms); }
        }

        private static string Shortcut
        {
            get { return Path.Combine(StartMenu, "T5 筆畫輸入法.lnk"); }
        }

        public static bool IsInstalled
        {
            get { return File.Exists(Path.Combine(Target, "t5tsf64.dll")); }
        }

        // Returns a note for the user when a step needs finishing by hand.
        public static string Install(Action<int, string> report)
        {
            report(5, "正在準備…");
            StopApp();
            Directory.CreateDirectory(Target);
            foreach (string old in Directory.GetFiles(Target, "*.old"))
            {
                TryDelete(old);
            }
            // Files that are in use cannot be overwritten, but can be renamed.
            foreach (string dll in Directory.GetFiles(Target, "*.dll"))
            {
                SetAside(dll);
            }
            if (File.Exists(AppPath))
            {
                SetAside(AppPath);
            }

            report(20, "正在複製檔案…");
            Extract();

            report(55, "正在註冊輸入法…");
            Register("t5tsf64.dll", Environment.SystemDirectory, false);
            Register("t5tsf32.dll", Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), false);

            report(75, "正在建立捷徑…");
            using (RegistryKey run = Registry.LocalMachine.CreateSubKey(RunKey))
            {
                run.SetValue(RunName, "\"" + AppPath + "\" --background");
            }
            CreateShortcut();
            AddToAppsList();

            report(90, "正在加入輸入法清單…");
            string note = null;
            if (!InstallLayoutOrTip(Tip, 0))
            {
                note = "未能自動加入輸入法清單。請到「設定」→「時間與語言」→「語言與地區」→ 中文（香港）→「語言選項」新增「T5 筆畫輸入法」。";
            }
            report(100, "完成");
            return note;
        }

        public static void Uninstall(Action<int, string> report)
        {
            report(10, "正在從輸入法清單移除…");
            InstallLayoutOrTip(Tip, RemoveTip);

            report(35, "正在取消註冊輸入法…");
            if (File.Exists(Path.Combine(Target, "t5tsf64.dll")))
            {
                Register("t5tsf64.dll", Environment.SystemDirectory, true);
            }
            if (File.Exists(Path.Combine(Target, "t5tsf32.dll")))
            {
                Register("t5tsf32.dll", Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), true);
            }
            StopApp();

            report(60, "正在移除捷徑及設定…");
            using (RegistryKey run = Registry.LocalMachine.OpenSubKey(RunKey, true))
            {
                if (run != null) run.DeleteValue(RunName, false);
            }
            TryDelete(Shortcut);
            Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);

            report(80, "正在刪除檔案…");
            if (Directory.Exists(Target))
            {
                foreach (string file in Directory.GetFiles(Target, "*", SearchOption.AllDirectories))
                {
                    // This program and DLLs still loaded elsewhere go at the next restart.
                    if (!TryDelete(file)) SetAside(file);
                }
                RemoveFolder(Path.Combine(Target, "t5-data"));
                RemoveFolder(Target);
            }
            report(100, "完成");
        }

        // Read, and removed, by T5 the next time the user opens it.
        public static void ChooseTutorial(bool show)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "T5Input");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "guide-choice"), show ? "1" : "0");
            }
            catch (Exception)
            {
                // Without it, the tutorial shows once as usual.
            }
        }

        private static void StopApp()
        {
            foreach (Process p in Process.GetProcessesByName("T5Input"))
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(5000);
                }
                catch (Exception)
                {
                    // Already closing, or another user's: the files are renamed anyway.
                }
            }
        }

        private static void Extract()
        {
            string root = Path.GetFullPath(Target) + Path.DirectorySeparatorChar;
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (ZipArchive zip = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                    string path = Path.GetFullPath(Path.Combine(Target, relative));
                    if (entry.Name.Length == 0 || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (Stream from = entry.Open())
                    using (FileStream to = new FileStream(path, FileMode.Create, FileAccess.Write))
                    {
                        from.CopyTo(to);
                    }
                }
            }
        }

        private static void Register(string dll, string system, bool off)
        {
            ProcessStartInfo info = new ProcessStartInfo(Path.Combine(system, "regsvr32.exe"),
                "/s " + (off ? "/u " : "") + "\"" + Path.Combine(Target, dll) + "\"");
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            using (Process p = Process.Start(info))
            {
                p.WaitForExit();
                if (p.ExitCode != 0 && !off)
                {
                    throw new InvalidOperationException("註冊 " + dll + " 失敗（代碼 " + p.ExitCode + "）");
                }
            }
        }

        private static void CreateShortcut()
        {
            // WScript.Shell cannot save a Chinese file name on every system, so rename after.
            string plain = Path.Combine(StartMenu, "T5Input.lnk");
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { plain });
            Type linkType = link.GetType();
            linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { AppPath });
            linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Target });
            linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            TryDelete(Shortcut);
            File.Move(plain, Shortcut);
        }

        // Lists T5 under Windows Settings > Apps, so it can be removed from there.
        private static void AddToAppsList()
        {
            string setup = Path.Combine(Target, "T5Setup.exe");
            string self = Application.ExecutablePath;
            if (!string.Equals(Path.GetFullPath(self), setup, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(self, setup, true);
            }
            long bytes = 0;
            foreach (string file in Directory.GetFiles(Target, "*", SearchOption.AllDirectories))
            {
                bytes += new FileInfo(file).Length;
            }
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", "T5 筆畫輸入法（家用版）");
                key.SetValue("DisplayVersion", Application.ProductVersion);
                key.SetValue("Publisher", "henneslam7");
                key.SetValue("URLInfoAbout", "https://github.com/henneslam7/t5-input");
                key.SetValue("InstallLocation", Target);
                key.SetValue("DisplayIcon", AppPath);
                key.SetValue("UninstallString", "\"" + setup + "\" /uninstall");
                key.SetValue("QuietUninstallString", "\"" + setup + "\" /uninstall /quiet");
                key.SetValue("EstimatedSize", (int)(bytes / 1024), RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static bool TryDelete(string path)
        {
            try
            {
                File.Delete(path);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Renames a file that is in use and has Windows delete it at the next restart.
        // Under its new name, a later install is not touched.
        private static void SetAside(string path)
        {
            string old = path + "." + DateTime.UtcNow.Ticks + ".old";
            File.Move(path, old);
            if (!TryDelete(old))
            {
                MoveFileEx(old, null, DeleteAtRestart);
            }
        }

        private static void RemoveFolder(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }
            try
            {
                Directory.Delete(path);
            }
            catch (IOException)
            {
                MoveFileEx(path, null, DeleteAtRestart); // only removed if empty by then
            }
        }
    }
}
