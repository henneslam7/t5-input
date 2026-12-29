using System;
using System.Text;
using System.Collections.Generic;

namespace T5InputDesktop
{
    public class InputEngine
    {
        public const int PageSize = 9;
        public const int MaxLookupResults = 90;

        private const int PickerNone = 0;
        private const int PickerPunct = 1;
        private const int PickerEmoji = 2;

        private readonly DictManager _dict;
        private bool _isEnabled = true;
        private bool _isChineseMode = true;
        private int _pickerMode = PickerNone;
        private bool _openDoubleQuote = true;
        private string _inputBuffer = string.Empty;
        private List<DictEntry> _candidates = new List<DictEntry>();
        private int _selectionIndex = 0;
        private List<AssocEntry> _relatedWords = new List<AssocEntry>();
        private string _lastCommittedChar = string.Empty;
        // Last one or two characters typed in a row, for suggestions and learning.
        private string _context = string.Empty;
        private DateTime _lastCommitAt = DateTime.MinValue;

        public const int RelatedSeconds = 6;
        public const int ContextSeconds = 15;

        // Replaceable so tests can move time forward.
        public Func<DateTime> Clock = delegate { return DateTime.UtcNow; };

        // Set by the keyboard hook before each key.
        public bool CapsLockOn { get; set; }

        public bool HasContext
        {
            get { return _context.Length > 0; }
        }

        private static readonly DictEntry[] PunctuationList = new DictEntry[]
        {
            // Page 1
            new DictEntry("，", "", 0, ""),
            new DictEntry("。", "", 0, ""),
            new DictEntry("、", "", 0, ""),
            new DictEntry("？", "", 0, ""),
            new DictEntry("！", "", 0, ""),
            new DictEntry("：", "", 0, ""),
            new DictEntry("；", "", 0, ""),
            new DictEntry("「", "", 0, ""),
            new DictEntry("」", "", 0, ""),
            // Page 2
            new DictEntry("（", "", 0, ""),
            new DictEntry("）", "", 0, ""),
            new DictEntry("《", "", 0, ""),
            new DictEntry("》", "", 0, ""),
            new DictEntry("『", "", 0, ""),
            new DictEntry("』", "", 0, ""),
            new DictEntry("……", "", 0, ""),
            new DictEntry("——", "", 0, ""),
            new DictEntry("～", "", 0, ""),
            // Page 3
            new DictEntry("・", "", 0, ""),
            new DictEntry("·", "", 0, ""),
            new DictEntry("—", "", 0, ""),
            new DictEntry("“", "", 0, ""),
            new DictEntry("”", "", 0, ""),
            new DictEntry("‘", "", 0, ""),
            new DictEntry("’", "", 0, ""),
            new DictEntry("【", "", 0, ""),
            new DictEntry("】", "", 0, ""),
            // Page 4
            new DictEntry("〈", "", 0, ""),
            new DictEntry("〉", "", 0, ""),
            new DictEntry("／", "", 0, ""),
            new DictEntry("＼", "", 0, ""),
            new DictEntry("＋", "", 0, ""),
            new DictEntry("－", "", 0, ""),
            new DictEntry("×", "", 0, ""),
            new DictEntry("÷", "", 0, ""),
            new DictEntry("＝", "", 0, "")
        };

