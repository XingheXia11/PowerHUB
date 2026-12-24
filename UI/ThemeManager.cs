using System;
using System.Drawing;
using Microsoft.Win32;

namespace PowerHUB.UI
{
    internal static class ThemeManager
    {
        static ThemeManager()
        {
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += delegate(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
            {
                if (e.Category == Microsoft.Win32.UserPreferenceCategory.General) Refresh();
            };
        }

        private static bool isDark;
        private static string mode = "System";

        public static event EventHandler Changed;

        public static bool IsDark { get { return isDark; } }
        public static string Mode { get { return mode; } }

        public static string ModeText()
        {
            if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) return UiText.T("浅色", "Light");
            if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)) return UiText.T("深色", "Dark");
            return UiText.T("跟随系统", "Follow system");
        }

        public static void Apply(string themeMode)
        {
            mode = string.Equals(themeMode, "Dark", StringComparison.OrdinalIgnoreCase) ? "Dark" :
                   string.Equals(themeMode, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "System";
            Refresh();
        }

        public static void Refresh()
        {
            bool newValue;
            if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)) newValue = true;
            else if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) newValue = false;
            else newValue = ReadWindowsTheme();
            bool changed = newValue != isDark;
            isDark = newValue;
            if (changed && Changed != null) Changed(null, EventArgs.Empty);
        }

        private static bool ReadWindowsTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return false;
                    object value = key.GetValue("AppsUseLightTheme");
                    return value == null || (int)value == 0;
                }
            }
            catch
            {
                return false;
            }
        }
    }

    // Material 3 baseline color roles for a light/dark tonal surface system.
    internal static class UiColors
    {
        public static Color Background { get { return Pick(0xF5F9FF, 0x131A21); } }
        public static Color Card { get { return Pick(0xFFFFFF, 0x1A222C); } }
        public static Color SurfaceContainer { get { return Pick(0xEFF4FA, 0x202B35); } }
        public static Color SurfaceContainerHigh { get { return Pick(0xE5EDF6, 0x2A3642); } }
        public static Color CardBorder { get { return OutlineVariant; } }
        public static Color Primary { get { return Pick(0x0061A4, 0xA8C7FA); } }
        public static Color OnPrimary { get { return Pick(0xFFFFFF, 0x003258); } }
        public static Color PrimaryContainer { get { return Pick(0xD1E4FF, 0x004A77); } }
        public static Color OnPrimaryContainer { get { return Pick(0x001D36, 0xD1E4FF); } }
        public static Color Tertiary { get { return Pick(0x006874, 0x4FD8EB); } }
        public static Color TertiaryContainer { get { return Pick(0x9CF0FF, 0x004F58); } }
        public static Color Purple { get { return Pick(0x6750A4, 0xD0BCFF); } }
        public static Color PurpleContainer { get { return Pick(0xEADDFF, 0x4F378B); } }
        public static Color Brand { get { return Primary; } }
        public static Color Secondary { get { return Pick(0x535F70, 0xB8C8D9); } }
        public static Color OnSecondary { get { return Pick(0xFFFFFF, 0x233240); } }
        public static Color SecondaryFill { get { return SurfaceContainer; } }
        public static Color SecondaryHover { get { return SurfaceContainerHigh; } }
        public static Color Hover { get { return SurfaceContainerHigh; } }
        public static Color Track { get { return Pick(0xDDE5EF, 0x3E4A56); } }
        public static Color TextMain { get { return Pick(0x1A1C1E, 0xE1E7EF); } }
        public static Color TextSub { get { return Pick(0x44474E, 0xBCC7D3); } }
        public static Color SectionText { get { return Pick(0x535F70, 0xB8C8D9); } }
        public static Color Line { get { return OutlineVariant; } }
        public static Color Outline { get { return Pick(0x73777F, 0x8795A4); } }
        public static Color OutlineVariant { get { return Pick(0xC4CFDA, 0x3E4A56); } }
        public static Color DisabledText { get { return Pick(0x73777F, 0x8795A4); } }
        public static Color DisabledOnFill { get { return Pick(0x73777F, 0x8795A4); } }
        public static Color Low { get { return Pick(0xB3261E, 0xF2B8B5); } }
        public static Color ErrorContainer { get { return Pick(0xF9DEDC, 0x8C1D18); } }
        public static Color OnErrorContainer { get { return Pick(0x410E0B, 0xF9DEDC); } }
        public static Color Charging { get { return Primary; } }
        public static Color Normal { get { return Pick(0x386A20, 0xA8D08D); } }
        public static Color NormalContainer { get { return Pick(0xD0E8B4, 0x234D0F); } }
        public static Color Warning { get { return Pick(0x8C5000, 0xF5B977); } }
        public static Color WarningContainer { get { return Pick(0xFFDEAC, 0x673B00); } }
        public static Color Balanced { get { return Primary; } }
        public static Color SwitchOnTrack { get { return Brand; } }
        public static Color SwitchOffTrack { get { return Outline; } }
        public static Color SwitchOnThumb { get { return OnPrimary; } }
        public static Color SwitchOffThumb { get { return Card; } }
        public static Color SwitchDisabledOnTrack { get { return Pick(0xE1E5EA, 0x293541); } }
        public static Color SwitchDisabledOffTrack { get { return Pick(0xE1E5EA, 0x293541); } }
        public static Color SwitchDisabledOnThumb { get { return Pick(0xF5F9FF, 0x708090); } }
        public static Color SwitchDisabledOffThumb { get { return Pick(0xF5F9FF, 0x708090); } }
        public static Color IconInk { get { return TextSub; } }

        private static Color Pick(int light, int dark)
        {
            int rgb = ThemeManager.IsDark ? dark : light;
            return System.Drawing.Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }
    }
}
