using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace T5InputDesktop
{
    // Run with: T5Input.exe --self-test [log file]
    internal static partial class Program
    {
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
                List<KeyValuePair<string, int>> noSpoken = new List<KeyValuePair<string, int>>();
                Dictionary<string, int> charFreq;
                List<KeyValuePair<string, int>> phrases;
                DictManager.ParseEssay("我\t5000\n我們\t479209\n我的\t200000\n們好\t900\n", out charFreq, out phrases);
                Assert(charFreq["我"] == 5000 && phrases.Count == 3, "ParseEssay splits single chars and phrases", ref passed, ref failed, log);

                Dictionary<string, List<AssocEntry>> assoc = DictManager.BuildAssociationIndex(phrases, noSpoken, cantoWords, charFreq);
                Assert(assoc["我"].Count == 3, "Assoc deduplicates 我們 between written and word list", ref passed, ref failed, log);
                Assert(assoc["我"][0].Source == "dict" && assoc["我"][2].Word == "我的", "Word-list words come before written-only words", ref passed, ref failed, log);

                // Spoken frequency leads; dictionary-only words keep two places
                List<KeyValuePair<string, int>> spoken = new List<KeyValuePair<string, int>>();
                for (int k = 0; k < 20; k++)
                {
                    spoken.Add(new KeyValuePair<string, int>("我" + (char)('甲' + k), 1000 - k));
                }
                Dictionary<string, List<AssocEntry>> crowded = DictManager.BuildAssociationIndex(phrases, spoken, cantoWords, charFreq);
                Assert(crowded["我"].FindIndex(delegate(AssocEntry e) { return e.Word == "我哋"; }) >= 2
                    && crowded["我"].FindIndex(delegate(AssocEntry e) { return e.Word == "我哋"; }) < InputEngine.PageSize,
                    "我哋 stays on the bar even with many frequent words", ref passed, ref failed, log);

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
                sampleMeta.FormatVersion = DictManager.FormatVersion;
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

                RunRegressionTests(Path.Combine(tempDir, "v11"), ref passed, ref failed, log);
                RunColourTests(ref passed, ref failed, log);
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

#if HOME
        private static TipRequest Request(int type, int vk, int mods)
        {
            TipRequest request = new TipRequest();
            request.Type = type;
            request.Vk = vk;
            request.Mods = mods;
            return request;
        }
#endif

        private static void Press(InputEngine engine, params int[] keys)
        {
            foreach (int key in keys)
            {
                engine.HandleKeyDown(key, false, false, false, false);
            }
        }

        private static void RunColourTests(ref int passed, ref int failed, StringBuilder log)
        {
            List<string> unreadable = new List<string>();
            for (int r = 0; r <= 255; r += 15)
            {
                for (int g = 0; g <= 255; g += 15)
                {
                    for (int b = 0; b <= 255; b += 15)
                    {
                        Theme t = Theme.FromPanel(System.Drawing.Color.FromArgb(r, g, b));
                        bool ok = Theme.Contrast(t.Text, t.Surface) >= 4.5 && Theme.Contrast(t.Text, t.Header) >= 4.5
                            && Theme.Contrast(t.Text, t.Chip) >= 4.5 && Theme.Contrast(t.Text, t.Hover) >= 4.5
                            && Theme.Contrast(t.Muted, t.Surface) >= 4.5 && Theme.Contrast(t.Muted, t.Header) >= 4.0
                            && Theme.Contrast(t.OnAccent, t.Accent) >= 4.5 && Theme.Contrast(t.Accent, t.Surface) >= 2.0;
                        if (!ok)
                        {
                            unreadable.Add(string.Format("#{0:X2}{1:X2}{2:X2}", r, g, b));
                        }
                    }
                }
            }
            Assert(unreadable.Count == 0, "Any panel colour stays readable " + string.Join(" ", unreadable.GetRange(0, Math.Min(8, unreadable.Count)).ToArray()), ref passed, ref failed, log);

            AppSettings s = new AppSettings();
            s.Theme = Theme.CustomSetting;
            s.PanelColor = 0x1E3A2F;
            Assert(Theme.Resolve(s).Surface.ToArgb() == Theme.FromRgb(0x1E3A2F).ToArgb(), "Chosen panel colour is used", ref passed, ref failed, log);

            AppSettings a = new AppSettings();
            a.Theme = 1;
            System.Drawing.Color usualRed = Theme.Dark.Accent;
            bool labelsReadable = true;
            bool marksVisible = true;
            for (int rgb = 0; rgb <= 0xFFFFFF; rgb += 0x040B17)
            {
                a.AccentColor = rgb;
                Theme t = Theme.Resolve(a);
                labelsReadable &= t.Accent.ToArgb() == Theme.FromRgb(rgb).ToArgb() && Theme.Contrast(t.OnAccent, t.Accent) >= 4.5;
                marksVisible &= Theme.Contrast(t.Mark, t.Surface) >= 2.0;
            }
            Assert(labelsReadable, "Chosen highlight colour is used and its text stays readable", ref passed, ref failed, log);
            Assert(marksVisible, "Marks stay visible with any highlight colour", ref passed, ref failed, log);
            Assert(Theme.Dark.Accent == usualRed, "Built-in themes are not changed by a custom highlight", ref passed, ref failed, log);
        }

        private static void RunRegressionTests(string dir, ref int passed, ref int failed, StringBuilder log)
        {
            // Pronunciation: highest weight wins, ties go to the reading used in words
            Dictionary<string, List<string>> readings = DictManager.ParseCantoneseReadings(
                "會\tkui2\t0%\n會\twui2\t3%\n會\twui5\t5%\n會\twui6\t5%\n樂\tlok3\t0%\n樂\tlok6\n");
            Dictionary<string, int> wordFreq = new Dictionary<string, int>();
            wordFreq["機會"] = 900;
            Dictionary<string, string> picked = DictManager.PickReadings(readings, "機會\tgei1 wui6\n", wordFreq);
            Assert(picked["會"] == "wui6" && picked["樂"] == "lok6", "Jyutping skips rare readings (會 wui6, 樂 lok6)", ref passed, ref failed, log);

            DictManager dm = new DictManager(dir);
            DictSources src = new DictSources();
            src.Stroke = "一\th\n二\thh\n三\thhh\n大\thpn\n家\tnnzhpp\n好\tzhp\n香\tphspn\n港\tnnhss\n人\tpn\n";
            src.Chars = "一\tjat1\n大\tdaai6\n家\tgaa1\n香\thoeng1\n港\tgong2\n人\tjan4\n";
            src.Words = "大家\tdaai6 gaa1\n";
            src.SpokenFreq = "一\t900\n二\t500\n三\t400\n大\t800\n大家\t700\n香\t300\n港\t300\n香港人\t600\n港口\t900\n";
            src.WrittenFreq = "人\t1000\n大學\t50\n";
            DictMeta meta = dm.InstallDictionary(src, null);
            Assert(meta.FormatVersion == DictManager.FormatVersion && !dm.NeedsWeeklyRefresh(), "Complete download installs", ref passed, ref failed, log);

            // A failed or garbage download keeps the old dictionary
            int before = dm.DictEntryCount;
            bool threw = false;
            src.SpokenFreq = "<html>blocked by proxy</html>";
            try { dm.InstallDictionary(src, null); }
            catch (InvalidDataException) { threw = true; }
            DictManager reloaded = new DictManager(dir);
            reloaded.LoadAllFromDisk();
            Assert(threw && reloaded.DictEntryCount == before && reloaded.EntriesFor("一")[0].Freq == 900,
                "Failed download never overwrites a good dictionary", ref passed, ref failed, log);

            // Your own word ranks above more frequent characters
            dm.AddUserWord("三", "111", "");
            List<DictEntry> ranked = dm.LookupAndRank("11", 9);
            Assert(ranked[0].Char == "二" && ranked[1].Char == "三", "Exact match first, then your own words", ref passed, ref failed, log);
            ranked = dm.LookupAndRank("1", 9);
            Assert(ranked[0].Char == "一" && ranked[1].Char == "三", "Own word beats frequency among longer matches", ref passed, ref failed, log);
            dm.RemoveUserWord(0);

            DateTime now = new DateTime(2030, 1, 1);
            InputEngine engine = new InputEngine(dm);
            engine.Clock = delegate { return now; };
            List<string> typed = new List<string>();
            engine.CommitText += delegate(string s) { typed.Add(s); };

            // Numbers are only captured while the suggestions are fresh
            Press(engine, 0x55, 0x4F, 0x4A, 0x20); // 大
            Assert(typed.Count == 1 && typed[0] == "大" && engine.RelatedWords.Count > 0, "Suggestions appear after 大", ref passed, ref failed, log);
            now = now.AddSeconds(InputEngine.RelatedSeconds + 1);
            engine.ExpireIfIdle();
            Assert(engine.RelatedWords.Count == 0 && !engine.HandleKeyDown(0x31, false, false, false, false), "After a pause, 1 types a number", ref passed, ref failed, log);
            Press(engine, 0x55, 0x4F, 0x4A, 0x20);
            engine.ResetTransientState(); // what a mouse click elsewhere does
            Assert(!engine.HandleKeyDown(0x31, false, false, false, false), "After a click elsewhere, 1 types a number", ref passed, ref failed, log);
            dm.Settings.RelatedNumberKeys = false;
            Press(engine, 0x55, 0x4F, 0x4A, 0x20);
            Assert(!engine.HandleKeyDown(0x31, false, false, false, false), "Number keys for suggestions can be turned off", ref passed, ref failed, log);
            dm.Settings.RelatedNumberKeys = true;

            // Caps Lock
            engine.CapsLockOn = true;
            Assert(!engine.HandleKeyDown(0x55, false, false, false, false) && engine.InputBuffer == "", "Caps Lock lets letters through", ref passed, ref failed, log);
            engine.CapsLockOn = false;

#if HOME
            // Game mode: paused until asked for, paused again once the chat line is sent
            const int enter = NativeMethods.VK_RETURN, esc = NativeMethods.VK_ESCAPE;
            dm.Settings.GameMode = true;
            InputEngine game = new InputEngine(dm);
            game.SetEnabled(false);
            Assert(!game.HandleKeyDown(0x55, false, false, false, false) && !game.HandleKeyDown(enter, false, false, false, false) && !game.IsEnabled,
                "Game mode: keys go to the game while paused", ref passed, ref failed, log);
            game.SetEnabled(true);
            Press(game, 0x55);
            Assert(game.HandleKeyDown(enter, false, false, false, false) && game.IsEnabled,
                "Game mode: Enter that picks a word does not pause", ref passed, ref failed, log);
            Assert(!game.HandleKeyDown(enter, false, false, false, false) && !game.IsEnabled,
                "Game mode: Enter that sends the line pauses and reaches the game", ref passed, ref failed, log);
            game.SetEnabled(true);
            game.SetChineseMode(false);
            Assert(!game.HandleKeyDown(esc, false, false, false, false) && !game.IsEnabled,
                "Game mode: Esc that closes the chat pauses", ref passed, ref failed, log);
            game.SetEnabled(true);
            Assert(game.IsChineseMode, "Game mode: switching T5 back on starts in Chinese", ref passed, ref failed, log);
            Press(game, 0x55);
            Assert(game.HandleKeyDown(esc, false, false, false, false) && game.IsEnabled && game.InputBuffer == "",
                "Game mode: Esc while composing only clears the strokes", ref passed, ref failed, log);
            dm.Settings.GameMode = false;
            game.HandleKeyDown(enter, false, false, false, false);
            Assert(game.IsEnabled, "Without game mode, Enter never pauses", ref passed, ref failed, log);

            // Keys sent by the text service
            InputEngine served = new InputEngine(dm);
            TipHandler tip = new TipHandler(served);
            List<string> clicked = new List<string>();
            served.CommitText += delegate(string s) { if (!tip.Collect(s)) clicked.Add(s); };
            Assert(tip.Handle(Request(TipHandler.Key, 0x55, 0), false).Eaten, "Text service: a stroke key is taken", ref passed, ref failed, log);
            TipReply sent = tip.Handle(Request(TipHandler.Key, 0x20, 0), false);
            Assert(sent.Eaten && sent.Text == "一" && clicked.Count == 0, "Text service: Space returns the word to type", ref passed, ref failed, log);
            served.ResetTransientState();
            Assert(!tip.Handle(Request(TipHandler.Key, 0x55, TipHandler.Ctrl), false).Eaten, "Text service: Ctrl shortcuts reach the program", ref passed, ref failed, log);
            Assert(!tip.Handle(Request(TipHandler.Key, 0x55, TipHandler.Caps), false).Eaten, "Text service: Caps Lock letters reach the program", ref passed, ref failed, log);
            Assert(!tip.Handle(Request(TipHandler.Key, 0x55, 0), true).Eaten, "Text service: T5 settings keys are left alone", ref passed, ref failed, log);
            tip.Handle(Request(TipHandler.ShiftTap, 0, 0), false);
            Assert(!served.IsChineseMode && !tip.Handle(Request(TipHandler.Key, 0x55, 0), false).Eaten, "Text service: Shift tap switches to English", ref passed, ref failed, log);
            tip.Handle(Request(TipHandler.Toggle, 0, 0), false);
            Assert(!served.IsEnabled, "Text service: Alt+Shift+T pauses", ref passed, ref failed, log);
#else
            // The company edition has no game mode, whatever settings.json says
            dm.Settings.GameMode = true;
            InputEngine office = new InputEngine(dm);
            office.HandleKeyDown(NativeMethods.VK_RETURN, false, false, false, false);
            Assert(office.IsEnabled, "Company edition: Enter never pauses", ref passed, ref failed, log);
            dm.Settings.GameMode = false;
#endif

            // Jyutping: letters without tones, words, and typing on past a word
            src.SpokenFreq = "一\t900\n二\t500\n三\t400\n大\t800\n大家\t700\n香\t300\n港\t300\n香港人\t600\n港口\t900\n";
            dm.InstallDictionary(src, null);
            dm.Learned.Clear();
            Assert(JyutpingIndex.Key("ngo5 dei6") == "ngodei" && JyutpingIndex.Key("a?") == null, "Jyutping keys drop tones", ref passed, ref failed, log);
            dm.Settings.Jyutping = true;
            List<string> said = new List<string>();
            InputEngine jyut = new InputEngine(dm);
            jyut.CommitText += delegate(string s) { said.Add(s); };
            Press(jyut, 0x44, 0x41, 0x41, 0x49); // daai
            Assert(jyut.Candidates.Count > 0 && jyut.Candidates[0].Char == "大" && jyut.Candidates[0].Jyutping == "daai6", "Jyutping: daai offers 大", ref passed, ref failed, log);
            Assert(jyut.Candidates.Exists(delegate(DictEntry e) { return e.Char == "大家"; }), "Jyutping: longer words complete", ref passed, ref failed, log);
            jyut.ResetTransientState();
            Press(jyut, 0x44, 0x41, 0x41, 0x49, 0x47, 0x41, 0x41, 0x20); // daaigaa
            Assert(said.Count == 1 && said[0] == "大家", "Jyutping: daaigaa types 大家", ref passed, ref failed, log);
            jyut.ResetTransientState();
            said.Clear();
            Press(jyut, 0x47, 0x41, 0x41, 0x44, 0x41, 0x41, 0x49, 0x20); // gaadaai: not one word
            Assert(said.Count == 1 && said[0] == "家" && jyut.InputBuffer == "daai", "Jyutping: the rest of the letters stay", ref passed, ref failed, log);
            Press(jyut, 0x20);
            Assert(said.Count == 2 && said[1] == "大" && jyut.InputBuffer == "", "Jyutping: then the next word", ref passed, ref failed, log);
            Assert(!jyut.HandleKeyDown(0x55, true, false, false, false), "Jyutping: Ctrl shortcuts pass", ref passed, ref failed, log);
            jyut.ToggleInputMethod();
            Press(jyut, 0x55);
            Assert(!dm.Settings.Jyutping && jyut.InputBuffer == "1", "Switching back types strokes again", ref passed, ref failed, log);
            DictManager restarted = new DictManager(dir);
            restarted.LoadAllFromDisk();
            Assert(restarted.LookupJyutping("hoeng", 9)[0].Char == "香", "Jyutping index survives a restart", ref passed, ref failed, log);
            dm.Learned.Clear();

#if HOME
            // The installer's "show the tutorial" answer
            string choiceDir = Path.Combine(dir, "choice");
            Directory.CreateDirectory(choiceDir);
            AppSettings chosen = new AppSettings();
            File.WriteAllText(Path.Combine(choiceDir, SetupChoice.FileName), "0");
            SetupChoice.Apply(chosen, choiceDir);
            Assert(chosen.GuideSeen && !File.Exists(Path.Combine(choiceDir, SetupChoice.FileName)), "Setup can skip the tutorial", ref passed, ref failed, log);
            File.WriteAllText(Path.Combine(choiceDir, SetupChoice.FileName), "1");
            SetupChoice.Apply(chosen, choiceDir);
            Assert(!chosen.GuideSeen, "Setup can ask for the tutorial again", ref passed, ref failed, log);

            // Pinning the tray icon, tried on a throwaway registry key
            string pinRoot = @"Software\T5InputSelfTest" + Guid.NewGuid().ToString("N");
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(pinRoot))
            {
                using (Microsoft.Win32.RegistryKey mine = key.CreateSubKey("1"))
                {
                    mine.SetValue("ExecutablePath", "{6D809377}\\T5Input\\T5Input.exe");
                    mine.SetValue("IsPromoted", 0, Microsoft.Win32.RegistryValueKind.DWord);
                }
                using (Microsoft.Win32.RegistryKey theirs = key.CreateSubKey("2"))
                {
                    theirs.SetValue("ExecutablePath", "C:\\Other\\T5Input.exe");
                }
            }
            Assert(TrayPin.Promote(pinRoot, "C:\\Program Files\\T5Input\\T5Input.exe"), "Tray pin finds T5's icon", ref passed, ref failed, log);
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(pinRoot))
            {
                using (Microsoft.Win32.RegistryKey mine = key.OpenSubKey("1"))
                using (Microsoft.Win32.RegistryKey theirs = key.OpenSubKey("2"))
                {
                    Assert(1.Equals(mine.GetValue("IsPromoted")) && theirs.GetValue("IsPromoted") == null,
                        "Tray pin changes only T5's icon", ref passed, ref failed, log);
                }
            }
            Assert(!TrayPin.Promote(pinRoot, "C:\\Nowhere\\T5Input.exe"), "Tray pin waits for an unknown icon", ref passed, ref failed, log);
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(pinRoot, false);
#endif

#if !HOME
            // Start at sign-in, tried on a throwaway registry key
            string runRoot = @"Software\T5InputSelfTest" + Guid.NewGuid().ToString("N");
            Assert(!AutoStart.IsOn(runRoot), "Auto start is off unless chosen", ref passed, ref failed, log);
            AutoStart.Refresh(runRoot, "C:\\old\\T5Input.exe");
            Assert(!AutoStart.IsOn(runRoot), "Starting T5 never turns auto start on", ref passed, ref failed, log);
            AutoStart.Set(runRoot, true, "C:\\old\\T5Input.exe");
            AutoStart.Refresh(runRoot, "C:\\new folder\\T5Input.exe");
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(runRoot))
            {
                Assert("\"C:\\new folder\\T5Input.exe\" --background".Equals(key.GetValue("T5InputPortable")),
                    "Auto start follows a moved folder", ref passed, ref failed, log);
            }
            AutoStart.Set(runRoot, false, null);
            Assert(!AutoStart.IsOn(runRoot), "Auto start can be turned off", ref passed, ref failed, log);
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(runRoot, false);
#endif

            // macOS layout swaps the two letter rows; the numpad stays
            dm.Settings.SwapKeyRows = true;
            InputEngine mac = new InputEngine(dm);
            Press(mac, 0x4A, 0x4B, 0x4C, 0x55, 0x49, 0x4F);
            Assert(mac.InputBuffer == "123456", "Swapped rows: J K L U I O type strokes 1 to 6", ref passed, ref failed, log);
            mac.ResetTransientState();
            Press(mac, 0x67, 0x68, 0x69, 0x64, 0x65, 0x66);
            Assert(mac.InputBuffer == "123456", "Swapped rows: the numpad does not move", ref passed, ref failed, log);
            Assert(InputEngine.KeyHint(true).StartsWith("J一 K丨 L丿") && InputEngine.KeyHint(false).StartsWith("U一 I丨 O丿"),
                "Key hints follow the layout", ref passed, ref failed, log);
            dm.Settings.SwapKeyRows = false;

            // Suggestions use the last two characters
            engine.ResetTransientState();
            dm.Learned.Clear();
            Press(engine, 0x4F, 0x55, 0x49, 0x4F, 0x4A, 0x20); // 香
            Press(engine, 0x4A, 0x4A, 0x55, 0x49, 0x49, 0x20); // 港
            Assert(engine.RelatedWords.Count >= 2 && engine.RelatedWords[0].Rest == "人" && engine.RelatedWords[0].Lead == "香港"
                && engine.RelatedWords[1].Rest == "口", "香港 suggests 人 before 港口", ref passed, ref failed, log);

            // Learning: picks move up, repeated pairs are suggested, and survive a restart
            dm.Learned.Clear();
            engine.ResetTransientState();
            for (int i = 0; i < 2; i++)
            {
                Press(engine, 0x55, 0x4F, 0x4A, 0x20); // 大
                Press(engine, 0x55, 0x55, 0x55, 0x20); // 三
                engine.ResetTransientState();
            }
            List<DictEntry> after = dm.LookupAndRank("1", 9);
            Assert(after.FindIndex(delegate(DictEntry e) { return e.Char == "三"; })
                < after.FindIndex(delegate(DictEntry e) { return e.Char == "二"; }),
                "A character you pick moves up (三 passes 二)", ref passed, ref failed, log);
            Press(engine, 0x55, 0x4F, 0x4A, 0x20);
            Assert(engine.RelatedWords[0].Rest == "三" && engine.RelatedWords[0].Source == "mine", "What you usually type next is suggested first", ref passed, ref failed, log);
            dm.Learned.SaveIfDirty();
            LearnStore again = new LearnStore(Path.Combine(dir, "learned.tsv"));
            again.Load();
            Assert(again.NextChars("大", 3).Count == 1, "Learning is saved to disk", ref passed, ref failed, log);

            // Backspace straight after a wrong pick forgets it
            dm.Learned.Clear();
            engine.ResetTransientState();
            Press(engine, 0x55, 0x55, 0x20); // 二
            Press(engine, NativeMethods.VK_BACK);
            Assert(!dm.Learned.CharCounts().ContainsKey("二"), "Backspace undoes the last learned pick", ref passed, ref failed, log);

            // A broken custom word file is set aside, not silently replaced
            string broken = Path.Combine(dir, "broken");
            DictManager other = new DictManager(broken);
            File.WriteAllText(Path.Combine(broken, "user_dict.json"), "[{ oops");
            other.LoadUserDict();
            Assert(Directory.GetFiles(broken, "user_dict.json.*.bad").Length == 1, "An unreadable custom word file is kept aside", ref passed, ref failed, log);

            // Reaching the pair limit keeps the pairs you use
            LearnStore full = new LearnStore(Path.Combine(dir, "full.tsv"));
            full.Record("甲", "乙");
            full.Record("甲", "乙");
            for (int i = 0; i < 8100; i++)
            {
                full.Record("丙", ((char)(0x4E00 + i)).ToString());
            }
            Assert(full.NextChars("甲", 3).Count == 1, "Pairs you repeat survive the pair limit", ref passed, ref failed, log);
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
