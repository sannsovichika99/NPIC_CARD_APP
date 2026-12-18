using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Finds the sender's own name in a group message, after an intro phrase such as "ខ្ញុំបាទឈ្មោះ", "នាងខ្ញុំ" or
    /// "my name is": "ជម្រាបសួរលោកគ្រូ ខ្ញុំឈ្មោះ សៀន ចន្ទ ស្នើសុំធ្វើកាត ឆ្នាំទី1" → "សៀន ចន្ទ".
    /// <para>
    /// The name is the words right after the phrase (a leading "ឈ្មោះ", "គឺ" or ":" skipped), at most
    /// <see cref="MaxWords"/>, ending at punctuation, a digit, a line break, a switch between Khmer and Latin letters, or
    /// a word that starts the rest of the request (ស្នើសុំ, សូម, ឆ្នាំទី, ជានិស្សិត…).
    /// </para>
    /// </summary>
    public static class TelegramNameFinder
    {
        public const int MaxWords = 3;

        /// <summary>The phrases of a new install (Telegram › Group Message Reader › Name after).</summary>
        public static readonly string[] DefaultMarkers =
        {
            "ខ្ញុំបាទឈ្មោះ", "នាងខ្ញុំឈ្មោះ", "ខ្ញុំឈ្មោះ", "នាងខ្ញុំ", "ខ្ញុំបាទ", "ឈ្មោះ", "my name is"
        };

        /// <summary>Skipped right after the phrase: "ខ្ញុំបាទ ឈ្មោះ សុខ" and "ឈ្មោះ៖ សុខ" give "សុខ".</summary>
        private static readonly string[] LeadingFillers = { "ឈ្មោះ", "គឺជា", "គឺ", "name is", "is" };

        /// <summary>A word starting with one of these ends the name.</summary>
        private static readonly string[] StopWords =
        {
            "ស្នើសុំ", "ស្នើ", "សូម", "សុំ", "ធ្វើ", "ជានិស្សិត", "ជាសិស្ស", "និស្សិត", "សិស្ស", "ឆ្នាំ", "ជំនាន់", "ថ្នាក់",
            "ដេប៉ាតឺម៉ង់", "ផ្នែក", "ឯកទេស", "ជំនាញ", "មហាវិទ្យាល័យ", "មកពី", "រៀន", "អត្តលេខ", "លេខ", "ភេទ", "ចង់", "បាទ", "ចាស",
            "ចា៎ស", "ហើយ", "ដែល", "នៅ", "និង", "ពី", "កាត",
            "please", "from", "student", "and", "want", "would", "request", "year", "class", "id"
        };

        /// <summary>Also end the name inside a word, when typed without a space: "ចន្ទស្នើសុំ" → "ចន្ទ".</summary>
        private static readonly string[] StrongStops = { "ស្នើសុំ", "ជានិស្សិត", "ជាសិស្ស", "ឆ្នាំទី", "សូមធ្វើ", "សុំធ្វើ" };

        private static readonly char[] EndChars = ",.;:!?()[]{}\"'“”‘’។៕៖!?/\\|@#+=*&%$~<>".ToCharArray();

        /// <summary>The phrases saved in the settings (one per line); the default ones when nothing is saved.</summary>
        public static List<string> ParseMarkers(string saved)
        {
            if (saved == null) return DefaultMarkers.ToList();
            return saved.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(m => Normalize(m).Trim()).Where(m => m.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string JoinMarkers(IEnumerable<string> markers)
        {
            return string.Join("\n", markers);
        }

        /// <summary>
        /// A name to compare with: spaces and zero-width spaces left out, upper case. A name typed in Telegram rarely has
        /// the same spacing as the student list: "សៀន  ចន្ទ" and "សៀនចន្ទ" give the same key.
        /// </summary>
        public static string NameKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
                if (!char.IsWhiteSpace(c) && c != '\u200B' && c != '\u200C' && c != '\u200D' && c != '\uFEFF') sb.Append(c);
            return sb.ToString().ToUpperInvariant();
        }

        /// <summary>The name after the first intro phrase of <paramref name="text"/>, or null when none is found.</summary>
        public static string Find(string text, IList<string> markers)
        {
            if (string.IsNullOrEmpty(text) || markers == null || markers.Count == 0) return null;
            text = Normalize(text);

            // The earliest phrase wins; at the same place the longest ("ខ្ញុំបាទឈ្មោះ" before "ខ្ញុំបាទ").
            int best = -1, bestLength = 0;
            foreach (string raw in markers)
            {
                string marker = Normalize(raw ?? "").Trim();
                if (marker.Length == 0) continue;
                int at = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                while (at >= 0 && at + marker.Length < text.Length && IsLatinLetter(marker[marker.Length - 1]) && IsLatinLetter(text[at + marker.Length]))
                    at = text.IndexOf(marker, at + 1, StringComparison.OrdinalIgnoreCase);   // "is" inside "this"
                if (at < 0) continue;
                if (best < 0 || at < best || (at == best && marker.Length > bestLength))
                {
                    best = at;
                    bestLength = marker.Length;
                }
            }
            if (best < 0) return null;

            string rest = text.Substring(best + bestLength);
            rest = SkipFillers(rest);

            // Up to the first line break, punctuation mark or digit.
            int end = rest.Length;
            for (int i = 0; i < rest.Length; i++)
            {
                char c = rest[i];
                if (c == '\n' || char.IsDigit(c) || Array.IndexOf(EndChars, c) >= 0) { end = i; break; }
            }
            rest = rest.Substring(0, end);

            var words = new List<string>();
            int script = 0;   // 1 Khmer, 2 Latin: a switch ends the name ("សុខ ដារា IT")
            foreach (string token in rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string word = token;
                if (StartsWithStop(word)) break;
                int cut = StrongStopIndex(word);
                bool last = false;
                if (cut > 0)
                {
                    word = word.Substring(0, cut);
                    last = true;
                }
                int s = ScriptOf(word);
                if (script != 0 && s != 0 && s != script) break;
                if (s != 0) script = s;
                words.Add(word);
                if (last || words.Count == MaxWords) break;
            }
            string name = string.Join(" ", words).Trim();
            return name.Length == 0 ? null : name;
        }

        private static string SkipFillers(string rest)
        {
            bool again = true;
            while (again)
            {
                again = false;
                rest = rest.TrimStart(' ', ':', '៖', '-', '–', '—', ',', '.');
                foreach (string filler in LeadingFillers)
                {
                    if (!rest.StartsWith(filler, StringComparison.OrdinalIgnoreCase)) continue;
                    // A Latin filler must be a whole word ("is", not "Isabel").
                    if (IsLatinLetter(filler[0]) && rest.Length > filler.Length && IsLatinLetter(rest[filler.Length])) continue;
                    rest = rest.Substring(filler.Length);
                    again = true;
                    break;
                }
            }
            return rest;
        }

        private static bool StartsWithStop(string word)
        {
            foreach (string stop in StopWords)
            {
                if (!word.StartsWith(stop, StringComparison.OrdinalIgnoreCase)) continue;
                // A Latin stop word must be the whole word ("and", not "Andy").
                if (IsLatinLetter(stop[0]) && word.Length > stop.Length && IsLatinLetter(word[stop.Length])) continue;
                return true;
            }
            return false;
        }

        private static int StrongStopIndex(string word)
        {
            int best = -1;
            foreach (string stop in StrongStops)
            {
                int at = word.IndexOf(stop, StringComparison.Ordinal);
                if (at > 0 && (best < 0 || at < best)) best = at;
            }
            return best;
        }

        /// <summary>1 when the word has Khmer letters, 2 when Latin letters, 0 when neither.</summary>
        private static int ScriptOf(string word)
        {
            foreach (char c in word)
            {
                if (c >= 'ក' && c <= '៿') return 1;
                if (IsLatinLetter(c)) return 2;
            }
            return 0;
        }

        private static bool IsLatinLetter(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        /// <summary>Zero-width spaces out, tabs and no-break spaces as plain spaces, CR LF as LF.</summary>
        private static string Normalize(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c == '​' || c == '﻿') continue;
                if (c == '\r') continue;
                sb.Append(c == '\t' || c == ' ' || c == ' ' ? ' ' : c);
            }
            return sb.ToString();
        }
    }
}
