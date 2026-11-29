using System;
using System.Collections.Generic;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Column names of a student list (row 1 of a CSV / Excel sheet / Google Sheet, API field names, SQL column names).
    /// <para>Header: NPIC-ID,name_kh,name_en,gender,dob,faculty,degree,gen_no,start_date,end_date,fee_status</para>
    /// fee_status is never printed on the card: it only feeds the Student Gallery's "Show" filter (see <see cref="NPIC_CARD_APP.Services.FeeStatus"/>).
    /// The ID column is NPIC-ID; it was student_id, and StudentId before that. Older lists that use the previous names
    /// (student_id, StudentId, NameKh, NameEn, Gender, DateOfBirth, Faculty, Level, Generation, ValidUntil) are still read:
    /// <see cref="Canonical"/> turns them into the new names. Case, '_', '-' and spaces are ignored when matching, so
    /// "NPIC_ID", "npicId", "student_id" and "Student ID" all mean NPIC-ID.
    /// </summary>
    public static class StudentColumns
    {
        public const string StudentId = "NPIC-ID";
        public const string NameKh = "name_kh";
        public const string NameEn = "name_en";
        public const string Gender = "gender";
        public const string DateOfBirth = "dob";
        public const string Faculty = "faculty";
        public const string Degree = "degree";
        public const string Generation = "gen_no";
        public const string StartDate = "start_date";
        public const string EndDate = "end_date";
        public const string FeeStatus = "fee_status";

        /// <summary>The columns of a student list, in file order.</summary>
        public static readonly string[] All =
            { StudentId, NameKh, NameEn, Gender, DateOfBirth, Faculty, Degree, Generation, StartDate, EndDate, FeeStatus };

        /// <summary>Columns of <see cref="All"/> that never show on the card: a list without them lacks nothing on the card.</summary>
        public static readonly string[] ListOnly = { FeeStatus };

        /// <summary>Columns that hold a date (dd-MMM-yyyy once loaded; dd/MM/yyyy and ISO are read too).</summary>
        public static readonly string[] Dates = { DateOfBirth, StartDate, EndDate };

        /// <summary>Header row of a new, empty student CSV.</summary>
        public static readonly string Header = string.Join(",", All);

        /// <summary>
        /// "NPIC-ID, name_kh, …, end_date" for help texts and the SQL example query: the card's columns only, so the example
        /// still runs on a table without the optional fee_status.
        /// </summary>
        public static readonly string List = string.Join(", ", Array.FindAll(All, c => Array.IndexOf(ListOnly, c) < 0));

        /// <summary><see cref="List"/> as SQL column names: "[NPIC-ID], name_kh, …" (a name with '-' needs brackets in SQL).</summary>
        public static readonly string SqlList = string.Join(", ",
            Array.ConvertAll(Array.FindAll(All, c => Array.IndexOf(ListOnly, c) < 0), c => c.IndexOf('-') >= 0 ? "[" + c + "]" : c));

        /// <summary>Squashed name (see <see cref="Squash"/>) → column name, including the old names.</summary>
        private static readonly Dictionary<string, string> ByKey = BuildMap();

        private static Dictionary<string, string> BuildMap()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string column in All) map[Squash(column)] = column;

            // Previous column names (lists made before the rename keep working).
            map[Squash("student_id")] = StudentId;   // the ID column before NPIC-ID ("StudentId", "Student ID" squash the same)
            map[Squash("StudentId")] = StudentId;
            map[Squash("NameKh")] = NameKh;
            map[Squash("NameEn")] = NameEn;
            map[Squash("DateOfBirth")] = DateOfBirth;
            map[Squash("Level")] = Degree;
            map[Squash("Generation")] = Generation;
            map[Squash("ValidUntil")] = EndDate;

            // Name headers written out in full, as in NPIC's enrolment workbook: "Name(Khmer)", "Name(English)".
            map[Squash("Name(Khmer)")] = NameKh;
            map[Squash("Khmer Name")] = NameKh;
            map[Squash("Name(English)")] = NameEn;
            map[Squash("English Name")] = NameEn;

            // Other names a school system may give the fee column ("FeePaid": true / false from an API).
            map[Squash("FeePaid")] = FeeStatus;
            map[Squash("PaymentStatus")] = FeeStatus;
            return map;
        }

        /// <summary>The student column a header stands for ("StudentId" → "NPIC-ID"), or null when it is not one.</summary>
        public static string Find(string header)
        {
            string column;
            return ByKey.TryGetValue(Squash(header), out column) ? column : null;
        }

        /// <summary>The student column a header stands for, or the header itself (trimmed) when it is not one.</summary>
        public static string Canonical(string header)
        {
            return Find(header) ?? (header ?? "").Trim().TrimStart('﻿');
        }

        /// <summary>True when the header is one of the student columns (old or new name).</summary>
        public static bool IsStandard(string header)
        {
            return Find(header) != null;
        }

        /// <summary>Lower-case letters and digits only: "Student_ID" → "studentid".</summary>
        public static string Squash(string key)
        {
            var sb = new StringBuilder(key == null ? 0 : key.Length);
            foreach (char ch in key ?? "")
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            return sb.ToString();
        }
    }
}