        private static readonly DictEntry[] EmojiList = new DictEntry[]
        {
            // Page 1
            new DictEntry("😂", "", 0, ""),
            new DictEntry("🤣", "", 0, ""),
            new DictEntry("😊", "", 0, ""),
            new DictEntry("😁", "", 0, ""),
            new DictEntry("😅", "", 0, ""),
            new DictEntry("😉", "", 0, ""),
            new DictEntry("😍", "", 0, ""),
            new DictEntry("🥰", "", 0, ""),
            new DictEntry("😎", "", 0, ""),
            // Page 2
            new DictEntry("😭", "", 0, ""),
            new DictEntry("😢", "", 0, ""),
            new DictEntry("😡", "", 0, ""),
            new DictEntry("😱", "", 0, ""),
            new DictEntry("🤔", "", 0, ""),
            new DictEntry("🙄", "", 0, ""),
            new DictEntry("😴", "", 0, ""),
            new DictEntry("🤯", "", 0, ""),
            new DictEntry("🥺", "", 0, ""),
            // Page 3
            new DictEntry("👍", "", 0, ""),
            new DictEntry("👎", "", 0, ""),
            new DictEntry("👏", "", 0, ""),
            new DictEntry("🙏", "", 0, ""),
            new DictEntry("👌", "", 0, ""),
            new DictEntry("✌️", "", 0, ""),
            new DictEntry("🤝", "", 0, ""),
            new DictEntry("💪", "", 0, ""),
            new DictEntry("🙌", "", 0, ""),
            // Page 4
            new DictEntry("❤️", "", 0, ""),
            new DictEntry("🔥", "", 0, ""),
            new DictEntry("✨", "", 0, ""),
            new DictEntry("🎉", "", 0, ""),
            new DictEntry("💯", "", 0, ""),
            new DictEntry("⚡", "", 0, ""),
            new DictEntry("💡", "", 0, ""),
            new DictEntry("⭐", "", 0, ""),
            new DictEntry("💔", "", 0, ""),
            // Page 5
            new DictEntry("✅", "", 0, ""),
            new DictEntry("❌", "", 0, ""),
            new DictEntry("⚠️", "", 0, ""),
            new DictEntry("📌", "", 0, ""),
            new DictEntry("📅", "", 0, ""),
            new DictEntry("📎", "", 0, ""),
            new DictEntry("🚀", "", 0, ""),
            new DictEntry("👀", "", 0, ""),
            new DictEntry("💬", "", 0, ""),
            // Page 6
            new DictEntry("☕", "", 0, ""),
            new DictEntry("🍺", "", 0, ""),
            new DictEntry("🍜", "", 0, ""),
            new DictEntry("🍰", "", 0, ""),
            new DictEntry("🎁", "", 0, ""),
            new DictEntry("💰", "", 0, ""),
            new DictEntry("🎵", "", 0, ""),
            new DictEntry("🏠", "", 0, ""),
            new DictEntry("☀️", "", 0, "")
        };

        public event Action<string> CommitText;
        public event Action StateChanged;
        public event Action<string, bool, bool> ModeChanged;

        public InputEngine(DictManager dict)
        {
            _dict = dict;
        }

        public bool IsEnabled
        {
            get { return _isEnabled; }
        }

        public bool IsChineseMode
        {
            get { return _isChineseMode; }
        }

        public bool IsPunctuationMode
        {
            get { return _pickerMode == PickerPunct; }
        }

        public bool IsEmojiMode
        {
            get { return _pickerMode == PickerEmoji; }
        }

        public bool IsPickerOpen
        {
            get { return _pickerMode != PickerNone; }
        }

        public string InputBuffer
        {
            get { return _inputBuffer; }
        }

        public List<DictEntry> Candidates
        {
            get { return _candidates; }
        }

        public int SelectionIndex
        {
            get { return _selectionIndex; }
        }

        public int PageIndex
        {
            get { return _selectionIndex / PageSize; }
        }

        public int PageOffset
        {
            get { return PageIndex * PageSize; }
        }

        public List<AssocEntry> RelatedWords
        {
            get { return _relatedWords; }
        }

        public string LastCommittedChar
        {
            get { return _lastCommittedChar; }
        }

        public static string GetStrokeIcon(char digit)
        {
            if (digit == '1') return "一";
            if (digit == '2') return "丨";
            if (digit == '3') return "丿";
            if (digit == '4') return "丶";
            if (digit == '5') return "乙";
            if (digit == '6') return "＊";
            return digit.ToString();
        }

