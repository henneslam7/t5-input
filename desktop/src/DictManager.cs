using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace T5InputDesktop
{
    public class DictManager
    {
        public const string STROKE_SOURCE_URL = "https://raw.githubusercontent.com/rime/rime-stroke/master/stroke.dict.yaml";
        public const string CANTONESE_CHARS_URL = "https://raw.githubusercontent.com/rime/rime-cantonese/main/jyut6ping3.chars.dict.yaml";
        public const string CANTONESE_WORDS_URL = "https://raw.githubusercontent.com/rime/rime-cantonese/main/jyut6ping3.words.dict.yaml";
        public const string ESSAY_URL = "https://raw.githubusercontent.com/rime/rime-essay/master/essay.txt";
        // Spoken Cantonese word frequencies (the vocabulary rime-cantonese itself sorts by).
        public const string CANTO_FREQ_URL = "https://raw.githubusercontent.com/rime/rime-cantonese/main/essay-cantonese.txt";

        // Bump when the cached files change meaning, so old caches are rebuilt.
        public const int FormatVersion = 3;

        // Written-Chinese counts are only a fallback for characters that the
        // Cantonese list does not have, so scale them down.
        private const int WRITTEN_FALLBACK_DIVISOR = 10;
        private const int ASSOC_SPOKEN_PER_LEAD = 12;
        private const int ASSOC_LISTED_PER_LEAD = 6;
        private const int ASSOC_WRITTEN_PER_LEAD = 6;
        private const int ASSOC_PER_PAIR = 5;
        private const int ASSOC_PAIR_MIN_FREQ = 200;
        private const int LEARN_STEP = 300000;

        private readonly object _lock = new object();
        private readonly JavaScriptSerializer _json;

        private string _dataDir;
        private List<DictEntry> _dictEntries = new List<DictEntry>();
        private List<DictEntry> _userDict = new List<DictEntry>();
        private Dictionary<string, List<AssocEntry>> _assocIndex = new Dictionary<string, List<AssocEntry>>();
        private JyutpingIndex _jyutping = new JyutpingIndex();
        private TrieNode _trieRoot = new TrieNode();
        private Dictionary<string, List<DictEntry>> _byChar = new Dictionary<string, List<DictEntry>>();
        private Dictionary<string, List<DictEntry>> _lookupCache = new Dictionary<string, List<DictEntry>>();
        private DictMeta _meta;
        private AppSettings _settings = new AppSettings();
        private LearnStore _learn;

        public DictManager()
            : this(ResolveDefaultDataDir())
        {
        }

        public DictManager(string customDataDir)
        {
            _dataDir = customDataDir;
            Directory.CreateDirectory(_dataDir);

            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = int.MaxValue;
            _learn = new LearnStore(Path.Combine(_dataDir, "learned.tsv"));
        }

        public LearnStore Learned
        {
            get { return _learn; }
        }

        public string DataDir
        {
            get { return _dataDir; }
        }

        private string EntriesPath
        {
            get { return Path.Combine(_dataDir, "dict_entries.tsv"); }
        }

        private string AssocPath
        {
            get { return Path.Combine(_dataDir, "assoc_index.tsv"); }
        }

        private string JyutpingPath
        {
            get { return Path.Combine(_dataDir, "jyutping_index.tsv"); }
        }

        public int JyutpingCount
        {
            get { lock (_lock) { return _jyutping.Count; } }
        }

        private string MetaPath
        {
            get { return Path.Combine(_dataDir, "dict_meta.json"); }
        }

        private string UserDictPath
        {
            get { return Path.Combine(_dataDir, "user_dict.json"); }
        }

        private string SettingsPath
        {
            get { return Path.Combine(_dataDir, "settings.json"); }
        }

        public DictMeta Meta
        {
            get
            {
                lock (_lock)
                {
                    return _meta;
                }
            }
        }

        public AppSettings Settings
        {
            get
            {
                lock (_lock)
                {
                    return _settings;
                }
            }
        }

        public int DictEntryCount
        {
            get
            {
                lock (_lock)
                {
                    return _dictEntries.Count;
                }
            }
        }

        public int UserWordCount
        {
            get
            {
                lock (_lock)
                {
                    return _userDict.Count;
                }
            }
        }

        public List<DictEntry> GetUserDictCopy()
        {
            lock (_lock)
            {
                return new List<DictEntry>(_userDict);
            }
        }

        private static string ResolveDefaultDataDir()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string portableDir = Path.Combine(baseDir, "t5-data");
            try
            {
                Directory.CreateDirectory(portableDir);
                string probe = Path.Combine(portableDir, ".write_test");
                File.WriteAllText(probe, "ok", Encoding.UTF8);
                File.Delete(probe);
                return portableDir;
            }
            catch
            {
                string fallback = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "T5Input");
                Directory.CreateDirectory(fallback);
                SeedDataDir(portableDir, fallback);
                return fallback;
            }
        }

        // An installed copy cannot write beside the exe, so each user starts from
        // the dictionary that was installed with it.
        private static void SeedDataDir(string from, string to)
        {
            string[] files = { "dict_entries.tsv", "assoc_index.tsv", "jyutping_index.tsv", "dict_meta.json" };
            try
            {
                foreach (string name in files)
                {
                    string source = Path.Combine(from, name);
                    string target = Path.Combine(to, name);
                    if (File.Exists(source) && !File.Exists(target))
                    {
                        File.Copy(source, target);
                    }
                }
            }
            catch
            {
                // The dictionary can still be downloaded.
            }
        }

        public static string LetterCodeToDigits(string letters)
        {
            if (string.IsNullOrEmpty(letters))
            {
                return null;
            }

            char[] buf = new char[letters.Length];
            for (int i = 0; i < letters.Length; i++)
            {
                char ch = letters[i];
                if (ch == 'h') buf[i] = '1';
                else if (ch == 's') buf[i] = '2';
                else if (ch == 'p') buf[i] = '3';
                else if (ch == 'n') buf[i] = '4';
                else if (ch == 'z') buf[i] = '5';
                else return null;
            }
            return new string(buf);
        }

        public static List<KeyValuePair<string, string>> ParseStrokeDict(string text)
        {
            List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrEmpty(text))
            {
                return entries;
            }

            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#')
                    {
                        continue;
                    }
                    int tab = line.IndexOf('\t');
                    if (tab <= 0)
                    {
                        continue;
                    }
                    string ch = line.Substring(0, tab);
                    if (!UnicodeHelper.IsSingleCodePoint(ch))
                    {
                        continue;
                    }
                    string rest = line.Substring(tab + 1).Trim();
                    string digits = LetterCodeToDigits(rest);
                    if (digits != null)
                    {
                        entries.Add(new KeyValuePair<string, string>(ch, digits));
                    }
                }
            }
            return entries;
        }

        // Every pronunciation that shares the highest weight for each character.
        // rime-cantonese writes rare readings as e.g. "0%" or "3%"; no weight means 100%.
        public static Dictionary<string, List<string>> ParseCantoneseReadings(string text)
        {
            Dictionary<string, List<string>> map = new Dictionary<string, List<string>>();
            Dictionary<string, double> best = new Dictionary<string, double>();
            if (string.IsNullOrEmpty(text))
            {
                return map;
            }

            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#')
                    {
                        continue;
                    }
                    string[] cols = line.Split('\t');
                    if (cols.Length < 2 || !UnicodeHelper.IsSingleCodePoint(cols[0]))
                    {
                        continue;
                    }
                    double weight = 100.0;
                    if (cols.Length >= 3 && cols[2].Trim().EndsWith("%"))
                    {
                        double parsed;
                        if (double.TryParse(cols[2].Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                        {
                            weight = parsed;
                        }
                    }
                    double current;
                    if (!best.TryGetValue(cols[0], out current) || weight > current)
                    {
                        best[cols[0]] = weight;
                        map[cols[0]] = new List<string>();
                    }
                    if (weight >= best[cols[0]])
                    {
                        map[cols[0]].Add(cols[1].Trim());
                    }
                }
            }
            return map;
        }

        // Where several readings tie, pick the one used most in common words.
        public static Dictionary<string, string> PickReadings(
            Dictionary<string, List<string>> readings,
            string wordsText,
            Dictionary<string, int> wordFreq)
        {
            Dictionary<string, long> usage = new Dictionary<string, long>();
            if (!string.IsNullOrEmpty(wordsText))
            {
                using (StringReader reader = new StringReader(wordsText))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string[] cols = line.Split('\t');
                        if (cols.Length < 2 || line[0] == '#')
                        {
                            continue;
                        }
                        string[] syllables = cols[1].Trim().Split(' ');
                        List<string> chars = UnicodeHelper.SplitCodePoints(cols[0]);
                        if (chars.Count < 2 || chars.Count != syllables.Length)
                        {
                            continue;
                        }
                        int freq = 0;
                        if (wordFreq != null)
                        {
                            wordFreq.TryGetValue(cols[0], out freq);
                        }
                        for (int i = 0; i < chars.Count; i++)
                        {
                            string key = chars[i] + " " + syllables[i];
                            long n;
                            usage.TryGetValue(key, out n);
                            usage[key] = n + freq + 1;
                        }
                    }
                }
            }

            Dictionary<string, string> result = new Dictionary<string, string>();
            foreach (KeyValuePair<string, List<string>> kv in readings)
            {
                string chosen = kv.Value[0];
                long chosenUse = -1;
                foreach (string reading in kv.Value)
                {
                    long n;
                    usage.TryGetValue(kv.Key + " " + reading, out n);
                    if (n > chosenUse)
                    {
                        chosen = reading;
                        chosenUse = n;
                    }
                }
                result[kv.Key] = chosen;
            }
            return result;
        }

        public static Dictionary<string, string> ParseCantoneseChars(string text)
        {
            return PickReadings(ParseCantoneseReadings(text), null, null);
        }

        public static List<string> ParseCantoneseWords(string text)
        {
            List<string> words = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return words;
            }

            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#')
                    {
                        continue;
                    }
                    int tab = line.IndexOf('\t');
                    if (tab <= 0)
                    {
                        continue;
                    }
                    string word = line.Substring(0, tab);
                    if (UnicodeHelper.GetCodePointCount(word) >= 2)
                    {
                        words.Add(word);
                    }
                }
            }
            return words;
        }

        public static void ParseEssay(string text, out Dictionary<string, int> charFreq, out List<KeyValuePair<string, int>> phrases)
        {
            charFreq = new Dictionary<string, int>();
            phrases = new List<KeyValuePair<string, int>>();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0)
                    {
                        continue;
                    }
                    string word = line.Substring(0, tab);
                    int count;
                    if (!int.TryParse(line.Substring(tab + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
                    {
                        continue;
                    }
                    int cpCount = UnicodeHelper.GetCodePointCount(word);
                    if (cpCount == 1)
                    {
                        charFreq[word] = count;
                    }
                    else if (cpCount >= 2 && count > 0)
                    {
                        phrases.Add(new KeyValuePair<string, int>(word, count));
                    }
                }
            }
        }

        public static bool IsKeptCharacter(string ch, Dictionary<string, string> jyutpingMap)
        {
            if (string.IsNullOrEmpty(ch))
            {
                return false;
            }
            int cp = UnicodeHelper.GetFirstCodePointValue(ch);
            if (cp >= 0x4E00 && cp <= 0x9FFF)
            {
                return true;
            }
            return jyutpingMap != null && jyutpingMap.ContainsKey(ch);
        }

        // Keys are one character (what usually follows it) or two characters
        // (what usually completes that pair). Spoken Cantonese frequency leads;
        // words only found in the dictionary list get reserved places so that
        // e.g. 我哋 and 佢哋 are not pushed off the bar.
        public static Dictionary<string, List<AssocEntry>> BuildAssociationIndex(
            List<KeyValuePair<string, int>> writtenPhrases,
            List<KeyValuePair<string, int>> spokenPhrases,
            List<string> listedWords,
            Dictionary<string, int> charFreq)
        {
            Dictionary<string, List<AssocEntry>> spoken = new Dictionary<string, List<AssocEntry>>();
            Dictionary<string, List<AssocEntry>> written = new Dictionary<string, List<AssocEntry>>();
            Dictionary<string, List<AssocEntry>> listed = new Dictionary<string, List<AssocEntry>>();
            Dictionary<string, List<AssocEntry>> pairs = new Dictionary<string, List<AssocEntry>>();
            HashSet<string> spokenWords = new HashSet<string>();

            if (spokenPhrases != null)
            {
                foreach (KeyValuePair<string, int> p in spokenPhrases)
                {
                    spokenWords.Add(p.Key);
                    AssocEntry entry = new AssocEntry(p.Key, p.Value, "canto");
                    AddTo(spoken, UnicodeHelper.GetFirstCodePoint(p.Key), entry);
                    if (p.Value >= ASSOC_PAIR_MIN_FREQ && UnicodeHelper.GetCodePointCount(p.Key) >= 3)
                    {
                        AddTo(pairs, UnicodeHelper.GetFirstCodePoints(p.Key, 2), entry);
                    }
                }
            }
            if (listedWords != null)
            {
                HashSet<string> seen = new HashSet<string>();
                foreach (string word in listedWords)
                {
                    List<string> chars = UnicodeHelper.SplitCodePoints(word);
                    if (chars.Count != 2 || spokenWords.Contains(word) || !seen.Add(word))
                    {
                        continue;
                    }
                    int a = 0;
                    int b = 0;
                    if (charFreq != null)
                    {
                        charFreq.TryGetValue(chars[0], out a);
                        charFreq.TryGetValue(chars[1], out b);
                    }
                    // Only used to order these words among themselves.
                    AddTo(listed, chars[0], new AssocEntry(word, Math.Min(a, b), "dict"));
                }
            }
            if (writtenPhrases != null)
            {
                foreach (KeyValuePair<string, int> p in writtenPhrases)
                {
                    AddTo(written, UnicodeHelper.GetFirstCodePoint(p.Key), new AssocEntry(p.Key, p.Value, "essay"));
                }
            }

            SortAndTrim(spoken, ASSOC_SPOKEN_PER_LEAD);
            SortAndTrim(listed, ASSOC_LISTED_PER_LEAD);
            SortAndTrim(written, ASSOC_SPOKEN_PER_LEAD);
            SortAndTrim(pairs, ASSOC_PER_PAIR);

            HashSet<string> leads = new HashSet<string>(spoken.Keys);
            leads.UnionWith(listed.Keys);
            leads.UnionWith(written.Keys);

            Dictionary<string, List<AssocEntry>> result = new Dictionary<string, List<AssocEntry>>();
            foreach (string lead in leads)
            {
                List<AssocEntry> s = Get(spoken, lead);
                List<AssocEntry> l = Get(listed, lead);
                List<AssocEntry> merged = new List<AssocEntry>();
                HashSet<string> used = new HashSet<string>();
                // Two spoken, then two dictionary-only, then the rest.
                AppendRange(merged, used, s, 0, 2);
                AppendRange(merged, used, l, 0, 2);
                AppendRange(merged, used, s, 2, s.Count);
                AppendRange(merged, used, l, 2, l.Count);
                int writtenAdded = 0;
                foreach (AssocEntry w in Get(written, lead))
                {
                    if (writtenAdded >= ASSOC_WRITTEN_PER_LEAD) break;
                    if (used.Add(w.Word))
                    {
                        merged.Add(w);
                        writtenAdded++;
                    }
                }
                result[lead] = merged;
            }
            foreach (KeyValuePair<string, List<AssocEntry>> kv in pairs)
            {
                result[kv.Key] = kv.Value;
            }
            return result;
        }

        private static void AddTo(Dictionary<string, List<AssocEntry>> map, string key, AssocEntry entry)
        {
            List<AssocEntry> list;
            if (!map.TryGetValue(key, out list))
            {
                list = new List<AssocEntry>();
                map[key] = list;
            }
            list.Add(entry);
        }

        private static List<AssocEntry> Get(Dictionary<string, List<AssocEntry>> map, string key)
        {
            List<AssocEntry> list;
            return map.TryGetValue(key, out list) ? list : new List<AssocEntry>();
        }

        private static void AppendRange(List<AssocEntry> target, HashSet<string> used, List<AssocEntry> source, int from, int to)
        {
            for (int i = from; i < to && i < source.Count; i++)
            {
                if (used.Add(source[i].Word))
                {
                    target.Add(source[i]);
                }
            }
        }

        private static void SortAndTrim(Dictionary<string, List<AssocEntry>> map, int max)
        {
            foreach (List<AssocEntry> list in map.Values)
            {
                list.Sort(CompareAssocByFreqDesc);
                if (list.Count > max)
                {
                    list.RemoveRange(max, list.Count - max);
                }
            }
        }

        private static int CompareAssocByFreqDesc(AssocEntry a, AssocEntry b)
        {
            return a.Freq != b.Freq ? b.Freq.CompareTo(a.Freq) : string.CompareOrdinal(a.Word, b.Word);
        }

        public static TrieNode BuildTrie(List<DictEntry> entries)
        {
            TrieNode root = new TrieNode();
            if (entries == null)
            {
                return root;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                DictEntry entry = entries[i];
                if (entry == null || string.IsNullOrEmpty(entry.Code))
                {
                    continue;
                }
                TrieNode node = root;
                bool valid = true;
                for (int j = 0; j < entry.Code.Length; j++)
                {
                    int digit = entry.Code[j] - '0';
                    if (digit < 1 || digit > 5)
                    {
                        valid = false;
                        break;
                    }
                    TrieNode next = node.Next[digit];
                    if (next == null)
                    {
                        next = new TrieNode();
                        node.Next[digit] = next;
                    }
                    node = next;
                }
                if (valid)
                {
                    node.Chars.Add(entry);
                }
            }
            return root;
        }

        private static void CollectAll(TrieNode node, List<DictEntry> outList)
        {
            for (int i = 0; i < node.Chars.Count; i++)
            {
                outList.Add(node.Chars[i]);
            }
            for (int d = 1; d <= 5; d++)
            {
                if (node.Next[d] != null)
                {
                    CollectAll(node.Next[d], outList);
                }
            }
        }

        private static bool CodeMatches(string code, string buffer)
        {
            if (code.Length < buffer.Length)
            {
                return false;
            }
            for (int i = 0; i < buffer.Length; i++)
            {
                if (buffer[i] != '6' && buffer[i] != code[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static int CompareEntries(DictEntry a, DictEntry b, int targetLen, int scoreA, int scoreB)
        {
            bool aExact = a.Code.Length == targetLen;
            bool bExact = b.Code.Length == targetLen;
            if (aExact != bExact)
            {
                return aExact ? -1 : 1;
            }
            if (scoreA != scoreB)
            {
                return scoreB.CompareTo(scoreA);
            }
            if (a.Code.Length != b.Code.Length)
            {
                return a.Code.Length.CompareTo(b.Code.Length);
            }
            return string.CompareOrdinal(a.Char, b.Char);
        }

        // Dictionary-only ranking for a stroke buffer. It depends on nothing the
        // user does, so it is cached; short buffers are computed ahead of time
        // because the lookup runs inside the keyboard hook.
        private List<DictEntry> BaseLookup(string buffer, int maxResults)
        {
            TrieNode root;
            Dictionary<string, List<DictEntry>> cache;
            lock (_lock)
            {
                root = _trieRoot;
                cache = _lookupCache;
            }

            string key = maxResults.ToString(CultureInfo.InvariantCulture) + ":" + buffer;
            lock (cache)
            {
                List<DictEntry> hit;
                if (cache.TryGetValue(key, out hit))
                {
                    return hit;
                }
            }

            List<TrieNode> frontier = new List<TrieNode>();
            frontier.Add(root);
            for (int i = 0; i < buffer.Length && frontier.Count > 0; i++)
            {
                char ch = buffer[i];
                List<TrieNode> nextFrontier = new List<TrieNode>();
                foreach (TrieNode node in frontier)
                {
                    for (int d = 1; d <= 5; d++)
                    {
                        if ((ch == '6' || ch - '0' == d) && node.Next[d] != null)
                        {
                            nextFrontier.Add(node.Next[d]);
                        }
                    }
                }
                frontier = nextFrontier;
            }

            List<DictEntry> matches = new List<DictEntry>();
            foreach (TrieNode node in frontier)
            {
                CollectAll(node, matches);
            }

            int targetLen = buffer.Length;
            matches.Sort(delegate(DictEntry a, DictEntry b)
            {
                return CompareEntries(a, b, targetLen, a.Freq, b.Freq);
            });

            HashSet<string> seen = new HashSet<string>();
            List<DictEntry> unique = new List<DictEntry>();
            foreach (DictEntry entry in matches)
            {
                if (seen.Add(entry.Char))
                {
                    unique.Add(entry);
                    if (maxResults > 0 && unique.Count >= maxResults)
                    {
                        break;
                    }
                }
            }

            lock (cache)
            {
                if (buffer.Length <= 2 || cache.Count < 500)
                {
                    cache[key] = unique;
                }
            }
            return unique;
        }

        public void WarmLookupCache(int maxResults)
        {
            for (char a = '1'; a <= '6'; a++)
            {
                BaseLookup(a.ToString(), maxResults);
                for (char b = '1'; b <= '6'; b++)
                {
                    BaseLookup(new string(new char[] { a, b }), maxResults);
                }
            }
        }

        // Base ranking plus your own words and the characters you pick often.
        // Order: exact stroke count first, then your own words, then frequency.
        public List<DictEntry> LookupAndRank(string buffer, int maxResults)
        {
            if (string.IsNullOrEmpty(buffer))
            {
                return new List<DictEntry>();
            }

            List<DictEntry> baseList = BaseLookup(buffer, maxResults);
            Dictionary<string, int> learned = Settings.Learning ? _learn.CharCounts() : new Dictionary<string, int>();
            Dictionary<string, DictEntry> pool = new Dictionary<string, DictEntry>();
            foreach (DictEntry e in baseList)
            {
                pool[e.Char] = e;
            }

            HashSet<string> own = new HashSet<string>();
            lock (_lock)
            {
                foreach (string ch in learned.Keys)
                {
                    List<DictEntry> codes;
                    if (pool.ContainsKey(ch) || !_byChar.TryGetValue(ch, out codes))
                    {
                        continue;
                    }
                    foreach (DictEntry e in codes)
                    {
                        DictEntry current;
                        if (CodeMatches(e.Code, buffer) && (!pool.TryGetValue(ch, out current) || e.Code.Length == buffer.Length))
                        {
                            pool[ch] = e;
                        }
                    }
                }
                foreach (DictEntry user in _userDict)
                {
                    if (!CodeMatches(user.Code, buffer))
                    {
                        continue;
                    }
                    DictEntry current;
                    pool.TryGetValue(user.Char, out current);
                    string jyut = user.Jyutping;
                    if (string.IsNullOrEmpty(jyut) && current != null)
                    {
                        jyut = current.Jyutping;
                    }
                    pool[user.Char] = new DictEntry(user.Char, user.Code, current != null ? current.Freq : 0, jyut);
                    own.Add(user.Char);
                }
            }

            List<DictEntry> result = new List<DictEntry>(pool.Values);
            int targetLen = buffer.Length;
            result.Sort(delegate(DictEntry a, DictEntry b)
            {
                bool aExact = a.Code.Length == targetLen;
                bool bExact = b.Code.Length == targetLen;
                bool aOwn = own.Contains(a.Char);
                bool bOwn = own.Contains(b.Char);
                if (aExact == bExact && aOwn != bOwn)
                {
                    return aOwn ? -1 : 1;
                }
                return CompareEntries(a, b, targetLen, Score(a, learned), Score(b, learned));
            });
            if (maxResults > 0 && result.Count > maxResults)
            {
                result.RemoveRange(maxResults, result.Count - maxResults);
            }
            return result;
        }

        private static int Score(DictEntry e, Dictionary<string, int> learned)
        {
            int n;
            learned.TryGetValue(e.Char, out n);
            long score = (long)e.Freq + (long)n * LEARN_STEP;
            return score > int.MaxValue ? int.MaxValue : (int)score;
        }

        private const int MaxCompletions = 18;

        // Candidates for typed 粵拼 letters: whole matches, then longer words,
        // then words spelled by the start of the input (Consumed says how much).
        public List<DictEntry> LookupJyutping(string typed, int maxResults)
        {
            List<DictEntry> result = new List<DictEntry>();
            if (string.IsNullOrEmpty(typed))
            {
                return result;
            }
            JyutpingIndex index;
            List<DictEntry> own = new List<DictEntry>();
            lock (_lock)
            {
                index = _jyutping;
                foreach (DictEntry user in _userDict)
                {
                    if (JyutpingIndex.Key(user.Jyutping) == typed)
                    {
                        own.Add(new DictEntry(user.Char, string.Empty, 0, user.Jyutping));
                    }
                }
            }
            Dictionary<string, int> learned = Settings.Learning ? _learn.CharCounts() : new Dictionary<string, int>();
            HashSet<string> used = new HashSet<string>();
            foreach (DictEntry e in own)
            {
                if (used.Add(e.Char)) result.Add(e);
            }

            int shorter = 0;
            for (int length = typed.Length - 1; length > 0 && shorter == 0; length--)
            {
                if (index.Find(typed.Substring(0, length), true).Count > 0) shorter = length;
            }

            List<JyutEntry> whole = index.Find(typed, true);
            AddJyutping(result, used, whole, learned, 0, maxResults);
            // With nothing spelled exactly this way, the start of the input must stay
            // on the first page (ngohou: 我, then 好).
            int longer = shorter == 0 ? maxResults : (whole.Count > 0 ? MaxCompletions : 6);
            AddJyutping(result, used, index.Find(typed, false), learned, 0, longer);
            if (shorter > 0)
            {
                AddJyutping(result, used, index.Find(typed.Substring(0, shorter), true), learned, shorter, maxResults);
            }
            if (result.Count > maxResults)
            {
                result.RemoveRange(maxResults, result.Count - maxResults);
            }
            return result;
        }

        // Best first; `limit` caps how many this group adds.
        private void AddJyutping(List<DictEntry> result, HashSet<string> used, List<JyutEntry> found,
            Dictionary<string, int> learned, int consumed, int limit)
        {
            List<KeyValuePair<long, JyutEntry>> ranked = new List<KeyValuePair<long, JyutEntry>>(found.Count);
            foreach (JyutEntry e in found)
            {
                ranked.Add(new KeyValuePair<long, JyutEntry>(e.Freq + (long)TimesPicked(e.Text, learned) * LEARN_STEP, e));
            }
            ranked.Sort(delegate(KeyValuePair<long, JyutEntry> a, KeyValuePair<long, JyutEntry> b)
            {
                int byScore = b.Key.CompareTo(a.Key);
                if (byScore != 0) return byScore;
                int byLength = a.Value.Key.Length.CompareTo(b.Value.Key.Length);
                return byLength != 0 ? byLength : string.CompareOrdinal(a.Value.Text, b.Value.Text);
            });
            int added = 0;
            foreach (KeyValuePair<long, JyutEntry> pair in ranked)
            {
                if (added >= limit) break;
                if (!used.Add(pair.Value.Text)) continue;
                DictEntry entry = new DictEntry(pair.Value.Text, string.Empty, pair.Value.Freq, pair.Value.Reading);
                entry.Consumed = consumed;
                result.Add(entry);
                added++;
            }
        }

        // A word counts as picked as often as its least-typed pair of characters.
        private int TimesPicked(string text, Dictionary<string, int> learned)
        {
            List<string> chars = UnicodeHelper.SplitCodePoints(text);
            int n;
            if (chars.Count == 1)
            {
                learned.TryGetValue(text, out n);
                return n;
            }
            if (learned.Count == 0) return 0;
            n = int.MaxValue;
            for (int i = 1; i < chars.Count && n > 0; i++)
            {
                n = Math.Min(n, _learn.PairCount(chars[i - 1], chars[i]));
            }
            return n;
        }

        // All stroke codes the dictionary has for one character.
        public List<DictEntry> EntriesFor(string ch)
        {
            lock (_lock)
            {
                List<DictEntry> list;
                return _byChar.TryGetValue(ch ?? string.Empty, out list) ? new List<DictEntry>(list) : new List<DictEntry>();
            }
        }

        // `context` is the last one or two characters typed. Each result carries
        // the part of the context it matched, so Rest is what still needs typing.
        public List<AssocEntry> GetAssociations(string context, int limit)
        {
            List<AssocEntry> result = new List<AssocEntry>();
            List<string> chars = UnicodeHelper.SplitCodePoints(context);
            if (chars.Count == 0)
            {
                return result;
            }
            string last = chars[chars.Count - 1];
            HashSet<string> used = new HashSet<string>();

            if (Settings.Learning)
            {
                foreach (string next in _learn.NextChars(last, 3))
                {
                    AddAssoc(result, used, new AssocEntry(last + next, 0, "mine"), last, limit);
                }
            }

            lock (_lock)
            {
                List<AssocEntry> found;
                if (chars.Count >= 2)
                {
                    string pair = chars[chars.Count - 2] + last;
                    if (_assocIndex.TryGetValue(pair, out found))
                    {
                        for (int i = 0; i < found.Count && i < 3; i++)
                        {
                            AddAssoc(result, used, found[i], pair, limit);
                        }
                    }
                }
                if (_assocIndex.TryGetValue(last, out found))
                {
                    foreach (AssocEntry entry in found)
                    {
                        AddAssoc(result, used, entry, last, limit);
                    }
                }
            }
            return result;
        }

        private static void AddAssoc(List<AssocEntry> result, HashSet<string> used, AssocEntry source, string lead, int limit)
        {
            if (result.Count >= limit || source.Word.Length <= lead.Length)
            {
                return;
            }
            AssocEntry copy = new AssocEntry(source.Word, source.Freq, source.Source);
            copy.Lead = lead;
            if (used.Add(copy.Rest))
            {
                result.Add(copy);
            }
        }

        private void RebuildIndexesLocked()
        {
            _trieRoot = BuildTrie(_dictEntries);
            Dictionary<string, List<DictEntry>> byChar = new Dictionary<string, List<DictEntry>>();
            foreach (DictEntry e in _dictEntries)
            {
                List<DictEntry> list;
                if (!byChar.TryGetValue(e.Char, out list))
                {
                    list = new List<DictEntry>(1);
                    byChar[e.Char] = list;
                }
                list.Add(e);
            }
            _byChar = byChar;
            _lookupCache = new Dictionary<string, List<DictEntry>>();
        }

        public void SetDictionaryInMemory(List<DictEntry> entries, Dictionary<string, List<AssocEntry>> assoc, DictMeta meta)
        {
            lock (_lock)
            {
                _dictEntries = entries ?? new List<DictEntry>();
                _assocIndex = assoc ?? new Dictionary<string, List<AssocEntry>>();
                _meta = meta;
                RebuildIndexesLocked();
            }
        }

        public void LoadAllFromDisk()
        {
            LoadSettings();
            LoadUserDict();
            _learn.Load();

            List<DictEntry> entries = new List<DictEntry>();
            Dictionary<string, List<AssocEntry>> assoc = new Dictionary<string, List<AssocEntry>>();
            DictMeta meta = null;

            if (File.Exists(EntriesPath))
            {
                using (StreamReader reader = new StreamReader(EntriesPath, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string[] cols = line.Split('\t');
                        if (cols.Length < 2)
                        {
                            continue;
                        }
                        int freq = 0;
                        if (cols.Length >= 3)
                        {
                            int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out freq);
                        }
                        string jyut = (cols.Length >= 4) ? cols[3] : string.Empty;
                        entries.Add(new DictEntry(cols[0], cols[1], freq, jyut));
                    }
                }
            }

            if (File.Exists(AssocPath))
            {
                using (StreamReader reader = new StreamReader(AssocPath, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string[] cols = line.Split('\t');
                        if (cols.Length < 4)
                        {
                            continue;
                        }
                        string lead = cols[0];
                        string word = cols[1];
                        int freq = 0;
                        int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out freq);
                        string source = cols[3];

                        List<AssocEntry> arr;
                        if (!assoc.TryGetValue(lead, out arr))
                        {
                            arr = new List<AssocEntry>();
                            assoc[lead] = arr;
                        }
                        arr.Add(new AssocEntry(word, freq, source));
                    }
                }
            }

            if (File.Exists(MetaPath))
            {
                try
                {
                    string jsonText = File.ReadAllText(MetaPath, Encoding.UTF8);
                    meta = _json.Deserialize<DictMeta>(jsonText);
                }
                catch
                {
                    meta = null;
                }
            }

            JyutpingIndex jyutping = new JyutpingIndex();
            if (File.Exists(JyutpingPath))
            {
                jyutping.Load(JyutpingIndex.Parse(File.ReadAllText(JyutpingPath, Encoding.UTF8)));
            }

            lock (_lock)
            {
                _dictEntries = entries;
                _jyutping = jyutping;
                _assocIndex = assoc;
                _meta = meta;
                RebuildIndexesLocked();
            }
        }

        public void SaveDictionaryToDisk(List<DictEntry> entries, Dictionary<string, List<AssocEntry>> assoc, DictMeta meta)
        {
            Directory.CreateDirectory(_dataDir);

            StringBuilder entriesSb = new StringBuilder(entries.Count * 20);
            for (int i = 0; i < entries.Count; i++)
            {
                DictEntry e = entries[i];
                entriesSb.Append(e.Char)
                    .Append('\t')
                    .Append(e.Code)
                    .Append('\t')
                    .Append(e.Freq.ToString(CultureInfo.InvariantCulture))
                    .Append('\t')
                    .Append(e.Jyutping)
                    .Append('\n');
            }
            WriteFileAtomic(EntriesPath, entriesSb.ToString());

            StringBuilder assocSb = new StringBuilder(assoc.Count * 64);
            foreach (KeyValuePair<string, List<AssocEntry>> kv in assoc)
            {
                string lead = kv.Key;
                List<AssocEntry> list = kv.Value;
                for (int i = 0; i < list.Count; i++)
                {
                    AssocEntry a = list[i];
                    assocSb.Append(lead)
                        .Append('\t')
                        .Append(a.Word)
                        .Append('\t')
                        .Append(a.Freq.ToString(CultureInfo.InvariantCulture))
                        .Append('\t')
                        .Append(a.Source)
                        .Append('\n');
                }
            }
            WriteFileAtomic(AssocPath, assocSb.ToString());

            string metaJson = _json.Serialize(meta);
            WriteFileAtomic(MetaPath, metaJson);
        }

        internal static void WriteFileAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Replace(tmp, path, null);
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public void LoadUserDict()
        {
            List<DictEntry> loaded = new List<DictEntry>();
            if (File.Exists(UserDictPath))
            {
                try
                {
                    string jsonText = File.ReadAllText(UserDictPath, Encoding.UTF8);
                    List<UserWordJson> raw = _json.Deserialize<List<UserWordJson>>(jsonText);
                    if (raw != null)
                    {
                        for (int i = 0; i < raw.Count; i++)
                        {
                            UserWordJson w = raw[i];
                            if (w != null && !string.IsNullOrEmpty(w.@char) && UnicodeHelper.IsValidStrokeCode(w.code))
                            {
                                loaded.Add(new DictEntry(w.@char, w.code, 0, w.jyutping ?? string.Empty));
                            }
                        }
                    }
                }
                catch
                {
                    loaded = new List<DictEntry>();
                    KeepUnreadableCopy(UserDictPath);
                }
            }

            lock (_lock)
            {
                _userDict = loaded;
            }
        }

        // The next save replaces the file, so set the broken one aside first.
        private static void KeepUnreadableCopy(string path)
        {
            try
            {
                File.Copy(path, path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".bad", true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public void SaveUserDict()
        {
            List<UserWordJson> raw = new List<UserWordJson>();
            lock (_lock)
            {
                for (int i = 0; i < _userDict.Count; i++)
                {
                    DictEntry e = _userDict[i];
                    UserWordJson item = new UserWordJson();
                    item.@char = e.Char;
                    item.code = e.Code;
                    item.jyutping = e.Jyutping;
                    item.freq = e.Freq;
                    raw.Add(item);
                }
            }
            WriteFileAtomic(UserDictPath, _json.Serialize(raw));
        }

        public bool AddUserWord(string ch, string code, string jyutping)
        {
            if (string.IsNullOrEmpty(ch) || !UnicodeHelper.IsSingleCodePoint(ch) || !UnicodeHelper.IsValidStrokeCode(code))
            {
                return false;
            }

            lock (_lock)
            {
                _userDict.Add(new DictEntry(ch.Trim(), code.Trim(), 0, (jyutping ?? string.Empty).Trim()));
            }
            SaveUserDict();
            return true;
        }

        public bool RemoveUserWord(int index)
        {
            bool removed = false;
            lock (_lock)
            {
                if (index >= 0 && index < _userDict.Count)
                {
                    _userDict.RemoveAt(index);
                    removed = true;
                }
            }
            if (removed)
            {
                SaveUserDict();
            }
            return removed;
        }

        public int ImportUserDictJson(string jsonText)
        {
            List<UserWordJson> raw = _json.Deserialize<List<UserWordJson>>(jsonText);
            if (raw == null)
            {
                throw new InvalidDataException("Expected a JSON array.");
            }

            List<DictEntry> imported = new List<DictEntry>();
            for (int i = 0; i < raw.Count; i++)
            {
                UserWordJson w = raw[i];
                if (w != null && !string.IsNullOrEmpty(w.@char) && UnicodeHelper.IsSingleCodePoint(w.@char) && UnicodeHelper.IsValidStrokeCode(w.code))
                {
                    imported.Add(new DictEntry(w.@char.Trim(), w.code.Trim(), 0, (w.jyutping ?? string.Empty).Trim()));
                }
            }

            if (imported.Count > 0)
            {
                lock (_lock)
                {
                    _userDict.AddRange(imported);
                }
                SaveUserDict();
            }
            return imported.Count;
        }

        public void LoadSettings()
        {
            AppSettings loaded = new AppSettings();
            if (File.Exists(SettingsPath))
            {
                try
                {
                    string jsonText = File.ReadAllText(SettingsPath, Encoding.UTF8);
                    AppSettings parsed = _json.Deserialize<AppSettings>(jsonText);
                    if (parsed != null)
                    {
                        loaded = parsed;
                    }
                }
                catch
                {
                    loaded = new AppSettings();
                }
            }

            lock (_lock)
            {
                _settings = loaded;
            }
        }

        public void SaveSettings()
        {
            string jsonText;
            lock (_lock)
            {
                jsonText = _json.Serialize(_settings);
            }
            WriteFileAtomic(SettingsPath, jsonText);
        }

        public bool NeedsWeeklyRefresh()
        {
            DictMeta m = Meta;
            if (m == null || string.IsNullOrEmpty(m.UpdatedAt) || DictEntryCount == 0 || m.FormatVersion < FormatVersion)
            {
                return true;
            }

            DateTime updated;
            if (!DateTime.TryParse(m.UpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out updated))
            {
                return true;
            }

            return (DateTime.UtcNow - updated).TotalDays >= 7.0;
        }

        public string FormatMetaSummary()
        {
            DictMeta m = Meta;
            if (m == null || DictEntryCount == 0)
            {
                return "尚未有字典 — 請按「更新字典」下載。";
            }

            string whenStr = m.UpdatedAt;
            DateTime dt;
            if (DateTime.TryParse(m.UpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dt))
            {
                whenStr = dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            }

            return string.Format(
                "{0:N0} 字 / {1:N0} 組編碼 (另加自訂 {2} 個)\r\n來源: rime-stroke + rime-cantonese（粵語字頻）+ rime-essay\r\n粵拼覆蓋: {3:N0} 字　關聯字: {4:N0}\r\n更新於: {5}\r\n資料夾: {6}",
                m.CharCount,
                m.EntryCount,
                UserWordCount,
                m.JyutpingMatched,
                m.AssocLeadCount,
                whenStr,
                _dataDir);
        }

        public async Task<DictMeta> RefreshDictionaryAsync(Action<string> onProgress)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            // Company proxies often want the Windows sign-in.
            HttpClientHandler handler = new HttpClientHandler();
            IWebProxy proxy = WebRequest.DefaultWebProxy;
            if (proxy != null)
            {
                proxy.Credentials = CredentialCache.DefaultCredentials;
                handler.Proxy = proxy;
            }

            using (HttpClient client = new HttpClient(handler))
            {
                client.Timeout = TimeSpan.FromSeconds(120);
                client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "T5InputDesktop/1.1");

                DictSources src = new DictSources();
                src.Stroke = await Fetch(client, STROKE_SOURCE_URL, "rime-stroke 筆畫字典", onProgress).ConfigureAwait(false);
                src.Chars = await Fetch(client, CANTONESE_CHARS_URL, "粵拼", onProgress).ConfigureAwait(false);
                src.Words = await Fetch(client, CANTONESE_WORDS_URL, "粵語詞組", onProgress).ConfigureAwait(false);
                src.SpokenFreq = await Fetch(client, CANTO_FREQ_URL, "粵語字頻", onProgress).ConfigureAwait(false);
                src.WrittenFreq = await Fetch(client, ESSAY_URL, "書面語字頻", onProgress).ConfigureAwait(false);

                return InstallDictionary(src, onProgress);
            }
        }

        private static async Task<string> Fetch(HttpClient client, string url, string label, Action<string> onProgress)
        {
            ReportProgress(onProgress, "正在下載 " + label + "…");
            try
            {
                return await client.GetStringAsync(url).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ReportProgress(onProgress, label + "下載失敗：" + ex.Message);
                return null;
            }
        }

        // Parses downloaded text and replaces the cache. A source that is missing
        // or unreadable (for example a proxy's block page) never overwrites a
        // dictionary you already have.
        public DictMeta InstallDictionary(DictSources src, Action<string> onProgress)
        {
            ReportProgress(onProgress, "正在整理索引…");

            List<KeyValuePair<string, string>> rawEntries = ParseStrokeDict(src.Stroke);
            Dictionary<string, List<string>> readings = ParseCantoneseReadings(src.Chars);
            List<string> listedWords = ParseCantoneseWords(src.Words);
            Dictionary<string, int> spokenChars;
            List<KeyValuePair<string, int>> spokenPhrases;
            ParseEssay(src.SpokenFreq, out spokenChars, out spokenPhrases);
            Dictionary<string, int> writtenChars;
            List<KeyValuePair<string, int>> writtenPhrases;
            ParseEssay(src.WrittenFreq, out writtenChars, out writtenPhrases);

            List<string> missing = new List<string>();
            if (rawEntries.Count == 0) missing.Add("筆畫字典");
            if (readings.Count == 0) missing.Add("粵拼");
            if (listedWords.Count == 0) missing.Add("粵語詞組");
            if (spokenChars.Count == 0) missing.Add("粵語字頻");
            if (writtenChars.Count == 0) missing.Add("書面語字頻");

            bool haveOld = DictEntryCount > 0 || File.Exists(EntriesPath);
            if (rawEntries.Count == 0 || (haveOld && missing.Count > 0))
            {
                throw new InvalidDataException("下載不完整（" + string.Join("、", missing.ToArray()) + "），"
                    + (haveOld ? "保留原有字典。" : "未能建立字典。"));
            }

            Dictionary<string, int> charFreq = new Dictionary<string, int>(spokenChars);
            foreach (KeyValuePair<string, int> kv in writtenChars)
            {
                if (!charFreq.ContainsKey(kv.Key))
                {
                    charFreq[kv.Key] = kv.Value / WRITTEN_FALLBACK_DIVISOR;
                }
            }

            Dictionary<string, int> wordFreq = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> p in spokenPhrases)
            {
                wordFreq[p.Key] = p.Value;
            }
            Dictionary<string, string> jyutpingMap = PickReadings(readings, src.Words, wordFreq);

            List<DictEntry> entries = new List<DictEntry>();
            HashSet<string> uniqueChars = new HashSet<string>();
            foreach (KeyValuePair<string, string> raw in rawEntries)
            {
                if (!IsKeptCharacter(raw.Key, jyutpingMap))
                {
                    continue;
                }
                int freq;
                charFreq.TryGetValue(raw.Key, out freq);
                string jyut;
                jyutpingMap.TryGetValue(raw.Key, out jyut);
                entries.Add(new DictEntry(raw.Key, raw.Value, freq, jyut));
                uniqueChars.Add(raw.Key);
            }

            Dictionary<string, List<AssocEntry>> assoc = BuildAssociationIndex(writtenPhrases, spokenPhrases, listedWords, charFreq);

            Dictionary<string, int> phraseFreq = new Dictionary<string, int>(wordFreq);
            foreach (KeyValuePair<string, int> p in writtenPhrases)
            {
                if (!phraseFreq.ContainsKey(p.Key))
                {
                    phraseFreq[p.Key] = p.Value / WRITTEN_FALLBACK_DIVISOR;
                }
            }
            JyutpingIndex jyutping = new JyutpingIndex();
            jyutping.Load(JyutpingIndex.Build(src.Chars, src.Words, charFreq, phraseFreq, uniqueChars));

            DictMeta meta = new DictMeta();
            meta.StrokeSource = "rime-stroke (CNS11643 全字庫)";
            meta.CantoneseSource = "rime-cantonese (jyut6ping3.chars + .words)";
            meta.FreqSource = "rime-cantonese essay-cantonese + rime-essay";
            meta.EntryCount = entries.Count;
            meta.CharCount = uniqueChars.Count;
            meta.JyutpingMatched = jyutpingMap.Count;
            meta.AssocLeadCount = assoc.Count;
            meta.UpdatedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            // An incomplete first download is usable but gets retried later.
            meta.FormatVersion = missing.Count == 0 ? FormatVersion : 0;

            ReportProgress(onProgress, "正在儲存字典…");
            Directory.CreateDirectory(_dataDir);
            WriteFileAtomic(JyutpingPath, jyutping.Save());
            SaveDictionaryToDisk(entries, assoc, meta);
            SetDictionaryInMemory(entries, assoc, meta);
            lock (_lock)
            {
                _jyutping = jyutping;
            }

            ReportProgress(onProgress, string.Format("完成：{0:N0} 個字，{1:N0} 組編碼", meta.CharCount, meta.EntryCount));
            return meta;
        }

        private static void ReportProgress(Action<string> onProgress, string message)
        {
            if (onProgress != null)
            {
                onProgress(message);
            }
        }
    }
}
