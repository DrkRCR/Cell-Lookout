using System;
using System.Windows.Media;
using Microsoft.Win32;

namespace BatteryWidget
{
    public class ThemePalette
    {
        public Color WindowBg { get; set; }
        public Color CardBorder { get; set; }
        public Color TileBg { get; set; }
        public Color TileBorder { get; set; }
        public Color PrimaryText { get; set; }
        public Color SecondaryText { get; set; }
        public Color MutedText { get; set; }
        public Color Accent { get; set; }
        public Color TrackColor { get; set; }
        public bool IsLight { get; set; }

        public static ThemePalette Resolve(ThemeMode mode)
        {
            switch (mode)
            {
                case ThemeMode.AmoledBlack:
                    return new ThemePalette
                    {
                        WindowBg = Color.FromRgb(0, 0, 0),
                        CardBorder = Color.FromArgb(70, 255, 255, 255),
                        TileBg = Color.FromArgb(26, 255, 255, 255),
                        TileBorder = Color.FromArgb(30, 255, 255, 255),
                        PrimaryText = Color.FromRgb(255, 255, 255),
                        SecondaryText = Color.FromRgb(180, 190, 205),
                        MutedText = Color.FromRgb(120, 130, 148),
                        Accent = Color.FromRgb(52, 211, 153),
                        TrackColor = Color.FromArgb(55, 255, 255, 255),
                        IsLight = false
                    };

                case ThemeMode.LightFrost:
                    return new ThemePalette
                    {
                        WindowBg = Color.FromRgb(242, 246, 252),
                        CardBorder = Color.FromArgb(45, 15, 23, 42),
                        TileBg = Color.FromArgb(20, 15, 23, 42),
                        TileBorder = Color.FromArgb(26, 15, 23, 42),
                        PrimaryText = Color.FromRgb(15, 23, 42),
                        SecondaryText = Color.FromRgb(71, 85, 105),
                        MutedText = Color.FromRgb(100, 116, 139),
                        Accent = Color.FromRgb(16, 185, 129),
                        TrackColor = Color.FromArgb(38, 15, 23, 42),
                        IsLight = true
                    };

                case ThemeMode.AccentSync:
                    Color accent = ReadWindowsAccentColor();
                    return new ThemePalette
                    {
                        WindowBg = Color.FromRgb(15, 20, 30),
                        CardBorder = Color.FromArgb(110, accent.R, accent.G, accent.B),
                        TileBg = Color.FromArgb(28, accent.R, accent.G, accent.B),
                        TileBorder = Color.FromArgb(55, accent.R, accent.G, accent.B),
                        PrimaryText = Color.FromRgb(245, 248, 252),
                        SecondaryText = Color.FromRgb(190, 202, 218),
                        MutedText = Color.FromRgb(130, 146, 168),
                        Accent = accent,
                        TrackColor = Color.FromArgb(55, 255, 255, 255),
                        IsLight = false
                    };

                default: // DarkGlass
                    return new ThemePalette
                    {
                        WindowBg = Color.FromRgb(16, 22, 34),
                        CardBorder = Color.FromArgb(80, 255, 255, 255),
                        TileBg = Color.FromArgb(24, 255, 255, 255),
                        TileBorder = Color.FromArgb(26, 255, 255, 255),
                        PrimaryText = Color.FromRgb(241, 245, 249),
                        SecondaryText = Color.FromRgb(186, 198, 214),
                        MutedText = Color.FromRgb(130, 145, 166),
                        Accent = Color.FromRgb(52, 211, 153),
                        TrackColor = Color.FromArgb(55, 255, 255, 255),
                        IsLight = false
                    };
            }
        }

        private static Color ReadWindowsAccentColor()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\DWM", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AccentColor");
                        if (val is int)
                        {
                            // DWM AccentColor is stored as ABGR
                            uint abgr = unchecked((uint)(int)val);
                            byte r = (byte)(abgr & 0xFF);
                            byte g = (byte)((abgr >> 8) & 0xFF);
                            byte b = (byte)((abgr >> 16) & 0xFF);
                            return Color.FromRgb(r, g, b);
                        }
                    }
                }
            }
            catch { }

            return Color.FromRgb(56, 189, 248); // fallback sky blue
        }
    }
}
