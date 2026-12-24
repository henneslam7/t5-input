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

        private const int ASSOC_ESSAY_PER_LEAD = 15;
        private const int ASSOC_CANTO_PER_LEAD = 10;

        private readonly object _lock = new object();
        private readonly JavaScriptSerializer _json;

        private string _dataDir;
        private List<DictEntry> _dictEntries = new List<DictEntry>();
        private List<DictEntry> _userDict = new List<DictEntry>();
        private Dictionary<string, List<AssocEntry>> _assocIndex = new Dictionary<string, List<AssocEntry>>();
        private TrieNode _trieRoot = new TrieNode();
        private DictMeta _meta;
        private AppSettings _settings = new AppSettings();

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
                return fallback;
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

        public static Dictionary<string, string> ParseCantoneseChars(string text)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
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
                    if (cols.Length < 2)
                    {
                        continue;
                    }
                    string ch = cols[0];
                    if (!UnicodeHelper.IsSingleCodePoint(ch))
                    {
                        continue;
                    }
                    if (!map.ContainsKey(ch))
                    {
                        map[ch] = cols[1].Trim();
                    }
                }
            }
            return map;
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

        public static Dictionary<string, List<AssocEntry>> BuildAssociationIndex(
            List<KeyValuePair<string, int>> essayPhrases,
            List<string> cantoWords)
        {
            Dictionary<string, List<AssocEntry>> byLead = new Dictionary<string, List<AssocEntry>>();

            if (essayPhrases != null)
            {
                for (int i = 0; i < essayPhrases.Count; i++)
                {
                    string word = essayPhrases[i].Key;
                    int freq = essayPhrases[i].Value;
                    string lead = UnicodeHelper.GetFirstCodePoint(word);
                    List<AssocEntry> arr;
                    if (!byLead.TryGetValue(lead, out arr))
                    {
                        arr = new List<AssocEntry>();
                        byLead[lead] = arr;
                    }
                    arr.Add(new AssocEntry(word, freq, "essay"));
                }

                foreach (KeyValuePair<string, List<AssocEntry>> kv in byLead)
                {
                    List<AssocEntry> arr = kv.Value;
                    arr.Sort(CompareAssocByFreqDesc);
                    if (arr.Count > ASSOC_ESSAY_PER_LEAD)
                    {
                        arr.RemoveRange(ASSOC_ESSAY_PER_LEAD, arr.Count - ASSOC_ESSAY_PER_LEAD);
                    }
                }
            }

            if (cantoWords != null)
            {
                Dictionary<string, List<string>> cantoByLead = new Dictionary<string, List<string>>();
                for (int i = 0; i < cantoWords.Count; i++)
                {
                    string word = cantoWords[i];
                    string lead = UnicodeHelper.GetFirstCodePoint(word);
                    List<string> arr;
                    if (!cantoByLead.TryGetValue(lead, out arr))
                    {
                        arr = new List<string>();
                        cantoByLead[lead] = arr;
                    }
                    arr.Add(word);
                }

                foreach (KeyValuePair<string, List<string>> kv in cantoByLead)
                {
                    string lead = kv.Key;
                    List<string> cantoArr = kv.Value;
                    cantoArr.Sort(CompareStringByCodePointLengthAsc);

                    List<AssocEntry> targetArr;
                    if (!byLead.TryGetValue(lead, out targetArr))
                    {
                        targetArr = new List<AssocEntry>();
                    }

                    HashSet<string> existing = new HashSet<string>();
                    for (int i = 0; i < targetArr.Count; i++)
                    {
                        existing.Add(targetArr[i].Word);
                    }

                    int added = 0;
                    for (int i = 0; i < cantoArr.Count; i++)
                    {
                        if (added >= ASSOC_CANTO_PER_LEAD)
                        {
                            break;
                        }
                        string w = cantoArr[i];
                        if (existing.Contains(w))
                        {
                            continue;
                        }
                        targetArr.Add(new AssocEntry(w, 0, "canto"));
                        existing.Add(w);
                        added++;
                    }

                    if (added > 0)
                    {
                        byLead[lead] = targetArr;
                    }
                }
            }

            return byLead;
        }

        private static int CompareAssocByFreqDesc(AssocEntry a, AssocEntry b)
        {
            return b.Freq.CompareTo(a.Freq);
        }

        private static int CompareStringByCodePointLengthAsc(string a, string b)
        {
            return UnicodeHelper.GetCodePointCount(a).CompareTo(UnicodeHelper.GetCodePointCount(b));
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

        public List<DictEntry> LookupAndRank(string buffer, int maxResults)
        {
            if (string.IsNullOrEmpty(buffer))
            {
                return new List<DictEntry>();
            }

            TrieNode root;
            lock (_lock)
            {
                root = _trieRoot;
            }

            if (root == null)
            {
                return new List<DictEntry>();
            }

            List<TrieNode> frontier = new List<TrieNode>();
            frontier.Add(root);

            for (int i = 0; i < buffer.Length; i++)
            {
                char ch = buffer[i];
                List<TrieNode> nextFrontier = new List<TrieNode>();
                for (int f = 0; f < frontier.Count; f++)
                {
                    TrieNode node = frontier[f];
                    if (ch == '6')
                    {
                        for (int d = 1; d <= 5; d++)
                        {
                            if (node.Next[d] != null)
                            {
                                nextFrontier.Add(node.Next[d]);
                            }
                        }
                    }
                    else
                    {
                        int d = ch - '0';
                        if (d >= 1 && d <= 5 && node.Next[d] != null)
                        {
                            nextFrontier.Add(node.Next[d]);
                        }
                    }
                }
                frontier = nextFrontier;
                if (frontier.Count == 0)
                {
                    return new List<DictEntry>();
                }
            }

            List<DictEntry> matches = new List<DictEntry>();
            for (int i = 0; i < frontier.Count; i++)
            {
                CollectAll(frontier[i], matches);
            }

            int targetLen = buffer.Length;
            matches.Sort(delegate(DictEntry a, DictEntry b)
            {
                bool aExact = a.Code.Length == targetLen;
                bool bExact = b.Code.Length == targetLen;
                if (aExact != bExact)
                {
                    return aExact ? -1 : 1;
                }
                if (b.Freq != a.Freq)
                {
                    return b.Freq.CompareTo(a.Freq);
                }
                return a.Code.Length.CompareTo(b.Code.Length);
            });

            HashSet<string> seen = new HashSet<string>();
            List<DictEntry> unique = new List<DictEntry>();
            for (int i = 0; i < matches.Count; i++)
            {
                DictEntry entry = matches[i];
                if (seen.Add(entry.Char))
                {
                    unique.Add(entry);
                    if (maxResults > 0 && unique.Count >= maxResults)
                    {
                        break;
                    }
                }
            }
            return unique;
        }

        public List<AssocEntry> GetAssociations(string leadChar, int limit)
        {
            List<AssocEntry> result = new List<AssocEntry>();
            if (string.IsNullOrEmpty(leadChar))
            {
                return result;
            }

            lock (_lock)
            {
                List<AssocEntry> found;
                if (_assocIndex.TryGetValue(leadChar, out found))
                {
                    int take = (limit > 0 && found.Count > limit) ? limit : found.Count;
                    for (int i = 0; i < take; i++)
                    {
                        result.Add(found[i]);
                    }
                }
            }
            return result;
        }

        public void RebuildTrieLocked()
        {
            List<DictEntry> combined = new List<DictEntry>(_dictEntries.Count + _userDict.Count);
            combined.AddRange(_dictEntries);
            combined.AddRange(_userDict);
            _trieRoot = BuildTrie(combined);
        }

        public void SetDictionaryInMemory(List<DictEntry> entries, Dictionary<string, List<AssocEntry>> assoc, DictMeta meta)
        {
            lock (_lock)
            {
                _dictEntries = entries ?? new List<DictEntry>();
                _assocIndex = assoc ?? new Dictionary<string, List<AssocEntry>>();
                _meta = meta;
                RebuildTrieLocked();
            }
        }

        public void LoadAllFromDisk()
        {
            LoadSettings();
            LoadUserDict();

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

            lock (_lock)
            {
                _dictEntries = entries;
                _assocIndex = assoc;
                _meta = meta;
                RebuildTrieLocked();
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

        private static void WriteFileAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            File.Move(tmp, path);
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
                                int freq = w.freq > 0 ? w.freq : 999;
                                loaded.Add(new DictEntry(w.@char, w.code, freq, w.jyutping ?? string.Empty));
                            }
                        }
                    }
                }
                catch
                {
                    loaded = new List<DictEntry>();
                }
            }

            lock (_lock)
            {
                _userDict = loaded;
                RebuildTrieLocked();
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
                _userDict.Add(new DictEntry(ch.Trim(), code.Trim(), 999, (jyutping ?? string.Empty).Trim()));
                RebuildTrieLocked();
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
                    RebuildTrieLocked();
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
                    imported.Add(new DictEntry(w.@char.Trim(), w.code.Trim(), 500, (w.jyutping ?? string.Empty).Trim()));
                }
            }

            if (imported.Count > 0)
            {
                lock (_lock)
                {
                    _userDict.AddRange(imported);
                    RebuildTrieLocked();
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
            if (m == null || string.IsNullOrEmpty(m.UpdatedAt) || DictEntryCount == 0)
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
                return "未有字典 — 撳「更新字典」下載。";
            }

            string whenStr = m.UpdatedAt;
            DateTime dt;
            if (DateTime.TryParse(m.UpdatedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dt))
            {
                whenStr = dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            }

            return string.Format(
                "{0:N0} 字 / {1:N0} 組編碼 (連自訂 {2} 個)\r\n來源: rime-stroke + rime-cantonese + rime-essay\r\n粵拼覆蓋: {3:N0} 字　關聯字: {4:N0}\r\n更新於: {5}\r\n資料夾: {6}",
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

            using (HttpClient client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(60);
                client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "T5InputDesktop/1.0");

                ReportProgress(onProgress, "下載緊 rime-stroke 筆畫字典…");
                string strokeText = await client.GetStringAsync(STROKE_SOURCE_URL).ConfigureAwait(false);
                List<KeyValuePair<string, string>> rawEntries = ParseStrokeDict(strokeText);
                if (rawEntries.Count == 0)
                {
                    throw new InvalidDataException("rime-stroke returned no usable entries (format may have changed).");
                }

                Dictionary<string, string> jyutpingMap = new Dictionary<string, string>();
                try
                {
                    ReportProgress(onProgress, "下載緊 rime-cantonese 粵拼…");
                    string charsText = await client.GetStringAsync(CANTONESE_CHARS_URL).ConfigureAwait(false);
                    jyutpingMap = ParseCantoneseChars(charsText);
                }
                catch (Exception ex)
                {
                    ReportProgress(onProgress, "粵拼資料下載失敗：" + ex.Message);
                }

                List<string> cantoWords = new List<string>();
                try
                {
                    ReportProgress(onProgress, "下載緊 rime-cantonese 粵語詞組…");
                    string wordsText = await client.GetStringAsync(CANTONESE_WORDS_URL).ConfigureAwait(false);
                    cantoWords = ParseCantoneseWords(wordsText);
                }
                catch (Exception ex)
                {
                    ReportProgress(onProgress, "粵語詞組下載失敗：" + ex.Message);
                }

                Dictionary<string, int> charFreq = new Dictionary<string, int>();
                List<KeyValuePair<string, int>> essayPhrases = new List<KeyValuePair<string, int>>();
                try
                {
                    ReportProgress(onProgress, "下載緊 rime-essay 真實用字頻率…");
                    string essayText = await client.GetStringAsync(ESSAY_URL).ConfigureAwait(false);
                    ParseEssay(essayText, out charFreq, out essayPhrases);
                }
                catch (Exception ex)
                {
                    ReportProgress(onProgress, "用字頻率下載失敗，將用預設排序：" + ex.Message);
                }

                ReportProgress(onProgress, "整理緊索引…");
                List<DictEntry> entries = new List<DictEntry>();
                HashSet<string> uniqueChars = new HashSet<string>();

                for (int i = 0; i < rawEntries.Count; i++)
                {
                    string ch = rawEntries[i].Key;
                    string code = rawEntries[i].Value;
                    if (!IsKeptCharacter(ch, jyutpingMap))
                    {
                        continue;
                    }
                    int freq = 0;
                    charFreq.TryGetValue(ch, out freq);
                    string jyut = string.Empty;
                    jyutpingMap.TryGetValue(ch, out jyut);

                    entries.Add(new DictEntry(ch, code, freq, jyut));
                    uniqueChars.Add(ch);
                }

                Dictionary<string, List<AssocEntry>> assoc = BuildAssociationIndex(essayPhrases, cantoWords);

                DictMeta meta = new DictMeta();
                meta.StrokeSource = "rime-stroke (CNS11643 全字庫)";
                meta.CantoneseSource = "rime-cantonese (jyut6ping3.chars + .words)";
                meta.FreqSource = "rime-essay (真實語料用字/用詞頻率)";
                meta.EntryCount = entries.Count;
                meta.CharCount = uniqueChars.Count;
                meta.JyutpingMatched = jyutpingMap.Count;
                meta.AssocLeadCount = assoc.Count;
                meta.UpdatedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

                ReportProgress(onProgress, "儲存緊本機字典…");
                SaveDictionaryToDisk(entries, assoc, meta);
                SetDictionaryInMemory(entries, assoc, meta);

                ReportProgress(onProgress, string.Format("完成：{0:N0} 個字，{1:N0} 組編碼，{2:N0} 個關聯字",
                    meta.CharCount, meta.EntryCount, meta.AssocLeadCount));

                return meta;
            }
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
