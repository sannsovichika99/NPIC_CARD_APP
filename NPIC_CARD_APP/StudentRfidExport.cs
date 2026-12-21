using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows.Forms;
using System.Xml;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>What the students of an export were chosen by, written to the export history.</summary>
    internal sealed class StudentExportScope
    {
        /// <summary>Where the export was made: "Student List", "Dashboard · Loaded list", "Dashboard · All Excel files".</summary>
        public string Source = "";
        public string Faculty = "", Generation = "", Tag = "", Search = "";
    }

    /// <summary>
    /// Export → Student list with RFID (.xlsx)… of the Student List and the Student Dashboard: the students given, in that order,
    /// as a workbook (sheet "Students") with RFID, NPIC-ID, Name(Khmer), Name(English), Gender (Male / Female), DOB, StartDate
    /// and EndDate (sheet name, header and gender in English in any app language; the header on row 1, a filter on every
    /// column, every value as text so card numbers and NPIC-IDs keep their leading zeros). The RFID card number comes from
    /// the RFID file. Before saving, a SQL filter (<see cref="PdfSqlFilterForm.AskExport"/>) chooses which of them to export,
    /// with the RFID card number (RFID) and HasRfid as extra columns besides those of <see cref="GlobalDataFilter.Columns"/>
    /// (HasPhoto…, StartDate / EndDate):
    /// <c>RFID IS NOT NULL AND Female = true AND EndDate >= '2026-12-31'</c>.
    /// Each export is written to <see cref="StudentExportHistory"/> (student-export-history.csv), with its filter.
    /// </summary>
    internal static class StudentRfidExport
    {
        public static void Run(Control owner, AppSettings settings, IList<Student> students, StudentExportScope scope, string caption)
        {
            if (students == null || students.Count == 0) return;
            Form form = owner.FindForm();
            caption = Lang.T(caption);

            string rfidError = null;
            var rfidOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (RfidRecord r in RfidCardWriter.Load(RfidCardWriter.FilePath(settings)))
                {
                    string id = (r.StudentId ?? "").Trim(), uid = (r.RfidUid ?? "").Trim();
                    if (id.Length > 0 && uid.Length > 0) rfidOf[id] = uid;
                }
            }
            catch (Exception ex) when (IsFileError(ex) || ex is InvalidDataException || ex is XmlException) { rfidError = ex.Message; }
            Func<Student, string> rfidOfStudent = s =>
            {
                string uid, id = (s.StudentId ?? "").Trim();
                return id.Length > 0 && rfidOf.TryGetValue(id, out uid) ? uid : "";
            };

            // ---- Filter: a SQL condition on the students given (RFID IS NOT NULL AND Female = true…), "" = all ----
            List<SqlFilterColumn> computed = new GlobalDataFilter(settings).Columns(students);
            computed.Insert(0, new SqlFilterColumn("RFID", typeof(string), "The RFID card number in the RFID file (IS NULL = no card)", s => rfidOfStudent(s)));
            computed.Insert(1, new SqlFilterColumn("HasRfid", typeof(bool), "The RFID file has a card number for the student", s => rfidOfStudent(s).Length > 0));            string filter = PdfSqlFilterForm.AskExport(form, settings.StudentExportFilter, students, computed);
            if (filter == null) return;
            filter = filter.Trim();
            if (filter.Length > 0)
            {
                settings.StudentExportFilter = filter;   // offered again next time ("Export All" keeps the last one)
                try { settings.Save(); }
                catch (Exception ex) when (IsFileError(ex) || ex is InvalidOperationException) { }
                try { students = StudentSqlFilter.Apply(filter, students, computed); }
                catch (SqlFilterException ex)
                {
                    AppDialog.Show(form, ex.Message, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (students.Count == 0)
                {
                    AppDialog.Show(form, Lang.F("No student matches the filter:\n{0}", filter), caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }

            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = Lang.T("Excel workbook (*.xlsx)") + "|*.xlsx",
                Title = Lang.T("Export students"),
                FileName = "students-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture) + ".xlsx",
                OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(form) != DialogResult.OK) return;
                path = dlg.FileName;
            }

            // Sheet name, header and gender always in English (not translated), whatever the app's language.
            var sheet = new ReportSheet { Name = "Students", AutoFilter = true };
            sheet.Header.AddRange(new[] { "RFID", "NPIC-ID", "Name(Khmer)", "Name(English)", "Gender", "DOB", "StartDate", "EndDate" });
            sheet.Widths.AddRange(new double[] { 16, 14, 28, 28, 10, 14, 14, 14 });
            int withRfid = 0;
            foreach (Student s in students)
            {
                string uid = rfidOfStudent(s);
                if (uid.Length > 0) withRfid++;
                sheet.Add(new object[] { uid, (s.StudentId ?? "").Trim(), (s.NameKh ?? "").Trim(), (s.NameEn ?? "").Trim(), GenderText(s),
                    DateText(s.DateOfBirth), DateText(s.StartDate), EndDateText(s) });
            }

            Cursor old = owner.Cursor;
            try
            {
                owner.Cursor = Cursors.WaitCursor;
                ReportExcelWriter.Write(path, new List<ReportSheet> { sheet });
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(form, Lang.F("Could not save the file:\n\n{0}\n\nIf the file is open in Excel, close it and try again.", ex.Message),
                    caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally { owner.Cursor = old; }

            string message = Lang.F("{0} students are saved to:\n{1}", students.Count, path);
            if (rfidError != null) message += "\n\n" + Lang.F("The RFID file could not be read, so the RFID column is empty:\n{0}", FirstLine(rfidError));
            scope = scope ?? new StudentExportScope();
            try
            {
                StudentExportHistory.Add(new StudentExportRecord
                {
                    ExportedAt = DateTime.Now,
                    FilePath = path,
                    Students = students.Count,
                    WithRfid = withRfid,
                    Source = scope.Source ?? "",
                    Faculty = scope.Faculty ?? "",
                    Generation = scope.Generation ?? "",
                    Tag = scope.Tag ?? "",
                    Search = scope.Search ?? "",
                    Filter = filter,
                    User = Environment.UserName,
                    Computer = Environment.MachineName
                });
                message += "\n\n" + Lang.F("The export is written in the history:\n{0}", StudentExportHistory.FilePath);
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                message += "\n\n" + Lang.F("The export history could not be saved:\n{0}", FirstLine(ex.Message));
            }

            if (AppDialog.Show(form, message + "\n\n" + Lang.T("Open it now?"), caption,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex))
            {
                AppDialog.Show(form, Lang.T("Is Excel, or another program for .xlsx files, installed?"), caption,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        /// <summary>Male / Female in English in any app language (M / Male / ប្រុស, F / Female / ស្រី); any other value as it is in the list.</summary>
        private static string GenderText(Student s)
        {
            string g = KhmerText.Gender(s.Gender).Trim();
            if (g == "ប្រុស" || g == "ប") return "Male";
            if (g == "ស្រី" || g == "ស") return "Female";
            return (s.Gender ?? "").Trim();
        }

        /// <summary>A date (DOB, start date, end date) as the app shows dates (29-Nov-2026); a value that is not a date, as it is.</summary>
        private static string DateText(string value)
        {
            DateTime date;
            return KhmerText.TryParseDate(value, out date) ? AppDate.Format(date) : (value ?? "").Trim();
        }

        /// <summary>
        /// end_date as the app shows dates; when it is empty or not a date, start_date + 4 years (bachelor) or + 2 years
        /// (higher diploma) (<see cref="StudentDates.End"/>); otherwise the value as it is in the list.
        /// </summary>
        private static string EndDateText(Student s)
        {
            DateTime? end = StudentDates.End(s);
            return end.HasValue ? AppDate.Format(end.Value) : (s.ValidUntil ?? "").Trim();
        }

        internal static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }

        internal static string FirstLine(string text)
        {
            text = (text ?? "").Trim();
            int cut = text.IndexOfAny(new[] { '\r', '\n' });
            return cut < 0 ? text : text.Substring(0, cut).Trim();
        }
    }

    /// <summary>
    /// Export Lost Cards… (RFID Cards window; Export menu of the Student List and the Student Dashboard): the RFID cards that
    /// are blocked because they were reported lost (<see cref="RfidCardWriter.LoadLostCards"/>), for the gate and attendance
    /// systems to block too. An .xlsx workbook (sheet "LostCards") or a UTF-8 CSV file, chosen by the file type; the header is
    /// always in English and the card number is the first column, as in the Student list with RFID export:
    /// RFID, NPIC-ID, Name(Khmer), Name(English), LostAt (yyyy-MM-dd HH:mm:ss), NewRFID (the card the student got instead),
    /// Note, ReportedBy. A card an administrator saved again is no longer in the list.
    /// </summary>
    internal static class LostCardsExport
    {
        public const string MenuText = "Lost cards for the gate (.xlsx / .csv)…";
        public const string MenuTip = "Save the RFID cards reported lost, so the gate and attendance systems can block them";

        private static readonly string[] Header =
            { "RFID", "NPIC-ID", "Name(Khmer)", "Name(English)", "LostAt", "NewRFID", "Note", "ReportedBy" };

        public static void Run(Control owner, AppSettings settings)
        {
            Form form = owner.FindForm() ?? owner as Form;
            string caption = Lang.T("Export Lost Cards");
            string rfidPath = RfidCardWriter.FilePath(settings);
            string historyPath = RfidCardWriter.HistoryPath(rfidPath);

            List<LostCardRecord> cards;
            try { cards = RfidCardWriter.LoadLostCards(rfidPath); }
            catch (Exception ex) when (StudentRfidExport.IsFileError(ex))
            {
                AppDialog.Show(form, Lang.T("Could not read the RFID card history file:") + "\n" + historyPath + "\n\n" + ex.Message,
                    caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (cards.Count == 0)
            {
                AppDialog.Show(form, Lang.T("No RFID card has been reported lost, so there is nothing to export.") + "\n\n" +
                    Lang.T("A card is reported lost when it is replaced with the reason Lost."),
                    caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = Lang.T("Excel workbook (*.xlsx)") + "|*.xlsx|CSV UTF-8 (*.csv)|*.csv",
                Title = Lang.T("Export lost RFID cards"),
                FileName = "lost-cards-" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".xlsx",
                OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(form) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            if (SamePath(path, rfidPath) || SamePath(path, historyPath))
            {
                AppDialog.Show(form, Lang.T("That is the RFID file or its card history. Choose another file name for the export."),
                    caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Every value as text: card numbers and NPIC-IDs keep their leading zeros.
            var rows = cards.Select(c => (IList<string>)new List<string>
            {
                c.RfidUid ?? "", c.StudentId ?? "", c.NameKh ?? "", c.NameEn ?? "", c.LostAt ?? "", c.ReplacedBy ?? "",
                c.Note ?? "", c.ReportedBy ?? ""
            }).ToList();

            Cursor old = owner.Cursor;
            try
            {
                owner.Cursor = Cursors.WaitCursor;
                if (string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase))
                {
                    PrintHistory.WriteCsv(path, Header, rows);
                }
                else
                {
                    var sheet = new ReportSheet { Name = "LostCards", AutoFilter = true };
                    sheet.Header.AddRange(Header);
                    sheet.Widths.AddRange(new double[] { 16, 14, 28, 28, 20, 16, 30, 16 });
                    foreach (IList<string> row in rows) sheet.Add(row.Cast<object>().ToArray());
                    ReportExcelWriter.Write(path, new List<ReportSheet> { sheet });
                }
            }
            catch (Exception ex) when (StudentRfidExport.IsFileError(ex))
            {
                AppDialog.Show(form, Lang.F("Could not save the file:\n\n{0}\n\nIf the file is open in Excel, close it and try again.", ex.Message),
                    caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally { owner.Cursor = old; }

            string message = Lang.F("{0} lost card(s) are saved to:\n{1}", cards.Count, path) + "\n\n" +
                             Lang.T("Import this list into the gate system so these cards stop working there too.");
            if (AppDialog.Show(form, message + "\n\n" + Lang.T("Open it now?"), caption,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || StudentRfidExport.IsFileError(ex))
            {
                AppDialog.Show(form, Lang.T("Could not open the file:") + " " + StudentRfidExport.FirstLine(ex.Message), caption,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception ex) when (StudentRfidExport.IsFileError(ex)) { return false; }
        }
    }
}
