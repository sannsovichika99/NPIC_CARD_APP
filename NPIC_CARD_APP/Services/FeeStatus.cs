using System;
using System.Collections.Generic;
using System.Text;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The fee_status column (<see cref="StudentColumns.FeeStatus"/>), read for the Student Gallery's "Show" filter only:
    /// it never changes what is printed or whether a card can be printed.
    /// Paid = one of the words below (English or Khmer, any case; true / 1 from an API or SQL bit column).
    /// Anything else — Unpaid, Partly paid, a blank cell — is not paid.
    /// </summary>
    public static class FeeStatus
    {
        private static readonly HashSet<string> PaidWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "paid", "fully paid", "paid in full", "yes", "y", "true", "1", "✔", "✓",
            "បានបង់", "បង់រួច", "បង់ហើយ", "បានបង់រួច", "បង់រួចហើយ"
        };

        /// <summary>True when the student list has a fee_status column (some students may still have it blank).</summary>
        public static bool ListHasColumn(IEnumerable<Student> students)
        {
            foreach (Student s in students)
                if (s.Columns.ContainsKey(StudentColumns.FeeStatus)) return true;
            return false;
        }

        /// <summary>The student's fee_status cell as typed (trimmed), "" when blank or missing.</summary>
        public static string Value(Student s)
        {
            return s == null ? "" : s.Column(StudentColumns.FeeStatus).Trim();
        }

        public static bool IsPaid(Student s) { return IsPaid(Value(s)); }

        public static bool IsPaid(string value)
        {
            return PaidWords.Contains(Normalize(value));
        }

        /// <summary>Trimmed, single spaces, without the invisible marks Khmer text often holds (zero-width space…).</summary>
        private static string Normalize(string value)
        {
            var sb = new StringBuilder((value ?? "").Length);
            bool space = false;
            foreach (char ch in (value ?? "").Trim())
            {
                if (ch == '​' || ch == '‌' || ch == '‍' || ch == '﻿') continue;
                if (char.IsWhiteSpace(ch)) { space = true; continue; }
                if (space && sb.Length > 0) sb.Append(' ');
                space = false;
                sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}
