using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace T5InputDesktop
{
    internal static partial class Program
    {
        // Shared by both editions, so only one of them handles the keys at a time.
        private const string MutexName = "Local\\T5InputDesktop_SingleInstance";
        // Held by the home edition as well, so we can say which one is running.
        private const string HomeMutexName = "Local\\T5InputDesktop_Home";
#if HOME
        internal const string EditionName = "家用版";
#else
        internal const string EditionName = "公司版";
#endif

        [STAThread]
        private static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            if (args != null && args.Length > 0)
            {
                string mode = args[0].ToLowerInvariant();
                if (mode == "--self-test")
                {
                    string logPath = args.Length > 1 ? args[1] : null;
                    return RunSelfTest(logPath);
                }
                if (mode == "--download-dict")
                {
                    string logPath = args.Length > 1 ? args[1] : null;
                    return RunDownloadDict(logPath);
                }
            }

            NativeMethods.EnableDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    if (args != null && args.Length > 0 && args[0] == "--background")
                    {
                        return 0; // started again by the text service or at sign-in
                    }
                    DictManager settingsOnly = new DictManager();
                    settingsOnly.LoadSettings();
                    Mutex home;
                    bool homeRunning = Mutex.TryOpenExisting(HomeMutexName, out home);
                    if (homeRunning)
                    {
                        home.Dispose();
                    }
                    string running = homeRunning ? "家用版" : "公司版";
                    string message = "T5 " + running + "已在右下角系統列執行中。";
                    if (running != EditionName)
                    {
                        message += "\n所以" + EditionName + "未有啟動。請先在系統列的 T5 圖示按右鍵選「結束」，再開啟一次。";
                    }
                    ThemedDialog.Tell(null, settingsOnly.Settings, message);
                    return 0;
                }

#if HOME
                using (new Mutex(false, HomeMutexName))
#endif
                {
                    // Someone opening T5 themselves, not Windows starting it at sign-in.
                    bool byPerson = args == null || args.Length == 0;
                    Application.Run(new TrayAppContext(byPerson));
                }
            }
            return 0;
        }

        private static int RunDownloadDict(string logPath)
        {
            StringBuilder log = new StringBuilder();
            DictManager dm = new DictManager();
            if (string.IsNullOrEmpty(logPath))
            {
                logPath = Path.Combine(dm.DataDir, "download.log");
            }

            try
            {
                DictMeta meta = dm.RefreshDictionaryAsync(delegate(string msg)
                {
                    log.AppendLine(msg);
                }).GetAwaiter().GetResult();

                if (meta == null || meta.EntryCount <= 0 || meta.CharCount <= 0)
                {
                    log.AppendLine("FAIL: Downloaded dictionary is empty.");
                    File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
                    return 1;
                }

                log.AppendLine("OK: " + meta.CharCount + " chars, " + meta.EntryCount + " entries, "
                    + meta.JyutpingMatched + " jyutping, " + meta.AssocLeadCount + " assoc leads.");
                File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                log.AppendLine("ERROR: " + ex.ToString());
                File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
                return 1;
            }
        }
    }
}
