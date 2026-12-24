using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace T5InputDesktop
{
    internal static class Program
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

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("T5 筆畫輸入法已經喺右下角系統列運行中。", "T5 筆畫輸入法",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }

                NativeMethods.EnableDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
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

        private static int RunSelfTest(string logPath)
        {
            StringBuilder log = new StringBuilder();
            int passed = 0;
            int failed = 0;

            string tempDir = Path.Combine(Path.GetTempPath(), "t5_selftest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            if (string.IsNullOrEmpty(logPath))
            {
                string defaultDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "t5-data");
                Directory.CreateDirectory(defaultDir);
                logPath = Path.Combine(defaultDir, "selftest.log");
            }

            try
            {
                // 1. ParseStrokeDict
                string strokeSample = "# comment\nname: stroke\n係\tpspzznzpn\n我\tphhzn\n𡃁\tszhzh\nbad\t123\n";
                List<KeyValuePair<string, string>> strokeParsed = DictManager.ParseStrokeDict(strokeSample);
                Assert(strokeParsed.Count == 3, "ParseStrokeDict count == 3", ref passed, ref failed, log);
                Assert(strokeParsed[0].Key == "係" && strokeParsed[0].Value == "323554534", "ParseStrokeDict maps 係 correctly", ref passed, ref failed, log);
                Assert(strokeParsed[2].Key == "𡃁" && strokeParsed[2].Value == "25151", "ParseStrokeDict preserves surrogate pair 𡃁", ref passed, ref failed, log);

                // 2. ParseCantoneseChars & IsKeptCharacter
                string charsSample = "# hdr\n我\tngo5\t10%\n係\thai6\n𡃁\tleng1\n";
                Dictionary<string, string> jyutMap = DictManager.ParseCantoneseChars(charsSample);
                Assert(jyutMap.Count == 3 && jyutMap["我"] == "ngo5" && jyutMap["𡃁"] == "leng1", "ParseCantoneseChars handles BMP & surrogate pairs", ref passed, ref failed, log);
                Assert(DictManager.IsKeptCharacter("係", jyutMap), "IsKeptCharacter keeps CJK BMP", ref passed, ref failed, log);
                Assert(DictManager.IsKeptCharacter("𡃁", jyutMap), "IsKeptCharacter keeps canto-listed surrogate", ref passed, ref failed, log);
                Assert(!DictManager.IsKeptCharacter("𠀀", jyutMap), "IsKeptCharacter filters unlisted Ext-B char", ref passed, ref failed, log);

                // 3. ParseCantoneseWords & ParseEssay & BuildAssociationIndex
                List<string> cantoWords = DictManager.ParseCantoneseWords("我哋\tngo5 dei6\n佢哋\tkeoi5 dei6\n我們\tngo5 mun4\n");
                Dictionary<string, int> charFreq;
                List<KeyValuePair<string, int>> phrases;
                DictManager.ParseEssay("我\t5000\n我們\t479209\n我的\t200000\n們好\t900\n", out charFreq, out phrases);
                Assert(charFreq["我"] == 5000 && phrases.Count == 3, "ParseEssay splits single chars and phrases", ref passed, ref failed, log);

                Dictionary<string, List<AssocEntry>> assoc = DictManager.BuildAssociationIndex(phrases, cantoWords);
                Assert(assoc["我"].Count == 3, "Assoc deduplicates 我們 between essay and canto", ref passed, ref failed, log);
                Assert(assoc["我"][0].Word == "我們" && assoc["我"][0].Source == "essay", "Assoc ranks essay by freq first", ref passed, ref failed, log);
                Assert(assoc["我"][2].Word == "我哋" && assoc["我"][2].Source == "canto", "Assoc appends canto phrase 我哋", ref passed, ref failed, log);

                // 4. Trie lookup, wildcard, ranking, custom word override & JSON import
                DictManager dm = new DictManager(tempDir);
                List<DictEntry> seed = new List<DictEntry>();
                seed.Add(new DictEntry("一", "1", 500, "jat1"));
                seed.Add(new DictEntry("十", "12", 400, "sap6"));
                seed.Add(new DictEntry("工", "121", 300, "gung1"));
                seed.Add(new DictEntry("我", "3121534", 5000, "ngo5"));
                seed.Add(new DictEntry("𡃁", "25151", 10, "leng1"));
                seed.Add(new DictEntry("一", "1", 500, "jat1")); // duplicate char test
                dm.SetDictionaryInMemory(seed, assoc, new DictMeta());

                List<DictEntry> r1 = dm.LookupAndRank("1", 10);
                Assert(r1.Count == 3 && r1[0].Char == "一" && r1[1].Char == "十", "Exact match ranked before prefix & deduped", ref passed, ref failed, log);
                List<DictEntry> rWild = dm.LookupAndRank("161", 10);
                Assert(rWild.Count == 1 && rWild[0].Char == "工", "Wildcard 6 matches any stroke", ref passed, ref failed, log);

                Assert(dm.AddUserWord("自", "123", "zi6"), "AddUserWord accepts valid char & code", ref passed, ref failed, log);
                Assert(!dm.AddUserWord("字", "999", ""), "AddUserWord rejects invalid digits", ref passed, ref failed, log);
                int imported = dm.ImportUserDictJson("[{\"char\":\"訂\",\"code\":\"1234\",\"jyutping\":\"ding6\"}]");
                Assert(imported == 1 && dm.UserWordCount == 2, "ImportUserDictJson imports JSON array", ref passed, ref failed, log);

                // 5. Persistence round-trip
                DictMeta sampleMeta = new DictMeta();
                sampleMeta.CharCount = 5;
                sampleMeta.EntryCount = seed.Count;
                sampleMeta.UpdatedAt = DateTime.UtcNow.ToString("o");
                dm.SaveDictionaryToDisk(seed, assoc, sampleMeta);

                DictManager dm2 = new DictManager(tempDir);
                dm2.LoadAllFromDisk();
                Assert(dm2.DictEntryCount == seed.Count && dm2.UserWordCount == 2, "Disk save/load round-trip preserves dict & user words", ref passed, ref failed, log);
                Assert(!dm2.NeedsWeeklyRefresh(), "Fresh meta does not trigger weekly refresh", ref passed, ref failed, log);

                // 6. InputEngine state machine
                InputEngine eng = new InputEngine(dm2);
                List<string> committed = new List<string>();
                eng.CommitText += delegate(string s) { committed.Add(s); };

                // Type U (1) -> buffer "1", candidate 一
                Assert(eng.HandleKeyDown(0x55, false, false, false, false), "U intercepted in Chinese mode", ref passed, ref failed, log);
                Assert(eng.InputBuffer == "1" && eng.Candidates[0].Char == "一", "Buffer=1 shows 一 first", ref passed, ref failed, log);
                // Press I (2) -> "12", Backspace -> "1", Esc -> ""
                eng.HandleKeyDown(0x49, false, false, false, false);
                Assert(eng.InputBuffer == "12", "Buffer appends stroke to 12", ref passed, ref failed, log);
                eng.HandleKeyDown(NativeMethods.VK_BACK, false, false, false, false);
                Assert(eng.InputBuffer == "1", "Backspace pops stroke back to 1", ref passed, ref failed, log);
                eng.HandleKeyDown(NativeMethods.VK_ESCAPE, false, false, false, false);
                Assert(eng.InputBuffer == "", "Esc clears buffer", ref passed, ref failed, log);

                // Commit 我 and chain related word 我們 -> 們好
                eng.HandleKeyDown(0x4F, false, false, false, false); // 3
                eng.HandleKeyDown(0x55, false, false, false, false); // 1
                eng.HandleKeyDown(NativeMethods.VK_SPACE, false, false, false, false);
                Assert(committed.Count == 1 && committed[0] == "我", "Space commits 我", ref passed, ref failed, log);
                Assert(eng.RelatedWords.Count == 3 && eng.RelatedWords[0].Word == "我們", "Related bar populates after committing 我", ref passed, ref failed, log);

                // Press '1' to pick 我們 -> commits "們" and chains "們好"
                Assert(eng.HandleKeyDown(0x31, false, false, false, false), "Digit 1 intercepted for related word", ref passed, ref failed, log);
                Assert(committed.Count == 2 && committed[1] == "們", "Related word commits remaining chars 們", ref passed, ref failed, log);
                Assert(eng.RelatedWords.Count == 1 && eng.RelatedWords[0].Word == "們好", "Related bar chains to 們好", ref passed, ref failed, log);

                // Pressing ordinary letter clears related bar and passes through
                Assert(!eng.HandleKeyDown(0x41, false, false, false, false), "Letter A clears related bar and passes through", ref passed, ref failed, log);
                Assert(eng.RelatedWords.Count == 0, "Related bar cleared on pass-through key", ref passed, ref failed, log);

                // Mode toggle passes keys through in EN mode
                eng.ToggleChineseMode();
                Assert(!eng.HandleKeyDown(0x55, false, false, false, false), "U passes through in EN mode", ref passed, ref failed, log);

                // Wildcard L (6) & surrogate pair 𡃁 commit
                eng.ToggleChineseMode();
                eng.HandleKeyDown(0x49, false, false, false, false); // 2
                eng.HandleKeyDown(0x4B, false, false, false, false); // 5
                eng.HandleKeyDown(0x55, false, false, false, false); // 1
                eng.HandleKeyDown(0x4C, false, false, false, false); // 6 (*)
                eng.HandleKeyDown(0x55, false, false, false, false); // 1
                eng.HandleKeyDown(NativeMethods.VK_RETURN, false, false, false, false);
                Assert(committed.Count == 3 && committed[2] == "𡃁", "Wildcard + Enter commits surrogate pair 𡃁", ref passed, ref failed, log);

                // Struct size check on 64-bit Windows
                int inputSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT));
                Assert(IntPtr.Size == 8 ? inputSize == 40 : inputSize == 28, "SendInput INPUT struct size matches ABI (" + inputSize + ")", ref passed, ref failed, log);

                // 7. Full-width Chinese punctuation & punctuation picker tests
                List<string> punctOut = new List<string>();
                InputEngine peng = new InputEngine(dm2);
                peng.CommitText += delegate(string s) { punctOut.Add(s); };
                dm2.Settings.FullWidthPunctuation = true;

                // Unshifted direct punctuation
                Assert(peng.HandleKeyDown(0xBC, false, false, false, false), ", intercepted", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(0xBE, false, false, false, false), ". intercepted", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(0xDB, false, false, false, false), "[ intercepted", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(0xDD, false, false, false, false), "] intercepted", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(0xDC, false, false, false, false), "\\ intercepted", ref passed, ref failed, log);
                Assert(string.Join("", punctOut.ToArray()) == "，。「」、", "Unshifted full-width punctuation matches ，。「」、", ref passed, ref failed, log);

                // Shifted direct punctuation + alternating double quotes
                punctOut.Clear();
                peng.HandleKeyDown(0xBF, false, false, false, true); // ?
                peng.HandleKeyDown(0x31, false, false, false, true); // !
                peng.HandleKeyDown(0xBA, false, false, false, true); // :
                peng.HandleKeyDown(0x39, false, false, false, true); // (
                peng.HandleKeyDown(0x30, false, false, false, true); // )
                peng.HandleKeyDown(0xDE, false, false, false, true); // “
                peng.HandleKeyDown(0xDE, false, false, false, true); // ”
                Assert(string.Join("", punctOut.ToArray()) == "？！：（）“”", "Shifted full-width punctuation & alternating quotes match", ref passed, ref failed, log);

                // Mid-composition auto-commit + punctuation
                punctOut.Clear();
                peng.HandleKeyDown(0x55, false, false, false, false); // U -> 一
                peng.HandleKeyDown(0xBC, false, false, false, false); // , -> auto-commit 一，
                Assert(punctOut.Count == 1 && punctOut[0] == "一，" && peng.InputBuffer == "", "Mid-composition auto-commits candidate before punctuation", ref passed, ref failed, log);

                // Backtick punctuation picker + PgDn + digit select
                punctOut.Clear();
                Assert(peng.HandleKeyDown(0xC0, false, false, false, false) && peng.IsPunctuationMode, "Backtick opens punctuation picker", ref passed, ref failed, log);
                peng.HandleKeyDown(NativeMethods.VK_NEXT, false, false, false, false); // Page 2
                peng.HandleKeyDown(0x31, false, false, false, false); // 1 -> （
                Assert(punctOut.Count == 1 && punctOut[0] == "（" && !peng.IsPunctuationMode, "Punctuation picker PgDn + 1 commits （ and closes", ref passed, ref failed, log);

                // Disabled FullWidthPunctuation passes , through
                dm2.Settings.FullWidthPunctuation = false;
                Assert(!peng.HandleKeyDown(0xBC, false, false, false, false), "Disabled FullWidthPunctuation passes , through", ref passed, ref failed, log);
                dm2.Settings.FullWidthPunctuation = true;

                // 8. Emoji picker cycling (backtick & Tab) and emoji commit
                punctOut.Clear();
                Assert(peng.HandleKeyDown(0xC0, false, false, false, false) && peng.IsPunctuationMode, "First backtick opens punctuation picker", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(0xC0, false, false, false, false) && peng.IsEmojiMode && peng.Candidates.Count == 54, "Second backtick cycles to 54-emoji picker", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(NativeMethods.VK_TAB, false, false, false, false) && peng.IsPunctuationMode, "Tab toggles back to punctuation picker", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(NativeMethods.VK_TAB, false, false, false, false) && peng.IsEmojiMode, "Tab toggles back to emoji picker", ref passed, ref failed, log);
                Assert(peng.HandleKeyDown(0x31, false, false, false, false), "Digit 1 selects emoji", ref passed, ref failed, log);
                Assert(punctOut.Count == 1 && punctOut[0] == "😂" && !peng.IsPickerOpen, "Emoji 1 commits 😂 and closes picker", ref passed, ref failed, log);

                // Third backtick closes emoji picker cleanly
                peng.HandleKeyDown(0xC0, false, false, false, false); // Punct
                peng.HandleKeyDown(0xC0, false, false, false, false); // Emoji
                Assert(peng.HandleKeyDown(0xC0, false, false, false, false) && !peng.IsPickerOpen, "Third backtick closes picker cleanly", ref passed, ref failed, log);
            }
            catch (Exception ex)
            {
                failed++;
                log.AppendLine("EXCEPTION: " + ex.ToString());
            }
            finally
            {
                try
                {
                    if (Directory.Exists(tempDir))
                    {
                        Directory.Delete(tempDir, true);
                    }
                }
                catch
                {
                }
            }

            log.AppendLine(string.Format("SUMMARY: {0} passed, {1} failed", passed, failed));
            File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));
            return failed == 0 ? 0 : 1;
        }

        private static void Assert(bool condition, string name, ref int passed, ref int failed, StringBuilder log)
        {
            if (condition)
            {
                passed++;
                log.AppendLine("PASS: " + name);
            }
            else
            {
                failed++;
                log.AppendLine("FAIL: " + name);
            }
        }
    }
}
