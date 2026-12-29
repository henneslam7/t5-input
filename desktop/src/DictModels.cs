using System;
using System.Collections.Generic;

namespace T5InputDesktop
{
    public class DictEntry
    {
        public string Char { get; set; }
        public string Code { get; set; }
        public int Freq { get; set; }
        public string Jyutping { get; set; }
        // 粵拼 only: letters of the typed text this covers. 0 means all of them.
        public int Consumed { get; set; }

        public DictEntry()
        {
            Char = string.Empty;
            Code = string.Empty;
            Jyutping = string.Empty;
        }

        public DictEntry(string ch, string code, int freq, string jyutping)
        {
            Char = ch ?? string.Empty;
            Code = code ?? string.Empty;
            Freq = freq;
            Jyutping = jyutping ?? string.Empty;
        }
    }

    public class AssocEntry
    {
        public string Word { get; set; }
        public int Freq { get; set; }
        // "mine" (learned from you), "canto" (spoken frequency),
        // "dict" (Cantonese word list only) or "essay" (written Chinese).
        public string Source { get; set; }
        // The already-typed characters this word was matched on.
        public string Lead { get; set; }

        public string Rest
        {
            get
            {
                return string.IsNullOrEmpty(Lead)
                    ? UnicodeHelper.GetAfterFirstCodePoint(Word)
                    : Word.Substring(System.Math.Min(Lead.Length, Word.Length));
            }
        }

        public AssocEntry()
        {
            Word = string.Empty;
            Source = "essay";
        }

        public AssocEntry(string word, int freq, string source)
        {
            Word = word ?? string.Empty;
            Freq = freq;
            Source = source ?? "essay";
        }
    }

    public class DictMeta
    {
        public string StrokeSource { get; set; }
        public string CantoneseSource { get; set; }
        public string FreqSource { get; set; }
        public int EntryCount { get; set; }
        public int CharCount { get; set; }
        public int JyutpingMatched { get; set; }
        public int AssocLeadCount { get; set; }
        public string UpdatedAt { get; set; }
        public int FormatVersion { get; set; }
    }

    public class DictSources
    {
        public string Stroke { get; set; }
        public string Chars { get; set; }
        public string Words { get; set; }
        public string SpokenFreq { get; set; }
        public string WrittenFreq { get; set; }
    }

    public class UserWordJson
    {
        public string @char { get; set; }
        public string code { get; set; }
        public string jyutping { get; set; }
        public int freq { get; set; }
    }

    public class AppSettings
    {
        public bool ShowKeyGuide { get; set; }
        public bool FullWidthPunctuation { get; set; }
        public int? PinnedX { get; set; }
        public int? PinnedY { get; set; }
        public bool UsePinnedPosition { get; set; }
        public int UiSize { get; set; }   // 0 small, 1 medium, 2 large
        public int Theme { get; set; }    // 0 follow Windows, 1 dark, 2 light, 3 custom
        public int PanelColor { get; set; } // 0xRRGGBB, used when Theme is 3
        public int AccentColor { get; set; } // 0xRRGGBB highlight, -1 = default
        public bool ShowNextStroke { get; set; }
        public bool Learning { get; set; }
        public bool RelatedNumberKeys { get; set; }
        public bool GuideSeen { get; set; }
        public bool GameMode { get; set; } // home edition: paused until Alt+Shift+T, paused again after Enter or Esc
        public bool SwapKeyRows { get; set; } // J K L = 一丨丿 and U I O = 丶乙＊, as on macOS
        public bool TrayPinned { get; set; } // home edition: the tray icon was put on the taskbar once
        public bool Jyutping { get; set; } // type 粵拼 instead of strokes

        public AppSettings()
        {
            ShowKeyGuide = true;
            FullWidthPunctuation = true;
            UsePinnedPosition = false;
            UiSize = 1;
            Theme = 0;
            PanelColor = 0x1F2A44;
            AccentColor = -1;
            ShowNextStroke = true;
            Learning = true;
            RelatedNumberKeys = true;
            GuideSeen = false;
            GameMode = false;
            SwapKeyRows = false;
            TrayPinned = false;
            Jyutping = false;
        }
    }

    public class TrieNode
    {
        public TrieNode[] Next = new TrieNode[6]; // indices 1..5
        public List<DictEntry> Chars = new List<DictEntry>();
    }

    public static class UnicodeHelper
    {
        public static int GetCodePointCount(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    i++;
                }
                count++;
            }
            return count;
        }

        public static bool IsSingleCodePoint(string s)
        {
            return GetCodePointCount(s) == 1;
        }

        public static int GetFirstCodePointValue(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return 0;
            }
            return char.ConvertToUtf32(s, 0);
        }

        public static string GetFirstCodePoint(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return string.Empty;
            }

            if (char.IsHighSurrogate(s[0]) && s.Length > 1 && char.IsLowSurrogate(s[1]))
            {
                return s.Substring(0, 2);
            }
            return s.Substring(0, 1);
        }

        public static List<string> SplitCodePoints(string s)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(s))
            {
                return result;
            }
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    result.Add(s.Substring(i, 2));
                    i++;
                }
                else
                {
                    result.Add(s.Substring(i, 1));
                }
            }
            return result;
        }

        public static string GetFirstCodePoints(string s, int count)
        {
            List<string> all = SplitCodePoints(s);
            if (all.Count > count)
            {
                all.RemoveRange(count, all.Count - count);
            }
            return string.Join(string.Empty, all.ToArray());
        }

        public static string GetLastCodePoints(string s, int count)
        {
            List<string> all = SplitCodePoints(s);
            if (all.Count > count)
            {
                all.RemoveRange(0, all.Count - count);
            }
            return string.Join(string.Empty, all.ToArray());
        }

        public static string GetAfterFirstCodePoint(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return string.Empty;
            }

            int skip = (char.IsHighSurrogate(s[0]) && s.Length > 1 && char.IsLowSurrogate(s[1])) ? 2 : 1;
            if (skip >= s.Length)
            {
                return string.Empty;
            }
            return s.Substring(skip);
        }

        public static string GetLastCodePoint(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return string.Empty;
            }

            if (s.Length >= 2 && char.IsLowSurrogate(s[s.Length - 1]) && char.IsHighSurrogate(s[s.Length - 2]))
            {
                return s.Substring(s.Length - 2, 2);
            }
            return s.Substring(s.Length - 1, 1);
        }

        public static bool IsValidStrokeCode(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return false;
            }
            for (int i = 0; i < code.Length; i++)
            {
                char ch = code[i];
                if (ch < '1' || ch > '5')
                {
                    return false;
                }
            }
            return true;
        }
    }
}
