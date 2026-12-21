using System;
using System.Text;
using System.Text.RegularExpressions;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Text of any language made ready to send to Telegram, show, save or compare.
    /// <list type="bullet">
    /// <item>All languages: broken UTF-16 (a lone surrogate, which Telegram refuses) replaced with �, invisible control
    /// characters and byte order marks taken out, and Unicode NFC: an accent typed as a separate mark is joined to its
    /// letter (e + ́ = é; Vietnamese, French, Korean jamo…), so the same word is always the same characters.</item>
    /// <item>Khmer: syllables in Unicode order, ស+ី+ុ = ស+៊+ី (see <see cref="KhmerNormalizer"/>).</item>
    /// <item>Thai and Lao: ํ+า = ำ, the tone mark after the vowel above (น+ำ+้ = น+้+ำ).</item>
    /// </list>
    /// The result is stable: normalizing it again gives the same text. Plain ASCII and Latin-1 text is returned as is.
    /// </summary>
    internal static class TextNormalizer
    {
        /// <summary><paramref name="text"/> cleaned and in Unicode order (see the class). Null stays null.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text) || IsSimple(text)) return text;

            string s = Clean(text);
            try
            {
                if (!s.IsNormalized(NormalizationForm.FormC)) s = s.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException) { }   // not possible after Clean; kept so that a message is never lost

            s = KhmerNormalizer.Normalize(s);
            s = ThaiLao(s);
            return s;
        }

        /// <summary>
        /// A key to compare names and short texts: normalized, also by compatibility (ﬁ = fi, full-width Ａ = A), with
        /// spaces, zero-width spaces and joiners taken out, subscript ដ and ត counted the same (្ដ = ្ត: they are drawn
        /// alike) and upper case. "សុី  វណ្ណា" and "ស៊ីវណ្ណា" give the same key.
        /// </summary>
        public static string Key(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
                if (!char.IsWhiteSpace(c) && !IsInvisible(c)) sb.Append(c);
            string s = Clean(sb.ToString());
            try
            {
                s = s.Normalize(NormalizationForm.FormKC);
            }
            catch (ArgumentException) { }
            s = Normalize(s);
            if (s.IndexOf('\u17D2') >= 0) s = s.Replace("\u17D2\u178A", "\u17D2\u178F");
            return s.ToUpperInvariant();
        }

        /// <summary>Two texts that read the same (same <see cref="Key"/>).</summary>
        public static bool SameText(string a, string b)
        {
            return string.Equals(Key(a), Key(b), StringComparison.Ordinal);
        }

        /// <summary>A character that takes no space: zero-width space and (non-)joiners, word joiner, soft hyphen, BOM.</summary>
        public static bool IsInvisible(char c)
        {
            return c == '\u200B' || c == '\u200C' || c == '\u200D' || c == '\u2060' || c == '\u00AD' || c == '\uFEFF';
        }

        // ===================== All languages =====================

        /// <summary>ASCII and Latin-1 letters without control characters: already normalized, nothing to do.</summary>
        private static bool IsSimple(string text)
        {
            foreach (char c in text)
                if (c >= '\u0300' || c < ' ' && c != '\n' && c != '\r' && c != '\t' || c >= '\u007F' && c <= '\u009F') return false;
            return true;
        }

        /// <summary>Lone surrogates → U+FFFD; control characters (but tab and line breaks) and BOMs out.</summary>
        private static string Clean(string text)
        {
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        sb.Append(c).Append(text[++i]);   // an emoji or other character outside the BMP
                        continue;
                    }
                    sb.Append('\uFFFD');
                    continue;
                }
                if (char.IsLowSurrogate(c))
                {
                    sb.Append('\uFFFD');
                    continue;
                }
                if (c < ' ' && c != '\n' && c != '\r' && c != '\t') continue;
                if (c >= '\u007F' && c <= '\u009F') continue;
                if (c == '\uFEFF' || c == '\uFFFE') continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        // ===================== Thai and Lao =====================

        // Thai: ํ [tone] า → [tone] ำ ; ำ tone → tone ำ ; tone + vowel above → vowel above + tone ; a mark twice → once.
        private static readonly Regex ThaiAm = new Regex("\u0E4D([\u0E48-\u0E4B]?)\u0E32", RegexOptions.Compiled);
        private static readonly Regex ThaiAmTone = new Regex("\u0E33([\u0E48-\u0E4B])", RegexOptions.Compiled);
        private static readonly Regex ThaiToneVowel = new Regex("([\u0E48-\u0E4B])([\u0E31\u0E34-\u0E37])", RegexOptions.Compiled);
        private static readonly Regex ThaiTwice = new Regex("([\u0E31\u0E34-\u0E3A\u0E47-\u0E4E])\\1+", RegexOptions.Compiled);

        // Lao: the same rules with the Lao letters.
        private static readonly Regex LaoAm = new Regex("\u0ECD([\u0EC8-\u0ECB]?)\u0EB2", RegexOptions.Compiled);
        private static readonly Regex LaoAmTone = new Regex("\u0EB3([\u0EC8-\u0ECB])", RegexOptions.Compiled);
        private static readonly Regex LaoToneVowel = new Regex("([\u0EC8-\u0ECB])([\u0EB1\u0EB4-\u0EB7\u0EBB])", RegexOptions.Compiled);
        private static readonly Regex LaoTwice = new Regex("([\u0EB1\u0EB4-\u0EBC\u0EC8-\u0ECD])\\1+", RegexOptions.Compiled);

        private static string ThaiLao(string s)
        {
            bool thai = false, lao = false;
            foreach (char c in s)
            {
                if (c >= '\u0E00' && c <= '\u0E7F') thai = true;
                else if (c >= '\u0E80' && c <= '\u0EFF') lao = true;
            }
            if (thai)
            {
                s = ThaiAm.Replace(s, "$1\u0E33");
                s = ThaiAmTone.Replace(s, "$1\u0E33");
                s = ThaiToneVowel.Replace(s, "$2$1");
                s = ThaiTwice.Replace(s, "$1");
            }
            if (lao)
            {
                s = LaoAm.Replace(s, "$1\u0EB3");
                s = LaoAmTone.Replace(s, "$1\u0EB3");
                s = LaoToneVowel.Replace(s, "$2$1");
                s = LaoTwice.Replace(s, "$1");
            }
            return s;
        }
    }
}