        public static string FormatStrokeIcons(string buffer)
        {
            if (string.IsNullOrEmpty(buffer))
            {
                return string.Empty;
            }
            string[] icons = new string[buffer.Length];
            for (int i = 0; i < buffer.Length; i++)
            {
                icons[i] = GetStrokeIcon(buffer[i]);
            }
            return string.Join(string.Empty, icons);
        }

        // The letter that types a stroke code ('1' to '6') in the chosen layout.
        public static char StrokeLetter(char digit, bool swapRows)
        {
            const string Standard = "UIOJKL";
            const string Swapped = "JKLUIO";
            return (swapRows ? Swapped : Standard)[digit - '1'];
        }

        // "U一 I丨 O丿 J丶 K乙 L＊", or the swapped rows.
        public static string KeyHint(bool swapRows)
        {
            StringBuilder sb = new StringBuilder();
            for (char digit = '1'; digit <= '6'; digit++)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(StrokeLetter(digit, swapRows)).Append(GetStrokeIcon(digit));
            }
            return sb.ToString();
        }

        private static char MapVkToStroke(int vkCode, bool swapRows)
        {
            if (vkCode >= 0x41 && vkCode <= 0x5A) // letters follow the layout; the numpad never moves
            {
                for (char digit = '1'; digit <= '6'; digit++)
                {
                    if (StrokeLetter(digit, swapRows) == vkCode) return digit;
                }
                return '\0';
            }
            switch (vkCode)
            {
                case 0x67: // Numpad7
                    return '1';
                case 0x68: // Numpad8
                    return '2';
                case 0x69: // Numpad9
                    return '3';
                case 0x64: // Numpad4
                    return '4';
                case 0x65: // Numpad5
                    return '5';
                case 0x66: // Numpad6
                    return '6';
                default:
                    return '\0';
            }
        }

        public void ToggleEnabled()
        {
            SetEnabled(!_isEnabled);
        }

        public void SetEnabled(bool enabled)
        {
            if (_isEnabled == enabled)
            {
                return;
            }
            _isEnabled = enabled;
            if (!_isEnabled)
            {
                ResetTransientState();
            }
#if HOME
            else if (_dict.Settings.GameMode)
            {
                // Asking for T5 in a game always means Chinese.
                _isChineseMode = true;
            }
#endif
            RaiseModeChanged(_isEnabled ? (_isChineseMode ? "中 T5" : "EN") : "T5 已暫停", _isChineseMode, _isEnabled);
            RaiseStateChanged();
        }

        // Switches between strokes and 粵拼.
        public void ToggleInputMethod()
        {
            if (!_isEnabled)
            {
                return;
            }
            ResetTransientState();
            _dict.Settings.Jyutping = !_dict.Settings.Jyutping;
            _dict.SaveSettings();
            _isChineseMode = true;
            RaiseModeChanged(_dict.Settings.Jyutping ? "粵拼" : "筆畫", _isChineseMode, _isEnabled);
            RaiseStateChanged();
        }

        public void ToggleChineseMode()
        {
            if (!_isEnabled)
            {
                return;
            }
            SetChineseMode(!_isChineseMode);
        }

        public void SetChineseMode(bool chinese)
        {
            if (_isChineseMode == chinese)
            {
                return;
            }
            _isChineseMode = chinese;
            ResetTransientState();
            RaiseModeChanged(_isChineseMode ? "中 T5" : "EN", _isChineseMode, _isEnabled);
            RaiseStateChanged();
        }

        public void ResetTransientState()
        {
            bool changed = IsPickerOpen || _inputBuffer.Length > 0 || _candidates.Count > 0 || _relatedWords.Count > 0;
            _pickerMode = PickerNone;
            _inputBuffer = string.Empty;
            _candidates = new List<DictEntry>();
            _selectionIndex = 0;
            _relatedWords = new List<AssocEntry>();
            _context = string.Empty;
            if (changed)
            {
                RaiseStateChanged();
            }
        }

