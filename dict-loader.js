// Shared dictionary pipeline — used by both background.js and popup.js.
// There is NO hard-coded word list in this extension. Every character, code,
// frequency and association comes from the open-source Rime projects, fetched
// at runtime:
//
//   1. rime-stroke     — stroke codes (from Taiwan's CNS11643 全字庫).
//                        https://github.com/rime/rime-stroke
//   2. rime-cantonese  — jyutping, Cantonese word list, and essay-cantonese,
//                        the spoken Cantonese frequencies used for ranking.
//                        https://github.com/rime/rime-cantonese
//   3. rime-essay      — written-Chinese frequencies, only a fallback for
//                        characters the Cantonese list does not have.
//                        https://github.com/rime/rime-essay

(function (global) {
  const STROKE_SOURCE_URL =
    'https://raw.githubusercontent.com/rime/rime-stroke/master/stroke.dict.yaml';
  const CANTONESE_CHARS_URL =
    'https://raw.githubusercontent.com/rime/rime-cantonese/main/jyut6ping3.chars.dict.yaml';
  const CANTONESE_WORDS_URL =
    'https://raw.githubusercontent.com/rime/rime-cantonese/main/jyut6ping3.words.dict.yaml';
  const ESSAY_URL =
    'https://raw.githubusercontent.com/rime/rime-essay/master/essay.txt';

  const CANTO_FREQ_URL =
    'https://raw.githubusercontent.com/rime/rime-cantonese/main/essay-cantonese.txt';

  const LETTER_TO_DIGIT = { h: '1', s: '2', p: '3', n: '4', z: '5' };

  // Bump when the cached data changes meaning, so old caches are rebuilt.
  const FORMAT_VERSION = 2;

  const WRITTEN_FALLBACK_DIVISOR = 10;
  const SPOKEN_PER_LEAD = 12;
  const LISTED_PER_LEAD = 6;
  const WRITTEN_PER_LEAD = 6;
  const PER_PAIR = 5;
  const PAIR_MIN_FREQ = 200;

  const STORAGE_KEYS = {
    ENTRIES: 't5_dict_entries',
    META: 't5_dict_meta',
    ASSOC: 't5_assoc_index'
  };

  function letterCodeToDigits(letters) {
    let out = '';
    for (const ch of letters) {
      const d = LETTER_TO_DIGIT[ch];
      if (!d) return null; // unrecognised symbol -> skip this line
      out += d;
    }
    return out || null;
  }

  // rime-stroke lines look like: "係\tpspzznzpn"
  // Header/YAML metadata lines (name:, version:, ---, ...) have no tab and
  // are skipped automatically.
  function parseStrokeDict(text) {
    const entries = [];
    for (const line of text.split('\n')) {
      if (!line || line[0] === '#') continue;
      const tab = line.indexOf('\t');
      if (tab === -1) continue;
      const char = line.slice(0, tab);
      const rest = line.slice(tab + 1).trim();
      if (!char || !rest || [...char].length !== 1) continue;
      const digits = letterCodeToDigits(rest);
      if (digits) entries.push([char, digits]);
    }
    return entries;
  }

  // rime-cantonese chars lines look like "會\twui5\t5%". No weight means 100%.
  // Keep every reading that shares the highest weight for each character.
  function parseCantoneseReadings(text) {
    const readings = new Map();
    const best = new Map();
    for (const line of text.split('\n')) {
      if (!line || line[0] === '#') continue;
      const cols = line.split('\t');
      if (cols.length < 2 || [...cols[0]].length !== 1) continue;
      let weight = 100;
      const third = (cols[2] || '').trim();
      if (third.endsWith('%') && Number.isFinite(parseFloat(third))) weight = parseFloat(third);
      const char = cols[0];
      if (!best.has(char) || weight > best.get(char)) {
        best.set(char, weight);
        readings.set(char, []);
      }
      if (weight >= best.get(char)) readings.get(char).push(cols[1].trim());
    }
    return readings;
  }

  // Where readings tie, pick the one used most in common words.
  function pickReadings(readings, wordsText, wordFreq) {
    const usage = new Map();
    for (const line of (wordsText || '').split('\n')) {
      if (!line || line[0] === '#') continue;
      const [word, jyut] = line.split('\t');
      if (!jyut) continue;
      const chars = [...word];
      const syllables = jyut.trim().split(' ');
      if (chars.length < 2 || chars.length !== syllables.length) continue;
      const freq = (wordFreq && wordFreq.get(word)) || 0;
      chars.forEach((c, i) => {
        const key = c + ' ' + syllables[i];
        usage.set(key, (usage.get(key) || 0) + freq + 1);
      });
    }
    const result = new Map();
    for (const [char, list] of readings) {
      let chosen = list[0];
      let most = -1;
      for (const reading of list) {
        const n = usage.get(char + ' ' + reading) || 0;
        if (n > most) { chosen = reading; most = n; }
      }
      result.set(char, chosen);
    }
    return result;
  }

  // rime-cantonese words lines look like: "我哋\tngo5 dei6" (word, jyutping).
  // No frequency column — this is a supplementary colloquial phrase list,
  // not a general corpus, so it's used only to fill in Cantonese-specific
  // continuations that rime-essay (a general written-Chinese corpus) won't
  // have, e.g. 我哋/佢哋/唔該/冇問題.
  function parseCantoneseWords(text) {
    const words = [];
    for (const line of text.split('\n')) {
      if (!line || line[0] === '#') continue;
      const tab = line.indexOf('\t');
      if (tab === -1) continue;
      const word = line.slice(0, tab);
      if ([...word].length >= 2) words.push(word);
    }
    return words;
  }

  // rime-essay lines look like: "我們\t479209" (word, real corpus occurrence
  // count). Used for (a) single-character usage frequency -> ranks stroke
  // candidates by how common the character actually is, and (b) multi-
  // character continuations -> the "related words" bar.
  function parseEssay(text) {
    const charFreq = new Map(); // single char -> count
    const phrases = []; // [word, count] for word.length >= 2
    for (const line of text.split('\n')) {
      const tab = line.indexOf('\t');
      if (tab === -1) continue;
      const word = line.slice(0, tab);
      const count = parseInt(line.slice(tab + 1), 10);
      if (!word || !Number.isFinite(count)) continue;
      const chars = [...word];
      if (chars.length === 1) {
        charFreq.set(word, count);
      } else if (chars.length >= 2 && count > 0) {
        phrases.push([word, count]);
      }
    }
    return { charFreq, phrases };
  }

  function addTo(map, key, item) {
    let list = map.get(key);
    if (!list) map.set(key, (list = []));
    list.push(item);
  }

  function sortAndTrim(map, max) {
    for (const list of map.values()) {
      list.sort((a, b) => b.f - a.f || (a.w < b.w ? -1 : a.w > b.w ? 1 : 0));
      if (list.length > max) list.length = max;
    }
  }

  // Keys are one character (what usually follows it) or two characters (what
  // completes that pair). Spoken Cantonese leads; words only found in the
  // word list get reserved places so 我哋 and 佢哋 are not pushed off the bar.
  function buildAssociationIndex(writtenPhrases, spokenPhrases, listedWords, charFreq) {
    const spoken = new Map();
    const written = new Map();
    const listed = new Map();
    const pairs = new Map();
    const spokenWords = new Set();

    for (const [w, f] of spokenPhrases) {
      spokenWords.add(w);
      const chars = [...w];
      const item = { w, f, s: 'canto' };
      addTo(spoken, chars[0], item);
      if (f >= PAIR_MIN_FREQ && chars.length >= 3) addTo(pairs, chars[0] + chars[1], item);
    }
    const seen = new Set();
    for (const w of listedWords) {
      const chars = [...w];
      if (chars.length !== 2 || spokenWords.has(w) || seen.has(w)) continue;
      seen.add(w);
      const f = Math.min(charFreq.get(chars[0]) || 0, charFreq.get(chars[1]) || 0);
      addTo(listed, chars[0], { w, f, s: 'dict' });
    }
    for (const [w, f] of writtenPhrases) addTo(written, [...w][0], { w, f, s: 'essay' });

    sortAndTrim(spoken, SPOKEN_PER_LEAD);
    sortAndTrim(listed, LISTED_PER_LEAD);
    sortAndTrim(written, SPOKEN_PER_LEAD);
    sortAndTrim(pairs, PER_PAIR);

    const result = {};
    for (const lead of new Set([...spoken.keys(), ...listed.keys(), ...written.keys()])) {
      const s = spoken.get(lead) || [];
      const l = listed.get(lead) || [];
      const merged = [];
      const used = new Set();
      const add = (items) => {
        for (const item of items) {
          if (!used.has(item.w)) { used.add(item.w); merged.push(item); }
        }
      };
      add(s.slice(0, 2));
      add(l.slice(0, 2));
      add(s.slice(2));
      add(l.slice(2));
      add((written.get(lead) || []).filter((e) => !used.has(e.w)).slice(0, WRITTEN_PER_LEAD));
      result[lead] = merged;
    }
    for (const [pair, list] of pairs) result[pair] = list;
    return result;
  }

  // `context` is the text before the cursor; `learnedNext` lists characters you
  // usually type after its last character. Returns [{w, f, s, rest}].
  function getAssociations(assoc, context, learnedNext, limit) {
    const chars = [...context];
    if (chars.length === 0) return [];
    const last = chars[chars.length - 1];
    const result = [];
    const used = new Set();
    const add = (item, lead) => {
      const rest = item.w.slice(lead.length);
      if (result.length < limit && rest && !used.has(rest)) {
        used.add(rest);
        result.push({ w: item.w, f: item.f, s: item.s, rest });
      }
    };
    for (const next of learnedNext || []) add({ w: last + next, f: 0, s: 'mine' }, last);
    if (chars.length >= 2) {
      const pair = chars[chars.length - 2] + last;
      for (const item of (assoc[pair] || []).slice(0, 3)) add(item, pair);
    }
    for (const item of assoc[last] || []) add(item, last);
    return result;
  }

  // Keep the CJK Unified Ideographs main block (covers virtually all common
  // Traditional Chinese / Cantonese characters, incl. 嘅/喺/冇/佢/哋/嗰/乜/唔/係)
  // plus anything rime-cantonese explicitly lists (covers rarer Cantonese-only
  // characters like 𡃁 that live outside the main block). This trims
  // rime-stroke's ~170k entries (mostly archaic/rare CJK-Ext characters no
  // Cantonese or Traditional Chinese writer will ever type) down to a set
  // that keeps the in-popup trie build fast without dropping real coverage.
  function isKeptCharacter(char, jyutpingMap) {
    const cp = char.codePointAt(0);
    if (cp >= 0x4e00 && cp <= 0x9fff) return true;
    return jyutpingMap.has(char);
  }

  async function fetchText(url) {
    const res = await fetch(url, { cache: 'no-store' });
    if (!res.ok) throw new Error(`HTTP ${res.status} fetching ${url}`);
    return res.text();
  }

  // Parses the downloaded text. A source that is missing or unreadable (for
  // example a proxy's block page) never replaces a dictionary you already have.
  function assembleDictionary(src, haveOld) {
    const rawEntries = parseStrokeDict(src.stroke || '');
    const readings = parseCantoneseReadings(src.chars || '');
    const listedWords = parseCantoneseWords(src.words || '');
    const spoken = parseEssay(src.spokenFreq || '');
    const written = parseEssay(src.writtenFreq || '');

    const missing = [];
    if (rawEntries.length === 0) missing.push('筆畫字典');
    if (readings.size === 0) missing.push('粵拼');
    if (listedWords.length === 0) missing.push('粵語詞組');
    if (spoken.charFreq.size === 0) missing.push('粵語字頻');
    if (written.charFreq.size === 0) missing.push('書面語字頻');
    if (rawEntries.length === 0 || (haveOld && missing.length > 0)) {
      throw new Error(`下載不完整（${missing.join('、')}），${haveOld ? '保留原有字典' : '未能建立字典'}。`);
    }

    const charFreq = new Map(spoken.charFreq);
    for (const [char, count] of written.charFreq) {
      if (!charFreq.has(char)) charFreq.set(char, Math.floor(count / WRITTEN_FALLBACK_DIVISOR));
    }
    const jyutpingMap = pickReadings(readings, src.words, new Map(spoken.phrases));

    // Keep every valid stroke-order variant of a character.
    const entries = rawEntries
      .filter(([char]) => isKeptCharacter(char, jyutpingMap))
      .map(([char, code]) => ({
        c: char,
        k: code,
        f: charFreq.get(char) || 0,
        j: jyutpingMap.get(char) || ''
      }));

    const assoc = buildAssociationIndex(written.phrases, spoken.phrases, listedWords, charFreq);

    const meta = {
      entryCount: entries.length,
      charCount: new Set(entries.map((e) => e.c)).size,
      jyutpingMatched: jyutpingMap.size,
      assocLeadCount: Object.keys(assoc).length,
      updatedAt: new Date().toISOString(),
      // An incomplete first download is usable but gets retried later.
      formatVersion: missing.length === 0 ? FORMAT_VERSION : 0
    };
    return { entries, meta, assoc };
  }

  async function buildDictionary(onProgress) {
    const report = (msg) => { if (onProgress) onProgress(msg); };
    const get = async (url, label) => {
      report(`正在下載 ${label}…`);
      try {
        return await fetchText(url);
      } catch (e) {
        report(`${label}下載失敗：${e.message}`);
        return '';
      }
    };

    const src = {
      stroke: await get(STROKE_SOURCE_URL, 'rime-stroke 筆畫字典'),
      chars: await get(CANTONESE_CHARS_URL, '粵拼'),
      words: await get(CANTONESE_WORDS_URL, '粵語詞組'),
      spokenFreq: await get(CANTO_FREQ_URL, '粵語字頻'),
      writtenFreq: await get(ESSAY_URL, '書面語字頻')
    };
    report('正在整理索引…');
    const old = await loadDictionary();
    const built = assembleDictionary(src, old.entries.length > 0);
    report(`完成：${built.meta.charCount} 個字，${built.meta.entryCount} 組編碼`);
    return built;
  }

  function needsRefresh(meta) {
    if (!meta || (meta.formatVersion || 0) < FORMAT_VERSION) return true;
    return Date.now() - new Date(meta.updatedAt).getTime() > 7 * 24 * 3600 * 1000;
  }

  async function saveDictionary(entries, meta, assoc) {
    await chrome.storage.local.set({
      [STORAGE_KEYS.ENTRIES]: entries,
      [STORAGE_KEYS.META]: meta,
      [STORAGE_KEYS.ASSOC]: assoc || {}
    });
  }

  async function loadDictionary() {
    const data = await chrome.storage.local.get([
      STORAGE_KEYS.ENTRIES,
      STORAGE_KEYS.META,
      STORAGE_KEYS.ASSOC
    ]);
    return {
      entries: data[STORAGE_KEYS.ENTRIES] || [],
      meta: data[STORAGE_KEYS.META] || null,
      assoc: data[STORAGE_KEYS.ASSOC] || {}
    };
  }

  async function refreshDictionary(onProgress) {
    const { entries, meta, assoc } = await buildDictionary(onProgress);
    await saveDictionary(entries, meta, assoc);
    return { entries, meta, assoc };
  }

  global.T5Dict = {
    STORAGE_KEYS,
    parseStrokeDict,
    FORMAT_VERSION,
    parseCantoneseReadings,
    pickReadings,
    parseCantoneseWords,
    parseEssay,
    buildAssociationIndex,
    getAssociations,
    assembleDictionary,
    needsRefresh,
    isKeptCharacter,
    buildDictionary,
    saveDictionary,
    loadDictionary,
    refreshDictionary
  };
})(typeof self !== 'undefined' ? self : this);
