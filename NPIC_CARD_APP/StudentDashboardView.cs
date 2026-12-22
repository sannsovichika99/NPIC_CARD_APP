using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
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
    /// <summary>
    /// Student Dashboard: the students at a glance, shown in the main window in place of the card preview
    /// (Cards | Dashboard in the greeting row, Report → Student Dashboard, Ctrl+Shift+6).
    ///   Source:  the list loaded in the main window (after the SQL data filter), or every workbook of the Excel Files
    ///            folder as one list (an NPIC-ID once, like the Photo Report).
    ///   Filters: one faculty and / or one generation, for every tile and chart. Clicking a faculty bar or a generation
    ///            column picks it; clicking it again shows everyone.
    ///   Tiles:   students, fully paid (<see cref="FeeStatus.IsPaid(Student)"/>), with a photo ({NPIC-ID}.jpg… in the photo
    ///            folder) and card printed (the front side is in the print history).
    ///   Charts:  faculty by gender, gender, card progress, student follow-up, Excel files, fee status, degree, generation,
    ///            age, card validity. Follow-up and Excel files show what Report → Student Groups by File keeps
    ///            (<see cref="StudentGroupsForm"/>): phone, Contacted / Photo ready / Complete (student-contacts.csv) and
    ///            the RFID file; the Excel files chart needs the All Excel files source.
    ///   Find:    the RFID card number a reader types when a card is tapped (rfid-cards.csv), or an NPIC-ID, then Enter
    ///            (Ctrl+F): the student is shown under the heading with every check of the dashboard; Esc clears it.
    ///            The box is emptied after each scan, ready for the next card (the student found stays shown).
    ///   Auto tag: with "Add tag" ticked, each student found by a scan gets the chosen tag of the Tag List at once
    ///            (student-tags.csv, as in Student Tags); the line under the heading says whether it was added.
    /// Export to Excel… saves every chart as a table (the table view of the dashboard).
    /// </summary>
    internal sealed class StudentDashboardView : UserControl
    {
        private enum Source { Loaded = 0, Excel = 1 }

        private const string NoFaculty = "(No faculty)", NoDegree = "(No degree)", NoGeneration = "(No generation)";
        private const int MaxFacultyRows = 10, MaxFeeRows = 6, MaxDegreeRows = 8, MaxFileRows = 12;
        private const int ExpiringDays = 60;
        private const string Caption = "Student Dashboard";

        /// <summary>One student and what the dashboard knows about them, read once per refresh.</summary>
        private sealed class Row
        {
            public Student Student;
            public string Faculty, Degree, Generation;
            public int Gender;           // 0 male, 1 female, 2 not given
            public bool Paid, HasPhoto, Printed;
            public string File;          // workbook name (All Excel files), null for the loaded list
            // Student Groups by File: phone, its checks (student-contacts.csv) and the RFID file.
            public bool HasPhone, Contacted, PhotoReady, HasRfid, Complete;
        }

        private readonly AppSettings _settings;
        private List<Student> _loadedList = new List<Student>();
        private Source _source;
        private bool _sourceChosen;                  // the user picked the source: a new list no longer changes it
        private List<Row> _rows = new List<Row>();   // every student of the source
        private List<Row> _shown = new List<Row>();  // narrowed by the faculty and generation filters
        private string _excelFolder, _photoFolder, _readNote, _heading = "";
        private string _contactError, _rfidError;      // student-contacts.csv / the RFID file could not be read
        private bool _hasFeeColumn, _hasPhoneColumn, _filling;
        // The checks / the RFID file changed while the dashboard was hidden: read them again when it is shown.
        private bool _contactsStale, _rfidStale;
        /// <summary>The workbook each student was read from (All Excel files only).</summary>
        private Dictionary<Student, string> _fileOf = new Dictionary<Student, string>();

        // ===================== UI =====================
        private readonly SegmentPicker _segSource;
        private readonly ComboBox _cboFaculty, _cboGeneration;
        private readonly StatCard _statStudents, _statPaid, _statPhoto, _statPrinted;
        private readonly Panel _body;
        private readonly DashboardChart _chFaculty, _chGender, _chProgress, _chFollowUp, _chFiles, _chFee, _chDegree, _chGeneration, _chAge, _chValidity;
        private readonly DashboardChart[] _charts;
        private readonly Label _lblHeading, _lblStatus, _lblFound;
        private readonly Button _btnExport;
        private readonly TextBox _txtFind;
        private readonly CheckBox _chkAutoTag;
        private readonly ComboBox _cboScanTag;
        private bool _laying;
        private string _findQuery;                // the card number / NPIC-ID searched; null = no search
        private string _tagNote;                  // what the last scan did with the tag ("Tag “X” added"…); null = nothing
        private string _phoneNote;                // "Scanned on the phone X" when the last search came from the phone app
        private bool _clearingFind;               // the box is being emptied after a scan: the student found stays shown

        /// <summary>The auto-tag choice (<see cref="AppSettings.DashboardAutoTag"/> / <see cref="AppSettings.DashboardScanTag"/>) changed: save the settings.</summary>
        public event EventHandler SettingsChanged;

        /// <summary>A scan added a tag to a student (student-tags.csv was written).</summary>
        public event EventHandler TagsChanged;
        private InputLanguage _inputBeforeFind;   // the keyboard language before the Find box switched it to English

        public StudentDashboardView(AppSettings settings)
        {
            _settings = settings;
            DoubleBuffered = true;
            BackColor = Theme.AppBack;
            Margin = new Padding(0);

            // ---- Toolbar: source, faculty and generation filters | Export to Excel… ----
            _segSource = new SegmentPicker(new[] { "Loaded list", "All Excel files" }) { Margin = new Padding(0, 6, 16, 0) };
            _segSource.SelectedIndexChanged += (s, e) =>
            {
                if (_filling || _segSource.SelectedIndex < 0 || (Source)_segSource.SelectedIndex == _source) return;
                _source = (Source)_segSource.SelectedIndex;
                _sourceChosen = true;
                Reload();
            };

            _cboFaculty = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, Margin = new Padding(3, 6, 14, 0) });
            _cboFaculty.SelectedIndexChanged += (s, e) => { if (!_filling) ShowDashboard(); };
            _cboGeneration = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, Margin = new Padding(3, 6, 14, 0) });
            _cboGeneration.SelectedIndexChanged += (s, e) => { if (!_filling) ShowDashboard(); };

            var filters = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(Theme.ShadowPad, 4, 0, 0)
            };
            filters.Controls.Add(_segSource);
            filters.Controls.Add(new Label { Text = "Faculty", AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Color.Transparent, Margin = new Padding(0, 10, 0, 0) });
            filters.Controls.Add(_cboFaculty);
            filters.Controls.Add(new Label { Text = "Generation", AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Color.Transparent, Margin = new Padding(0, 10, 0, 0) });
            filters.Controls.Add(_cboGeneration);
            filters.Controls.Add(ModalUi.ToolButton("Show Everyone", (s, e) => ClearFilters()));
            filters.Controls.Add(ModalUi.ToolButton("Refresh", (s, e) => Reload()));

            // Export ▾: the chart numbers (Ctrl+S) or the student list (Ctrl+Shift+H), like the Export button of the Student List.
            var export = ModalUi.Button("Export", PillKind.Primary, (s, e) => ShowExportMenu());
            export.Glyph = IcoExport;
            export.DropDown = true;
            export.MinimumSize = new Size(118, 38);
            export.Margin = new Padding(8, 2, Theme.ShadowPad, 0);
            _btnExport = export;
            ApplyPermissions();
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                BackColor = Color.Transparent, Padding = new Padding(0, 2, 0, 0)
            };
            // ---- Find by RFID card (or NPIC-ID) ----
            _txtFind = new TextBox { Width = 210, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 10, 6, 0) };
            _txtFind.HandleCreated += (s, e) => Lang.SetCueBanner(_txtFind, "Find RFID card or NPIC-ID…  (Ctrl+F)");
            _txtFind.TextChanged += (s, e) => { if (_txtFind.TextLength == 0 && _findQuery != null && !_clearingFind) ClearFind(); };
            // The reader types like a keyboard: with a Khmer layout active the card number would come out as Khmer letters.
            _txtFind.Enter += (s, e) => SwitchToEnglishInput();
            _txtFind.Leave += (s, e) => RestoreInputLanguage();

            // ---- Auto tag: [✓ Add tag] [tag ▾] — each student found by a scan gets the tag ----
            _chkAutoTag = new CheckBox
            {
                Text = "Add tag", AutoSize = true, Checked = _settings.DashboardAutoTag, BackColor = Color.Transparent,
                ForeColor = Theme.TextSoft, Margin = new Padding(0, 12, 4, 0)
            };
            _cboScanTag = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 9, 10, 0) });
            FillScanTags();
            _cboScanTag.DropDown += (s, e) => FillScanTags();   // a tag added meanwhile in Student Tags / Tag List
            _chkAutoTag.CheckedChanged += (s, e) =>
            {
                if (_filling) return;
                if (_chkAutoTag.Checked && _cboScanTag.SelectedIndex < 0 && _cboScanTag.Items.Count > 0) _cboScanTag.SelectedIndex = 0;
                SaveAutoTag();
                _txtFind.Focus();   // ready for the next card
            };
            _cboScanTag.SelectionChangeCommitted += (s, e) =>
            {
                if (!_chkAutoTag.Checked) { _filling = true; try { _chkAutoTag.Checked = true; } finally { _filling = false; } }
                SaveAutoTag();
                _txtFind.Focus();
            };
            UpdateAutoTagState();
            actions.Controls.Add(_chkAutoTag);
            actions.Controls.Add(_cboScanTag);
            actions.Controls.Add(_txtFind);
            actions.Controls.Add(_btnExport);

            var toolbar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.Transparent };
            toolbar.Controls.Add(filters);
            toolbar.Controls.Add(actions);

            var tip = new ToolTip();
            tip.SetTip(_segSource, "Loaded list: the students loaded in the main window  ·  All Excel files: every Excel file of the Excel folder as one list");
            tip.SetTip(_btnExport, "Save the numbers of every chart (Ctrl+S) or the students shown (Ctrl+Shift+H) as an Excel workbook");
            tip.SetTip(_txtFind, "Tap a student's RFID card on the reader (or type an NPIC-ID), then press Enter: " +
                                 "the student is shown with every check of the dashboard");
            tip.SetTip(_chkAutoTag, "Add the chosen tag to every student found by a card scan (or an NPIC-ID typed in Find)");
            tip.SetTip(_cboScanTag, "The tag each scanned student gets (the active tags of the Tag List)");

            // ---- What is shown: source, filters ----
            _lblHeading = Lang.Keep(new Label
            {
                Dock = DockStyle.Top, Height = 22, AutoEllipsis = true, UseMnemonic = false, Font = Theme.Small,
                ForeColor = Theme.TextSoft, BackColor = Color.Transparent, Padding = new Padding(Theme.ShadowPad + 2, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            });

            // ---- The student found by RFID card (hidden while there is no search; a click clears it) ----
            _lblFound = Lang.Keep(new Label
            {
                Dock = DockStyle.Top, Height = 50, Visible = false, AutoEllipsis = true, UseMnemonic = false,
                ForeColor = Theme.TextMain, BackColor = Theme.AccentSoft, Padding = new Padding(Theme.ShadowPad + 8, 4, 8, 4),
                TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand
            });
            _lblFound.Click += (s, e) => { _txtFind.Clear(); ClearFind(); };
            tip.SetTip(_lblFound, "Click (or Esc) to close");

            // ---- Stat tiles ----
            _statStudents = new StatCard("Students", Theme.IcoPeople, Theme.VioletA, Theme.VioletB);
            _statPaid = new StatCard("Fully paid", Theme.IcoCheck, Color.FromArgb(34, 160, 100), Color.FromArgb(120, 210, 160));
            _statPhoto = new StatCard("With photo", Theme.IcoPhoto, Theme.PinkA, Theme.PinkB);
            _statPrinted = new StatCard("Card printed", Theme.IcoPrint, Theme.CoralA, Theme.CoralB);
            var stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 112, ColumnCount = 4, RowCount = 1, BackColor = Theme.AppBack,
                Padding = new Padding(0), Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            stats.Controls.Add(_statStudents, 0, 0);
            stats.Controls.Add(_statPaid, 1, 0);
            stats.Controls.Add(_statPhoto, 2, 0);
            stats.Controls.Add(_statPrinted, 3, 0);

            // ---- Charts ----
            _chFaculty = new DashboardChart(ChartKind.Bars, "Students by faculty") { Subtitle = "By gender  ·  click a faculty to show only it" };
            _chFaculty.ItemClicked += item => PickFilter(_cboFaculty, item.Key);
            _chGender = new DashboardChart(ChartKind.Donut, "Gender") { CenterCaption = "students" };
            _chProgress = new DashboardChart(ChartKind.Bars, "Card progress") { Subtitle = "How far the students are on the way to a card" };
            _chFee = new DashboardChart(ChartKind.Bars, "Fee status") { Subtitle = "As written in the fee_status column" };
            _chDegree = new DashboardChart(ChartKind.Bars, "Students by degree");
            _chGeneration = new DashboardChart(ChartKind.Columns, "Students by generation") { Subtitle = "Click a generation to show only it" };
            _chGeneration.ItemClicked += item => PickFilter(_cboGeneration, item.Key);
            _chAge = new DashboardChart(ChartKind.Columns, "Age") { EmptyText = "No date of birth in this list" };
            _chValidity = new DashboardChart(ChartKind.Donut, "Card validity") { CenterCaption = "students", EmptyText = "No end date in this list" };
            _chFollowUp = new DashboardChart(ChartKind.Bars, "Student follow-up") { Subtitle = "The checks of Report → Student Groups by File" };
            _chFiles = new DashboardChart(ChartKind.Bars, "Students by Excel file")
            {
                Subtitle = "How far each file is: complete, contacted, not contacted yet",
                EmptyText = "Choose All Excel files to see each file"
            };
            _charts = new[] { _chFaculty, _chGender, _chProgress, _chFollowUp, _chFiles, _chFee, _chDegree, _chGeneration, _chAge, _chValidity };

            _body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.AppBack, Padding = new Padding(0, 0, 0, 8) };
            foreach (DashboardChart c in _charts) _body.Controls.Add(c);
            _body.Resize += (s, e) => LayoutCharts();

            // ---- Notes: Excel files read, photo folder ----
            _lblStatus = Lang.Keep(new Label
            {
                Dock = DockStyle.Bottom, Height = 22, AutoEllipsis = true, UseMnemonic = false, Font = Theme.Small,
                ForeColor = Theme.TextMuted, BackColor = Color.Transparent, Padding = new Padding(Theme.ShadowPad + 2, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            });

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(_body);
            Controls.Add(stats);
            Controls.Add(_lblFound);
            Controls.Add(_lblHeading);
            Controls.Add(toolbar);
            Controls.Add(_lblStatus);

            // Ticking Contacted / Photo ready / Complete in Student Groups by File, or saving an RFID card, updates the
            // follow-up counts at once.
            ContactLog.Saved += OnContactsSaved;
            RfidCardWriter.Saved += OnRfidSaved;
        }

        /// <summary>
        /// Shows <paramref name="loaded"/> (the students the main window works with) and reads the photo folder and print
        /// history again. The first time, an empty list starts on All Excel files.
        /// </summary>
        public void ShowStudents(List<Student> loaded)
        {
            _loadedList = loaded ?? new List<Student>();
            if (!_sourceChosen) _source = _loadedList.Count > 0 ? Source.Loaded : Source.Excel;
            _filling = true;
            try { _segSource.SelectedIndex = (int)_source; }
            finally { _filling = false; }
            Reload();
        }

        /// <summary>
        /// Main window keys while the dashboard is shown: Ctrl+S exports, F5 reads everything again, Ctrl+F goes to Find,
        /// Enter there finds the card, Esc clears the search (and when there is none, the main window goes back to the cards).
        /// </summary>
        public bool HandleKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.S: ExportExcel(); return true;
                case Keys.Control | Keys.Shift | Keys.H: ExportStudents(); return true;
                case Keys.F5: Reload(); return true;
                case Keys.Control | Keys.F: _txtFind.Focus(); _txtFind.SelectAll(); return true;
                case Keys.Enter:
                    // An RFID reader types the card number and then Enter, like a keyboard.
                    if (!_txtFind.Focused) return false;
                    FindStudent(_txtFind.Text.Trim(), false);
                    // Empty for the next card; the student found stays shown until then.
                    _clearingFind = true;
                    try { _txtFind.Clear(); }
                    finally { _clearingFind = false; }
                    return true;
                case Keys.Escape:
                    if (_txtFind.TextLength > 0) { _txtFind.Clear(); return true; }
                    if (_findQuery != null) { ClearFind(); return true; }
                    return false;
            }
            // A card tapped while the focus is elsewhere on the dashboard (a filter box, a button…): the reader's first key
            // moves the focus to Find and is typed there, the rest of the card number and its Enter follow it.
            char c = CardChar(keyData);
            if (c != '\0' && !_txtFind.Focused && ContainsFocus)
            {
                _txtFind.Focus();
                _txtFind.SelectAll();
                _txtFind.SelectedText = c.ToString();
                return true;
            }
            return false;
        }

        /// <summary>The digit or letter of a key a card reader types (0–9, A–Z, without Ctrl / Alt), else '\0'.</summary>
        private static char CardChar(Keys keyData)
        {
            if ((keyData & (Keys.Control | Keys.Alt)) != 0) return '\0';
            Keys key = keyData & Keys.KeyCode;
            if (key >= Keys.D0 && key <= Keys.D9 && (keyData & Keys.Shift) == 0) return (char)('0' + (key - Keys.D0));
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return (char)('0' + (key - Keys.NumPad0));
            if (key >= Keys.A && key <= Keys.Z) return (char)('A' + (key - Keys.A));
            return '\0';
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) return;
            // Ready for a card at once, like the RFID tab: the reader types into the control that has the focus.
            if (IsHandleCreated) BeginInvoke(new Action(() => { if (Visible && !IsDisposed) _txtFind.Focus(); }));
            if ((_contactsStale || _rfidStale) && IsHandleCreated) RefreshFollowUp();   // ShowDashboard lays the charts out too
            else LayoutCharts();
        }

        // ===================== Reading =====================
        /// <summary>Reads the source, the photo folder and the print history again (Refresh / F5), then shows everything.</summary>
        public void Reload()
        {
            Form form = FindForm();
            if (form != null) form.Cursor = Cursors.WaitCursor;
            try { Read(); }
            finally { if (form != null) form.Cursor = Cursors.Default; }
            FillScanTags();
            FillFilters();
            ShowDashboard();
        }

        private void Read()
        {
            _photoFolder = (_settings.PhotoFolder ?? "").Trim();
            _readNote = null;
            _fileOf = new Dictionary<Student, string>();
            List<Student> students = _source == Source.Loaded ? _loadedList : ReadExcelFolder();

            HashSet<string> photos = StudentReportForm.PhotoIds(_photoFolder);
            HashSet<string> printed = FrontPrintedIds();
            Dictionary<string, ContactRecord> contacts = LoadContacts();
            HashSet<string> rfids = RfidIds();
            _hasFeeColumn = FeeStatus.ListHasColumn(students);
            _hasPhoneColumn = students.Any(StudentGroupsForm.HasPhoneColumn);
            _rows = students.Select(s =>
            {
                string id = (s.StudentId ?? "").Trim(), file;
                bool hasPhoto = id.Length > 0 && photos.Contains(id);
                var row = new Row
                {
                    Student = s,
                    Faculty = Clean(s.Faculty, NoFaculty),
                    Degree = Clean(s.Level, NoDegree),
                    Generation = Clean(s.Generation, NoGeneration),
                    Gender = GenderOf(s),
                    Paid = FeeStatus.IsPaid(s),
                    HasPhoto = hasPhoto,
                    Printed = id.Length > 0 && printed.Contains(id),
                    File = _fileOf.TryGetValue(s, out file) ? file : null,
                    HasPhone = StudentGroupsForm.PhoneOf(s).Length > 0,
                    HasRfid = id.Length > 0 && rfids.Contains(id)
                };
                ApplyContact(row, contacts);
                return row;
            }).ToList();
            _contactsStale = _rfidStale = false;
        }

        /// <summary>
        /// The checks of Student Groups by File for one student, by the same rules as that page: photo ready when the photo
        /// is in the folder or the box was ticked by hand.
        /// </summary>
        private static void ApplyContact(Row row, Dictionary<string, ContactRecord> contacts)
        {
            string id = (row.Student.StudentId ?? "").Trim();
            ContactRecord c;
            if (id.Length == 0 || !contacts.TryGetValue(id, out c)) c = null;
            row.Contacted = c != null && c.Contacted;
            row.PhotoReady = row.HasPhoto || (c != null && c.PhotoReady);
            row.Complete = c != null && c.Complete;
        }

        private void OnContactsSaved(object sender, EventArgs e) { FollowUpChanged(contacts: true); }

        private void OnRfidSaved(object sender, EventArgs e) { FollowUpChanged(contacts: false); }

        /// <summary>
        /// student-contacts.csv (a box ticked in Student Groups by File) or the RFID file (a card saved) was written: read only
        /// that file again and redraw, keeping the source, filters and scroll position. Called on any thread; while the
        /// dashboard is hidden it waits until it is shown.
        /// </summary>
        private void FollowUpChanged(bool contacts)
        {
            if (IsDisposed || !IsHandleCreated) { MarkStale(contacts); return; }
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(() => FollowUpChanged(contacts))); }
                catch (InvalidOperationException) { MarkStale(contacts); }   // the handle went away meanwhile
                return;
            }
            MarkStale(contacts);
            if (Visible) RefreshFollowUp();
        }

        private void MarkStale(bool contacts)
        {
            if (contacts) _contactsStale = true;
            else _rfidStale = true;
        }

        /// <summary>Reads the changed files again (the checks and / or the RFID file) and shows the new counts.</summary>
        private void RefreshFollowUp()
        {
            if (!_contactsStale && !_rfidStale) return;
            if (_contactsStale)
            {
                Dictionary<string, ContactRecord> contacts = LoadContacts();
                foreach (Row r in _rows) ApplyContact(r, contacts);
            }
            if (_rfidStale)
            {
                HashSet<string> rfids = RfidIds();
                foreach (Row r in _rows)
                {
                    string id = (r.Student.StudentId ?? "").Trim();
                    r.HasRfid = id.Length > 0 && rfids.Contains(id);
                }
            }
            _contactsStale = _rfidStale = false;
            ShowDashboard();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ContactLog.Saved -= OnContactsSaved;
                RfidCardWriter.Saved -= OnRfidSaved;
                if (_exportMenu != null) _exportMenu.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>The Contacted / Photo ready / Complete checks of Student Groups by File (unreadable: nobody is ticked).</summary>
        private Dictionary<string, ContactRecord> LoadContacts()
        {
            _contactError = null;
            try { return ContactLog.Load(); }
            catch (Exception ex) when (IsFileError(ex))
            {
                _contactError = ex.Message;
                return new Dictionary<string, ContactRecord>(StringComparer.OrdinalIgnoreCase);
            }
        }

        /// <summary>NPIC-IDs with an RFID card number saved in the RFID file (unreadable: nobody).</summary>
        private HashSet<string> RfidIds()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _rfidError = null;
            try
            {
                foreach (RfidRecord r in RfidCardWriter.Load(RfidCardWriter.FilePath(_settings)))
                {
                    string id = (r.StudentId ?? "").Trim();
                    if (id.Length > 0 && !string.IsNullOrWhiteSpace(r.RfidUid)) ids.Add(id);
                }
            }
            catch (Exception ex) when (IsReadError(ex)) { _rfidError = ex.Message; }
            return ids;
        }

        /// <summary>Every student of every workbook of the Excel Files folder; an NPIC-ID already in an earlier file counts once.</summary>
        private List<Student> ReadExcelFolder()
        {
            _excelFolder = StudentFilesForm.ResolveFolder(_settings, StudentFileKind.Excel);
            var list = new List<Student>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int files = 0, failed = 0;
            foreach (string path in StudentReportForm.ExcelFiles(_excelFolder))
            {
                List<Student> students;
                try { students = ExcelStudentLoader.Load(path); }
                catch (Exception ex) when (IsReadError(ex)) { failed++; continue; }
                files++;
                foreach (Student s in students)
                {
                    string id = (s.StudentId ?? "").Trim();
                    if (id.Length > 0 && !seen.Add(id)) continue;
                    list.Add(s);
                    _fileOf[s] = Path.GetFileName(path);
                }
            }
            _readNote = Lang.F("{0} Excel file(s) read from {1}", files, string.IsNullOrEmpty(_excelFolder) ? "—" : _excelFolder);
            if (failed > 0) _readNote += "  ·  " + Lang.F("{0} file(s) could not be read", failed);
            return list;
        }

        /// <summary>NPIC-IDs whose card front is in the print history (unreadable history: nobody).</summary>
        private static HashSet<string> FrontPrintedIds()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (PrintRecord r in PrintHistory.Load())
                {
                    string id = (r.StudentId ?? "").Trim();
                    if (id.Length > 0 && r.IsFront) ids.Add(id);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException) { }
            return ids;
        }

        private static string Clean(string value, string blank)
        {
            string v = string.Join(" ", (value ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return v.Length == 0 ? Lang.T(blank) : v;
        }

        /// <summary>M / Male / ប្រុស → 0, F / Female / ស្រី → 1, anything else → 2 (not given).</summary>
        private static int GenderOf(Student s)
        {
            string g = KhmerText.Gender(s.Gender).Trim();
            if (g == "ប្រុស" || g == "ប") return 0;
            if (g == "ស្រី" || g == "ស") return 1;
            return 2;
        }

        // ===================== Filters =====================
        private void FillFilters()
        {
            string faculty = FilterValue(_cboFaculty), generation = FilterValue(_cboGeneration);
            _filling = true;
            try
            {
                Fill(_cboFaculty, "All faculties", _rows.Select(r => r.Faculty), faculty);
                Fill(_cboGeneration, "All generations", _rows.Select(r => r.Generation), generation);
            }
            finally { _filling = false; }
        }

        private static void Fill(ComboBox box, string all, IEnumerable<string> values, string keep)
        {
            List<string> list = values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            list.Sort(StudentReportForm.NaturalCompare);
            box.BeginUpdate();
            box.Items.Clear();
            box.Items.Add(Lang.T(all));
            foreach (string v in list) box.Items.Add(v);
            int index = keep == null ? 0 : list.FindIndex(v => string.Equals(v, keep, StringComparison.OrdinalIgnoreCase)) + 1;
            box.SelectedIndex = Math.Max(0, index);
            box.EndUpdate();
        }

        /// <summary>The value chosen in a filter box, or null for "All …".</summary>
        private static string FilterValue(ComboBox box)
        {
            return box.SelectedIndex > 0 ? box.SelectedItem as string : null;
        }

        /// <summary>A click on a bar or column: show only it, or everyone again when it is already the filter.</summary>
        private void PickFilter(ComboBox box, string key)
        {
            if (key == null) return;
            if (string.Equals(FilterValue(box), key, StringComparison.OrdinalIgnoreCase)) { box.SelectedIndex = 0; return; }
            for (int i = 1; i < box.Items.Count; i++)
                if (string.Equals(box.Items[i] as string, key, StringComparison.OrdinalIgnoreCase)) { box.SelectedIndex = i; return; }
        }

        private void ClearFilters()
        {
            _filling = true;
            try
            {
                if (_cboFaculty.Items.Count > 0) _cboFaculty.SelectedIndex = 0;
                if (_cboGeneration.Items.Count > 0) _cboGeneration.SelectedIndex = 0;
            }
            finally { _filling = false; }
            ShowDashboard();
        }

        // ===================== View =====================
        private void ShowDashboard()
        {
            string faculty = FilterValue(_cboFaculty), generation = FilterValue(_cboGeneration);
            _shown = _rows.Where(r => (faculty == null || string.Equals(r.Faculty, faculty, StringComparison.OrdinalIgnoreCase)) &&
                                      (generation == null || string.Equals(r.Generation, generation, StringComparison.OrdinalIgnoreCase)))
                          .ToList();

            string scope = faculty == null && generation == null ? null
                         : string.Join("  ·  ", new[] { faculty, generation == null ? null : Lang.F("Generation {0}", generation) }.Where(x => x != null));
            _heading = _source == Source.Loaded
                ? Lang.F("The list loaded in the main window: {0} students", DashboardChart.Count(_rows.Count))
                : Lang.F("Every Excel file of the Excel folder: {0} students", DashboardChart.Count(_rows.Count));
            if (scope != null) _heading += "  ·  " + Lang.F("showing {0}", scope);
            _lblHeading.Text = _heading;

            UpdateStats();
            _chFaculty.SelectedKey = faculty;
            _chGeneration.SelectedKey = generation;
            FacultyChart();
            GenderChart();
            ProgressChart();
            FollowUpChart();
            FilesChart();
            FeeChart();
            DegreeChart();
            GenerationChart();
            AgeChart();
            ValidityChart();
            LayoutCharts();
            UpdateStatus();
            _btnExport.Enabled = _shown.Count > 0;
            if (_findQuery != null) FindStudent(_findQuery, true);   // the found student as the files are now
        }

        private void UpdateStats()
        {
            int n = _shown.Count;
            int male = _shown.Count(r => r.Gender == 0), female = _shown.Count(r => r.Gender == 1);
            int paid = _shown.Count(r => r.Paid), photo = _shown.Count(r => r.HasPhoto), printed = _shown.Count(r => r.Printed);
            _statStudents.Value = DashboardChart.Count(n);
            _statStudents.Caption = Lang.F("{0} male  ·  {1} female", DashboardChart.Count(male), DashboardChart.Count(female));
            _statPaid.Value = DashboardChart.Count(paid);
            _statPaid.Caption = _hasFeeColumn ? Lang.F("{0} of students", DashboardChart.Percent(paid, n)) : Lang.T("No fee_status column");
            _statPhoto.Value = DashboardChart.Count(photo);
            _statPhoto.Caption = _photoFolder.Length == 0 ? Lang.T("No photo folder set") : Lang.F("{0} of students", DashboardChart.Percent(photo, n));
            _statPrinted.Value = DashboardChart.Count(printed);
            _statPrinted.Caption = Lang.F("{0} of students", DashboardChart.Percent(printed, n));
        }

        private static ChartSeries[] GenderSeries()
        {
            return new[]
            {
                new ChartSeries(Lang.T("Male"), DashboardColors.Series1),
                new ChartSeries(Lang.T("Female"), DashboardColors.Series2),
                new ChartSeries(Lang.T("Not given"), DashboardColors.Neutral)
            };
        }

        private void FacultyChart()
        {
            var groups = _shown.GroupBy(r => r.Faculty, StringComparer.OrdinalIgnoreCase)
                               .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, Comparer<string>.Create(StudentReportForm.NaturalCompare))
                               .ToList();
            var items = new List<ChartItem>();
            foreach (var g in groups.Take(groups.Count > MaxFacultyRows ? MaxFacultyRows - 1 : MaxFacultyRows))
                items.Add(GenderItem(g.Key, g.Key, g.ToList()));
            if (groups.Count > MaxFacultyRows)
            {
                List<Row> rest = groups.Skip(MaxFacultyRows - 1).SelectMany(g => g).ToList();
                items.Add(GenderItem(Lang.F("Other ({0} faculties)", groups.Count - MaxFacultyRows + 1), null, rest));
            }
            // The "Not given" series only when someone has no gender, so the legend names what is drawn.
            ChartSeries[] series = GenderSeries();
            if (_shown.All(r => r.Gender != 2))
            {
                series = series.Take(2).ToArray();
                foreach (ChartItem i in items) i.Values = i.Values.Take(2).ToArray();
            }
            _chFaculty.SetData(series, items);
        }

        private ChartItem GenderItem(string label, string key, List<Row> rows)
        {
            int paid = rows.Count(r => r.Paid), photo = rows.Count(r => r.HasPhoto), printed = rows.Count(r => r.Printed);
            return new ChartItem
            {
                Label = label, Key = key,
                Values = new double[] { rows.Count(r => r.Gender == 0), rows.Count(r => r.Gender == 1), rows.Count(r => r.Gender == 2) },
                Note = Lang.F("Fully paid {0}  ·  with photo {1}  ·  printed {2}", paid, photo, printed)
            };
        }

        private void GenderChart()
        {
            ChartSeries[] s = GenderSeries();
            var items = new List<ChartItem>();
            for (int k = 0; k < 3; k++)
            {
                int n = _shown.Count(r => r.Gender == k);
                if (k == 2 && n == 0) continue;
                items.Add(new ChartItem { Label = s[k].Name, Values = new double[] { n }, Color = s[k].Color });
            }
            _chGender.SetData(null, items);
        }

        private void ProgressChart()
        {
            int n = _shown.Count;
            Func<string, int, string, ChartItem> step = (label, count, note) => new ChartItem
            {
                Label = Lang.T(label), Values = new double[] { count }, Color = DashboardColors.Series1,
                Note = Lang.F("{0} of students", DashboardChart.Percent(count, n)) + (note == null ? "" : "  ·  " + Lang.T(note))
            };
            _chProgress.SetData(null, new[]
            {
                step("All students", n, null),
                step("Fully paid", _shown.Count(r => r.Paid), null),
                step("With photo", _shown.Count(r => r.HasPhoto), null),
                step("Paid with photo", _shown.Count(r => r.Paid && r.HasPhoto), "Ready for a card"),
                step("Ready, not printed", _shown.Count(r => r.Paid && r.HasPhoto && !r.Printed), "Paid with photo, card not printed yet"),
                step("Card printed", _shown.Count(r => r.Printed), "The front side is in the print history")
            });
        }

        /// <summary>
        /// Student Groups by File in one chart: who has a phone, who was contacted, whose photo is ready, who has an RFID card
        /// saved and who is complete.
        /// </summary>
        private void FollowUpChart()
        {
            int n = _shown.Count;
            Func<string, int, string, ChartItem> step = (label, count, note) => new ChartItem
            {
                Label = Lang.T(label), Values = new double[] { count }, Color = DashboardColors.Series3,
                Note = Lang.F("{0} of students", DashboardChart.Percent(count, n)) + (note == null ? "" : "  ·  " + Lang.T(note))
            };
            _chFollowUp.SetData(null, new[]
            {
                step("All students", n, null),
                step("With phone", _shown.Count(r => r.HasPhone),
                    _hasPhoneColumn ? "A number in the Phone / Tel / Mobile column" : "No phone column (Phone, Tel, Mobile…) in this list"),
                step("Contacted", _shown.Count(r => r.Contacted), null),
                step("Photo ready", _shown.Count(r => r.PhotoReady), "In the photo folder, or ticked by hand"),
                step("RFID card saved", _shown.Count(r => r.HasRfid), "The card number is in the RFID file"),
                step("Complete", _shown.Count(r => r.Complete), "Everything done: ticked by hand")
            });
        }

        /// <summary>One bar per workbook (All Excel files), split into complete, contacted and not contacted yet.</summary>
        private void FilesChart()
        {
            if (_source != Source.Excel)
            {
                _chFiles.SetData(null, null);
                return;
            }
            var series = new[]
            {
                new ChartSeries(Lang.T("Complete"), DashboardColors.Good),
                new ChartSeries(Lang.T("Contacted, not complete"), DashboardColors.Series1),
                new ChartSeries(Lang.T("Not contacted"), DashboardColors.Neutral)
            };
            List<IGrouping<string, Row>> groups = FileGroups();
            var items = new List<ChartItem>();
            foreach (var g in groups.Take(groups.Count > MaxFileRows ? MaxFileRows - 1 : MaxFileRows))
                items.Add(FileItem(g.Key, g.ToList()));
            if (groups.Count > MaxFileRows)
                items.Add(FileItem(Lang.F("Other ({0} files)", groups.Count - MaxFileRows + 1),
                                   groups.Skip(MaxFileRows - 1).SelectMany(g => g).ToList()));
            _chFiles.SetData(series, items);
        }

        /// <summary>The shown students by workbook, in file-name order (as in Student Groups by File).</summary>
        private List<IGrouping<string, Row>> FileGroups()
        {
            return _shown.Where(r => r.File != null)
                         .GroupBy(r => r.File, StringComparer.OrdinalIgnoreCase)
                         .OrderBy(g => g.Key, Comparer<string>.Create(StudentReportForm.NaturalCompare))
                         .ToList();
        }

        private static ChartItem FileItem(string label, List<Row> rows)
        {
            int complete = rows.Count(r => r.Complete), contacted = rows.Count(r => r.Contacted && !r.Complete);
            return new ChartItem
            {
                Label = label,
                Values = new double[] { complete, contacted, rows.Count - complete - contacted },
                Note = Lang.F("With phone {0}  ·  photo ready {1}  ·  RFID card {2}",
                              rows.Count(r => r.HasPhone), rows.Count(r => r.PhotoReady), rows.Count(r => r.HasRfid))
            };
        }

        private void FeeChart()
        {
            if (!_hasFeeColumn)
            {
                _chFee.EmptyText = "This list has no fee_status column";
                _chFee.SetData(null, null);
                return;
            }
            _chFee.EmptyText = "No data";
            var groups = _shown.GroupBy(r => r.Paid ? Lang.T("Fully paid")
                                           : FeeStatus.Value(r.Student).Length == 0 ? Lang.T("(Blank)")
                                           : FeeStatus.Value(r.Student), StringComparer.OrdinalIgnoreCase)
                               .OrderByDescending(g => g.Count()).ToList();
            _chFee.SetData(null, TopItems(groups.Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).ToList(), MaxFeeRows, "Other"));
        }

        private void DegreeChart()
        {
            var groups = _shown.GroupBy(r => r.Degree, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).ToList();
            _chDegree.SetData(null, TopItems(groups.Select(g => new KeyValuePair<string, int>(g.Key, g.Count())).ToList(), MaxDegreeRows, "Other"));
        }

        /// <summary>The biggest groups, one bar each; past <paramref name="max"/> the rest fold into one "Other" bar.</summary>
        private static List<ChartItem> TopItems(List<KeyValuePair<string, int>> groups, int max, string other)
        {
            var items = new List<ChartItem>();
            int keep = groups.Count > max ? max - 1 : groups.Count;
            foreach (var g in groups.Take(keep))
                items.Add(new ChartItem { Label = g.Key, Values = new double[] { g.Value }, Color = DashboardColors.Series1 });
            if (groups.Count > max)
                items.Add(new ChartItem
                {
                    Label = Lang.T(other), Values = new double[] { groups.Skip(keep).Sum(g => g.Value) }, Color = DashboardColors.Series1,
                    Note = string.Join(", ", groups.Skip(keep).Select(g => g.Key))
                });
            return items;
        }

        private void GenerationChart()
        {
            string none = Lang.T(NoGeneration);
            var groups = _shown.GroupBy(r => r.Generation, StringComparer.OrdinalIgnoreCase).ToList();
            groups.Sort((a, b) =>
            {
                bool na = a.Key == none, nb = b.Key == none;
                return na != nb ? (na ? 1 : -1) : StudentReportForm.NaturalCompare(a.Key, b.Key);
            });
            _chGeneration.SetData(null, groups.Select(g => new ChartItem
            {
                Label = g.Key, Key = g.Key, Values = new double[] { g.Count() }, Color = DashboardColors.Series1
            }));
        }

        private void AgeChart()
        {
            DateTime today = DateTime.Today;
            var ages = new List<int>();
            foreach (Row r in _shown)
            {
                DateTime dob;
                if (!KhmerText.TryParseDate(r.Student.DateOfBirth, out dob) || dob > today) continue;
                int age = today.Year - dob.Year;
                if (dob.AddYears(age) > today) age--;
                if (age >= 5 && age <= 100) ages.Add(age);
            }
            int missing = _shown.Count - ages.Count;
            _chAge.Subtitle = missing > 0 ? Lang.F("Years old today  ·  {0} without a valid date of birth", missing) : "Years old today";
            if (ages.Count == 0) { _chAge.SetData(null, null); return; }

            // One column per year from 17 to 25, the rest folded at both ends.
            var buckets = new List<KeyValuePair<string, Func<int, bool>>>
            {
                new KeyValuePair<string, Func<int, bool>>("≤17", a => a <= 17)
            };
            for (int y = 18; y <= 25; y++) { int year = y; buckets.Add(new KeyValuePair<string, Func<int, bool>>(year.ToString(CultureInfo.InvariantCulture), a => a == year)); }
            buckets.Add(new KeyValuePair<string, Func<int, bool>>("26–29", a => a >= 26 && a <= 29));
            buckets.Add(new KeyValuePair<string, Func<int, bool>>("30+", a => a >= 30));

            var items = buckets.Select(b => new ChartItem
            {
                Label = b.Key, Values = new double[] { ages.Count(b.Value) }, Color = DashboardColors.Series1
            }).ToList();
            // Empty buckets at both ends are left out; the ones between stay (a gap in the ages is information).
            int first = items.FindIndex(i => i.Total > 0), last = items.FindLastIndex(i => i.Total > 0);
            _chAge.SetData(null, items.Skip(first).Take(last - first + 1));
        }

        private void ValidityChart()
        {
            DateTime today = DateTime.Today;
            int valid = 0, soon = 0, expired = 0, none = 0;
            foreach (Row r in _shown)
            {
                DateTime end;
                if (!KhmerText.TryParseDate(r.Student.ValidUntil, out end)) none++;
                else if (end < today) expired++;
                else if (end <= today.AddDays(ExpiringDays)) soon++;
                else valid++;
            }
            _chValidity.Subtitle = Lang.F("By the end date on the card, today {0}", AppDate.Format(today));
            if (valid + soon + expired == 0) { _chValidity.SetData(null, null); return; }
            var items = new List<ChartItem>
            {
                new ChartItem { Label = Lang.T("Valid"), Values = new double[] { valid }, Color = DashboardColors.Good },
                new ChartItem { Label = Lang.F("Ends within {0} days", ExpiringDays), Values = new double[] { soon }, Color = DashboardColors.Warn },
                new ChartItem { Label = Lang.T("Expired"), Values = new double[] { expired }, Color = DashboardColors.Critical }
            };
            if (none > 0) items.Add(new ChartItem { Label = Lang.T("No end date"), Values = new double[] { none }, Color = DashboardColors.Neutral });
            _chValidity.SetData(null, items);
        }

        private void UpdateStatus()
        {
            var parts = new List<string>();
            if (_source == Source.Excel && _readNote != null) parts.Add(_readNote);
            if (_source == Source.Loaded && _loadedList.Count == 0) parts.Add(Lang.T("No student list is loaded: choose All Excel files, or load a list first (Ctrl+L)"));
            parts.Add(_photoFolder.Length == 0 ? Lang.T("No photo folder set: nobody counts as having a photo")
                                               : Lang.F("Photo folder: {0}", _photoFolder));
            if (_contactError != null) parts.Add(Lang.F("Cannot read the contact list: {0}", FirstLine(_contactError)));
            if (_rfidError != null) parts.Add(Lang.F("Cannot read the RFID file: {0}", FirstLine(_rfidError)));
            _lblStatus.Text = string.Join("  ·  ", parts);
        }

        /// <summary>Two charts side by side (one under the other when the window is narrow); each row as tall as its taller chart.</summary>
        private void LayoutCharts()
        {
            if (_laying || _body.ClientSize.Width <= 0) return;
            _laying = true;
            try
            {
                _body.SuspendLayout();
                int width = _body.ClientSize.Width - _body.Padding.Horizontal;
                int cols = width >= 820 ? 2 : 1;
                int colW = width / cols;
                Point scroll = _body.AutoScrollPosition;
                int y = _body.Padding.Top;
                for (int i = 0; i < _charts.Length; i += cols)
                {
                    int h = 0;
                    for (int k = 0; k < cols && i + k < _charts.Length; k++) h = Math.Max(h, _charts[i + k].PreferredHeight);
                    for (int k = 0; k < cols && i + k < _charts.Length; k++)
                        _charts[i + k].Bounds = new Rectangle(_body.Padding.Left + k * colW + scroll.X, y + scroll.Y, colW, h);
                    y += h;
                }
                _body.AutoScrollMinSize = new Size(0, y + _body.Padding.Bottom);
                _body.ResumeLayout(true);
            }
            finally { _laying = false; }
            foreach (DashboardChart c in _charts) c.Invalidate();
        }

        // ===================== Find by RFID card =====================
        /// <summary>
        /// A card scanned with the Card Studio phone app (Scan tab → Find on PC), searched as if it was tapped on the USB
        /// reader. <paramref name="nfc"/>: <paramref name="code"/> is the chip UID the phone read over NFC, as hex bytes, which
        /// is matched with the card numbers of the RFID file in the forms a USB reader types (<see cref="RfidSearch.PhoneUidKeys"/>).
        /// Otherwise it is the text of the card QR code (a link or text that holds the NPIC-ID), an NPIC-ID or a card number.
        /// </summary>
        public PcFindResult FindFromPhone(string code, bool nfc, string phone)
        {
            string q = (code ?? "").Trim();
            if (q.Length == 0) return new PcFindResult { Message = Lang.T("Scan a card or type a StudentId.") };

            List<string> keys = nfc ? RfidSearch.PhoneUidKeys(q) : new List<string> { CardKey(q) };
            keys.RemoveAll(k => k.Length == 0);
            RfidRecord rfid = null;
            if (keys.Count > 0)
            {
                try
                {
                    rfid = RfidCardWriter.Load(RfidCardWriter.FilePath(_settings))
                                         .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.StudentId) && keys.Contains(CardKey(r.RfidUid)));
                }
                catch (Exception ex) when (IsReadError(ex)) { /* FindStudent says so on the dashboard */ }
            }

            string query = q;
            if (rfid != null) query = rfid.RfidUid.Trim();   // FindStudent finds the saved card again from its number
            else if (!nfc && !_rows.Any(r => SameId(r.Student.StudentId, q)))
            {
                // The card QR holds the NPIC-ID inside a link or text: the longest NPIC-ID of the list found in it.
                Row hit = _rows.Where(r => (r.Student.StudentId ?? "").Trim().Length >= 4 &&
                                           MobileLinkServer.ContainsToken(q, r.Student.StudentId.Trim()))
                               .OrderByDescending(r => r.Student.StudentId.Trim().Length)
                               .FirstOrDefault();
                if (hit != null) query = hit.Student.StudentId.Trim();
            }

            // Whatever was half typed in Find goes, as after a card tapped on the reader.
            _clearingFind = true;
            try { _txtFind.Clear(); }
            finally { _clearingFind = false; }
            return FindStudent(query, false, string.IsNullOrWhiteSpace(phone) ? Lang.T("the phone") : phone.Trim());
        }

        private static bool SameId(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The student whose saved RFID card number (the RFID file) is <paramref name="q"/> or, when no card is, whose NPIC-ID
        /// it is: shown under the heading with the checks the dashboard counts. <paramref name="quiet"/> = no beep (a refresh).
        /// <paramref name="phone"/>: the phone the card was scanned on (Find on PC in the phone app), else null.
        /// </summary>
        private PcFindResult FindStudent(string q, bool quiet, string phone = null)
        {
            var result = new PcFindResult();
            if (string.IsNullOrEmpty(q)) { ClearFind(); return result; }
            _findQuery = q;
            if (!quiet)
            {
                _tagNote = null;   // a new scan: the last one's tag line goes
                _phoneNote = phone == null ? null : "▸ " + Lang.F("Scanned on the phone {0}", phone);
            }

            string card = CardKey(q), error = null;
            RfidRecord rfid = null;
            if (card.Length > 0)
            {
                try
                {
                    rfid = RfidCardWriter.Load(RfidCardWriter.FilePath(_settings))
                                         .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.StudentId) && CardKey(r.RfidUid) == card);
                }
                catch (Exception ex) when (IsReadError(ex)) { error = Lang.F("Cannot read the RFID file: {0}", FirstLine(ex.Message)); }
            }
            string id = rfid != null ? rfid.StudentId.Trim() : q;
            Row row = _rows.FirstOrDefault(r => string.Equals((r.Student.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase));

            string text;
            if (rfid != null) result.RfidUid = rfid.RfidUid.Trim();
            if (row != null)
            {
                Student s = row.Student;
                result.Found = result.InList = true;
                result.StudentId = id;
                result.NameKh = s.NameKh;
                result.NameEn = s.NameEn;
                string who = JoinParts("  ", id, s.NameKh, s.NameEn);
                string gen = row.Generation == Lang.T(NoGeneration) ? row.Generation : Lang.F("Generation {0}", row.Generation);
                string where = JoinParts("  ·  ", row.Faculty, row.Degree, gen, row.File);
                if (!_shown.Contains(row)) where += "  ·  " + Lang.T("not in the faculty / generation shown");
                string checks = string.Join("    ", new[]
                {
                    Check(row.Paid, "Fully paid"), Check(row.HasPhoto, "With photo"), Check(row.Printed, "Card printed"),
                    Check(row.HasPhone, "With phone"), Check(row.Contacted, "Contacted"), Check(row.PhotoReady, "Photo ready"),
                    Check(row.HasRfid, "RFID card saved"), Check(row.Complete, "Complete")
                });
                if (!quiet) AutoTag(id, s.NameKh, s.NameEn);
                text = who + "  ·  " + where + "\n" + checks;
            }
            else
            {
                if (!quiet) System.Media.SystemSounds.Beep.Play();
                if (rfid != null)
                {
                    result.Found = true;
                    result.StudentId = id;
                    result.NameKh = rfid.NameKh;
                    result.NameEn = rfid.NameEn;
                    // The card is saved for a real student: tag them even though this list does not show them.
                    if (!quiet) AutoTag(id, rfid.NameKh, rfid.NameEn);
                    text = Lang.F("RFID card {0} belongs to {1}, who is not in this list.", q, JoinParts("  ", id, rfid.NameKh, rfid.NameEn)) +
                           (_source == Source.Loaded ? "\n" + Lang.T("Choose All Excel files to look in every Excel file.") : "");
                }
                else
                    text = Lang.F("No student found with RFID card or NPIC-ID “{0}”.", q) + (error == null ? "" : "\n" + error);
            }
            result.Message = text;
            if (_tagNote != null) text += "\n" + _tagNote;
            if (_phoneNote != null) text += "\n" + _phoneNote;
            int extra = (_tagNote != null ? 1 : 0) + (_phoneNote != null ? 1 : 0);
            _lblFound.Height = 50 + 18 * extra;   // a line more for the tag, and for the phone
            _lblFound.Text = text;
            _lblFound.Visible = true;
            return result;
        }

        private void ClearFind()
        {
            _findQuery = null;
            _tagNote = null;
            _phoneNote = null;
            _lblFound.Visible = false;
            _lblFound.Text = "";
        }

        // ===================== Auto tag =====================
        /// <summary>The chosen tag when "Add tag" is ticked, else null.</summary>
        private string ScanTag
        {
            get
            {
                if (!_chkAutoTag.Checked) return null;
                string tag = StudentTags.Clean(_cboScanTag.SelectedItem as string);
                return string.IsNullOrEmpty(tag) ? null : tag;
            }
        }

        /// <summary>
        /// Adds the chosen tag to the student found by a scan (nothing when "Add tag" is off) and keeps what happened for the
        /// line under the heading: added, already there, or why it could not be saved.
        /// </summary>
        private void AutoTag(string id, string nameKh, string nameEn)
        {
            string tag = ScanTag;
            if (tag == null || string.IsNullOrWhiteSpace(id)) return;
            id = id.Trim();
            try
            {
                StudentTagEntry before;
                bool had = StudentTags.Load().TryGetValue(id, out before) && before.Has(tag);
                if (had)
                {
                    _tagNote = "• " + Lang.F("Already has the tag “{0}”.", tag);
                    return;
                }
                StudentTags.Apply(new[] { new StudentTagTarget { StudentId = id, NameKh = nameKh, NameEn = nameEn } }, new[] { tag }, null);
                _tagNote = "✔ " + Lang.F("Tag “{0}” added.", tag);
                EventHandler changed = TagsChanged;
                if (changed != null) changed(this, EventArgs.Empty);
            }
            catch (Exception ex) when (IsReadError(ex) || ex is InvalidOperationException)
            {
                System.Media.SystemSounds.Beep.Play();
                _tagNote = "⚠ " + Lang.F("The tag “{0}” could not be saved: {1}", tag, FirstLine(ex.Message));
            }
        }

        /// <summary>The active tags of the Tag List in the tag box; the chosen one (the settings' at first) stays chosen.</summary>
        private void FillScanTags()
        {
            string keep = _cboScanTag.SelectedItem as string ?? _settings.DashboardScanTag;
            List<string> tags;
            try { tags = StudentTags.LoadTagList(); }
            catch (Exception ex) when (IsReadError(ex) || ex is InvalidOperationException) { tags = new List<string>(); }
            // A tag taken out of the list meanwhile stays offered while it is the one chosen.
            if (!string.IsNullOrWhiteSpace(keep) && !tags.Contains(keep, StringComparer.OrdinalIgnoreCase)) tags.Add(keep.Trim());

            bool wasFilling = _filling;
            _filling = true;
            try
            {
                _cboScanTag.BeginUpdate();
                _cboScanTag.Items.Clear();
                foreach (string t in tags) _cboScanTag.Items.Add(t);
                _cboScanTag.SelectedIndex = string.IsNullOrWhiteSpace(keep) ? -1
                    : tags.FindIndex(t => string.Equals(t, keep.Trim(), StringComparison.OrdinalIgnoreCase));
                _cboScanTag.EndUpdate();
            }
            finally { _filling = wasFilling; }
            UpdateAutoTagState();
        }

        private void UpdateAutoTagState()
        {
            _chkAutoTag.Enabled = _cboScanTag.Items.Count > 0;
            _cboScanTag.Enabled = _cboScanTag.Items.Count > 0;
        }

        private void SaveAutoTag()
        {
            _settings.DashboardAutoTag = _chkAutoTag.Checked;
            _settings.DashboardScanTag = _cboScanTag.SelectedItem as string ?? "";
            EventHandler changed = SettingsChanged;
            if (changed != null) changed(this, EventArgs.Empty);
        }

        /// <summary>"✔ Fully paid" or "✘ Fully paid".</summary>
        private static string Check(bool done, string label)
        {
            return (done ? "✔ " : "✘ ") + Lang.T(label);
        }

        private static string JoinParts(string separator, params string[] parts)
        {
            return string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));
        }

        /// <summary>A card number to compare: letters and digits only, upper case ("04:a1 B2" → "04A1B2").</summary>
        private static string CardKey(string uid)
        {
            return new string((uid ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        /// <summary>English keyboard while the Find box has the focus, so an RFID reader types the card number in Latin letters.</summary>
        private void SwitchToEnglishInput()
        {
            try
            {
                InputLanguage current = InputLanguage.CurrentInputLanguage;
                if (current != null && current.Culture.TwoLetterISOLanguageName == "en") return;
                InputLanguage english = null;
                foreach (InputLanguage lang in InputLanguage.InstalledInputLanguages)
                {
                    if (lang.Culture.TwoLetterISOLanguageName != "en") continue;
                    if (english == null || lang.Culture.Name == "en-US") english = lang;
                }
                if (english == null) return;
                if (_inputBeforeFind == null) _inputBeforeFind = current;
                InputLanguage.CurrentInputLanguage = english;
            }
            catch (Exception)
            {
                _inputBeforeFind = null;   // only a convenience: never let it break the Find box
            }
        }

        /// <summary>Puts the keyboard language back once the focus has left the Find box.</summary>
        private void RestoreInputLanguage()
        {
            if (!IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || _txtFind.Focused) return;
                InputLanguage previous = _inputBeforeFind;
                _inputBeforeFind = null;
                if (previous == null) return;
                try { InputLanguage.CurrentInputLanguage = previous; }
                catch (Exception) { }
            }));
        }

        // ===================== Export =====================
        private const string IcoExport = "";   // Export (Segoe Fluent Icons / MDL2 Assets)
        private ContextMenuStrip _exportMenu;
        private DateTime _exportClosedAt = DateTime.MinValue;

        /// <summary>The Export ▾ menu: the chart numbers (Ctrl+S) or the student list (Ctrl+Shift+H), both as Excel workbooks.</summary>
        /// <summary>
        /// The Export button shows when the user may use one of its commands: Chart numbers (<see cref="Permission.ExportDashboard"/>)
        /// or Student list with RFID (<see cref="Permission.ExportStudents"/>). Again after the administrator changes the
        /// permissions (MainForm.Roles.cs › ReloadPermissions).
        /// </summary>
        public void ApplyPermissions()
        {
            _btnExport.Visible = Session.Can(Permission.ExportDashboard) || Session.Can(Permission.ExportStudents);
        }

        private void ShowExportMenu()
        {
            if (_shown.Count == 0) return;
            // The mouse-down that closed the menu also clicks the button: let that click just close it.
            if ((DateTime.Now - _exportClosedAt).TotalMilliseconds < 250) return;
            if (_exportMenu != null) _exportMenu.Dispose();

            ContextMenuStrip menu = _exportMenu = ThemedMenu.Create();
            menu.Renderer = ThemedMenu.BarRenderer();
            menu.ShowImageMargin = true;
            menu.Padding = new Padding(2, 4, 2, 6);
            var icons = new List<Image>();
            menu.Disposed += (s, e) => { foreach (Image i in icons) i.Dispose(); };

            menu.Items.Add(ThemedMenu.Header(Lang.F("{0} students shown", _shown.Count.ToString("N0")).ToUpper()));
            if (Session.Can(Permission.ExportDashboard))   // Export Dashboard (MainForm.Roles.cs)
                menu.Items.Add(ExportItem(icons, Theme.IcoChart, "Chart numbers (.xlsx)…", "Ctrl+S",
                    "Save the numbers of every chart as an Excel workbook, one sheet per chart (Ctrl+S)", ExportExcel));
            if (Session.Can(Permission.ExportStudents))   // the students themselves: Export Student List (MainForm.Roles.cs)
                menu.Items.Add(ExportItem(icons, StudentFileKind.Excel.Glyph, "Student list with RFID (.xlsx)…", "Ctrl+Shift+H",
                    "Save the students shown (RFID, NPIC-ID, names, gender, date of birth, start date, end date) as an Excel workbook (Ctrl+Shift+H)", ExportStudents));
            if (Session.Can(Permission.ExportStudents))
                menu.Items.Add(ExportItem(icons, Theme.IcoWarning, LostCardsExport.MenuText, null, LostCardsExport.MenuTip,
                    () => { if (PermissionPrompt.Allow(FindForm(), Permission.ExportStudents)) LostCardsExport.Run(this, _settings); }));
            menu.Closed += (s, e) =>
            {
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked) _exportClosedAt = DateTime.Now;
            };
            menu.Show(_btnExport, new Point(_btnExport.Width, _btnExport.Height + 4), ToolStripDropDownDirection.BelowLeft);
        }

        private ToolStripMenuItem ExportItem(List<Image> icons, string glyph, string text, string shortcut, string tip, Action action)
        {
            ToolStripMenuItem item = ThemedMenu.Item(Lang.T(text), action);
            item.ShortcutKeyDisplayString = shortcut;
            item.ToolTipText = Lang.T(tip);
            item.Padding = new Padding(0, 4, 0, 4);
            if (Theme.IconFamily != null)
            {
                int size = (int)Math.Round(16 * DeviceDpi / 96f);
                var bmp = new Bitmap(size, size);
                using (Graphics g = Graphics.FromImage(bmp))
                    Theme.DrawIcon(g, glyph, size * 0.9f, Theme.TextSoft, new RectangleF(0, 0, size, size));
                icons.Add(bmp);
                item.Image = bmp;
                item.ImageScaling = ToolStripItemImageScaling.None;
            }
            return item;
        }

        private void ExportExcel()
        {
            if (!_btnExport.Enabled) return;
            if (!PermissionPrompt.Allow(FindForm(), Permission.ExportDashboard)) { ApplyPermissions(); return; }   // MainForm.Roles.cs
            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = Lang.T("Excel workbook (*.xlsx)") + "|*.xlsx",
                Title = Lang.T("Export the student dashboard"),
                FileName = "student-dashboard-" + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".xlsx",
                OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                path = dlg.FileName;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                ReportExcelWriter.Write(path, BuildSheets());
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(FindForm(), Lang.F("Could not save the file:\n\n{0}\n\nIf the file is open in Excel, close it and try again.", ex.Message),
                    Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally { Cursor = Cursors.Default; }

            if (AppDialog.Show(FindForm(), Lang.F("The report is saved to:\n{0}", path) + "\n\n" + Lang.T("Open it now?"), Lang.T(Caption),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex))
            {
                AppDialog.Show(FindForm(), Lang.T("Is Excel, or another program for .xlsx files, installed?"), Lang.T(Caption),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private List<ReportSheet> BuildSheets()
        {
            var title = new List<string>
            {
                Lang.T("Student dashboard"),
                _heading ?? "",
                Lang.F("Created {0}", AppDate.FormatWithTime(DateTime.Now))
            };
            int n = _shown.Count;
            var summary = new ReportSheet { Name = Lang.T("Summary"), TitleLines = title };
            summary.Header.AddRange(new[] { Lang.T("Measure"), Lang.T("Students"), Lang.T("Share") });
            summary.Widths.AddRange(new double[] { 34, 14, 12 });
            foreach (ChartItem item in _chProgress.Items)
                summary.Add(new object[] { item.Label, (int)item.Total, n == 0 ? 0.0 : item.Total / n });
            summary.Add(new object[] { Lang.T("Male"), _shown.Count(r => r.Gender == 0), n == 0 ? 0.0 : (double)_shown.Count(r => r.Gender == 0) / n });
            summary.Add(new object[] { Lang.T("Female"), _shown.Count(r => r.Gender == 1), n == 0 ? 0.0 : (double)_shown.Count(r => r.Gender == 1) / n });
            foreach (ChartItem item in _chFollowUp.Items.Skip(1))   // "All students" is already the first line
                summary.Add(new object[] { item.Label, (int)item.Total, n == 0 ? 0.0 : item.Total / n });

            var sheets = new List<ReportSheet> { summary, FacultySheet(title) };
            if (_source == Source.Excel) sheets.Add(FileSheet(title));
            sheets.Add(ChartSheet(_chFee, "Fee status", title));
            sheets.Add(ChartSheet(_chDegree, "Degree", title));
            sheets.Add(ChartSheet(_chGeneration, "Generation", title));
            sheets.Add(ChartSheet(_chAge, "Age", title));
            sheets.Add(ChartSheet(_chValidity, "Card validity", title));
            return sheets;
        }

        /// <summary>One line per faculty (every faculty, not only the top ones of the chart) with gender and card progress.</summary>
        private ReportSheet FacultySheet(List<string> title)
        {
            var sheet = new ReportSheet { Name = Lang.T("Faculty"), TitleLines = title, AutoFilter = true };
            sheet.Header.AddRange(new[]
            {
                Lang.T("Faculty"), Lang.T("Students"), Lang.T("Male"), Lang.T("Female"), Lang.T("Not given"),
                Lang.T("Fully paid"), Lang.T("With photo"), Lang.T("Card printed"), Lang.T("Photo coverage")
            });
            sheet.Widths.AddRange(new double[] { 36, 11, 10, 10, 11, 12, 12, 13, 15 });
            foreach (var g in _shown.GroupBy(r => r.Faculty, StringComparer.OrdinalIgnoreCase)
                                    .OrderBy(g => g.Key, Comparer<string>.Create(StudentReportForm.NaturalCompare)))
            {
                List<Row> rows = g.ToList();
                int photo = rows.Count(r => r.HasPhoto);
                sheet.Add(new object[]
                {
                    g.Key, rows.Count, rows.Count(r => r.Gender == 0), rows.Count(r => r.Gender == 1), rows.Count(r => r.Gender == 2),
                    rows.Count(r => r.Paid), photo, rows.Count(r => r.Printed), rows.Count == 0 ? 0.0 : (double)photo / rows.Count
                });
            }
            return sheet;
        }

        /// <summary>One line per workbook (every file, not only the top ones of the chart) with the Student Groups by File counts.</summary>
        private ReportSheet FileSheet(List<string> title)
        {
            var sheet = new ReportSheet { Name = Lang.T("Excel file"), TitleLines = title, AutoFilter = true };
            sheet.Header.AddRange(new[]
            {
                Lang.T("Excel file"), Lang.T("Students"), Lang.T("With phone"), Lang.T("Contacted"), Lang.T("Photo ready"),
                Lang.T("RFID card"), Lang.T("Complete"), Lang.T("Share")
            });
            sheet.Widths.AddRange(new double[] { 36, 11, 12, 12, 12, 11, 11, 11 });
            foreach (var g in FileGroups())
            {
                List<Row> rows = g.ToList();
                int complete = rows.Count(r => r.Complete);
                sheet.Add(new object[]
                {
                    g.Key, rows.Count, rows.Count(r => r.HasPhone), rows.Count(r => r.Contacted), rows.Count(r => r.PhotoReady),
                    rows.Count(r => r.HasRfid), complete, rows.Count == 0 ? 0.0 : (double)complete / rows.Count
                });
            }
            return sheet;
        }

        private static ReportSheet ChartSheet(DashboardChart chart, string name, List<string> title)
        {
            var sheet = new ReportSheet { Name = Lang.T(name), TitleLines = title };
            sheet.Header.AddRange(new[] { Lang.T(name), Lang.T("Students"), Lang.T("Share") });
            sheet.Widths.AddRange(new double[] { 34, 12, 12 });
            double total = chart.Items.Sum(i => i.Total);
            foreach (ChartItem item in chart.Items)
                sheet.Add(new object[] { item.Label, (int)item.Total, total <= 0 ? 0.0 : item.Total / total });
            if (chart.Items.Count == 0) sheet.Add(new object[] { chart.EmptyText, 0, 0.0 });
            return sheet;
        }

        // ===================== Export Students =====================
        /// <summary>
        /// Export → Student list with RFID (.xlsx)… (Ctrl+Shift+H): the students shown (source + faculty / generation filters) with
        /// RFID, NPIC-ID, names, gender, DOB, start date and end date; written to the export history (<see cref="StudentRfidExport"/>).
        /// </summary>
        private void ExportStudents()
        {
            if (!_btnExport.Enabled || _shown.Count == 0) return;
            if (!PermissionPrompt.Allow(FindForm(), Permission.ExportStudents)) { ApplyPermissions(); return; }   // MainForm.Roles.cs
            StudentRfidExport.Run(this, _settings, _shown.Select(r => r.Student).ToList(), new StudentExportScope
            {
                Source = _source == Source.Loaded ? "Dashboard · Loaded list" : "Dashboard · All Excel files",
                Faculty = FilterValue(_cboFaculty) ?? "",
                Generation = FilterValue(_cboGeneration) ?? ""
            }, Caption);
        }

        // ===================== Helpers =====================
        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }

        private static bool IsReadError(Exception ex) { return IsFileError(ex) || ex is InvalidDataException || ex is XmlException; }

        private static string FirstLine(string text)
        {
            text = (text ?? "").Trim();
            int cut = text.IndexOfAny(new[] { '\r', '\n' });
            return cut < 0 ? text : text.Substring(0, cut).Trim();
        }
    }
}