        // Hides stale suggestions, so number keys go back to typing numbers.
        public void ExpireIfIdle()
        {
            double idle = (Clock() - _lastCommitAt).TotalSeconds;
            if (_context.Length > 0 && idle >= ContextSeconds && _inputBuffer.Length == 0)
            {
                _context = string.Empty;
            }
            if (_relatedWords.Count > 0 && idle >= RelatedSeconds)
            {
                _relatedWords = new List<AssocEntry>();
                RaiseStateChanged();
            }
        }

        // A key is going to the application, so the cursor has moved on.
        private bool PassThrough(int vkCode)
        {
            if (vkCode == NativeMethods.VK_BACK && _context.Length > 0 && _dict.Settings.Learning)
            {
                _dict.Learned.UndoLast();
            }
            ResetTransientState();
            return false;
        }

        private void Remember(string text)
        {
            foreach (string ch in UnicodeHelper.SplitCodePoints(text))
            {
                if (_dict.Settings.Learning)
                {
                    _dict.Learned.Record(UnicodeHelper.GetLastCodePoints(_context, 1), ch);
                }
                _context = UnicodeHelper.GetLastCodePoints(_context + ch, 2);
            }
            _lastCommittedChar = UnicodeHelper.GetLastCodePoints(_context, 1);
            _lastCommitAt = Clock();
        }

        public void SwitchPickerMode(bool toEmoji)
        {
            _pickerMode = toEmoji ? PickerEmoji : PickerPunct;
            _inputBuffer = string.Empty;
            _relatedWords = new List<AssocEntry>();
            _candidates = new List<DictEntry>(toEmoji ? EmojiList : PunctuationList);
            _selectionIndex = 0;
            RaiseStateChanged();
        }

        private string TryMapFullWidthPunctuation(int vkCode, bool shift, out bool isDoubleQuote)
        {
            isDoubleQuote = false;
            if (!_dict.Settings.FullWidthPunctuation)
            {
                return null;
            }

            if (shift)
            {
                switch (vkCode)
                {
                    case 0x31: return "！"; // !
                    case 0xBF: return "？"; // ?
                    case 0xBA: return "："; // :
                    case 0x39: return "（"; // (
                    case 0x30: return "）"; // )
                    case 0xBC: return "《"; // <
                    case 0xBE: return "》"; // >
                    case 0xDB: return "『"; // {
                    case 0xDD: return "』"; // }
                    case 0xDE:
                        isDoubleQuote = true;
                        return _openDoubleQuote ? "“" : "”"; // "
                    case 0xDC: return "｜"; // |
                    case 0xBD: return "——"; // _
                    case 0x36: return "……"; // ^
                    case 0xC0: return "～"; // ~
                    default: return null;
                }
            }
            else
            {
                switch (vkCode)
                {
                    case 0xBC: return "，"; // ,
                    case 0xBE: return "。"; // .
                    case 0xBA: return "；"; // ;
                    case 0xDC: return "、"; // \
                    case 0xDB: return "「"; // [
                    case 0xDD: return "」"; // ]
                    case 0xBF: return "／"; // /
                    default: return null;
                }
            }
        }

        private void CommitPunctuationText(string punct, bool isDoubleQuote)
        {
            if (isDoubleQuote)
            {
                _openDoubleQuote = !_openDoubleQuote;
            }

            string prefix = string.Empty;
            if (_inputBuffer.Length > 0 && _candidates.Count > 0)
            {
                prefix = _candidates[_selectionIndex].Char;
            }

            _pickerMode = PickerNone;
            _inputBuffer = string.Empty;
            _candidates = new List<DictEntry>();
            _selectionIndex = 0;
            _relatedWords = new List<AssocEntry>();
            Remember(prefix);
            _context = string.Empty;
            _lastCommittedChar = string.Empty;

            RaiseStateChanged();
            RaiseCommitText(prefix + punct);
        }

