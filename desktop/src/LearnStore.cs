using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace T5InputDesktop
{
    // Remembers which characters you pick and which character you type after
    // which. Stored only in t5-data\learned.tsv on this computer.
    public class LearnStore
    {
        private const int MaxCount = 20;
        private const int MaxChars = 4000;
        private const int MaxPairs = 8000;

        private readonly object _lock = new object();
        private readonly string _path;
        private Dictionary<string, int> _chars = new Dictionary<string, int>();
        private Dictionary<string, Dictionary<string, int>> _pairs = new Dictionary<string, Dictionary<string, int>>();
        private int _pairCount = 0;
        private bool _dirty = false;

        // Last recorded pick, so an immediate Backspace can take it back.
        private string _lastPrev;
        private string _lastChar;

        public LearnStore(string path)
        {
            _path = path;
        }

        public void Record(string prev, string ch)
        {
            if (string.IsNullOrEmpty(ch))
            {
                return;
            }
            lock (_lock)
            {
                int n;
                _chars.TryGetValue(ch, out n);
                if (n == 0 && _chars.Count >= MaxChars)
                {
                    DropWeakestChars();
                }
                _chars[ch] = Math.Min(MaxCount, n + 1);

                if (!string.IsNullOrEmpty(prev))
                {
                    Dictionary<string, int> next;
                    if (!_pairs.TryGetValue(prev, out next))
                    {
                        next = new Dictionary<string, int>();
                        _pairs[prev] = next;
                    }
                    int m;
                    next.TryGetValue(ch, out m);
                    if (m == 0 && _pairCount >= MaxPairs)
                    {
                        DropWeakestPairs();
                        if (!_pairs.TryGetValue(prev, out next))
                        {
                            next = new Dictionary<string, int>();
                            _pairs[prev] = next;
                        }
                    }
                    if (m == 0)
                    {
                        _pairCount++;
                    }
                    next[ch] = Math.Min(MaxCount, m + 1);
                }

                _lastPrev = prev;
                _lastChar = ch;
                _dirty = true;
            }
        }

        public void UndoLast()
        {
            lock (_lock)
            {
                if (_lastChar == null)
                {
                    return;
                }
                int n;
                if (_chars.TryGetValue(_lastChar, out n))
                {
                    if (n <= 1) _chars.Remove(_lastChar);
                    else _chars[_lastChar] = n - 1;
                }
                Dictionary<string, int> next;
                if (!string.IsNullOrEmpty(_lastPrev) && _pairs.TryGetValue(_lastPrev, out next) && next.TryGetValue(_lastChar, out n))
                {
                    if (n <= 1)
                    {
                        next.Remove(_lastChar);
                        _pairCount--;
                    }
                    else
                    {
                        next[_lastChar] = n - 1;
                    }
                }
                _lastChar = null;
                _lastPrev = null;
                _dirty = true;
            }
        }

        public Dictionary<string, int> CharCounts()
        {
            lock (_lock)
            {
                return new Dictionary<string, int>(_chars);
            }
        }

        // How often `ch` has been typed straight after `prev`.
        public int PairCount(string prev, string ch)
        {
            lock (_lock)
            {
                Dictionary<string, int> next;
                int n = 0;
                if (_pairs.TryGetValue(prev, out next))
                {
                    next.TryGetValue(ch, out n);
                }
                return n;
            }
        }

        // Characters typed after `prev` at least twice, most frequent first.
        public List<string> NextChars(string prev, int limit)
        {
            List<KeyValuePair<string, int>> found = new List<KeyValuePair<string, int>>();
            lock (_lock)
            {
                Dictionary<string, int> next;
                if (!string.IsNullOrEmpty(prev) && _pairs.TryGetValue(prev, out next))
                {
                    foreach (KeyValuePair<string, int> kv in next)
                    {
                        if (kv.Value >= 2)
                        {
                            found.Add(kv);
                        }
                    }
                }
            }
            found.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
            {
                return a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key);
            });
            List<string> result = new List<string>();
            for (int i = 0; i < found.Count && i < limit; i++)
            {
                result.Add(found[i].Key);
            }
            return result;
        }

        public void Clear()
        {
            lock (_lock)
            {
                _chars.Clear();
                _pairs.Clear();
                _pairCount = 0;
                _lastChar = null;
                _lastPrev = null;
                _dirty = true;
            }
            SaveIfDirty();
        }

        public void Load()
        {
            if (!File.Exists(_path))
            {
                return;
            }
            try
            {
                string[] lines = File.ReadAllLines(_path, Encoding.UTF8);
                lock (_lock)
                {
                    foreach (string line in lines)
                    {
                        string[] cols = line.Split('\t');
                        int n;
                        if (cols.Length == 3 && cols[0] == "c" && int.TryParse(cols[2], out n))
                        {
                            _chars[cols[1]] = n;
                        }
                        else if (cols.Length == 4 && cols[0] == "p" && int.TryParse(cols[3], out n))
                        {
                            Dictionary<string, int> next;
                            if (!_pairs.TryGetValue(cols[1], out next))
                            {
                                next = new Dictionary<string, int>();
                                _pairs[cols[1]] = next;
                            }
                            next[cols[2]] = n;
                            _pairCount++;
                        }
                    }
                }
            }
            catch (IOException)
            {
                // A missing or locked file only means we start without history.
            }
        }

        public void SaveIfDirty()
        {
            StringBuilder sb = new StringBuilder();
            lock (_lock)
            {
                if (!_dirty)
                {
                    return;
                }
                foreach (KeyValuePair<string, int> kv in _chars)
                {
                    sb.Append("c\t").Append(kv.Key).Append('\t').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
                foreach (KeyValuePair<string, Dictionary<string, int>> p in _pairs)
                {
                    foreach (KeyValuePair<string, int> kv in p.Value)
                    {
                        sb.Append("p\t").Append(p.Key).Append('\t').Append(kv.Key).Append('\t').Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
                    }
                }
                _dirty = false;
            }
            try
            {
                DictManager.WriteFileAtomic(_path, sb.ToString());
            }
            catch (Exception ex)
            {
                if (!(ex is IOException) && !(ex is UnauthorizedAccessException))
                {
                    throw;
                }
                lock (_lock)
                {
                    _dirty = true;
                }
            }
        }

        // Forgets pairs typed only once; everything only if none are that weak.
        private void DropWeakestPairs()
        {
            int before = _pairCount;
            foreach (string prev in new List<string>(_pairs.Keys))
            {
                Dictionary<string, int> next = _pairs[prev];
                foreach (string ch in new List<string>(next.Keys))
                {
                    if (next[ch] <= 1)
                    {
                        next.Remove(ch);
                        _pairCount--;
                    }
                }
                if (next.Count == 0)
                {
                    _pairs.Remove(prev);
                }
            }
            if (_pairCount == before)
            {
                _pairs.Clear();
                _pairCount = 0;
            }
        }

        private void DropWeakestChars()
        {
            List<string> weak = new List<string>();
            foreach (KeyValuePair<string, int> kv in _chars)
            {
                if (kv.Value <= 1)
                {
                    weak.Add(kv.Key);
                }
            }
            if (weak.Count == 0)
            {
                _chars.Clear();
                return;
            }
            foreach (string k in weak)
            {
                _chars.Remove(k);
            }
        }
    }
}
