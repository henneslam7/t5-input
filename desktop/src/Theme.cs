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

        // setting: 0 follow Windows, 1 dark, 2 light
        public static Theme Resolve(int setting)
        {
            if (setting == 1) return Dark;
            if (setting == 2) return Light;
            return WindowsUsesLightApps() ? Light : Dark;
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
