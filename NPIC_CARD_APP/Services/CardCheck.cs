using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>What a card check found. The names are written to card-checks.csv: do not rename them.</summary>
    public enum CardCheckResult
    {
        /// <summary>No student, saved RFID card or printed card matches.</summary>
        Unknown,
        /// <summary>The student is in the loaded list and the end date has not passed (or the list has none).</summary>
        Valid,
        /// <summary>
        /// Would be valid, but it was checked by QR code / NPIC-ID and the student has a card blocked as lost: the QR code is the
        /// same on the lost and the new card, so only the RFID chip tells which one this is.
        /// </summary>
        CheckRfid,
        /// <summary>The student is in the loaded list, but the end date on the card has passed.</summary>
        Expired,
        /// <summary>An RFID card reported lost and still blocked.</summary>
        Blocked,
        /// <summary>An RFID card that was replaced or deleted: the student has another one now, or none.</summary>
        Replaced,
        /// <summary>A card this PC knows (printed or saved here) of a student who is not in the loaded list.</summary>
        NotInList
    }

    /// <summary>How the card was read on the phone.</summary>
    public enum CardCheckKind { Qr, Nfc, Typed }

    /// <summary>One card checked with the phone app (Scan → Check card): a line of card-checks.csv and of the Card Check view.</summary>
    public sealed class CardCheck
    {
        public DateTime CheckedAt { get; set; }
        public CardCheckResult Result { get; set; }
        public CardCheckKind Kind { get; set; }
        /// <summary>What the phone read: the card QR text, the chip UID (hex) or the text typed.</summary>
        public string Code { get; set; }
        public string StudentId { get; set; }
        public string NameKh { get; set; }
        public string NameEn { get; set; }
        public string Faculty { get; set; }
        public string Level { get; set; }
        /// <summary>End date as written in the student list.</summary>
        public string ValidUntil { get; set; }
        /// <summary>Last time a side of the student's card was printed, or null.</summary>
        public DateTime? PrintedAt { get; set; }
        /// <summary>The card checked when it was found by its RFID number, else the card saved for the student.</summary>
        public string RfidUid { get; set; }
        /// <summary>Blocked / Replaced: why the card was taken out of use (<see cref="RfidReplacement"/>) and when (as in the history file).</summary>
        public string OldCardReason { get; set; }
        public string OldCardAt { get; set; }
        public string Phone { get; set; }
        public string Computer { get; set; }

        /// <summary>The student in the loaded list (not saved in the file).</summary>
        internal Student Student { get; set; }

        /// <summary>English name of a result (a key of the Khmer table).</summary>
        public static string Title(CardCheckResult result)
        {
            switch (result)
            {
                case CardCheckResult.Valid: return "Valid card";
                case CardCheckResult.CheckRfid: return "Check the RFID card";
                case CardCheckResult.Expired: return "Card expired";
                case CardCheckResult.Blocked: return "Lost card, blocked";
                case CardCheckResult.Replaced: return "Old card, replaced";
                case CardCheckResult.NotInList: return "Not in the student list";
                default: return "Unknown card";
            }
        }
    }

    /// <summary>
    /// Decides whose card was scanned on the phone and whether it may be used. A card read over NFC is looked up by its chip
    /// number: first in the cards blocked as lost, then in the RFID file, then in the cards replaced earlier. A QR code or
    /// typed text is an NPIC-ID (alone or inside a link), or else a card number.
    /// </summary>
    public static class CardVerifier
    {
        /// <param name="lastPrinted">StudentId → last time a side of the card was printed.</param>
        /// <param name="history">The print history; only read when the card is of nobody in <paramref name="students"/>.</param>
        /// <exception cref="IOException">
        /// The RFID file or its card history cannot be read and the card is identified by its number: it is not passed as
        /// valid or unknown, because it may be blocked (also InvalidDataException, UnauthorizedAccessException).
        /// </exception>
        public static CardCheck Check(string code, CardCheckKind kind, IList<Student> students, string rfidPath,
            IDictionary<string, DateTime> lastPrinted, Func<List<PrintRecord>> history, DateTime now)
        {
            code = (code ?? "").Trim();
            var check = new CardCheck { CheckedAt = now, Kind = kind, Code = code, Computer = Environment.MachineName };

            Student student = kind == CardCheckKind.Nfc ? null
                : ById(students, code)
                  ?? students.Where(s => IdInside(code, s.StudentId)).OrderByDescending(s => s.StudentId.Trim().Length).FirstOrDefault();
            if (student != null)
            {
                FillFromList(check, student, lastPrinted, now);
                try
                {
                    string id = check.StudentId;
                    check.RfidUid = RfidCardWriter.Load(rfidPath).Where(r => Same(r.StudentId, id) && !string.IsNullOrWhiteSpace(r.RfidUid))
                                                  .Select(r => r.RfidUid.Trim()).LastOrDefault();
                    if (check.Result == CardCheckResult.Valid && RfidCardWriter.LoadLostCards(rfidPath).Any(r => Same(r.StudentId, id)))
                        check.Result = CardCheckResult.CheckRfid;
                }
                catch (Exception ex) when (IsReadError(ex)) { }   // the NPIC-ID alone says whose card it is
                return check;
            }

            // ---- by card number ----
            List<string> keys = kind == CardCheckKind.Nfc ? RfidSearch.PhoneUidKeys(code) : new List<string> { RfidSearch.Key(code) };
            keys.RemoveAll(k => k.Length < 4);
            if (keys.Count > 0)
            {
                List<RfidHistoryRecord> changes = RfidCardWriter.LoadHistory(rfidPath);
                RfidHistoryRecord lost = changes.LastOrDefault(r => r.Blocked && keys.Contains(RfidSearch.Key(r.OldUid)));
                if (lost != null) return FillFromOldCard(check, lost, CardCheckResult.Blocked, students, lastPrinted);

                RfidRecord card = RfidCardWriter.Load(rfidPath).LastOrDefault(r => !string.IsNullOrWhiteSpace(r.StudentId) &&
                                                                                   keys.Contains(RfidSearch.Key(r.RfidUid)));
                if (card != null)
                {
                    student = ById(students, card.StudentId);
                    if (student != null) FillFromList(check, student, lastPrinted, now);
                    else FillKnown(check, card.StudentId, card.NameKh, card.NameEn, null, null, lastPrinted);
                    check.RfidUid = card.RfidUid.Trim();
                    return check;
                }

                RfidHistoryRecord old = changes.LastOrDefault(r => keys.Contains(RfidSearch.Key(r.OldUid)));
                if (old != null) return FillFromOldCard(check, old, CardCheckResult.Replaced, students, lastPrinted);
            }
            if (kind == CardCheckKind.Nfc) return check;   // a chip number is never an NPIC-ID

            // ---- not in the loaded list (e.g. another list is open): what the PC still knows about the NPIC-ID ----
            PrintRecord printed = history().Where(r => Same(r.StudentId, code) || IdInside(code, r.StudentId))
                                           .OrderByDescending(r => r.PrintedAt).FirstOrDefault();
            RfidRecord saved = RfidCardWriter.Load(rfidPath).LastOrDefault(r => printed != null ? Same(r.StudentId, printed.StudentId)
                                                                               : Same(r.StudentId, code) || IdInside(code, r.StudentId));
            if (printed != null)
            {
                FillKnown(check, printed.StudentId, printed.NameKh, printed.NameEn, printed.Faculty, printed.Level, lastPrinted);
                check.PrintedAt = printed.PrintedAt;
            }
            else if (saved != null) FillKnown(check, saved.StudentId, saved.NameKh, saved.NameEn, null, null, lastPrinted);
            if (saved != null && !string.IsNullOrWhiteSpace(saved.RfidUid)) check.RfidUid = saved.RfidUid.Trim();
            return check;
        }

        public static bool IsReadError(Exception ex)
        {
            return ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException;
        }

        private static void FillFromList(CardCheck check, Student s, IDictionary<string, DateTime> lastPrinted, DateTime now)
        {
            FillKnown(check, s.StudentId, s.NameKh, s.NameEn, s.Faculty, s.Level, lastPrinted);
            check.Student = s;
            check.ValidUntil = (s.ValidUntil ?? "").Trim();
            DateTime end;   // the last day still counts, as in the Student Dashboard's Card validity
            bool expired = KhmerText.TryParseDate(check.ValidUntil, out end) && end.Date < now.Date;
            check.Result = expired ? CardCheckResult.Expired : CardCheckResult.Valid;
        }

        private static void FillKnown(CardCheck check, string id, string nameKh, string nameEn, string faculty, string level,
            IDictionary<string, DateTime> lastPrinted)
        {
            check.Result = CardCheckResult.NotInList;
            check.StudentId = (id ?? "").Trim();
            check.NameKh = nameKh;
            check.NameEn = nameEn;
            check.Faculty = faculty;
            check.Level = level;
            DateTime at;
            if (check.StudentId.Length > 0 && lastPrinted.TryGetValue(check.StudentId, out at)) check.PrintedAt = at;
        }

        private static CardCheck FillFromOldCard(CardCheck check, RfidHistoryRecord r, CardCheckResult result, IList<Student> students,
            IDictionary<string, DateTime> lastPrinted)
        {
            Student s = ById(students, r.StudentId);
            FillKnown(check, r.StudentId, r.NameKh, r.NameEn, s == null ? null : s.Faculty, s == null ? null : s.Level, lastPrinted);
            check.Student = s;
            check.Result = result;
            check.RfidUid = r.OldUid;
            check.OldCardReason = r.Reason;
            check.OldCardAt = r.ChangedAtText;
            return check;
        }

        private static Student ById(IEnumerable<Student> students, string id)
        {
            return string.IsNullOrWhiteSpace(id) ? null : students.FirstOrDefault(s => Same(s.StudentId, id));
        }

        /// <summary>The card QR holds the NPIC-ID inside a link or text (Card Text… → QR template).</summary>
        private static bool IdInside(string code, string id)
        {
            id = (id ?? "").Trim();
            return id.Length >= 4 && MobileLinkServer.ContainsToken(code, id);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Log of every card checked with the phone app: card-checks.csv in the data folder of the workspace in use, beside
    /// print-history.csv (UTF-8 with BOM, so Excel shows the Khmer names). Checks arrive on server threads.
    /// </summary>
    public static class CardCheckLog
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);
        private static readonly object Gate = new object();
        /// <summary>Checks not in the file yet, because Excel had it open: written with the next one.</summary>
        private static readonly List<CardCheck> Pending = new List<CardCheck>();

        private static readonly string[] Columns =
        {
            "CheckedAt", "Result", "StudentId", "NameKh", "NameEn", "Faculty", "Level", "ValidUntil", "PrintedAt", "RfidUid",
            "OldCardReason", "OldCardAt", "ReadBy", "Code", "Phone", "Computer"
        };

        public static string FilePath { get { return Path.Combine(DataWorkspace.DataFolder, "card-checks.csv"); } }

        /// <summary>Appends a check. Throws when the file cannot be written; the check is then kept for the next call.</summary>
        public static void Add(CardCheck check)
        {
            lock (Gate)
            {
                Pending.Add(check);
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var sb = new StringBuilder();
                if (!File.Exists(path) || new FileInfo(path).Length == 0) sb.Append(string.Join(",", Columns)).Append("\r\n");
                foreach (CardCheck c in Pending) sb.Append(ToLine(c)).Append("\r\n");
                // StreamWriter only writes the BOM when the file is empty.
                using (var writer = new StreamWriter(path, true, Utf8Bom)) writer.Write(sb.ToString());
                Pending.Clear();
            }
        }

        /// <summary>The checks since <paramref name="since"/>, oldest first. Damaged lines are skipped; throws when the file cannot be read.</summary>
        public static List<CardCheck> Load(DateTime since)
        {
            lock (Gate)
            {
                var checks = new List<CardCheck>();
                if (File.Exists(FilePath))
                {
                    Dictionary<string, int> map = null;
                    using (var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            List<string> cells = CsvStudentLoader.ParseLine(line);
                            if (map == null)
                            {
                                map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                                for (int i = 0; i < cells.Count; i++) map[cells[i].Trim().TrimStart('\uFEFF')] = i;
                                continue;
                            }
                            CardCheck c = FromCells(cells, map);
                            if (c != null && c.CheckedAt >= since) checks.Add(c);
                        }
                    }
                }
                checks.AddRange(Pending.Where(c => c.CheckedAt >= since));
                return checks;
            }
        }

        private static CardCheck FromCells(List<string> cells, Dictionary<string, int> map)
        {
            Func<string, string> get = column =>
            {
                int i;
                string v = map.TryGetValue(column, out i) && i < cells.Count ? (cells[i] ?? "").Trim() : "";
                return v.Length > 1 && v[0] == '\'' && IsFormulaStart(v[1]) ? v.Substring(1) : v;
            };
            DateTime at, printed;
            CardCheckResult result;
            CardCheckKind kind;
            if (!TryDate(get("CheckedAt"), out at) || !Enum.TryParse(get("Result"), true, out result)) return null;
            Enum.TryParse(get("ReadBy"), true, out kind);
            return new CardCheck
            {
                CheckedAt = at, Result = result, Kind = kind, Code = get("Code"),
                StudentId = get("StudentId"), NameKh = get("NameKh"), NameEn = get("NameEn"),
                Faculty = get("Faculty"), Level = get("Level"), ValidUntil = get("ValidUntil"),
                PrintedAt = TryDate(get("PrintedAt"), out printed) ? printed : (DateTime?)null,
                RfidUid = get("RfidUid"), OldCardReason = get("OldCardReason"), OldCardAt = get("OldCardAt"),
                Phone = get("Phone"), Computer = get("Computer")
            };
        }

        private static bool TryDate(string text, out DateTime date)
        {
            return DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        private static string ToLine(CardCheck c)
        {
            string[] cells =
            {
                c.CheckedAt.ToString(DateFormat, CultureInfo.InvariantCulture), c.Result.ToString(), c.StudentId, c.NameKh, c.NameEn,
                c.Faculty, c.Level, c.ValidUntil,
                c.PrintedAt.HasValue ? c.PrintedAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "",
                c.RfidUid, c.OldCardReason, c.OldCardAt, c.Kind.ToString(), c.Code, c.Phone, c.Computer
            };
            return string.Join(",", cells.Select(Escape));
        }

        /// <summary>
        /// CSV-quotes a value; line breaks become spaces so one check is one line. Anyone can print a QR code: text that Excel
        /// would run as a formula gets a leading ' (taken off again by <see cref="Load"/>).
        /// </summary>
        private static string Escape(string value)
        {
            value = (value ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (value.Length > 0 && IsFormulaStart(value[0])) value = "'" + value;
            return value.IndexOfAny(new[] { ',', '"' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static bool IsFormulaStart(char c) { return c == '=' || c == '+' || c == '-' || c == '@' || c == '\t'; }
    }
}
