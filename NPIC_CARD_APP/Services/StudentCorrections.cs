using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// One request from a student, sent to the bot with /update, to correct their information (Khmer name, Latin name,
    /// gender, date of birth…). Saved in student-corrections.json and listed in student-corrections.xlsx
    /// (<see cref="StudentCorrectionStore"/>). Identified by (<see cref="ChatId"/>, <see cref="MessageId"/>): an edited
    /// message replaces its request.
    /// </summary>
    public sealed class StudentCorrection
    {
        public long ChatId { get; set; }
        public string ChatTitle { get; set; }          // group title; "" in a private chat with the bot
        public long MessageId { get; set; }
        public long? ThreadId { get; set; }            // forum topic the request was sent in; null elsewhere
        public long? SenderId { get; set; }
        public string SenderName { get; set; }
        public string SenderUsername { get; set; }
        public DateTime ReceivedLocal { get; set; }
        public string Text { get; set; }               // the message as sent

        public string StudentId { get; set; }
        public string NameKh { get; set; }             // null = not asked to change
        public string NameEn { get; set; }
        public string Gender { get; set; }
        public string DateOfBirth { get; set; }        // dd-MMM-yyyy when it could be read as a date, else as typed
        public bool DateOfBirthUnclear { get; set; }   // given but not a date the app can read
        public string Phone { get; set; }
        public string Note { get; set; }

        // The student's values in the loaded list when the request arrived (empty when not found / no list loaded).
        public bool StudentFound { get; set; }
        public string CurrentNameKh { get; set; }
        public string CurrentNameEn { get; set; }
        public string CurrentGender { get; set; }
        public string CurrentDateOfBirth { get; set; }

        public const string StatusUpdated = "Updated", StatusRejected = "Rejected";

        /// <summary>"" while waiting, <see cref="StatusUpdated"/> once applied to the student, or <see cref="StatusRejected"/>.</summary>
        public string Status { get; set; }
        public DateTime? DoneLocal { get; set; }
        /// <summary>Where the change was written (workbook name), or what was done instead; "" while waiting.</summary>
        public string DoneNote { get; set; }

        public bool IsPending
        {
            get { return string.IsNullOrEmpty(Status); }
        }

        /// <summary>The fields asked to change, as "label: value" lines (Khmer labels), for the bot's answer and the alert.</summary>
        public List<KeyValuePair<string, string>> Changes()
        {
            var list = new List<KeyValuePair<string, string>>();
            Put(list, StudentCorrectionParser.LabelNameKh, NameKh);
            Put(list, StudentCorrectionParser.LabelNameEn, NameEn);
            Put(list, StudentCorrectionParser.LabelGender, Gender);
            Put(list, StudentCorrectionParser.LabelDob, DateOfBirth);
            Put(list, StudentCorrectionParser.LabelPhone, Phone);
            Put(list, StudentCorrectionParser.LabelNote, Note);
            return list;
        }

        private static void Put(List<KeyValuePair<string, string>> list, string label, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) list.Add(new KeyValuePair<string, string>(label, value));
        }

        public StudentCorrection Clone()
        {
            return (StudentCorrection)MemberwiseClone();
        }

        public string Key
        {
            get { return ChatId.ToString(CultureInfo.InvariantCulture) + "/" + MessageId.ToString(CultureInfo.InvariantCulture); }
        }
    }

    /// <summary>
    /// Reads a student's /update message: one "label: value" per line, labels in Khmer or English, e.g.
    /// <code>
    /// /update
    /// អត្តលេខ: NPIC-2024-0012
    /// ឈ្មោះខ្មែរ: សុខ សាន
    /// ឈ្មោះឡាតាំង: SOK SAN
    /// ថ្ងៃខែឆ្នាំកំណើត: 15-03-2007
    /// </code>
    /// Only the lines given are changed; an empty value is ignored. ':' '：' and '=' separate label and value.
    /// </summary>
    public static class StudentCorrectionParser
    {
        public const string LabelId = "អត្តលេខ (NPIC-ID)";
        public const string LabelNameKh = "ឈ្មោះខ្មែរ";
        public const string LabelNameEn = "ឈ្មោះឡាតាំង";
        public const string LabelGender = "ភេទ";
        public const string LabelDob = "ថ្ងៃខែឆ្នាំកំណើត";
        public const string LabelPhone = "លេខទូរស័ព្ទ";
        public const string LabelNote = "ផ្សេងៗ";

        /// <summary>Commands that start a request: /update, and the same in other words students may try.</summary>
        private static readonly string[] Commands = { "update", "fix", "correct", "edit", "kae" };

        private enum Field { None, Id, NameKh, NameEn, Gender, Dob, Phone, Note }

        // Labels after Squash (lower case, no spaces, '-', '_', '.', '(', ')', zero-width spaces).
        private static readonly Dictionary<string, Field> Labels = BuildLabels();

        private static Dictionary<string, Field> BuildLabels()
        {
            var map = new Dictionary<string, Field>(StringComparer.Ordinal);
            Action<Field, string[]> add = (f, names) => { foreach (string n in names) map[Squash(n)] = f; };
            add(Field.Id, new[] { "អត្តលេខ", "អត្តលេខនិស្សិត", "លេខសម្គាល់", "id", "npicid", "npic-id", "studentid", "student id",
                                  "អត្តលេខ (NPIC-ID)", "អត្តលេខnpicid" });
            add(Field.NameKh, new[] { "ឈ្មោះខ្មែរ", "ឈ្មោះជាខ្មែរ", "ឈ្មោះអក្សរខ្មែរ", "គោត្តនាម-នាម", "គោត្តនាមនិងនាម", "គោត្តនាមនាម",
                                      "namekh", "name_kh", "khmername", "khmer name", "name (khmer)" });
            add(Field.NameEn, new[] { "ឈ្មោះឡាតាំង", "ឈ្មោះជាឡាតាំង", "ឈ្មោះអក្សរឡាតាំង", "អក្សរឡាតាំង", "ឈ្មោះអង់គ្លេស",
                                      "nameen", "name_en", "latinname", "latin name", "englishname", "english name", "name (latin)" });
            add(Field.Gender, new[] { "ភេទ", "gender", "sex" });
            add(Field.Dob, new[] { "ថ្ងៃខែឆ្នាំកំណើត", "ថ្ងៃកំណើត", "ថ្ងៃខែកំណើត", "កំណើត", "dob", "dateofbirth", "date of birth",
                                   "birthdate", "birth date", "birthday" });
            add(Field.Phone, new[] { "លេខទូរស័ព្ទ", "ទូរស័ព្ទ", "លេខទូរសព្ទ", "ទូរសព្ទ", "phone", "tel", "telephone", "phonenumber" });
            add(Field.Note, new[] { "ផ្សេងៗ", "សម្គាល់", "កំណត់សម្គាល់", "note", "notes", "other", "remark" });
            return map;
        }

        /// <summary>The form the bot sends back to /update alone, and to /start (Khmer, with the English names in brackets).</summary>
        public static string Template
        {
            get
            {
                return "/update\n" +
                       LabelId + ": \n" +
                       LabelNameKh + ": \n" +
                       LabelNameEn + ": \n" +
                       LabelGender + ": \n" +
                       LabelDob + ": \n" +
                       LabelPhone + ": \n" +
                       LabelNote + ": ";
            }
        }

        /// <summary>
        /// The command of a message ("update" for "/update" or "/update@MyBot …"), lower case; null when the message does
        /// not start with a command.
        /// </summary>
        public static string CommandOf(string text)
        {
            string t = (text ?? "").TrimStart();
            if (t.Length < 2 || t[0] != '/') return null;
            int end = 1;
            while (end < t.Length && !char.IsWhiteSpace(t[end])) end++;
            string cmd = t.Substring(1, end - 1);
            int at = cmd.IndexOf('@');
            if (at >= 0) cmd = cmd.Substring(0, at);
            return cmd.ToLowerInvariant();
        }

        public static bool IsUpdateCommand(string command)
        {
            return command != null && Array.IndexOf(Commands, command) >= 0;
        }

        /// <summary>True when the text has at least one "label: value" line with a label this parser knows.</summary>
        public static bool LooksLikeForm(string text)
        {
            foreach (string line in Lines(text))
            {
                string label, value;
                if (Split(line, out label, out value) && Labels.ContainsKey(Squash(label))) return true;
            }
            return false;
        }

        /// <summary>
        /// Fills the fields of <paramref name="c"/> from the message text. Returns false (with nothing changed) when the text
        /// has no known "label: value" line with a value. Unknown lines that are not a label go to the note.
        /// </summary>
        public static bool Parse(string text, StudentCorrection c)
        {
            var values = new Dictionary<Field, string>();
            var extra = new List<string>();
            string idAfterCommand = null;
            foreach (string raw in Lines(text))
            {
                string line = raw;
                bool afterCommand = false;
                if (CommandOf(line) != null)
                {
                    // "/update NPIC-0012" — whatever follows the command on its line.
                    int space = line.IndexOfAny(new[] { ' ', '\t' });
                    if (space < 0) continue;
                    line = line.Substring(space + 1).Trim();
                    if (line.Length == 0) continue;
                    afterCommand = true;
                }
                string label, value;
                Field f;
                if (Split(line, out label, out value) && Labels.TryGetValue(Squash(label), out f))
                {
                    if (value.Length > 0) values[f] = value;
                }
                else if (afterCommand && line.IndexOf(' ') < 0) idAfterCommand = line;   // "/update NPIC-0012": the ID
                else if (line.Trim().Length > 0) extra.Add(line.Trim());
            }
            if (idAfterCommand != null && !values.ContainsKey(Field.Id))
            {
                if (values.Count == 0) return false;   // "/update NPIC-0012" alone: nothing to change yet → the form
                values[Field.Id] = idAfterCommand;
            }
            if (values.Count == 0) return false;

            string v;
            if (values.TryGetValue(Field.Id, out v)) c.StudentId = v.ToUpperInvariant();
            if (values.TryGetValue(Field.NameKh, out v)) c.NameKh = CollapseSpaces(v);
            if (values.TryGetValue(Field.NameEn, out v)) c.NameEn = CollapseSpaces(v).ToUpperInvariant();
            if (values.TryGetValue(Field.Gender, out v)) c.Gender = NormalizeGender(v);
            if (values.TryGetValue(Field.Dob, out v))
            {
                DateTime dob;
                if (TryParseDob(v, out dob)) c.DateOfBirth = dob.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
                else
                {
                    c.DateOfBirth = v;
                    c.DateOfBirthUnclear = true;
                }
            }
            if (values.TryGetValue(Field.Phone, out v)) c.Phone = v;
            string note;
            values.TryGetValue(Field.Note, out note);
            if (extra.Count > 0) note = string.IsNullOrEmpty(note) ? string.Join(" ", extra) : note + " " + string.Join(" ", extra);
            c.Note = note;
            return true;
        }

        /// <summary>
        /// A date of birth as students type it: 15-03-2007, 15/3/2007, 2007-03-15, 15-Mar-2007, 15 March 2007, with Khmer
        /// digits (១៥/០៣/២០០៧) or Khmer month names (១៥ មីនា ២០០៧) too.
        /// </summary>
        public static bool TryParseDob(string text, out DateTime date)
        {
            string t = LatinDigits(text ?? "").Trim();
            for (int m = 0; m < KhmerMonths.Length; m++)
                t = t.Replace(KhmerMonths[m], " " + CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames[m] + " ");
            t = t.Replace("ខែ", " ").Replace("ថ្ងៃទី", " ").Replace("ឆ្នាំ", " ");
            t = string.Join(" ", t.Split(new[] { ' ', '​' }, StringSplitOptions.RemoveEmptyEntries));
            if (KhmerText.TryParseDate(t, out date) && Plausible(date)) return true;
            string[] formats =
            {
                "d.M.yyyy", "d M yyyy", "d MMM yyyy", "d MMMM yyyy", "d-MMMM-yyyy", "MMM d yyyy", "MMMM d yyyy", "MMM d, yyyy",
                "MMMM d, yyyy", "d/MMM/yyyy", "yyyy.MM.dd", "d-M-yy", "d/M/yy"
            };
            return DateTime.TryParseExact(t, formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date)
                && Plausible(date);
        }

        private static readonly string[] KhmerMonths =
            { "មករា", "កុម្ភៈ", "មីនា", "មេសា", "ឧសភា", "មិថុនា", "កក្កដា", "សីហា", "កញ្ញា", "តុលា", "វិច្ឆិកា", "ធ្នូ" };

        private static bool Plausible(DateTime d)
        {
            return d.Year >= 1940 && d <= DateTime.Today;
        }

        private static string NormalizeGender(string v)
        {
            string g = Squash(v);
            if (g == "m" || g == "male" || g == "ប្រុស" || g == "boy") return "ប្រុស";
            if (g == "f" || g == "female" || g == "ស្រី" || g == "girl") return "ស្រី";
            return v;
        }

        private static IEnumerable<string> Lines(string text)
        {
            return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        /// <summary>"label: value" (also '：' and '='); a leading bullet or number ("1.", "-", "•") is dropped.</summary>
        private static bool Split(string line, out string label, out string value)
        {
            label = value = null;
            string t = line.Trim().TrimStart('-', '•', '*', '·', '>', ' ');
            int i = 0;
            while (i < t.Length && (char.IsDigit(t[i]) || (t[i] >= '០' && t[i] <= '៩'))) i++;
            if (i > 0 && i < t.Length && (t[i] == '.' || t[i] == ')')) t = t.Substring(i + 1).Trim();
            int sep = t.IndexOfAny(new[] { ':', '：', '=', '៖' });
            if (sep <= 0) return false;
            label = t.Substring(0, sep).Trim();
            value = t.Substring(sep + 1).Trim();
            return label.Length > 0;
        }

        private static string Squash(string text)
        {
            var sb = new StringBuilder();
            foreach (char ch in (text ?? "").ToLowerInvariant())
                if (!char.IsWhiteSpace(ch) && ch != '-' && ch != '_' && ch != '.' && ch != '(' && ch != ')'
                    && ch != '​' && ch != '‌' && ch != '‍' && ch != '﻿')
                    sb.Append(ch);
            return sb.ToString();
        }

        private static string CollapseSpaces(string text)
        {
            return string.Join(" ", (text ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        }

        private static string LatinDigits(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (char ch in text) sb.Append(ch >= '០' && ch <= '៩' ? (char)('0' + (ch - '០')) : ch);
            return sb.ToString();
        }
    }

    /// <summary>
    /// student-corrections.json and student-corrections.xlsx next to messages.json: every /update request students sent to
    /// the bot. The JSON file is the record (rewritten atomically on each change); the workbook is written again from it
    /// after each change, for the staff to check and apply the corrections. Thread-safe.
    /// </summary>
    public sealed class StudentCorrectionStore
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private readonly object _gate = new object();
        private readonly List<StudentCorrection> _items = new List<StudentCorrection>();
        private bool _loaded;

        public StudentCorrectionStore(string messagesPath)
        {
            string dir = Path.GetDirectoryName(messagesPath) ?? "";
            FilePath = Path.Combine(dir, "student-corrections.json");
            ExcelPath = Path.Combine(dir, "student-corrections.xlsx");
        }

        public string FilePath { get; private set; }
        public string ExcelPath { get; private set; }

        public int Count
        {
            get { lock (_gate) { EnsureLoaded(); return _items.Count; } }
        }

        public List<StudentCorrection> Items
        {
            get { lock (_gate) { EnsureLoaded(); return new List<StudentCorrection>(_items); } }
        }

        /// <summary>
        /// Saves the request (an edit of the same message replaces it) to the JSON file. Throws IOException /
        /// UnauthorizedAccessException when it cannot be written; the list in memory is then unchanged.
        /// </summary>
        public void Upsert(StudentCorrection c)
        {
            lock (_gate)
            {
                EnsureLoaded();
                var next = new List<StudentCorrection>(_items);
                int at = next.FindIndex(x => x.Key == c.Key);
                if (at >= 0) next[at] = c;
                else next.Add(c);
                WriteAtomic(FilePath, ToJson(next));
                _items.Clear();
                _items.AddRange(next);
            }
        }

        /// <summary>
        /// Adds the requests not saved yet (by <see cref="StudentCorrection.Key"/>) and saves the JSON file once: for the
        /// corrections of an imported chat export. A request saved already is kept as it is (it may be updated or rejected
        /// since). Returns how many were added. Throws IOException / UnauthorizedAccessException when the file cannot be
        /// written; the list in memory is then unchanged.
        /// </summary>
        public int AddMissing(IEnumerable<StudentCorrection> requests)
        {
            lock (_gate)
            {
                EnsureLoaded();
                var keys = new HashSet<string>(_items.Select(x => x.Key), StringComparer.Ordinal);
                List<StudentCorrection> added = requests.Where(c => c != null && keys.Add(c.Key)).ToList();
                if (added.Count == 0) return 0;
                var next = new List<StudentCorrection>(_items);
                next.AddRange(added);
                WriteAtomic(FilePath, ToJson(next));
                _items.Clear();
                _items.AddRange(next);
                return added.Count;
            }
        }

        /// <summary>
        /// Marks the request (by <see cref="StudentCorrection.Key"/>) updated or rejected, saves the JSON file and writes the
        /// workbook again. Returns why the workbook could not be written, or null. Throws IOException /
        /// UnauthorizedAccessException when the JSON file cannot be written.
        /// </summary>
        public string MarkDone(string key, string status, string note)
        {
            lock (_gate)
            {
                EnsureLoaded();
                StudentCorrection c = _items.FirstOrDefault(x => x.Key == key);
                if (c == null) return null;
                string oldStatus = c.Status, oldNote = c.DoneNote;
                DateTime? oldDone = c.DoneLocal;
                c.Status = status;
                c.DoneNote = note ?? "";
                c.DoneLocal = DateTime.Now;
                try
                {
                    WriteAtomic(FilePath, ToJson(_items));
                }
                catch
                {
                    c.Status = oldStatus;
                    c.DoneNote = oldNote;
                    c.DoneLocal = oldDone;
                    throw;
                }
            }
            try
            {
                WriteExcel();
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Writes student-corrections.xlsx again from every saved request. Throws IOException when the workbook is open in
        /// Excel (or cannot be written); the requests stay saved in the JSON file and are written the next time.
        /// </summary>
        public void WriteExcel()
        {
            List<StudentCorrection> items = Items;

            var sheet = new ReportSheet { Name = "Corrections", AutoFilter = true };
            sheet.TitleLines.Add("សំណើកែព័ត៌មាននិស្សិត តាម Telegram · Student information corrections sent by Telegram");
            sheet.TitleLines.Add("Updated " + DateTime.Now.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture)
                + " · " + items.Count + " request(s) · green = new value asked by the student, red = check it");
            sheet.Header.AddRange(new[]
            {
                "No", "Received", "Status", "NPIC-ID",
                "ឈ្មោះខ្មែរ ចាស់ (now)", "ឈ្មោះខ្មែរ ថ្មី (new)",
                "ឈ្មោះឡាតាំង ចាស់ (now)", "ឈ្មោះឡាតាំង ថ្មី (new)",
                "ភេទ ចាស់ (now)", "ភេទ ថ្មី (new)",
                "ថ្ងៃកំណើត ចាស់ (now)", "ថ្ងៃកំណើត ថ្មី (new)",
                "Phone", "Note", "Telegram sender", "Telegram username", "Telegram user ID", "Sent in", "Message"
            });
            sheet.Widths.AddRange(new double[] { 6, 17, 24, 16, 22, 22, 22, 22, 10, 10, 15, 15, 14, 26, 22, 18, 14, 20, 50 });

            int no = 0;
            foreach (StudentCorrection c in items)
            {
                no++;
                string status = c.Status == StudentCorrection.StatusUpdated ? "Updated " + Done(c)
                              : c.Status == StudentCorrection.StatusRejected ? "Rejected " + Done(c)
                              : string.IsNullOrWhiteSpace(c.StudentId) ? "No NPIC-ID"
                              : !c.StudentFound ? "ID not found" : c.DateOfBirthUnclear ? "Check date" : "New";
                var row = new object[]
                {
                    no, c.ReceivedLocal.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture), status, c.StudentId ?? "",
                    c.CurrentNameKh ?? "", c.NameKh ?? "",
                    c.CurrentNameEn ?? "", c.NameEn ?? "",
                    c.CurrentGender ?? "", c.Gender ?? "",
                    c.CurrentDateOfBirth ?? "", c.DateOfBirth ?? "",
                    c.Phone ?? "", c.Note ?? "", c.SenderName ?? "",
                    string.IsNullOrEmpty(c.SenderUsername) ? "" : "@" + c.SenderUsername,
                    c.SenderId.HasValue ? c.SenderId.Value.ToString(CultureInfo.InvariantCulture) : "",
                    string.IsNullOrEmpty(c.ChatTitle) ? "Private chat" : c.ChatTitle,
                    c.Text ?? ""
                };
                var styles = new ReportCell[row.Length];
                styles[0] = ReportCell.Number;
                styles[2] = c.Status == StudentCorrection.StatusUpdated ? ReportCell.Good
                          : c.Status == StudentCorrection.StatusRejected || status == "New" ? ReportCell.Text : ReportCell.Bad;
                styles[3] = c.StudentFound ? ReportCell.Bold : ReportCell.Bad;
                styles[5] = Changed(c.CurrentNameKh, c.NameKh) ? ReportCell.Good : ReportCell.Text;
                styles[7] = Changed(c.CurrentNameEn, c.NameEn) ? ReportCell.Good : ReportCell.Text;
                styles[9] = Changed(c.CurrentGender, c.Gender) ? ReportCell.Good : ReportCell.Text;
                styles[11] = c.DateOfBirthUnclear ? ReportCell.Bad : Changed(c.CurrentDateOfBirth, c.DateOfBirth) ? ReportCell.Good : ReportCell.Text;
                sheet.Add(row, styles);
            }

            // Second sheet: the latest request per student, as a student list (NPIC-ID, name_kh, …) ready to copy into it.
            var list = new ReportSheet { Name = "Corrected list" };
            list.TitleLines.Add("ព័ត៌មានដែលបានកែ (សំណើចុងក្រោយរបស់និស្សិតម្នាក់ៗ) · Corrected values, latest request per student");
            list.TitleLines.Add("Columns as in the student list: copy the rows you checked into it, then Refresh All Data (F5).");
            list.Header.AddRange(new[]
            {
                StudentColumns.StudentId, StudentColumns.NameKh, StudentColumns.NameEn, StudentColumns.Gender,
                StudentColumns.DateOfBirth, "Phone", "Received"
            });
            list.Widths.AddRange(new double[] { 18, 24, 24, 10, 15, 14, 17 });
            var latest = new Dictionary<string, StudentCorrection>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (StudentCorrection c in items)
            {
                if (string.IsNullOrWhiteSpace(c.StudentId) || c.Status == StudentCorrection.StatusRejected) continue;
                if (!latest.ContainsKey(c.StudentId)) order.Add(c.StudentId);
                latest[c.StudentId] = c;
            }
            foreach (string id in order)
            {
                StudentCorrection c = latest[id];
                list.Add(new object[]
                {
                    c.StudentId, Pick(c.NameKh, c.CurrentNameKh), Pick(c.NameEn, c.CurrentNameEn), Pick(c.Gender, c.CurrentGender),
                    Pick(c.DateOfBirth, c.CurrentDateOfBirth), c.Phone ?? "",
                    c.ReceivedLocal.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture)
                });
            }

            string dir = Path.GetDirectoryName(ExcelPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = ExcelPath + ".tmp";
            ReportExcelWriter.Write(tmp, new[] { sheet, list });
            try
            {
                if (File.Exists(ExcelPath)) File.Replace(tmp, ExcelPath, null);
                else File.Move(tmp, ExcelPath);
            }
            catch
            {
                try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        /// <summary>Fills the "now" values of the request from the student of the loaded list (null = not found).</summary>
        public static void FillCurrent(StudentCorrection c, Student s)
        {
            c.StudentFound = s != null;
            if (s == null) return;
            c.CurrentNameKh = s.NameKh ?? "";
            c.CurrentNameEn = s.NameEn ?? "";
            c.CurrentGender = s.Gender ?? "";
            c.CurrentDateOfBirth = s.DateOfBirth ?? "";
        }

        private static string Done(StudentCorrection c)
        {
            return c.DoneLocal.HasValue ? c.DoneLocal.Value.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture) : "";
        }

        private static string Pick(string asked, string now)
        {
            return string.IsNullOrWhiteSpace(asked) ? now ?? "" : asked;
        }

        private static bool Changed(string now, string asked)
        {
            return !string.IsNullOrWhiteSpace(asked)
                && !string.Equals((now ?? "").Trim(), asked.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        // ---------- JSON ----------

        private void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _items.Clear();
            if (!File.Exists(FilePath)) return;
            try
            {
                string text = File.ReadAllText(FilePath, Utf8NoBom);
                var array = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text) as object[];
                if (array == null) return;
                foreach (object o in array)
                {
                    StudentCorrection c = FromDict(o as Dictionary<string, object>);
                    if (c != null) _items.Add(c);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException
                                       || ex is InvalidOperationException)
            {
                // A damaged file is never overwritten with less: keep it aside, start a new one.
                try { File.Copy(FilePath, FilePath + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static Dictionary<string, object> ToDict(StudentCorrection c)
        {
            return new Dictionary<string, object>
            {
                { "chat_id", c.ChatId }, { "chat_title", c.ChatTitle ?? "" }, { "message_id", c.MessageId }, { "thread_id", c.ThreadId },
                { "sender_id", c.SenderId }, { "sender_name", c.SenderName ?? "" }, { "sender_username", c.SenderUsername ?? "" },
                { "received", c.ReceivedLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) },
                { "text", c.Text ?? "" }, { "student_id", c.StudentId ?? "" },
                { "name_kh", c.NameKh }, { "name_en", c.NameEn }, { "gender", c.Gender }, { "dob", c.DateOfBirth },
                { "dob_unclear", c.DateOfBirthUnclear }, { "phone", c.Phone }, { "note", c.Note },
                { "student_found", c.StudentFound },
                { "current_name_kh", c.CurrentNameKh }, { "current_name_en", c.CurrentNameEn },
                { "current_gender", c.CurrentGender }, { "current_dob", c.CurrentDateOfBirth },
                { "status", c.Status ?? "" }, { "done_note", c.DoneNote ?? "" },
                { "done", c.DoneLocal.HasValue ? c.DoneLocal.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) : null }
            };
        }

        private static StudentCorrection FromDict(Dictionary<string, object> d)
        {
            if (d == null) return null;
            long? chat = TelegramMessage.Json.Long(d, "chat_id"), message = TelegramMessage.Json.Long(d, "message_id");
            if (!chat.HasValue || !message.HasValue) return null;
            DateTime received, done;
            if (!DateTime.TryParseExact(TelegramMessage.Json.Str(d, "received"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out received))
                received = DateTime.MinValue;
            return new StudentCorrection
            {
                ChatId = chat.Value, MessageId = message.Value, ThreadId = TelegramMessage.Json.Long(d, "thread_id"), ChatTitle = TelegramMessage.Json.Str(d, "chat_title"),
                SenderId = TelegramMessage.Json.Long(d, "sender_id"), SenderName = TelegramMessage.Json.Str(d, "sender_name"),
                SenderUsername = TelegramMessage.Json.Str(d, "sender_username"), ReceivedLocal = received,
                Text = TelegramMessage.Json.Str(d, "text"), StudentId = TelegramMessage.Json.Str(d, "student_id"),
                NameKh = TelegramMessage.Json.Str(d, "name_kh"), NameEn = TelegramMessage.Json.Str(d, "name_en"),
                Gender = TelegramMessage.Json.Str(d, "gender"), DateOfBirth = TelegramMessage.Json.Str(d, "dob"),
                DateOfBirthUnclear = TelegramMessage.Json.Bool(d, "dob_unclear"), Phone = TelegramMessage.Json.Str(d, "phone"),
                Note = TelegramMessage.Json.Str(d, "note"), StudentFound = TelegramMessage.Json.Bool(d, "student_found"),
                CurrentNameKh = TelegramMessage.Json.Str(d, "current_name_kh"), CurrentNameEn = TelegramMessage.Json.Str(d, "current_name_en"),
                CurrentGender = TelegramMessage.Json.Str(d, "current_gender"), CurrentDateOfBirth = TelegramMessage.Json.Str(d, "current_dob"),
                Status = TelegramMessage.Json.Str(d, "status") ?? "", DoneNote = TelegramMessage.Json.Str(d, "done_note") ?? "",
                DoneLocal = DateTime.TryParseExact(TelegramMessage.Json.Str(d, "done"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out done) ? done : (DateTime?)null
            };
        }

        /// <summary>A JSON array with one request per line, so the file stays readable.</summary>
        private static string ToJson(List<StudentCorrection> items)
        {
            if (items.Count == 0) return "[]\r\n";
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var sb = new StringBuilder("[\r\n");
            for (int i = 0; i < items.Count; i++)
                sb.Append("  ").Append(ser.Serialize(ToDict(items[i]))).Append(i + 1 < items.Count ? ",\r\n" : "\r\n");
            return sb.Append("]\r\n").ToString();
        }

        private static void WriteAtomic(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                byte[] bytes = Utf8NoBom.GetBytes(text);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
