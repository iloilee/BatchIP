using System;

namespace BatchIP
{
    public static class L
    {
        public static string Lang { get; private set; } = "vi";

        public static bool IsEn => string.Equals(Lang, "en", StringComparison.OrdinalIgnoreCase);

        public static void SetLang(string lang)
        {
            Lang = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
        }

        public static string T(string vi, string en) => IsEn ? en : vi;
    }
}
