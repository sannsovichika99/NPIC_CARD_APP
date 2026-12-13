using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>One student list saved by Student Dashboard → Export Students….</summary>
    public class StudentExportRecord
    {
        public DateTime ExportedAt { get; set; }
        /// <summary>Full path of the workbook written.</summary>
        public string FilePath { get; set; }
        public int Students { get; set; }
        /// <summary>Students of the file with an RFID card number.</summary>
        public int WithRfid { get; set; }
        /// <summary>Where the export was made: "Student List", "Dashboard · Loaded list", "Dashboard · All Excel files".</summary>
        public string Source { get; set; }
        /// <summary>Faculty filter; "" = all faculties.</summary>
        public string Faculty { get; set; }
        /// <summary>Generation filter; "" = all generations.</summary>
        public string Generation { get; set; }
        /// <summary>Tag filter of the Student List; "" = all tags.</summary>
        public string Tag { get; set; }
        /// <summary>Search text of the Student List; "" = none.</summary>
        public string Search { get; set; }
        /// <summary>SQL filter of the export (RFID IS NOT NULL…); "" = every student shown.</summary>
        public string Filter { get; set; }
        public string User { get; set; }
        public string Computer { get; set; }
    }

    /// <summary>
    /// Log of every student list exported (Export → Student list of the Student List and the Student Dashboard), one line
    /// per export, kept in
    /// student-export-history.csv in the data folder of the workspace in use (UTF-8 with BOM, so Excel opens it directly).
    /// </summary>
    public static class StudentExportHistory
    {
        public const string FileName = "student-export-history.csv";
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        private static readonly string[] Columns =
        {
            "ExportedAt", "FileName", "FilePath", "Students", "WithRfid", "Source", "Faculty", "Generation", "Tag", "Search", "Filter", "User", "Computer"
        };

        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        public static string FilePath
        {
            get { return Path.Combine(DataWorkspace.DataFolder, FileName); }
        }

        /// <summary>Appends one export to the log (creates the file with a header the first time).</summary>
        public static void Add(StudentExportRecord record)
        {
            if (record == null) return;
            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var sb = new StringBuilder();
            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                sb.Append(string.Join(",", Columns)).Append("\r\n");
            sb.Append(ToLine(record)).Append("\r\n");
            // StreamWriter only writes the BOM when the file is empty.
            using (var writer = new StreamWriter(path, true, Utf8Bom))
                writer.Write(sb.ToString());
        }

        private static string ToLine(StudentExportRecord r)
        {
            string[] cells =
            {
                r.ExportedAt.ToString(DateFormat, CultureInfo.InvariantCulture),
                Path.GetFileName(r.FilePath ?? ""), r.FilePath,
                r.Students.ToString(CultureInfo.InvariantCulture), r.WithRfid.ToString(CultureInfo.InvariantCulture),
                r.Source, r.Faculty, r.Generation, r.Tag, r.Search, r.Filter, r.User, r.Computer
            };
            return string.Join(",", cells.Select(Escape));
        }

        /// <summary>CSV-quotes a value; line breaks become spaces; a leading = + - @ cannot become a formula in Excel.</summary>
        private static string Escape(string value)
        {
            value = (value ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
            if (value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0) value = "'" + value;
            if (value.IndexOfAny(new[] { ',', '"' }) < 0 && value.Trim() == value) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
