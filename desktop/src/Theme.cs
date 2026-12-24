using System;
using System.Drawing;
using Microsoft.Win32;

namespace T5InputDesktop
{
    // Red is reserved for the selected item and small accents.
    public class Theme
    {
        public Color Surface;
        public Color Header;
        public Color Border;
        public Color Divider;
        public Color Text;
        public Color Muted;
        public Color Accent;
        public Color OnAccent;
        public Color Hover;
        public Color Chip;
        public Color ChipBorder;
        public Color Field;

        public static readonly Theme Dark = new Theme
        {
            Surface = Color.FromArgb(26, 26, 28),
            Header = Color.FromArgb(36, 36, 39),
            Border = Color.FromArgb(84, 82, 80),
            Divider = Color.FromArgb(56, 55, 54),
            Text = Color.FromArgb(240, 238, 232),
            Muted = Color.FromArgb(170, 167, 160),
            Accent = Color.FromArgb(176, 34, 34),
            OnAccent = Color.White,
            Hover = Color.FromArgb(52, 51, 53),
            Chip = Color.FromArgb(44, 44, 47),
            ChipBorder = Color.FromArgb(76, 74, 72),
            Field = Color.FromArgb(18, 18, 20)
        };

        public static readonly Theme Light = new Theme
        {
            Surface = Color.FromArgb(252, 251, 248),
            Header = Color.FromArgb(240, 238, 233),
            Border = Color.FromArgb(178, 174, 166),
            Divider = Color.FromArgb(216, 212, 204),
            Text = Color.FromArgb(26, 26, 28),
            Muted = Color.FromArgb(92, 89, 84),
            Accent = Color.FromArgb(168, 28, 28),
            OnAccent = Color.White,
            Hover = Color.FromArgb(232, 229, 222),
            Chip = Color.FromArgb(243, 241, 236),
            ChipBorder = Color.FromArgb(204, 200, 191),
            Field = Color.White
        };

        public const int CustomSetting = 3;

        // AppSettings.Theme: 0 follow Windows, 1 dark, 2 light, 3 your own panel colour
        public static Theme Resolve(AppSettings settings)
        {
            Theme panel = ResolvePanel(settings);
            if (settings.AccentColor < 0)
            {
                return panel;
            }
            // A copy, so the shared Dark and Light themes are never changed.
            Theme t = (Theme)panel.MemberwiseClone();
            t.Accent = FromRgb(settings.AccentColor);
            t.OnAccent = Contrast(t.Accent, Color.White) >= Contrast(t.Accent, Color.Black) ? Color.White : Color.Black;
            return t;
        }

        // False when the highlight colour is too close to the panel to see by itself.
        public bool AccentStandsOut
        {
            get { return Contrast(Accent, Surface) >= 2.0; }
        }

        // Colour for small marks drawn straight on the panel.
        public Color Mark
        {
            get { return AccentStandsOut ? Accent : Text; }
        }

        // Settings window, menu, pop-ups and dialogs: plain light or dark to match
        // the candidate window, with your highlight colour.
        public static Theme Chrome(AppSettings settings)
        {
            Theme panel = Resolve(settings);
            bool light = Contrast(panel.Surface, Color.Black) > Contrast(panel.Surface, Color.White);
            Theme t = (Theme)(light ? Light : Dark).MemberwiseClone();
            if (settings.AccentColor >= 0)
            {
                t.Accent = panel.Accent;
                t.OnAccent = panel.OnAccent;
            }
            return t;
        }

        private static Theme ResolvePanel(AppSettings settings)
        {
            if (settings.Theme == CustomSetting) return FromPanel(FromRgb(settings.PanelColor));
            if (settings.Theme == 1) return Dark;
            if (settings.Theme == 2) return Light;
            return WindowsUsesLightApps() ? Light : Dark;
        }

        public static Color FromRgb(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        // Builds every other colour from the panel colour so that text stays
        // readable whatever is picked.
        public static Theme FromPanel(Color surface)
        {
            bool lightText = Contrast(surface, Color.White) >= Contrast(surface, Color.Black);
            Color text = lightText ? Color.White : Color.Black;

            Theme t = new Theme();
            t.Surface = surface;
            t.Text = text;
            t.Header = Shade(surface, text, 0.07);
            t.Chip = Shade(surface, text, 0.10);
            t.Hover = Shade(surface, text, 0.16);
            t.Field = Shade(surface, text, 0.04);
            t.Border = Mix(surface, text, 0.38);
            t.ChipBorder = Mix(surface, text, 0.28);
            t.Divider = Mix(surface, text, 0.18);

            t.Muted = text;
            for (double fade = 0.35; fade > 0; fade -= 0.05)
            {
                Color muted = Mix(text, surface, fade);
                if (Contrast(muted, surface) >= 4.5 && Contrast(muted, t.Header) >= 4.0 && Contrast(muted, t.Chip) >= 4.0)
                {
                    t.Muted = muted;
                    break;
                }
            }

            // The usual red disappears on red or similar panels.
            bool redShows = Contrast(Dark.Accent, surface) >= 2.0;
            bool brightRedShows = Contrast(Light.Accent, surface) >= 2.0;
            if (redShows || brightRedShows)
            {
                t.Accent = redShows ? Dark.Accent : Light.Accent;
                t.OnAccent = Color.White;
            }
            else
            {
                t.Accent = text;
                t.OnAccent = lightText ? Color.Black : Color.White;
            }
            return t;
        }

        // Nudges towards the text colour for a visible edge, or away from it
        // when that would make the text hard to read.
        private static Color Shade(Color surface, Color text, double amount)
        {
            Color towards = Mix(surface, text, amount);
            if (Contrast(towards, text) >= 4.5)
            {
                return towards;
            }
            return Mix(surface, text.R > 127 ? Color.Black : Color.White, amount);
        }

        private static Color Mix(Color a, Color b, double amount)
        {
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * amount),
                (int)Math.Round(a.G + (b.G - a.G) * amount),
                (int)Math.Round(a.B + (b.B - a.B) * amount));
        }

        // WCAG contrast ratio, 1 (same) to 21 (black on white).
        public static double Contrast(Color a, Color b)
        {
            double la = Luminance(a);
            double lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(Color c)
        {
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        private static double Channel(int value)
        {
            double v = value / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        private static bool WindowsUsesLightApps()
        {
            try
            {
                object value = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 0);
                return value is int && (int)value != 0;
            }
            catch
            {
                return false;
            }
        }
    }
}