        private void OpenPunctuationPicker()
        {
            string autoCommit = string.Empty;
            if (!IsPickerOpen && _inputBuffer.Length > 0 && _candidates.Count > 0)
            {
                autoCommit = _candidates[_selectionIndex].Char;
            }

            _pickerMode = PickerPunct;
            _inputBuffer = string.Empty;
            _relatedWords = new List<AssocEntry>();
            _candidates = new List<DictEntry>(PunctuationList);
            _selectionIndex = 0;
            Remember(autoCommit);
            _context = string.Empty;
            RaiseStateChanged();

            if (!string.IsNullOrEmpty(autoCommit))
            {
                RaiseCommitText(autoCommit);
            }
        }

        private const int MaxInputLength = 40;

        // A key that adds to what is being typed: a letter in 粵拼, else a stroke.
        private bool IsInputKey(int vkCode)
        {
            return _dict.Settings.Jyutping
                ? vkCode >= 0x41 && vkCode <= 0x5A
                : MapVkToStroke(vkCode, _dict.Settings.SwapKeyRows) != '\0';
        }

        public bool HandleKeyDown(int vkCode, bool ctrl, bool alt, bool win, bool shift)
        {
#if HOME
            // Game mode: sending or cancelling a chat line hands the keys back.
            // The game still receives the Enter or Esc.
            if (_isEnabled && _dict.Settings.GameMode && !alt && !win
                && (vkCode == NativeMethods.VK_RETURN || vkCode == NativeMethods.VK_ESCAPE)
                && _inputBuffer.Length == 0 && !IsPickerOpen
                && !(vkCode == NativeMethods.VK_ESCAPE && _relatedWords.Count > 0))
            {
                SetEnabled(false);
                return false;
            }
#endif

            if (!_isEnabled || !_isChineseMode || ctrl || alt || win)
            {
                return IsModifierKey(vkCode) ? false : PassThrough(vkCode);
            }

            if (IsModifierKey(vkCode))
            {
                return false;
            }

            // With Caps Lock on, letters are typed as letters.
            if (CapsLockOn && vkCode >= 0x41 && vkCode <= 0x5A)
            {
                return PassThrough(vkCode);
            }

            if (shift)
            {
                bool isQuote;
                string punct = TryMapFullWidthPunctuation(vkCode, true, out isQuote);
                if (punct != null)
                {
                    CommitPunctuationText(punct, isQuote);
                    return true;
                }
                return PassThrough(vkCode);
            }

            if (IsPickerOpen)
            {
                if (vkCode == 0xC0)
                {
                    if (_pickerMode == PickerPunct)
                    {
                        SwitchPickerMode(true);
                    }
                    else
                    {
                        ResetTransientState();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_TAB)
                {
                    SwitchPickerMode(_pickerMode == PickerPunct);
                    return true;
                }
                if (vkCode == NativeMethods.VK_ESCAPE || vkCode == NativeMethods.VK_BACK)
                {
                    ResetTransientState();
                    return true;
                }
                if (vkCode == NativeMethods.VK_SPACE || vkCode == NativeMethods.VK_RETURN)
                {
                    if (_candidates.Count > 0)
                    {
                        CommitCandidateAt(_selectionIndex);
                    }
                    else
                    {
                        ResetTransientState();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_RIGHT || vkCode == NativeMethods.VK_DOWN || vkCode == NativeMethods.VK_OEM_PLUS)
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Min(_selectionIndex + 1, _candidates.Count - 1);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_LEFT || vkCode == NativeMethods.VK_UP || vkCode == NativeMethods.VK_OEM_MINUS)
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Max(_selectionIndex - 1, 0);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_NEXT) // PageDown
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Min(_selectionIndex + PageSize, _candidates.Count - 1);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_PRIOR) // PageUp
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Max(_selectionIndex - PageSize, 0);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode >= 0x31 && vkCode <= 0x39)
                {
                    int target = PageOffset + (vkCode - 0x31);
                    if (target < _candidates.Count)
                    {
                        CommitCandidateAt(target);
                    }
                    return true;
                }

