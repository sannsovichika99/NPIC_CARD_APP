using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The corrections in the messages of a group's history (Telegram → Import Chat Export…), for Student Corrections:
    /// the /update forms, and what students wrote in their own words when the list posted for them to check was wrong, e.g.
    /// <code>
    /// លោកគ្រូ លេខរៀងទី ៦៧ ខុសឈ្មោះត្រកូល អោម ដាលីត លោកគ្រូ មិនមែន អេម ទេ ។
    /// លេខរៀងទី 14 ខុសថ្ងៃខែកំណើត។ លោកគ្រូគឺ 27,10,2008 មិនមែន 21,10,2008ទេ
    /// អធ្យាស្រ័យលោកគ្រូ លេខរៀងទី70 ខុសឈ្មោះ ជឿន សីលា -> ជើន សីលា
    /// </code>
    /// Such a message names no NPIC-ID: the student is the one of the loaded list whose name it gives, or whose name the
    /// sender has in Telegram, when only one student has it (<see cref="Match"/>); else the staff type the NPIC-ID on the
    /// Student Corrections page. The new values are read only when the message makes them clear (<see cref="Resolve"/>);
    /// the row number and the change asked are kept in the note either way, and the message is shown with the request.
    /// </summary>
    public static class StudentCorrectionTextReader
    {
        /// <summary>Longer messages are announcements (the list to check, how to answer), not a student's correction.</summary>
        private const int MaxLength = 400;

        private enum Field { None, NameKh, NameEn, Gender, Dob }

        /// <summary>What a free-text message asks: the row of the list, the field, the right value and the wrong one.</summary>
        private sealed class Asked
        {
            public string Row;
            public Field Field;
            public string Right, Wrong;
        }

        private static readonly string[] WrongWords = { "ខុស", "មិនមែន", "អត់ត្រឹមត្រូវ", "មិនត្រឹមត្រូវ", "->", "→", "=>", "ប្តូរពី", "ប្ដូរពី" };
        private static readonly string[] SubjectWords = { "លេខរៀង", "លេខរាង", "លេងរៀង", "លេខរៀន", "ឈ្មោះ", "ត្រកូល", "ភេទ", "កំណើត", "ឡាតាំង", "ថ្ងៃខែ" };

        private static readonly Regex Row = new Regex("(?:លេខ|លេង)\\s*(?:រៀង|រាង|រៀន)\\s*(?:ទី)?\\s*(\\d+)", RegexOptions.Compiled);
        private static readonly Regex Arrow = new Regex("\\s*(?:->|→|=>)\\s*", RegexOptions.Compiled);
        private static readonly Regex FromTo = new Regex("(?:ប្តូរ|ប្ដូរ)\\s*ពី(.+?)ទៅ(.+)$", RegexOptions.Compiled);
        private static readonly Regex NumericDate = new Regex("(\\d{1,2})\\s*[,./\\-\\s]\\s*(\\d{1,2})\\s*[,./\\-\\s]\\s*(\\d{4})", RegexOptions.Compiled);
        private static readonly Regex Year = new Regex("(?<!\\d)((?:19|20)\\d{2})(?!\\d)", RegexOptions.Compiled);
        private static readonly Regex LatinName = new Regex("[A-Z][A-Z'\\-]+(?:\\s+[A-Z][A-Z'\\-]+)+", RegexOptions.Compiled);
        // "…ទេ" closing a sentence ("មិនមែន អេម ទេ"), not the start of a name ("ទេព").
        // "លេាកគ្រូ": លោក typed with េ + ា, as it often is.
        private static readonly Regex EndOfValue = new Regex("ទេ(?=\\s|$|លោក|លេាក|អ្នក|។|ណា|បាទ|ចាស)|លោកគ្រូ|លេាកគ្រូ|អ្នកគ្រូ|[។៕?!\\n]", RegexOptions.Compiled);

        /// <summary>Taken out of a value: politeness and punctuation around it (not ',': "27,10,2008").</summary>
        private static readonly string[] Fillers = { "លោកគ្រូ", "លេាកគ្រូ", "អ្នកគ្រូ", "បាទ", "ចាស", "🙏", "។", "៕", "៖", ":", "(", ")", "[", "]", "\"", "“", "”" };

        /// <summary>The value starts after the last of these in the text before "មិនមែន" ("ខុសឈ្មោះ ភេទ ផង មិនមែន…" → "ភេទ ផង").</summary>
        private static readonly string[] ValueStarts = { "គឺ", "ឈ្មោះ", "ត្រកូល", "ឡាតាំង", "ខ្មែរ", "កំណើត", "ខុស" };

        private static readonly string[] KhmerMonths =
            { "មករា", "កុម្ភៈ", "មីនា", "មេសា", "ឧសភា", "មិថុនា", "កក្កដា", "សីហា", "កញ្ញា", "តុលា", "វិច្ឆិកា", "ធ្នូ" };

        // ===================== Which messages =====================

        /// <summary>
        /// The correction <paramref name="m"/> asks for (its values read as far as they can be without the student), or null
        /// when it is not one. The student and their values now are filled by the caller (<see cref="Match"/>,
        /// <see cref="StudentCorrectionStore.FillCurrent"/>, <see cref="Resolve"/>).
        /// </summary>
        public static StudentCorrection FromMessage(TelegramMessage m)
        {
            if (m == null || string.IsNullOrWhiteSpace(m.Text)) return null;
            var c = new StudentCorrection
            {
                ChatId = m.GroupId, ChatTitle = m.GroupTitle ?? "", MessageId = m.MessageId, ThreadId = m.MessageThreadId,
                SenderId = m.SenderId, SenderName = ((m.SenderFirstName ?? "") + " " + (m.SenderLastName ?? "")).Trim(),
                SenderUsername = m.SenderUsername,
                ReceivedLocal = m.ReceivedDateLocal == DateTimeOffset.MinValue ? DateTime.MinValue : m.ReceivedDateLocal.LocalDateTime,
                Text = m.Text, Status = "", DoneNote = ""
            };

            // A /update form: as the bot reads it. Card requests in a "label: value" form without /update are not corrections.
            if (StudentCorrectionParser.IsUpdateCommand(StudentCorrectionParser.CommandOf(m.Text)))
                return StudentCorrectionParser.Parse(m.Text, c) && !string.IsNullOrWhiteSpace(c.StudentId) ? c : null;

            return ReadFreeText(c) ? c : null;
        }

        /// <summary>
        /// Reads <see cref="StudentCorrection.Text"/> of <paramref name="c"/> as a free-text correction: the note (row number,
        /// change asked) and the values that are clear without the student. False, and <paramref name="c"/> unchanged, when
        /// the text is not one. Used for an imported chat export and by the bot for a message in a group.
        /// </summary>
        public static bool ReadFreeText(StudentCorrection c)
        {
            if (c == null || !IsFreeText(c.Text)) return false;
            Asked a = Read(c.Text, null);
            var note = new List<string>();
            if (a.Row != null) note.Add("លេខរៀងទី " + a.Row);
            if (!string.IsNullOrEmpty(a.Wrong) && !string.IsNullOrEmpty(a.Right)) note.Add(a.Wrong + " → " + a.Right);
            else if (!string.IsNullOrEmpty(a.Right) && a.Field == Field.None) note.Add(a.Right);
            c.Note = note.Count > 0 ? string.Join(" · ", note) : null;
            Resolve(c, null);
            return true;
        }

        /// <summary>A short message saying something is wrong, about a row of the list or a field of the student.</summary>
        public static bool IsFreeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength) return false;
            if (StudentCorrectionParser.CommandOf(text) != null) return false;
            return WrongWords.Any(w => text.IndexOf(w, StringComparison.Ordinal) >= 0)
                && SubjectWords.Any(w => text.IndexOf(w, StringComparison.Ordinal) >= 0);
        }

        /// <summary>
        /// The corrections in <paramref name="messages"/>, oldest first. A message forwarded again later (the same text, e.g.
        /// by a teacher into the topic for wrong cards) is one request: the first one.
        /// </summary>
        public static List<StudentCorrection> FromMessages(IEnumerable<TelegramMessage> messages)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<StudentCorrection>();
            foreach (TelegramMessage m in messages.OrderBy(x => x.ReceivedDateLocal).ThenBy(x => x.MessageId))
            {
                StudentCorrection c = FromMessage(m);
                if (c != null && seen.Add(m.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + TelegramNameFinder.NameKey(m.Text))) list.Add(c);
            }
            return list;
        }

        // ===================== The student =====================

        /// <summary>
        /// The student a free-text correction is about: the one of <paramref name="students"/> with the (wrong) name the
        /// message gives, the name after "ខ្ញុំឈ្មោះ…", or the sender's name in Telegram (also with first and last name the
        /// other way round). Null unless exactly one student has it.
        /// </summary>
        public static Student Match(StudentCorrection c, IList<Student> students, IList<string> markers)
        {
            if (c == null || students == null || students.Count == 0) return null;
            Asked a = Read(c.Text, null);
            var names = new List<string>();
            if (a.Field == Field.NameKh || a.Field == Field.NameEn)
            {
                if (Words(a.Wrong) >= 2) names.Add(a.Wrong);
                if (Words(a.Right) >= 2) names.Add(a.Right);
            }
            string said = TelegramNameFinder.Find(c.Text ?? "", markers ?? TelegramNameFinder.DefaultMarkers);
            if (!string.IsNullOrEmpty(said)) names.Add(said);
            if (!string.IsNullOrEmpty(c.SenderName))
            {
                names.Add(c.SenderName);
                string[] w = c.SenderName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length == 2) names.Add(w[1] + " " + w[0]);
            }

            // The list has the name written wrong: also each name with the right part put back as it is written there
            // (sender "Kuch Sovannchhai", "(chhai) មិនមែន (chhan)" → "Kuch Sovannchhan"; "អោម ដាលីត មិនមែន អេម" → "អេម ដាលីត").
            if ((a.Field == Field.NameKh || a.Field == Field.NameEn) && Words(a.Wrong) == 1 && !string.IsNullOrEmpty(a.Right))
            {
                var wrongNames = new List<string>();
                foreach (string name in names)
                {
                    int at = name.IndexOf(a.Right, StringComparison.OrdinalIgnoreCase);
                    if (at >= 0) wrongNames.Add(name.Substring(0, at) + a.Wrong + name.Substring(at + a.Right.Length));
                }
                string[] right = a.Right.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; right.Length >= 2 && i < right.Length; i++)
                {
                    string[] copy = (string[])right.Clone();
                    copy[i] = a.Wrong;
                    wrongNames.Add(string.Join(" ", copy));
                }
                names.AddRange(wrongNames);
            }

            foreach (string name in names)
            {
                string key = LettersKey(name);
                if (key.Length < 4) continue;
                List<Student> found = students.Where(s => s != null && !string.IsNullOrWhiteSpace(s.StudentId)
                    && (LettersKey(s.NameKh) == key || LettersKey(s.NameEn) == key)).Take(2).ToList();
                if (found.Count == 1) return found[0];
            }
            return null;
        }

        /// <summary>Letters only (spaces, zero-width spaces, emoji, dots left out), upper case: "Dararoth🫧" → "DARAROTH".</summary>
        private static string LettersKey(string name)
        {
            var sb = new StringBuilder();
            foreach (char ch in name ?? "")
            {
                UnicodeCategory cat = char.GetUnicodeCategory(ch);
                if (char.IsLetter(ch) || cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.SpacingCombiningMark)
                    sb.Append(char.ToUpperInvariant(ch));
            }
            return sb.ToString();
        }

        // ===================== The values =====================

        /// <summary>
        /// Sets the new values of a free-text correction from its message and the student's values now (<paramref name="s"/>,
        /// or null when not known): a whole name or date as written, or the student's value with the part written wrong
        /// changed ("(chhai) មិនមែន (chhan)", "2008 មិនមែន 2006"), or the other gender for "ខុសភេទ". A value that is not
        /// clear is left empty, for the staff to type. A /update form is left as it is.
        /// </summary>
        public static void Resolve(StudentCorrection c, Student s)
        {
            if (c == null || !IsFreeText(c.Text)) return;
            c.NameKh = c.NameEn = c.Gender = c.DateOfBirth = null;
            c.DateOfBirthUnclear = false;
            Asked a = Read(c.Text, s);
            switch (a.Field)
            {
                case Field.NameKh:
                    c.NameKh = NameValue(a, s == null ? null : s.NameKh, false);
                    break;
                case Field.NameEn:
                    c.NameEn = NameValue(a, s == null ? null : s.NameEn, true);
                    break;
                case Field.Gender:
                    c.Gender = GenderValue(a.Right) ?? (s == null ? null : OtherGender(s.Gender));
                    break;
                case Field.Dob:
                    DateTime d;
                    if (TryDate(a.Right, out d) || TryNewYear(a, s == null ? null : s.DateOfBirth, out d))
                        c.DateOfBirth = d.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
                    break;
            }
        }

        private static string NameValue(Asked a, string now, bool latin)
        {
            string right = (a.Right ?? "").Trim();
            if (right.Length == 0) return null;
            if (latin != IsLatin(right)) return null;
            if (Words(right) >= 2) return latin ? right.ToUpperInvariant() : right;
            // One word: the part of the name written wrong. Change it in the name now, when the wrong part is in it.
            string wrong = (a.Wrong ?? "").Trim();
            if (string.IsNullOrEmpty(now) || wrong.Length == 0) return null;
            int at = now.IndexOf(wrong, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return null;
            string fixedName = now.Substring(0, at) + right + now.Substring(at + wrong.Length);
            return latin ? fixedName.ToUpperInvariant() : fixedName;
        }

        private static string GenderValue(string v)
        {
            if (string.IsNullOrEmpty(v)) return null;
            if (v.IndexOf("ប្រុស", StringComparison.Ordinal) >= 0) return "ប្រុស";
            if (v.IndexOf("ស្រី", StringComparison.Ordinal) >= 0) return "ស្រី";
            return null;
        }

        /// <summary>"ខុសភេទ" with no value: there are two, so the other one.</summary>
        private static string OtherGender(string now)
        {
            string g = (now ?? "").Trim().ToUpperInvariant();
            if (g == "M" || g == "MALE" || g == "ប្រុស") return "ស្រី";
            if (g == "F" || g == "FEMALE" || g == "ស្រី") return "ប្រុស";
            return null;
        }

        /// <summary>"2008 មិនមែន 2006": the date of birth now, with the year the student gave (when the year now is the wrong one).</summary>
        private static bool TryNewYear(Asked a, string now, out DateTime date)
        {
            date = DateTime.MinValue;
            Match right = Year.Match(a.Right ?? "");
            DateTime current;
            if (!right.Success || !StudentCorrectionParser.TryParseDob(now ?? "", out current)) return false;
            Match wrong = Year.Match(a.Wrong ?? "");
            if (wrong.Success && int.Parse(wrong.Value, CultureInfo.InvariantCulture) != current.Year) return false;
            int year = int.Parse(right.Value, CultureInfo.InvariantCulture);
            if (year == current.Year) return false;
            int day = Math.Min(current.Day, DateTime.DaysInMonth(year, current.Month));
            date = new DateTime(year, current.Month, day);
            return true;
        }

        /// <summary>A whole date in the text: 27,10,2008 · 27/10/2008 · 03 តុលា ២០០៨ · 3 Oct 2008 (day first).</summary>
        private static bool TryDate(string text, out DateTime date)
        {
            date = DateTime.MinValue;
            if (string.IsNullOrEmpty(text)) return false;
            Match n = NumericDate.Match(text);
            if (n.Success)
            {
                int d = int.Parse(n.Groups[1].Value, CultureInfo.InvariantCulture), m = int.Parse(n.Groups[2].Value, CultureInfo.InvariantCulture);
                int y = int.Parse(n.Groups[3].Value, CultureInfo.InvariantCulture);
                if (m >= 1 && m <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) && y >= 1940 && y <= DateTime.Today.Year)
                {
                    date = new DateTime(y, m, d);
                    return true;
                }
                return false;
            }
            Match named = Regex.Match(text, "(\\d{1,2})\\s*(" + string.Join("|", KhmerMonths) +
                "|[A-Za-z]{3,9})\\s*(\\d{4})");
            return named.Success && StudentCorrectionParser.TryParseDob(named.Value, out date);
        }

        // ===================== Reading the message =====================

        /// <summary>The row, the field and the values of a free-text correction.</summary>
        private static Asked Read(string text, Student s)
        {
            var a = new Asked();
            string t = Clean(text);
            Match row = Row.Match(t);
            if (row.Success) a.Row = row.Groups[1].Value;
            string squashed = t.Replace(" ", "");

            // The values: "wrong -> right", "ប្តូរពី wrong ទៅ right", "right មិនមែន wrong".
            Match arrow = Arrow.Match(t);
            Match fromTo = FromTo.Match(t);
            int not = t.IndexOf("មិនមែន", StringComparison.Ordinal);
            if (arrow.Success)
            {
                a.Wrong = Before(t.Substring(0, arrow.Index), row);
                a.Right = After(t.Substring(arrow.Index + arrow.Length));
            }
            else if (fromTo.Success)
            {
                a.Wrong = After(fromTo.Groups[1].Value);
                a.Right = After(fromTo.Groups[2].Value);
            }
            else if (not > 0)
            {
                a.Right = Before(t.Substring(0, not), row);
                a.Wrong = After(t.Substring(not + "មិនមែន".Length));
            }

            // The field.
            if (squashed.Contains("កំណើត") || squashed.Contains("កើតថ្ងៃ"))
            {
                a.Field = Field.Dob;
                if (string.IsNullOrEmpty(a.Right) || !(NumericDate.IsMatch(a.Right) || Year.IsMatch(a.Right))) a.Right = t;   // "ខ្ញុំកើតថ្ងៃ 03 តុលា ២០០៨"
            }
            else if (Regex.IsMatch(squashed, "ខុស(?:កន្លែង)?ភេទ") || (squashed.Contains("ភេទ") && GenderValue(squashed) != null && !squashed.Contains("ឈ្មោះ")))
            {
                a.Field = Field.Gender;
                if (GenderValue(a.Right) == null) a.Right = GenderValue(squashed);
            }
            else if (squashed.Contains("ឡាតាំង") || squashed.Contains("អង់គ្លេស") || (!string.IsNullOrEmpty(a.Right) && IsLatin(a.Right)))
            {
                a.Field = Field.NameEn;
                if (string.IsNullOrEmpty(a.Right) || !IsLatin(a.Right))
                {
                    Match latin = LatinName.Match(t);   // "… អត់ត្រឹមត្រូវទេ។ DOK CHANOUKDOM សរសេរបែបនេះ"
                    a.Right = latin.Success ? latin.Value : null;
                }
            }
            else if (squashed.Contains("ឈ្មោះ") || squashed.Contains("ត្រកូល") || squashed.Contains("នាម"))
            {
                a.Field = string.IsNullOrEmpty(a.Right) ? Field.None : Field.NameKh;
            }
            if (a.Field == Field.None && !fromTo.Success && !string.IsNullOrEmpty(a.Right) && Words(a.Right) > 4) a.Right = null;
            return a;
        }

        /// <summary>Digits as 0-9, zero-width spaces out, one line, single spaces.</summary>
        private static string Clean(string text)
        {
            var sb = new StringBuilder();
            foreach (char ch in text ?? "")
            {
                if (ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\uFEFF') continue;
                if (ch >= '០' && ch <= '៩') sb.Append((char)('0' + (ch - '០')));
                else if (ch == '\r' || ch == '\n' || ch == '\t') sb.Append(' ');
                else sb.Append(ch);
            }
            return Regex.Replace(sb.ToString(), "\\s+", " ").Trim();
        }

        /// <summary>The value at the end of <paramref name="text"/>: after the row number and the last field word, fillers out.</summary>
        private static string Before(string text, Match row)
        {
            string t = text;
            if (row.Success && row.Index + row.Length <= t.Length) t = t.Substring(row.Index + row.Length);
            t = StripFillers(t);
            int start = 0;
            foreach (string w in ValueStarts)
            {
                int at = t.LastIndexOf(w, StringComparison.Ordinal);
                if (at >= 0) start = Math.Max(start, at + w.Length);
            }
            t = StripFillers(t.Substring(start));
            return Words(t) <= 4 ? t : null;
        }

        /// <summary>The value at the start of <paramref name="text"/>: up to "ទេ", "លោកគ្រូ" or the end of the sentence.</summary>
        private static string After(string text)
        {
            string t = StripFillers(text);
            Match end = EndOfValue.Match(t);
            if (end.Success) t = t.Substring(0, end.Index);
            t = StripFillers(t);
            return t.Length > 0 && Words(t) <= 4 ? t : null;
        }

        private static string StripFillers(string text)
        {
            string t = text ?? "";
            foreach (string f in Fillers) t = t.Replace(f, " ");
            return Regex.Replace(t, "\\s+", " ").Trim().Trim(',', ' ');
        }

        private static int Words(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? 0 : text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
        }

        private static bool IsLatin(string text)
        {
            bool any = false;
            foreach (char ch in text ?? "")
            {
                if (ch >= '\u1780' && ch <= '\u17FF') return false;
                if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) any = true;
            }
            return any;
        }
    }
}
