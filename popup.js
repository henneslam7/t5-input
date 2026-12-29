(function () {
  'use strict';

  const STROKE_ICONS = { '1': '一', '2': '丨', '3': '丿', '4': '丶', '5': '乙', '6': '＊' };
  const KEY_MAP = { u: '1', i: '2', o: '3', j: '4', k: '5', l: '6' };
  // J K L = 一丨丿 and U I O = 丶乙＊, as on macOS. The numpad never moves.
  const SWAPPED_KEY_MAP = { j: '1', k: '2', l: '3', u: '4', i: '5', o: '6' };
  const NUMPAD_MAP = {
    Numpad7: '1', Numpad8: '2', Numpad9: '3',
    Numpad4: '4', Numpad5: '5', Numpad6: '6'
  };
  const USER_DICT_KEY = 't5_user_dict';
  const LEARNED_KEY = 't5_learned';
  const SETTINGS_KEY = 't5_settings';
  const MAX_RENDER = 80;
  const RELATED_MS = 6000;
  const LEARN_STEP = 300000;
  const MAX_COUNT = 20;
  const CHAR_SIZES = { small: '20px', medium: '24px', large: '30px' };
  const PANEL_SWATCHES = ['#1f2a44', '#1e3a2f', '#3b2a4a', '#4a3426', '#f3e9d2', '#dcebfa', '#f8e1e7'];
  const ACCENT_SWATCHES = ['#1d5fbf', '#1f7a4d', '#6b3fa0', '#d6336c', '#f08c00', '#ffd23f'];
  const DEFAULT_SETTINGS = {
    theme: 'system', panel: '#1f2a44', accent: '', size: 'medium',
    nextStroke: true, keyGuide: true, numberKeys: true, learning: true, swapRows: false, jyutping: false
  };

  // --- DOM ---
  const $ = (id) => document.getElementById(id);
  const modeBtn = $('mode-btn');
  const textarea = $('textarea');
  const relatedBar = $('related-bar');
  const candidateBox = $('candidate-box');
  const candGrid = $('cand-grid');
  const keyGrid = $('key-grid');
  const settingsPanel = $('settings');
  const statusLine = $('status-line');
  const refreshDictBtn = $('refresh-dict-btn');
  const addWordForm = $('add-word-form');
  const darkQuery = window.matchMedia('(prefers-color-scheme: dark)');

  // --- State ---
  let settings = Object.assign({}, DEFAULT_SETTINGS);
  let isImeMode = true;
  let inputBuffer = '';
  let candidates = [];
  let selectionIndex = 0;
  let userDict = [];
  let dictEntries = []; // {c, k, f, j} from the online dictionary
  let dictMeta = null;
  let codesByChar = new Map();
  let trieRoot = null;
  let assocIndex = {};
  let jyutIndex = [];
  let relatedWords = []; // non-empty only while the bar is showing
  let relatedTimer = null;
  let learned = { c: {}, p: {} };
  let lastLearned = null; // {prev, char}, so Backspace can take it back
  let shiftTapped = false;

  function el(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
  }

  // ---------- Settings and colours ----------
  function applySettings() {
    const theme = T5Theme.resolve(settings, darkQuery.matches);
    for (const [name, value] of Object.entries(theme)) {
      document.documentElement.style.setProperty('--' + name, value);
    }
    document.documentElement.style.setProperty('--char', CHAR_SIZES[settings.size] || CHAR_SIZES.medium);
    $('key-guide').style.display = settings.keyGuide && !settings.jyutping ? 'block' : 'none';
    $('method-btn').textContent = settings.jyutping ? '粵拼' : '筆畫';
    textarea.placeholder = settings.jyutping ? '開始輸入粵拼…（例如 ngo = 我）' : '開始輸入筆畫…';
    candGrid.classList.toggle('jyut', settings.jyutping);
    buildKeyGuide();
    $('cand-footer').textContent = (settings.jyutping ? '粵拼不用聲調　' : settings.nextStroke ? '小格 = 下一筆　' : '') + 'Space 選字　Esc 取消';

    document.querySelectorAll('[data-set]').forEach((button) => {
      const on = settings[button.dataset.set] === button.dataset.value &&
        (button.dataset.set !== 'panel' || settings.theme === 'custom');
      button.classList.toggle('on', on);
      if (button.classList.contains('swatch')) button.textContent = on ? '✓' : '';
    });
    document.querySelectorAll('[data-check]').forEach((box) => {
      box.checked = Boolean(settings[box.dataset.check]);
    });
    if (inputBuffer) renderCandidates();
  }

  async function changeSetting(name, value) {
    // Letters typed for one input method mean nothing to the other.
    if (name === 'jyutping') { closeCandidates(); hideRelated(); }
    settings[name] = value;
    if (name === 'panel') settings.theme = 'custom';
    applySettings();
    await chrome.storage.local.set({ [SETTINGS_KEY]: settings });
  }

  function addSwatches(row, name, colours) {
    for (const colour of colours) {
      const swatch = el('button', 'swatch');
      swatch.type = 'button';
      swatch.dataset.set = name;
      swatch.dataset.value = colour;
      swatch.style.background = colour;
      swatch.style.color = T5Theme.contrast(colour, '#ffffff') >= T5Theme.contrast(colour, '#000000') ? '#ffffff' : '#000000';
      swatch.setAttribute('aria-label', (name === 'panel' ? '面板顏色 ' : '選字顏色 ') + colour);
      row.appendChild(swatch);
    }
    const custom = el('input');
    custom.type = 'color';
    custom.value = name === 'panel' ? settings.panel : (settings.accent || '#b02222');
    custom.setAttribute('aria-label', name === 'panel' ? '其他面板顏色' : '其他選字顏色');
    custom.addEventListener('input', () => changeSetting(name, custom.value));
    row.appendChild(custom);
  }

  // ---------- Key guide ----------
  const keyMap = () => (settings.swapRows ? SWAPPED_KEY_MAP : KEY_MAP);

  function buildKeyGuide() {
    keyGrid.textContent = '';
    for (const [letter, code] of Object.entries(keyMap())) {
      const cell = el('div', 'key-cell');
      cell.dataset.code = code;
      cell.append(el('span', 'key-letter', letter.toUpperCase()), el('span', 'key-stroke', STROKE_ICONS[code]));
      keyGrid.appendChild(cell);
    }
  }

  function flashKey(code) {
    const cell = keyGrid.querySelector(`.key-cell[data-code="${code}"]`);
    if (!cell) return;
    cell.classList.add('active');
    setTimeout(() => cell.classList.remove('active'), 150);
  }

  // ---------- Trie ----------
  function buildTrie(entries) {
    const root = { next: {}, chars: [] };
    for (const e of entries) {
      let node = root;
      for (const digit of e.k) {
        node = node.next[digit] || (node.next[digit] = { next: {}, chars: [] });
      }
      node.chars.push(e);
    }
    return root;
  }

  function collectAll(node, out) {
    for (const e of node.chars) out.push(e);
    for (const k in node.next) collectAll(node.next[k], out);
  }

  function lookup(buffer) {
    // '6' is a wildcard matching any of 1-5.
    let frontier = [trieRoot];
    for (const digit of buffer) {
      const next = [];
      for (const node of frontier) {
        for (const d of digit === '6' ? ['1', '2', '3', '4', '5'] : [digit]) {
          if (node.next[d]) next.push(node.next[d]);
        }
      }
      frontier = next;
      if (frontier.length === 0) return [];
    }
    const out = [];
    for (const node of frontier) collectAll(node, out);
    return out;
  }

  // ---------- Ranking ----------
  // Exact stroke count first, then your own words, then Cantonese frequency
  // plus how often you picked the character, then shorter codes.
  function rankCandidates(buffer, matches) {
    const own = new Set(userDict.map((w) => w.c));
    const score = (m) => m.f + (settings.learning ? (learned.c[m.c] || 0) * LEARN_STEP : 0);
    const exact = (m) => (m.k.length === buffer.length ? 0 : 1);
    const sorted = matches.slice().sort((a, b) =>
      exact(a) - exact(b) ||
      own.has(b.c) - own.has(a.c) ||
      score(b) - score(a) ||
      a.k.length - b.k.length);
    const seen = new Set();
    return sorted.filter((m) => !seen.has(m.c) && seen.add(m.c));
  }

  function updateCandidates() {
    hideRelated();
    if (!inputBuffer) {
      closeCandidates();
      return;
    }
    candidates = settings.jyutping
      ? T5Dict.lookupJyutping(jyutIndex, inputBuffer, userDict, timesPicked, LEARN_STEP, MAX_RENDER)
      : rankCandidates(inputBuffer, trieRoot ? lookup(inputBuffer) : []);
    selectionIndex = 0;
    renderCandidates();
  }

  // A word counts as picked as often as its least-typed pair of characters.
  function timesPicked(text) {
    if (!settings.learning) return 0;
    const chars = [...text];
    if (chars.length === 1) return learned.c[text] || 0;
    return Math.min(...chars.slice(1).map((c, i) => (learned.p[chars[i]] || {})[c] || 0));
  }

  // Takes one candidate. Jyutping letters after it stay for the next word.
  function choose(candidate) {
    const left = candidate.consumed ? inputBuffer.slice(candidate.consumed) : '';
    commitText(candidate.c);
    if (left) {
      inputBuffer = left;
      updateCandidates();
    }
  }

  function closeCandidates() {
    inputBuffer = '';
    candidates = [];
    candidateBox.style.display = 'none';
  }

  function renderCandidates() {
    candidateBox.style.display = 'flex';
    $('cand-strokes').textContent = settings.jyutping ? inputBuffer : [...inputBuffer].map((c) => STROKE_ICONS[c] || c).join('');
    $('cand-code').textContent = settings.jyutping ? '' : inputBuffer;
    candGrid.textContent = '';

    if (candidates.length === 0) {
      candGrid.appendChild(el('div', 'cand-empty',
        dictEntries.length === 0 || (settings.jyutping && jyutIndex.length === 0) ? '尚未載入字典 — 請到設定下載' : '沒有相符的字，按 Backspace 修改'));
      return;
    }

    candidates.slice(0, MAX_RENDER).forEach((c, idx) => {
      const btn = el('button', 'cand-btn' + (idx === selectionIndex ? ' sel' : ''));
      if (idx < 9) btn.appendChild(el('span', 'cand-num', String(idx + 1)));
      btn.append(el('span', 'cand-char', c.c), el('span', 'cand-jyut', c.j || ''));
      if (settings.nextStroke && !settings.jyutping) {
        const next = c.k[inputBuffer.length];
        btn.appendChild(el('span', next ? 'cand-next' : 'cand-next done', next ? STROKE_ICONS[next] : ''));
      }
      btn.addEventListener('mousedown', (e) => e.preventDefault()); // keep textarea focus
      btn.addEventListener('click', () => choose(c));
      candGrid.appendChild(btn);
    });
    const selected = candGrid.children[selectionIndex];
    if (selected) selected.scrollIntoView({ block: 'nearest' });
  }

  // ---------- Learning ----------
  function saveLearned() {
    chrome.storage.local.set({ [LEARNED_KEY]: learned });
  }

  function record(prev, char) {
    if (!settings.learning) return;
    learned.c[char] = Math.min(MAX_COUNT, (learned.c[char] || 0) + 1);
    if (prev) {
      const next = learned.p[prev] || (learned.p[prev] = {});
      next[char] = Math.min(MAX_COUNT, (next[char] || 0) + 1);
    }
    lastLearned = { prev, char };
  }

  function undoLearned() {
    if (!lastLearned) return;
    const { prev, char } = lastLearned;
    if (--learned.c[char] <= 0) delete learned.c[char];
    if (prev && learned.p[prev] && --learned.p[prev][char] <= 0) delete learned.p[prev][char];
    lastLearned = null;
    saveLearned();
  }

  // Characters typed after `prev` at least twice, most frequent first.
  function learnedNext(prev) {
    if (!settings.learning) return [];
    return Object.entries(learned.p[prev] || {})
      .filter(([, n]) => n >= 2)
      .sort((a, b) => b[1] - a[1])
      .slice(0, 3)
      .map(([char]) => char);
  }

  // ---------- Commit ----------
  // The one or two Chinese characters just before the cursor.
  function textContext() {
    const before = textarea.value.slice(0, textarea.selectionStart);
    const match = before.match(/\p{Script=Han}{1,2}$/u);
    return match ? match[0] : '';
  }

  function insertAtCursor(str) {
    const start = textarea.selectionStart;
    const value = textarea.value;
    textarea.value = value.slice(0, start) + str + value.slice(textarea.selectionEnd);
    textarea.focus();
    textarea.selectionStart = textarea.selectionEnd = start + str.length;
  }

  function commitText(text) {
    for (const char of text) {
      record([...textContext()].pop() || '', char);
      insertAtCursor(char);
    }
    saveLearned();
    closeCandidates();
    showRelated();
  }

  // ---------- Related words ----------
  // Shown only straight after a character is typed with strokes, and only for
  // a few seconds, so number keys do not stay captured.
  function hideRelated() {
    clearTimeout(relatedTimer);
    relatedWords = [];
    relatedBar.style.display = 'none';
    relatedBar.textContent = '';
  }

  function showRelated() {
    hideRelated();
    const context = textContext();
    const last = [...context].pop();
    if (!last) return;
    relatedWords = T5Dict.getAssociations(assocIndex, context, learnedNext(last), 9);
    if (relatedWords.length === 0) return;

    relatedBar.style.display = 'flex';
    relatedBar.appendChild(el('span', 'related-label', '關聯'));
    relatedWords.forEach((entry, idx) => {
      const btn = el('button', 'related-btn ' + entry.s);
      btn.append(el('span', 'related-num', String(idx + 1)), entry.rest);
      btn.title = entry.w;
      btn.addEventListener('mousedown', (e) => e.preventDefault());
      btn.addEventListener('click', () => commitText(entry.rest));
      relatedBar.appendChild(btn);
    });
    relatedTimer = setTimeout(hideRelated, RELATED_MS);
  }

  async function copyAndClear() {
    if (!textarea.value) return;
    const copyOk = $('copy-ok');
    try {
      await navigator.clipboard.writeText(textarea.value);
      textarea.value = '';
      hideRelated();
      copyOk.textContent = '✓ 已複製';
    } catch (err) {
      copyOk.textContent = '複製失敗';
    }
    copyOk.style.opacity = '1';
    setTimeout(() => (copyOk.style.opacity = '0'), 1500);
  }

  // ---------- Keyboard ----------
  function setImeMode(on) {
    isImeMode = on;
    modeBtn.textContent = on ? '中 T5' : 'EN';
    modeBtn.classList.toggle('on', on);
    if (!on) {
      closeCandidates();
      hideRelated();
    }
  }

  function toggleMethod() {
    setImeMode(true);
    changeSetting('jyutping', !settings.jyutping);
  }

  function handleKeyDown(e) {
    // Only drive the IME while the editor has focus.
    if (document.activeElement !== textarea) return;

    // Shift switches mode only when tapped by itself (see keyup).
    if (e.key === 'Shift') {
      if (!e.repeat) shiftTapped = !e.ctrlKey && !e.altKey && !e.metaKey;
      return;
    }
    shiftTapped = false;
    if (e.altKey && e.shiftKey && !e.ctrlKey && !e.metaKey && e.code === 'KeyJ') {
      e.preventDefault();
      toggleMethod();
      return;
    }
    if (e.ctrlKey || e.metaKey || e.altKey) {
      if ((e.ctrlKey || e.metaKey) && e.key === 'Enter') {
        e.preventDefault();
        copyAndClear();
      } else if (!['Control', 'Alt', 'Meta'].includes(e.key)) {
        hideRelated();
      }
      return;
    }
    if (!isImeMode || e.isComposing) return;

    const key = e.key.toLowerCase();
    const numpad = e.location === 3 && NUMPAD_MAP[e.code];
    const plain = !e.shiftKey && !e.getModifierState('CapsLock');
    const letter = plain && (settings.jyutping ? /^[a-z]$/.test(key) && key : keyMap()[key]);
    const typed = settings.jyutping ? letter : numpad || letter;
    if (typed) {
      e.preventDefault();
      if (inputBuffer.length >= 40) return;
      inputBuffer += typed;
      flashKey(typed);
      updateCandidates();
      return;
    }

    const digit = /^[1-9]$/.test(key) && e.location !== 3 ? parseInt(key, 10) - 1 : -1;

    if (inputBuffer) {
      e.preventDefault();
      if (key === 'backspace') {
        inputBuffer = inputBuffer.slice(0, -1);
        updateCandidates();
      } else if (key === 'escape') {
        closeCandidates();
      } else if (key === ' ' || key === 'enter') {
        if (candidates.length > 0) choose(candidates[selectionIndex]);
        else closeCandidates();
      } else if (['arrowright', 'arrowdown', '='].includes(key)) {
        selectionIndex = Math.max(0, Math.min(selectionIndex + 1, Math.min(candidates.length, MAX_RENDER) - 1));
        renderCandidates();
      } else if (['arrowleft', 'arrowup', '-'].includes(key)) {
        selectionIndex = Math.max(selectionIndex - 1, 0);
        renderCandidates();
      } else if (digit >= 0 && digit < candidates.length) {
        choose(candidates[digit]);
      }
      return;
    }

    if (relatedWords.length > 0) {
      if (key === 'escape') {
        e.preventDefault();
        hideRelated();
        return;
      }
      if (settings.numberKeys && digit >= 0 && digit < relatedWords.length) {
        e.preventDefault();
        commitText(relatedWords[digit].rest);
        return;
      }
    }
    if (key === 'backspace') undoLearned();
    else if (key !== 'capslock') lastLearned = null;
    hideRelated();
  }

  function handleKeyUp(e) {
    if (e.key === 'Shift' && shiftTapped && document.activeElement === textarea) {
      setImeMode(!isImeMode);
    }
    shiftTapped = false;
  }

  // ---------- Dictionary ----------
  function formatMeta(meta) {
    if (!meta) return '尚未有字典 — 請按「更新字典」下載。';
    return [
      `${meta.charCount} 字 / ${meta.entryCount} 組編碼（另加自訂 ${userDict.length} 個）`,
      '來源：rime-stroke + rime-cantonese（粵語字頻）+ rime-essay',
      `粵拼覆蓋：${meta.jyutpingMatched} 字　關聯字：${meta.assocLeadCount}`,
      `更新於：${new Date(meta.updatedAt).toLocaleString('zh-HK')}`
    ].join('\n');
  }

  function rebuildFullDictionary() {
    codesByChar = new Map();
    for (const e of dictEntries) {
      if (!codesByChar.has(e.c)) codesByChar.set(e.c, []);
      codesByChar.get(e.c).push(e);
    }
    // Your own codes borrow the frequency and jyutping the dictionary knows.
    const own = userDict.map((w) => {
      const known = (codesByChar.get(w.c) || [])[0];
      return { c: w.c, k: w.k, f: known ? known.f : 0, j: w.j || (known ? known.j : '') };
    });
    trieRoot = buildTrie(dictEntries.concat(own));
    $('dict-status').textContent = formatMeta(dictMeta);
    renderWordList();
  }

  async function loadDictionaryIntoMemory() {
    const { entries, meta, assoc, jyut } = await T5Dict.loadDictionary();
    jyutIndex = T5Dict.parseJyutpingIndex(jyut);
    dictEntries = entries;
    dictMeta = meta;
    assocIndex = assoc || {};
    rebuildFullDictionary();
  }

  async function refreshDictionaryNow() {
    refreshDictBtn.disabled = true;
    try {
      await T5Dict.refreshDictionary((msg) => {
        statusLine.textContent = msg;
      });
      await loadDictionaryIntoMemory();
      statusLine.textContent = '✓ 完成';
    } catch (e) {
      statusLine.textContent = '失敗：' + e.message;
    } finally {
      refreshDictBtn.disabled = false;
    }
  }

  // ---------- Custom words ----------
  const isStrokeCode = (code) => /^[1-5]+$/.test(code);
  const isOneChar = (char) => [...char].length === 1;

  async function saveUserDict() {
    await chrome.storage.local.set({ [USER_DICT_KEY]: userDict });
    rebuildFullDictionary();
  }

  function renderWordList() {
    const list = $('word-list');
    list.textContent = '';
    if (userDict.length === 0) {
      list.appendChild(el('div', 'note', '尚未有自訂字。請在上方輸入一個字。'));
      return;
    }
    userDict.forEach((word, index) => {
      const item = el('div', 'word-item');
      const remove = el('button', '', '刪除');
      remove.addEventListener('click', async () => {
        userDict.splice(index, 1);
        await saveUserDict();
      });
      item.append(el('span', '', `${word.c}　[${word.k}]${word.j ? '　' + word.j : ''}`), remove);
      list.appendChild(item);
    });
  }

  function fillKnownCode() {
    const { char, code, jyut } = addWordForm.elements;
    const value = char.value.trim();
    if (!isOneChar(value)) return;
    const known = (codesByChar.get(value) || [])[0];
    code.value = known ? known.k : '';
    jyut.value = known ? known.j : '';
    statusLine.textContent = known ? '已自動填入筆畫編碼，請按「加入」。' : '字典沒有此字，請自行輸入編碼（1 至 5）。';
  }

  async function addWord(e) {
    e.preventDefault();
    const { char, code, jyut } = addWordForm.elements;
    const word = { c: char.value.trim(), k: code.value.trim(), f: 0, j: jyut.value.trim() };
    if (!isOneChar(word.c) || !isStrokeCode(word.k)) {
      statusLine.textContent = '請輸入 1 個字，編碼只可使用 1 至 5。';
      return;
    }
    userDict = userDict.filter((w) => w.c !== word.c || w.k !== word.k);
    userDict.push(word);
    addWordForm.reset();
    await saveUserDict();
    statusLine.textContent = '已加入。';
  }

  function importWords(e) {
    const file = e.target.files[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = async (ev) => {
      try {
        const json = JSON.parse(ev.target.result);
        if (!Array.isArray(json)) throw new Error('內容必須是 JSON array');
        const words = json
          .filter((w) => w && typeof w.char === 'string' && isOneChar(w.char.trim()) && isStrokeCode(String(w.code || '').trim()))
          .map((w) => ({ c: w.char.trim(), k: String(w.code).trim(), f: 0, j: String(w.jyutping || '') }));
        userDict = userDict.concat(words);
        await saveUserDict();
        statusLine.textContent = `已加入 ${words.length} 個自訂字。`;
      } catch (err) {
        statusLine.textContent = 'JSON 格式錯誤：' + err.message;
      }
      e.target.value = '';
    };
    reader.readAsText(file);
  }

  // ---------- Settings panel ----------
  function showTab(name) {
    document.querySelectorAll('[data-page]').forEach((page) => page.classList.toggle('shown', page.dataset.page === name));
    document.querySelectorAll('[data-tab]').forEach((tab) => tab.classList.toggle('on', tab.dataset.tab === name));
    statusLine.textContent = '';
  }

  function ask(question, onYes) {
    const box = $('confirm');
    $('confirm-text').textContent = question;
    box.style.display = 'flex';
    const close = () => (box.style.display = 'none');
    $('confirm-yes').onclick = () => { close(); onYes(); };
    $('confirm-no').onclick = close;
    $('confirm-no').focus(); // the answer that changes nothing
  }

  function closeSettings() {
    settingsPanel.style.display = 'none';
    textarea.focus();
  }

  // ---------- Other windows ----------
  // The floating window and the toolbar popup can be open together. Take in the
  // other one's changes, so that saving here never wipes them.
  function handleStorageChange(changes, area) {
    if (area !== 'local') return;
    if (changes[SETTINGS_KEY]) {
      settings = Object.assign({}, DEFAULT_SETTINGS, changes[SETTINGS_KEY].newValue);
      applySettings();
    }
    if (changes[LEARNED_KEY]) learned = changes[LEARNED_KEY].newValue || { c: {}, p: {} };
    if (changes[USER_DICT_KEY]) {
      userDict = changes[USER_DICT_KEY].newValue || [];
      rebuildFullDictionary();
    }
    if (changes[T5Dict.STORAGE_KEYS.META]) loadDictionaryIntoMemory();
  }

  // ---------- Wiring ----------
  function wireEvents() {
    chrome.storage.onChanged.addListener(handleStorageChange);
    // A Shift held for a mouse click is selecting text, not switching mode.
    document.addEventListener('mousedown', () => { shiftTapped = false; }, true);
    document.body.addEventListener('keydown', handleKeyDown);
    document.body.addEventListener('keyup', handleKeyUp);
    // Typing, pasting or clicking elsewhere means the suggestions are stale.
    textarea.addEventListener('input', hideRelated);
    textarea.addEventListener('mousedown', () => { hideRelated(); lastLearned = null; });
    darkQuery.addEventListener('change', applySettings);

    modeBtn.addEventListener('click', () => setImeMode(!isImeMode));
    $('method-btn').addEventListener('click', () => { toggleMethod(); textarea.focus(); });
    $('copy-btn').addEventListener('click', copyAndClear);
    $('float-btn').addEventListener('click', () => chrome.runtime.sendMessage({ type: 'openFloating' }));

    $('settings-btn').addEventListener('click', () => {
      closeCandidates();
      hideRelated();
      settingsPanel.style.display = 'flex';
      showTab('look');
      refreshDictBtn.blur();
      document.querySelector('[data-tab="look"]').focus(); // keep IME keys out of the editor
    });
    $('close-settings-btn').addEventListener('click', closeSettings);
    document.querySelectorAll('[data-tab]').forEach((tab) => tab.addEventListener('click', () => showTab(tab.dataset.tab)));
    document.querySelectorAll('[data-set]').forEach((button) => {
      button.addEventListener('click', () => changeSetting(button.dataset.set, button.dataset.value));
    });
    document.querySelectorAll('[data-check]').forEach((box) => {
      box.addEventListener('change', () => changeSetting(box.dataset.check, box.checked));
    });
    $('clear-learned-btn').addEventListener('click', () => {
      ask('確定清除所有學習記錄？清除後無法復原。', () => {
        learned = { c: {}, p: {} };
        lastLearned = null;
        saveLearned();
        statusLine.textContent = '已清除學習記錄。';
      });
    });
    refreshDictBtn.addEventListener('click', refreshDictionaryNow);
    addWordForm.addEventListener('submit', addWord);
    addWordForm.elements.char.addEventListener('input', fillKnownCode);
    $('import-dict-input').addEventListener('change', importWords);
  }

  function applyFloatingModeUi() {
    if (new URLSearchParams(location.search).get('floating') !== '1') return;
    $('float-btn').style.display = 'none';
    document.querySelector('.header-title').textContent = 'T5 輸入法 📌';
    // Fill the floating window instead of the fixed toolbar-popup size.
    document.body.style.width = '100vw';
    document.body.style.height = '100vh';
  }

  async function init() {
    const data = await chrome.storage.local.get([SETTINGS_KEY, USER_DICT_KEY, LEARNED_KEY]);
    Object.assign(settings, data[SETTINGS_KEY] || {});
    userDict = data[USER_DICT_KEY] || [];
    learned = data[LEARNED_KEY] || learned;

    buildKeyGuide();
    addSwatches($('panel-row'), 'panel', PANEL_SWATCHES);
    addSwatches($('accent-row'), 'accent', ACCENT_SWATCHES);
    applyFloatingModeUi();
    wireEvents();
    applySettings();
    textarea.focus();

    await loadDictionaryIntoMemory();
    if (!dictMeta || T5Dict.needsRefresh(dictMeta)) {
      // First run, or a cache from an earlier version. A failed download
      // keeps what is there.
      await refreshDictionaryNow();
    }
  }

  init();
})();
