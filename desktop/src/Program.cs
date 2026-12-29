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
        private const string MutexName = "Local\\T5InputDesktop_SingleInstance";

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
                    ThemedDialog.Tell(null, settingsOnly.Settings, "T5 筆畫輸入法已在右下角系統列執行中。");
                    return 0;
                }

                Application.Run(new TrayAppContext());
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
