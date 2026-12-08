using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
    /// <summary>
    /// Report menu → Student Groups by File: one line per workbook of the Excel Files folder (and "All files", where an NPIC-ID
    /// already in an earlier file counts once, like Load All Students), with its counts. A separate window, not modal: the main
    /// window stays usable while it is open (one at a time, see MainForm.ShowStudentGroups). Double-click a file, press Enter or
    /// click View Students… to open its student list in a window of its own (<see cref="StudentListForm"/>, the second file
    /// of this class, also not modal): copy Phone / Name (English) / NPIC-ID, tick Contacted, Photo ready and Complete, write a note.
    /// A card saved in the RFID file (RFID tab) updates the page and the open list at once.
    /// The phone is the first column whose header names a phone: Phone, Phone Number, Tel, Mobile, Contact, ទូរស័ព្ទ…
    /// The checks and notes are saved in student-contacts.csv (<see cref="ContactLog"/>).
    /// The Find box takes an NPIC-ID, or the RFID card number a reader types when a card is tapped (rfid-cards.csv,
    /// <see cref="RfidCardWriter"/>): Enter opens the student's list with the student selected.
    /// </summary>
    internal sealed partial class StudentGroupsForm : ModalForm
    {
        private static readonly Color Accent     = Theme.Accent;
        private static readonly Color AccentSoft = Theme.AccentSoft;
        private static readonly Color AppBack    = Theme.AppBack;
        private static readonly Color Surface    = Theme.Surface;
        private static readonly Color SurfaceAlt = Theme.SurfaceAlt;
        private static readonly Color GridLine   = Theme.GridLine;
        private static readonly Color TextMain   = Theme.TextMain;
        private static readonly Color TextMuted  = Theme.TextSoft;
        private static readonly Color Warning    = Theme.Warning;
        private static readonly Color Success    = Theme.Success;
        private static readonly Color Danger     = Theme.Danger;
        private static readonly Font BoldFont = new Font(CardFonts.UI, 9f, FontStyle.Bold);

        /// <summary>Squashed headers (see <see cref="StudentColumns.Squash"/>) that hold a phone number.</summary>
        private static readonly HashSet<string> PhoneHeaders = new HashSet<string>(StringComparer.Ordinal)
        {
            "phone", "phonenumber", "phoneno", "phonenum", "tel", "telephone", "telno", "mobile", "mobilephone", "mobilenumber",
            "mobileno", "cellphone", "contact", "contactnumber", "contactno", "telegram"
        };

        /// <summary>The check boxes of the student list that are saved in <see cref="ContactLog"/>.</summary>
        private enum Flag { Contacted, PhotoReady, Complete }

        // ===================== Data =====================
        /// <summary>One student of a workbook.</summary>
        private sealed class Entry
        {
            public Student Student;
            public string File;    // workbook name
            public string Phone;   // "" when the workbook has no phone column or the cell is blank
            public bool HasPhoto;  // the photo folder has {NPIC-ID}.jpg / .jpeg / .png / .bmp
            public string Rfid;    // the card number saved in the RFID file, "" when no card is saved yet
            public string Id { get { return (Student.StudentId ?? "").Trim(); } }
        }

        /// <summary>One line of the group list: a workbook, or every workbook together.</summary>
        private sealed class Group
        {
            public string Name, Path;
            public bool IsTotal;
            public string Error;              // could not be read
            public string PhoneColumn;        // header of the phone column, null when there is none
            public List<Entry> Students = new List<Entry>();
            public int WithPhone { get { return Students.Count(e => e.Phone.Length > 0); } }
            public int WithoutPhoto { get { return Students.Count(e => !e.HasPhoto); } }
        }

        private readonly AppSettings _settings;
        private string _folder, _photoFolder;
        private List<Group> _groups = new List<Group>();
        private int _duplicates;
        /// <summary>Contacted / Photo ready checks and note by NPIC-ID (<see cref="ContactLog"/>, student-contacts.csv).</summary>
        private Dictionary<string, ContactRecord> _contacts = new Dictionary<string, ContactRecord>(StringComparer.OrdinalIgnoreCase);
        private string _contactError;   // student-contacts.csv could not be read
        private string _rfidError;      // the RFID file could not be read

        // ===================== UI =====================
        private readonly TextBox _txtFind;
        private readonly DataGridView _groupGrid;
        private readonly Label _lblEmpty, _lblStatus;
        private readonly Button _btnView;

        public StudentGroupsForm(AppSettings settings)
        {
            _settings = settings;
            Text = "Student Groups by File";
            Subtitle = "Every Excel file with its students: double-click one to open its list";
            Glyph = Theme.IcoGroup;
            DimOwner = false;   // no dimmed overlay over the main window while this page is open
            // A window of its own (opened with Show, see MainForm.ShowStudentGroups): on the taskbar, so the main window can
            // come in front of it and back (Alt+Tab), e.g. to save RFID cards while the page stays open.
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterParent;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(960, work.Width), Math.Min(640, work.Height));
            MinimumSize = new Size(Math.Min(720, work.Width), Math.Min(440, work.Height));
            BackColor = AppBack;
            KeyPreview = true;
            var tip = new ToolTip();

            // ---- Toolbar: find a student by NPIC-ID or RFID card, Refresh ----
            _txtFind = new TextBox { Width = 260, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 5, 6, 0) };
            _txtFind.HandleCreated += (s, e) => Lang.SetCueBanner(_txtFind, "Find NPIC-ID or tap RFID card…  (Ctrl+F)");
            tip.SetTip(_txtFind, "Type an NPIC-ID or tap a student's RFID card on the reader, then press Enter: " +
                                 "the student list opens with the student selected");
            Button btnFind = ModalUi.ToolButton("Find", (s, e) => FindStudent());
            tip.SetTip(btnFind, "Find the student with this NPIC-ID or RFID card (Enter)");

            var toolbar = ModalUi.Toolbar();
            Button btnRefresh = ModalUi.ToolButton("Refresh", (s, e) => Reload());
            toolbar.Controls.Add(_txtFind);
            toolbar.Controls.Add(btnFind);
            toolbar.Controls.Add(btnRefresh);
            toolbar.Controls.Add(new Label
            {
                Text = "Double-click a file, or press Enter, to see its students", AutoSize = true, ForeColor = TextMuted,
                Margin = new Padding(8, 8, 0, 0)
            });
            tip.SetTip(btnRefresh, "Read the Excel files again (F5)");

            // ---- Groups: one line per Excel file ----
            _groupGrid = NewGrid();
            _groupGrid.MultiSelect = false;
            _groupGrid.CellFormatting += FormatGroupCell;
            _groupGrid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ShowStudentList(); };
            _groupGrid.SelectionChanged += (s, e) => UpdateViewButton();
            _groupGrid.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter || e.Modifiers != Keys.None) return;
                e.Handled = e.SuppressKeyPress = true;   // Enter opens the list instead of moving down a line
                ShowStudentList();
            };
            _groupGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Group", HeaderText = Lang.T("Excel file"), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 160
            });
            AddNumberColumn(_groupGrid, "Students", Lang.T("Students"), 82);
            AddNumberColumn(_groupGrid, "Phones", Lang.T("With phone"), 92);
            AddNumberColumn(_groupGrid, "NoPhoto", Lang.T("No photo"), 82);
            AddNumberColumn(_groupGrid, "Contacted", Lang.T("Contacted"), 86);
            AddNumberColumn(_groupGrid, "PhotoReady", Lang.T("Photo ready"), 92);
            AddNumberColumn(_groupGrid, "Complete", Lang.T("Complete"), 86);
            foreach (DataGridViewColumn c in _groupGrid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            _lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextMuted, BackColor = Surface,
                Visible = false, UseMnemonic = false
            };
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
            host.Controls.Add(_groupGrid);
            host.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 10), BackColor = AppBack };
            body.Controls.Add(host);

            // ---- Status + footer ----
            _lblStatus = new Label { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblStatus);

            var footer = ModalUi.Footer();
            _btnView = ModalUi.Button("View Students…", PillKind.Primary, (s, e) => ShowStudentList());
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            Button btnFolder = ModalUi.Button("Show Excel Folder", PillKind.Secondary, (s, e) => OpenExcelFolder());
            footer.Controls.Add(_btnView);
            footer.Controls.Add(btnClose);
            footer.Controls.Add(btnFolder);   // right to left: Show Excel Folder | Close | View Students…
            tip.SetTip(_btnView, "Open the students of the selected file: copy their phone, name or NPIC-ID, tick who you contacted (Enter)");
            tip.SetTip(btnFolder, "Open the Excel folder this page reads in Windows Explorer");

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(body);
            Controls.Add(toolbar);
            Controls.Add(_lblStatus);
            Controls.Add(footer);

            Reload();

            // A card saved (or removed) in the RFID file updates the RFID numbers and the Complete locks at once.
            RfidCardWriter.Saved += OnRfidSaved;
            FormClosed += (s, e) => RfidCardWriter.Saved -= OnRfidSaved;
        }

        /// <summary>The student list window open over this page (see <see cref="OpenList"/>): told when the RFID numbers change.</summary>
        private StudentListForm _openList;

        /// <summary>The RFID file was written (any thread): read the card numbers again on the UI thread.</summary>
        private void OnRfidSaved(object sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;   // read in full when the page opens anyway
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(() => OnRfidSaved(sender, e))); }
                catch (InvalidOperationException) { /* the page closed meanwhile */ }
                return;
            }
            RefreshRfids();
        }

        /// <summary>
        /// Reads only the RFID file again and puts each student's card number in place (the same entries are in their file
        /// and in All files), then updates the status and the open student list: its Complete boxes lock and unlock.
        /// </summary>
        private void RefreshRfids()
        {
            Dictionary<string, string> rfids = LoadRfids();
            foreach (Entry e in _groups.Where(g => !g.IsTotal).SelectMany(g => g.Students))
            {
                string uid;
                e.Rfid = e.Id.Length > 0 && rfids.TryGetValue(e.Id, out uid) ? uid : "";
            }
            UpdateStatus();
            if (OpenList != null) OpenList.RfidsChanged();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            FitHeaders(_groupGrid);   // after the window is translated: Khmer headers are longer
            if (_groupGrid.Rows.Count > 0) _groupGrid.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F5: Reload(); return true;
                case Keys.Control | Keys.F: _txtFind.Focus(); _txtFind.SelectAll(); return true;
                case Keys.Enter:
                    // An RFID reader types the card number and then Enter, like a keyboard.
                    if (!_txtFind.Focused) break;
                    FindStudent();
                    return true;
                case Keys.Escape:
                    // First Esc clears the Find box, the next one closes the page.
                    if (_txtFind.Focused && _txtFind.TextLength > 0) _txtFind.Clear();
                    else Close();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ===================== Reading =====================
        /// <summary>Reads every workbook of the Excel folder again (Refresh / F5); the selected file stays selected.</summary>
        private void Reload()
        {
            Group current = SelectedGroup;
            string keep = current == null ? null : current.IsTotal ? "" : current.Name;
            // An open student list shows the students read before: it is opened again on the new ones, with its search.
            StudentListForm list = OpenList;
            string listKeep = list == null ? null : list.Group.IsTotal ? "" : list.Group.Name;
            string listSearch = list == null ? null : list.SearchText;
            Cursor = Cursors.WaitCursor;
            try { Read(); }
            finally { Cursor = Cursors.Default; }
            FillGroups(keep);

            if (list == null) return;
            Group again = _groups.FirstOrDefault(g => listKeep.Length == 0 ? g.IsTotal
                                                      : !g.IsTotal && string.Equals(g.Name, listKeep, StringComparison.OrdinalIgnoreCase));
            if (again != null && again.Error == null && _groups.Count > 1) OpenStudentList(again, listSearch, null);
            else list.Close();   // the file is gone or cannot be read any more
        }

        private void Read()
        {
            _folder = StudentFilesForm.ResolveFolder(_settings, StudentFileKind.Excel);
            _photoFolder = (_settings.PhotoFolder ?? "").Trim();
            _contactError = null;
            try { _contacts = ContactLog.Load(); }
            catch (Exception ex) when (IsFileError(ex))
            {
                _contacts = new Dictionary<string, ContactRecord>(StringComparer.OrdinalIgnoreCase);
                _contactError = ex.Message;
            }
            _groups = new List<Group>();
            _duplicates = 0;
            HashSet<string> photos = StudentReportForm.PhotoIds(_photoFolder);
            Dictionary<string, string> rfids = LoadRfids();

            foreach (string path in ExcelFiles(_folder))
            {
                var g = new Group { Path = path, Name = Path.GetFileName(path) };
                _groups.Add(g);
                List<Student> students;
                try { students = ExcelStudentLoader.Load(path); }
                catch (Exception ex) when (IsReadError(ex))
                {
                    g.Error = string.Equals(Path.GetExtension(path), ".xls", StringComparison.OrdinalIgnoreCase)
                        ? Lang.T("Old .xls format: save it as .xlsx")
                        : Lang.F("Cannot read: {0}", FirstLine(ex.Message));
                    continue;
                }
                g.PhoneColumn = PhoneColumn(students);
                foreach (Student s in students)
                {
                    string phone = g.PhoneColumn == null ? "" : FormatPhones(s.Column(g.PhoneColumn));
                    string id = (s.StudentId ?? "").Trim();
                    string uid;
                    g.Students.Add(new Entry
                    {
                        Student = s, File = g.Name, Phone = phone, HasPhoto = id.Length > 0 && photos.Contains(id),
                        Rfid = id.Length > 0 && rfids.TryGetValue(id, out uid) ? uid : ""
                    });
                }
            }

            // All files: every student once, in file order (an NPIC-ID already in an earlier file counts once).
            var all = new Group { Name = Lang.T("All files"), IsTotal = true };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry e in _groups.SelectMany(g => g.Students))
            {
                string id = (e.Student.StudentId ?? "").Trim();
                if (id.Length > 0 && !seen.Add(id)) { _duplicates++; continue; }
                all.Students.Add(e);
            }
            _groups.Add(all);
        }

        /// <summary>The saved RFID card number by NPIC-ID (the RFID file of the RFID tab); empty when it cannot be read.</summary>
        private Dictionary<string, string> LoadRfids()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _rfidError = null;
            try
            {
                foreach (RfidRecord r in RfidCardWriter.Load(RfidCardWriter.FilePath(_settings)))
                {
                    string id = (r.StudentId ?? "").Trim(), uid = (r.RfidUid ?? "").Trim();
                    if (id.Length > 0 && uid.Length > 0) map[id] = uid;
                }
            }
            catch (Exception ex) when (IsReadError(ex)) { _rfidError = ex.Message; }
            return map;
        }

        /// <summary>
        /// A phone cell in one style: each number as <see cref="FormatPhone"/>, several numbers in one cell
        /// ("012345678 / 098765432", "…, …", one per line) joined with " / ".
        /// </summary>
        internal static string FormatPhones(string cell)
        {
            string[] parts = (cell ?? "").Split(new[] { '/', ',', ';', '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(" / ", parts.Select(FormatPhone).Where(p => p.Length > 0));
        }

        /// <summary>
        /// One Cambodian phone number in local style, grouped 3-3-3 or 3-3-4: "012 345 678", "096 123 4567".
        /// +855 / 855 becomes 0, and the 0 that Excel drops from a number cell is put back ("12345678" → "012 345 678").
        /// Anything else (letters, a foreign number, too short or long) is kept as it was typed.
        /// </summary>
        internal static string FormatPhone(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || text.Any(ch => !char.IsDigit(ch) && " +-(). ".IndexOf(ch) < 0)) return text;
            if (text.IndexOf('.') >= 0 && !text.EndsWith(".0", StringComparison.Ordinal)) return text;   // "12.5" is not a phone
            if (text.EndsWith(".0", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 2);  // Excel number "12345678.0"

            string digits = new string(text.Where(char.IsDigit).ToArray());
            if (digits.StartsWith("855", StringComparison.Ordinal) && digits.Length >= 11)
                digits = digits.Substring(3);                                   // +855 12 345 678 → 12345678
            if (!digits.StartsWith("0", StringComparison.Ordinal) && (digits.Length == 8 || digits.Length == 9))
                digits = "0" + digits;                                          // the 0 Excel dropped
            else if (digits.StartsWith("00", StringComparison.Ordinal))
                return text;                                                    // international call prefix: leave it

            // 9 digits → 0XX XXX XXX, 10 digits → 0XX XXX XXXX
            if (digits.Length != 9 && digits.Length != 10) return text;
            return digits.Substring(0, 3) + " " + digits.Substring(3, 3) + " " + digits.Substring(6);
        }

        /// <summary>The header of the first column that names a phone (Phone, Tel, Mobile, ទូរស័ព្ទ…), or null.</summary>
        private static string PhoneColumn(List<Student> students)
        {
            Student first = students.FirstOrDefault();
            if (first == null) return null;
            foreach (string header in first.Columns.Keys)
                if (IsPhoneHeader(header)) return header;
            return null;
        }

        /// <summary>
        /// The student's phone as this page shows it: the first column whose header names a phone, formatted
        /// (<see cref="FormatPhones"/>); "" when the list has no phone column or the cell is blank. Used by the Student Dashboard.
        /// </summary>
        internal static string PhoneOf(Student s)
        {
            if (s == null) return "";
            foreach (KeyValuePair<string, string> c in s.Columns)
                if (IsPhoneHeader(c.Key)) return FormatPhones(c.Value);
            return "";
        }

        /// <summary>True when the student's list has a phone column (Phone, Tel, Mobile…), blank or not.</summary>
        internal static bool HasPhoneColumn(Student s)
        {
            return s != null && s.Columns.Keys.Any(IsPhoneHeader);
        }

        /// <summary>True for a header that names a phone column: Phone, Phone Number, Tel, Mobile, Contact, ទូរស័ព្ទ…</summary>
        internal static bool IsPhoneHeader(string header)
        {
            string key = StudentColumns.Squash(header);
            return PhoneHeaders.Contains(key) || key.Contains("phone") || (header ?? "").Contains("ទូរស័ព្ទ");
        }

        /// <summary>The workbooks of the Excel Files folder (.xlsx / .xlsm / .xls, not Excel's ~$ lock files), by name.</summary>
        private static List<string> ExcelFiles(string folder)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
            try { list.AddRange(Directory.GetFiles(folder).Where(StudentFileKind.Excel.Matches)); }
            catch (Exception ex) when (IsFileError(ex)) { return list; }
            list.Sort((a, b) => StudentReportForm.NaturalCompare(Path.GetFileName(a), Path.GetFileName(b)));
            return list;
        }

        // ===================== View =====================
        private Group SelectedGroup
        {
            get { return _groupGrid.CurrentRow == null ? null : _groupGrid.CurrentRow.Tag as Group; }
        }

        /// <summary>Fills the group list and selects the file named <paramref name="keep"/> ("" = All files, null = the first file).</summary>
        private void FillGroups(string keep)
        {
            _groupGrid.Rows.Clear();
            int select = 0;
            foreach (Group g in _groups)
            {
                int i = _groupGrid.Rows.Add(g.Name, g.Students.Count, g.WithPhone, g.WithoutPhoto, ContactedCount(g), PhotoReadyCount(g),
                                           CompleteCount(g));
                DataGridViewRow row = _groupGrid.Rows[i];
                row.Tag = g;
                if (g.IsTotal)
                {
                    row.DefaultCellStyle.Font = BoldFont;
                    row.DefaultCellStyle.BackColor = AccentSoft;
                }
                if (g.Error != null) row.Cells["Group"].ToolTipText = g.Error;
                else if (!g.IsTotal)
                    row.Cells["Phones"].ToolTipText = g.PhoneColumn == null
                        ? Lang.T("No phone column (Phone, Tel, Mobile…) in this file")
                        : Lang.F("Phone column: {0}", g.PhoneColumn);
                if (keep != null && (keep.Length == 0 ? g.IsTotal : !g.IsTotal && string.Equals(g.Name, keep, StringComparison.OrdinalIgnoreCase)))
                    select = i;
            }
            if (_groupGrid.Rows.Count > 0) _groupGrid.CurrentCell = _groupGrid.Rows[select].Cells[0];

            bool none = _groups.Count <= 1;   // only the "All files" line
            _lblEmpty.Visible = none;
            _lblEmpty.Text = _folder == null
                ? Lang.T("No Excel folder is chosen yet.\nOpen Data → Excel Files… and pick the folder with your student workbooks.")
                : Lang.F("There are no Excel files in {0}.", _folder);
            UpdateViewButton();
            UpdateStatus();
        }

        private void UpdateViewButton()
        {
            Group g = SelectedGroup;
            _btnView.Enabled = g != null && g.Error == null && _groups.Count > 1;
        }

        /// <summary>The counts that the checks change, after the student list changed them.</summary>
        private void UpdateGroupCounts()
        {
            foreach (DataGridViewRow row in _groupGrid.Rows)
            {
                var g = row.Tag as Group;
                if (g == null) continue;
                row.Cells["Contacted"].Value = ContactedCount(g);
                row.Cells["PhotoReady"].Value = PhotoReadyCount(g);
                row.Cells["Complete"].Value = CompleteCount(g);
            }
        }

        private void UpdateStatus()
        {
            List<Group> files = _groups.Where(g => !g.IsTotal).ToList();
            int read = files.Count(g => g.Error == null), failed = files.Count - read;
            int noPhone = files.Count(g => g.Error == null && g.PhoneColumn == null);
            var parts = new List<string> { Lang.F("{0} Excel file(s) read", read) };
            if (failed > 0) parts.Add(Lang.F("{0} cannot be read (left out)", failed));
            if (noPhone > 0) parts.Add(Lang.F("{0} file(s) have no phone column", noPhone));
            if (_duplicates > 0) parts.Add(Lang.F("{0} already in an earlier file (counted once)", _duplicates));
            Group all = _groups.LastOrDefault();
            if (all != null) parts.Add(Lang.F("{0} of {1} contacted", ContactedCount(all).ToString("N0"), all.Students.Count.ToString("N0")));
            if (all != null) parts.Add(Lang.F("{0} photo(s) ready", PhotoReadyCount(all).ToString("N0")));
            if (all != null) parts.Add(Lang.F("{0} of {1} complete", CompleteCount(all).ToString("N0"), all.Students.Count.ToString("N0")));
            if (_contactError != null) parts.Add(Lang.F("Cannot read the contact list: {0}", FirstLine(_contactError)));
            if (_rfidError != null) parts.Add(Lang.F("Cannot read the RFID file: {0}", FirstLine(_rfidError)));
            string photo = string.IsNullOrEmpty(_photoFolder) ? Lang.T("No photo folder is chosen (Card → Photo Folder…)")
                         : Directory.Exists(_photoFolder) ? Lang.F("Photo folder: {0}", _photoFolder)
                         : Lang.F("Photo folder not found: {0}", _photoFolder);
            _lblStatus.Text = string.Join("   ·   ", parts) + "\n" + Lang.F("Excel folder: {0}", _folder ?? Lang.T("(none)")) + "   ·   " + photo;
            _lblStatus.ForeColor = TextMuted;
        }

        private void FormatGroupCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var g = _groupGrid.Rows[e.RowIndex].Tag as Group;
            if (g == null) return;
            string col = _groupGrid.Columns[e.ColumnIndex].Name;
            if (g.Error != null) e.CellStyle.ForeColor = Warning;
            else if (col == "Phones" && !g.IsTotal)
                e.CellStyle.ForeColor = g.PhoneColumn == null ? Warning : g.WithPhone == g.Students.Count ? Success : TextMain;
            else if (col == "NoPhoto")
                e.CellStyle.ForeColor = g.WithoutPhoto == 0 ? Success : Danger;
            else if (col == "PhotoReady" || col == "Contacted" || col == "Complete")
            {
                int done = col == "Contacted" ? ContactedCount(g) : col == "Complete" ? CompleteCount(g) : PhotoReadyCount(g);
                e.CellStyle.ForeColor = g.Students.Count > 0 && done == g.Students.Count ? Success : done > 0 ? Accent : TextMuted;
            }
        }

        // ===================== Student list window =====================
        /// <summary>View Students… / double-click / Enter: the students of the selected file in their own window.</summary>
        private void ShowStudentList()
        {
            OpenStudentList(SelectedGroup, null, null);
        }

        /// <summary>The student list window open over this page, or null.</summary>
        private StudentListForm OpenList
        {
            get { return _openList != null && !_openList.IsDisposed ? _openList : null; }
        }

        /// <summary>
        /// The students of <paramref name="g"/> in their window, searched for <paramref name="search"/> with
        /// <paramref name="select"/> selected. Not modal: the main window (the RFID tab…) and this page stay usable. One list
        /// at a time: the same file brings its window to the front, another file takes its place (and its size and spot).
        /// </summary>
        private void OpenStudentList(Group g, string search, Entry select)
        {
            if (g == null || _groups.Count <= 1) return;
            if (g.Error != null)
            {
                AppDialog.Show(this, g.Name + "\n\n" + g.Error, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            StudentListForm open = OpenList;
            if (open != null && open.Group == g)
            {
                open.ShowEntry(search, select);
                return;
            }
            Rectangle? spot = open != null && open.WindowState == FormWindowState.Normal ? open.Bounds : (Rectangle?)null;
            if (open != null) open.Close();

            var form = new StudentListForm(this, g, search, select);
            if (spot.HasValue)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Bounds = spot.Value;
            }
            else PlaceOver(form, this);
            form.FormClosed += (s, e) =>
            {
                if (_openList == form) _openList = null;
                if (IsDisposed) return;
                UpdateGroupCounts();
                UpdateStatus();
            };
            _openList = form;
            form.Show(this);   // owned: stays above this page, closes with it
        }

        /// <summary>
        /// Centres <paramref name="form"/> over <paramref name="over"/> (a window shown with Show, where CenterParent does not
        /// apply), kept inside the screen's working area.
        /// </summary>
        internal static void PlaceOver(Form form, Form over)
        {
            Rectangle area = over != null && over.Visible && over.WindowState != FormWindowState.Minimized
                ? over.Bounds : Screen.FromPoint(Cursor.Position).WorkingArea;
            Rectangle work = Screen.FromRectangle(area).WorkingArea;
            int x = area.X + (area.Width - form.Width) / 2, y = area.Y + (area.Height - form.Height) / 2;
            x = Math.Max(work.Left, Math.Min(x, work.Right - form.Width));
            y = Math.Max(work.Top, Math.Min(y, work.Bottom - form.Height));
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(x, y);
        }

        // ===================== Find by NPIC-ID / RFID card =====================
        /// <summary>
        /// Find / Enter in the Find box: the students whose NPIC-ID or saved RFID card number is the text typed (or, when none is,
        /// contains it). Found in one file → that file's list opens; in several → All files. The found student is selected.
        /// </summary>
        private void FindStudent()
        {
            string q = _txtFind.Text.Trim();
            if (q.Length == 0 || _groups.Count <= 1) { _txtFind.Focus(); return; }

            List<Entry> found = FindEntries(q);
            if (found.Count == 0)
            {
                System.Media.SystemSounds.Beep.Play();
                _lblStatus.Text = Lang.F("No student found with NPIC-ID or RFID card “{0}”.", q);
                _lblStatus.ForeColor = Warning;
                _txtFind.Focus();
                _txtFind.SelectAll();   // the next card tapped replaces it
                return;
            }

            List<string> files = found.Select(e => e.File).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Group g = files.Count == 1
                ? _groups.FirstOrDefault(x => !x.IsTotal && string.Equals(x.Name, files[0], StringComparison.OrdinalIgnoreCase))
                : _groups.FirstOrDefault(x => x.IsTotal);
            Entry first = found[0];
            if (g != null && g.IsTotal) first = g.Students.FirstOrDefault(found.Contains) ?? g.Students.FirstOrDefault(e => SameId(e, first)) ?? first;
            SelectGroupRow(g);

            // One student: search the list for the NPIC-ID (also right when the card number was typed); several: the text typed.
            bool one = found.Select(e => e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1 && first.Id.Length > 0;
            // The list window comes to the front with the student selected; the Find box keeps the text, selected, so the
            // next card tapped here replaces it.
            _txtFind.SelectAll();
            OpenStudentList(g, one ? first.Id : q, first);
        }

        /// <summary>Exact NPIC-ID / RFID matches first; when there are none, the ones that contain the text.</summary>
        private List<Entry> FindEntries(string q)
        {
            string card = CardKey(q);
            List<Entry> files = _groups.Where(g => !g.IsTotal).SelectMany(g => g.Students).ToList();
            List<Entry> exact = files.Where(e => (e.Id.Length > 0 && string.Equals(e.Id, q, StringComparison.OrdinalIgnoreCase)) ||
                                                 (card.Length > 0 && CardKey(e.Rfid) == card)).ToList();
            if (exact.Count > 0) return exact;
            return files.Where(e => (e.Id.Length > 0 && e.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                                    (card.Length >= 4 && CardKey(e.Rfid).Contains(card))).ToList();
        }

        /// <summary>A card number to compare: letters and digits only, upper case ("04:a1 B2" → "04A1B2").</summary>
        private static string CardKey(string uid)
        {
            return new string((uid ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        private static bool SameId(Entry a, Entry b)
        {
            return a.Id.Length > 0 && string.Equals(a.Id, b.Id, StringComparison.OrdinalIgnoreCase);
        }

        private void SelectGroupRow(Group g)
        {
            foreach (DataGridViewRow row in _groupGrid.Rows)
                if (row.Tag == g) { _groupGrid.CurrentCell = row.Cells[0]; return; }
        }

        // ===================== Contacts (saved checks and notes) =====================
        private ContactRecord ContactOf(Entry e)
        {
            ContactRecord c;
            return e.Id.Length > 0 && _contacts.TryGetValue(e.Id, out c) ? c : null;
        }

        private bool IsContacted(Entry e)
        {
            ContactRecord c = ContactOf(e);
            return c != null && c.Contacted;
        }

        private int ContactedCount(Group g) { return g.Students.Count(IsContacted); }

        /// <summary>Ready when the photo is in the photo folder (HasPhoto), or when the box was ticked by hand.</summary>
        private bool IsPhotoReady(Entry e)
        {
            if (e.HasPhoto) return true;
            ContactRecord c = ContactOf(e);
            return c != null && c.PhotoReady;
        }

        private int PhotoReadyCount(Group g) { return g.Students.Count(IsPhotoReady); }

        /// <summary>Complete: ticked by hand when everything for the student is done.</summary>
        private bool IsComplete(Entry e)
        {
            ContactRecord c = ContactOf(e);
            return c != null && c.Complete;
        }

        /// <summary>Complete can be ticked only once the student is Contacted and Photo ready, and has an RFID card saved.</summary>
        private bool CanComplete(Entry e) { return StaysComplete(e) && HasRfid(e); }

        /// <summary>
        /// A ticked Complete is cleared when Contacted or Photo ready is cleared. The RFID card is checked only when Complete is
        /// ticked: an RFID file that cannot be read (or a card removed later) never clears the Complete checks already made.
        /// </summary>
        private bool StaysComplete(Entry e) { return e.Id.Length > 0 && IsContacted(e) && IsPhotoReady(e); }

        /// <summary>The student's RFID card number is saved in the RFID file (RFID tab).</summary>
        private static bool HasRfid(Entry e) { return !string.IsNullOrEmpty(e.Rfid); }

        private int CompleteCount(Group g) { return g.Students.Count(IsComplete); }

        /// <summary>The record of a student, made when there is none yet (the student must have an NPIC-ID).</summary>
        private ContactRecord RecordOf(Entry e)
        {
            ContactRecord c = ContactOf(e);
            if (c == null) _contacts[e.Id] = c = new ContactRecord { StudentId = e.Id };
            return c;
        }

        /// <summary>
        /// Ticks or clears Contacted / Photo ready / Complete for the students and saves. The students must have an NPIC-ID, and for
        /// Photo ready no photo in the folder (they are always ready). Complete is ticked only for students who are Contacted,
        /// Photo ready and have an RFID card saved, and is cleared when Contacted or Photo ready is cleared. <paramref name="received"/> is what the students ticked
        /// Complete received (<see cref="CardStock.ReceivedCode"/>, chosen in <see cref="CardReceivedPrompt"/>).
        /// False when the file could not be written.
        /// </summary>
        private bool ApplyFlag(IEnumerable<Entry> entries, Flag flag, bool on, IWin32Window owner, string received = null)
        {
            foreach (Entry e in entries)
            {
                if (flag == Flag.Complete && on && !CanComplete(e)) continue;
                ContactRecord c = RecordOf(e);
                if (flag == Flag.Contacted)
                {
                    if (c.Contacted == on) continue;
                    c.Contacted = on;
                    c.ContactedAt = on ? DateTime.Now : (DateTime?)null;
                }
                else if (flag == Flag.Complete)
                {
                    if (c.Complete == on) continue;
                    c.Complete = on;
                    c.CompleteAt = on ? DateTime.Now : (DateTime?)null;
                    c.Received = on ? received : null;
                }
                else
                {
                    if (c.PhotoReady == on) continue;
                    c.PhotoReady = on;
                    c.PhotoReadyAt = on ? DateTime.Now : (DateTime?)null;
                }
                if (c.Complete && !StaysComplete(e))
                {
                    // No longer Contacted or Photo ready: no longer complete either.
                    c.Complete = false;
                    c.CompleteAt = null;
                    c.Received = null;
                }
                c.User = Environment.UserName;
            }
            if (!SaveContacts(owner)) return false;
            UpdateGroupCounts();   // the file list behind the popup stays up to date
            UpdateStatus();
            return true;
        }

        /// <summary>Saves the note of a student; true when it changed and was saved.</summary>
        private bool SaveNote(Entry e, string note, IWin32Window owner)
        {
            ContactRecord c = RecordOf(e);
            if (string.Equals(c.Note ?? "", note, StringComparison.Ordinal)) return false;
            c.Note = note;
            c.User = Environment.UserName;
            return SaveContacts(owner);
        }

        /// <summary>Writes student-contacts.csv; false (after telling the user) when it cannot be written.</summary>
        private bool SaveContacts(IWin32Window owner)
        {
            try
            {
                ContactLog.Save(_contacts.Values);
                return true;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(owner, Lang.F("Could not save the contact list:\n\n{0}", ex.Message) + "\n\n" + ContactLog.FilePath,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        // ===================== Actions =====================
        private void OpenExcelFolder()
        {
            if (string.IsNullOrEmpty(_folder) || !Directory.Exists(_folder))
            {
                AppDialog.Show(this, Lang.T("The folder is not there (any more)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Process.Start("explorer.exe", "\"" + _folder + "\""); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex)) { /* Explorer could not start */ }
        }

        // ===================== Helpers (also used by the student list) =====================
        internal static DataGridView NewGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Surface, BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = GridLine,
                RowHeadersVisible = false, EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 32, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, ShowCellToolTips = true, StandardTab = true,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithAutoHeaderText
            };
            grid.RowTemplate.Height = 30;
            grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceAlt;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceAlt;
            grid.ColumnHeadersDefaultCellStyle.Font = BoldFont;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = TextMain;
            grid.DefaultCellStyle.SelectionBackColor = AccentSoft;
            grid.DefaultCellStyle.SelectionForeColor = Accent;
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            return grid;
        }

        /// <summary>
        /// Column headers on one line, never cut: every column is at least as wide as its header (plus room for the sort
        /// arrow), and the header row is as tall as the header font needs.
        /// </summary>
        private static void FitHeaders(DataGridView grid)
        {
            DataGridViewCellStyle style = grid.ColumnHeadersDefaultCellStyle;
            style.WrapMode = DataGridViewTriState.False;
            Font font = style.Font ?? grid.Font;
            int height = 0;
            foreach (DataGridViewColumn c in grid.Columns)
            {
                Size text = TextRenderer.MeasureText(c.HeaderText ?? "", font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int glyph = c.SortMode == DataGridViewColumnSortMode.NotSortable ? 0 : 18;   // the sort arrow's place
                int wanted = text.Width + style.Padding.Horizontal + glyph + 14;
                if (c.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill) c.MinimumWidth = Math.Max(c.MinimumWidth, wanted);
                else if (c.Width < wanted) c.Width = wanted;
                height = Math.Max(height, text.Height);
            }
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = Math.Max(32, height + 14);
        }

        private static void AddText(DataGridView grid, string name, string header, int width)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = width });
        }

        private static void AddNumberColumn(DataGridView grid, string name, string header, int width)
        {
            var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = width, ValueType = typeof(int) };
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.DefaultCellStyle.Format = "N0";
            grid.Columns.Add(c);
        }

        private static string FirstLine(string text)
        {
            text = (text ?? "").Trim();
            int cut = text.IndexOfAny(new[] { '\r', '\n' });
            return cut < 0 ? text : text.Substring(0, cut).Trim();
        }

        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }

        private static bool IsReadError(Exception ex) { return IsFileError(ex) || ex is InvalidDataException || ex is XmlException; }
    }
}
