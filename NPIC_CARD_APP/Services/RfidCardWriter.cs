using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP.Services
{
    /// <summary>What happened when an RFID UID was saved for a student.</summary>
    public enum RfidSaveStatus
    {
        /// <summary>First card for this student.</summary>
        Inserted,
        /// <summary>The student's previous card UID was replaced.</summary>
        Updated,
        /// <summary>The same UID was already saved for this student (only the upload time changed).</summary>
        Unchanged,
        /// <summary>The student already has another UID; nothing saved. Call again with replace = true.</summary>
        NeedsReplace,
        /// <summary>The UID belongs to another student; nothing saved.</summary>
        InUse,
        /// <summary>
        /// The card was reported lost (card history, reason Lost) and must not be used again; nothing saved.
        /// Only call again with allowLost = true when an administrator confirms the card was marked lost by mistake.
        /// </summary>
        Lost
    }

    public class RfidSaveResult
    {
        public RfidSaveStatus Status { get; set; }
        /// <summary>The student's UID before this save (NeedsReplace / Updated).</summary>
        public string PreviousUid { get; set; }
        /// <summary>The student who already owns the UID (InUse), or who lost the card (Lost).</summary>
        public string OtherStudentId { get; set; }
        /// <summary>Lost: the English name of the student who lost the card, and when it was reported ("" when unknown).</summary>
        public string LostByName { get; set; }
        public string LostAt { get; set; }
    }

    /// <summary>
    /// Why a student's saved card is replaced by another one, or deleted. Written, with the old (and new) card number, to the
    /// card history file (see <see cref="RfidCardWriter.HistoryPath"/>).
    /// </summary>
    public sealed class RfidReplacement
    {
        public const string Lost = "Lost", Damaged = "Damaged", Reprint = "Reprint", Correction = "Correction", Other = "Other";
        /// <summary>Delete only: the student left or graduated, so the card is no longer needed.</summary>
        public const string Left = "Left";

        /// <summary>The reasons, in the order the Replace RFID Card dialog lists them. Saved in English, whatever the app's language.</summary>
        public static readonly string[] Reasons = { Lost, Damaged, Reprint, Correction, Other };

        /// <summary>The reasons the Delete RFID Card dialog lists, in that order.</summary>
        public static readonly string[] DeleteReasons = { Lost, Damaged, Left, Correction, Other };

        /// <summary>
        /// Not a choice in the dialog: the history row written when an administrator saves a card that was reported lost
        /// (it was marked lost by mistake). From then on the card is no longer blocked.
        /// </summary>
        public const string Unblocked = "Unblocked";

        /// <summary>One of <see cref="Reasons"/>.</summary>
        public string Reason { get; set; }
        /// <summary>Free text, e.g. a receipt number. "" when none.</summary>
        public string Note { get; set; }
    }

    /// <summary>One row of the card history file (<see cref="RfidCardWriter.LoadHistory"/>).</summary>
    public sealed class RfidHistoryRecord
    {
        public DateTime? ChangedAt { get; set; }
        /// <summary>ChangedAt as written in the file, for a value that is not a date.</summary>
        public string ChangedAtText { get; set; }
        public string StudentId { get; set; }
        public string NameKh { get; set; }
        public string NameEn { get; set; }
        /// <summary>The card that left the student ("" for an Unblocked row).</summary>
        public string OldUid { get; set; }
        /// <summary>The card that took its place ("" when the card was deleted).</summary>
        public string NewUid { get; set; }
        /// <summary>A reason of <see cref="RfidReplacement"/> (Lost, Damaged…, Unblocked), as saved; "" when none was given.</summary>
        public string Reason { get; set; }
        public string Note { get; set; }
        public string ChangedBy { get; set; }
        public string Computer { get; set; }
        /// <summary>This row reported <see cref="OldUid"/> lost, and the card is still blocked.</summary>
        public bool Blocked { get; set; }
    }

    /// <summary>A card that is blocked because it was reported lost (<see cref="RfidCardWriter.LoadLostCards"/>).</summary>
    public sealed class LostCardRecord
    {
        public string RfidUid { get; set; }
        /// <summary>The student who lost it, with their names as they were when it was reported.</summary>
        public string StudentId { get; set; }
        public string NameKh { get; set; }
        public string NameEn { get; set; }
        /// <summary>When it was reported lost, as written in the history (yyyy-MM-dd HH:mm:ss).</summary>
        public string LostAt { get; set; }
        /// <summary>The card the student got in its place.</summary>
        public string ReplacedBy { get; set; }
        public string Note { get; set; }
        /// <summary>Windows user who recorded it.</summary>
        public string ReportedBy { get; set; }
    }

    /// <summary>One saved card: a row of the RFID CSV file.</summary>
    public class RfidRecord
    {
        public string StudentId { get; set; }
        public string RfidUid { get; set; }
        public string NameKh { get; set; }
        public string NameEn { get; set; }
        /// <summary>gen_no column of the file (also read as Generation / Gen); "" when empty or missing.</summary>
        public string Generation { get; set; }
        public DateTime? PrintedAt { get; set; }
        /// <summary>When the card number was saved (tapped on the reader).</summary>
        public DateTime? UploadedAt { get; set; }
        public string UploadedBy { get; set; }
        public string Computer { get; set; }
    }

    /// <summary>
    /// Saves the RFID chip UID of a printed card to a CSV file, one row per student:
    /// <c>StudentId, RfidUid, NameKh, NameEn, PrintedAt, UploadedAt, UploadedBy, Computer, gen_no</c>.
    /// gen_no is filled from the student when a card is saved and can be typed / corrected in Excel
    /// (a column named Generation or Gen is read the same way).
    /// The file is <see cref="AppSettings.RfidCsvPath"/>, or %AppData%\NPIC_CARD_APP\rfid-cards.csv when that is empty.
    /// It is UTF-8 with BOM (Excel shows the Khmer names) and is locked while a card is saved, so several PCs can share
    /// one file in a network folder. Columns added by hand in Excel are kept.
    /// <para>
    /// When a student's card is replaced by another one (lost, damaged, reprinted…) or deleted (NewUid empty), a row is
    /// added to the card history file beside it (<see cref="HistoryPath"/>): <c>ChangedAt, StudentId, NameKh, NameEn, OldUid, NewUid, Reason, Note,
    /// ChangedBy, Computer</c>. Rows are only ever added, so the numbers of old cards are never lost.
    /// </para>
    /// <para>
    /// A card replaced with the reason Lost is blocked: it cannot be saved again for any student (status Lost), so a found
    /// or stolen card cannot be given to someone else. An administrator can still save it (allowLost), which adds an
    /// Unblocked row to the history; the card is blocked again only if it is reported lost again.
    /// </para>
    /// </summary>
    public static class RfidCardWriter
    {
        public const string DefaultFileName = "rfid-cards.csv";
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private const int LockRetries = 15;          // × 200 ms: wait up to 3 s for another PC to finish its save
        private const int SharingViolation = 32, LockViolation = 33;

        private static readonly string[] Columns =
            { "StudentId", "RfidUid", "NameKh", "NameEn", "PrintedAt", "UploadedAt", "UploadedBy", "Computer" };

        private const string HistorySuffix = "-history";
        private static readonly string[] HistoryColumns =
            { "ChangedAt", "StudentId", "NameKh", "NameEn", "OldUid", "NewUid", "Reason", "Note", "ChangedBy", "Computer" };

        /// <summary>The generation column: added as gen_no, but a Generation / Gen column made in Excel is used instead.</summary>
        private static readonly string[] GenColumns = { StudentColumns.Generation, "Generation", "Gen", "Gen.", "GenNo", "Gen_No" };

        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);
        private static readonly Regex UidPattern = new Regex(@"^[0-9A-Z:\-]{4,64}$");

        /// <summary>
        /// Text from the reader / textbox → stored form: spaces removed, upper case.
        /// Returns null when it does not look like a card UID (hex or decimal digits, ':' or '-', 4–64 characters).
        /// </summary>
        public static string NormalizeUid(string text)
        {
            string uid = Regex.Replace(text ?? "", @"\s+", "").ToUpperInvariant();
            return UidPattern.IsMatch(uid) ? uid : null;
        }

        /// <summary>rfid-cards.csv in the data folder of the workspace in use (%AppData%\NPIC_CARD_APP for the default one).</summary>
        public static string DefaultPath
        {
            get { return Path.Combine(DataWorkspace.DataFolder, DefaultFileName); }
        }

        /// <summary>The RFID CSV file in use: the chosen one, or <see cref="DefaultPath"/>.</summary>
        public static string FilePath(AppSettings settings)
        {
            return string.IsNullOrWhiteSpace(settings.RfidCsvPath) ? DefaultPath : settings.RfidCsvPath.Trim();
        }

        /// <summary>
        /// The card history file of the RFID file <paramref name="rfidPath"/>: beside it, named after it
        /// (rfid-cards.csv → rfid-cards-history.csv), so a shared network RFID file has a shared history.
        /// </summary>
        public static string HistoryPath(string rfidPath)
        {
            string ext = Path.GetExtension(rfidPath);
            if (string.IsNullOrEmpty(ext)) ext = ".csv";
            return Path.Combine(Path.GetDirectoryName(rfidPath) ?? "", Path.GetFileNameWithoutExtension(rfidPath) + HistorySuffix + ext);
        }

        /// <summary>
        /// Saves <paramref name="uid"/> (already normalized) for the student in the RFID CSV file.
        /// Returns NeedsReplace instead of overwriting another UID unless <paramref name="replace"/> is true.
        /// <paramref name="generation"/> is the gen_no to save (typed on the RFID tab); null = the student's.
        /// When it is empty, a gen_no already in the file is kept.
        /// When another UID is replaced, <paramref name="replacement"/> (the reason and note) is written to the card history
        /// file with the old and new UID, before the RFID file changes: if the history cannot be written, nothing is saved.
        /// A UID reported lost returns Lost unless <paramref name="allowLost"/> is true (an administrator confirmed it).
        /// </summary>
        public static Task<RfidSaveResult> SaveAsync(AppSettings settings, Student student, string uid,
            DateTime? printedAt, bool replace, CancellationToken cancel, string generation = null,
            RfidReplacement replacement = null, bool allowLost = false)
        {
            if (student == null || string.IsNullOrWhiteSpace(student.StudentId))
                throw new ArgumentException("The student has no StudentId.");
            if (NormalizeUid(uid) != uid) throw new ArgumentException("Not a valid RFID card number: " + uid);

            string path = FilePath(settings);
            string gen = (generation ?? student.Generation ?? "").Trim();
            return Task.Run(() =>
            {
                RfidSaveResult result = Save(path, student, uid, gen, printedAt, replace, replacement, allowLost, cancel);
                if (result.Status == RfidSaveStatus.Inserted || result.Status == RfidSaveStatus.Updated ||
                    result.Status == RfidSaveStatus.Unchanged)
                {
                    // The card is saved: a tag that cannot be written (tags open in Excel) is added at the next start.
                    var target = new StudentTagTarget { StudentId = student.StudentId, NameKh = student.NameKh, NameEn = student.NameEn };
                    try { SystemTags.Add(new[] { target }, SystemTags.Rfid); }
                    catch (Exception) { }
                }
                return result;
            }, cancel);
        }

        /// <summary>
        /// Checks that <paramref name="path"/> can be used as the RFID file: missing, empty, or a CSV with
        /// StudentId and RfidUid columns. Returns the number of saved cards (0 for a new file).
        /// </summary>
        public static int CheckFile(string path)
        {
            if (!File.Exists(path)) return 0;
            List<string> header;
            return Parse(File.ReadAllText(path, Encoding.UTF8), path, out header).Count;
        }

        /// <summary>
        /// Every saved card, in file order. Empty when the file does not exist yet.
        /// Reads while Excel has the file open. Throws <see cref="InvalidDataException"/> for a file that is not an RFID list.
        /// </summary>
        public static List<RfidRecord> Load(string path)
        {
            var list = new List<RfidRecord>();
            if (!File.Exists(path)) return list;

            string text;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                text = reader.ReadToEnd();

            List<string> header;
            foreach (Dictionary<string, string> row in Parse(text, path, out header)) list.Add(ToRecord(row));
            return list;
        }

        private static RfidRecord ToRecord(Dictionary<string, string> row)
        {
            return new RfidRecord
            {
                StudentId = Get(row, "StudentId"),
                RfidUid = Get(row, "RfidUid"),
                NameKh = Get(row, "NameKh"),
                NameEn = Get(row, "NameEn"),
                Generation = GenColumns.Select(c => Get(row, c)).FirstOrDefault(v => v.Length > 0) ?? "",
                PrintedAt = ParseDate(Get(row, "PrintedAt")),
                UploadedAt = ParseDate(Get(row, "UploadedAt")),
                UploadedBy = Get(row, "UploadedBy"),
                Computer = Get(row, "Computer")
            };
        }

        /// <summary>
        /// Removes the cards of these students from the file. Returns how many rows were removed.
        /// Each removed card is first written to the card history (OldUid = the card, NewUid empty) with
        /// <paramref name="reason"/>; with the reason Lost the card is blocked from then on. If the history cannot be written,
        /// nothing is removed.
        /// </summary>
        public static Task<int> DeleteAsync(string path, ICollection<string> studentIds, RfidReplacement reason, CancellationToken cancel)
        {
            var ids = new HashSet<string>(studentIds.Select(i => (i ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
            string why = reason == null ? "" : reason.Reason ?? "";
            string note = reason == null ? "" : (reason.Note ?? "").Trim();
            return Task.Run(() =>
            {
                if (!File.Exists(path)) return 0;
                int count = Update(path, cancel, (List<string> header, List<Dictionary<string, string>> rows, out bool write) =>
                {
                    write = false;
                    List<Dictionary<string, string>> doomed = rows.Where(r => ids.Contains(Get(r, "StudentId"))).ToList();
                    if (doomed.Count == 0) return 0;

                    // History first, in one write: the old card numbers are kept before they leave the RFID file.
                    List<Dictionary<string, string>> history = doomed
                        .Where(r => Get(r, "RfidUid").Length > 0)
                        .Select(r => HistoryRow(Get(r, "StudentId"), Get(r, "NameKh"), Get(r, "NameEn"), Get(r, "RfidUid"), "", why, note))
                        .ToList();
                    if (history.Count > 0) AppendHistory(HistoryPath(path), history, cancel);

                    int removed = rows.RemoveAll(r => ids.Contains(Get(r, "StudentId")));
                    write = removed > 0;
                    return removed;
                });
                if (count > 0)
                {
                    try { SystemTags.Remove(ids, SystemTags.Rfid); }
                    catch (Exception) { }   // the cards are deleted all the same
                }
                return count;
            }, cancel);
        }

        // ===================== Team =====================

        /// <summary>One change of the RFID file made on another PC of the team (<see cref="TeamLink"/>).</summary>
        internal sealed class TeamCard
        {
            public string StudentId;
            /// <summary>The student's card now; null = the card was deleted.</summary>
            public RfidRecord Card;
            /// <summary>True when the row in the file is still the one the team knows; a row changed here meanwhile is left alone.</summary>
            public Func<RfidRecord, bool> StillKnown;
        }

        /// <summary>
        /// Writes the card changes made on other PCs of the team. Their card history rows come first, as for a card changed here,
        /// so a card reported lost on one PC is blocked on every PC. Columns added by hand in Excel are kept.
        /// </summary>
        internal static void MergeTeam(string path, IList<TeamCard> cards, IList<RfidHistoryRecord> history)
        {
            if (history.Count > 0) MergeHistory(HistoryPath(path), history);
            if (cards.Count == 0) return;
            Update(path, CancellationToken.None, (List<string> header, List<Dictionary<string, string>> rows, out bool write) =>
            {
                write = false;
                string genColumn = GenColumn(header);
                var byId = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (Dictionary<string, string> r in rows)
                    if (!byId.ContainsKey(Get(r, "StudentId"))) byId[Get(r, "StudentId")] = r;
                var gone = new HashSet<Dictionary<string, string>>();
                foreach (TeamCard c in cards)
                {
                    Dictionary<string, string> row;
                    byId.TryGetValue(c.StudentId, out row);
                    if (!c.StillKnown(row == null ? null : ToRecord(row))) continue;
                    if (c.Card == null)
                    {
                        if (row == null) continue;
                        gone.Add(row);
                        byId.Remove(c.StudentId);
                        write = true;
                        continue;
                    }
                    if (row == null)
                    {
                        row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        rows.Add(row);
                        byId[c.StudentId] = row;
                    }
                    row["StudentId"] = c.StudentId;
                    row["RfidUid"] = c.Card.RfidUid ?? "";
                    row["NameKh"] = c.Card.NameKh ?? "";
                    row["NameEn"] = c.Card.NameEn ?? "";
                    row[genColumn] = c.Card.Generation ?? "";
                    row["PrintedAt"] = FormatDate(c.Card.PrintedAt);
                    row["UploadedAt"] = FormatDate(c.Card.UploadedAt);
                    row["UploadedBy"] = c.Card.UploadedBy ?? "";
                    row["Computer"] = c.Card.Computer ?? "";
                    write = true;
                }
                if (gone.Count > 0) rows.RemoveAll(gone.Contains);
                return true;
            });
        }

        /// <summary>
        /// Adds history rows of other PCs. Rows newer than the whole file go at the end; older ones go in their place by date,
        /// because the last row about a card decides whether it is blocked (<see cref="BlockedCards(string)"/>).
        /// </summary>
        private static void MergeHistory(string path, IEnumerable<RfidHistoryRecord> records)
        {
            List<Dictionary<string, string>> added = records.OrderBy(r => r.ChangedAt ?? DateTime.MaxValue).Select(r =>
            {
                Dictionary<string, string> row = HistoryRow(r.StudentId, r.NameKh, r.NameEn, r.OldUid, r.NewUid, r.Reason, r.Note);
                row["ChangedAt"] = r.ChangedAt.HasValue ? FormatDate(r.ChangedAt) : r.ChangedAtText ?? "";
                row["ChangedBy"] = r.ChangedBy ?? "";
                row["Computer"] = r.Computer ?? "";
                return row;
            }).ToList();
            AppendHistory(path, added, CancellationToken.None, true);
        }

        private static string FormatDate(DateTime? at)
        {
            return at.HasValue ? at.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "";
        }

        // ===================== Save =====================

        private static RfidSaveResult Save(string path, Student student, string uid, string gen, DateTime? printedAt,
            bool replace, RfidReplacement replacement, bool allowLost, CancellationToken cancel)
        {
            string id = student.StudentId.Trim();
            return Update(path, cancel, (List<string> header, List<Dictionary<string, string>> rows, out bool write) =>
            {
                write = false;

                // ---- Check: one row per student + unique card number ----
                Dictionary<string, string> other = rows.FirstOrDefault(r =>
                    Same(Get(r, "RfidUid"), uid) && !Same(Get(r, "StudentId"), id));
                if (other != null)
                    return new RfidSaveResult { Status = RfidSaveStatus.InUse, OtherStudentId = Get(other, "StudentId") };

                Dictionary<string, string> row = rows.FirstOrDefault(r => Same(Get(r, "StudentId"), id));
                string previous = row == null ? null : Get(row, "RfidUid");
                if (previous == "") previous = null;

                // ---- Check: a card reported lost is never used again (unless an administrator allows it) ----
                // Not for the student's own current card: saving it again changes nothing.
                string historyPath = HistoryPath(path);
                Dictionary<string, string> lost = previous != null && Same(previous, uid) ? null : FindLost(historyPath, uid);
                if (lost != null && !allowLost)
                    return new RfidSaveResult
                    {
                        Status = RfidSaveStatus.Lost, PreviousUid = previous, OtherStudentId = Get(lost, "StudentId"),
                        LostByName = Get(lost, "NameEn"), LostAt = Get(lost, "ChangedAt")
                    };

                if (previous != null && !Same(previous, uid) && !replace)
                    return new RfidSaveResult { Status = RfidSaveStatus.NeedsReplace, PreviousUid = previous };

                if (lost != null)
                {
                    // Allowed by an administrator: recorded, and from now on the card is not blocked (FindLost).
                    AppendHistory(historyPath, HistoryRow(id, student, "", uid, RfidReplacement.Unblocked,
                        "Reported lost by " + Get(lost, "StudentId") + " on " + Get(lost, "ChangedAt") + "; saved again by an administrator"),
                        cancel);
                }

                // ---- History: the old card is recorded before it leaves the RFID file ----
                // Written while the RFID file is still locked, so saves from several PCs add their rows one at a time.
                // A history that cannot be written (open in Excel…) throws here, and the RFID file is left as it was.
                if (previous != null && !Same(previous, uid))
                {
                    AppendHistory(historyPath, HistoryRow(id, student, previous, uid,
                        replacement == null ? "" : replacement.Reason ?? "",
                        replacement == null ? "" : (replacement.Note ?? "").Trim()), cancel);
                }

                // ---- Change ----
                if (row == null)
                {
                    row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    rows.Add(row);
                }
                row["StudentId"] = id;
                row["RfidUid"] = uid;
                row["NameKh"] = student.NameKh ?? "";
                row["NameEn"] = student.NameEn ?? "";
                // Keep a gen_no typed in Excel when none is given.
                string genColumn = GenColumn(header);
                if (gen.Length > 0) row[genColumn] = gen;
                else if (!row.ContainsKey(genColumn)) row[genColumn] = "";
                if (printedAt.HasValue) row["PrintedAt"] = printedAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture);
                else if (!row.ContainsKey("PrintedAt")) row["PrintedAt"] = "";
                row["UploadedAt"] = DateTime.Now.ToString(DateFormat, CultureInfo.InvariantCulture);
                row["UploadedBy"] = Environment.UserName ?? "";
                row["Computer"] = Environment.MachineName ?? "";
                write = true;

                RfidSaveStatus status = previous == null ? RfidSaveStatus.Inserted
                    : Same(previous, uid) ? RfidSaveStatus.Unchanged
                    : RfidSaveStatus.Updated;
                return new RfidSaveResult { Status = status, PreviousUid = previous };
            });
        }

        private delegate T RowsChange<T>(List<string> header, List<Dictionary<string, string>> rows, out bool write);

        /// <summary>
        /// Locked read → change → write of the RFID file. <paramref name="change"/> edits the rows and sets write = true
        /// when the file must be rewritten. A backup (.bak) of the old content is made before writing.
        /// </summary>
        private static T Update<T>(string path, CancellationToken cancel, RowsChange<T> change)
        {
            bool written = false;
            T result = UpdateLocked(path, cancel, (List<string> header, List<Dictionary<string, string>> rows, out bool write) =>
            {
                T r = change(header, rows, out write);
                written = write;
                return r;
            });
            // After the file is closed and unlocked, so a listener can read it at once.
            EventHandler saved = Saved;
            if (written && saved != null) saved(null, EventArgs.Empty);
            return result;
        }

        /// <summary>
        /// Raised after a card was saved to, or removed from, the RFID file, on the thread that wrote it (a worker thread:
        /// <see cref="SaveAsync"/> and <see cref="DeleteAsync"/> run in a task). The Student Dashboard listens.
        /// </summary>
        public static event EventHandler Saved;

        private static T UpdateLocked<T>(string path, CancellationToken cancel, RowsChange<T> change)
        {
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new InvalidOperationException("The folder of the RFID file cannot be created:\n" + path + "\n\n" + ex.Message, ex);
            }

            using (FileStream file = OpenLocked(path, cancel))
            {
                // ---- Read ----
                var original = new MemoryStream();
                file.CopyTo(original);
                byte[] originalBytes = original.ToArray();
                string text;
                using (var reader = new StreamReader(new MemoryStream(originalBytes), Encoding.UTF8, true))
                    text = reader.ReadToEnd();

                List<string> header;
                List<Dictionary<string, string>> rows = Parse(text, path, out header);

                bool write;
                T result = change(header, rows, out write);
                if (!write) return result;

                // ---- Write: backup first, then rewrite the locked file in place ----
                cancel.ThrowIfCancellationRequested();
                try
                {
                    if (originalBytes.Length > 0) File.WriteAllBytes(path + ".bak", originalBytes);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // A missing backup must not stop the save.
                }

                byte[] data = Utf8Bom.GetBytes(Serialize(header, rows));
                byte[] bom = Utf8Bom.GetPreamble();
                file.SetLength(0);
                file.Write(bom, 0, bom.Length);
                file.Write(data, 0, data.Length);
                file.Flush(true);
                return result;
            }
        }

        private static DateTime? ParseDate(string text)
        {
            DateTime value;
            if (DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out value)) return value;
            // Excel re-saves dates in the PC's own format.
            if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out value)) return value;
            return null;
        }

        // ===================== Card history =====================

        private static Dictionary<string, string> HistoryRow(string id, Student student, string oldUid, string newUid,
            string reason, string note)
        {
            return HistoryRow(id, student.NameKh, student.NameEn, oldUid, newUid, reason, note);
        }

        private static Dictionary<string, string> HistoryRow(string id, string nameKh, string nameEn, string oldUid, string newUid,
            string reason, string note)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "ChangedAt", DateTime.Now.ToString(DateFormat, CultureInfo.InvariantCulture) },
                { "StudentId", id },
                { "NameKh", nameKh ?? "" },
                { "NameEn", nameEn ?? "" },
                { "OldUid", oldUid ?? "" },
                { "NewUid", newUid ?? "" },
                { "Reason", reason ?? "" },
                { "Note", note ?? "" },
                { "ChangedBy", Environment.UserName ?? "" },
                { "Computer", Environment.MachineName ?? "" }
            };
        }

        /// <summary>The history row that reported <paramref name="uid"/> lost, when the card is still blocked; else null.</summary>
        private static Dictionary<string, string> FindLost(string historyPath, string uid)
        {
            Dictionary<string, string> row;
            return BlockedCards(historyPath).TryGetValue((uid ?? "").Trim(), out row) ? row : null;
        }

        /// <summary>
        /// Every card that is blocked now, by card number, with the history row that reported it lost.
        /// The rows are read in order and the last one about a card decides: replaced with the reason Lost = blocked;
        /// saved again afterwards (NewUid, e.g. an Unblocked row) or replaced with another reason = not blocked.
        /// Reads while Excel has the file open. A history that cannot be read throws, so a lost card is never let through.
        /// </summary>
        private static Dictionary<string, Dictionary<string, string>> BlockedCards(string historyPath)
        {
            return BlockedCards(ReadHistoryRows(historyPath));
        }

        private static Dictionary<string, Dictionary<string, string>> BlockedCards(List<Dictionary<string, string>> rows)
        {
            var blocked = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (Dictionary<string, string> row in rows)
            {
                string newUid = Get(row, "NewUid"), oldUid = Get(row, "OldUid");
                if (newUid.Length > 0) blocked.Remove(newUid);
                if (oldUid.Length > 0)
                {
                    if (Same(Get(row, "Reason"), RfidReplacement.Lost)) blocked[oldUid] = row;
                    else blocked.Remove(oldUid);
                }
            }
            return blocked;
        }

        /// <summary>
        /// The rows of the card history file in file order (oldest first), as column → value. Empty when there is no file.
        /// Reads while Excel has the file open.
        /// </summary>
        private static List<Dictionary<string, string>> ReadHistoryRows(string historyPath)
        {
            var rows = new List<Dictionary<string, string>>();
            if (!File.Exists(historyPath)) return rows;
            string text;
            using (var stream = new FileStream(historyPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                text = reader.ReadToEnd();

            List<string> header = null;
            foreach (string line in text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                List<string> cells = CsvStudentLoader.ParseLine(line);
                if (header == null)
                {
                    header = cells.Select(c => c.Trim().TrimStart('\uFEFF')).ToList();
                    continue;
                }
                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < header.Count && i < cells.Count; i++)
                    if (header[i].Length > 0 && !row.ContainsKey(header[i])) row[header[i]] = cells[i].Trim();
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// Every row of the card history of the RFID file <paramref name="rfidPath"/>, oldest first, with
        /// <see cref="RfidHistoryRecord.Blocked"/> set on the reports of cards that are still blocked as lost.
        /// Empty when there is no history yet. Throws when the file cannot be read.
        /// </summary>
        public static List<RfidHistoryRecord> LoadHistory(string rfidPath)
        {
            List<Dictionary<string, string>> rows = ReadHistoryRows(HistoryPath(rfidPath));
            // The row that blocks each card now (by reference): only that report is marked Blocked, not an older one.
            var blocking = new HashSet<Dictionary<string, string>>(BlockedCards(rows).Values);

            return rows.Select(r => new RfidHistoryRecord
            {
                ChangedAt = ParseDate(Get(r, "ChangedAt")),
                ChangedAtText = Get(r, "ChangedAt"),
                StudentId = Get(r, "StudentId"),
                NameKh = Get(r, "NameKh"),
                NameEn = Get(r, "NameEn"),
                OldUid = Get(r, "OldUid"),
                NewUid = Get(r, "NewUid"),
                Reason = Get(r, "Reason"),
                Note = Get(r, "Note"),
                ChangedBy = Get(r, "ChangedBy"),
                Computer = Get(r, "Computer"),
                Blocked = blocking.Contains(r)
            }).ToList();
        }

        /// <summary>
        /// The cards that are blocked now (reported lost and not saved again), oldest report first: the list for the gate
        /// and attendance systems. Empty when there is no history yet. Throws when the history cannot be read.
        /// </summary>
        public static List<LostCardRecord> LoadLostCards(string rfidPath)
        {
            return BlockedCards(HistoryPath(rfidPath))
                .Select(p => new LostCardRecord
                {
                    RfidUid = p.Key,
                    StudentId = Get(p.Value, "StudentId"),
                    NameKh = Get(p.Value, "NameKh"),
                    NameEn = Get(p.Value, "NameEn"),
                    LostAt = Get(p.Value, "ChangedAt"),
                    ReplacedBy = Get(p.Value, "NewUid"),
                    Note = Get(p.Value, "Note"),
                    ReportedBy = Get(p.Value, "ChangedBy")
                })
                .OrderBy(r => ParseDate(r.LostAt) ?? DateTime.MaxValue)
                .ToList();
        }

        private static void AppendHistory(string path, Dictionary<string, string> row, CancellationToken cancel)
        {
            AppendHistory(path, new[] { row }, cancel);
        }

        /// <summary>
        /// Adds rows to the card history file, creating it with its header when missing. Earlier rows are kept exactly as
        /// they are; columns added by hand in Excel are kept, and missing standard columns are added to the header.
        /// <paramref name="byDate"/>: a new row older than rows of the file goes before the first newer one (rows of other PCs
        /// of the team); otherwise the new rows go at the end.
        /// </summary>
        private static void AppendHistory(string path, IList<Dictionary<string, string>> newRows, CancellationToken cancel,
            bool byDate = false)
        {
            using (FileStream file = OpenLocked(path, cancel, true))
            {
                var original = new MemoryStream();
                file.CopyTo(original);
                byte[] originalBytes = original.ToArray();
                string text;
                using (var reader = new StreamReader(new MemoryStream(originalBytes), Encoding.UTF8, true))
                    text = reader.ReadToEnd().TrimStart('\uFEFF');

                // Header = the first non-empty line; everything after it is kept as it is.
                List<string> header;
                string rest = "";
                string trimmed = text.TrimStart('\r', '\n');
                if (trimmed.Trim().Length == 0)
                {
                    header = new List<string>();
                }
                else
                {
                    int nl = trimmed.IndexOf('\n');
                    string first = (nl < 0 ? trimmed : trimmed.Substring(0, nl)).TrimEnd('\r');
                    rest = nl < 0 ? "" : trimmed.Substring(nl + 1);
                    header = CsvStudentLoader.ParseLine(first).Select(c => c.Trim().TrimStart('\uFEFF')).ToList();
                }
                foreach (string column in HistoryColumns)
                    if (!header.Contains(column, StringComparer.OrdinalIgnoreCase)) header.Add(column);
                if (rest.Trim().Length == 0) rest = "";
                else if (!rest.EndsWith("\n", StringComparison.Ordinal)) rest += "\r\n";

                Func<Dictionary<string, string>, string> line = row => string.Join(",", header.Select(h => Escape(Get(row, h)))) + "\r\n";
                var sb = new StringBuilder(string.Join(",", header.Select(Escape))).Append("\r\n");
                if (byDate && rest.Length > 0)
                {
                    int dateColumn = header.FindIndex(h => Same(h, "ChangedAt")), next = 0;
                    foreach (string old in rest.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        List<string> cells = CsvStudentLoader.ParseLine(old);
                        DateTime? at = dateColumn < cells.Count ? ParseDate(cells[dateColumn].Trim()) : null;
                        // A row without a date stays with the row before it.
                        while (at.HasValue && next < newRows.Count && ParseDate(Get(newRows[next], "ChangedAt")) < at)
                            sb.Append(line(newRows[next++]));
                        sb.Append(old).Append("\r\n");
                    }
                    while (next < newRows.Count) sb.Append(line(newRows[next++]));
                }
                else
                {
                    sb.Append(rest);
                    foreach (Dictionary<string, string> row in newRows) sb.Append(line(row));
                }

                cancel.ThrowIfCancellationRequested();
                try
                {
                    if (originalBytes.Length > 0) File.WriteAllBytes(path + ".bak", originalBytes);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // A missing backup must not stop the save.
                }

                byte[] data = Utf8Bom.GetBytes(sb.ToString());
                byte[] bom = Utf8Bom.GetPreamble();
                file.SetLength(0);
                file.Write(bom, 0, bom.Length);
                file.Write(data, 0, data.Length);
                file.Flush(true);
            }
        }

        /// <summary>
        /// Opens the file for exclusive read/write, waiting briefly when another PC is saving to it.
        /// <paramref name="history"/>: the card history file (only the error messages differ).
        /// </summary>
        private static FileStream OpenLocked(string path, CancellationToken cancel, bool history = false)
        {
            for (int attempt = 0; ; attempt++)
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                    return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException ex) when (IsLocked(ex))
                {
                    if (attempt >= LockRetries)
                        throw new InvalidOperationException(
                            (history ? "The RFID card history file is open in another program (Excel?), so the card cannot be replaced or deleted."
                                     : "The RFID file is open in another program (Excel?), so it cannot be changed.") + "\n\n" +
                            "Close the file, then try again.\n\n" + path, ex);
                    Thread.Sleep(200);
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new InvalidOperationException(
                        (history ? "Windows does not allow this app to write the RFID card history file:"
                                 : "Windows does not allow this app to write the RFID file:") + "\n" + path + "\n\n" +
                        "Choose another location with 'Change…' on the RFID tab, or check that the file is not read-only.", ex);
                }
                catch (DirectoryNotFoundException ex)
                {
                    throw new InvalidOperationException("The folder of the RFID file was not found:\n" + path +
                        "\n\nIf it is on a network drive, check that it is connected.", ex);
                }
            }
        }

        private static bool IsLocked(IOException ex)
        {
            int code = Marshal.GetHRForException(ex) & 0xFFFF;
            return code == SharingViolation || code == LockViolation;
        }

        // ===================== CSV =====================

        /// <summary>Rows as column → value. The header keeps any extra columns; the standard ones are added if missing.</summary>
        private static List<Dictionary<string, string>> Parse(string text, string path, out List<string> header)
        {
            var rows = new List<Dictionary<string, string>>();
            header = null;
            foreach (string line in (text ?? "").Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                List<string> cells = CsvStudentLoader.ParseLine(line);
                if (header == null)
                {
                    header = cells.Select(c => c.Trim().TrimStart('\uFEFF')).ToList();
                    if (!header.Contains("StudentId", StringComparer.OrdinalIgnoreCase) ||
                        !header.Contains("RfidUid", StringComparer.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            "This file is not an RFID card list (it needs the columns StudentId and RfidUid):\n" + path);
                    continue;
                }

                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < header.Count && i < cells.Count; i++)
                    if (header[i].Length > 0 && !row.ContainsKey(header[i])) row[header[i]] = cells[i].Trim();
                if (Get(row, "StudentId").Length > 0) rows.Add(row);
            }

            if (header == null) header = new List<string>();
            foreach (string column in Columns)
                if (!header.Contains(column, StringComparer.OrdinalIgnoreCase)) header.Add(column);
            List<string> columns = header;
            if (!GenColumns.Any(c => columns.Contains(c, StringComparer.OrdinalIgnoreCase))) header.Add(StudentColumns.Generation);
            return rows;
        }

        /// <summary>The header's generation column (gen_no, or the Generation / Gen column made in Excel).</summary>
        private static string GenColumn(List<string> header)
        {
            return header.FirstOrDefault(h => GenColumns.Contains(h, StringComparer.OrdinalIgnoreCase)) ?? StudentColumns.Generation;
        }

        private static string Serialize(List<string> header, List<Dictionary<string, string>> rows)
        {
            var sb = new StringBuilder(string.Join(",", header.Select(Escape))).Append("\r\n");
            foreach (Dictionary<string, string> row in rows)
                sb.Append(string.Join(",", header.Select(h => Escape(Get(row, h))))).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>CSV-quotes a value; line breaks become spaces so one record is always one line.</summary>
        private static string Escape(string value)
        {
            value = (value ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
            if (value.IndexOfAny(new[] { ',', '"' }) < 0 && value.Trim() == value) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string Get(Dictionary<string, string> row, string column)
        {
            string value;
            return column.Length > 0 && row.TryGetValue(column, out value) ? value ?? "" : "";
        }

        private static bool Same(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
