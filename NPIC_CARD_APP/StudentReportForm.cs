using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>What a photo report groups the students by (the three commands of the Report menu).</summary>
    internal enum StudentReportMode { AllFiles = 0, ByFile = 1, ByFaculty = 2 }

    /// <summary>
    /// Report menu: which fully paid students have a photo and which do not, read from every workbook of the Excel Files folder.
    ///   All Files   = the students of every workbook as one list (an NPIC-ID already in an earlier file counts once,
    ///                 like Load All Students)
    ///   By File     = one line per workbook, each with its own students
    ///   By Faculty  = one line per faculty, over the students of every workbook
    /// Only fully paid students are counted (<see cref="FeeStatus.IsPaid(Student)"/>): Unpaid, Partly paid and blank are left
    /// out. A student has a photo when the photo folder has {NPIC-ID}.jpg / .jpeg / .png / .bmp (<see cref="CardRenderer.FindPhoto"/>).
    /// Export to Excel… saves the whole report: Summary, With Photo and Without Photo sheets.
    /// </summary>
    internal sealed class StudentReportForm : ModalForm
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
        private static readonly Color Danger     = Theme.Danger;
        private static readonly Color Success    = Theme.Success;
        private static readonly Color GreenA = Color.FromArgb(34, 160, 100), GreenB = Color.FromArgb(120, 210, 160);
        private static readonly Font BoldFont = new Font(CardFonts.UI, 9f, FontStyle.Bold);

        private static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };   // as CardRenderer.FindPhoto
        private const string NoFaculty = "(No faculty)";

        // ===================== Data =====================
        /// <summary>One fully paid student of a workbook.</summary>
        private sealed class Entry
        {
            public Student Student;
            public string File;       // workbook name
            public string Faculty;    // trimmed, NoFaculty when blank
            public bool HasPhoto;
        }

        /// <summary>One workbook of the Excel folder and what the report took from it.</summary>
        private sealed class WorkbookInfo
        {
            public string Name, Path;
            public string Error;              // could not be read: left out
            public bool HasFeeColumn;
            public int Students;              // every row with a student
            public List<Entry> Paid = new List<Entry>();
        }

        /// <summary>One line of the summary table: a workbook, a faculty, or the total.</summary>
        private sealed class Group
        {
            public string Name;
            public bool IsTotal;
            public int Students;              // every student of the group, paid or not
            public List<Entry> Paid = new List<Entry>();
            public string Note;
            public int WithPhoto { get { return Paid.Count(e => e.HasPhoto); } }
            public int WithoutPhoto { get { return Paid.Count - WithPhoto; } }
        }

        private readonly AppSettings _settings;
        private StudentReportMode _mode;
        private string _folder, _photoFolder;
        private List<WorkbookInfo> _books = new List<WorkbookInfo>();
        private List<Entry> _all = new List<Entry>();        // paid students of every workbook, an NPIC-ID once
        private int _allStudents, _duplicates;                // students of every workbook (an ID once); IDs left out as repeats
        private List<Group> _groups = new List<Group>();

        // ===================== UI =====================
        private readonly SegmentPicker _segMode;
        private readonly TextBox _txtSearch;
        private readonly ComboBox _cboShow;
        private readonly StatCard _statPaid, _statWith, _statWithout;
        private readonly DataGridView _groupGrid, _studentGrid;
        private readonly SplitContainer _split;
        private readonly Label _lblStudents, _lblEmpty, _lblStatus;
        private readonly Button _btnExport, _btnPhotoFolder;
        private bool _filling;

        public StudentReportForm(AppSettings settings, StudentReportMode mode)
        {
            _settings = settings;
            _mode = mode;
            Text = "Student Photo Report";
            Glyph = Theme.IcoReport;
            StartPosition = FormStartPosition.CenterParent;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1180, work.Width), Math.Min(780, work.Height));
            MinimumSize = new Size(Math.Min(900, work.Width), Math.Min(560, work.Height));
            BackColor = AppBack;
            KeyPreview = true;

            // ---- Toolbar: report kind, search, Show filter ----
            _segMode = new SegmentPicker(new[] { "All Files", "By File", "By Faculty" }) { Margin = new Padding(0, 4, 16, 0) };
            _segMode.SelectedIndex = (int)mode;
            _segMode.SelectedIndexChanged += (s, e) =>
            {
                if (_segMode.SelectedIndex < 0 || (StudentReportMode)_segMode.SelectedIndex == _mode) return;
                _mode = (StudentReportMode)_segMode.SelectedIndex;
                ShowReport();
            };

            _txtSearch = new TextBox { Width = 230, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 5, 14, 0) };
            _txtSearch.HandleCreated += (s, e) => SetCueBanner(_txtSearch, "Search ID, name, faculty, file or RFID…  (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => ShowStudents();

            _cboShow = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 4, 14, 0) };
            _cboShow.Items.AddRange(new object[] { "All fully paid", "With photo", "Without photo" });
            _cboShow.SelectedIndex = 0;
            _cboShow.SelectedIndexChanged += (s, e) => ShowStudents();

            var toolbar = ModalUi.Toolbar();
            toolbar.Controls.Add(_segMode);
            toolbar.Controls.Add(_txtSearch);
            toolbar.Controls.Add(new Label { Text = "Show", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 8, 0, 0) });
            toolbar.Controls.Add(_cboShow);
            toolbar.Controls.Add(ModalUi.ToolButton("Refresh", (s, e) => Reload()));

            var tip = new ToolTip();
            tip.SetTip(_segMode, "All Files: every Excel file as one list  ·  By File: one line per Excel file  ·  By Faculty: one line per faculty");

            // ---- Stat tiles ----
            _statPaid = new StatCard("Fully paid", Theme.IcoPeople, Theme.VioletA, Theme.VioletB);
            _statWith = new StatCard("With photo", Theme.IcoPhoto, GreenA, GreenB);
            _statWithout = new StatCard("Without photo", Theme.IcoWarning, Theme.CoralA, Theme.CoralB);
            var stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 116, ColumnCount = 3, RowCount = 1, BackColor = AppBack,
                Padding = new Padding(4, 2, 4, 0)
            };
            for (int i = 0; i < 3; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            stats.Controls.Add(_statPaid, 0, 0);
            stats.Controls.Add(_statWith, 1, 0);
            stats.Controls.Add(_statWithout, 2, 0);

            // ---- Summary table (By File / By Faculty) ----
            _groupGrid = NewGrid();
            _groupGrid.MultiSelect = false;
            _groupGrid.SelectionChanged += (s, e) => { if (!_filling) { ShowStudents(); UpdateStats(); } };
            _groupGrid.CellFormatting += FormatGroupCell;

            // ---- Students ----
            _lblStudents = new Label
            {
                Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false,
                Padding = new Padding(16, 0, 16, 0), BackColor = SurfaceAlt, ForeColor = TextMuted, Font = BoldFont
            };
            _studentGrid = Lang.Keep(NewGrid());
            _studentGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _studentGrid.MultiSelect = true;   // Ctrl+C copies the selected rows
            _studentGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            _studentGrid.RowTemplate.Height = 28;
            _studentGrid.CellFormatting += FormatStudentCell;
            _studentGrid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenPhotoOf(e.RowIndex); };
            AddStudentColumns();

            _lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextMuted, BackColor = Surface,
                Visible = false, UseMnemonic = false
            };
            var studentHost = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
            studentHost.Controls.Add(_studentGrid);
            studentHost.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();
            studentHost.Controls.Add(_lblStudents);

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6, BackColor = Theme.Border
            };
            _split.Panel1.BackColor = Surface;
            _split.Panel2.BackColor = Surface;
            _split.Panel1.Controls.Add(_groupGrid);
            _split.Panel2.Controls.Add(studentHost);
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 10), BackColor = AppBack };
            body.Controls.Add(_split);

            // ---- Status + footer ----
            _lblStatus = new Label { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblStatus);

            var footer = ModalUi.Footer();
            _btnExport = ModalUi.Button("Export to Excel…", PillKind.Primary, (s, e) => ExportExcel());
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnPhotoFolder = ModalUi.Button("Open Photo Folder", PillKind.Secondary, (s, e) => OpenPhotoFolder());
            Button btnFolder = ModalUi.Button("Show Excel Folder", PillKind.Secondary, (s, e) => OpenExcelFolder());
            footer.Controls.Add(_btnExport);
            footer.Controls.Add(btnClose);
            footer.Controls.Add(_btnPhotoFolder);
            footer.Controls.Add(btnFolder);   // right to left: Show Excel Folder | Open Photo Folder | Close | Export to Excel…
            tip.SetTip(_btnExport, "Save the whole report as an Excel workbook: a Summary sheet, and the students with and without a photo (Ctrl+S)");
            _btnExport.Visible = Session.Can(Permission.ExportReports);   // Export Reports (MainForm.Roles.cs)
            tip.SetTip(_btnPhotoFolder, "Open the photo folder in Windows Explorer");
            tip.SetTip(btnFolder, "Open the Excel folder the report reads in Windows Explorer");

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(body);
            Controls.Add(stats);
            Controls.Add(toolbar);
            Controls.Add(_lblStatus);
            Controls.Add(footer);

            Reload();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutSplit();
            if (_studentGrid.Rows.Count > 0) _studentGrid.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.S: ExportExcel(); return true;
                case Keys.Control | Keys.F: _txtSearch.Focus(); _txtSearch.SelectAll(); return true;
                case Keys.F5: Reload(); return true;
                case Keys.Escape:
                    // First Esc clears the search, the next one closes the window.
                    if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                    else Close();
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ===================== Reading =====================
        /// <summary>Reads every workbook of the Excel folder again (Refresh / F5), then shows the report.</summary>
        private void Reload()
        {
            Cursor = Cursors.WaitCursor;
            try { Read(); }
            finally { Cursor = Cursors.Default; }
            ShowReport();
        }

        private void Read()
        {
            _folder = StudentFilesForm.ResolveFolder(_settings, StudentFileKind.Excel);
            _photoFolder = (_settings.PhotoFolder ?? "").Trim();
            _books = new List<WorkbookInfo>();
            _all = new List<Entry>();
            _allStudents = _duplicates = 0;

            HashSet<string> photos = PhotoIds(_photoFolder);
            var loaded = new List<List<Student>>();   // every student of each readable workbook, in file order
            foreach (string path in ExcelFiles(_folder))
            {
                var book = new WorkbookInfo { Path = path, Name = Path.GetFileName(path) };
                _books.Add(book);
                List<Student> students;
                try { students = ExcelStudentLoader.Load(path); }
                catch (Exception ex) when (IsReadError(ex))
                {
                    book.Error = string.Equals(Path.GetExtension(path), ".xls", StringComparison.OrdinalIgnoreCase)
                        ? Lang.T("Old .xls format: save it as .xlsx")
                        : Lang.F("Cannot read: {0}", FirstLine(ex.Message));
                    continue;
                }
                loaded.Add(students);
                book.Students = students.Count;
                book.HasFeeColumn = FeeStatus.ListHasColumn(students);
                foreach (Student s in students)
                {
                    if (!FeeStatus.IsPaid(s)) continue;   // the note: only students who paid in full
                    string id = (s.StudentId ?? "").Trim();
                    book.Paid.Add(new Entry
                    {
                        Student = s, File = book.Name, Faculty = FacultyOf(s),
                        HasPhoto = id.Length > 0 && photos.Contains(id)
                    });
                }
            }

            // All Files / By Faculty: one list over every workbook; an NPIC-ID already in an earlier file counts once
            // (as Load All Students does). Rows without an ID are all kept.
            var seenPaid = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (WorkbookInfo book in _books.Where(b => b.Error == null))
            {
                foreach (Entry e in book.Paid)
                {
                    string id = (e.Student.StudentId ?? "").Trim();
                    if (id.Length > 0 && !seenPaid.Add(id)) { _duplicates++; continue; }
                    _all.Add(e);
                }
            }

            // Every student of the folder, paid or not (an ID once): the "Students" column and "of N students" on the tile.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _facultyStudents = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (List<Student> students in loaded)
            {
                foreach (Student s in students)
                {
                    string id = (s.StudentId ?? "").Trim();
                    if (id.Length > 0 && !seen.Add(id)) continue;
                    _allStudents++;
                    string faculty = FacultyOf(s);
                    int n;
                    _facultyStudents.TryGetValue(faculty, out n);
                    _facultyStudents[faculty] = n + 1;
                }
            }
        }

        /// <summary>Students per faculty over every workbook, paid or not (an NPIC-ID once).</summary>
        private Dictionary<string, int> _facultyStudents = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The workbooks of the Excel Files folder (.xlsx / .xlsm / .xls, not Excel's ~$ lock files), by name.</summary>
        internal static List<string> ExcelFiles(string folder)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
            try
            {
                list.AddRange(Directory.GetFiles(folder).Where(StudentFileKind.Excel.Matches));
            }
            catch (Exception ex) when (IsFileError(ex)) { return list; }
            list.Sort((a, b) => NaturalCompare(Path.GetFileName(a), Path.GetFileName(b)));
            return list;
        }

        /// <summary>NPIC-IDs that have a photo: file names of the photo folder with a photo extension, read once.</summary>
        internal static HashSet<string> PhotoIds(string folder)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return ids;
            try
            {
                foreach (string f in Directory.EnumerateFiles(folder))
                {
                    string ext = Path.GetExtension(f);
                    if (PhotoExtensions.Any(x => string.Equals(x, ext, StringComparison.OrdinalIgnoreCase)))
                        ids.Add(Path.GetFileNameWithoutExtension(f));
                }
            }
            catch (Exception ex) when (IsFileError(ex)) { /* unreadable folder: nobody has a photo */ }
            return ids;
        }

        private static string FacultyOf(Student s)
        {
            string f = string.Join(" ", (s.Faculty ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return f.Length == 0 ? NoFaculty : f;
        }

        // ===================== Groups =====================
        private List<Group> BuildGroups()
        {
            var groups = new List<Group>();
            if (_mode == StudentReportMode.ByFile)
            {
                foreach (WorkbookInfo b in _books)
                {
                    groups.Add(new Group
                    {
                        Name = b.Name, Students = b.Students, Paid = b.Paid,
                        Note = b.Error ?? (b.HasFeeColumn ? (b.Students == 0 ? Lang.T("No students yet") : null)
                                                           : Lang.T("No fee_status column: nobody counts as paid"))
                    });
                }
                groups.Add(new Group
                {
                    Name = Lang.T("Total"), IsTotal = true, Students = groups.Sum(g => g.Students),
                    Paid = groups.SelectMany(g => g.Paid).ToList(),
                    Note = _duplicates > 0 ? Lang.F("{0} student(s) are in more than one file", _duplicates) : null
                });
            }
            else if (_mode == StudentReportMode.ByFaculty)
            {
                foreach (IGrouping<string, Entry> g in _all.GroupBy(e => e.Faculty, StringComparer.OrdinalIgnoreCase))
                {
                    int students;
                    _facultyStudents.TryGetValue(g.Key, out students);
                    groups.Add(new Group { Name = g.Key == NoFaculty ? Lang.T(NoFaculty) : g.Key, Students = students, Paid = g.ToList() });
                }
                // Faculties where nobody paid in full still get a line (0 paid).
                foreach (KeyValuePair<string, int> f in _facultyStudents)
                    if (!_all.Any(e => string.Equals(e.Faculty, f.Key, StringComparison.OrdinalIgnoreCase)))
                        groups.Add(new Group { Name = f.Key == NoFaculty ? Lang.T(NoFaculty) : f.Key, Students = f.Value });
                groups.Sort((a, b) =>
                {
                    bool na = a.Name == Lang.T(NoFaculty), nb = b.Name == Lang.T(NoFaculty);
                    return na != nb ? (na ? 1 : -1) : NaturalCompare(a.Name, b.Name);
                });
                groups.Add(new Group { Name = Lang.T("Total"), IsTotal = true, Students = _allStudents, Paid = _all.ToList() });
            }
            else
            {
                groups.Add(new Group { Name = Lang.T("All files"), IsTotal = true, Students = _allStudents, Paid = _all.ToList() });
            }
            return groups;
        }

        private Group SelectedGroup
        {
            get
            {
                if (_groups.Count == 0) return null;
                if (_mode == StudentReportMode.AllFiles || _groupGrid.CurrentRow == null) return _groups[_groups.Count - 1];
                return _groupGrid.CurrentRow.Tag as Group ?? _groups[_groups.Count - 1];
            }
        }

        // ===================== View =====================
        private void ShowReport()
        {
            if (_segMode.SelectedIndex != (int)_mode) _segMode.SelectedIndex = (int)_mode;
            Subtitle = _mode == StudentReportMode.ByFile ? "Fully paid students with and without a photo, by Excel file"
                     : _mode == StudentReportMode.ByFaculty ? "Fully paid students with and without a photo, by faculty"
                     : "Fully paid students with and without a photo, all Excel files together";
            _groups = BuildGroups();

            bool grouped = _mode != StudentReportMode.AllFiles;
            _split.Panel1Collapsed = !grouped;
            _filling = true;
            try
            {
                FillGroupGrid();
                if (grouped && _groupGrid.Rows.Count > 0)
                {
                    // Total (last line) selected: every student shows until a line is picked.
                    _groupGrid.CurrentCell = _groupGrid.Rows[_groupGrid.Rows.Count - 1].Cells[0];
                }
            }
            finally { _filling = false; }

            LayoutSplit();
            ShowStudents();
            UpdateStats();
            UpdateStatus();
        }

        private void FillGroupGrid()
        {
            _groupGrid.SuspendLayout();
            _groupGrid.Rows.Clear();
            _groupGrid.Columns.Clear();
            _groupGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Group", HeaderText = _mode == StudentReportMode.ByFaculty ? "Faculty" : "File",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 180
            });
            AddNumberColumn(_groupGrid, "Students", "Students", 90, "Every student of the line, paid or not");
            AddNumberColumn(_groupGrid, "Paid", "Fully paid", 90, null);
            AddNumberColumn(_groupGrid, "With", "With photo", 100, null);
            AddNumberColumn(_groupGrid, "Without", "Without photo", 110, null);
            var pct = new DataGridViewTextBoxColumn { Name = "Percent", HeaderText = "Photo coverage", Width = 120, ValueType = typeof(double) };
            pct.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            pct.DefaultCellStyle.Format = "0.0%";
            _groupGrid.Columns.Add(pct);
            _groupGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Note", HeaderText = "Note", Width = 260, Visible = _mode == StudentReportMode.ByFile
            });
            foreach (DataGridViewColumn c in _groupGrid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            foreach (Group g in _groups)
            {
                int i = _groupGrid.Rows.Add(g.Name, g.Students, g.Paid.Count, g.WithPhoto, g.WithoutPhoto,
                    g.Paid.Count == 0 ? (object)null : (double)g.WithPhoto / g.Paid.Count, g.Note ?? "");
                DataGridViewRow row = _groupGrid.Rows[i];
                row.Tag = g;
                if (g.IsTotal)
                {
                    row.DefaultCellStyle.Font = BoldFont;
                    row.DefaultCellStyle.BackColor = AccentSoft;
                }
                if (!string.IsNullOrEmpty(g.Note)) row.Cells["Note"].ToolTipText = g.Note;
            }
            _groupGrid.ResumeLayout();
        }

        private void AddStudentColumns()
        {
            var number = new DataGridViewTextBoxColumn { Name = "No", HeaderText = "#", Width = 54 };
            number.DefaultCellStyle.ForeColor = TextMuted;
            number.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _studentGrid.Columns.Add(number);
            AddText(_studentGrid, "Id", Lang.T("NPIC-ID"), 110);
            AddText(_studentGrid, "NameKh", Lang.T("Name (Khmer)"), 170);
            AddText(_studentGrid, "NameEn", Lang.T("Name (English)"), 170);
            AddText(_studentGrid, "Gender", Lang.T("Gender"), 70);
            AddText(_studentGrid, "Faculty", Lang.T("Faculty"), 180);
            AddText(_studentGrid, "Degree", Lang.T("Degree"), 140);
            AddText(_studentGrid, "Gen", Lang.T("Generation"), 80);
            AddText(_studentGrid, "Fee", Lang.T("Fee status"), 100);
            AddText(_studentGrid, "File", Lang.T("File"), 170);
            AddText(_studentGrid, "Photo", Lang.T("Photo"), 120);
            foreach (DataGridViewColumn c in _studentGrid.Columns) c.SortMode = DataGridViewColumnSortMode.Automatic;
        }

        /// <summary>The students of the selected line, filtered by Show and the search box.</summary>
        private List<Entry> ShownEntries()
        {
            Group g = SelectedGroup;
            if (g == null) return new List<Entry>();
            IEnumerable<Entry> list = g.Paid;
            if (_cboShow.SelectedIndex == 1) list = list.Where(e => e.HasPhoto);
            else if (_cboShow.SelectedIndex == 2) list = list.Where(e => !e.HasPhoto);
            string q = _txtSearch.Text.Trim();
            if (q.Length > 0)
            {
                IReadOnlyDictionary<string, string> cards = RfidSearch.Cards(_settings);
                string card = RfidSearch.QueryKey(q);
                list = list.Where(e => Matches(e, q) || RfidSearch.Matches(cards, e.Student.StudentId, card));
            }
            return list.ToList();
        }

        private static bool Matches(Entry e, string q)
        {
            Student s = e.Student;
            foreach (string v in new[] { s.StudentId, s.NameKh, s.NameEn, s.Faculty, s.Level, s.Generation, e.File })
                if (!string.IsNullOrEmpty(v) && v.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private void ShowStudents()
        {
            if (_filling) return;
            List<Entry> list = ShownEntries();
            Group g = SelectedGroup;

            _studentGrid.SuspendLayout();
            _studentGrid.Rows.Clear();
            int n = 0;
            string yes = "✔ " + Lang.T("Has photo"), no = "✖ " + Lang.T("No photo");
            foreach (Entry e in list)
            {
                Student s = e.Student;
                int i = _studentGrid.Rows.Add(++n, s.StudentId, s.NameKh, s.NameEn, s.Gender, s.Faculty, s.Level, s.Generation,
                    FeeStatus.Value(s), e.File, e.HasPhoto ? yes : no);
                _studentGrid.Rows[i].Tag = e;
            }
            _studentGrid.ResumeLayout();

            string scope = g == null ? "" : g.Name;
            string show = _cboShow.SelectedIndex == 1 ? Lang.T("with photo")
                        : _cboShow.SelectedIndex == 2 ? Lang.T("without photo") : Lang.T("fully paid");
            _lblStudents.Text = Lang.F("Students — {0}  ·  {1} {2}", scope, list.Count.ToString("N0"), show);

            _lblEmpty.Visible = list.Count == 0;
            _lblEmpty.Text = EmptyText(g);
            _btnExport.Enabled = _all.Count > 0 || _books.Any(b => b.Error == null);
        }

        private string EmptyText(Group g)
        {
            if (_folder == null)
                return Lang.T("No Excel folder is chosen yet.\nOpen Data → Excel Files… and pick the folder with your student workbooks.");
            if (_books.Count == 0) return Lang.F("There are no Excel files in {0}.", _folder);
            if (_books.All(b => b.Error == null && !b.HasFeeColumn))
                return Lang.T("No Excel file has a fee_status column, so no student counts as fully paid.\n" +
                              "Add a fee_status column (Paid / Unpaid) to the workbooks, then click Refresh.");
            if (g != null && g.Paid.Count == 0) return Lang.T("No fully paid student here.");
            if (_txtSearch.TextLength > 0) return Lang.T("No students match the search or the “Show” filter.");
            return _cboShow.SelectedIndex == 2 ? Lang.T("Every fully paid student here has a photo.")
                 : _cboShow.SelectedIndex == 1 ? Lang.T("No fully paid student here has a photo yet.")
                 : Lang.T("No fully paid student here.");
        }

        private void UpdateStats()
        {
            Group g = SelectedGroup;
            int paid = g == null ? 0 : g.Paid.Count, with = g == null ? 0 : g.WithPhoto, without = paid - with;
            int students = g == null ? 0 : g.Students;
            _statPaid.Value = paid.ToString("N0");
            _statPaid.Caption = Lang.F("of {0} students · {1}", students.ToString("N0"), g == null ? "" : g.Name);
            _statWith.Value = with.ToString("N0");
            _statWith.Caption = paid == 0 ? Lang.T("no fully paid student") : Lang.F("{0} of the fully paid", Percent(with, paid));
            _statWithout.Value = without.ToString("N0");
            _statWithout.Caption = without == 0 ? Lang.T("nobody is missing a photo") : Lang.F("{0} still need a photo", Percent(without, paid));
        }

        private void UpdateStatus()
        {
            int read = _books.Count(b => b.Error == null);
            int failed = _books.Count - read;
            int notPaid = _books.Where(b => b.Error == null).Sum(b => b.Students - b.Paid.Count);
            var parts = new List<string>
            {
                Lang.F("{0} Excel file(s) read", read)
            };
            if (failed > 0) parts.Add(Lang.F("{0} cannot be read (left out)", failed));
            parts.Add(Lang.F("{0} not fully paid (left out)", notPaid.ToString("N0")));
            if (_duplicates > 0 && _mode != StudentReportMode.ByFile)
                parts.Add(Lang.F("{0} already in an earlier file (counted once)", _duplicates));
            _lblStatus.Text = string.Join("   ·   ", parts) + "\n" +
                Lang.F("Excel folder: {0}", _folder ?? Lang.T("(none)")) + "   ·   " +
                (string.IsNullOrEmpty(_photoFolder) ? Lang.T("No photo folder is chosen (Card → Photo Folder…)")
                    : Directory.Exists(_photoFolder) ? Lang.F("Photo folder: {0}", _photoFolder)
                    : Lang.F("Photo folder not found: {0}", _photoFolder));
            _btnPhotoFolder.Enabled = !string.IsNullOrEmpty(_photoFolder) && Directory.Exists(_photoFolder);
        }

        private void LayoutSplit()
        {
            if (_split.Panel1Collapsed || !IsHandleCreated) return;
            // The summary table shows all its lines when it can, but leaves the student list at least half the height.
            int wanted = _groupGrid.ColumnHeadersHeight + _groupGrid.Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 4;
            int max = (int)(_split.Height * 0.5);
            try { _split.SplitterDistance = Math.Max(90, Math.Min(wanted, max)); }
            catch (InvalidOperationException) { /* window too small to split: keep the default */ }
        }

        private void FormatGroupCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var g = _groupGrid.Rows[e.RowIndex].Tag as Group;
            if (g == null) return;
            string col = _groupGrid.Columns[e.ColumnIndex].Name;
            if (col == "With" && g.WithPhoto > 0) e.CellStyle.ForeColor = Success;
            else if (col == "Without" && g.WithoutPhoto > 0) e.CellStyle.ForeColor = Danger;
            else if (col == "Note" && !string.IsNullOrEmpty(g.Note)) e.CellStyle.ForeColor = g.IsTotal ? TextMuted : Warning;
            else if (col == "Percent" && g.Paid.Count > 0)
                e.CellStyle.ForeColor = g.WithoutPhoto == 0 ? Success : g.WithPhoto * 2 < g.Paid.Count ? Danger : Warning;
        }

        private void FormatStudentCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || _studentGrid.Columns[e.ColumnIndex].Name != "Photo") return;
            var entry = _studentGrid.Rows[e.RowIndex].Tag as Entry;
            if (entry == null) return;
            e.CellStyle.ForeColor = entry.HasPhoto ? Success : Danger;
            e.CellStyle.Font = BoldFont;
        }

        // ===================== Actions =====================
        private void OpenPhotoOf(int rowIndex)
        {
            var e = _studentGrid.Rows[rowIndex].Tag as Entry;
            if (e == null || !e.HasPhoto) return;
            string path = CardRenderer.FindPhoto(_photoFolder, (e.Student.StudentId ?? "").Trim());
            if (path == null) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex)) { /* no viewer for the file type */ }
        }

        private void OpenPhotoFolder() { OpenInExplorer(_photoFolder); }

        private void OpenExcelFolder() { OpenInExplorer(_folder); }

        private void OpenInExplorer(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                AppDialog.Show(this, Lang.T("The folder is not there (any more)."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Process.Start("explorer.exe", "\"" + folder + "\""); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex)) { /* Explorer could not start */ }
        }

        // ===================== Export =====================
        /// <summary>Export to Excel… (Ctrl+S): the whole report of the current kind, whatever line, search or Show is picked.</summary>
        private void ExportExcel()
        {
            if (!_btnExport.Enabled) return;
            // Checked again here (Ctrl+S, and the administrator may have taken it away while the report was open).
            if (!PermissionPrompt.Allow(this, Permission.ExportReports)) { _btnExport.Visible = false; return; }
            string kind = _mode == StudentReportMode.ByFile ? "by-file" : _mode == StudentReportMode.ByFaculty ? "by-faculty" : "all-files";
            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = Lang.T("Excel workbook (*.xlsx)") + "|*.xlsx",
                Title = Lang.T("Export the photo report"),
                FileName = "photo-report-" + kind + "-" + DateTime.Today.ToString("yyyy-MM-dd") + ".xlsx",
                OverwritePrompt = true
            })
            {
                if (!string.IsNullOrEmpty(_folder) && Directory.Exists(_folder)) dlg.InitialDirectory = _folder;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            if (_books.Any(b => string.Equals(Path.GetFullPath(b.Path), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)))
            {
                AppDialog.Show(this, Lang.T("That is one of the student workbooks. Choose another file name for the report."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                ReportExcelWriter.Write(path, BuildSheets());
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(this, Lang.F("Could not save the file:\n\n{0}\n\nIf the file is open in Excel, close it and try again.", ex.Message),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally { Cursor = Cursors.Default; }

            if (AppDialog.Show(this, Lang.F("The report is saved to:\n{0}", path) + "\n\n" + Lang.T("Open it now?"), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex))
            {
                AppDialog.Show(this, Lang.T("Is Excel, or another program for .xlsx files, installed?"), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private List<ReportSheet> BuildSheets()
        {
            string title = Lang.T(_mode == StudentReportMode.ByFile ? "Student photo report by Excel file"
                                : _mode == StudentReportMode.ByFaculty ? "Student photo report by faculty"
                                : "Student photo report — all Excel files");
            var notes = new List<string>
            {
                title,
                Lang.T("Fully paid students only (fee_status = Paid). Unpaid, partly paid and blank fee status are left out."),
                Lang.F("Created {0}", DateTime.Now.ToString(AppDate.DateTimeFormat, System.Globalization.CultureInfo.InvariantCulture)) +
                    "   ·   " + Lang.F("Excel folder: {0}", _folder ?? "") + "   ·   " + Lang.F("Photo folder: {0}", _photoFolder)
            };

            var summary = new ReportSheet { Name = Lang.T("Summary"), TitleLines = notes };
            if (_mode == StudentReportMode.AllFiles)
            {
                Group g = _groups.Last();
                int read = _books.Count(b => b.Error == null);
                summary.Header.AddRange(new[] { Lang.T("Item"), Lang.T("Value") });
                summary.Widths.AddRange(new double[] { 44, 16 });
                summary.Add(new object[] { Lang.T("Excel files read"), read });
                if (_books.Count > read) summary.Add(new object[] { Lang.T("Excel files that cannot be read (left out)"), _books.Count - read });
                summary.Add(new object[] { Lang.T("Students in the files"), g.Students });
                summary.Add(new object[] { Lang.T("Fully paid"), g.Paid.Count }, new[] { ReportCell.Bold, ReportCell.TotalNumber });
                summary.Add(new object[] { Lang.T("With photo"), g.WithPhoto });
                summary.Add(new object[] { Lang.T("Without photo"), g.WithoutPhoto });
                if (g.Paid.Count > 0)
                    summary.Add(new object[] { Lang.T("Photo coverage"), (double)g.WithPhoto / g.Paid.Count }, new[] { ReportCell.Text, ReportCell.Percent });
                summary.Add(new object[] { Lang.T("Not fully paid (left out)"), _books.Where(b => b.Error == null).Sum(b => b.Students - b.Paid.Count) });
                if (_duplicates > 0) summary.Add(new object[] { Lang.T("Already in an earlier file (counted once)"), _duplicates });
            }
            else
            {
                bool byFile = _mode == StudentReportMode.ByFile;
                summary.Header.AddRange(new[]
                {
                    Lang.T(byFile ? "File" : "Faculty"), Lang.T("Students"), Lang.T("Fully paid"), Lang.T("With photo"),
                    Lang.T("Without photo"), Lang.T("Photo coverage")
                });
                summary.Widths.AddRange(new double[] { 40, 12, 12, 13, 15, 16 });
                if (byFile) { summary.Header.Add(Lang.T("Note")); summary.Widths.Add(48); }
                foreach (Group g in _groups)
                {
                    object pct = g.Paid.Count == 0 ? (object)null : (double)g.WithPhoto / g.Paid.Count;
                    var values = new List<object> { g.Name, g.Students, g.Paid.Count, g.WithPhoto, g.WithoutPhoto, pct };
                    if (byFile) values.Add(g.Note);
                    ReportCell[] styles = null;
                    if (g.IsTotal)
                        styles = new[] { ReportCell.TotalText, ReportCell.TotalNumber, ReportCell.TotalNumber, ReportCell.TotalNumber,
                                         ReportCell.TotalNumber, ReportCell.TotalPercent, ReportCell.TotalText };
                    else
                        styles = new[] { ReportCell.Text, ReportCell.Number, ReportCell.Number, ReportCell.Number, ReportCell.Number,
                                         ReportCell.Percent, ReportCell.Note };
                    summary.Add(values.ToArray(), styles);
                }
            }

            // Students sheets: every fully paid student of the report, sorted by line (File / Faculty) when grouped.
            List<Entry> students;
            if (_mode == StudentReportMode.AllFiles) students = _all;
            else students = _groups.Where(g => !g.IsTotal).SelectMany(g => g.Paid).ToList();

            return new List<ReportSheet>
            {
                summary,
                StudentSheet(Lang.T("With Photo"), title, students.Where(e => e.HasPhoto)),
                StudentSheet(Lang.T("Without Photo"), title, students.Where(e => !e.HasPhoto))
            };
        }

        private ReportSheet StudentSheet(string name, string title, IEnumerable<Entry> entries)
        {
            List<Entry> list = entries.ToList();
            var sheet = new ReportSheet
            {
                Name = name, AutoFilter = true,
                TitleLines = new List<string> { title + "  —  " + name, Lang.F("{0} fully paid student(s)", list.Count.ToString("N0")) }
            };
            bool byFaculty = _mode == StudentReportMode.ByFaculty, byFile = _mode == StudentReportMode.ByFile;
            sheet.Header.Add("#"); sheet.Widths.Add(7);
            if (byFile) { sheet.Header.Add(Lang.T("File")); sheet.Widths.Add(30); }
            if (byFaculty) { sheet.Header.Add(Lang.T("Faculty")); sheet.Widths.Add(30); }
            sheet.Header.AddRange(new[] { Lang.T("NPIC-ID"), Lang.T("Name (Khmer)"), Lang.T("Name (English)"), Lang.T("Gender") });
            sheet.Widths.AddRange(new double[] { 14, 26, 24, 9 });
            if (!byFaculty) { sheet.Header.Add(Lang.T("Faculty")); sheet.Widths.Add(30); }
            sheet.Header.AddRange(new[] { Lang.T("Degree"), Lang.T("Generation"), Lang.T("Fee status") });
            sheet.Widths.AddRange(new double[] { 24, 11, 12 });
            if (!byFile) { sheet.Header.Add(Lang.T("File")); sheet.Widths.Add(30); }
            sheet.Header.Add(Lang.T("Photo")); sheet.Widths.Add(14);

            int n = 0;
            string yes = Lang.T("Has photo"), no = Lang.T("No photo");
            foreach (Entry e in list)
            {
                Student s = e.Student;
                var values = new List<object> { ++n };
                var styles = new List<ReportCell> { ReportCell.Number };
                if (byFile) { values.Add(e.File); styles.Add(ReportCell.Text); }
                if (byFaculty) { values.Add(e.Faculty == NoFaculty ? Lang.T(NoFaculty) : e.Faculty); styles.Add(ReportCell.Text); }
                values.AddRange(new object[] { s.StudentId, s.NameKh, s.NameEn, s.Gender });
                styles.AddRange(new[] { ReportCell.Text, ReportCell.Text, ReportCell.Text, ReportCell.Text });
                if (!byFaculty) { values.Add(s.Faculty); styles.Add(ReportCell.Text); }
                values.AddRange(new object[] { s.Level, s.Generation, FeeStatus.Value(s) });
                styles.AddRange(new[] { ReportCell.Text, ReportCell.Text, ReportCell.Text });
                if (!byFile) { values.Add(e.File); styles.Add(ReportCell.Text); }
                values.Add(e.HasPhoto ? yes : no);
                styles.Add(e.HasPhoto ? ReportCell.Good : ReportCell.Bad);
                sheet.Add(values.ToArray(), styles.ToArray());
            }
            return sheet;
        }

        // ===================== Helpers =====================
        private static DataGridView NewGrid()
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
                // Ctrl+A, Ctrl+C would copy the whole report: only with Export Reports (MainForm.Roles.cs)
                ClipboardCopyMode = Session.Can(Permission.ExportReports)
                    ? DataGridViewClipboardCopyMode.EnableWithAutoHeaderText
                    : DataGridViewClipboardCopyMode.Disable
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

        private static void AddText(DataGridView grid, string name, string header, int width)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = width });
        }

        private static void AddNumberColumn(DataGridView grid, string name, string header, int width, string tip)
        {
            var c = new DataGridViewTextBoxColumn { Name = name, HeaderText = header, Width = width, ValueType = typeof(int) };
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.DefaultCellStyle.Format = "N0";
            if (tip != null) c.ToolTipText = tip;
            grid.Columns.Add(c);
        }

        private static string Percent(int part, int whole)
        {
            return whole == 0 ? "0 %" : ((double)part / whole).ToString("0.0 %", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>"File 2" before "File 10": digit runs compare as numbers, the rest ignoring case.</summary>
        internal static int NaturalCompare(string a, string b)
        {
            a = a ?? ""; b = b ?? "";
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string na = a.Substring(si, i - si).TrimStart('0'), nb = b.Substring(sj, j - sj).TrimStart('0');
                    int c = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : string.CompareOrdinal(na, nb);
                    if (c != 0) return c;
                }
                else
                {
                    int c = string.Compare(a[i].ToString(), b[j].ToString(), StringComparison.CurrentCultureIgnoreCase);
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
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

        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T(text));
        }
    }
}