                // Stroke key closes picker and begins composition seamlessly
                if (IsInputKey(vkCode))
                {
                    _pickerMode = PickerNone;
                    _candidates = new List<DictEntry>();
                    _selectionIndex = 0;
                    // Fall through to stroke handling below
                }
                else
                {
                    return PassThrough(vkCode);
                }
            }

            // Backtick (`) opens the punctuation picker
            if (vkCode == 0xC0)
            {
                OpenPunctuationPicker();
                return true;
            }

            // Direct unshifted full-width punctuation
            bool unusedQuote;
            string directPunct = TryMapFullWidthPunctuation(vkCode, false, out unusedQuote);
            if (directPunct != null)
            {
                CommitPunctuationText(directPunct, unusedQuote);
                return true;
            }

            if (IsInputKey(vkCode))
            {
                if (_inputBuffer.Length >= MaxInputLength)
                {
                    return true;
                }
                _inputBuffer += _dict.Settings.Jyutping
                    ? (char)('a' + (vkCode - 0x41))
                    : MapVkToStroke(vkCode, _dict.Settings.SwapKeyRows);
                _relatedWords = new List<AssocEntry>();
                UpdateCandidates();
                return true;
            }

            if (_inputBuffer.Length > 0)
            {
                if (vkCode == NativeMethods.VK_BACK)
                {
                    _inputBuffer = _inputBuffer.Substring(0, _inputBuffer.Length - 1);
                    UpdateCandidates();
                    return true;
                }
                if (vkCode == NativeMethods.VK_ESCAPE)
                {
                    _inputBuffer = string.Empty;
                    _candidates = new List<DictEntry>();
                    _selectionIndex = 0;
                    _relatedWords = new List<AssocEntry>();
                    RaiseStateChanged();
                    return true;
                }
                if (vkCode == NativeMethods.VK_SPACE || vkCode == NativeMethods.VK_RETURN)
                {
                    if (_candidates.Count > 0)
                    {
                        CommitCandidateAt(_selectionIndex);
                    }
                    else
                    {
                        _inputBuffer = string.Empty;
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_RIGHT || vkCode == NativeMethods.VK_DOWN || vkCode == NativeMethods.VK_OEM_PLUS)
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Min(_selectionIndex + 1, _candidates.Count - 1);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_LEFT || vkCode == NativeMethods.VK_UP || vkCode == NativeMethods.VK_OEM_MINUS)
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Max(_selectionIndex - 1, 0);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_NEXT) // PageDown
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Min(_selectionIndex + PageSize, _candidates.Count - 1);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode == NativeMethods.VK_PRIOR) // PageUp
                {
                    if (_candidates.Count > 0)
                    {
                        _selectionIndex = Math.Max(_selectionIndex - PageSize, 0);
                        RaiseStateChanged();
                    }
                    return true;
                }
                if (vkCode >= 0x31 && vkCode <= 0x39) // Top-row 1..9
                {
                    int target = PageOffset + (vkCode - 0x31);
                    if (target < _candidates.Count)
                    {
                        CommitCandidateAt(target);
                    }
                    return true;
                }
                if (vkCode >= 0x41 && vkCode <= 0x5A) // Stray A-Z mid-composition
                {
                    return true;
                }

                // Other keys cancel composition and pass through cleanly
                return PassThrough(vkCode);
            }

            if (_relatedWords.Count > 0)
            {
                if (vkCode == NativeMethods.VK_ESCAPE)
                {
                    _relatedWords = new List<AssocEntry>();
                    RaiseStateChanged();
                    return true;
                }
                if (vkCode >= 0x31 && vkCode <= 0x39 && _dict.Settings.RelatedNumberKeys)
                {
                    int idx = vkCode - 0x31;
                    if (idx < _relatedWords.Count && (Clock() - _lastCommitAt).TotalSeconds < RelatedSeconds)
                    {
                        CommitRelatedAt(idx);
                        return true;
                    }
                }
            }

            // Any other key clears the related strip and passes through
            return PassThrough(vkCode);
        }

        private static bool IsModifierKey(int vkCode)
        {
            return vkCode == NativeMethods.VK_SHIFT
                || vkCode == NativeMethods.VK_LSHIFT
                || vkCode == NativeMethods.VK_RSHIFT
                || vkCode == NativeMethods.VK_CONTROL
                || vkCode == NativeMethods.VK_LCONTROL
                || vkCode == NativeMethods.VK_RCONTROL
                || vkCode == NativeMethods.VK_MENU
                || vkCode == NativeMethods.VK_LMENU
                || vkCode == NativeMethods.VK_RMENU
                || vkCode == NativeMethods.VK_LWIN
                || vkCode == NativeMethods.VK_RWIN;
        }

        private void UpdateCandidates()
        {
            if (string.IsNullOrEmpty(_inputBuffer))
            {
                _candidates = new List<DictEntry>();
                _selectionIndex = 0;
                RaiseStateChanged();
                return;
            }

            _candidates = _dict.Settings.Jyutping
                ? _dict.LookupJyutping(_inputBuffer, MaxLookupResults)
                : _dict.LookupAndRank(_inputBuffer, MaxLookupResults);
            _selectionIndex = 0;
            RaiseStateChanged();
        }

        public void CommitCandidateAt(int index)
        {
            if (index < 0 || index >= _candidates.Count)
            {
                return;
            }

            string ch = _candidates[index].Char;
            int consumed = _candidates[index].Consumed;
            bool wasPicker = IsPickerOpen;
            // 粵拼 letters after the chosen word stay, ready for the next one.
            string left = !wasPicker && consumed > 0 && consumed < _inputBuffer.Length
                ? _inputBuffer.Substring(consumed) : string.Empty;
            _pickerMode = PickerNone;
            _inputBuffer = string.Empty;
            _candidates = new List<DictEntry>();
            _selectionIndex = 0;

            if (wasPicker)
            {
                _relatedWords = new List<AssocEntry>();
                _context = string.Empty;
                _lastCommittedChar = string.Empty;
            }
            else
            {
                Remember(ch);
                if (left.Length > 0)
                {
                    _inputBuffer = left;
                    _relatedWords = new List<AssocEntry>();
                    UpdateCandidates();
                }
                else
                {
                    RefreshRelated();
                }
            }

            RaiseStateChanged();
            RaiseCommitText(ch);
        }

        public void CommitRelatedAt(int index)
        {
            if (index < 0 || index >= _relatedWords.Count)
            {
                return;
            }

            string rest = _relatedWords[index].Rest;
            Remember(rest);
            RefreshRelated();

            RaiseStateChanged();
            if (!string.IsNullOrEmpty(rest))
            {
                RaiseCommitText(rest);
            }
        }

        private void RefreshRelated()
        {
            _relatedWords = _dict.GetAssociations(_context, PageSize);
        }

        private void RaiseCommitText(string text)
        {
            Action<string> handler = CommitText;
            if (handler != null)
            {
                handler(text);
            }
        }

        private void RaiseStateChanged()
        {
            Action handler = StateChanged;
            if (handler != null)
            {
                handler();
            }
        }

        private void RaiseModeChanged(string toastText, bool isChinese, bool isEnabled)
        {
            Action<string, bool, bool> handler = ModeChanged;
            if (handler != null)
            {
                handler(toastText, isChinese, isEnabled);
            }
        }
    }
}
