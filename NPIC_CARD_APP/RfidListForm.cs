using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "RFID Cards" page: every card number saved in the RFID CSV file (see <see cref="RfidCardWriter"/>).
    ///   "Saved cards" view: one row per student with the card UID, when it was printed and saved, by whom.
    ///   "Loaded students without a card" view: students of the current list that still need their card tapped.
    /// Both views can be limited to one generation (gen_no); saved cards also to a saved-date period.
    /// Rows can be grouped by saved date (saved cards) or by generation (both views).
    /// Double-click a row to select that student in the main list.
    /// Scan box: tap a card on the USB reader (it types the number and Enter here, or while the list has the focus):
    ///   a saved card → its row is shown and selected, with who it belongs to;
    ///   a new card with a student selected in "Loaded students without a card" → saved for that student, the student's
    ///   register row (<see cref="MainForm.RfidCopyRow"/>) is put on the clipboard, and the next student is selected.
    /// "Copy Register Row" copies the register row of the selected saved cards, as when they were saved (one line per card).
    ///   F5 = reload, Ctrl+F = search, Ctrl+C = copy card number(s), Ctrl+Shift+C = copy register row(s), Del = delete,
    ///   Esc = clear search / close
    /// </summary>
    public class RfidListForm : ModalForm
    {
        private const string DateTimeFormat = "yyyy-MM-dd HH:mm";
        private static readonly Font UidFont = new Font("Consolas", 9.75f);
        private static readonly Font GroupTitleFont = new Font(CardFonts.UI, 9.75f, FontStyle.Bold);

        private readonly AppSettings _settings;
        private readonly string _path;
        private readonly IList<Student> _students;
        private readonly Dictionary<string, Student> _byId = new Dictionary<string, Student>(StringComparer.OrdinalIgnoreCase);
        private readonly Func<string, bool> _showStudent;
        private readonly Func<string, DateTime?> _printedAt;
        private List<RfidRecord> _all = new List<RfidRecord>();
        private bool _busy, _fillingGens, _holdShow;
        private InputLanguage _inputBeforeScan;   // keyboard language to put back when the scan box / list loses the focus

        private readonly TextBox _txtScan;
        private readonly Label _lblScan;
        private readonly TextBox _txtSearch;
        private readonly ComboBox _cboView;
        private readonly ComboBox _cboGen;
        private readonly DateRangeField _rangeField;
        private readonly FlowLayoutPanel _dateGroup;
        private readonly ComboBox _cboGroup;
        private readonly HashSet<string> _collapsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // collapsed groups
        private List<RowItem> _shownItems = new List<RowItem>();   // rows matching now, collapsed groups included
        private readonly DataGridView _grid;
        private readonly Label _lblSummary, _lblEmpty;
        private readonly Button _btnCopy, _btnCopyRow, _btnDelete, _btnExport;

        private bool MissingView { get { return _cboView.SelectedIndex == 1; } }

        /// <summary>The chosen generation (a <see cref="GroupKey"/>), or null for all generations.</summary>
        private string GenFilter { get { var c = _cboGen.SelectedItem as GenChoice; return c == null ? null : c.Key; } }

        private bool GenFiltered { get { return GenFilter != null; } }

        /// <summary>True when the "Saved cards" view is limited to a period (not "All dates").</summary>
        private bool DateFiltered { get { return !MissingView && !_rangeField.IsAll; } }

        /// <summary>Saved-date filter of the "Saved cards" view: [from, to); false for all dates.</summary>
        private bool SavedRange(out DateTime from, out DateTime to)
        {
            from = _rangeField.Start;
            to = _rangeField.End.AddDays(1);   // the last day is included
            return DateFiltered;
        }

        private enum Grouping { None, SavedDate, Generation }

        /// <summary>The chosen grouping; by saved date only in the "Saved cards" view (students without a card have no date).</summary>
        private Grouping GroupMode
        {
            get
            {
                var mode = (Grouping)Math.Max(0, _cboGroup.SelectedIndex);
                return mode == Grouping.SavedDate && MissingView ? Grouping.None : mode;
            }
        }

        private bool Grouped { get { return GroupMode != Grouping.None; } }

        /// <param name="students">The loaded student list (may be empty), to find who has no card yet.</param>
        /// <param name="showStudent">Selects a student (by ID) in the main list; returns false when not loaded. May be null.</param>
        /// <param name="printedAt">When the student's card was last printed (print history), for a card scanned here. May be null.</param>
        public RfidListForm(AppSettings settings, IList<Student> students, Func<string, bool> showStudent,
            Func<string, DateTime?> printedAt = null)
        {
            _settings = settings;
            _path = RfidCardWriter.FilePath(settings);
            _students = students ?? new List<Student>();
            _showStudent = showStudent;
            _printedAt = printedAt;
            foreach (Student s in _students)
                if (s != null && !string.IsNullOrWhiteSpace(s.StudentId) && !_byId.ContainsKey(s.StudentId.Trim()))
                    _byId.Add(s.StudentId.Trim(), s);

            Text = "RFID Cards";
            Subtitle = "Card numbers saved for printed cards  ·  " + _path;
            Glyph = Theme.IcoList;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1100, work.Width), Math.Min(640, work.Height));
            MinimumSize = new Size(Math.Min(760, work.Width), Math.Min(400, work.Height));
            Font = new Font(CardFonts.UI, 9f);
            KeyPreview = true;

            // ---- Filters ----
            _txtSearch = new TextBox { Width = 260, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3, 7, 12, 3) };
            _txtSearch.HandleCreated += (s, e) => SetCueBanner(_txtSearch, "Search ID, name, card number… (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => ShowRecords();

            _cboView = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, Margin = new Padding(3, 6, 3, 3) };
            _cboView.Items.AddRange(new object[] { "Saved cards", "Loaded students without a card" });
            _cboView.SelectedIndex = 0;
            _cboView.SelectedIndexChanged += (s, e) => ShowRecords();

            // Wraps onto a second line when the window is too narrow, instead of cutting the date range off.
            var filters = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, 44),
                Padding = new Padding(13, 2, 13, 4), WrapContents = true, BackColor = Theme.SurfaceAlt
            };

            // ---- Generation: [All generations ▾] + one entry per gen_no (filled by LoadRecords) ----
            _cboGen = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, Margin = new Padding(3, 6, 3, 3) };
            _cboGen.Items.Add(new GenChoice(null, Lang.T("All generations")));
            _cboGen.SelectedIndex = 0;
            _cboGen.SelectedIndexChanged += (s, e) => { if (!_fillingGens) ShowRecords(); };

            // ---- Saved date: [📅 All dates ▾] → quick choices + calendar in one drop-down ----
            _rangeField = new DateRangeField { Margin = new Padding(6, 5, 0, 0), MaxDate = DateTime.Today };
            _rangeField.AddPreset("All dates");
            _rangeField.AddPreset("Today", () => DateTime.Today);
            _rangeField.AddPreset("Yesterday", () => DateTime.Today.AddDays(-1));
            _rangeField.AddPreset("Last 7 days", () => DateTime.Today.AddDays(-6), () => DateTime.Today);
            _rangeField.AddPreset("Last 30 days", () => DateTime.Today.AddDays(-29), () => DateTime.Today);
            _rangeField.AddPreset("This month", () => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), () => DateTime.Today);
            _rangeField.AddPreset("Last month",
                () => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1),
                () => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddDays(-1));
            _rangeField.SelectedPreset = 0;
            _rangeField.RangeChanged += (s, e) => ShowRecords();

            _dateGroup = new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = false, Margin = new Padding(14, 0, 0, 0), Padding = Padding.Empty
            };
            _dateGroup.Controls.Add(Caption("Saved"));
            _dateGroup.Controls.Add(_rangeField);

            // ---- Group: none / by saved date / by generation (order = Grouping) ----
            _cboGroup = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 6, 3, 3) };
            _cboGroup.Items.AddRange(new object[] { "Don't group", "Group by saved date", "Group by generation" });
            _cboGroup.SelectedIndex = 0;
            _cboGroup.SelectedIndexChanged += (s, e) => ShowRecords();

            filters.Controls.Add(_txtSearch);
            filters.Controls.Add(Caption("View"));
            filters.Controls.Add(_cboView);
            filters.Controls.Add(Caption("Generation", new Padding(14, 10, 0, 0)));
            filters.Controls.Add(_cboGen);
            filters.Controls.Add(_dateGroup);
            filters.Controls.Add(Caption("Group", new Padding(14, 10, 0, 0)));
            filters.Controls.Add(_cboGroup);

            // ---- Scan: a USB reader types the card number + Enter ----
            _txtScan = new TextBox
            {
                Width = 200, Font = new Font("Consolas", 11f), CharacterCasing = CharacterCasing.Upper, MaxLength = 80,
                BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(4, 4, 14, 0)
            };
            _txtScan.HandleCreated += (s, e) => SetCueBanner(_txtScan, "Tap a card on the reader…");
            _txtScan.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ScanCard(); }
            };
            // The reader types like a keyboard: with a Khmer layout active the card number comes out as Khmer letters.
            _txtScan.Enter += (s, e) => SwitchToEnglishInput();
            _txtScan.Leave += (s, e) => RestoreInputLanguage();

            _lblScan = new Label
            {
                Dock = DockStyle.Top, Height = 30, Padding = new Padding(16, 0, 16, 0), TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true, UseMnemonic = false, BackColor = Theme.Surface, Visible = false
            };

            // ---- Commands ----
            var toolbar = ModalUi.Toolbar();
            // Wraps onto a second line when the window is too narrow, instead of cutting the last buttons off.
            toolbar.WrapContents = true;
            toolbar.AutoSize = true;
            toolbar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            toolbar.MinimumSize = new Size(0, 52);
            toolbar.Padding = new Padding(16, 10, 16, 8);
            toolbar.Controls.Add(Caption("Scan", new Padding(0, 8, 0, 0)));
            toolbar.Controls.Add(_txtScan);
            toolbar.Controls.Add(ModalUi.ToolButton("Reload (F5)", (s, e) => LoadRecords()));
            _btnCopy = ModalUi.ToolButton("Copy Card No.", (s, e) => CopyUids());
            _btnCopyRow = ModalUi.ToolButton("Copy Register Row", (s, e) => CopyRegisterRows());
            _btnDelete = ModalUi.ToolButton("Delete Selected", (s, e) => DeleteSelected());
            _btnExport = ModalUi.ToolButton("Export CSV…", (s, e) => ExportCsv());
            toolbar.Controls.Add(_btnCopy);
            toolbar.Controls.Add(_btnCopyRow);
            toolbar.Controls.Add(_btnDelete);
            toolbar.Controls.Add(_btnExport);
            Button btnLost = ModalUi.ToolButton("Export Lost Cards…", (s, e) => LostCardsExport.Run(this, _settings));
            toolbar.Controls.Add(btnLost);
            Button btnHistory = ModalUi.ToolButton("Card History…", (s, e) => ShowHistory());
            toolbar.Controls.Add(btnHistory);
            toolbar.Controls.Add(ModalUi.ToolButton("Open in Excel", (s, e) => OpenFile()));
            toolbar.Controls.Add(ModalUi.ToolButton("Open Folder", (s, e) => OpenFolder()));

            // ---- List ----
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true,
                BackgroundColor = Theme.Surface, BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Theme.GridLine,
                RowHeadersVisible = false, EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 32, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable   // Ctrl+C copies the card numbers (CopyUids)
            };
            _grid.RowTemplate.Height = 30;
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.SurfaceAlt;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextSoft;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.SurfaceAlt;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font(CardFonts.UI, 9f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            _grid.DefaultCellStyle.BackColor = Theme.Surface;
            _grid.DefaultCellStyle.ForeColor = Theme.TextMain;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Accent;
            _grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.SurfaceAlt;
            _grid.SelectionChanged += (s, e) => UpdateButtons();
            // A card tapped while the list has the focus goes to the scan box (OnKeyPress): English keyboard here too.
            _grid.Enter += (s, e) => SwitchToEnglishInput();
            _grid.Leave += (s, e) => RestoreInputLanguage();
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ShowStudent(e.RowIndex); };
            _grid.RowPostPaint += PaintGroupHeader;
            _grid.CellClick += (s, e) =>
            {
                // After the click is done: rebuilding the rows inside a grid event is re-entrant.
                if (e.RowIndex >= 0 && _grid.Rows[e.RowIndex].Tag is GroupHeader)
                {
                    int index = e.RowIndex;
                    BeginInvoke(new Action(() => ToggleGroup(index)));
                }
            };

            _lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.TextSoft,
                BackColor = Theme.Surface, Visible = false, UseMnemonic = false
            };
            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            gridHost.Controls.Add(_grid);
            gridHost.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();

            _lblSummary = new Label { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblSummary);

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(gridHost);
            Controls.Add(_lblScan);
            Controls.Add(toolbar);
            Controls.Add(filters);
            Controls.Add(_lblSummary);

            var tip = new ToolTip();
            tip.SetTip(_txtScan, "Tap a card on the reader (it can also be tapped while the list has the focus).\n" +
                                 "A saved card: its row is shown.\n" +
                                 "A new card: select the student in “Loaded students without a card” first — the card is saved " +
                                 "for that student and the register row is copied.");
            tip.SetTip(_cboView, "Saved cards = every card number in the RFID file.\n" +
                                     "Loaded students without a card = students in the main list whose card has not been tapped yet.");
            tip.SetTip(_cboGen, "Show only the students of this generation (gen_no)");
            tip.SetTip(_rangeField, "Show only the cards saved (tapped) in this period: pick a quick choice, " +
                                    "or the first and the last day on the calendar");
            tip.SetTip(_cboGroup, "Group by saved date = one group per day the cards were saved (Saved cards view).\n" +
                                  "Group by generation = one group per gen_no (of the RFID file, or of the loaded student list when it is empty).\n" +
                                  "Click a group heading (or press Space on it) to collapse or expand it.");
            tip.SetTip(_btnCopy, "Copy the card numbers of the selected rows (Ctrl+C)");
            _btnCopy.Visible = Session.Can(Permission.CopyRfid);   // Copy RFID (MainForm.Roles.cs)
            tip.SetTip(_btnCopyRow, "Copy the register row of the selected cards, one line per card, to paste in the sheet (Ctrl+Shift+C).\n" +
                                    "Students not in the loaded list get only their ID, names and gen_no.");
            tip.SetTip(_btnDelete, "Remove the selected cards from the RFID file (Del), with the reason. The card numbers are kept in the card history; " +
                                   "lost cards are blocked.");
            tip.SetTip(_btnExport, "Save the rows shown now as a CSV file for Excel");
            tip.SetTip(btnLost, LostCardsExport.MenuTip + " (.xlsx or .csv)");
            tip.SetTip(btnHistory, "The cards the selected student had before: replaced, deleted, lost. With no row selected: every student.");
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadRecords();
            _txtSearch.Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // The focus may still be in the scan box / list: put the keyboard language back now.
            InputLanguage previous = _inputBeforeScan;
            _inputBeforeScan = null;
            if (previous != null)
                try { InputLanguage.CurrentInputLanguage = previous; }
                catch (Exception) { }
            base.OnFormClosed(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                // First Esc clears the scan box / the search, the next one closes the window.
                if (_txtScan.Focused && _txtScan.TextLength > 0) _txtScan.Clear();
                else if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                else Close();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5) { LoadRecords(); e.Handled = true; }
            else if (e.KeyData == (Keys.Control | Keys.F)) { _txtSearch.Focus(); _txtSearch.SelectAll(); e.Handled = true; }
            else if (e.KeyData == (Keys.Control | Keys.C) && _grid.Focused && _btnCopy.Enabled) { CopyUids(); e.Handled = true; }
            else if (e.KeyData == (Keys.Control | Keys.Shift | Keys.C) && _grid.Focused && _btnCopyRow.Enabled)
            {
                CopyRegisterRows();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Delete && _grid.Focused && _btnDelete.Enabled) { DeleteSelected(); e.Handled = true; }
            else if (e.KeyCode == Keys.Space && _grid.Focused && _grid.CurrentRow != null && _grid.CurrentRow.Tag is GroupHeader)
            {
                int index = _grid.CurrentRow.Index;
                BeginInvoke(new Action(() => ToggleGroup(index)));
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            // A USB reader types like a keyboard: a card tapped while the list has the focus (e.g. just after selecting
            // a student) goes to the scan box, and its Enter then scans it.
            if (!e.Handled && _grid.Focused && !_busy && !char.IsControl(e.KeyChar) && !char.IsWhiteSpace(e.KeyChar))
            {
                _txtScan.Focus();
                _txtScan.Text = char.ToUpperInvariant(e.KeyChar).ToString();
                _txtScan.SelectionStart = _txtScan.TextLength;
                e.Handled = true;
            }
        }

        // ===================== Data =====================

        private void LoadRecords()
        {
            try
            {
                _all = RfidCardWriter.Load(_path);
            }
            catch (Exception ex)
            {
                _all = new List<RfidRecord>();
                AppDialog.Show(this, "Could not read the RFID file:\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            FillGenChoices();
            ShowRecords();
        }

        /// <summary>
        /// One choice per generation of the RFID file and of the loaded students, in generation order.
        /// The chosen generation stays chosen when it is still there.
        /// </summary>
        private void FillGenChoices()
        {
            string current = GenFilter;
            var keys = _all.Select(r => GroupKey(RecordGen(r)))
                .Concat(_byId.Values.Select(s => GroupKey((s.Generation ?? "").Trim())))
                .Distinct(StringComparer.OrdinalIgnoreCase);

            _fillingGens = true;
            _cboGen.BeginUpdate();
            while (_cboGen.Items.Count > 1) _cboGen.Items.RemoveAt(1);   // "All generations" stays
            int select = 0;
            foreach (string key in OrderKeys(keys))
            {
                int i = _cboGen.Items.Add(new GenChoice(key, GroupTitle(key)));
                if (string.Equals(key, current, StringComparison.OrdinalIgnoreCase)) select = i;
            }
            _cboGen.SelectedIndex = select;
            _cboGen.EndUpdate();
            _fillingGens = false;   // the caller shows the records
        }

        /// <summary>gen_no of the RFID file (Excel); when empty, of the student list loaded now (null = not in it either).</summary>
        private string RecordGen(RfidRecord r)
        {
            Student student;
            return !string.IsNullOrWhiteSpace(r.Generation) ? r.Generation.Trim()
                : _byId.TryGetValue(r.StudentId ?? "", out student) ? (student.Generation ?? "").Trim() : null;
        }

        private bool GenMatches(string generation)
        {
            string filter = GenFilter;
            return filter == null || string.Equals(GroupKey(generation), filter, StringComparison.OrdinalIgnoreCase);
        }

        private void ShowRecords()
        {
            if (_holdShow) return;   // several filters are being reset: shown once at the end
            string q = _txtSearch.Text.Trim();
            var saved = new HashSet<string>(_all.Select(r => r.StudentId), StringComparer.OrdinalIgnoreCase);
            var loaded = new HashSet<string>(_students.Where(s => s != null).Select(s => (s.StudentId ?? "").Trim()),
                StringComparer.OrdinalIgnoreCase);

            _grid.SuspendLayout();
            _grid.Rows.Clear();
            _grid.Columns.Clear();
            int shown = MissingView ? FillMissing(q, saved) : FillSaved(q, loaded, saved);
            _grid.ResumeLayout();

            // ---- Summary ----
            int loadedWithCard = loaded.Count(saved.Contains);
            string coverage = loaded.Count == 0 ? Lang.T("No student list loaded")
                : Lang.F("{0} of {1} loaded students have a card", loadedWithCard, loaded.Count);
            int duplicates = _all.GroupBy(r => r.RfidUid, StringComparer.OrdinalIgnoreCase).Count(g => g.Key.Length > 0 && g.Count() > 1);
            _lblSummary.ForeColor = duplicates > 0 ? Theme.Danger : Theme.TextSoft;
            _lblSummary.Text = Lang.F("{0} card(s) saved  ·  {1}{2}{3}\nDouble-click a row to select the student in the main list.",
                _all.Count, coverage,
                shown == (MissingView ? loaded.Count - loadedWithCard : _all.Count) ? ""
                    : DateFiltered || GenFiltered ? Lang.F("  ·  {0} shown ({1})", shown, FilterText())
                    : Lang.F("  ·  {0} match the search", shown),
                duplicates > 0 ? Lang.F("  ·  {0} card number(s) saved for more than one student (red) — fix them in Excel", duplicates) : "");

            if (MissingView)
                _lblEmpty.Text = loaded.Count == 0
                    ? "No student list is loaded.\n\nImport the students first to see who still needs a card."
                    : q.Length > 0 ? "No students without a card match the search."
                    : GenFiltered ? "Every loaded student of this generation has a card saved. ✓"
                    : "Every loaded student has a card saved. ✓";
            else
                _lblEmpty.Text = _all.Count == 0
                    ? "No RFID cards saved yet.\n\nAfter printing, tap each card on the reader on the RFID tab of the main window."
                    : DateFiltered && GenFiltered && q.Length == 0 ? "No cards of this generation were saved in this period."
                    : DateFiltered && q.Length == 0 ? "No cards were saved in this period."
                    : GenFiltered && q.Length == 0 ? "No cards saved for this generation."
                    : DateFiltered ? "No cards saved in this period match the search."
                    : GenFiltered ? "No cards of this generation match the search."
                    : "No cards match the search.";
            _lblEmpty.Visible = shown == 0;
            UpdateButtons();
        }

        private int FillSaved(string q, HashSet<string> loaded, HashSet<string> saved)
        {
            AddColumn("Student ID", 100);
            AddColumn("Name (KH)", 170);
            AddColumn("Name (EN)", 170);
            AddColumn("Gen.", 55);
            AddColumn("Card number", 150).DefaultCellStyle.Font = UidFont;
            AddColumn("Printed", 125, typeof(DateTime));
            AddColumn("Saved", 125, typeof(DateTime));
            AddColumn("By", 100);
            AddColumn("Computer", 110);
            const int uidColumn = 4;

            var duplicateUids = new HashSet<string>(
                _all.GroupBy(r => r.RfidUid, StringComparer.OrdinalIgnoreCase)
                    .Where(g => g.Key.Length > 0 && g.Count() > 1).Select(g => g.Key),
                StringComparer.OrdinalIgnoreCase);

            DateTime from, to;
            bool dated = SavedRange(out from, out to);

            var items = new List<RowItem>();
            foreach (RfidRecord r in _all
                         .Where(r => !dated || (r.UploadedAt.HasValue && r.UploadedAt.Value >= from && r.UploadedAt.Value < to))
                         .OrderByDescending(r => r.UploadedAt ?? DateTime.MinValue))
            {
                string gen = RecordGen(r);
                if (!GenMatches(gen)) continue;
                if (q.Length > 0 && !(Has(r.StudentId, q) || Has(r.NameKh, q) || Has(r.NameEn, q) || Has(gen, q) ||
                                      Has(r.RfidUid, q) || Has(r.UploadedBy, q) || Has(r.Computer, q)))
                    continue;
                RfidRecord record = r;
                items.Add(new RowItem
                {
                    Tag = r, Generation = gen, Saved = r.UploadedAt,
                    // Boxed empty DateTime? = null, which the grid shows blank and sorts last.
                    Values = new object[] { r.StudentId, r.NameKh, r.NameEn, gen ?? "", r.RfidUid,
                        r.PrintedAt, r.UploadedAt, r.UploadedBy, r.Computer },
                    Style = row =>
                    {
                        if (duplicateUids.Contains(record.RfidUid)) Tone(row.Cells[uidColumn], Theme.Danger);
                        if (loaded.Count > 0 && !loaded.Contains(record.StudentId)) Tone(row.Cells[0], Theme.TextSoft);   // not in the list loaded now
                    }
                });
            }

            AddRows(items, (key, count) =>
            {
                string text = Lang.F("{0} card(s)", count);
                if (GroupMode != Grouping.Generation || key == GenUnknown || key == GenNone) return text;
                // Coverage of the whole generation, whatever the search: how many still need a card.
                int total = 0, withCard = 0;
                foreach (Student s in _byId.Values)
                    if (string.Equals((s.Generation ?? "").Trim(), key, StringComparison.OrdinalIgnoreCase))
                    {
                        total++;
                        if (saved.Contains(s.StudentId.Trim())) withCard++;
                    }
                return text + "  ·  " + Lang.F("{0} of {1} loaded students have a card", withCard, total);
            });
            return items.Count;
        }

        private int FillMissing(string q, HashSet<string> saved)
        {
            AddColumn("Student ID", 100);
            AddColumn("Name (KH)", 190);
            AddColumn("Name (EN)", 190);
            AddColumn("Faculty", 180);
            AddColumn("Level", 100);
            AddColumn("Gen.", 60);

            var items = new List<RowItem>();
            foreach (Student s in _students.Where(s => s != null && !string.IsNullOrWhiteSpace(s.StudentId) &&
                                                        !saved.Contains(s.StudentId.Trim()) &&
                                                        GenMatches((s.Generation ?? "").Trim()) &&
                                                        (q.Length == 0 || Has(s.StudentId, q) || Has(s.NameKh, q) ||
                                                         Has(s.NameEn, q) || Has(s.Faculty, q))))
            {
                items.Add(new RowItem
                {
                    Tag = s, Generation = (s.Generation ?? "").Trim(),
                    Values = new object[] { s.StudentId, s.NameKh, s.NameEn, s.Faculty, s.Level, s.Generation }
                });
            }
            AddRows(items, (key, count) => Lang.F("{0} student(s) without a card", count));
            return items.Count;
        }

        private DataGridViewColumn AddColumn(string title, int width, Type type = null)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = title, Width = width, ValueType = type ?? typeof(string),
                // Sorting by a column would mix the groups up.
                SortMode = Grouped ? DataGridViewColumnSortMode.NotSortable : DataGridViewColumnSortMode.Automatic
            };
            if (type == typeof(DateTime)) col.DefaultCellStyle.Format = DateTimeFormat;
            _grid.Columns.Add(col);
            return col;
        }

        // ===================== Group by saved date / by generation =====================

        private const string GenUnknown = "\u0001unknown";   // saved card of a student who is not in the loaded list
        private const string GenNone = "\u0002none";         // loaded student with an empty gen_no
        private const string DateNone = "\u0003nodate";      // saved card without a saved date
        private const string DatePrefix = "\u0004";          // date group keys: never equal to a generation

        /// <summary>One data row before it is added: grouped by <see cref="Saved"/> day or <see cref="Generation"/>.</summary>
        private sealed class RowItem
        {
            public object Tag;
            public object[] Values;
            public string Generation;          // null = unknown (not in the loaded list)
            public DateTime? Saved;            // when the card was saved; null for students without a card
            public Action<DataGridViewRow> Style;
        }

        /// <summary>An entry of the generation filter: Key = <see cref="GroupKey"/>, or null for all generations.</summary>
        private sealed class GenChoice
        {
            public readonly string Key, Text;
            public GenChoice(string key, string text) { Key = key; Text = text; }
            public override string ToString() { return Text; }
        }

        /// <summary>Tag of a generation heading row.</summary>
        private sealed class GroupHeader
        {
            public string Key;
            public string Title, Detail;
            public bool Collapsed;
        }

        private static string GroupKey(string generation)
        {
            return generation == null ? GenUnknown : generation.Length == 0 ? GenNone : generation;
        }

        /// <summary>The number in a generation ("12", "Gen 12", "១២"), for sorting 2 before 10; null when it has none.</summary>
        private static int? GenNumber(string key)
        {
            var digits = new string(key.Select(c => c >= '០' && c <= '៩' ? (char)('0' + (c - '០')) : c)
                .SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray());
            int n;
            return digits.Length > 0 && digits.Length < 9 && int.TryParse(digits, out n) ? n : (int?)null;
        }

        /// <summary>Generation order: numbered ones by number (2 before 10), other names, then no generation, unknown last.</summary>
        private static IEnumerable<string> OrderKeys(IEnumerable<string> keys)
        {
            return keys.OrderBy(k => k == GenUnknown ? 3 : k == GenNone ? 2 : GenNumber(k).HasValue ? 0 : 1)
                .ThenBy(k => GenNumber(k) ?? 0)
                .ThenBy(k => k, StringComparer.OrdinalIgnoreCase);
        }

        private static string GroupTitle(string key)
        {
            return key == GenUnknown ? Lang.T("Not in the loaded student list")
                : key == GenNone ? Lang.T("No generation")
                : Lang.F("Generation {0}", key);
        }

        private static string DateKey(DateTime? saved)
        {
            return saved.HasValue ? DatePrefix + saved.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : DateNone;
        }

        /// <summary>"Today  ·  07-Dec-2026", "Yesterday  ·  06-Dec-2026", "05-Dec-2026" or "No saved date".</summary>
        private static string DateTitle(DateTime? saved)
        {
            if (!saved.HasValue) return Lang.T("No saved date");
            DateTime day = saved.Value.Date;
            string date = AppDate.Format(day);
            return day == DateTime.Today ? Lang.T("Today") + "  ·  " + date
                : day == DateTime.Today.AddDays(-1) ? Lang.T("Yesterday") + "  ·  " + date
                : date;
        }

        /// <summary>
        /// Adds the rows: as they are, or under one heading per saved day (newest first, no date last) or per generation
        /// (in generation order, unknown last). A heading click collapses / expands its group (<see cref="_collapsed"/>).
        /// </summary>
        private void AddRows(List<RowItem> items, Func<string, int, string> detail)
        {
            _shownItems = new List<RowItem>();
            Grouping mode = GroupMode;
            if (mode == Grouping.None)
            {
                foreach (RowItem item in items) AddRow(item);
                _shownItems.AddRange(items);
                return;
            }

            bool byDate = mode == Grouping.SavedDate;
            Func<RowItem, string> keyOf = i => byDate ? DateKey(i.Saved) : GroupKey(i.Generation);
            var groups = items.GroupBy(keyOf, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, StringComparer.OrdinalIgnoreCase);
            IEnumerable<string> order = byDate
                ? groups.Keys.OrderBy(k => k == DateNone ? 1 : 0).ThenByDescending(k => k, StringComparer.Ordinal)
                : OrderKeys(groups.Keys);
            foreach (IGrouping<string, RowItem> group in order.Select(k => groups[k]))
            {
                var header = new GroupHeader
                {
                    Key = group.Key,
                    Title = byDate ? DateTitle(group.First().Saved) : GroupTitle(group.Key),
                    Detail = detail(group.Key, group.Count()),
                    Collapsed = _collapsed.Contains(group.Key)
                };
                int i = _grid.Rows.Add();
                DataGridViewRow row = _grid.Rows[i];
                row.Tag = header;
                row.Height = 34;
                row.DefaultCellStyle.BackColor = row.DefaultCellStyle.SelectionBackColor = Theme.Tile;

                if (!header.Collapsed)
                    foreach (RowItem item in group) AddRow(item);
                _shownItems.AddRange(group);
            }
        }

        private static string FormatCell(object value, DataGridViewColumn column)
        {
            if (value == null) return "";
            var formattable = value as IFormattable;
            string format = column.DefaultCellStyle.Format;
            return formattable != null && !string.IsNullOrEmpty(format)
                ? formattable.ToString(format, System.Globalization.CultureInfo.CurrentCulture)
                : Convert.ToString(value);
        }

        private void AddRow(RowItem item)
        {
            int i = _grid.Rows.Add(item.Values);
            DataGridViewRow row = _grid.Rows[i];
            row.Tag = item.Tag;
            if (item.Style != null) item.Style(row);
        }

        private void ToggleGroup(int rowIndex)
        {
            var header = _grid.Rows[rowIndex].Tag as GroupHeader;
            if (header == null) return;
            if (!_collapsed.Remove(header.Key)) _collapsed.Add(header.Key);

            int top = _grid.FirstDisplayedScrollingRowIndex;
            ShowRecords();
            if (top >= 0 && top < _grid.Rows.Count) _grid.FirstDisplayedScrollingRowIndex = top;
            if (rowIndex < _grid.Rows.Count)
            {
                _grid.ClearSelection();
                _grid.CurrentCell = _grid.Rows[rowIndex].Cells[0];
            }
        }

        /// <summary>Paints a heading across the whole row: chevron, "Generation 12", then the counts.</summary>
        private void PaintGroupHeader(object sender, DataGridViewRowPostPaintEventArgs e)
        {
            var header = _grid.Rows[e.RowIndex].Tag as GroupHeader;
            if (header == null) return;
            Graphics g = e.Graphics;
            Rectangle r = e.RowBounds;
            r.Width = Math.Min(r.Width, _grid.DisplayRectangle.Width);
            using (var b = new SolidBrush(Theme.Tile)) g.FillRectangle(b, r);
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
            if (_grid.Rows[e.RowIndex].Selected && _grid.Focused)
                using (var pen = new Pen(Theme.AccentOutline)) g.DrawRectangle(pen, r.Left, r.Top, r.Width - 1, r.Height - 2);

            Theme.HighQuality(g);
            Theme.DrawIcon(g, header.Collapsed ? "" : "", 10f, Theme.Accent, new RectangleF(r.Left + 6, r.Top, 20, r.Height));
            int titleWidth = TextRenderer.MeasureText(header.Title, GroupTitleFont).Width;
            TextRenderer.DrawText(g, header.Title, GroupTitleFont, new Rectangle(r.Left + 28, r.Top, titleWidth + 4, r.Height),
                Theme.Accent, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
            TextRenderer.DrawText(g, "·  " + header.Detail, _grid.Font,
                new Rectangle(r.Left + 28 + titleWidth + 8, r.Top, Math.Max(0, r.Width - titleWidth - 40), r.Height),
                Theme.TextSoft, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.Left |
                                TextFormatFlags.EndEllipsis);
        }

        private static void Tone(DataGridViewCell cell, Color color)
        {
            cell.Style.ForeColor = color;
            cell.Style.SelectionForeColor = color;
        }

        // ===================== Scan a card =====================

        /// <summary>
        /// The card number in the scan box: a saved card → its row is shown; a new card → saved for the student selected in
        /// "Loaded students without a card" (see the class summary).
        /// </summary>
        private async void ScanCard()
        {
            if (_busy) return;
            string typed = _txtScan.Text.Trim();
            if (typed.Length == 0) return;
            string uid = RfidCardWriter.NormalizeUid(typed);
            if (uid == null)
            {
                ShowScanResult(Lang.F("“{0}” is not an RFID card number. Tap the card again.", typed), Theme.Danger);
                _txtScan.SelectAll();
                return;
            }
            _txtScan.Clear();

            // Before reloading, which rebuilds the rows.
            Student target = SelectedStudentWithoutCard();
            int targetRow = _grid.CurrentRow != null ? _grid.CurrentRow.Index : -1;
            LoadRecords();   // another PC may have saved this card meanwhile

            RfidRecord owner = _all.FirstOrDefault(r => string.Equals((r.RfidUid ?? "").Trim(), uid, StringComparison.OrdinalIgnoreCase));
            if (owner != null)
            {
                RevealCard(owner);
                ShowScanResult(Lang.F("Card {0} belongs to {1}  ·  saved {2}", uid, Describe(owner.StudentId, owner.NameEn, owner.NameKh),
                    owner.UploadedAt.HasValue ? owner.UploadedAt.Value.ToString(DateTimeFormat) : "—"), Theme.Accent);
                _txtScan.Focus();
                return;
            }

            if (target == null)
            {
                ShowScanResult(Lang.F("Card {0} is not saved for any student. To add it: choose “Loaded students without a card”, " +
                                      "select the student, then tap the card again.", uid), Theme.Warning);
                _txtScan.Focus();
                return;
            }
            await AddCard(target, uid, targetRow);
        }

        /// <summary>Saves <paramref name="uid"/> for <paramref name="s"/>, copies the register row, then selects the next student.</summary>
        private async Task AddCard(Student s, string uid, int rowIndex)
        {
            string id = s.StudentId.Trim();
            string who = Describe(id, s.NameEn, s.NameKh);
            DateTime? printed = _printedAt == null ? null : _printedAt(id);

            string question = Lang.F("Save RFID card {0} for {1}?", uid, who);
            if (!printed.HasValue) question += "\n\n" + Lang.T("This student has no printed card in the print history.");
            if (AppDialog.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    printed.HasValue ? MessageBoxDefaultButton.Button1 : MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                ShowScanResult(Lang.F("Not saved: card {0} for {1}.", uid, who), Theme.TextSoft);
                _txtScan.Focus();
                return;
            }

            SetBusy(true);
            bool saved = false;
            try
            {
                RfidSaveResult result = await RfidCardWriter.SaveAsync(_settings, s, uid, printed, false, CancellationToken.None);

                // A card reported lost is not used again; an administrator may save it when it was marked lost by mistake.
                bool allowLost = false;
                if (result.Status == RfidSaveStatus.Lost)
                {
                    if (!RfidLostCard.AllowAnyway(this, Text, uid, result))
                    {
                        ShowScanResult(Lang.T("Not saved:") + " " + RfidLostCard.Describe(uid, result), Theme.Danger);
                        return;
                    }
                    allowLost = true;
                    result = await RfidCardWriter.SaveAsync(_settings, s, uid, printed, false, CancellationToken.None, allowLost: true);
                }

                if (result.Status == RfidSaveStatus.NeedsReplace)
                {
                    // Saved from another PC since this window read the file.
                    // Lost, damaged, reprinted…: the reason goes to the card history with the old card number.
                    RfidReplacement replacement = RfidReplaceDialog.Ask(this, who, result.PreviousUid, uid);
                    if (replacement == null)
                    {
                        ShowScanResult(Lang.F("Not saved: kept card {0} for {1}.", result.PreviousUid, id), Theme.Warning);
                        return;
                    }
                    result = await RfidCardWriter.SaveAsync(_settings, s, uid, printed, true, CancellationToken.None,
                        replacement: replacement, allowLost: allowLost);
                }
                if (result.Status == RfidSaveStatus.Lost)
                {
                    // Reported lost from another PC while the questions were open.
                    ShowScanResult(Lang.T("Not saved:") + " " + RfidLostCard.Describe(uid, result), Theme.Danger);
                    return;
                }
                if (result.Status == RfidSaveStatus.InUse)
                {
                    ShowScanResult(Lang.F("Not saved: card {0} belongs to student {1}.", uid, result.OtherStudentId), Theme.Danger);
                    AppDialog.Show(this, Lang.F("RFID card {0} is already saved for student {1}.\n\nNothing was changed.", uid, result.OtherStudentId),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // The student's row for the card register sheet, ready to paste (Ctrl+V), as on the RFID tab.
                saved = true;
                bool copied = TrySetClipboard(MainForm.RfidCopyRow(s, uid, "", printed));
                ShowScanResult(Lang.F("✓ Card {0} saved for {1}", uid, who) + "  ·  " +
                               Lang.T(copied ? "Register row copied: paste it in the sheet (Ctrl+V)."
                                             : "Could not copy the register row: the clipboard is in use."),
                               copied ? Theme.Success : Theme.Warning);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                ShowScanResult(Lang.T("Not saved:") + " " + ex.Message.Split('\n')[0], Theme.Danger);
                AppDialog.Show(this, Lang.T("Could not save the card:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed) SetBusy(false);
            }
            if (IsDisposed) return;

            if (saved)
            {
                LoadRecords();
                SelectStudentRowNear(rowIndex);   // the saved student left the list: the next one is ready for the next card
            }
            _txtScan.Focus();
        }

        /// <summary>The one student selected in the "Loaded students without a card" view; null otherwise.</summary>
        private Student SelectedStudentWithoutCard()
        {
            if (!MissingView) return null;
            List<Student> selected = _grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Tag as Student).Where(t => t != null).ToList();
            return selected.Count == 1 && !string.IsNullOrWhiteSpace(selected[0].StudentId) ? selected[0] : null;
        }

        /// <summary>Selects the saved card's row, first clearing the filters / opening its group when they hide it.</summary>
        private void RevealCard(RfidRecord record)
        {
            DataGridViewRow row = FindCardRow(record.StudentId);
            if (row == null)
            {
                _collapsed.Remove(DateKey(record.UploadedAt));
                _collapsed.Remove(GroupKey(RecordGen(record)));
                _holdShow = true;
                try
                {
                    _cboView.SelectedIndex = 0;
                    _txtSearch.Clear();
                    _cboGen.SelectedIndex = 0;
                    _rangeField.SelectedPreset = 0;
                }
                finally
                {
                    _holdShow = false;
                }
                ShowRecords();
                row = FindCardRow(record.StudentId);
            }
            if (row != null) SelectRow(row);
        }

        private DataGridViewRow FindCardRow(string studentId)
        {
            return _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r =>
            {
                var rec = r.Tag as RfidRecord;
                return rec != null && string.Equals(rec.StudentId, studentId, StringComparison.OrdinalIgnoreCase);
            });
        }

        /// <summary>Selects the first student row at or after <paramref name="index"/>, else the last one before it.</summary>
        private void SelectStudentRowNear(int index)
        {
            if (!MissingView || _grid.Rows.Count == 0) return;
            List<DataGridViewRow> students = _grid.Rows.Cast<DataGridViewRow>().Where(r => r.Tag is Student).ToList();
            DataGridViewRow row = students.FirstOrDefault(r => r.Index >= index) ?? students.LastOrDefault();
            if (row != null) SelectRow(row);
            else _grid.ClearSelection();
        }

        private void SelectRow(DataGridViewRow row)
        {
            _grid.ClearSelection();
            _grid.CurrentCell = row.Cells[0];
            row.Selected = true;
            int visible = Math.Max(1, _grid.DisplayedRowCount(false));
            if (row.Index < _grid.FirstDisplayedScrollingRowIndex || row.Index >= _grid.FirstDisplayedScrollingRowIndex + visible)
                _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - visible / 2);
        }

        private void ShowScanResult(string text, Color tone)
        {
            _lblScan.Text = text + "  (" + DateTime.Now.ToString("HH:mm:ss") + ")";
            _lblScan.ForeColor = tone;
            _lblScan.Visible = true;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            UseWaitCursor = busy;
            UpdateButtons();
        }

        private static string Describe(string id, string nameEn, string nameKh)
        {
            return id + " — " + (string.IsNullOrEmpty(nameEn) ? nameKh : nameEn);
        }

        private static bool TrySetClipboard(string text)
        {
            try { Clipboard.SetText(text); return true; }
            catch (ExternalException) { return false; }
        }

        /// <summary>
        /// Scan box or list got the focus: switches the keyboard to English (en-US first), so a USB reader types the card
        /// number as A–F / 0–9 and not as Khmer letters. Does nothing when no English layout is installed.
        /// </summary>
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
                if (_inputBeforeScan == null) _inputBeforeScan = current;
                InputLanguage.CurrentInputLanguage = english;
            }
            catch (Exception)
            {
                _inputBeforeScan = null;   // only a convenience: never let it break scanning
            }
        }

        /// <summary>Puts the keyboard language back once the focus has left both the scan box and the list.</summary>
        private void RestoreInputLanguage()
        {
            if (!IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || _txtScan.Focused || _grid.Focused) return;
                InputLanguage previous = _inputBeforeScan;
                _inputBeforeScan = null;
                if (previous == null) return;
                try { InputLanguage.CurrentInputLanguage = previous; }
                catch (Exception) { }
            }));
        }

        // ===================== Commands =====================

        private void ShowStudent(int rowIndex)
        {
            object tag = _grid.Rows[rowIndex].Tag;
            string id = tag is RfidRecord ? ((RfidRecord)tag).StudentId : tag is Student ? ((Student)tag).StudentId : null;
            if (id == null || _showStudent == null) return;
            if (_showStudent(id))
            {
                Close();
                return;
            }
            AppDialog.Show(this,
                id + " is not in the student list that is loaded now.\n\nImport the list that contains this student, then try again.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Card History…: the card changes of the selected student (a saved card or a student without one), else of everyone.</summary>
        private void ShowHistory()
        {
            object tag = _grid.SelectedRows.Count == 1 ? _grid.SelectedRows[0].Tag : null;
            string id = tag is RfidRecord ? ((RfidRecord)tag).StudentId : tag is Student ? ((Student)tag).StudentId : null;
            string name = tag is RfidRecord ? ((RfidRecord)tag).NameEn : tag is Student ? ((Student)tag).NameEn : null;
            using (var form = new RfidHistoryForm(_settings, id, name))
                form.ShowDialog(this);
        }

        private List<RfidRecord> SelectedRecords()
        {
            return _grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index)
                .Select(r => r.Tag as RfidRecord).Where(r => r != null).ToList();
        }

        private void CopyUids()
        {
            List<RfidRecord> selected = SelectedRecords();
            if (selected.Count == 0) return;
            // Checked here too: the administrator may take the permission away while the page is open.
            if (!PermissionPrompt.Allow(this, Permission.CopyRfid)) { UpdateButtons(); return; }   // MainForm.Roles.cs
            try
            {
                Clipboard.SetText(string.Join(Environment.NewLine, selected.Select(r => r.RfidUid)));
            }
            catch (ExternalException ex)
            {
                AppDialog.Show(this, "Could not copy to the clipboard:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// The register row (<see cref="MainForm.RfidCopyRow"/>) of every selected saved card, one line per card, on the clipboard.
        /// Uses the loaded student's details; a student not in the loaded list gets only what the RFID file has.
        /// </summary>
        private void CopyRegisterRows()
        {
            List<RfidRecord> selected = SelectedRecords();
            if (selected.Count == 0) return;

            int partial = 0;
            var lines = new List<string>();
            foreach (RfidRecord r in selected)
            {
                Student s;
                if (!_byId.TryGetValue((r.StudentId ?? "").Trim(), out s))
                {
                    partial++;
                    s = new Student { StudentId = r.StudentId, NameKh = r.NameKh, NameEn = r.NameEn, Generation = r.Generation };
                }
                // The printed date of the file; when it has none, the day the card was saved.
                lines.Add(MainForm.RfidCopyRow(s, r.RfidUid, r.Generation ?? "", r.PrintedAt ?? r.UploadedAt));
            }

            if (!TrySetClipboard(string.Join(Environment.NewLine, lines)))
            {
                ShowScanResult(Lang.T("Could not copy the register row: the clipboard is in use."), Theme.Danger);
                return;
            }
            ShowScanResult(Lang.F("Register row of {0} card(s) copied: paste it in the sheet (Ctrl+V).", lines.Count) +
                           (partial > 0 ? "  " + Lang.F("{0} not in the loaded student list: only ID, names and gen_no filled.", partial) : ""),
                           partial > 0 ? Theme.Warning : Theme.Success);
        }

        private async void DeleteSelected()
        {
            if (_busy) return;
            List<RfidRecord> selected = SelectedRecords();
            if (selected.Count == 0) return;

            string question = selected.Count == 1
                ? Lang.F("Delete the RFID card of {0} ({1})?", selected[0].StudentId, selected[0].RfidUid)
                : Lang.F("Delete the RFID cards of {0} students?", selected.Count);
            // Why (lost, damaged, the student left…): written to the card history with each card number; Lost blocks the cards.
            RfidReplacement reason = RfidReplaceDialog.AskDelete(this, question, selected.Count);
            if (reason == null) return;

            _busy = true;
            UseWaitCursor = true;
            UpdateButtons();
            try
            {
                int removed = await RfidCardWriter.DeleteAsync(_path, selected.Select(r => r.StudentId).ToList(), reason, CancellationToken.None);
                if (!IsDisposed)
                    ShowScanResult(Lang.F("{0} card(s) deleted and kept in the card history.", removed) +
                                   (reason.Reason == RfidReplacement.Lost ? "  " + Lang.T("They are blocked as lost.") : ""),
                                   Theme.Success);
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    AppDialog.Show(this, "Could not delete the cards:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _busy = false;
                if (!IsDisposed) UseWaitCursor = false;
            }
            if (!IsDisposed) LoadRecords();   // shows what is really in the file now (another PC may have saved meanwhile)
        }

        /// <summary>Saves exactly the rows and columns shown now (view and search applied).</summary>
        private void ExportCsv()
        {
            if (_shownItems.Count == 0) return;
            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = "CSV UTF-8 (*.csv)|*.csv",
                Title = "Export RFID cards",
                FileName = (MissingView ? "students-without-rfid-" : "rfid-cards-") + DateTime.Today.ToString("yyyy-MM-dd") + ".csv",
                OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(_path), StringComparison.OrdinalIgnoreCase))
            {
                AppDialog.Show(this, "That is the RFID file itself. Choose another file name for the export.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<DataGridViewColumn> columns = _grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).ToList();
            var header = columns.Select(c => c.HeaderText).ToList();
            // Grouped: data rows in group order (no headings), collapsed groups included. Otherwise as sorted on screen.
            List<IList<string>> rows = Grouped
                ? _shownItems.Select(item => (IList<string>)columns.Select(c => FormatCell(item.Values[c.Index], c)).ToList()).ToList()
                : _grid.Rows.Cast<DataGridViewRow>()
                    .Select(row => (IList<string>)columns.Select(c => Convert.ToString(row.Cells[c.Index].FormattedValue)).ToList())
                    .ToList();
            try
            {
                PrintHistory.WriteCsv(path, header, rows);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, "Could not save the file:\n\n" + ex.Message +
                    "\n\nIf the file is open in Excel, close it and try again.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            AppDialog.Show(this, "Exported " + rows.Count + " row(s) to:\n" + path, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenFile()
        {
            if (!File.Exists(_path))
            {
                AppDialog.Show(this, "No RFID card has been saved yet, so the file does not exist:\n" + _path,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start(_path);
                AppDialog.Show(this, "Close the file in Excel before tapping the next card — Excel locks it, " +
                    "so card numbers cannot be saved while it is open.\n\nClick Reload (F5) here after editing it.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "Could not open the file:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenFolder()
        {
            try
            {
                if (File.Exists(_path)) Process.Start("explorer.exe", "/select,\"" + _path + "\"");
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_path));
                    Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(_path) + "\"");
                }
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "Could not open the folder:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateButtons()
        {
            bool cards = !MissingView && _grid.SelectedRows.Cast<DataGridViewRow>().Any(r => r.Tag is RfidRecord);
            bool copyRfid = Session.Can(Permission.CopyRfid);
            _btnCopy.Visible = copyRfid;
            _btnCopy.Enabled = cards && copyRfid;   // Ctrl+C copies only while it is enabled
            _btnCopyRow.Enabled = cards;
            _btnDelete.Enabled = cards && !_busy;
            _btnExport.Enabled = _shownItems.Count > 0;
            _txtScan.ReadOnly = _busy;   // a second card tapped while saving must not be appended
            _dateGroup.Visible = !MissingView;   // the date is when a card was saved; students without a card have none
        }

        // ===================== Helpers =====================

        /// <summary>The chosen period and generation for the summary: "Today  ·  Generation 12".</summary>
        private string FilterText()
        {
            var parts = new List<string>();
            if (DateFiltered) parts.Add(_rangeField.DisplayText);
            if (GenFiltered) parts.Add(_cboGen.Text);
            return string.Join("  ·  ", parts);
        }

        private static Label Caption(string text, Padding? margin = null)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.TextSoft, Margin = margin ?? new Padding(0, 10, 0, 0) };
        }

        private static bool Has(string value, string q)
        {
            return value != null && value.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T(text));
        }
    }
}
