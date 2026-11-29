using System;
using System.Globalization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// How dates are shown everywhere (screens, messages, printed pages): 29-Nov-2026, and 29-Nov-2026 14:05 with the
    /// time. English month abbreviations whatever the Windows region, so every PC shows the same text.
    /// Files, logs and the admin protocol keep their own fixed machine formats (yyyy-MM-dd ...): only the display changes.
    /// Shared with the admin tool and the serial generator.
    /// </summary>
    public static class AppDate
    {
        public const string DateFormat = "dd-MMM-yyyy";
        public const string DateTimeFormat = "dd-MMM-yyyy HH:mm";

        /// <summary>29-Nov-2026</summary>
        public static string Format(DateTime date)
        {
            return date.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>29-Nov-2026 14:05</summary>
        public static string FormatWithTime(DateTime time)
        {
            return time.ToString(DateTimeFormat, CultureInfo.InvariantCulture);
        }

        private static readonly string[] StoredFormats = { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd" };

        /// <summary>
        /// A date saved as text (2026-11-29, 2026-11-29 14:05[:ss]) in the display format, keeping the time when it has
        /// one; any other text is returned as it is.
        /// </summary>
        public static string Reformat(string stored)
        {
            DateTime d;
            string text = (stored ?? "").Trim();
            if (!DateTime.TryParseExact(text, StoredFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return stored ?? "";
            return text.Length > 10 ? FormatWithTime(d) : Format(d);
        }
    }
}
