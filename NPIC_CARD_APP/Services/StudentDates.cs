using System;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The card's start and end dates as dates, for the Student list with RFID export and the SQL filters (StartDate / EndDate).
    /// When end_date is empty or not a date, the end date is worked out from start_date and the degree:
    /// បរិញ្ញាបត្របច្ចេកទេស (bachelor) = start + 4 years, សញ្ញាបត្រជាន់ខ្ពស់បច្ចេកទេស (higher diploma) = start + 2 years.
    /// An end_date already in the list is kept. The list files and the card itself are not changed.
    /// </summary>
    public static class StudentDates
    {
        /// <summary>Text the degree contains for a 4-year bachelor course (បរិញ្ញាបត្របច្ចេកទេស, បរិញ្ញាបត្របច្ចេកវិទ្យា…).</summary>
        public const string BachelorMark = "បរិញ្ញាបត្រ";
        /// <summary>Text the degree contains for a 2-year higher diploma course (សញ្ញាបត្រជាន់ខ្ពស់បច្ចេកទេស, ជាន់ខ្ពស់បច្ចេកទេស…).</summary>
        public const string HigherDiplomaMark = "ជាន់ខ្ពស់";

        public const int BachelorYears = 4, HigherDiplomaYears = 2;

        /// <summary>start_date as a date; null when it is empty or not a date.</summary>
        public static DateTime? Start(Student s)
        {
            DateTime date;
            return s != null && KhmerText.TryParseDate(s.StartDate, out date) ? date.Date : (DateTime?)null;
        }

        /// <summary>
        /// end_date as a date; when it is empty or not a date, start_date + 4 years (bachelor) or + 2 years (higher
        /// diploma); null when neither gives a date.
        /// </summary>
        public static DateTime? End(Student s)
        {
            if (s == null) return null;
            DateTime date;
            if (KhmerText.TryParseDate(s.ValidUntil, out date)) return date.Date;
            DateTime? start = Start(s);
            int years = CourseYears(s.Level);
            return start.HasValue && years > 0 ? start.Value.AddYears(years) : (DateTime?)null;
        }

        /// <summary>4 for a bachelor degree, 2 for a higher diploma, 0 for any other degree (no end date is worked out).</summary>
        public static int CourseYears(string degree)
        {
            string d = Squash(degree);
            if (d.Length == 0) return 0;
            if (d.Contains(BachelorMark)) return BachelorYears;
            if (d.Contains(HigherDiplomaMark)) return HigherDiplomaYears;
            return 0;
        }

        /// <summary>The degree without spaces and zero-width spaces, which Khmer text often has between words.</summary>
        private static string Squash(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var chars = new System.Text.StringBuilder(text.Length);
            foreach (char c in text)
                if (!char.IsWhiteSpace(c) && c != '​' && c != '‌' && c != '‍' && c != '﻿') chars.Append(c);
            return chars.ToString();
        }
    }
}
