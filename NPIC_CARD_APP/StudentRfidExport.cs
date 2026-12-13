using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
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

        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }

        private static string FirstLine(string text)
        {
            text = (text ?? "").Trim();
            int cut = text.IndexOfAny(new[] { '\r', '\n' });
            return cut < 0 ? text : text.Substring(0, cut).Trim();
        }
    }
}
