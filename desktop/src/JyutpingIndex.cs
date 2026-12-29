// 粵拼 input: every word and every reading, keyed by its letters without tones
// ("ngo5 dei6" is typed "ngodei").
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace T5InputDesktop
{
    public class JyutEntry
    {
        public string Key;
        public string Text;
        public int Freq;
        public string Reading;

        public JyutEntry(string key, string text, int freq, string reading)
        {
            Key = key;
            Text = text;
            Freq = freq;
            Reading = reading;
        }
    }

    public class JyutpingIndex
    {
        private const int MaxWordLength = 8;
        private List<JyutEntry> _sorted = new List<JyutEntry>(); // by Key

        public int Count
        {
            get { return _sorted.Count; }
        }

        // "ngo5 dei6" -> "ngodei". Null when it is not plain Jyutping.
        public static string Key(string reading)
        {
            if (string.IsNullOrEmpty(reading))
            {
                return null;
            }
            StringBuilder key = new StringBuilder();
            foreach (char c in reading)
            {
                if (c >= 'a' && c <= 'z') key.Append(c);
                else if (c >= 'A' && c <= 'Z') key.Append(char.ToLowerInvariant(c));
                else if (c != ' ' && !(c >= '1' && c <= '6')) return null;
            }
            return key.Length == 0 ? null : key.ToString();
        }

        // Builds from the rime-cantonese character and word lists. Only characters
        // in `kept` (the ones the stroke dictionary offers) are included.
        public static List<JyutEntry> Build(string charsText, string wordsText,
            Dictionary<string, int> charFreq, Dictionary<string, int> wordFreq, HashSet<string> kept)
        {
            List<JyutEntry> entries = new List<JyutEntry>();
            HashSet<string> seen = new HashSet<string>();

            foreach (string[] cols in Lines(charsText))
            {
                string ch = cols[0];
                string key = cols.Length >= 2 ? Key(cols[1].Trim()) : null;
                if (key == null || !kept.Contains(ch) || !seen.Add(ch + "\t" + key))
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
                int freq;
                charFreq.TryGetValue(ch, out freq);
                // A rare reading must not push its character above common ones.
                entries.Add(new JyutEntry(key, ch, (int)(freq * Math.Max(weight, 1.0) / 100.0), cols[1].Trim()));
            }

            foreach (string[] cols in Lines(wordsText))
            {
                if (cols.Length < 2)
                {
                    continue;
                }
                string word = cols[0];
                List<string> chars = UnicodeHelper.SplitCodePoints(word);
                string key = Key(cols[1].Trim());
                if (key == null || chars.Count < 2 || chars.Count > MaxWordLength
                    || !chars.TrueForAll(kept.Contains) || !seen.Add(word + "\t" + key))
                {
                    continue;
                }
                int freq;
                wordFreq.TryGetValue(word, out freq);
                entries.Add(new JyutEntry(key, word, freq, cols[1].Trim()));
            }
            return entries;
        }

        private static IEnumerable<string[]> Lines(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                yield break;
            }
            using (StringReader reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length > 0 && line[0] != '#' && line.IndexOf('\t') > 0)
                    {
                        yield return line.Split('\t');
                    }
                }
            }
        }

        public void Load(List<JyutEntry> entries)
        {
            List<JyutEntry> sorted = new List<JyutEntry>(entries);
            sorted.Sort(delegate(JyutEntry a, JyutEntry b) { return string.CompareOrdinal(a.Key, b.Key); });
            _sorted = sorted;
        }

        // Entries spelled exactly `key`, or longer ones starting with it.
        public List<JyutEntry> Find(string key, bool exact)
        {
            List<JyutEntry> found = new List<JyutEntry>();
            List<JyutEntry> all = _sorted;
            int low = 0, high = all.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (string.CompareOrdinal(all[mid].Key, key) < 0) low = mid + 1;
                else high = mid;
            }
            for (int i = low; i < all.Count && all[i].Key.StartsWith(key, StringComparison.Ordinal); i++)
            {
                if ((all[i].Key.Length == key.Length) == exact)
                {
                    found.Add(all[i]);
                }
            }
            return found;
        }

        public string Save()
        {
            StringBuilder sb = new StringBuilder(_sorted.Count * 24);
            foreach (JyutEntry e in _sorted)
            {
                sb.Append(e.Key).Append('\t').Append(e.Text).Append('\t')
                    .Append(e.Freq.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(e.Reading).Append('\n');
            }
            return sb.ToString();
        }

        public static List<JyutEntry> Parse(string text)
        {
            List<JyutEntry> entries = new List<JyutEntry>();
            foreach (string[] cols in Lines(text))
            {
                int freq;
                if (cols.Length >= 4 && int.TryParse(cols[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out freq))
                {
                    entries.Add(new JyutEntry(cols[0], cols[1], freq, cols[3]));
                }
            }
            return entries;
        }
    }
}
