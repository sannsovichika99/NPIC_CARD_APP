using System.Collections.Generic;
using System.Text;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Puts Khmer text in the one order Unicode expects, so that text that looks the same is the same text.
    /// <para>
    /// Khmer keyboards let the marks of a syllable be typed in any order, and fonts often draw the wrong orders the same
    /// way. The best-known case: a consonant shifter (៊ triisap, ៉ muusikatoan) is drawn below the letter, like ុ, when an
    /// above vowel follows, so people type "ស + ី + ុ" for "ស៊ី". To a computer the two are different words: a search, a
    /// name match or another phone may not show it right.
    /// </para>
    /// Per syllable (a consonant or independent vowel and the marks after it) this:
    /// <list type="bullet">
    /// <item>sorts the marks: base, robat ៌, subscripts (្ + letter, ្រ last), shifter, vowel, signs above (ំ ់ ៍…), signs after (ះ ៈ);</item>
    /// <item>turns ុ followed by an above vowel into the shifter it stands for: ស+ី+ុ = ស+៊+ី, ម+ី+ុ = ម+៉+ី;</item>
    /// <item>joins split vowels: េ+ី = ើ, េ+ា = ោ, ើ+ា = ោ+ី;</item>
    /// <item>drops a mark typed twice (ីី, ្្) and replaces characters Unicode no longer recommends (ឣ ឤ ៘, invisible ឴ ឵).</item>
    /// </list>
    /// Based on the Khmer normalization of SIL (khnormal). Text without Khmer is returned unchanged.
    /// </summary>
    internal static class KhmerNormalizer
    {
        // Character classes, in the order the marks of a syllable must come.
        private enum Cat : byte
        {
            Other = 0,     // not part of a syllable: space, digit, punctuation, Latin…
            Base = 1,      // consonant, independent vowel, ◌
            Robat = 2,     // ៌
            Coeng = 3,     // ្ and the letter after it (subscript)
            Shift = 4,     // ៉ ៊
            Joiner = 5,    // ZWNJ / ZWJ right after a shifter (keeps it above: "ប៉‌ី")
            VPre = 6,      // េ ែ ៃ ោ ៅ ើ ឿ ៀ
            VBelow = 7,    // ុ ូ ួ
            VAbove = 8,    // ិ ី ឹ ឺ
            VPost = 9,     // ា
            SignAbove = 10, // ំ ់ ៍ ៎ ៏ ័ ៑ ៓ ៝
            SignAfter = 11  // ះ ៈ
        }

        private const char Coeng = '\u17D2';
        private const char U = '\u17BB';            // ុ
        private const char Triisap = '\u17CA';      // ៊  series 1 → series 2 (ស៊ ហ៊ អ៊)
        private const char Muusikatoan = '\u17C9';  // ៉  series 2 → series 1 (ម៉ ង៉ យ៉ ប៉)
        private const char Ro = '\u179A';
        private const char Ba = '\u1794';

        /// <summary>True when <paramref name="text"/> has a character of the Khmer block (U+1780–U+17FF, U+19E0–U+19FF).</summary>
        public static bool HasKhmer(string text)
        {
            if (text == null) return false;
            foreach (char c in text)
                if (c >= '\u1780' && c <= '\u17FF' || c >= '\u19E0' && c <= '\u19FF') return true;
            return false;
        }

        /// <summary><paramref name="text"/> with every Khmer syllable in Unicode order (see the class); other text untouched.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text) || !HasKhmer(text)) return text;
            text = ReplaceDeprecated(text);

            int n = text.Length;
            Cat[] cats = Categorize(text, 0, n);
            var sb = new StringBuilder(n);
            int i = 0;
            while (i < n)
            {
                if (cats[i] != Cat.Base)
                {
                    sb.Append(text[i++]);
                    continue;
                }
                int j = i + 1;
                while (j < n && cats[j] > Cat.Base) j++;   // the marks of this syllable
                if (j - i == 1) sb.Append(text[i]);
                else sb.Append(Syllable(text.Substring(i, j - i)));
                i = j;
            }
            return sb.ToString();
        }

        /// <summary>One syllable (base first) put in order.</summary>
        private static string Syllable(string s)
        {
            s = Sort(s);
            s = RemoveRepeats(s);
            s = CoengRoLast(s);
            s = JoinVowels(s);

            // ុ + above vowel = the shifter the font draws as ុ (only when the syllable has no shifter yet).
            if (s.IndexOf(U) > 0 && s.IndexOf(Triisap) < 0 && s.IndexOf(Muusikatoan) < 0 && HasAboveVowel(s))
            {
                s = s.Replace(U, TakesTriisap(s) ? Triisap : Muusikatoan);
                s = Sort(s);   // the shifter goes before the vowels
            }
            return s;
        }

        // ===================== Steps =====================

        /// <summary>The marks after the base in class order; marks of the same class keep their order (stable sort).</summary>
        private static string Sort(string s)
        {
            Cat[] cats = Categorize(s, 0, s.Length);
            bool sorted = true;
            for (int k = 1; k < cats.Length && sorted; k++) sorted = cats[k] >= cats[k - 1];
            if (sorted) return s;

            var order = new List<int>(s.Length);
            for (int k = 0; k < s.Length; k++) order.Add(k);
            // Insertion sort: stable, and a syllable is only a few characters.
            for (int a = 1; a < order.Count; a++)
            {
                int item = order[a], b = a - 1;
                while (b >= 0 && cats[order[b]] > cats[item])
                {
                    order[b + 1] = order[b];
                    b--;
                }
                order[b + 1] = item;
            }
            var sb = new StringBuilder(s.Length);
            foreach (int k in order) sb.Append(s[k]);
            return sb.ToString();
        }

        /// <summary>A mark typed twice in a row once (ីី → ី, ្្ → ្); subscript letters are left alone (ស្ស).</summary>
        private static string RemoveRepeats(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int k = 0; k < s.Length; k++)
            {
                char c = s[k];
                bool letter = IsLetter(c);   // a base or the letter of a subscript
                if (k > 0 && c == s[k - 1] && !letter) continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Subscript ro (្រ) after the other subscripts: ស + ្រ + ្ត → ស + ្ត + ្រ (ស្ត្រ).</summary>
        private static string CoengRoLast(string s)
        {
            int ro = -1;
            for (int k = 1; k + 1 < s.Length; k++)
                if (s[k] == Coeng && s[k + 1] == Ro) { ro = k; break; }
            if (ro < 0) return s;

            // The subscripts that follow ្រ.
            int end = ro + 2;
            while (end + 1 < s.Length && s[end] == Coeng && IsLetter(s[end + 1])) end += 2;
            if (end == ro + 2) return s;
            return s.Substring(0, ro) + s.Substring(ro + 2, end - ro - 2) + Coeng + Ro + s.Substring(end);
        }

        /// <summary>Vowels typed in two parts joined: េ+ី = ើ, ើ+ា = ោ+ី, េ+ា = ោ.</summary>
        private static string JoinVowels(string s)
        {
            if (s.IndexOf('\u17C1') < 0 && s.IndexOf('\u17BE') < 0) return s;
            return s.Replace("\u17C1\u17B8", "\u17BE")
                    .Replace("\u17BE\u17B6", "\u17C4\u17B8")
                    .Replace("\u17C1\u17B6", "\u17C4");
        }

        /// <summary>Unicode's replacements for characters it no longer recommends.</summary>
        private static string ReplaceDeprecated(string text)
        {
            bool any = false;
            foreach (char c in text)
                if (c == '\u17A3' || c == '\u17A4' || c == '\u17B4' || c == '\u17B5' || c == '\u17D8') { any = true; break; }
            if (!any) return text;
            return text.Replace("\u17A3", "\u17A2")             // ឣ → អ
                       .Replace("\u17A4", "\u17A2\u17B6")       // ឤ → អា
                       .Replace("\u17B4", "")                   // invisible inherent vowels
                       .Replace("\u17B5", "")
                       .Replace("\u17D8", "\u17D4\u179B\u17D4"); // ៘ → ។ល។
        }

        // ===================== Classes =====================

        private static Cat[] Categorize(string s, int start, int end)
        {
            var cats = new Cat[end - start];
            for (int k = start; k < end; k++)
            {
                char c = s[k];
                Cat cat = CatOf(c);
                if (k > start)
                {
                    char prev = s[k - 1];
                    Cat prevCat = cats[k - 1 - start];
                    if (prev == Coeng && cat == Cat.Base) cat = Cat.Coeng;                        // ្ + letter = one subscript
                    else if ((c == '\u200C' || c == '\u200D') && prevCat == Cat.Shift) cat = Cat.Joiner;
                }
                cats[k - start] = cat;
            }
            return cats;
        }

        private static Cat CatOf(char c)
        {
            if (c == '\u25CC') return Cat.Base;                     // ◌ (dotted circle, used to show a mark alone)
            if (c < '\u1780' || c > '\u17DD') return Cat.Other;
            if (c <= '\u17A2') return Cat.Base;                     // consonants
            if (c <= '\u17A4') return Cat.Other;                    // deprecated (replaced before)
            if (c <= '\u17B3') return Cat.Base;                     // independent vowels
            if (c <= '\u17B5') return Cat.Other;                    // invisible inherent vowels (removed before)
            if (c == '\u17B6') return Cat.VPost;                    // ា
            if (c <= '\u17BA') return Cat.VAbove;                   // ិ ី ឹ ឺ
            if (c <= '\u17BD') return Cat.VBelow;                   // ុ ូ ួ
            if (c <= '\u17C5') return Cat.VPre;                     // ើ ឿ ៀ េ ែ ៃ ោ ៅ
            if (c == '\u17C6') return Cat.SignAbove;                // ំ
            if (c <= '\u17C8') return Cat.SignAfter;                // ះ ៈ
            if (c <= '\u17CA') return Cat.Shift;                    // ៉ ៊
            if (c == '\u17CB') return Cat.SignAbove;                // ់
            if (c == '\u17CC') return Cat.Robat;                    // ៌
            if (c <= '\u17D1') return Cat.SignAbove;                // ៍ ៎ ៏ ័ ៑
            if (c == '\u17D2') return Cat.Coeng;                    // ្
            if (c == '\u17D3') return Cat.SignAbove;                // ៓
            if (c == '\u17DD') return Cat.SignAbove;                // ៝
            return Cat.Other;                                       // ។ ៕ ៖ ៗ ៘ ៙ ៚ ៛ ៜ
        }

        private static bool IsLetter(char c)
        {
            return c >= '\u1780' && c <= '\u17A2' || c >= '\u17A5' && c <= '\u17B3' || c == '\u25CC';
        }

        /// <summary>A vowel or sign drawn above the letter, which pushes a shifter below (where it looks like ុ).</summary>
        private static bool HasAboveVowel(string s)
        {
            foreach (char c in s)
                if (c >= '\u17B7' && c <= '\u17BA' || c == '\u17BE' || c == '\u17BF' || c == '\u17D0' || c == '\u17DD') return true;
            return false;
        }

        /// <summary>
        /// Triisap (៊) for a syllable with a series-1 letter and no ប (ស៊ី ហ៊ី អ៊ី); muusikatoan (៉) for series 2 and ប
        /// (ម៉ី យ៉ី ប៉ី).
        /// </summary>
        private static bool TakesTriisap(string s)
        {
            bool series1 = false;
            for (int k = 0; k < s.Length; k++)
            {
                char c = s[k];
                bool letter = k == 0 || s[k - 1] == Coeng;
                if (!letter || !IsLetter(c)) continue;
                if (c == Ba) return false;
                if (IsSeries1(c)) series1 = true;
            }
            return series1;
        }

        // ក ខ ច ឆ ដ ឋ ណ ត ថ ប ផ ឝ ឞ ស ហ ឡ អ
        private static bool IsSeries1(char c)
        {
            switch (c)
            {
                case '\u1780': case '\u1781': case '\u1785': case '\u1786': case '\u178A': case '\u178B':
                case '\u178E': case '\u178F': case '\u1790': case '\u1794': case '\u1795': case '\u179D':
                case '\u179E': case '\u179F': case '\u17A0': case '\u17A1': case '\u17A2':
                    return true;
                default:
                    return false;
            }
        }
    }
}
