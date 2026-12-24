// Colours for the popup. Every colour is worked out from the panel colour and
// the highlight colour you pick, so that text stays readable.
(function (global) {
  const hex = (rgb) => '#' + rgb.map((v) => Math.round(v).toString(16).padStart(2, '0')).join('');
  const parse = (s) => [1, 3, 5].map((i) => parseInt(s.slice(i, i + 2), 16));
  const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);

  function luminance(c) {
    const [r, g, b] = c.map((value) => {
      const v = value / 255;
      return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4);
    });
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
  }

  function contrast(a, b) {
    const x = luminance(typeof a === 'string' ? parse(a) : a);
    const y = luminance(typeof b === 'string' ? parse(b) : b);
    return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
  }

  const WHITE = [255, 255, 255];
  const BLACK = [0, 0, 0];
  const readableOn = (c) => (contrast(c, WHITE) >= contrast(c, BLACK) ? WHITE : BLACK);

  const PRESETS = {
    dark: { surface: '#1a1a1c', accent: '#b02222' },
    light: { surface: '#fcfbf8', accent: '#a81c1c' }
  };

  // settings.theme: 'system' | 'dark' | 'light' | 'custom'
  function resolve(settings, systemIsDark) {
    let name = settings.theme;
    if (name === 'system') name = systemIsDark ? 'dark' : 'light';
    const surface = parse(name === 'custom' ? settings.panel : PRESETS[name].surface);
    const text = readableOn(surface);

    // Nudge towards the text colour, or away from it if that hurts reading.
    const shade = (amount) => {
      const towards = mix(surface, text, amount);
      return contrast(towards, text) >= 4.5 ? towards : mix(surface, text === WHITE ? BLACK : WHITE, amount);
    };
    const header = shade(0.07);
    const chip = shade(0.10);

    let muted = text;
    for (let fade = 0.35; fade > 0; fade -= 0.05) {
      const m = mix(text, surface, fade);
      if (contrast(m, surface) >= 4.5 && contrast(m, header) >= 4 && contrast(m, chip) >= 4) {
        muted = m;
        break;
      }
    }

    // The usual red disappears on red or similar panels.
    let accent;
    if (settings.accent) {
      accent = parse(settings.accent);
    } else {
      accent = [PRESETS.dark.accent, PRESETS.light.accent].map(parse)
        .find((c) => contrast(c, surface) >= 2) || text;
    }
    const standsOut = contrast(accent, surface) >= 2;

    return {
      surface: hex(surface),
      header: hex(header),
      chip: hex(chip),
      hover: hex(shade(0.16)),
      field: hex(shade(0.04)),
      border: hex(mix(surface, text, 0.28)),
      text: hex(text),
      muted: hex(muted),
      accent: hex(accent),
      onAccent: hex(readableOn(accent)),
      // Small marks and the outline of a highlight that is too faint.
      mark: hex(standsOut ? accent : text),
      ring: standsOut ? hex(accent) : hex(text)
    };
  }

  global.T5Theme = { resolve, contrast };
})(typeof self !== 'undefined' ? self : this);
