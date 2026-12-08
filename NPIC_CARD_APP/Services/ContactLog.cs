using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Whether a student was contacted, when, by whom, and a short note (Student Groups by File page).</summary>
    public sealed class ContactRecord
    {
        public string StudentId { get; set; }
        public bool Contacted { get; set; }
        public DateTime? ContactedAt { get; set; }
        public string Note { get; set; }
        public string User { get; set; }
        /// <summary>Ticked by hand when the student's photo is ready (e.g. sent, checked, good to print).</summary>
        public bool PhotoReady { get; set; }
        public DateTime? PhotoReadyAt { get; set; }
        /// <summary>Ticked by hand when everything for the student is done (e.g. card printed and handed over).</summary>
        public bool Complete { get; set; }
        public DateTime? CompleteAt { get; set; }
        /// <summary>
        /// What the student received when ticked Complete, chosen in the popup (Card Stock item codes, see
        /// <see cref="CardStock.ReceivedItems"/>). Null for records made before the popup: the card, a lanyard and a holder.
        /// </summary>
        public string Received { get; set; }

        /// <summary>True when there is nothing left to keep: not contacted, photo not ready, not complete and no note.</summary>
        public bool IsEmpty { get { return !Contacted && !PhotoReady && !Complete && string.IsNullOrWhiteSpace(Note); } }
    }

    /// <summary>
    /// The Contacted, Photo ready and Complete checks and the note of each student, by NPIC-ID, kept in student-contacts.csv in the data
    /// folder of the workspace in use (UTF-8 with BOM, so Excel shows Khmer notes correctly). Backed up with the rest of the data folder.
    /// </summary>
    public static class ContactLog
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private static readonly string[] Columns =
            { "NPIC-ID", "Contacted", "ContactedAt", "Note", "User", "PhotoReady", "PhotoReadyAt", "Complete", "CompleteAt", "Received" };
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        public static string FilePath
        {
            get { return Path.Combine(DataWorkspace.DataFolder, "student-contacts.csv"); }
        }

        /// <summary>Every saved record by NPIC-ID (case-insensitive). Empty when the file is not there yet.</summary>
        public static Dictionary<string, ContactRecord> Load()
        {
            var map = new Dictionary<string, ContactRecord>(StringComparer.OrdinalIgnoreCase);
            string path = FilePath;
            if (!File.Exists(path)) return map;

            string text;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                text = reader.ReadToEnd();

            bool header = true;
            foreach (string line in text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (header) { header = false; continue; }
                List<string> v = CsvStudentLoader.ParseLine(line);
                string id = Get(v, 0).Trim();
                if (id.Length == 0) continue;
                var r = new ContactRecord
                {
                    StudentId = id,
                    Contacted = IsYes(Get(v, 1)),
                    ContactedAt = ParseDate(Get(v, 2)),
                    Note = Get(v, 3),
                    User = Get(v, 4),
                    PhotoReady = IsYes(Get(v, 5)),   // older files have no PhotoReady columns: not ready
                    PhotoReadyAt = ParseDate(Get(v, 6)),
                    Complete = IsYes(Get(v, 7)),     // older files have no Complete columns: not complete
                    CompleteAt = ParseDate(Get(v, 8)),
                    Received = NullIfBlank(Get(v, 9))   // older files have no Received column: everything
                };
                if (!r.IsEmpty) map[id] = r;
            }
            return map;
        }

        /// <summary>Writes every record (empty ones are left out) to a temp file, then replaces the file with it.</summary>
        public static void Save(IEnumerable<ContactRecord> records)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(",", Columns)).Append("\r\n");
            foreach (ContactRecord r in records.Where(r => r != null && !r.IsEmpty && !string.IsNullOrWhiteSpace(r.StudentId))
                                               .OrderBy(r => r.StudentId, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(Escape(r.StudentId.Trim())).Append(',')
                  .Append(r.Contacted ? "yes" : "no").Append(',')
                  .Append(r.ContactedAt.HasValue ? r.ContactedAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "").Append(',')
                  .Append(Escape(OneLine(r.Note))).Append(',')
                  .Append(Escape(r.User ?? "")).Append(',')
                  .Append(r.PhotoReady ? "yes" : "no").Append(',')
                  .Append(r.PhotoReadyAt.HasValue ? r.PhotoReadyAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "").Append(',')
                  .Append(r.Complete ? "yes" : "no").Append(',')
                  .Append(r.CompleteAt.HasValue ? r.CompleteAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "").Append(',')
                  .Append(Escape(r.Complete ? r.Received ?? "" : "")).Append("\r\n");
            }

            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, sb.ToString(), Utf8Bom);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);

            EventHandler saved = Saved;
            if (saved != null) saved(null, EventArgs.Empty);
        }

        /// <summary>
        /// Raised after <see cref="Save"/> wrote the file (a check or note changed in Student Groups by File), on the thread
        /// that saved. The Student Dashboard listens to update its follow-up counts.
        /// </summary>
        public static event EventHandler Saved;

        private static DateTime? ParseDate(string value)
        {
            DateTime at;
            return DateTime.TryParseExact((value ?? "").Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at)
                ? at : (DateTime?)null;
        }

        private static bool IsYes(string value)
        {
            string v = (value ?? "").Trim().ToLowerInvariant();
            return v == "yes" || v == "y" || v == "true" || v == "1" || v == "x" || v == "✔";
        }

        private static string Get(List<string> values, int i) { return i < values.Count ? values[i] ?? "" : ""; }

        private static string NullIfBlank(string value) { return string.IsNullOrWhiteSpace(value) ? null : value.Trim(); }

        /// <summary>A note is kept on one line of the file.</summary>
        private static string OneLine(string value)
        {
            return string.Join(" ", (value ?? "").Split(new[] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static string Escape(string value)
        {
            value = value ?? "";
            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
