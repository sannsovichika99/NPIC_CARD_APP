using System;
using System.Collections.Generic;
using System.Linq;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Finds the student a person means with one line of text: the NPIC-ID, a phone number or the whole name (Khmer or
    /// Latin). Used by /check of the Telegram bot, so only a whole value matches: a part of a name or number finds nobody,
    /// or anyone could go through the student list with it.
    /// </summary>
    internal static class StudentLookup
    {
        /// <summary>
        /// The students with this NPIC-ID; when none, with this phone; when none, with this name. A student that is in the
        /// list more than once (Load All Students) comes once.
        /// </summary>
        public static List<Student> Find(IEnumerable<Student> students, string query)
        {
            string q = AsciiDigits(query ?? "").Trim();
            string key = TextNormalizer.Key(q);
            if (key.Length == 0) return new List<Student>();
            List<Student> all = students.Where(s => s != null).ToList();

            List<Student> found = all.Where(s => TextNormalizer.Key(AsciiDigits(s.StudentId)) == key).ToList();
            if (found.Count == 0)
            {
                string phone = PhoneKey(q);
                if (phone != null)
                    found = all.Where(s => StudentGroupsForm.PhoneOf(s).Split('/').Any(p => PhoneKey(p) == phone)).ToList();
            }
            if (found.Count == 0 && key.Any(char.IsLetter))
                found = all.Where(s => TextNormalizer.Key(s.NameKh) == key || TextNormalizer.Key(s.NameEn) == key).ToList();

            return found.GroupBy(s => TextNormalizer.Key(s.StudentId)).Select(g => g.First()).ToList();
        }

        /// <summary>The digits of a Cambodian phone number in local form ("+855 12 345 678" → "012345678"), or null when it is not one.</summary>
        private static string PhoneKey(string text)
        {
            string digits = StudentGroupsForm.FormatPhone(AsciiDigits(text)).Replace(" ", "");
            return (digits.Length == 9 || digits.Length == 10) && digits[0] == '0' && digits.All(char.IsDigit) ? digits : null;
        }

        /// <summary>Khmer digits (០-៩), as typed on a Khmer keyboard, to 0-9.</summary>
        private static string AsciiDigits(string text)
        {
            return new string((text ?? "").Select(c => c >= '\u17E0' && c <= '\u17E9' ? (char)('0' + (c - '\u17E0')) : c).ToArray());
        }
    }
}
