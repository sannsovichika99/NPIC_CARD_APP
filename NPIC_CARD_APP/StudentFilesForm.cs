using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "CSV Files" and "Excel Files" pages: every student file of one type in one folder, checked the way Load Students reads
    /// them (NPIC-ID column, students, empty / duplicate IDs), with a preview of the selected file. What differs between the
    /// two is in <see cref="StudentFileKind"/>: the files listed (.csv, or .xlsx / .xlsm / .xls), the folder, how New… creates a
    /// file, and for Excel the Sheet column (the sheet that is read: the first one with an NPIC-ID column).
    ///   Load Students (Enter / double-click) = load the file into the main window
    ///   Open Other File… (Ctrl+O) = load a file from another folder where it is (checked the same way, not copied)
    ///   New… (Ctrl+N)   Add Files… (or drop files on the list)   Edit (Ctrl+E) = open in Excel
    ///   Rename… (F2)    Duplicate    Delete (Del) = to the Recycle Bin    Copy Path (Ctrl+C)    Refresh (F5)
    /// The folder is <see cref="AppSettings.CsvFolder"/> / <see cref="AppSettings.ExcelFolder"/> — by default
    /// %AppData%\NPIC_CARD_APP\CSV or \Excel (Use Default goes back to it) — or the folder of the last student file when none is set.
    /// </summary>
    internal class StudentFilesForm : ModalForm
    {
        private static readonly Color Accent     = Theme.Accent;
        private static readonly Color AccentSoft = Theme.AccentSoft;
        private static readonly Color Surface    = Theme.Surface;
        private static readonly Color SurfaceAlt = Theme.SurfaceAlt;
        private static readonly Color GridLine   = Theme.GridLine;
        private static readonly Color TextMain   = Theme.TextMain;
        private static readonly Color TextMuted  = Theme.TextSoft;
        private static readonly Color Warning    = Theme.Warning;
        private static readonly Color Danger     = Theme.Danger;
        private static readonly Color Success    = Theme.Success;

        private const int PreviewRows = 200;
        private const int PreviewColumns = 100;   // a stray cell far to the right of a sheet must not make thousands of columns
        private static readonly Font BoldFont = new Font(CardFonts.UI, 9f, FontStyle.Bold);

        /// <summary>One student file of the folder, with what Load Students would make of it.</summary>
        private sealed class StudentFile
        {
            public string Path, Name;
            public long Size;
            public DateTime Modified;
            public string Error;              // could not be read
            public bool OldFormat;            // Excel 97-2003 .xls: must be saved as .xlsx first
            public string Sheet;              // Excel: the sheet that is read
            public List<string> Sheets = new List<string>();
            public bool HasHeader, HasId;
            public int Students, Columns, MissingIds, DuplicateIds;
            public List<string> MissingColumns = new List<string>();

            public bool Loadable { get { return Error == null && HasId && Students > 0; } }
        }

        private readonly AppSettings _settings;
        private readonly StudentFileKind _kind;
        private string _folder;
        private List<StudentFile> _all = new List<StudentFile>();

        /// <summary>Files already checked, by path: reused while name, size and time are unchanged (workbooks are slow to read).</summary>
        private readonly Dictionary<string, StudentFile> _checked = new Dictionary<string, StudentFile>(StringComparer.OrdinalIgnoreCase);

        private readonly TextBox _txtSearch;
        private readonly DataGridView _grid, _preview;
        private readonly SplitContainer _split;
        private readonly Label _lblFolder, _lblDetails, _lblEmpty, _lblPreview;
        private readonly Button _btnNew, _btnAdd, _btnEdit, _btnRename, _btnDuplicate, _btnDelete, _btnLoad, _btnExplorer, _btnDefault;
        private readonly Button _btnShowAll, _btnLoadAll;
        private readonly PillButton _btnAllFiles;
        private List<StudentFile> _shown = new List<StudentFile>();   // the files listed (matching the search)
        private string _previewPath;       // what the preview shows: a file's path, or a key of the listed files for All Files
        private bool _allFiles;            // All Files: the students of every listed file together in the preview
        private bool _previewAll;          // Show All Students: every row of the file in the preview, not only the first PreviewRows
        private bool _refreshOnActivate;   // a file was opened in Excel / Explorer: it may have changed

        /// <summary>The file picked with Load Students (DialogResult = OK), or null.</summary>
        public string FileToLoad { get; private set; }

        /// <summary>Load All Students (DialogResult = OK): every listed file that can be loaded, in list order; else null.</summary>
        public List<string> FilesToLoad { get; private set; }

        /// <summary>True when a setting changed here (the folder, or the last student file was renamed); not saved yet.</summary>
        public bool SettingsChanged { get; private set; }

        public StudentFilesForm(AppSettings settings, StudentFileKind kind)
        {
            _settings = settings;
            _kind = kind;
            Text = kind.Title;
            Subtitle = "Student lists in one folder — check, preview, create, rename, delete or load them";
            Glyph = kind.Glyph;
            StartPosition = FormStartPosition.CenterParent;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1080, work.Width), Math.Min(720, work.Height));
            MinimumSize = new Size(Math.Min(880, work.Width), Math.Min(500, work.Height));
            KeyPreview = true;

            // ---- Folder bar ----
            _lblFolder = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false,
                ForeColor = TextMuted, BackColor = Surface
            };
            _btnExplorer = ModalUi.ToolButton("Show in Explorer", (s, e) => ShowInExplorer());
            Button btnFolder = ModalUi.ToolButton("Change Folder…", (s, e) => ChangeFolder());
            _btnDefault = ModalUi.ToolButton("Use Default", (s, e) => UseDefaultFolder());
            _btnExplorer.Anchor = btnFolder.Anchor = _btnDefault.Anchor = AnchorStyles.Right;
            var folderBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 46, ColumnCount = 4, RowCount = 1, BackColor = Surface,
                Padding = new Padding(16, 8, 10, 0)
            };
            folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            folderBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            folderBar.Controls.Add(_lblFolder, 0, 0);
            folderBar.Controls.Add(btnFolder, 1, 0);
            folderBar.Controls.Add(_btnDefault, 2, 0);
            folderBar.Controls.Add(_btnExplorer, 3, 0);

            // ---- Toolbar ----
            _txtSearch = new TextBox { Width = 200, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 5, 12, 0) };
            _txtSearch.HandleCreated += (s, e) => SetCueBanner(_txtSearch, "Search files… (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => ShowFiles(null);

            _btnNew       = ModalUi.ToolButton("New…", (s, e) => NewFile());
            _btnAdd       = ModalUi.ToolButton("Add Files…", (s, e) => AddFiles());
            _btnEdit      = ModalUi.ToolButton("Edit", (s, e) => EditSelected());
            _btnRename    = ModalUi.ToolButton("Rename…", (s, e) => RenameSelected());
            _btnDuplicate = ModalUi.ToolButton("Duplicate", (s, e) => DuplicateSelected());
            _btnDelete    = ModalUi.ToolButton("Delete", (s, e) => DeleteSelected());

            var toolbar = ModalUi.Toolbar();
            toolbar.Controls.Add(_txtSearch);
            toolbar.Controls.Add(_btnNew);
            toolbar.Controls.Add(_btnAdd);
            toolbar.Controls.Add(_btnEdit);
            toolbar.Controls.Add(_btnRename);
            toolbar.Controls.Add(_btnDuplicate);
            toolbar.Controls.Add(_btnDelete);
            toolbar.Controls.Add(ModalUi.ToolButton("Refresh", (s, e) => RefreshFiles()));

            var tip = new ToolTip();
            tip.SetTip(_btnNew, kind.NewTip);
            tip.SetTip(_btnAdd, kind.AddTip);
            tip.SetTip(_btnEdit, kind.EditTip);
            tip.SetTip(_btnRename, "Rename the selected file (F2)");
            tip.SetTip(_btnDuplicate, "Make a copy of the selected file in this folder");
            tip.SetTip(_btnDelete, "Move the selected file to the Recycle Bin (Del)");
            tip.SetTip(btnFolder, "Choose the folder this page lists");
            tip.SetTip(_btnDefault, kind.DefaultTip + "\n" + kind.DefaultFolder);
            tip.SetTip(_btnExplorer, "Open the folder in Windows Explorer with the selected file highlighted");

            // ---- File list ----
            _grid = NewGrid();
            _grid.MultiSelect = false;
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "File", HeaderText = "File", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 160
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sheet", HeaderText = "Sheet", Width = 130, Visible = kind.HasSheets });
            var students = new DataGridViewTextBoxColumn { Name = "Students", HeaderText = "Students", Width = 90, ValueType = typeof(int) };
            students.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            students.DefaultCellStyle.Format = "N0";
            _grid.Columns.Add(students);
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", Width = 230 });
            var modified = new DataGridViewTextBoxColumn { Name = "Modified", HeaderText = "Modified", Width = 140, ValueType = typeof(DateTime) };
            modified.DefaultCellStyle.Format = AppDate.DateTimeFormat;
            modified.DefaultCellStyle.FormatProvider = System.Globalization.CultureInfo.InvariantCulture;
            _grid.Columns.Add(modified);
            var size = new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "Size", Width = 80, ValueType = typeof(long) };
            size.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns.Add(size);
            _grid.Columns["Modified"].DefaultCellStyle.ForeColor = TextMuted;
            _grid.Columns["Size"].DefaultCellStyle.ForeColor = TextMuted;
            foreach (DataGridViewColumn c in _grid.Columns) c.SortMode = DataGridViewColumnSortMode.Automatic;

            _grid.CellFormatting += FormatFileCell;
            _grid.SelectionChanged += (s, e) => { UpdateButtons(); ShowPreview(); };
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) LoadSelected(); };
            _grid.Sorted += (s, e) => ShowPreview();   // All Files lists the files in this order

            _lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextMuted, BackColor = Surface,
                Visible = false, UseMnemonic = false
            };
            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
            gridHost.Controls.Add(_grid);
            gridHost.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();
            foreach (Control c in new Control[] { _grid, _lblEmpty, gridHost })
            {
                c.AllowDrop = true;
                c.DragEnter += OnDragEnter;
                c.DragDrop += OnDragDrop;
            }

            // ---- Preview ----
            _lblPreview = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                Padding = new Padding(16, 0, 16, 0), BackColor = SurfaceAlt, ForeColor = TextMuted, UseMnemonic = false,
                Font = BoldFont
            };
            _btnShowAll = ModalUi.ToolButton("Show All Students", (s, e) => TogglePreviewAll());
            _btnShowAll.Dock = DockStyle.Right;
            _btnShowAll.Enabled = false;
            tip.SetTip(_btnShowAll, "Show every student of the selected file in the preview, not only the first " + PreviewRows);
            _btnAllFiles = ModalUi.ToolButton("All Files", (s, e) => ToggleAllFiles());
            _btnAllFiles.Dock = DockStyle.Right;
            tip.SetTip(_btnAllFiles, "Show the students of every file in the list together, with the file each one is in " +
                "(files that cannot be loaded are left out)");
            var previewBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = SurfaceAlt, Padding = new Padding(0, 4, 10, 4) };
            previewBar.Controls.Add(_lblPreview);
            previewBar.Controls.Add(_btnAllFiles);
            previewBar.Controls.Add(_btnShowAll);   // added last = docked first: the buttons keep their width on the right
            _preview = Lang.Keep(NewGrid());   // the file's own column names: never translated
            _preview.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            _preview.RowTemplate.Height = 28;
            _preview.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _preview.MultiSelect = true;   // Ctrl+C copies the selected cells

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6, BackColor = Theme.Border,
                FixedPanel = FixedPanel.None
            };
            _split.Panel1.BackColor = Surface;
            _split.Panel2.BackColor = Surface;
            _split.Panel1.Controls.Add(gridHost);
            _split.Panel2.Controls.Add(_preview);
            _split.Panel2.Controls.Add(previewBar);

            // ---- Details + footer ----
            _lblDetails = new Label { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblDetails);

            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnLoad = ModalUi.Button("Load Students", PillKind.Primary, (s, e) => LoadSelected());
            Button btnOpenOther = ModalUi.Button("Open Other File…", PillKind.Secondary, (s, e) => OpenOtherFile());
            _btnLoadAll = ModalUi.Button("Load All Students", PillKind.Secondary, (s, e) => LoadAll());
            footer.Controls.Add(_btnLoad);
            footer.Controls.Add(_btnLoadAll);
            footer.Controls.Add(btnClose);
            footer.Controls.Add(btnOpenOther);   // right to left: Open Other File… | Close | Load All Students | Load Students
            tip.SetTip(_btnLoadAll, "Load the students of every file in the list into the main window as one list " +
                "(files that cannot be loaded are left out)");
            tip.SetTip(btnOpenOther, kind.OpenTip);

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(_split);
            Controls.Add(toolbar);
            Controls.Add(folderBar);
            Controls.Add(_lblDetails);
            Controls.Add(footer);

            Reload();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { _split.SplitterDistance = (int)(_split.Height * 0.52); }
            catch (InvalidOperationException) { /* window too small to split: keep the default */ }
            if (_grid.Rows.Count > 0) _grid.Focus();
            else if (_folder == null) ChangeFolder();   // nothing to list yet: ask for the folder straight away
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (!_refreshOnActivate) return;
            _refreshOnActivate = false;
            Reload();   // the file may have been edited in Excel, or files changed in Explorer
        }

        /// <summary>Keys on the file list: handled here because the grid would take them before KeyDown.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_grid.Focused)
            {
                switch (keyData)
                {
                    case Keys.Enter: LoadSelected(); return true;
                    case Keys.F2: RenameSelected(); return true;
                    case Keys.Delete: DeleteSelected(); return true;
                    case Keys.Control | Keys.C: CopySelectedPath(); return true;
                }
            }
            switch (keyData)
            {
                case Keys.Control | Keys.N: NewFile(); return true;
                case Keys.Control | Keys.E: EditSelected(); return true;
                case Keys.Control | Keys.O: OpenOtherFile(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                // First Esc clears the search, the next one closes the window.
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                else Close();
            }
            else if (e.KeyData == (Keys.Control | Keys.F)) { _txtSearch.Focus(); _txtSearch.SelectAll(); }
            else if (e.KeyCode == Keys.F5) RefreshFiles();
            else if (e.KeyCode == Keys.Down && _txtSearch.Focused && _grid.Rows.Count > 0) _grid.Focus();
            else return;
            e.Handled = e.SuppressKeyPress = true;
        }

        // ===================== View =====================
        /// <summary>Refresh / F5: every file is read again, also the ones that look unchanged.</summary>
        private void RefreshFiles()
        {
            _checked.Clear();
            Reload();
        }

        private void Reload(string select = null)
        {
            if (select == null && Selected != null) select = Selected.Path;
            _folder = ResolveFolder(_settings, _kind);
            Cursor = Cursors.WaitCursor;
            try { _all = Scan(_folder); }
            finally { Cursor = Cursors.Default; }
            _previewPath = null;   // re-read: the file may have changed
            ShowFiles(select);
        }

        /// <summary>Fills the list with the files matching the search, then selects <paramref name="select"/> (null = keep the selection).</summary>
        private void ShowFiles(string select)
        {
            if (select == null && Selected != null) select = Selected.Path;
            string q = _txtSearch.Text.Trim();
            List<StudentFile> shown = q.Length == 0 ? _all
                : _all.Where(x => x.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            _shown = shown;

            DataGridViewColumn sortColumn = _grid.SortedColumn ?? _grid.Columns["Modified"];
            ListSortDirection direction = _grid.SortedColumn == null || _grid.SortOrder == SortOrder.Descending
                ? ListSortDirection.Descending : ListSortDirection.Ascending;   // newest first until a header is clicked

            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (StudentFile x in shown)
            {
                bool loaded = IsLoaded(x);
                int i = _grid.Rows.Add(x.Name + (loaded ? Lang.T("   · loaded") : ""), x.Sheet ?? "", x.Students, StatusText(x),
                    x.Modified, x.Size);
                DataGridViewRow row = _grid.Rows[i];
                row.Tag = x;

                string tip = Lang.T(x.Path + (loaded ? "\nThe student list in the main window was loaded from this file." : "") +
                    (x.Error != null ? "\n" + x.Error : ""));
                foreach (DataGridViewCell cell in row.Cells) cell.ToolTipText = tip;
                if (x.Sheets.Count > 0) row.Cells["Sheet"].ToolTipText = tip + "\n\n" + SheetsText(x);

                Color color = StatusColor(x);
                row.Cells["Status"].Style.ForeColor = color;
                row.Cells["Status"].Style.SelectionForeColor = color;
                if (loaded) row.Cells["File"].Style.Font = BoldFont;
            }
            if (_grid.Rows.Count > 1) _grid.Sort(sortColumn, direction);
            _grid.ResumeLayout();

            _lblEmpty.Text = EmptyText(shown.Count, q);
            _lblEmpty.Visible = shown.Count == 0;
            SelectByPath(select);
            UpdateFolderLabel();
            UpdateButtons();
            ShowPreview();
        }

        private string EmptyText(int shown, string q)
        {
            if (_folder == null) return _kind.NoFolderText;
            if (!Directory.Exists(_folder)) return "This folder was not found:\n" + _folder + "\n\nClick Change Folder… to pick it again.";
            if (_all.Count == 0) return _kind.EmptyFolderText;
            return shown == 0 ? "No file matches \"" + q + "\"." : "";
        }

        private void UpdateFolderLabel()
        {
            bool isDefault = _kind.IsDefaultFolder(_folder);
            _btnDefault.Enabled = !(isDefault && Directory.Exists(_folder));
            if (_folder == null)
            {
                _lblFolder.Text = "Folder: not chosen";
                _lblFolder.ForeColor = Warning;
                return;
            }
            bool exists = Directory.Exists(_folder);
            int ready = _all.Count(x => x.Loadable);
            _lblFolder.Text = Lang.F("Folder: {0}", _folder) + (exists
                ? "     " + Plural(_all.Count, _kind.Noun) + (_all.Count > 0 ? Lang.F(", {0} ready to load", ready) : "")
                : Lang.T("     (not found)")) +
                (isDefault ? Lang.T("     · default folder")
                    : string.IsNullOrEmpty(_kind.GetFolder(_settings)) ? Lang.T("     · folder of the last student file") : "");
            _lblFolder.ForeColor = exists ? TextMuted : Warning;
        }

        private StudentFile Selected
        {
            get { return _grid.SelectedRows.Count == 0 ? null : _grid.SelectedRows[0].Tag as StudentFile; }
        }

        private void SelectByPath(string path)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var x = row.Tag as StudentFile;
                if (x != null && (path == null || string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase)))
                {
                    row.Selected = true;
                    _grid.CurrentCell = row.Cells[0];
                    return;
                }
            }
            if (path != null) SelectByPath(null);   // the file is gone or hidden by the search: select the first one
        }

        private void UpdateButtons()
        {
            StudentFile x = Selected;
            bool folderOk = _folder != null && Directory.Exists(_folder);
            _btnNew.Enabled = _btnAdd.Enabled = folderOk;
            _btnEdit.Enabled = _btnRename.Enabled = _btnDuplicate.Enabled = _btnDelete.Enabled = x != null;
            _btnLoad.Enabled = x != null && x.Loadable;
            _btnExplorer.Enabled = folderOk;
            _btnAllFiles.Enabled = _allFiles || _all.Any(f => f.Loadable);
            _btnLoadAll.Enabled = _shown.Any(f => f.Loadable);

            if (x == null)
            {
                int problems = _all.Count(f => !f.Loadable);
                _lblDetails.Text = (folderOk ? Plural(_all.Count, _kind.Noun) : Lang.T("No folder")) +
                    (problems > 0 ? Lang.F("  ·  {0} cannot be loaded (red)", problems) : "") + Environment.NewLine +
                    Lang.F("Select a file to preview it. Header row: {0}", CsvStudentLoader.Header);
                _lblDetails.ForeColor = TextMuted;
                return;
            }

            string line1 = x.Name + "  ·  " + FormatSize(x.Size) + Lang.F("  ·  modified {0}", AppDate.FormatWithTime(x.Modified));
            if (x.Sheet != null) line1 += Lang.F("  ·  sheet {0}", x.Sheet);
            if (x.HasHeader) line1 += "  ·  " + Plural(x.Columns, "column") + "  ·  " + Plural(x.Students, "student");
            _lblDetails.Text = line1 + Environment.NewLine + Explain(x);
            _lblDetails.ForeColor = x.Error != null || (x.HasHeader && !x.HasId) ? Danger : HasWarnings(x) ? Warning : TextMuted;
        }

        private void FormatFileCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var x = _grid.Rows[e.RowIndex].Tag as StudentFile;
            if (x == null) return;
            string column = _grid.Columns[e.ColumnIndex].Name;
            if (column == "Size") { e.Value = FormatSize(x.Size); e.FormattingApplied = true; }
            else if (column == "Students" && !x.HasHeader) { e.Value = "—"; e.FormattingApplied = true; }
        }

        // ===================== Preview =====================
        private void ShowPreview()
        {
            if (_allFiles)
            {
                ShowAllFilesPreview();
                return;
            }
            StudentFile x = Selected;
            string path = x == null ? null : x.Path;
            if (path == _previewPath) return;
            _previewPath = path;

            _preview.SuspendLayout();
            _preview.Rows.Clear();
            _preview.Columns.Clear();
            UpdateShowAllButton(0);
            Cursor cursor = Cursor;
            if (_previewAll) Cursor = Cursors.WaitCursor;   // a long list takes a moment to fill
            try
            {
                if (x == null)
                {
                    _lblPreview.Text = Lang.T("Preview");
                    return;
                }
                if (x.Error != null)
                {
                    _lblPreview.Text = Lang.F("Preview — cannot read {0}: {1}", x.Name, Lang.T(FirstParagraph(x.Error)));
                    return;
                }
                if (!x.HasHeader) { _lblPreview.Text = Lang.F("Preview — {0} is empty", x.Name); return; }

                StudentTable table;
                try { table = _kind.Read(x.Path); }
                catch (Exception ex) when (IsReadError(ex))
                {
                    _lblPreview.Text = Lang.F("Preview — cannot read {0}: {1}", x.Name, Lang.T(FirstParagraph(ex.Message)));
                    return;
                }
                List<List<string>> rows = table.Rows;
                if (rows.Count == 0) { _lblPreview.Text = Lang.F("Preview — {0} is empty", x.Name); return; }   // emptied since the scan
                List<string> header = rows[0];
                int idIndex = IndexOf(header, StudentColumns.StudentId);
                int total = rows.Count - 1;
                int shown = _previewAll ? total : Math.Min(PreviewRows, total);
                UpdateShowAllButton(total);
                int used = UsedWidth(rows, shown + 1);
                int width = Math.Min(used, PreviewColumns);

                var number = new DataGridViewTextBoxColumn { HeaderText = "#", Width = 48, SortMode = DataGridViewColumnSortMode.NotSortable };
                number.DefaultCellStyle.ForeColor = TextMuted;
                number.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                _preview.Columns.Add(number);
                for (int c = 0; c < width; c++)
                {
                    string name = c < header.Count ? Clean(header[c]) : "";
                    string canonical = StudentColumns.Canonical(name);
                    var col = new DataGridViewTextBoxColumn
                    {
                        HeaderText = name.Length > 0 ? name : Lang.T("(no name)"), SortMode = DataGridViewColumnSortMode.NotSortable,
                        Width = canonical == StudentColumns.NameKh || canonical == StudentColumns.Faculty ||
                                canonical == StudentColumns.Degree ? 170 : 110
                    };
                    if (c == idIndex) col.HeaderCell.Style.ForeColor = Accent;
                    _preview.Columns.Add(col);
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int r = 1; r <= shown; r++)
                {
                    List<string> cells = rows[r];
                    var values = new object[width + 1];
                    values[0] = r;
                    for (int c = 0; c < Math.Min(cells.Count, width); c++) values[c + 1] = cells[c];
                    int i = _preview.Rows.Add(values);

                    if (idIndex < 0 || idIndex >= width) continue;
                    string id = idIndex < cells.Count ? cells[idIndex].Trim() : "";
                    if (id.Length == 0 || !seen.Add(id))
                    {
                        DataGridViewCell cell = _preview.Rows[i].Cells[idIndex + 1];
                        cell.Style.BackColor = Theme.WarningSoft;
                        cell.Style.ForeColor = Warning;
                        cell.ToolTipText = Lang.T(id.Length == 0 ? "No StudentId: this card has no photo or ID" : "This StudentId appears more than once");
                    }
                }

                _lblPreview.Text = Lang.F("Preview — {0}", x.Name) +
                    (table.Sheet != null ? Lang.F("  ·  sheet {0}", table.Sheet) : "") + "  ·  " +
                    (total > shown ? Lang.F("first {0} of {1} rows", shown, total.ToString("N0"))
                        : _previewAll && total > PreviewRows ? Lang.F("all {0} rows", total.ToString("N0")) : Plural(total, "row")) +
                    (used > width ? "  ·  " + Lang.F("first {0} of {1} columns", width, used) : "") +
                    (idIndex < 0 ? Lang.T("  ·  no NPIC-ID column") : "");
            }
            finally
            {
                _preview.ResumeLayout();
                Cursor = cursor;
            }
        }

        /// <summary>
        /// All Files: the students of every listed file that can be loaded, one list with a File column. Columns are matched by
        /// name (old names count as the new ones); an NPIC-ID used twice is highlighted, also when the two are in different files.
        /// Only the first PreviewRows students are read unless Show All Students is on.
        /// </summary>
        private void ShowAllFilesPreview()
        {
            List<StudentFile> files = ListedFiles().Where(f => f.Loadable).ToList();
            string key = "\0all\n" + string.Join("\n", files.Select(f => f.Path + "|" + f.Size + "|" + f.Modified.Ticks));
            if (key == _previewPath) return;
            _previewPath = key;

            _preview.SuspendLayout();
            _preview.Rows.Clear();
            _preview.Columns.Clear();
            UpdateShowAllButton(0);
            Cursor cursor = Cursor;
            Cursor = Cursors.WaitCursor;   // every workbook is read
            try
            {
                int leftOut = _shown.Count - files.Count;
                if (files.Count == 0)
                {
                    _lblPreview.Text = Lang.T("Preview — no file in the list has students to show");
                    return;
                }

                int total = files.Sum(f => f.Students);
                int limit = _previewAll ? total : Math.Min(PreviewRows, total);
                UpdateShowAllButton(total);

                // Read the files (only as far as the limit) and match their columns to one set of columns.
                var keys = new List<string>();    // canonical column names
                var names = new List<string>();   // as the first file that has the column writes it
                var parts = new List<Tuple<StudentFile, List<List<string>>, int[], int>>();   // file, rows, column map, rows taken
                int taken = 0;
                foreach (StudentFile f in files)
                {
                    if (taken >= limit) break;
                    StudentTable t;
                    try { t = _kind.Read(f.Path); }
                    catch (Exception ex) when (IsReadError(ex)) { leftOut++; continue; }   // changed / locked since the scan
                    if (t.Rows.Count < 2) continue;

                    List<string> header = t.Rows[0];
                    var map = new int[header.Count];
                    for (int c = 0; c < header.Count; c++)
                    {
                        string name = Clean(header[c]);
                        map[c] = -1;
                        if (name.Length == 0) continue;
                        string canonical = StudentColumns.Canonical(name);
                        int at = keys.FindIndex(k => string.Equals(k, canonical, StringComparison.OrdinalIgnoreCase));
                        if (at < 0)
                        {
                            if (keys.Count >= PreviewColumns) continue;
                            keys.Add(canonical);
                            names.Add(name);
                            at = keys.Count - 1;
                        }
                        map[c] = at;
                    }
                    int n = Math.Min(t.Rows.Count - 1, limit - taken);
                    parts.Add(Tuple.Create(f, t.Rows, map, n));
                    taken += n;
                }

                var number = new DataGridViewTextBoxColumn { HeaderText = "#", Width = 56, SortMode = DataGridViewColumnSortMode.NotSortable };
                number.DefaultCellStyle.ForeColor = TextMuted;
                number.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                _preview.Columns.Add(number);
                var fileColumn = new DataGridViewTextBoxColumn { HeaderText = Lang.T("File"), Width = 160, SortMode = DataGridViewColumnSortMode.NotSortable };
                fileColumn.DefaultCellStyle.ForeColor = TextMuted;
                _preview.Columns.Add(fileColumn);
                int idIndex = keys.FindIndex(k => string.Equals(k, StudentColumns.StudentId, StringComparison.OrdinalIgnoreCase));
                for (int c = 0; c < keys.Count; c++)
                {
                    var col = new DataGridViewTextBoxColumn
                    {
                        HeaderText = names[c], SortMode = DataGridViewColumnSortMode.NotSortable,
                        Width = keys[c] == StudentColumns.NameKh || keys[c] == StudentColumns.Faculty ||
                                keys[c] == StudentColumns.Degree ? 170 : 110
                    };
                    if (c == idIndex) col.HeaderCell.Style.ForeColor = Accent;
                    _preview.Columns.Add(col);
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int counter = 0;
                foreach (var part in parts)
                {
                    StudentFile f = part.Item1;
                    List<List<string>> rows = part.Item2;
                    int[] map = part.Item3;
                    for (int r = 1; r <= part.Item4; r++)
                    {
                        List<string> cells = rows[r];
                        var values = new object[keys.Count + 2];
                        values[0] = ++counter;
                        values[1] = f.Name;
                        string id = "";
                        for (int c = 0; c < Math.Min(cells.Count, map.Length); c++)
                        {
                            if (map[c] < 0) continue;
                            values[map[c] + 2] = cells[c];
                            if (map[c] == idIndex) id = (cells[c] ?? "").Trim();
                        }
                        int i = _preview.Rows.Add(values);
                        _preview.Rows[i].Cells[1].ToolTipText = Lang.F("{0}, row {1}", f.Name, r + 1);

                        if (idIndex < 0 || (id.Length > 0 && seen.Add(id))) continue;
                        DataGridViewCell cell = _preview.Rows[i].Cells[idIndex + 2];
                        cell.Style.BackColor = Theme.WarningSoft;
                        cell.Style.ForeColor = Warning;
                        cell.ToolTipText = Lang.T(id.Length == 0 ? "No StudentId: this card has no photo or ID" : "This StudentId appears more than once");
                    }
                }

                _lblPreview.Text = Lang.F("Preview — all {0}", Plural(parts.Count, _kind.Noun)) + "  ·  " +
                    (total > counter ? Lang.F("first {0} of {1} rows", counter, total.ToString("N0"))
                        : _previewAll && total > PreviewRows ? Lang.F("all {0} rows", total.ToString("N0")) : Plural(total, "row")) +
                    (leftOut > 0 ? Lang.F("  ·  {0} left out (cannot be loaded)", leftOut) : "");
            }
            finally
            {
                _preview.ResumeLayout();
                Cursor = cursor;
            }
        }

        /// <summary>All Files on / off: the preview shows every listed file's students, or the selected file.</summary>
        private void ToggleAllFiles()
        {
            _allFiles = !_allFiles;
            _btnAllFiles.Checked = _allFiles;
            _btnAllFiles.Text = Lang.T(_allFiles ? "All Files ✓" : "All Files");
            _previewPath = null;
            ShowPreview();
            UpdateButtons();
        }

        /// <summary>Show All Students / Show First 200: every row of the selected file in the preview, or only the first ones.</summary>
        private void TogglePreviewAll()
        {
            if (!_btnShowAll.Enabled) return;
            _previewAll = !_previewAll;
            _previewPath = null;   // read the file again with the new row count
            ShowPreview();
        }

        /// <param name="total">Students in the previewed file (0 = none / unreadable): the button only helps past PreviewRows.</param>
        private void UpdateShowAllButton(int total)
        {
            _btnShowAll.Text = _previewAll ? Lang.F("Show First {0}", PreviewRows) : Lang.T("Show All Students");
            _btnShowAll.Enabled = total > PreviewRows;
        }

        // ===================== Actions =====================
        private void LoadSelected()
        {
            StudentFile x = Selected;
            if (x == null) return;
            if (!x.Loadable)
            {
                ShowCannotLoad(x, true);
                return;
            }
            FileToLoad = x.Path;
            DialogResult = DialogResult.OK;
        }

        /// <summary>
        /// Load All Students: every listed file (matching the search) that can be loaded goes to the main window as one list,
        /// in the order of the list. A student whose NPIC-ID is in an earlier file is loaded once (the main window does that).
        /// </summary>
        private void LoadAll()
        {
            List<StudentFile> listed = ListedFiles();
            List<StudentFile> files = listed.Where(f => f.Loadable).ToList();
            if (files.Count == 0)
            {
                AppDialog.Show(this, Lang.T("No file in the list can be loaded."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (files.Count == 1)
            {
                FileToLoad = files[0].Path;
                DialogResult = DialogResult.OK;
                return;
            }

            int leftOut = listed.Count - files.Count;
            string message = Lang.F("Load {0} from {1} into the main window as one list?",
                    Plural(files.Sum(f => f.Students), "student"), Plural(files.Count, _kind.Noun)) +
                (leftOut > 0 ? "\n\n" + Lang.F("Left out (cannot be loaded): {0}", Plural(leftOut, _kind.Noun)) : "") +
                "\n\n" + Lang.T("A student whose NPIC-ID is already in an earlier file of the list is loaded once.");
            if (AppDialog.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            FilesToLoad = files.Select(f => f.Path).ToList();
            DialogResult = DialogResult.OK;
        }

        /// <summary>The files of the list in the order shown (the sorted column), matching the search.</summary>
        private List<StudentFile> ListedFiles()
        {
            return _grid.Rows.Cast<DataGridViewRow>().Select(r => r.Tag as StudentFile).Where(f => f != null).ToList();
        }

        /// <summary>
        /// Loads a file from another folder (a USB drive, Downloads…) where it is, without copying it into this folder.
        /// It is checked like the files of the list first; one that cannot be loaded says why and the page stays open.
        /// </summary>
        private void OpenOtherFile()
        {
            string path;
            using (var dlg = new OpenFileDialog
            {
                Filter = _kind.AddFilter, Title = Lang.T(_kind.OpenTitle), Multiselect = false,
                InitialDirectory = LastFileFolder()
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }

            // A name typed in the dialog can bypass the filter; the main window picks the reader by extension.
            if (!_kind.Matches(path))
            {
                AppDialog.Show(this, Lang.F("Only {0} files can be loaded here.", string.Join(" / ", _kind.Extensions)),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            StudentFile x;
            Cursor = Cursors.WaitCursor;
            try { x = Analyze(new FileInfo(path), _kind); }
            catch (Exception ex) when (IsFileError(ex))
            {
                Fail("Could not open " + Path.GetFileName(path) + ".", ex);
                return;
            }
            finally { Cursor = Cursors.Default; }

            if (!x.Loadable)
            {
                ShowCannotLoad(x, false);
                return;
            }
            FileToLoad = x.Path;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Folder of the last student file when it is of this type and still there (where Open Other File… starts), else "".</summary>
        private string LastFileFolder()
        {
            try
            {
                string last = _settings.LastCsvPath;
                if (string.IsNullOrEmpty(last) || !_kind.Matches(last)) return "";
                string folder = Path.GetDirectoryName(last);
                return Directory.Exists(folder) ? folder : "";
            }
            catch (ArgumentException) { return ""; }   // invalid characters in an old saved path
        }

        /// <param name="inList">
        /// False for a file picked with Open Other File…: the Edit button does not apply to it, so the message offers to open it
        /// (when opening it can help: not for a file that could not be read at all).
        /// </param>
        private void ShowCannotLoad(StudentFile x, bool inList)
        {
            // The whole error here (the details line shows only its first paragraph).
            string message = x.Name + " cannot be loaded.\n\n" + (x.Error != null && !x.OldFormat ? x.Error : Explain(x, inList));
            if (inList || (x.Error != null && !x.OldFormat))
            {
                AppDialog.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (AppDialog.Show(this, message + "\n\nOpen it now to fix it?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) ==
                DialogResult.Yes)
                Launch(x.Path);
        }

        private void NewFile()
        {
            if (!FolderReady()) return;
            string path = AskTarget(_kind.NewTitle, _kind.NewSubtitle, "students-" + DateTime.Now.ToString("yyyy-MM-dd"), null,
                _kind.NewExtension);
            if (path == null) return;
            try
            {
                _kind.Create(path);
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Fail("Could not create the file:\n" + path, ex);
                return;
            }
            Reload(path);
            if (AppDialog.Show(this, Path.GetFileName(path) + " was created.\n\n" + _kind.OpenNowQuestion,
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                Launch(path);
        }

        private void AddFiles()
        {
            if (!FolderReady()) return;
            using (var dlg = new OpenFileDialog
            {
                Filter = _kind.AddFilter, Title = Lang.F(_kind.AddTitle, _folder), Multiselect = true
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) AddFiles(dlg.FileNames);
            }
        }

        /// <summary>Copies the files into the folder; a name already there asks: replace, keep both, or skip.</summary>
        private void AddFiles(IEnumerable<string> files)
        {
            if (!FolderReady()) return;
            string last = null;
            foreach (string source in files)
            {
                if (!_kind.Matches(source)) continue;
                if (SamePath(Path.GetDirectoryName(FullPath(source)), _folder))
                {
                    last = source;   // already in this folder
                    continue;
                }

                string target = Path.Combine(_folder, Path.GetFileName(source));
                if (File.Exists(target))
                {
                    DialogResult answer = AppDialog.Show(this,
                        Path.GetFileName(target) + " already exists in this folder.\n\n" +
                        "Yes = replace it     No = keep both (the new one gets another name)     Cancel = skip it",
                        "Add Files", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (answer == DialogResult.Cancel) continue;
                    if (answer == DialogResult.No)
                        target = UniquePath(_folder, Path.GetFileNameWithoutExtension(source), Path.GetExtension(source));
                }
                try
                {
                    File.Copy(source, target, true);
                    last = target;
                }
                catch (Exception ex) when (IsFileError(ex))
                {
                    Fail("Could not copy " + Path.GetFileName(source) + ".", ex);
                }
            }
            Reload(last);
        }

        private void EditSelected()
        {
            StudentFile x = Selected;
            if (x != null) Launch(x.Path);
        }

        private void RenameSelected()
        {
            StudentFile x = Selected;
            if (x == null) return;
            // The file keeps its own extension: an .xlsm renamed to .xlsx would no longer open in Excel.
            string target = AskTarget("Rename", x.Name, Path.GetFileNameWithoutExtension(x.Name), x.Path, Path.GetExtension(x.Name));
            if (target == null) return;
            try
            {
                File.Move(x.Path, target);
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Fail("Could not rename " + x.Name + ".\nIs it open in Excel? Close it there and try again.", ex);
                return;
            }
            if (IsLoaded(x))
            {
                _settings.LastCsvPath = target;   // keep reloading the same list at the next start
                SettingsChanged = true;
            }
            if (_settings.LastFilePaths != null)   // part of the last Load All Students: reload it under its new name
            {
                int i = _settings.LastFilePaths.FindIndex(p => SamePath(p, x.Path));
                if (i >= 0) { _settings.LastFilePaths[i] = target; SettingsChanged = true; }
            }
            Reload(target);
        }

        private void DuplicateSelected()
        {
            StudentFile x = Selected;
            if (x == null) return;
            string target = UniquePath(_folder, Path.GetFileNameWithoutExtension(x.Name) + " - Copy", Path.GetExtension(x.Name));
            try
            {
                File.Copy(x.Path, target);
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Fail("Could not copy " + x.Name + ".", ex);
                return;
            }
            Reload(target);
        }

        private void DeleteSelected()
        {
            StudentFile x = Selected;
            if (x == null) return;
            string message = "Move " + x.Name + " to the Recycle Bin?" +
                (x.HasHeader ? "\n\nIt holds " + Plural(x.Students, "student") + "." : "") +
                (IsLoaded(x) ? "\n\nThe student list in the main window was loaded from this file. It stays loaded until you import another list." : "");
            if (AppDialog.Show(this, message, "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            int index = _grid.SelectedRows[0].Index;
            try
            {
                FileSystem.DeleteFile(x.Path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            }
            catch (OperationCanceledException)
            {
                return;   // cancelled in the Windows error dialog
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                Fail("Could not delete " + x.Name + ".\nIs it open in Excel? Close it there and try again.", ex);
                return;
            }

            // Select the row that took the deleted one's place.
            string next = null;
            if (_grid.Rows.Count > 1)
            {
                var neighbour = _grid.Rows[index + 1 < _grid.Rows.Count ? index + 1 : index - 1].Tag as StudentFile;
                if (neighbour != null) next = neighbour.Path;
            }
            Reload(next);
        }

        private void ChangeFolder()
        {
            using (var dlg = new FolderBrowserDialog
            {
                Description = Lang.T(_kind.FolderPrompt),
                SelectedPath = _folder != null && Directory.Exists(_folder) ? _folder
                    : Directory.Exists(_kind.DefaultFolder) ? _kind.DefaultFolder : "",
                ShowNewFolderButton = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (string.Equals(dlg.SelectedPath, _kind.GetFolder(_settings), StringComparison.OrdinalIgnoreCase)) return;
                _kind.SetFolder(_settings, dlg.SelectedPath);
                SettingsChanged = true;
            }
            _txtSearch.Clear();
            Reload();
            if (_grid.Rows.Count > 0) _grid.Focus();
        }

        /// <summary>Lists the default folder in %AppData%\NPIC_CARD_APP again (created if missing). Files are not moved.</summary>
        private void UseDefaultFolder()
        {
            string folder = _kind.DefaultFolder;
            if (!AppSettings.TryCreate(folder))
            {
                AppDialog.Show(this, "Could not create the folder:\n" + folder, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!_kind.IsDefaultFolder(_kind.GetFolder(_settings)))
            {
                _kind.SetFolder(_settings, folder);
                SettingsChanged = true;
            }
            _txtSearch.Clear();
            Reload();
            if (_grid.Rows.Count > 0) _grid.Focus();
        }

        private void ShowInExplorer()
        {
            if (!FolderReady()) return;
            StudentFile x = Selected;
            try
            {
                Process.Start("explorer.exe", x != null ? "/select,\"" + x.Path + "\"" : "\"" + _folder + "\"");
                _refreshOnActivate = true;
            }
            catch (Exception ex)
            {
                Fail("Could not open the folder.", ex);
            }
        }

        private void CopySelectedPath()
        {
            StudentFile x = Selected;
            if (x == null) return;
            try
            {
                Clipboard.SetText(x.Path);
                _lblDetails.Text = Lang.T("Copied to the clipboard:") + Environment.NewLine + x.Path;
                _lblDetails.ForeColor = TextMuted;
            }
            catch (ExternalException ex)
            {
                Fail("Could not copy to the clipboard.", ex);
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            bool ok = files != null && _folder != null && Directory.Exists(_folder) && files.Any(_kind.Matches);
            e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null) BeginInvoke((Action)(() => AddFiles(files)));   // let Explorer finish the drop first
        }

        // ---- Action helpers ----
        private bool FolderReady()
        {
            if (_folder != null && Directory.Exists(_folder)) return true;
            AppDialog.Show(this, _folder == null ? _kind.ChooseFolderFirst
                    : "This folder was not found:\n" + _folder + "\n\nChoose it again with Change Folder….",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        /// <summary>Opens the file in its program (Excel on most PCs) and refreshes when this window is back.</summary>
        private void Launch(string path)
        {
            try
            {
                Process.Start(path);
                _refreshOnActivate = true;
            }
            catch (Exception ex)
            {
                Fail("Could not open " + Path.GetFileName(path) + ".\n" + _kind.NoProgramText, ex);
            }
        }

        /// <summary>
        /// Asks for a file name in the folder until it is valid and free; <paramref name="extension"/> is added to it.
        /// Null = cancelled or unchanged. <paramref name="current"/> = the file being renamed (a change of upper / lower case only
        /// is allowed).
        /// </summary>
        private string AskTarget(string title, string subtitle, string initial, string current, string extension)
        {
            string text = initial;
            while (true)
            {
                text = FileNamePrompt.Ask(this, title, subtitle, text, extension);
                if (text == null) return null;

                string error;
                string name = MakeFileName(text, extension, _kind.Extensions, out error);
                if (error == null)
                {
                    string path = Path.Combine(_folder, name);
                    if (current != null && string.Equals(path, current, StringComparison.Ordinal)) return null;   // unchanged
                    bool sameFile = current != null && string.Equals(path, current, StringComparison.OrdinalIgnoreCase);
                    if (sameFile || !File.Exists(path)) return path;
                    error = "A file named " + name + " already exists in this folder. Choose another name.";
                }
                AppDialog.Show(this, error, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Fail(string message, Exception ex)
        {
            AppDialog.Show(this, message + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private bool IsLoaded(StudentFile x)
        {
            return !string.IsNullOrEmpty(_settings.LastCsvPath) && SamePath(x.Path, _settings.LastCsvPath);
        }

        /// <summary>Same file or folder, whatever the case, short (8.3) names or "..\" in either path.</summary>
        private static bool SamePath(string a, string b)
        {
            return string.Equals(FullPath(a).TrimEnd('\\'), FullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        private static string FullPath(string path)
        {
            try { return Path.GetFullPath(path); }
            catch (Exception ex) when (IsFileError(ex)) { return path ?? ""; }
        }

        // ===================== Data =====================
        /// <summary>The chosen folder, else the folder of the last student file (if it is of this type); null when neither is set.</summary>
        internal static string ResolveFolder(AppSettings s, StudentFileKind kind)
        {
            string folder = (kind.GetFolder(s) ?? "").Trim();
            if (folder.Length == 0 && !string.IsNullOrEmpty(s.LastCsvPath))
            {
                try { folder = kind.Matches(s.LastCsvPath) ? Path.GetDirectoryName(s.LastCsvPath) ?? "" : ""; }
                catch (ArgumentException) { folder = ""; }   // invalid characters in an old saved path
            }
            if (folder.Length == 0) return null;
            folder = FullPath(folder).TrimEnd('\\');
            return folder.Length == 2 && folder[1] == ':' ? folder + "\\" : folder;   // "C:" -> "C:\"
        }

        private List<StudentFile> Scan(string folder)
        {
            var list = new List<StudentFile>();
            if (folder == null || !Directory.Exists(folder)) return list;
            FileInfo[] files;
            try { files = new DirectoryInfo(folder).GetFiles(); }
            catch (Exception ex) when (IsFileError(ex)) { return list; }

            foreach (FileInfo f in files)
            {
                if (!_kind.Matches(f.Name)) continue;   // exact extensions only; Excel's ~$ lock files are left out
                StudentFile x;
                if (!_checked.TryGetValue(f.FullName, out x) || x.Size != f.Length || x.Modified != f.LastWriteTime ||
                    !string.Equals(x.Name, f.Name, StringComparison.Ordinal))
                {
                    x = Analyze(f, _kind);
                    // A file that could not be read (open in another program…) is tried again next time.
                    if (x.Error == null) _checked[f.FullName] = x;
                    else _checked.Remove(f.FullName);
                }
                list.Add(x);
            }
            return list;
        }

        /// <summary>Reads the file the way Load Students does and counts what it would load.</summary>
        private static StudentFile Analyze(FileInfo f, StudentFileKind kind)
        {
            var x = new StudentFile { Path = f.FullName, Name = f.Name, Size = f.Length, Modified = f.LastWriteTime };
            StudentTable table;
            try { table = kind.Read(f.FullName); }
            catch (Exception ex) when (IsReadError(ex))
            {
                x.OldFormat = string.Equals(f.Extension, ".xls", StringComparison.OrdinalIgnoreCase);
                x.Error = ex is IOException && !(ex is FileNotFoundException) ? "In use by another program, or unreadable (" + ex.Message + ")" : ex.Message;
                return x;
            }
            x.Sheet = table.Sheet;
            x.Sheets = table.Sheets;
            List<List<string>> rows = table.Rows;
            if (rows.Count == 0) return x;

            List<string> header = rows[0];
            x.HasHeader = true;
            x.Columns = header.Count(h => Clean(h).Length > 0);
            int idIndex = IndexOf(header, StudentColumns.StudentId);
            x.HasId = idIndex >= 0;
            foreach (string column in StudentColumns.All)
            {
                if (IndexOf(header, column) >= 0) continue;
                if (StudentColumns.ListOnly.Contains(column)) continue;   // fee_status: not on the card, so nothing is missing there
                if (column == StudentColumns.Faculty && IndexOf(header, "Department") >= 0) continue;   // the loader accepts either
                x.MissingColumns.Add(column);
            }

            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int r = 1; r < rows.Count; r++)
            {
                x.Students++;
                if (idIndex < 0) continue;
                string id = idIndex < rows[r].Count ? rows[r][idIndex].Trim() : "";
                if (id.Length == 0) x.MissingIds++;
                else if (!ids.Add(id)) x.DuplicateIds++;
            }
            return x;
        }

        private static string StatusText(StudentFile x)
        {
            if (x.Error != null) return Lang.T(x.OldFormat ? "✖ Old .xls format" : "✖ Cannot read");
            if (!x.HasHeader) return Lang.T("Empty file");
            if (!x.HasId) return Lang.T("✖ No NPIC-ID column");
            if (x.Students == 0) return Lang.T("No students yet");
            var issues = new List<string>();
            if (x.MissingIds > 0) issues.Add(Lang.F("{0} without ID", x.MissingIds));
            if (x.DuplicateIds > 0) issues.Add(Lang.T(x.DuplicateIds + " duplicate ID" + (x.DuplicateIds == 1 ? "" : "s")));
            return issues.Count > 0 ? "⚠ " + string.Join(" · ", issues) : Lang.T("✔ Ready");
        }

        private static Color StatusColor(StudentFile x)
        {
            if (x.Error != null || (x.HasHeader && !x.HasId)) return Danger;
            if (!x.HasHeader || x.Students == 0) return TextMuted;
            return HasWarnings(x) ? Warning : Success;
        }

        private static bool HasWarnings(StudentFile x) { return x.MissingIds > 0 || x.DuplicateIds > 0; }

        /// <summary>One line on what Load Students would do with the file, or why it cannot.</summary>
        /// <param name="inList">
        /// True for a file of the list: the fix names the Edit button. False for a file picked with Open Other File…, which Edit
        /// does not open: only the reason. (The English joined text is the table key, so both stay translated.)
        /// </param>
        private string Explain(StudentFile x, bool inList = true)
        {
            if (x.OldFormat)
                return Lang.T("Old Excel 97-2003 (.xls) file. Open it in Excel and save it as \"Excel Workbook (*.xlsx)\" to load it.");
            if (x.Error != null) return Lang.F("Cannot read the file: {0}", Lang.T(FirstParagraph(x.Error)));
            if (!x.HasHeader)
                return inList ? Lang.F("The file is empty. Click Edit to add the header row: {0}", CsvStudentLoader.Header)
                              : Lang.T("The file is empty.");
            if (!x.HasId) return Lang.T(inList ? _kind.NoIdText + " Click Edit to fix the header." : _kind.NoIdText);
            if (x.Students == 0)
                return Lang.T(inList ? "Only the header row is there. Click Edit to add students (one per row)."
                                     : "Only the header row is there.");

            var notes = new List<string>();
            if (x.MissingIds > 0) notes.Add(Lang.F("{0} without a StudentId (highlighted in the preview)", Plural(x.MissingIds, "row")));
            if (x.DuplicateIds > 0) notes.Add(Lang.F("{0} used more than once", Plural(x.DuplicateIds, "StudentId")));
            if (x.MissingColumns.Count > 0)
                notes.Add(Lang.F("missing columns: {0}", string.Join(", ", x.MissingColumns.Take(4)) +
                          (x.MissingColumns.Count > 4 ? Lang.F(" and {0} more", x.MissingColumns.Count - 4) : "")));
            return notes.Count == 0 ? Lang.T("Ready to load — press Enter or double-click.")
                : Lang.F("Can be loaded, but: {0}.", string.Join("; ", notes));
        }

        /// <summary>Tool tip of the Sheet cell: every sheet of the workbook, and which one Load Students reads.</summary>
        private static string SheetsText(StudentFile x)
        {
            return Lang.F("Sheets in this workbook: {0}", string.Join(", ", x.Sheets)) + "\n" +
                   Lang.T("Load Students reads the first sheet whose first row has an NPIC-ID column.");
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
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, ShowCellToolTips = true, StandardTab = true
            };
            grid.RowTemplate.MinimumHeight = 30;
            grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceAlt;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceAlt;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font(CardFonts.UI, 9f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.DefaultCellStyle.BackColor = Surface;
            grid.DefaultCellStyle.ForeColor = TextMain;
            grid.DefaultCellStyle.SelectionBackColor = AccentSoft;
            grid.DefaultCellStyle.SelectionForeColor = Accent;
            grid.DefaultCellStyle.Padding = new Padding(4, 3, 4, 3);
            return grid;
        }

        /// <summary>
        /// "name" + <paramref name="extension"/> from what was typed (a typed <paramref name="known"/> extension is dropped first);
        /// <paramref name="error"/> says why it cannot be a file name.
        /// </summary>
        private static string MakeFileName(string text, string extension, string[] known, out string error)
        {
            error = null;
            string name = (text ?? "").Trim();
            foreach (string ext in known)
            {
                if (!name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) continue;
                name = name.Substring(0, name.Length - ext.Length).TrimEnd();
                break;
            }
            name = name.TrimEnd('.', ' ');
            if (name.Length == 0) error = "Type a name for the file.";
            else if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                error = "A file name cannot contain any of these characters:  \\ / : * ? \" < > |";
            return error == null ? name + extension : null;
        }

        /// <summary>"{name}{ext}", or "{name} (2){ext}", "{name} (3){ext}"… when taken.</summary>
        private static string UniquePath(string folder, string name, string extension)
        {
            string path = Path.Combine(folder, name + extension);
            for (int n = 2; File.Exists(path); n++) path = Path.Combine(folder, name + " (" + n + ")" + extension);
            return path;
        }

        /// <summary>Columns up to the last non-blank cell of the first <paramref name="count"/> rows (sheets often end in empty cells).</summary>
        private static int UsedWidth(List<List<string>> rows, int count)
        {
            int width = 0;
            foreach (List<string> row in rows.Take(count))
            {
                for (int c = row.Count - 1; c >= width; c--)
                {
                    if (string.IsNullOrWhiteSpace(row[c])) continue;
                    width = c + 1;
                    break;
                }
            }
            return width;
        }

        private static int IndexOf(List<string> header, string column)
        {
            for (int i = 0; i < header.Count; i++)
                if (string.Equals(StudentColumns.Canonical(header[i]), column, StringComparison.OrdinalIgnoreCase)) return i;   // old names count
            return -1;
        }

        /// <summary>Header cell as the loader compares it: trimmed, without a UTF-8 byte-order mark.</summary>
        private static string Clean(string cell) { return (cell ?? "").Trim().TrimStart('\uFEFF'); }

        /// <summary>The first paragraph of a message, on one line ("…not supported.\n\nOpen the file…" → "…not supported.").</summary>
        private static string FirstParagraph(string text)
        {
            text = (text ?? "").Replace("\r", "");
            int cut = text.IndexOf("\n\n", StringComparison.Ordinal);
            return (cut < 0 ? text : text.Substring(0, cut)).Replace('\n', ' ').Trim();
        }

        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }

        /// <summary>What reading a student file can throw: an I/O error, or a file that is damaged / of an old format.</summary>
        private static bool IsReadError(Exception ex) { return IsFileError(ex) || StudentFileKind.IsFormatError(ex); }

        /// <summary>"3 CSV files" in the app's language (the Khmer table has "{0} CSV files", "{0} rows"…).</summary>
        private static string Plural(int n, string word) { return Lang.T(n.ToString("N0") + " " + word + (n == 1 ? "" : "s")); }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.#") + " KB";
            return (bytes / (1024.0 * 1024)).ToString("0.#") + " MB";
        }

        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T(text));
        }
    }

    /// <summary>Small popup asking for a file name (New… / Rename… on the CSV Files and Excel Files pages).</summary>
    internal sealed class FileNamePrompt : ModalForm
    {
        private readonly TextBox _txtName;

        private FileNamePrompt(string title, string subtitle, string initial, string extension)
        {
            Text = title;
            Subtitle = subtitle;
            Glyph = Theme.IcoEdit;
            Resizable = false;
            DimOwner = false;   // the files page already dims the main window
            Size = new Size(480, 228);

            var label = new Label
            {
                Dock = DockStyle.Top, Height = 24, Text = "File name  (" + extension + " is added)", ForeColor = Theme.TextSoft,
                BackColor = Theme.Surface
            };
            _txtName = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, Text = initial ?? "" };
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 0), BackColor = Theme.Surface };
            body.Controls.Add(_txtName);
            body.Controls.Add(label);   // added last = docked first = on top

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("OK", PillKind.Primary, (s, e) => DialogResult = DialogResult.OK);
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txtName.Focus();
            _txtName.SelectAll();
        }

        /// <summary>The typed name, or null when cancelled. <paramref name="extension"/> = what the page adds (".csv", ".xlsx"…).</summary>
        public static string Ask(IWin32Window owner, string title, string subtitle, string initial, string extension)
        {
            using (var form = new FileNamePrompt(title, subtitle, initial, extension))
                return form.ShowDialog(owner) == DialogResult.OK ? form._txtName.Text : null;
        }
    }
}
