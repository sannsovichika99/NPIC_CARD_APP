using System.Text.RegularExpressions;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Telegram bot token hygiene. The token itself is kept DPAPI-encrypted in the settings
    /// (<see cref="AppSettings.TelegramBotToken"/>) and in memory while connected; it never goes into messages.json, the
    /// status line or a dialog. Every message that could carry it (exceptions, Telegram error descriptions) passes
    /// through <see cref="Redact"/> first.
    /// </summary>
    public static class SecureTokenProvider
    {
        private static readonly Regex TokenPattern = new Regex(@"(bot)?\d{5,}:[A-Za-z0-9_-]{20,}", RegexOptions.CultureInvariant);
        private static readonly Regex WholeToken = new Regex(@"^\d{5,}:[A-Za-z0-9_-]{20,}$", RegexOptions.CultureInvariant);

        /// <summary>The text with every bot token in it replaced by [REDACTED_TOKEN].</summary>
        public static string Redact(string text)
        {
            return string.IsNullOrEmpty(text) ? text ?? "" : TokenPattern.Replace(text, "[REDACTED_TOKEN]");
        }

        /// <summary>True when the text has the shape of a bot token from @BotFather (123456789:AA…).</summary>
        public static bool LooksValid(string token)
        {
            return !string.IsNullOrEmpty(token) && WholeToken.IsMatch(token);
        }

        /// <summary>The bot's id: the number before the ":" of its token (123456789:AA… → 123456789); null when it has none.</summary>
        public static long? BotIdOf(string token)
        {
            token = (token ?? "").Trim();
            int colon = token.IndexOf(':');
            long id;
            return colon > 0 && long.TryParse(token.Substring(0, colon), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out id) ? id : (long?)null;
        }
    }
}
