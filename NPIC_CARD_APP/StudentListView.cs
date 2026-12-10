using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Student list: every student the main window works with (the loaded list after the SQL data filter) as one table,
    /// shown in the main window in place of the card preview, like the Student Dashboard (Cards | Students | Dashboard in
    /// the greeting row, or All Students in the top bar).
    ///   Search:  NPIC-ID, Khmer or English name, faculty, degree or generation (Ctrl+F; Esc clears it).
    ///   Filters: one faculty and / or one generation.
    ///   Columns: details of the student, fee status (when the list has a fee_status column), photo in the photo folder
    ///            and card printed (the front side is in the print history). A click on a column header sorts by it.
    /// Double-click a student, or press Enter, to see their card (<see cref="StudentOpened"/>). Export to Excel… (Ctrl+S)
    /// saves the rows shown.
    /// </summary>
    internal sealed class StudentListView : UserControl
    {
        private const string Caption = "Student List";
        private const string NoFaculty = "(No faculty)", NoGeneration = "(No generation)", NoTag = "(No tag)";

        /// <summary>One student and what the list knows about them, read once per refresh.</summary>
        private sealed class Row
        {
            public Student Student;
            public string Faculty, Generation, Fee;
            public bool HasPhoto, Printed, Paid;
            public List<string> Tags;   // Student Tags (student-tags.csv), in the order they were added
            public string Search;       // every searchable value, lower case
        }

        private enum Col { Id, NameKh, NameEn, Gender, Dob, Faculty, Degree, Generation, Fee, Photo, Printed, Tags }

        /// <summary>A student was double-clicked (or Enter pressed on them): the main window shows their card.</summary>
        public event Action<Student> StudentOpened;

        /// <summary>The Tags cell of a student was double-clicked: the main window opens Student Tags on them.</summary>
        public event Action<Student> TagsOpened;

        private readonly AppSettings _settings;
        private List<Student> _loaded = new List<Student>();
        private List<Row> _rows = new List<Row>();    // every student of the list
        private List<Row> _shown = new List<Row>();   // narrowed by the search and the filters, in the sort order
        private string _photoFolder = "", _tagError;
        private Dictionary<string, Color> _tagColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        private bool _hasFeeColumn, _filling;
        private Col _sortCol = Col.Id;
        private bool _sortDesc;

        // ===================== UI =====================
        private const int RowHeight = 36;
        private const string IcoClear = "";   // Clear (Segoe Fluent Icons / MDL2 Assets): Show Everyone
        private readonly SearchField _search;
        private readonly TextBox _txtSearch;
        private readonly FilterDropDown _cboFaculty, _cboGeneration, _cboTag;
        private readonly MetricCard _statStudents, _statPhoto, _statPrinted, _statTagged;
        private readonly DataGridView _grid;
        private readonly TableHeader _header;
        private readonly EmptyState _empty;
        private readonly Label _lblStatus;
        private string _headingText = "";
        private int _hoverRow = -1;
        private readonly Button _btnExport;
        private readonly RefreshButton _btnRefresh;
        private readonly ToolTip _tip;
        private readonly Timer _searchDelay = new Timer { Interval = 180 };

        public StudentListView(AppSettings settings)
        {
            _settings = settings;
            DoubleBuffered = true;
            BackColor = Theme.AppBack;
            Margin = new Padding(0);
            var tip = _tip = new ToolTip();

            // ---- Figure cards (of the students shown): icon, title, value, and a bar with the share ----
            _statStudents = new MetricCard("Students", Theme.IcoPeople, Theme.Accent);
            _statPhoto = new MetricCard("With photo", Theme.IcoPhoto, Theme.PinkA);
            _statPrinted = new MetricCard("Card printed", Theme.IcoPrint, Theme.CoralA);
            _statTagged = new MetricCard("Tagged", Theme.IcoTag, DashboardColors.Good);
            var stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 124, ColumnCount = 4, RowCount = 1, BackColor = Theme.AppBack,
                Padding = new Padding(0), Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            MetricCard[] tiles = { _statStudents, _statPhoto, _statPrinted, _statTagged };
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].Dock = DockStyle.Fill;
                tiles[i].Margin = new Padding(0);
                stats.Controls.Add(tiles[i], i, 0);
            }

            // ---- Toolbar inside the card: search, faculty, generation and tag filters | Refresh, Export to Excel… ----
            _search = new SearchField(Theme.UiFont(9.75f))
            {
                Width = 300, Height = 38, Margin = new Padding(0, 0, 10, 0), Chip = "Ctrl+F", Clearable = true, FocusFill = true
            };
            _txtSearch = _search.Box;
            _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search ID, name, faculty, tag…");
            _txtSearch.TextChanged += (s, e) => { _searchDelay.Stop(); _searchDelay.Start(); };
            _searchDelay.Tick += (s, e) => { _searchDelay.Stop(); ShowRows(); };
            tip.SetTip(_txtSearch, "Find students by NPIC-ID, Khmer or English name, faculty, degree, generation or tag (Esc clears it)");

            // The first choice of each box names it ("All faculties"…), so the boxes need no labels; a filter in use turns violet.
            _cboFaculty = FilterBox(Theme.IcoGroup, "Faculty", 190);
            _cboGeneration = FilterBox(Theme.IcoPeople, "Generation", 140);
            _cboTag = FilterBox(Theme.IcoTag, "Tag", 150);
            tip.SetTip(_cboFaculty, "Show only the students of this faculty");
            tip.SetTip(_cboGeneration, "Show only the students of this generation");
            tip.SetTip(_cboTag, "Show only the students with this tag, or the ones with no tag yet");

            Button everyone = ModalUi.IconTool(IcoClear, "Show Everyone", (s, e) => ClearFilters());
            tip.SetTip(everyone, "Clear the search and the faculty, generation and tag filters");

            var filters = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Surface, Padding = new Padding(0), Margin = new Padding(0)
            };
            filters.Controls.Add(_search);
            filters.Controls.Add(_cboFaculty);
            filters.Controls.Add(_cboGeneration);
            filters.Controls.Add(_cboTag);
            filters.Controls.Add(everyone);

            var toolbar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Surface };
            toolbar.Controls.Add(filters);
            toolbar.Layout += (s, e) => FitToolbar(toolbar, filters, everyone);

            // ---- Card header: icon, "Student list" with the count in a pill, what is shown | Refresh, Export ----
            _header = Lang.Keep(new TableHeader { Dock = DockStyle.Fill, Margin = new Padding(0) });
            _btnRefresh = new RefreshButton { Margin = new Padding(0, 0, 4, 0) };
            _btnRefresh.Click += (s, e) => RefreshByUser();
            _btnExport = BuildExportButton(tip);
            var actions = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                BackColor = Theme.Surface, Padding = new Padding(0), Margin = new Padding(12, 0, 0, 0)
            };
            actions.Controls.Add(_btnRefresh);
            actions.Controls.Add(_btnExport);
            var headerRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 58, ColumnCount = 2, RowCount = 1, BackColor = Theme.Surface,
                Padding = new Padding(0, 0, 0, 4), Margin = new Padding(0)
            };
            headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            headerRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            headerRow.Controls.Add(_header, 0, 0);
            headerRow.Controls.Add(actions, 1, 0);

            // ---- The table (virtual: only the rows on screen are asked for, so big lists stay fast) ----
            _grid = StudentGroupsForm.NewGrid();
            _grid.VirtualMode = true;
            _grid.MultiSelect = false;
            _grid.RowTemplate.Height = RowHeight;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            // Cell text starts where the header text does (HeaderPad), so every column reads as one straight line.
            _grid.DefaultCellStyle.Padding = new Padding(HeaderPad - 2, 0, 6, 0);
            // The header is drawn here (PaintHeader): a rounded band, quiet labels, the sorted column in the accent colour.
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersHeight = HeaderHeight;
            _grid.CellMouseEnter += (s, e) =>
            {
                if (e.RowIndex == -1) SetHeaderHover(e.ColumnIndex);
                else SetHoverRow(e.RowIndex);
            };
            _grid.CellMouseLeave += (s, e) => { if (e.RowIndex == -1) SetHeaderHover(-1); };
            _grid.MouseLeave += (s, e) => { SetHeaderHover(-1); SetHoverRow(-1); };
            // The row under the mouse turns a shade darker; the selected one is a soft accent with a bar at its left.
            _grid.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.TextMain;
            // Fixed columns keep their width; the text columns share the rest, so the table fits the window without a
            // sideways scroll bar (until the window gets too narrow for their minimum widths).
            AddColumn(Col.Id, "NPIC-ID", 104, 0);
            AddColumn(Col.NameKh, "Name (KH)", 120, 17);
            AddColumn(Col.NameEn, "Name (EN)", 120, 17);
            AddColumn(Col.Gender, "Sex", 56, 0);
            AddColumn(Col.Dob, "Date of birth", 110, 0);
            AddColumn(Col.Faculty, "Faculty", 130, 20);
            AddColumn(Col.Degree, "Degree", 90, 14);
            AddColumn(Col.Generation, "Gen.", 60, 0);
            AddColumn(Col.Fee, "Fee status", 96, 0);
            AddColumn(Col.Photo, "Photo", 70, 0, true);
            AddColumn(Col.Printed, "Printed", 76, 0, true);
            AddColumn(Col.Tags, "Tags", 110, 18);
            _grid.Columns[(int)Col.Id].DefaultCellStyle.Font = Theme.UiFont(9f, true);
            _grid.Columns[(int)Col.Tags].ToolTipText = Lang.T("Double-click to add or remove tags (Student Tags, Ctrl+Shift+J)");
            _grid.CellValueNeeded += GridValueNeeded;
            _grid.CellFormatting += GridFormatting;
            _grid.CellPainting += GridPainting;
            _grid.ColumnHeaderMouseClick += (s, e) => SortBy((Col)e.ColumnIndex);
            _grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (e.ColumnIndex == (int)Col.Tags) OpenTags();
                else OpenCurrent();
            };

            // Nothing to show: an icon and a line in the middle of the table, under the column headers.
            _empty = Lang.Keep(new EmptyState
            {
                Visible = false, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            });
            _grid.Controls.Add(_empty);
            _grid.Resize += (s, e) => PlaceEmptyLabel();

            // ---- Card footer: the notes and the keys, under a hairline ----
            _lblStatus = Lang.Keep(new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, Font = Theme.Small,
                ForeColor = Theme.TextMuted, BackColor = Theme.Surface, Padding = new Padding(2, 1, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            });
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Theme.Surface };
            footer.Controls.Add(_lblStatus);
            footer.Controls.Add(Hairline(DockStyle.Top));

            var card = new ShadowCard(new Padding(20, 10, 20, 4));
            // Docking runs in reverse add order: the fill control first, the edges last.
            card.Controls.Add(_grid);
            card.Controls.Add(footer);
            card.Controls.Add(Gap(10));
            card.Controls.Add(toolbar);
            card.Controls.Add(Gap(12));
            card.Controls.Add(Hairline(DockStyle.Top));
            card.Controls.Add(headerRow);

            Controls.Add(card);
            Controls.Add(stats);
        }

        private static Panel Hairline(DockStyle dock)
        {
            return new Panel { Dock = dock, Height = 1, BackColor = Theme.GridLine, Margin = new Padding(0) };
        }

        private static Panel Gap(int height)
        {
            return new Panel { Dock = DockStyle.Top, Height = height, BackColor = Theme.Surface, Margin = new Padding(0) };
        }

        private FilterDropDown FilterBox(string glyph, string name, int width)
        {
            var box = Lang.Keep(new FilterDropDown(glyph)
            {
                Width = width, Height = 38, Margin = new Padding(0, 0, 10, 0), AccessibleName = Lang.T(name)
            });
            box.SelectedIndexChanged += (s, e) => { if (!_filling) ShowRows(); };
            return box;
        }

        /// <param name="fill">0 = fixed width; otherwise the column shares the free width by this weight.</param>
        /// <param name="centre">Header and cells centred (the ✓ columns).</param>
        private void AddColumn(Col col, string header, int width, float fill, bool centre = false)
        {
            var c = new DataGridViewTextBoxColumn
            {
                Name = col.ToString(), HeaderText = header, Width = width, MinimumWidth = Math.Min(width, 60),
                SortMode = DataGridViewColumnSortMode.Programmatic
            };
            if (fill > 0)
            {
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                c.FillWeight = fill;
                c.MinimumWidth = width;
            }
            if (centre)
            {
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            _grid.Columns.Add(c);
        }

        private bool _fitting;

        /// <summary>
        /// The search box and the filter boxes share the toolbar's width: full size on a wide window, narrower (down to a
        /// minimum) on a small one, so Show Everyone stays in the card. Every control is centred on the row.
        /// </summary>
        private void FitToolbar(Panel toolbar, FlowLayoutPanel filters, Control everyone)
        {
            if (_fitting) return;
            _fitting = true;
            try
            {
                Control[] boxes = { _search, _cboFaculty, _cboGeneration, _cboTag };
                int[] full = { 300, 190, 140, 150 }, least = { 170, 110, 90, 100 };
                int room = toolbar.ClientSize.Width - everyone.Width - 12 - boxes.Sum(b => b.Margin.Horizontal);
                double scale = Math.Min(1.0, Math.Max(0, room) / (double)full.Sum());
                for (int i = 0; i < boxes.Length; i++)
                {
                    int w = Math.Max(least[i], (int)(full[i] * scale));
                    if (boxes[i].Width != w) boxes[i].Width = w;
                }
                foreach (Control c in filters.Controls)
                {
                    int top = Math.Max(0, (toolbar.Height - c.Height) / 2);
                    if (c.Margin.Top != top) c.Margin = new Padding(c.Margin.Left, top, c.Margin.Right, 0);
                }
            }
            finally { _fitting = false; }
        }

        private void PlaceEmptyLabel()
        {
            int top = _grid.ColumnHeadersHeight;
            _empty.Bounds = new Rectangle(0, top, _grid.ClientSize.Width, Math.Max(0, _grid.ClientSize.Height - top));
        }

        /// <summary>Shows <paramref name="loaded"/> (the students the main window works with), reading photos and prints again.</summary>
        public void ShowStudents(List<Student> loaded)
        {
            _loaded = loaded ?? new List<Student>();
            Reload();
        }

        /// <summary>Main window keys while the list is shown: Ctrl+F searches, Ctrl+S exports, F5 reads again, Enter opens.</summary>
        public bool HandleKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.F: _txtSearch.Focus(); _txtSearch.SelectAll(); return true;
                case Keys.Control | Keys.S: ExportExcel(); return true;
                case Keys.F5: RefreshByUser(); return true;
                case Keys.Enter:
                    if (_grid.Focused) { OpenCurrent(); return true; }
                    if (_txtSearch.Focused) { ShowRowsNow(); _grid.Focus(); return true; }
                    return false;
                case Keys.Down:
                    if (_txtSearch.Focused && _shown.Count > 0) { ShowRowsNow(); _grid.Focus(); return true; }
                    return false;
                case Keys.Escape:
                    if (_txtSearch.TextLength > 0) { _txtSearch.Clear(); ShowRowsNow(); return true; }
                    return false;   // the main window goes back to the cards
            }
            return false;
        }

        /// <summary>The search waits a moment while typing; Enter / ↓ / Esc apply it at once.</summary>
        private void ShowRowsNow()
        {
            if (!_searchDelay.Enabled) return;
            _searchDelay.Stop();
            ShowRows();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _searchDelay.Dispose();
                _copiedTimer.Dispose();
                if (_exportMenu != null) _exportMenu.Dispose();
            }
            base.Dispose(disposing);
        }

        // ===================== Reading =====================
        /// <summary>Reads the photo folder and the print history again (Refresh / F5), then shows the list.</summary>
        public void Reload()
        {
            Form form = FindForm();
            if (form != null) form.Cursor = Cursors.WaitCursor;
            try { Read(); }
            finally { if (form != null) form.Cursor = Cursors.Default; }
            FillFilters();
            ShowRows();
            _tip.SetTip(_btnRefresh, "Read the photo folder, the print history and the tags again (F5)\n" +
                                     Lang.F("Last read at {0}", DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture)));
        }

        /// <summary>Refresh / F5: read everything again, and the button confirms it (one turn, then a green ✓).</summary>
        private void RefreshByUser()
        {
            Reload();
            _btnRefresh.PlayDone();
        }

        private void Read()
        {
            _photoFolder = (_settings.PhotoFolder ?? "").Trim();
            HashSet<string> photos = StudentReportForm.PhotoIds(_photoFolder);
            HashSet<string> printed = FrontPrintedIds();
            Dictionary<string, StudentTagEntry> tags = LoadTags();
            _hasFeeColumn = FeeStatus.ListHasColumn(_loaded);
            _rows = _loaded.Select(s =>
            {
                string id = (s.StudentId ?? "").Trim();
                StudentTagEntry entry;
                var row = new Row
                {
                    Student = s,
                    Faculty = Clean(s.Faculty, NoFaculty),
                    Generation = Clean(s.Generation, NoGeneration),
                    Fee = FeeStatus.Value(s),
                    Paid = FeeStatus.IsPaid(s),
                    HasPhoto = id.Length > 0 && photos.Contains(id),
                    Printed = id.Length > 0 && printed.Contains(id),
                    Tags = id.Length > 0 && tags.TryGetValue(id, out entry) && entry.Tags != null ? entry.Tags : new List<string>()
                };
                row.Search = string.Join("\n", s.StudentId, s.NameKh, s.NameEn, s.Faculty, s.Level, s.Generation,
                                         string.Join("\n", row.Tags)).ToLowerInvariant();
                return row;
            }).ToList();
            _grid.Columns[(int)Col.Fee].Visible = _hasFeeColumn;
        }

        /// <summary>StudentId → tags of the Student Tags page, and the tag colours (unreadable: nobody is tagged).</summary>
        private Dictionary<string, StudentTagEntry> LoadTags()
        {
            _tagError = null;
            try { _tagColors = StudentTags.LoadColors(); }
            catch (Exception ex) when (IsFileError(ex) || ex is InvalidDataException)
            {
                _tagColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);   // default colours
            }
            try { return StudentTags.Load(); }
            catch (Exception ex) when (IsFileError(ex) || ex is InvalidDataException)
            {
                _tagError = ex.Message;
                return new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
            }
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

        // ===================== Filters =====================
        private void FillFilters()
        {
            string faculty = FilterValue(_cboFaculty), generation = FilterValue(_cboGeneration), tag = TagFilter();
            _filling = true;
            try
            {
                Fill(_cboFaculty, "All faculties", _rows.Select(r => r.Faculty), faculty);
                Fill(_cboGeneration, "All generations", _rows.Select(r => r.Generation), generation);
                FillTags(tag);
            }
            finally { _filling = false; }
        }

        /// <summary>Tag filter: All tags, (No tag), then every tag a student of the list has.</summary>
        private void FillTags(string keep)
        {
            List<string> list = _rows.SelectMany(r => r.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            list.Sort(StudentReportForm.NaturalCompare);
            _cboTag.BeginUpdate();
            _cboTag.Items.Clear();
            _cboTag.Items.Add(Lang.T("All tags"));
            _cboTag.Items.Add(Lang.T(NoTag));
            foreach (string t in list) _cboTag.Items.Add(t);
            int index = keep == null ? 0
                      : keep.Length == 0 ? 1
                      : list.FindIndex(t => string.Equals(t, keep, StringComparison.OrdinalIgnoreCase)) + 2;
            _cboTag.SelectedIndex = index < 1 ? 0 : index;   // a tag nobody has any more: All tags
            _cboTag.EndUpdate();
        }

        /// <summary>The tag chosen in the filter: null for All tags, "" for (No tag).</summary>
        private string TagFilter()
        {
            if (_cboTag.SelectedIndex <= 0) return null;
            return _cboTag.SelectedIndex == 1 ? "" : _cboTag.SelectedItem as string;
        }

        private static bool MatchesTag(Row r, string tag)
        {
            if (tag == null) return true;
            if (tag.Length == 0) return r.Tags.Count == 0;
            return r.Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
        }

        private static void Fill(FilterDropDown box, string all, IEnumerable<string> values, string keep)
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
        private static string FilterValue(FilterDropDown box)
        {
            return box.SelectedIndex > 0 ? box.SelectedItem as string : null;
        }

        private void ClearFilters()
        {
            _filling = true;
            try
            {
                _txtSearch.Clear();
                _searchDelay.Stop();
                if (_cboFaculty.Items.Count > 0) _cboFaculty.SelectedIndex = 0;
                if (_cboGeneration.Items.Count > 0) _cboGeneration.SelectedIndex = 0;
                if (_cboTag.Items.Count > 0) _cboTag.SelectedIndex = 0;
            }
            finally { _filling = false; }
            ShowRows();
        }

        // ===================== View =====================
        /// <summary>Applies the search and the filters, sorts, and shows the rows; the selected student stays selected.</summary>
        private void ShowRows()
        {
            Student keep = CurrentStudent();
            string faculty = FilterValue(_cboFaculty), generation = FilterValue(_cboGeneration), tag = TagFilter();
            string[] words = _txtSearch.Text.ToLowerInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            _shown = _rows.Where(r => (faculty == null || string.Equals(r.Faculty, faculty, StringComparison.OrdinalIgnoreCase)) &&
                                      (generation == null || string.Equals(r.Generation, generation, StringComparison.OrdinalIgnoreCase)) &&
                                      MatchesTag(r, tag) &&
                                      words.All(w => r.Search.Contains(w)))
                          .ToList();
            Sort();

            _hoverRow = -1;
            _grid.RowCount = 0;   // drops the cached cells
            _grid.RowCount = _shown.Count;
            int index = keep == null ? -1 : _shown.FindIndex(r => r.Student == keep);
            if (index >= 0) _grid.CurrentCell = _grid.Rows[index].Cells[FirstVisibleColumn()];
            _grid.Invalidate();

            string scope = string.Join("  ·  ", new[]
            {
                words.Length == 0 ? null : Lang.F("search “{0}”", _txtSearch.Text.Trim()),
                faculty,
                generation == null ? null : Lang.F("Generation {0}", generation),
                tag == null ? null : tag.Length == 0 ? Lang.T(NoTag) : Lang.F("tag “{0}”", tag)
            }.Where(x => x != null));
            string heading = Lang.F("The list loaded in the main window: {0} students", _rows.Count.ToString("N0"));
            if (scope.Length > 0) heading += "  ·  " + Lang.F("{0} shown for {1}", _shown.Count.ToString("N0"), scope);
            _headingText = heading;
            string count = scope.Length == 0 ? _rows.Count.ToString("N0")
                         : Lang.F("{0} of {1}", _shown.Count.ToString("N0"), _rows.Count.ToString("N0"));
            _header.Set(Lang.T("Student list"), count, heading);

            UpdateStats();
            _search.Badge = words.Length == 0 ? null : Lang.F("{0} found", _shown.Count.ToString("N0"));

            _empty.Glyph = _loaded.Count == 0 ? Theme.IcoPeople : Theme.IcoSearch;
            _empty.Text = _loaded.Count == 0 ? Lang.T("No student list is loaded: load a list first (Ctrl+L)")
                        : Lang.T("No student matches the search and the filters");
            PlaceEmptyLabel();
            _empty.Visible = _shown.Count == 0;

            var notes = new List<string>();
            if (_tagError != null) notes.Add(Lang.F("Cannot read the tags: {0}", FirstLine(_tagError)));
            if (_photoFolder.Length == 0) notes.Add(Lang.T("No photo folder set: nobody counts as having a photo"));
            notes.Add(Lang.T("Double-click a student, or press Enter, to see their card"));
            notes.Add(Lang.T("Double-click the tags to change them"));
            notes.Add(Lang.T("Esc: back to the cards"));
            _lblStatus.Text = string.Join("  ·  ", notes);
            _btnExport.Enabled = _shown.Count > 0;
        }

        /// <summary>The tiles count the students shown (after the search and the filters).</summary>
        private void UpdateStats()
        {
            int n = _shown.Count;
            int male = 0, female = 0, photo = 0, printed = 0, tagged = 0;
            foreach (Row r in _shown)
            {
                string g = KhmerText.Gender(r.Student.Gender).Trim();
                if (g == "ប្រុស" || g == "ប") male++;
                else if (g == "ស្រី" || g == "ស") female++;
                if (r.HasPhoto) photo++;
                if (r.Printed) printed++;
                if (r.Tags.Count > 0) tagged++;
            }
            // Students: male | female along the bar; the others: their share of the students shown.
            _statStudents.Value = n.ToString("N0");
            _statStudents.Caption = n == _rows.Count ? Lang.F("{0} male  ·  {1} female", male.ToString("N0"), female.ToString("N0"))
                                                     : Lang.F("of {0} loaded", _rows.Count.ToString("N0"));
            _statStudents.SetBar(new[] { Share(male, n), Share(female, n) }, new[] { DashboardColors.Series1, DashboardColors.Series2 });
            SetMetric(_statPhoto, photo, n, _photoFolder.Length == 0 ? Lang.T("No photo folder set") : null);
            SetMetric(_statPrinted, printed, n, null);
            SetMetric(_statTagged, tagged, n, null);
        }

        private static void SetMetric(MetricCard card, int count, int n, string note)
        {
            card.Value = count.ToString("N0");
            card.Caption = note ?? Percent(count, n);
            card.SetBar(new[] { Share(count, n) }, new[] { card.Color });
        }

        private static float Share(int part, int whole) { return whole == 0 ? 0f : (float)part / whole; }

        private static string Percent(int part, int whole)
        {
            return whole == 0 ? "0%" : ((double)part / whole).ToString("0%", CultureInfo.InvariantCulture);
        }

        private int FirstVisibleColumn()
        {
            DataGridViewColumn c = _grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            return c == null ? 0 : c.Index;
        }

        /// <summary>A click on a column header: sort by it, or the other way round when it already is the sort.</summary>
        private void SortBy(Col col)
        {
            if (_sortCol == col) _sortDesc = !_sortDesc;
            else { _sortCol = col; _sortDesc = false; }
            ShowRows();
        }

        private void Sort()
        {
            Comparison<Row> compare;
            switch (_sortCol)
            {
                case Col.Photo: compare = (a, b) => a.HasPhoto.CompareTo(b.HasPhoto); break;
                case Col.Printed: compare = (a, b) => a.Printed.CompareTo(b.Printed); break;
                // Tagged students first (A → Z by their tags), the ones with no tag after them.
                case Col.Tags:
                    compare = (a, b) =>
                    {
                        int untagged = (a.Tags.Count == 0).CompareTo(b.Tags.Count == 0);
                        return untagged != 0 ? untagged
                             : StudentReportForm.NaturalCompare(CellText(a, Col.Tags), CellText(b, Col.Tags));
                    };
                    break;
                case Col.Dob: compare = (a, b) => DateKey(a.Student.DateOfBirth).CompareTo(DateKey(b.Student.DateOfBirth)); break;
                default: compare = (a, b) => StudentReportForm.NaturalCompare(CellText(a, _sortCol), CellText(b, _sortCol)); break;
            }
            // Ties keep the NPIC-ID order, so the list never jumps around.
            Comparison<Row> full = (a, b) =>
            {
                int c = compare(a, b);
                if (c == 0) c = StudentReportForm.NaturalCompare(a.Student.StudentId ?? "", b.Student.StudentId ?? "");
                return _sortDesc ? -c : c;
            };
            _shown.Sort(full);
            foreach (DataGridViewColumn c in _grid.Columns)
                c.HeaderCell.SortGlyphDirection = c.Index != (int)_sortCol ? SortOrder.None
                                                : _sortDesc ? SortOrder.Descending : SortOrder.Ascending;
        }

        private static DateTime DateKey(string value)
        {
            DateTime d;
            return KhmerText.TryParseDate(value, out d) ? d : DateTime.MaxValue;
        }

        /// <summary>The text of a cell (photo and printed as ✓ / —).</summary>
        private static string CellText(Row r, Col col)
        {
            Student s = r.Student;
            switch (col)
            {
                case Col.Id: return s.StudentId ?? "";
                case Col.NameKh: return s.NameKh ?? "";
                case Col.NameEn: return s.NameEn ?? "";
                case Col.Gender: return s.Gender ?? "";
                case Col.Dob: return s.DateOfBirth ?? "";
                case Col.Faculty: return s.Faculty ?? "";
                case Col.Degree: return s.Level ?? "";
                case Col.Generation: return s.Generation ?? "";
                case Col.Fee: return r.Fee ?? "";
                case Col.Photo: return r.HasPhoto ? "✓" : "—";
                case Col.Printed: return r.Printed ? "✓" : "—";
                case Col.Tags: return string.Join("  ·  ", r.Tags);
            }
            return "";
        }

        private void GridValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _shown.Count) return;
            e.Value = CellText(_shown[e.RowIndex], (Col)e.ColumnIndex);
        }

        /// <summary>The NPIC-ID in the accent colour, as a link to the card (double-click).</summary>
        private void GridFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _shown.Count) return;
            if (e.RowIndex == _hoverRow) e.CellStyle.BackColor = Theme.SurfaceHover;
            if ((Col)e.ColumnIndex == Col.Id) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Theme.Accent;
        }

        /// <summary>The row under the mouse (−1: none) is drawn a shade darker.</summary>
        private void SetHoverRow(int row)
        {
            if (row == _hoverRow) return;
            int old = _hoverRow;
            _hoverRow = row;
            if (old >= 0 && old < _grid.RowCount) _grid.InvalidateRow(old);
            if (row >= 0 && row < _grid.RowCount) _grid.InvalidateRow(row);
        }

        /// <summary>
        /// Drawn cells: photo / printed as a green ✓ badge (a muted dash when not), the fee status and the tags as coloured
        /// chips (tags in their own colour, as on the Student Tags page; "+2" when they do not all fit).
        /// </summary>
        private void GridPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex == -1 && e.ColumnIndex >= 0) { PaintHeader(e); return; }
            if (e.RowIndex < 0 || e.RowIndex >= _shown.Count || e.ColumnIndex < 0) return;
            var col = (Col)e.ColumnIndex;
            // The selected row: a short accent bar at the left of its first cell.
            if (e.ColumnIndex == FirstVisibleColumn() && (e.State & DataGridViewElementStates.Selected) != 0)
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                System.Drawing.Drawing2D.GraphicsState saved = e.Graphics.Save();
                Theme.HighQuality(e.Graphics);
                var bar = new RectangleF(e.CellBounds.X + 2, e.CellBounds.Y + 9, 3, e.CellBounds.Height - 18);
                using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(bar, 1.5f))
                using (var b = new SolidBrush(Theme.Accent))
                    e.Graphics.FillPath(b, p);
                e.Graphics.Restore(saved);
                e.Handled = true;
                return;
            }
            if (col != Col.Photo && col != Col.Printed && col != Col.Fee && col != Col.Tags) return;

            Row r = _shown[e.RowIndex];
            e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
            Graphics g = e.Graphics;
            System.Drawing.Drawing2D.GraphicsState state = g.Save();
            try
            {
                Theme.HighQuality(g);
                Rectangle cell = e.CellBounds;
                if (col == Col.Photo || col == Col.Printed)
                {
                    bool yes = col == Col.Photo ? r.HasPhoto : r.Printed;
                    if (yes) DrawCheck(g, cell);
                    else TextRenderer.DrawText(g, "—", Theme.Small, cell, Theme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                else if (col == Col.Fee)
                {
                    if (!string.IsNullOrWhiteSpace(r.Fee))
                    {
                        float x = cell.X + HeaderPad;
                        DrawChip(g, r.Fee.Trim(), r.Paid ? DashboardColors.Good : DashboardColors.Warn, ref x, cell);
                    }
                }
                else
                {
                    float x = cell.X + HeaderPad;
                    for (int i = 0; i < r.Tags.Count; i++)
                    {
                        string more = "+" + (r.Tags.Count - i).ToString(CultureInfo.InvariantCulture);
                        float room = cell.Right - 6 - x - (i < r.Tags.Count - 1 ? ChipWidth(g, more) + 4 : 0);
                        if (ChipWidth(g, r.Tags[i]) > room && i > 0)
                        {
                            DrawChip(g, more, Theme.TextMuted, ref x, cell);
                            break;
                        }
                        DrawChip(g, r.Tags[i], TagColors.Of(_tagColors, r.Tags[i]), ref x, cell);
                    }
                }
            }
            finally { g.Restore(state); }
            // The grid lines and the focus frame as the grid draws them.
            e.Paint(e.CellBounds, DataGridViewPaintParts.Border | DataGridViewPaintParts.Focus);
            e.Handled = true;
        }

        // ---------- Header ----------
        private const int HeaderHeight = 44, HeaderPad = 12, HeaderRadius = 10;
        private const string IcoArrowUp = "", IcoArrowDown = "";   // Up / Down (Segoe Fluent Icons / MDL2 Assets)
        private static readonly Font HeaderFont = Theme.UiFont(Lang.Khmer ? 8.5f : 8.25f, true);
        private int _hoverHeader = -1;

        /// <summary>
        /// One header cell: a piece of one soft band that runs under every column (rounded at both ends), the column name in
        /// small semibold muted text, and an arrow: the sorted column in the accent colour with ↑ / ↓, the column under the
        /// mouse a little darker with a faint ↑ (a click sorts by it).
        /// </summary>
        private void PaintHeader(DataGridViewCellPaintingEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle cell = e.CellBounds;
            DataGridViewColumn column = _grid.Columns[e.ColumnIndex];
            bool first = column == _grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            bool last = column == _grid.Columns.GetLastColumn(DataGridViewElementStates.Visible, DataGridViewElementStates.None);
            bool sorted = e.ColumnIndex == (int)_sortCol, hover = e.ColumnIndex == _hoverHeader;

            System.Drawing.Drawing2D.GraphicsState state = g.Save();
            try
            {
                using (var back = new SolidBrush(Theme.Surface)) g.FillRectangle(back, cell);
                g.SetClip(cell);
                Theme.HighQuality(g);
                // Straight sides run 1 px past the cell, so the pieces of the band meet without an anti-aliased seam.
                var band = new RectangleF(first ? cell.X + 0.5f : cell.X - 1, cell.Y + 4,
                                          cell.Width + (first ? -0.5f : 1) + (last ? -1.5f : 1), cell.Height - 10);
                using (System.Drawing.Drawing2D.GraphicsPath p = BandPath(band, first, last, HeaderRadius))
                using (var fill = new SolidBrush(Theme.SurfaceAlt))
                    g.FillPath(fill, p);
                // The sorted column and the one under the mouse: a pill of accent tint inside the band.
                if (hover || sorted)
                {
                    var pill = new RectangleF(cell.X + 4, band.Y + 4, cell.Width - 8, band.Height - 8);
                    if (pill.Width > 8 && pill.Height > 8)
                        using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(pill, Math.Min(8, pill.Height / 2)))
                        using (var tint = new SolidBrush(Color.FromArgb(Theme.Dark ? 48 : sorted ? 26 : 16, Theme.Accent)))
                            g.FillPath(tint, p);
                }

                Color ink = sorted ? Theme.Accent : hover ? Theme.TextMain : Theme.TextMuted;
                string text = column.HeaderText ?? "";
                bool arrow = sorted || hover;
                const int arrowW = 14;
                int textW = TextRenderer.MeasureText(g, text, HeaderFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                int room = Math.Max(0, cell.Width - HeaderPad - 6 - (arrow ? arrowW : 0));
                textW = Math.Min(textW, room);
                bool centre = column.HeaderCell.Style.Alignment == DataGridViewContentAlignment.MiddleCenter;
                int x = centre ? cell.X + (cell.Width - textW - (arrow ? arrowW : 0)) / 2 : cell.X + HeaderPad;
                var textBox = new Rectangle(x, (int)band.Y, textW + 1, (int)band.Height);
                TextRenderer.DrawText(g, text, HeaderFont, textBox, ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                    TextFormatFlags.EndEllipsis);
                if (arrow)
                {
                    string glyph = sorted && _sortDesc ? IcoArrowDown : IcoArrowUp;
                    Color tone = sorted ? Theme.Accent : Color.FromArgb(150, Theme.TextMuted);
                    Theme.DrawIcon(g, glyph, 8f, tone, new RectangleF(textBox.Right + 3, band.Y, arrowW - 3, band.Height));
                }
            }
            finally { g.Restore(state); }
            e.Handled = true;
        }

        /// <summary>A rectangle with rounded corners only on the chosen ends (the first and the last column of the band).</summary>
        private static System.Drawing.Drawing2D.GraphicsPath BandPath(RectangleF r, bool roundLeft, bool roundRight, float radius)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (roundLeft) p.AddArc(r.X, r.Y, d, d, 180, 90);
            else p.AddLine(r.X, r.Y, r.X + 1, r.Y);
            if (roundRight)
            {
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            }
            else
            {
                p.AddLine(r.Right - 1, r.Y, r.Right, r.Y);
                p.AddLine(r.Right, r.Bottom, r.Right - 1, r.Bottom);
            }
            if (roundLeft) p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            else p.AddLine(r.X + 1, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }

        /// <summary>The header cell under the mouse (−1: none) is drawn highlighted, with a hand cursor: a click sorts.</summary>
        private void SetHeaderHover(int column)
        {
            if (column == _hoverHeader) return;
            int old = _hoverHeader;
            _hoverHeader = column;
            if (old >= 0 && old < _grid.ColumnCount) _grid.InvalidateCell(old, -1);
            if (column >= 0) _grid.InvalidateCell(column, -1);
            _grid.Cursor = column >= 0 ? Cursors.Hand : Cursors.Default;
        }

        private const int ChipHeight = 22, ChipPad = 9;

        private static float ChipWidth(Graphics g, string text)
        {
            return TextRenderer.MeasureText(g, text, Theme.Small, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width + 2 * ChipPad;
        }

        /// <summary>A rounded chip: a soft tint of <paramref name="color"/> with the text in a readable shade of it.</summary>
        private static void DrawChip(Graphics g, string text, Color color, ref float x, Rectangle cell)
        {
            float w = Math.Min(ChipWidth(g, text), cell.Right - 6 - x);
            if (w < 2 * ChipPad) return;
            var chip = new RectangleF(x, cell.Y + (cell.Height - ChipHeight) / 2f, w, ChipHeight);
            using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(chip, ChipHeight / 2f))
            using (var fill = new SolidBrush(Color.FromArgb(Theme.Dark ? 70 : 34, color)))
                g.FillPath(fill, p);
            var textBox = Rectangle.Round(new RectangleF(chip.X + ChipPad - 2, chip.Y, chip.Width - 2 * ChipPad + 4, chip.Height));
            TextRenderer.DrawText(g, text, Theme.Small, textBox, Theme.Dark ? ControlPaint.Light(color) : TagColors.Ink(color),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            x += w + 4;
        }

        /// <summary>A small green disc with a white ✓, centred in the cell.</summary>
        private static void DrawCheck(Graphics g, Rectangle cell)
        {
            const float d = 20f;
            var disc = new RectangleF(cell.X + (cell.Width - d) / 2f, cell.Y + (cell.Height - d) / 2f, d, d);
            using (var fill = new SolidBrush(DashboardColors.Good)) g.FillEllipse(fill, disc);
            Theme.DrawIcon(g, Theme.IcoCheck, 10f, Color.White, disc);
        }

        private Student CurrentStudent()
        {
            DataGridViewCell cell = _grid.CurrentCell;
            return cell == null || cell.RowIndex < 0 || cell.RowIndex >= _shown.Count ? null : _shown[cell.RowIndex].Student;
        }

        private void OpenCurrent()
        {
            Student s = CurrentStudent();
            if (s != null && StudentOpened != null) StudentOpened(s);
        }

        private void OpenTags()
        {
            Student s = CurrentStudent();
            if (s != null && TagsOpened != null) TagsOpened(s);
        }

        private static string FirstLine(string text)
        {
            text = (text ?? "").Trim();
            int cut = text.IndexOfAny(new[] { '\r', '\n' });
            return cut < 0 ? text : text.Substring(0, cut).Trim();
        }

        // ===================== Card parts =====================
        /// <summary>
        /// Top of the table card: a rounded violet tile with the list icon, the title with the number of students in an
        /// accent pill ("1,234", or "2 of 1,234" when narrowed), and what is shown in small muted text under it.
        /// </summary>
        private sealed class TableHeader : Control
        {
            private const int Tile = 40;
            private static readonly Font SubFont = Theme.UiFont(8.25f);
            private static readonly Font PillFont = Theme.UiFont(8.25f, true);
            private string _title = "", _count = "", _sub = "";

            public TableHeader()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
                         ControlStyles.UserPaint, true);
                BackColor = Theme.Surface;
            }

            public void Set(string title, string count, string sub)
            {
                _title = title ?? "";
                _count = count ?? "";
                _sub = sub ?? "";
                AccessibleName = _title;
                AccessibleDescription = _sub;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                Theme.HighQuality(g);
                var tile = new RectangleF(0, (Height - Tile) / 2f, Tile, Tile);
                using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(tile, 12))
                using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(tile, Theme.VioletA, Theme.VioletB, 45f))
                    g.FillPath(b, p);
                Theme.DrawIcon(g, Theme.IcoList, 18f, Color.White, tile);

                const TextFormatFlags line = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                             TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
                float x = tile.Right + 12, room = Math.Max(0, Width - x);
                float top = Height / 2f - 22;
                int pillW = _count.Length == 0 ? 0 : TextRenderer.MeasureText(g, _count, PillFont, Size.Empty, line).Width + 18;
                int titleW = Math.Min(TextRenderer.MeasureText(g, _title, Theme.CardTitle, Size.Empty, line).Width + 1,
                                      (int)Math.Max(0, room - pillW - 8));
                TextRenderer.DrawText(g, _title, Theme.CardTitle, Rectangle.Round(new RectangleF(x, top, titleW, 24)), Theme.TextMain, line);
                if (pillW > 0 && x + titleW + 8 + pillW <= Width)
                {
                    var pill = new RectangleF(x + titleW + 8, top + 2, pillW, 20);
                    using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(pill, 10))
                    using (var b = new SolidBrush(Theme.AccentSoft))
                        g.FillPath(b, p);
                    TextRenderer.DrawText(g, _count, PillFont, Rectangle.Round(pill), Theme.Accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
                TextRenderer.DrawText(g, _sub, SubFont, Rectangle.Round(new RectangleF(x, top + 26, room, 18)), Theme.TextMuted, line);
            }
        }

        /// <summary>Nothing to show: an icon on a soft disc and one line under it, in the middle of the table.</summary>
        private sealed class EmptyState : Control
        {
            private const int Disc = 64;
            private static readonly Font TextFont = Theme.UiFont(9.75f);
            private string _glyph = Theme.IcoSearch;

            public EmptyState()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
                         ControlStyles.UserPaint, true);
                BackColor = Theme.Surface;
            }

            public string Glyph { get { return _glyph; } set { if (_glyph != value) { _glyph = value; Invalidate(); } } }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                AccessibleName = Text;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                Theme.HighQuality(g);
                float top = Math.Max(8, (Height - Disc - 14 - 22) / 2f);
                var disc = new RectangleF((Width - Disc) / 2f, top, Disc, Disc);
                using (var b = new SolidBrush(Theme.AccentSoft)) g.FillEllipse(b, disc);
                Theme.DrawIcon(g, _glyph, 26f, Theme.Accent, disc);
                TextRenderer.DrawText(g, Text, TextFont, new Rectangle(8, (int)disc.Bottom + 14, Math.Max(0, Width - 16), 22),
                    Theme.TextSoft, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }

        // ===================== Export =====================
        private const string IcoExport = "", IcoCopy = "";   // Export / Copy (Segoe Fluent Icons / MDL2 Assets)
        private ContextMenuStrip _exportMenu;
        private DateTime _exportClosedAt = DateTime.MinValue;
        private readonly Timer _copiedTimer = new Timer { Interval = 1600 };

        /// <summary>
        /// The Export button: a violet pill with the export icon and a chevron. Its menu offers the rows shown as an Excel
        /// workbook (Ctrl+S), a CSV file or a copy on the clipboard (to paste into Excel or Google Sheets).
        /// </summary>
        private PillButton BuildExportButton(ToolTip tip)
        {
            var b = ModalUi.Button("Export", PillKind.Primary, (s, e) => ShowExportMenu());
            b.Glyph = IcoExport;
            b.DropDown = true;
            b.MinimumSize = new Size(118, 38);
            b.Margin = new Padding(6, 0, 0, 0);
            tip.SetTip(b, "Save or copy the students shown: Excel workbook (Ctrl+S), CSV file or the clipboard");
            _copiedTimer.Tick += (s, e) =>
            {
                _copiedTimer.Stop();
                b.Text = "Export";
                b.Glyph = IcoExport;
                b.DropDown = true;
            };
            return b;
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
            menu.Items.Add(ExportItem(icons, StudentFileKind.Excel.Glyph, "Excel workbook (.xlsx)…", "Ctrl+S",
                "A formatted workbook with a filter on every column", ExportExcel));
            menu.Items.Add(ExportItem(icons, Theme.IcoDocument, "CSV file (.csv)…", null,
                "Plain text with commas, for other programs; Khmer is kept (UTF-8)", ExportCsv));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(ExportItem(icons, IcoCopy, "Copy to the clipboard", null,
                "Paste the table straight into Excel, Google Sheets or Word", CopyRows));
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

        /// <summary>The table as shown: the visible columns (in the app's language) and the rows in the sort order.</summary>
        private List<DataGridViewColumn> ExportColumns()
        {
            return _grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
        }

        private string AskSavePath(string filter, string extension)
        {
            using (var dlg = new SaveFileDialog
            {
                Filter = filter,
                Title = Lang.T("Export the student list"),
                FileName = "student-list-" + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + extension,
                OverwritePrompt = true
            })
                return dlg.ShowDialog(FindForm()) == DialogResult.OK ? dlg.FileName : null;
        }

        private void ExportExcel()
        {
            if (_shown.Count == 0) return;
            string path = AskSavePath(Lang.T("Excel workbook (*.xlsx)") + "|*.xlsx", ".xlsx");
            if (path == null) return;

            var sheet = new ReportSheet
            {
                Name = Lang.T("Students"), AutoFilter = true,
                TitleLines = new List<string>
                {
                    Lang.T("Student list"), _headingText, Lang.F("Created {0}", AppDate.FormatWithTime(DateTime.Now))
                }
            };
            List<DataGridViewColumn> cols = ExportColumns();
            sheet.Header.AddRange(cols.Select(c => Lang.T(c.HeaderText)));
            sheet.Widths.AddRange(cols.Select(c => Math.Max(8.0, c.Width / 7.0)));
            foreach (Row r in _shown)
                sheet.Add(cols.Select(c => (object)CellText(r, (Col)c.Index)).ToArray());

            if (SaveFile(path, () => ReportExcelWriter.Write(path, new List<ReportSheet> { sheet })))
                OfferToOpen(path, "Is Excel, or another program for .xlsx files, installed?");
        }

        /// <summary>CSV with a header row, UTF-8 with BOM (Excel then shows the Khmer names), "Yes" / "No" for photo and printed.</summary>
        private void ExportCsv()
        {
            if (_shown.Count == 0) return;
            string path = AskSavePath(Lang.T("CSV file (*.csv)") + "|*.csv", ".csv");
            if (path == null) return;

            List<DataGridViewColumn> cols = ExportColumns();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Join(",", cols.Select(c => CsvField(Lang.T(c.HeaderText)))));
            foreach (Row r in _shown)
                sb.AppendLine(string.Join(",", cols.Select(c => CsvField(PlainText(r, (Col)c.Index)))));

            if (SaveFile(path, () => File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(true))))
                OfferToOpen(path, "Is there a program for .csv files, such as Excel, installed?");
        }

        /// <summary>The rows shown as tab-separated text (with the header row): pastes as a table into Excel or Sheets.</summary>
        private void CopyRows()
        {
            if (_shown.Count == 0) return;
            List<DataGridViewColumn> cols = ExportColumns();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Join("\t", cols.Select(c => TabField(Lang.T(c.HeaderText)))));
            foreach (Row r in _shown)
                sb.AppendLine(string.Join("\t", cols.Select(c => TabField(PlainText(r, (Col)c.Index)))));
            try { Clipboard.SetText(sb.ToString()); }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                AppDialog.Show(FindForm(), Lang.T("The clipboard is busy in another program. Try again in a moment."), Lang.T(Caption),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // The button says so for a moment instead of a message box.
            var b = (PillButton)_btnExport;
            b.Text = Lang.F("{0} copied", _shown.Count.ToString("N0"));
            b.Glyph = Theme.IcoCheck;
            b.DropDown = false;
            _copiedTimer.Stop();
            _copiedTimer.Start();
        }

        /// <summary>Cell text for files: photo and printed as Yes / No instead of ✓ / —, tags separated by "; ".</summary>
        private static string PlainText(Row r, Col col)
        {
            switch (col)
            {
                case Col.Photo: return r.HasPhoto ? Lang.T("Yes") : Lang.T("No");
                case Col.Printed: return r.Printed ? Lang.T("Yes") : Lang.T("No");
                case Col.Tags: return string.Join("; ", r.Tags);
            }
            return CellText(r, col);
        }

        private static string CsvField(string value)
        {
            value = value ?? "";
            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string TabField(string value)
        {
            return (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }

        private bool SaveFile(string path, Action write)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                write();
                return true;
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(FindForm(), Lang.F("Could not save the file:\n\n{0}\n\nIf the file is open in Excel, close it and try again.", ex.Message),
                    Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            finally { Cursor = Cursors.Default; }
        }

        private void OfferToOpen(string path, string noProgram)
        {
            if (AppDialog.Show(FindForm(), Lang.F("The report is saved to:\n{0}", path) + "\n\n" + Lang.T("Open it now?"), Lang.T(Caption),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || IsFileError(ex))
            {
                AppDialog.Show(FindForm(), Lang.T(noProgram), Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }
    }
}
