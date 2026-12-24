namespace PowerHUB.UI
{
    internal static class UiText
    {
        private static string language = "zh";

        public static bool IsEnglish { get { return language == "en"; } }

        public static void SetLanguage(string value)
        {
            language = string.Equals(value, "en", System.StringComparison.OrdinalIgnoreCase) ? "en" : "zh";
        }

        public static string T(string chinese, string english)
        {
            return IsEnglish ? english : chinese;
        }

        public static string DeviceCount(int count)
        {
            return IsEnglish ? count + (count == 1 ? " device" : " devices") : count + " 台设备";
        }

        public static string Interval(int seconds)
        {
            return IsEnglish ? seconds + " s" : seconds + " 秒";
        }
    }
}
