using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Student Tags" page: status labels (such as "Paid" or "Card given") added to students after their card is printed
    /// (see <see cref="StudentTags"/>).
    ///   Views: printed students (print history, newest first), those printed today (all selected when shown, ready to tag),
    ///   loaded students, or every tagged student.
    ///   Select students, then click a tag button to add it (click again when all have it to remove it), or press 1–9.
    ///   Type a new tag and Add Tag: it joins the list and is added to the selected students.
    ///   Right-click a tag button to filter by it, choose its colour, or remove it from the list; Tag Color also sets the colours.
    ///   F5 = reload, Ctrl+F = search, Del = clear the tags of the selected students, Esc = clear search / close.
    /// Double-click a row to select that student in the main list.
    /// </summary>
    public class StudentTagsForm : ModalForm
    {
        private const string DateTimeFormat = "yyyy-MM-dd HH:mm";
        private const int FirstTagChoice = 2;   // the tag filter: All tags, Without a tag, then one entry per tag
        // The entries of the Show list
        private const int ViewPrinted = 0, ViewToday = 1, ViewLoaded = 2, ViewTagged = 3;

        private readonly IList<Student> _students;
        private readonly Func<string, bool> _showStudent;
        private readonly AppSettings _settings;   // which RFID file the search finds card numbers in (null = the last one read)
        private readonly string _selectId;   // student selected when the page opens (from the main window's Student card)
        private List<string> _tagList = new List<string>();
        private Dictionary<string, StudentTagEntry> _tags = new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, Color> _colors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> _descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private List<PrintRecord> _history = new List<PrintRecord>();
        private bool _filling;

        private readonly TextBox _txtSearch, _txtNewTag;
        private readonly ComboBox _cboView, _cboTag;
        private readonly FlowLayoutPanel _tagBar;
        private readonly Label _tagCaption;
        private readonly List<PillButton> _chips = new List<PillButton>();
        private readonly Button _btnAddTag, _btnClear, _btnReplace, _btnExport;
        private readonly PillButton _btnColor;
        private readonly DataGridView _grid;
        private readonly DataGridViewColumn _colTags;
        private readonly Label _lblSummary, _lblEmpty;
        private readonly ToolTip _tip = new ToolTip();

        /// <summary>One student of the list.</summary>
        private sealed class TagRow
        {
            public string Id, NameKh, NameEn, Gen, Faculty;
            public DateTime? Printed;
            public StudentTagEntry Entry;   // null = no tag

            public bool Has(string tag) { return Entry != null && Entry.Has(tag); }
            public bool Tagged { get { return Entry != null && Entry.Tags.Count > 0; } }
        }

        /// <summary>A tag in the tag filter: an object, so the language never changes the tag's name.</summary>
        private sealed class TagChoice
        {
            public readonly string Tag;
            public TagChoice(string tag) { Tag = tag; }
            public override string ToString() { return Tag; }
        }

        /// <param name="students">The loaded student list (may be empty).</param>
        /// <param name="showStudent">Selects a student (by ID) in the main list; returns false when not loaded. May be null.</param>
        /// <param name="selectId">Student to select when the page opens, ready to tag; null = none.</param>
        /// <param name="settings">For "Offer tags after printing" (<see cref="AppSettings.NoTagsAfterPrint"/>; the caller saves
        /// the settings). Null = the option is not shown.</param>
        /// <param name="printedToday">Opens on the students printed today, all selected, ready to tag.</param>
        public StudentTagsForm(IList<Student> students, Func<string, bool> showStudent, string selectId = null,
            AppSettings settings = null, bool printedToday = false)
        {
            _students = students ?? new List<Student>();
            _showStudent = showStudent;
            _settings = settings;
            _selectId = string.IsNullOrWhiteSpace(selectId) ? null : selectId.Trim();

            Text = "Student Tags";
            Subtitle = "Status labels for students whose card is printed  ·  " + StudentTags.FilePath;
            Glyph = Theme.IcoTag;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1100, work.Width), Math.Min(680, work.Height));
            MinimumSize = new Size(Math.Min(760, work.Width), Math.Min(420, work.Height));
            Font = new Font(CardFonts.UI, 9f);
            KeyPreview = true;

            // ---- Filters ----
            _txtSearch = new TextBox { Width = 240, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3, 7, 12, 3) };
            _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search ID, name, tag, RFID… (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => ShowRows();

            _cboView = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 6, 3, 3) };
            _cboView.Items.AddRange(new object[] { "Printed students", "Printed today", "Loaded students", "Tagged students" });
            _cboView.SelectedIndex = printedToday && _selectId == null ? ViewToday : ViewPrinted;
            _cboView.SelectedIndexChanged += (s, e) =>
            {
                ShowRows();
                if (_cboView.SelectedIndex == ViewToday) SelectAllShown();
            };

            _cboTag = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 6, 3, 3) };
            _cboTag.Items.AddRange(new object[] { "All tags", "Without a tag" });
            _cboTag.SelectedIndex = 0;
            _cboTag.SelectedIndexChanged += (s, e) => { if (!_filling) ShowRows(); };

            var filters = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, 44),
                Padding = new Padding(13, 2, 13, 4), WrapContents = true, BackColor = Theme.SurfaceAlt
            };
            filters.Controls.Add(_txtSearch);
            filters.Controls.Add(Caption("Show"));
            filters.Controls.Add(_cboView);
            filters.Controls.Add(Caption("Tag", new Padding(14, 10, 0, 0)));
            filters.Controls.Add(_cboTag);

            // ---- Tag bar: one button per tag (added by FillChips), then a new tag ----
            _tagBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, 50),
                Padding = new Padding(16, 9, 16, 7), WrapContents = true, BackColor = Theme.Surface
            };
            _tagBar.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.GridLine))
                    e.Graphics.DrawLine(pen, 0, _tagBar.Height - 1, _tagBar.Width, _tagBar.Height - 1);
            };
            _tagCaption = Caption("Tag the selected students:", new Padding(0, 8, 8, 0));
            _txtNewTag = new TextBox
            {
                Width = 150, BorderStyle = BorderStyle.FixedSingle, MaxLength = StudentTags.MaxTagLength, Margin = new Padding(10, 7, 6, 0)
            };
            _txtNewTag.HandleCreated += (s, e) => Lang.SetCueBanner(_txtNewTag, "New tag…");
            _txtNewTag.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddNewTag(); }
            };
            _txtNewTag.TextChanged += (s, e) => UpdateButtons();
            _btnAddTag = ModalUi.ToolButton("Add Tag", (s, e) => AddNewTag());
            _btnAddTag.Margin = new Padding(0, 2, 6, 0);
            _btnClear = ModalUi.ToolButton("Clear Tags", (s, e) => ClearSelectedTags());
            _btnClear.Margin = new Padding(0, 2, 6, 0);
            _btnReplace = ModalUi.ToolButton("Replace Tag…", (s, e) => ReplaceTag(null));
            _btnReplace.Margin = new Padding(0, 2, 6, 0);
            _btnColor = ModalUi.ToolButton("Tag Color", null);
            _btnColor.Margin = new Padding(0, 2, 6, 0);
            _btnColor.DropDown = true;
            _btnColor.Click += (s, e) => ShowColorMenu();
            _tagBar.Controls.Add(_tagCaption);
            _tagBar.Controls.Add(_txtNewTag);
            _tagBar.Controls.Add(_btnAddTag);
            _tagBar.Controls.Add(_btnClear);
            _tagBar.Controls.Add(_btnReplace);
            _tagBar.Controls.Add(_btnColor);

            // ---- Commands ----
            var toolbar = ModalUi.Toolbar();
            toolbar.Controls.Add(ModalUi.ToolButton("Reload (F5)", (s, e) => LoadData()));
            _btnExport = ModalUi.ToolButton("Export CSV…", (s, e) => ExportCsv());
            toolbar.Controls.Add(_btnExport);
            toolbar.Controls.Add(ModalUi.ToolButton("Open in Excel", (s, e) => OpenFile()));
            PillButton btnTagList = ModalUi.ToolButton("Tag List…", (s, e) => ShowTagList());
            toolbar.Controls.Add(btnTagList);
            _tip.SetTip(btnTagList, "Every tag with its ID, description, color and order (student-tag-list.csv)");
            if (settings != null)
            {
                var offer = new CheckBox
                {
                    Text = "Offer tags after printing", AutoSize = true, Checked = !settings.NoTagsAfterPrint,
                    Margin = new Padding(12, 7, 0, 0), BackColor = Theme.Surface
                };
                offer.CheckedChanged += (s, e) => settings.NoTagsAfterPrint = !offer.Checked;
                toolbar.Controls.Add(offer);
                _tip.SetTip(offer, "Right after printing, offer to tag the students whose cards were printed (once per student and session)");
            }

            // ---- List ----
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true,
                BackgroundColor = Theme.Surface, BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Theme.GridLine,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            _grid.RowTemplate.Height = 32;
            _grid.DefaultCellStyle.BackColor = Theme.Surface;
            _grid.DefaultCellStyle.ForeColor = Theme.TextMain;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.TextMain;
            // Cell text starts where the header names do, so every column reads as one straight line.
            _grid.DefaultCellStyle.Padding = new Padding(GridHeader.Pad - 2, 0, 6, 0);
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.SurfaceAlt;
            _grid.SelectionChanged += (s, e) => UpdateButtons();
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ShowStudent(e.RowIndex); };
            // Fixed columns keep their width; the names, faculty and tags share the rest, so the table fits the window
            // (until it gets narrower than their minimum widths).
            AddColumn("Student ID", 104).DefaultCellStyle.Font = Theme.UiFont(9f, true);
            AddColumn("Name (KH)", 130, fill: 18);
            AddColumn("Name (EN)", 120, fill: 17);
            AddColumn("Gen.", 60, centre: true);
            AddColumn("Faculty", 110, fill: 16);
            AddColumn("Printed", 124, typeof(DateTime));
            _colTags = AddColumn("Tags", 180, fill: 26);
            _colTags.DefaultCellStyle.ForeColor = Theme.Accent;
            _grid.CellPainting += PaintTagsCell;
            AddColumn("Tagged", 124, typeof(DateTime));
            AddColumn("By", 90);
            GridHeader.Attach(_grid);

            _lblEmpty = new Label
            {
                TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.TextSoft,
                BackColor = Theme.Surface, Visible = false, UseMnemonic = false
            };
            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            gridHost.Controls.Add(_grid);
            gridHost.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();
            // Nothing to show: the line sits under the column headers, which stay in view.
            gridHost.Resize += (s, e) => _lblEmpty.Bounds = new Rectangle(0, GridHeader.Height, gridHost.ClientSize.Width,
                Math.Max(0, gridHost.ClientSize.Height - GridHeader.Height));

            _lblSummary = new Label { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblSummary);

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(gridHost);
            Controls.Add(_tagBar);
            Controls.Add(toolbar);
            Controls.Add(filters);
            Controls.Add(_lblSummary);

            _tip.SetTip(_cboView, "Printed students = every student in the print history, newest first.\n" +
                                  "Printed today = the students whose card was printed today, all selected: click a tag, or type a new one.\n" +
                                  "Loaded students = the student list of the main window.\n" +
                                  "Tagged students = every student with at least one tag.");
            _tip.SetTip(_cboTag, "Show only the students with this tag, or without any tag");
            _tip.SetTip(_txtNewTag, "Type a new tag, then Add Tag (Enter): it joins the tag buttons and is added to the selected students");
            _tip.SetTip(_btnAddTag, "Add this tag to the list of tags and to the selected students (Enter)");
            _tip.SetTip(_btnClear, "Remove every tag from the selected students (Del)");
            _tip.SetTip(_btnReplace, "Change one tag into another (e.g. “Paid” → “Card given”) on the selected students or on every student");
            _tip.SetTip(_btnColor, "Choose the color of each tag (or right-click a tag)");
            _tip.SetTip(_btnExport, "Save the rows shown now as a CSV file for Excel");
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadData();
            if (_selectId != null) SelectStudentRow(_selectId);
            else if (_cboView.SelectedIndex == ViewToday) SelectAllShown();
            _grid.Focus();
        }

        /// <summary>Printed today: every student shown is selected, so a tag click (or Add Tag) tags them all.</summary>
        private void SelectAllShown()
        {
            if (_grid.Rows.Count == 0) return;
            _grid.CurrentCell = _grid.Rows[0].Cells[0];
            _grid.SelectAll();
            UpdateButtons();
        }

        /// <summary>Selects the student's row; shows the loaded students first when the student was never printed.</summary>
        private void SelectStudentRow(string id)
        {
            Func<DataGridViewRow> find = () => _grid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(r => string.Equals(((TagRow)r.Tag).Id, id, StringComparison.OrdinalIgnoreCase));
            DataGridViewRow row = find();
            if (row == null && _cboView.SelectedIndex != ViewLoaded)
            {
                _cboView.SelectedIndex = ViewLoaded;   // shows the rows again
                row = find();
            }
            if (row == null) return;
            _grid.ClearSelection();
            _grid.CurrentCell = row.Cells[0];
            row.Selected = true;
            int visible = Math.Max(1, _grid.DisplayedRowCount(false));
            if (row.Index < _grid.FirstDisplayedScrollingRowIndex || row.Index >= _grid.FirstDisplayedScrollingRowIndex + visible)
                _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - visible / 2);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (_txtNewTag.Focused && _txtNewTag.TextLength > 0) _txtNewTag.Clear();
                else if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                else Close();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5) { LoadData(); e.Handled = true; }
            else if (e.KeyData == (Keys.Control | Keys.F)) { _txtSearch.Focus(); _txtSearch.SelectAll(); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete && _grid.Focused && _btnClear.Enabled)
            {
                ClearSelectedTags();
                e.Handled = true;
            }
            else if (_grid.Focused && e.Modifiers == Keys.None && TagNumber(e.KeyCode) > 0)
            {
                // 1–9 = the tag buttons, from the left.
                int n = TagNumber(e.KeyCode);
                if (n <= _chips.Count && _chips[n - 1].Enabled) ToggleTag((string)_chips[n - 1].Tag);
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        private static int TagNumber(Keys key)
        {
            if (key >= Keys.D1 && key <= Keys.D9) return key - Keys.D0;
            if (key >= Keys.NumPad1 && key <= Keys.NumPad9) return key - Keys.NumPad0;
            return 0;
        }

        // ===================== Data =====================

        private void LoadData()
        {
            try
            {
                _history = PrintHistory.Load();
            }
            catch (Exception ex)
            {
                _history = new List<PrintRecord>();
                AppDialog.Show(this, Lang.T("Could not read the print history:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            try
            {
                _tags = StudentTags.Load();
            }
            catch (Exception ex)
            {
                _tags = new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
                AppDialog.Show(this, Lang.T("Could not read the student tags:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            try
            {
                UseDefinitions(StudentTags.LoadDefinitions());
            }
            catch (Exception ex)
            {
                _tagList = new List<string>();
                _colors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);   // unreadable: default colours
                _descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                AppDialog.Show(this, Lang.T("Could not read the tag list:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            FillTags();
            ShowRows();
        }

        /// <summary>The tag buttons, colours and descriptions of the tag list (student-tag-list.csv).</summary>
        private void UseDefinitions(List<TagDefinition> definitions)
        {
            _tagList = StudentTags.ActiveNames(definitions);
            _colors = StudentTags.ColorsOf(definitions);
            _descriptions = StudentTags.DescriptionsOf(definitions);
        }

        /// <summary>Every tag: those of the list in their order, then tags only found on students (typed in Excel).</summary>
        private List<string> AllTags()
        {
            var all = new List<string>(_tagList);
            foreach (string tag in _tags.Values.SelectMany(e => e.Tags).OrderBy(t => t, StringComparer.OrdinalIgnoreCase))
                if (!all.Contains(tag, StringComparer.OrdinalIgnoreCase)) all.Add(tag);
            return all;
        }

        /// <summary>The tag buttons and the tag filter. The chosen filter stays chosen when its tag is still there.</summary>
        private void FillTags()
        {
            List<string> all = AllTags();

            // ---- Buttons ----
            _tagBar.SuspendLayout();
            foreach (PillButton chip in _chips) { _tagBar.Controls.Remove(chip); chip.Dispose(); }
            _chips.Clear();
            int at = _tagBar.Controls.GetChildIndex(_txtNewTag);
            for (int i = 0; i < all.Count; i++)
            {
                string tag = all[i];
                PillButton chip = Lang.Keep(new PillButton(PillKind.Secondary)
                {
                    AutoSize = true, Padding = new Padding(10, 0, 10, 0), Margin = new Padding(0, 2, 6, 2),
                    MinimumSize = new Size(0, 32), Tag = tag, Tint = TagColors.Chosen(_colors, tag)
                });
                using (Lang.Suspend()) chip.Text = tag;   // a tag is data: shown as typed, in any language
                chip.Click += (s, e) => ToggleTag(tag);
                chip.ContextMenuStrip = ChipMenu(tag);
                bool listed = _tagList.Contains(tag, StringComparer.OrdinalIgnoreCase);
                string description;
                _tip.SetToolTip(chip, (_descriptions.TryGetValue(tag, out description) ? description + "\n\n" : "") + Lang.F("Add “{0}” to the selected students; click again to remove it", tag) +
                                      (i < 9 ? "  (" + (i + 1) + ")" : "") +
                                      (listed ? "" : "\n" + Lang.T("Only found on students: right-click to add it to the list.")) +
                                      "\n" + Lang.T("Right-click to choose its color."));
                _tagBar.Controls.Add(chip);
                _tagBar.Controls.SetChildIndex(chip, at + i);
                _chips.Add(chip);
            }
            _tagBar.ResumeLayout();

            // ---- Filter ----
            var current = _cboTag.SelectedItem as TagChoice;
            int selected = _cboTag.SelectedIndex < FirstTagChoice ? Math.Max(0, _cboTag.SelectedIndex) : 0;
            _filling = true;
            _cboTag.BeginUpdate();
            while (_cboTag.Items.Count > FirstTagChoice) _cboTag.Items.RemoveAt(FirstTagChoice);
            foreach (string tag in all)
            {
                int i = _cboTag.Items.Add(new TagChoice(tag));
                if (current != null && string.Equals(current.Tag, tag, StringComparison.OrdinalIgnoreCase)) selected = i;
            }
            _cboTag.SelectedIndex = selected;
            _cboTag.EndUpdate();
            _filling = false;
        }

        private ContextMenuStrip ChipMenu(string tag)
        {
            var menu = new ContextMenuStrip { Renderer = ThemedMenu.BarRenderer() };
            menu.Items.Add(Lang.F("Show only students with “{0}”", tag), null, (s, e) => FilterBy(tag));
            if (_tagList.Contains(tag, StringComparer.OrdinalIgnoreCase))
                menu.Items.Add(Lang.F("Remove “{0}” from the tag list…", tag), null, (s, e) => RemoveFromList(tag));
            else
                menu.Items.Add(Lang.F("Add “{0}” to the tag list", tag), null, (s, e) => AddToList(tag));
            menu.Items.Add(Lang.T("Edit description…"), null, (s, e) => EditDescription(tag));
            menu.Items.Add(Lang.F("Replace “{0}” with another tag…", tag), null, (s, e) => ReplaceTag(tag));
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem color = ColorMenu(tag);
            color.Text = Lang.T("Color");
            menu.Items.Add(color);
            return menu;
        }

        // ===================== Tag colours =====================

        private ToolStripMenuItem ColorMenu(string tag)
        {
            return TagColors.Menu(this, _colors, tag, c => SetColor(tag, c));
        }

        /// <summary>Tag Color: one entry per tag, each opening its colours.</summary>
        private void ShowColorMenu()
        {
            var menu = new ContextMenuStrip { Renderer = ThemedMenu.BarRenderer() };
            foreach (string tag in AllTags())
            {
                ToolStripMenuItem item = ColorMenu(tag);
                using (Lang.Suspend()) item.Text = tag;   // a tag is data: shown as typed
                menu.Items.Add(item);
            }
            if (menu.Items.Count == 0)
                menu.Items.Add(new ToolStripMenuItem(Lang.T("No tag yet: type one, then Add Tag.")) { Enabled = false });
            menu.Closed += (s, e) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(_btnColor, new Point(0, _btnColor.Height));
        }

        /// <summary>Saves the tag's colour (null = the default colour) for every PC, then shows it.</summary>
        private void SetColor(string tag, Color? color)
        {
            try
            {
                _colors = StudentTags.SaveColor(tag, color);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not save the tag color:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            foreach (PillButton chip in _chips) chip.Tint = TagColors.Chosen(_colors, (string)chip.Tag);
            _grid.Invalidate();
        }

        /// <summary>The Tags column: one pill per tag, in its colour; the tags that do not fit become "+2".</summary>
        private void PaintTagsCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != _colTags.Index) return;
            var row = _grid.Rows[e.RowIndex].Tag as TagRow;
            if (row == null || !row.Tagged) return;

            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            e.PaintBackground(e.ClipBounds, selected);
            Color back = selected ? e.CellStyle.SelectionBackColor : e.CellStyle.BackColor;
            Graphics g = e.Graphics;
            Rectangle cell = e.CellBounds;
            GraphicsState state = g.Save();
            g.SetClip(cell, CombineMode.Intersect);
            Theme.HighQuality(g);

            const int height = 20, gap = 4;
            Font font = e.CellStyle.Font ?? _grid.Font;
            Func<string, int> width = t => TextRenderer.MeasureText(g, t, font, Size.Empty, TextFormatFlags.NoPadding).Width + 14;
            int x = cell.X + e.CellStyle.Padding.Left, y = cell.Y + (cell.Height - height) / 2, right = cell.Right - 4;
            List<string> tags = row.Entry.Tags;
            for (int i = 0; i < tags.Count; i++)
            {
                int left = tags.Count - i - 1;
                if (x + width(tags[i]) + (left > 0 ? gap + width("+" + left) : 0) > right)
                {
                    string more = "+" + (tags.Count - i);
                    if (x + width(more) <= right) DrawPill(g, font, more, Theme.TextSoft, back, x, y, width(more), height);
                    break;
                }
                int w = width(tags[i]);
                DrawPill(g, font, tags[i], TagColors.Of(_colors, tags[i]), back, x, y, w, height);
                x += w + gap;
            }
            g.Restore(state);
            e.Handled = true;
        }

        private static void DrawPill(Graphics g, Font font, string text, Color color, Color back, int x, int y, int w, int h)
        {
            var r = new RectangleF(x + 0.5f, y + 0.5f, w - 1, h - 1);
            using (GraphicsPath p = Theme.RoundRect(r, h / 2f))
            using (var fill = new SolidBrush(AccentPalette.Mix(back, color, 0.13)))
            using (var pen = new Pen(AccentPalette.Mix(back, color, 0.5)))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, text, font, new Rectangle(x, y, w, h), TagColors.Ink(color),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        /// <summary>The students of the chosen view, before the search and the tag filter.</summary>
        private List<TagRow> ViewRows()
        {
            var loaded = new Dictionary<string, Student>(StringComparer.OrdinalIgnoreCase);
            foreach (Student s in _students)
                if (s != null && !string.IsNullOrWhiteSpace(s.StudentId) && !loaded.ContainsKey(s.StudentId.Trim()))
                    loaded.Add(s.StudentId.Trim(), s);

            // Last print of each student; its details when the student is not loaded.
            var printed = new Dictionary<string, PrintRecord>(StringComparer.OrdinalIgnoreCase);
            foreach (PrintRecord r in _history)
            {
                string id = (r.StudentId ?? "").Trim();
                PrintRecord last;
                if (id.Length > 0 && (!printed.TryGetValue(id, out last) || r.PrintedAt >= last.PrintedAt)) printed[id] = r;
            }

            Func<string, TagRow> make = id =>
            {
                Student s;
                PrintRecord p;
                StudentTagEntry e;
                loaded.TryGetValue(id, out s);
                printed.TryGetValue(id, out p);
                _tags.TryGetValue(id, out e);
                return new TagRow
                {
                    Id = s != null ? s.StudentId.Trim() : p != null ? p.StudentId.Trim() : id,
                    NameKh = s != null ? s.NameKh : p != null ? p.NameKh : e != null ? e.NameKh : "",
                    NameEn = s != null ? s.NameEn : p != null ? p.NameEn : e != null ? e.NameEn : "",
                    Gen = s != null ? s.Generation : p != null ? p.Generation : "",
                    Faculty = s != null ? s.Faculty : p != null ? p.Faculty : "",
                    Printed = p != null ? p.PrintedAt : (DateTime?)null,
                    Entry = e
                };
            };

            switch (_cboView.SelectedIndex)
            {
                case ViewToday:
                    // the last print of a student printed today is today (or a later reprint, also today)
                    return printed.Values.Where(p => p.PrintedAt.Date == DateTime.Today)
                        .OrderByDescending(p => p.PrintedAt).Select(p => make(p.StudentId.Trim())).ToList();
                case ViewLoaded:
                    return loaded.Keys.Select(make).ToList();
                case ViewTagged:
                    return _tags.Values.Where(e => e.Tags.Count > 0)
                        .OrderByDescending(e => e.UpdatedAt ?? DateTime.MinValue).Select(e => make(e.StudentId)).ToList();
                default:
                    return printed.Values.OrderByDescending(p => p.PrintedAt).Select(p => make(p.StudentId.Trim())).ToList();
            }
        }

        private void ShowRows()
        {
            List<TagRow> view = ViewRows();
            string q = _txtSearch.Text.Trim();
            IReadOnlyDictionary<string, string> cards = q.Length == 0 ? null : RfidSearch.Cards(_settings);
            string card = RfidSearch.QueryKey(q);
            int tagIndex = _cboTag.SelectedIndex;
            var choice = _cboTag.SelectedItem as TagChoice;
            List<TagRow> shown = view.Where(r =>
                    (tagIndex <= 0 || (tagIndex == 1 ? !r.Tagged : choice != null && r.Has(choice.Tag))) &&
                    (q.Length == 0 || Has(r.Id, q) || Has(r.NameKh, q) || Has(r.NameEn, q) || Has(r.Gen, q) || Has(r.Faculty, q) ||
                     (r.Entry != null && r.Entry.Tags.Any(t => Has(t, q))) || RfidSearch.Matches(cards, r.Id, card)))
                .ToList();

            // Keep the selection and the scroll position across a refresh (e.g. after tagging).
            var selectedIds = new HashSet<string>(SelectedRows().Select(r => r.Id), StringComparer.OrdinalIgnoreCase);
            string currentId = _grid.CurrentRow != null && _grid.CurrentRow.Tag is TagRow ? ((TagRow)_grid.CurrentRow.Tag).Id : null;
            int top = _grid.FirstDisplayedScrollingRowIndex;

            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (TagRow r in shown)
            {
                int i = _grid.Rows.Add(r.Id, r.NameKh, r.NameEn, r.Gen, r.Faculty, r.Printed,
                    r.Entry == null ? "" : string.Join("  ·  ", r.Entry.Tags),
                    r.Entry == null ? null : r.Entry.UpdatedAt, r.Entry == null ? "" : r.Entry.UpdatedBy);
                _grid.Rows[i].Tag = r;
            }
            // The rows are added in the view's order: sort them again by the column the user clicked.
            if (_grid.SortedColumn != null)
                _grid.Sort(_grid.SortedColumn, _grid.SortOrder == SortOrder.Descending
                    ? System.ComponentModel.ListSortDirection.Descending : System.ComponentModel.ListSortDirection.Ascending);
            _grid.ResumeLayout();

            if (_grid.Rows.Count > 0)
            {
                if (top >= 0) _grid.FirstDisplayedScrollingRowIndex = Math.Min(top, _grid.Rows.Count - 1);
                DataGridViewRow current = currentId == null ? null : _grid.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(row => string.Equals(((TagRow)row.Tag).Id, currentId, StringComparison.OrdinalIgnoreCase));
                if (current != null) _grid.CurrentCell = current.Cells[0];
                _grid.ClearSelection();
                foreach (DataGridViewRow row in _grid.Rows)
                    if (selectedIds.Contains(((TagRow)row.Tag).Id)) row.Selected = true;
            }

            // ---- Summary: how many students of the view have each tag ----
            var counts = AllTags().Select(t => Lang.F("{0}: {1}", t, view.Count(r => r.Has(t)))).ToList();
            counts.Add(Lang.F("without a tag: {0}", view.Count(r => !r.Tagged)));
            _lblSummary.Text = Lang.F("{0} student(s){1}  ·  {2}\nSelect students, then click a tag (or press 1–9). Double-click a row to select the student in the main list.",
                view.Count, shown.Count == view.Count ? "" : Lang.F(", {0} shown", shown.Count), string.Join("  ·  ", counts));

            _lblEmpty.Text = view.Count == 0
                ? (_cboView.SelectedIndex == ViewLoaded ? Lang.T("No student list is loaded.")
                    : _cboView.SelectedIndex == ViewTagged ? Lang.T("No student has a tag yet.")
                    : _cboView.SelectedIndex == ViewToday ? Lang.T("No card has been printed today.")
                    : Lang.T("No card has been printed yet."))
                : Lang.T("No students match the search or the tag filter.");
            _lblEmpty.Visible = shown.Count == 0;
            UpdateButtons();
        }

        // ===================== Tagging =====================

        private List<TagRow> SelectedRows()
        {
            return _grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(r => r.Index)
                .Select(r => r.Tag as TagRow).Where(r => r != null).ToList();
        }

        /// <summary>Adds the tag to every selected student; when all of them have it already, removes it.</summary>
        private void ToggleTag(string tag)
        {
            List<TagRow> rows = SelectedRows();
            if (rows.Count == 0)
            {
                AppDialog.Show(this, Lang.T("Select the students to tag first (Ctrl+A = all the students shown)."), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            bool all = rows.All(r => r.Has(tag));
            Change(rows, all ? null : new[] { tag }, all ? new[] { tag } : new string[0]);
        }

        private void ClearSelectedTags()
        {
            List<TagRow> rows = SelectedRows().Where(r => r.Tagged).ToList();
            if (rows.Count == 0) return;
            if (AppDialog.Show(this, Lang.F("Remove every tag from {0} student(s)?", rows.Count), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            Change(rows, null, null);
        }

        /// <summary>The typed tag joins the list (when new) and is added to the selected students.</summary>
        private void AddNewTag()
        {
            string tag = StudentTags.Clean(_txtNewTag.Text);
            if (tag == null) { _txtNewTag.Focus(); return; }
            string known = AllTags().FirstOrDefault(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
            if (known != null) tag = known;   // same tag, its first spelling
            if (!_tagList.Contains(tag, StringComparer.OrdinalIgnoreCase) && !AddToList(tag)) return;
            _txtNewTag.Clear();

            List<TagRow> rows = SelectedRows();
            if (rows.Count > 0) Change(rows, new[] { tag }, new string[0]);
            _grid.Focus();
        }

        /// <summary>Adds the tag to the saved tag list. False when it could not be saved.</summary>
        private bool AddToList(string tag)
        {
            try
            {
                UseDefinitions(StudentTags.SaveTagList(_tagList.Concat(new[] { tag })));
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not save the tag list:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            FillTags();
            ShowRows();
            return true;
        }

        private void RemoveFromList(string tag)
        {
            int used = _tags.Values.Count(e => e.Has(tag));
            bool fromStudents = false;
            if (used == 0)
            {
                if (AppDialog.Show(this, Lang.F("Remove the tag “{0}” from the list?", tag), Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
            }
            else
            {
                DialogResult answer = AppDialog.Show(this,
                    Lang.F("{0} student(s) have the tag “{1}”.\n\nRemove it from them too?\n\nYes = from the list and from the students.\nNo = from the list only (the students keep it).", used, tag),
                    Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);
                if (answer == DialogResult.Cancel) return;
                fromStudents = answer == DialogResult.Yes;
            }

            UseWaitCursor = true;
            try
            {
                StudentTags.SaveTagList(_tagList.Where(t => !string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)));
                if (fromStudents) StudentTags.RemoveEverywhere(tag);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not change the tags:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                UseWaitCursor = false;
            }
            LoadData();
        }

        private void EditDescription(string tag)
        {
            string current;
            _descriptions.TryGetValue(tag, out current);
            string text = TagDescriptionPrompt.Ask(this, tag, current);
            if (text == null) return;
            try
            {
                UseDefinitions(StudentTags.SaveDescription(tag, text));
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not save the tag list:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            FillTags();   // the tooltips
        }

        /// <summary>Tag List: the whole tag list, to change; shows its changes here when it closes.</summary>
        private void ShowTagList()
        {
            using (var form = new TagListForm()) form.ShowDialog(this);
            LoadData();
        }

        /// <summary>
        /// Replace Tag: the students that have tag A get tag B in its place (the selected ones, or every student). B may be
        /// a new tag: it joins the list. A can leave the tag list too (a rename), passing on its colour and description.
        /// </summary>
        /// <param name="from">Tag to replace; null = chosen in the window.</param>
        private void ReplaceTag(string from)
        {
            try { _tags = StudentTags.Load(); } catch { /* keep the tags read before */ }
            List<string> used = AllTags().Where(t => _tags.Values.Any(e => e.Has(t))).ToList();
            if (used.Count == 0)
            {
                AppDialog.Show(this, Lang.T("No student has a tag yet."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            List<TagRow> rows = SelectedRows();
            if (from == null)
            {
                // The tag filtered by, else the first tag of the selected students, else the first tag in use.
                var choice = _cboTag.SelectedItem as TagChoice;
                from = choice != null && used.Contains(choice.Tag, StringComparer.OrdinalIgnoreCase) ? choice.Tag
                    : used.FirstOrDefault(t => rows.Any(r => r.Has(t))) ?? used[0];
            }

            var selectedIds = new HashSet<string>(rows.Select(r => r.Id), StringComparer.OrdinalIgnoreCase);
            Func<string, int> countSelected = t => _tags.Values.Count(e => selectedIds.Contains(e.StudentId) && e.Has(t));
            Func<string, int> countAll = t => _tags.Values.Count(e => e.Has(t));
            ReplaceTagPrompt.Choice answer = ReplaceTagPrompt.Ask(this, used, AllTags(), from, countSelected, countAll,
                t => _tagList.Contains(t, StringComparer.OrdinalIgnoreCase));
            if (answer == null) return;

            string oldTag = answer.From, newTag = answer.To;
            string known = AllTags().FirstOrDefault(t => string.Equals(t, newTag, StringComparison.OrdinalIgnoreCase));
            bool brandNew = known == null;
            if (known != null && !string.Equals(oldTag, known, StringComparison.OrdinalIgnoreCase)) newTag = known;   // its first spelling
            int count = answer.OnlySelected ? countSelected(oldTag) : countAll(oldTag);
            if (AppDialog.Show(this, Lang.F("Replace “{0}” with “{1}” on {2} student(s)?", oldTag, newTag, count), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) != DialogResult.Yes)
                return;

            UseWaitCursor = true;
            try
            {
                int replaced;
                _tags = StudentTags.Replace(oldTag, newTag, answer.OnlySelected ? selectedIds : null, out replaced);

                // ---- The tag list: the new tag joins it (in the old one's place when that one leaves) ----
                var list = new List<string>(_tagList);
                int at = list.FindIndex(t => string.Equals(t, oldTag, StringComparison.OrdinalIgnoreCase));
                bool listed = list.Contains(newTag, StringComparer.OrdinalIgnoreCase);
                if (answer.RemoveOld && at >= 0)
                {
                    if (listed) list.RemoveAt(at);
                    else list[at] = newTag;
                }
                else if (!listed) list.Add(newTag);
                if (!list.SequenceEqual(_tagList, StringComparer.Ordinal))
                {
                    UseDefinitions(StudentTags.SaveTagList(list));
                    // A rename to a brand-new tag: it looks and reads as the old one did.
                    if (answer.RemoveOld && brandNew)
                    {
                        Color color;
                        string description;
                        if (_colors.TryGetValue(oldTag, out color)) _colors = StudentTags.SaveColor(newTag, color);
                        if (_descriptions.TryGetValue(oldTag, out description) && description.Length > 0)
                            StudentTags.SaveDescription(newTag, description);
                    }
                }
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not change the tags:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                UseWaitCursor = false;
            }
            LoadData();
        }

        private void FilterBy(string tag)
        {
            for (int i = FirstTagChoice; i < _cboTag.Items.Count; i++)
                if (string.Equals(((TagChoice)_cboTag.Items[i]).Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    _cboTag.SelectedIndex = i;
                    return;
                }
        }

        /// <summary>Saves the change for these students (remove null = every tag), then shows the tags as they are now.</summary>
        private void Change(List<TagRow> rows, IEnumerable<string> add, IEnumerable<string> remove)
        {
            UseWaitCursor = true;
            try
            {
                _tags = StudentTags.Apply(rows.Select(r => new StudentTagTarget { StudentId = r.Id, NameKh = r.NameKh, NameEn = r.NameEn }),
                    add, remove);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not change the tags:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                UseWaitCursor = false;
            }
            FillTags();   // a tag typed in Excel may have appeared or gone
            ShowRows();
        }

        private void UpdateButtons()
        {
            List<TagRow> rows = SelectedRows();
            foreach (PillButton chip in _chips)
            {
                string tag = (string)chip.Tag;
                chip.Checked = rows.Count > 0 && rows.All(r => r.Has(tag));
            }
            _btnClear.Enabled = rows.Any(r => r.Tagged);
            _btnReplace.Enabled = _tags.Values.Any(e => e.Tags.Count > 0);
            _btnAddTag.Enabled = StudentTags.Clean(_txtNewTag.Text) != null;
            _btnExport.Enabled = _grid.Rows.Count > 0;
            _tagCaption.Text = rows.Count == 0 ? Lang.T("Select students, then click a tag:")
                : Lang.F("Tag the {0} selected student(s):", rows.Count);
        }

        // ===================== Commands =====================

        private void ShowStudent(int rowIndex)
        {
            var row = _grid.Rows[rowIndex].Tag as TagRow;
            if (row == null || _showStudent == null) return;
            if (_showStudent(row.Id))
            {
                Close();
                return;
            }
            AppDialog.Show(this, Lang.F("{0} is not in the student list that is loaded now.", row.Id) + "\n\n" +
                Lang.T("Import the list that contains this student, then try again."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Saves the rows shown now, as sorted on screen.</summary>
        private void ExportCsv()
        {
            if (_grid.Rows.Count == 0) return;
            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = "CSV UTF-8 (*.csv)|*.csv",
                Title = Lang.T("Export student tags"),
                FileName = "student-tags-" + DateTime.Today.ToString("yyyy-MM-dd") + ".csv",
                OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(StudentTags.FilePath), StringComparison.OrdinalIgnoreCase))
            {
                AppDialog.Show(this, Lang.T("That is the student tags file itself. Choose another file name for the export."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            List<DataGridViewColumn> columns = _grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).ToList();
            List<IList<string>> rows = _grid.Rows.Cast<DataGridViewRow>()
                .Select(row => (IList<string>)columns.Select(c => Convert.ToString(row.Cells[c.Index].FormattedValue)).ToList())
                .ToList();
            try
            {
                PrintHistory.WriteCsv(path, columns.Select(c => c.HeaderText).ToList(), rows);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not save the file:") + "\n\n" + ex.Message + "\n\n" +
                    Lang.T("If the file is open in Excel, close it and try again."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            AppDialog.Show(this, Lang.F("Exported {0} row(s) to:", rows.Count) + "\n" + path, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenFile()
        {
            if (!File.Exists(StudentTags.FilePath))
            {
                AppDialog.Show(this, Lang.T("No student has a tag yet, so the file does not exist:") + "\n" + StudentTags.FilePath,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start(StudentTags.FilePath);
                AppDialog.Show(this, Lang.T("Close the file in Excel before tagging more students here — Excel locks it.") + "\n\n" +
                    Lang.T("Click Reload (F5) here after editing it."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not open the file:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===================== Helpers =====================

        /// <param name="fill">0 = fixed width; else the column's share of the room left (<paramref name="width"/> = its minimum).</param>
        /// <param name="centre">Header name and cells centred.</param>
        private DataGridViewColumn AddColumn(string title, int width, Type type = null, int fill = 0, bool centre = false)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = title, Width = width, ValueType = type ?? typeof(string), SortMode = DataGridViewColumnSortMode.Automatic
            };
            if (fill > 0)
            {
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                col.FillWeight = fill;
                col.MinimumWidth = width;
            }
            if (centre)
            {
                col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            if (type == typeof(DateTime)) col.DefaultCellStyle.Format = DateTimeFormat;
            _grid.Columns.Add(col);
            return col;
        }

        private static Label Caption(string text, Padding? margin = null)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.TextSoft, Margin = margin ?? new Padding(0, 10, 0, 0) };
        }

        private static bool Has(string value, string q)
        {
            return value != null && value.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// "Tag the printed cards": offered by the main window right after printing. One toggle per tag (1–9 from the keyboard),
    /// already on for the tags every printed student has; a new tag can be typed. Save Tags (Enter) = OK, Skip (Esc) = Cancel.
    /// The caller saves <see cref="Add"/>, <see cref="Remove"/> and <see cref="NewTags"/>.
    /// </summary>
    internal sealed class PrintedTagsPrompt : ModalForm
    {
        private const int BodyWidth = 480;

        private readonly FlowLayoutPanel _chips;
        private readonly TextBox _txtNew;
        private readonly CheckBox _chkAsk;
        private readonly List<PillButton> _buttons = new List<PillButton>();
        private readonly HashSet<string> _initial = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // all printed students have them
        private readonly List<string> _typed = new List<string>();

        /// <summary>Tags to add to every printed student.</summary>
        public List<string> Add { get; private set; }
        /// <summary>Tags every printed student had and that were turned off.</summary>
        public List<string> Remove { get; private set; }
        /// <summary>Tags typed here: to add to the tag list.</summary>
        public List<string> NewTags { get; private set; }
        /// <summary>False when "Ask after every print" was turned off.</summary>
        public bool KeepAsking { get { return _chkAsk.Checked; } }

        private readonly Dictionary<string, Color> _colors;
        private readonly Dictionary<string, string> _descriptions;
        private readonly ToolTip _tip = new ToolTip();

        /// <param name="colors">The tag colours (<see cref="StudentTags.ColorsOf"/>); null = the default colour.</param>
        /// <param name="descriptions">The tag descriptions (<see cref="StudentTags.DescriptionsOf"/>), shown as tooltips; may be null.</param>
        public PrintedTagsPrompt(IList<Student> printed, Dictionary<string, StudentTagEntry> tags, List<string> tagList,
            Dictionary<string, Color> colors = null, Dictionary<string, string> descriptions = null)
        {
            _colors = colors;
            _descriptions = descriptions;
            Add = new List<string>();
            Remove = new List<string>();
            NewTags = new List<string>();

            Text = "Tag the printed cards";
            List<string> ids = printed.Select(s => s.StudentId.Trim()).ToList();
            Subtitle = Lang.F("{0} card(s) printed: {1}", ids.Count,
                string.Join(", ", ids.Take(4)) + (ids.Count > 4 ? ", …" : ""));
            Glyph = Theme.IcoTag;
            Resizable = false;
            Font = new Font(CardFonts.UI, 9.75f);
            KeyPreview = true;

            // Tags every printed student already has start on.
            Func<string, StudentTagEntry> entry = id => { StudentTagEntry e; return tags.TryGetValue(id, out e) ? e : null; };
            var all = new List<string>(tagList);
            foreach (string id in ids)
            {
                StudentTagEntry e = entry(id);
                if (e == null) continue;
                foreach (string t in e.Tags)
                    if (!all.Contains(t, StringComparer.OrdinalIgnoreCase)) all.Add(t);
            }
            foreach (string t in all)
                if (ids.All(id => { StudentTagEntry e = entry(id); return e != null && e.Has(t); })) _initial.Add(t);

            var intro = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 10),
                Text = "Click the tags to add to these students (or press 1–9), then Save Tags. Skip if none is needed now."
            };
            _chips = Lang.Keep(new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                MaximumSize = new Size(BodyWidth, 0), MinimumSize = new Size(BodyWidth, 0), Margin = new Padding(0, 0, 0, 10)
            });
            foreach (string t in all) AddChip(t, _initial.Contains(t));

            _txtNew = new TextBox { Width = 200, BorderStyle = BorderStyle.FixedSingle, MaxLength = StudentTags.MaxTagLength, Margin = new Padding(0, 5, 6, 0) };
            _txtNew.HandleCreated += (s, e) => Lang.SetCueBanner(_txtNew, "New tag…");   // Enter: ProcessCmdKey
            PillButton btnAdd = ModalUi.ToolButton("Add Tag", (s, e) => AddTyped());
            var newRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            newRow.Controls.Add(_txtNew);
            newRow.Controls.Add(btnAdd);

            _chkAsk = new CheckBox { Text = "Ask after every print", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };

            var body = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(22, 16, 22, 8), BackColor = Theme.Surface
            };
            body.Controls.Add(intro);
            body.Controls.Add(_chips);
            body.Controls.Add(newRow);
            body.Controls.Add(_chkAsk);

            var footer = ModalUi.Footer();
            PillButton save = ModalUi.Button("Save Tags", PillKind.Primary, (s, e) => Finish());
            PillButton skip = ModalUi.Button("Skip", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(save);   // right-to-left flow: Save Tags rightmost
            footer.Controls.Add(skip);
            AcceptButton = save;
            CancelButton = skip;

            Controls.Add(body);
            Controls.Add(footer);

            _tip.SetTip(_chkAsk, "Turned off: no tags are offered after printing. Turn it on again in Data › Student Tags.");
            ClientSize = new Size(BodyWidth + 44, HeaderHeight + BodyHeight(body) + ModalUi.FooterHeight);
        }

        /// <summary>Height of the body's content (the chips wrap at <see cref="BodyWidth"/>), with room for longer Khmer text.</summary>
        private static int BodyHeight(FlowLayoutPanel body)
        {
            int h = body.Padding.Vertical;
            foreach (Control c in body.Controls)
                h += c.GetPreferredSize(new Size(BodyWidth, 0)).Height + c.Margin.Vertical;
            return h + 28;
        }

        private void AddChip(string tag, bool on)
        {
            var chip = new PillButton(PillKind.Secondary)
            {
                AutoSize = true, Padding = new Padding(10, 0, 10, 0), Margin = new Padding(0, 0, 6, 6), MinimumSize = new Size(0, 32),
                Tag = tag, Checked = on, Tint = TagColors.Chosen(_colors, tag)
            };
            using (Lang.Suspend()) chip.Text = tag;   // a tag is data: shown as typed
            chip.Click += (s, e) => chip.Checked = !chip.Checked;
            string description;
            if (_descriptions != null && _descriptions.TryGetValue(tag, out description)) _tip.SetToolTip(chip, description);
            _chips.Controls.Add(chip);
            _buttons.Add(chip);
        }

        /// <summary>The typed tag becomes a toggle, already on (an existing tag of that name is turned on instead).</summary>
        private void AddTyped()
        {
            string tag = StudentTags.Clean(_txtNew.Text);
            _txtNew.Clear();
            if (tag == null) return;
            PillButton known = _buttons.FirstOrDefault(b => string.Equals((string)b.Tag, tag, StringComparison.OrdinalIgnoreCase));
            if (known != null) { known.Checked = true; return; }
            _typed.Add(tag);
            AddChip(tag, true);
            int grow = _chips.GetPreferredSize(new Size(BodyWidth, 0)).Height - _chips.Height;
            if (grow > 0) ClientSize = new Size(ClientSize.Width, ClientSize.Height + grow);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Enter in the new tag box adds the tag; it does not press Save Tags (the default button) yet.
            if (keyData == Keys.Enter && _txtNew.Focused && _txtNew.TextLength > 0)
            {
                AddTyped();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_txtNew.Focused || e.Modifiers != Keys.None) return;
            int n = e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9 ? e.KeyCode - Keys.D0
                  : e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9 ? e.KeyCode - Keys.NumPad0 : 0;
            if (n > 0 && n <= _buttons.Count)
            {
                _buttons[n - 1].Checked = !_buttons[n - 1].Checked;
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        private void Finish()
        {
            if (_txtNew.TextLength > 0) AddTyped();   // typed but not added yet: meant to be on
            foreach (PillButton b in _buttons)
            {
                string tag = (string)b.Tag;
                if (b.Checked && !_initial.Contains(tag)) Add.Add(tag);
                if (!b.Checked && _initial.Contains(tag)) Remove.Add(tag);
            }
            NewTags = _typed.Where(t => _buttons.Any(b => b.Checked && string.Equals((string)b.Tag, t, StringComparison.OrdinalIgnoreCase))).ToList();
            DialogResult = DialogResult.OK;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            AcceptButton.NotifyDefault(true);
            ((Control)AcceptButton).Focus();
        }
    }

    /// <summary>
    /// Replace Tag (Student Tags): tag A → tag B, on the selected students or on every student that has A. B is picked from
    /// the tags or typed new. "Also remove A from the tag list" turns the replacement into a rename.
    /// </summary>
    internal sealed class ReplaceTagPrompt : ModalForm
    {
        private const int BodyWidth = 440;

        /// <summary>What was chosen.</summary>
        public sealed class Choice
        {
            public string From, To;
            public bool OnlySelected, RemoveOld;
        }

        /// <summary>A tag in the From list: an object, so the language never changes the tag's name.</summary>
        private sealed class Item
        {
            public readonly string Tag;
            public Item(string tag) { Tag = tag; }
            public override string ToString() { return Tag; }
        }

        private readonly ComboBox _cboFrom, _cboTo;
        private readonly RadioButton _rdoSelected, _rdoAll;
        private readonly CheckBox _chkRemoveOld;
        private readonly IList<string> _all;
        private readonly Func<string, int> _countSelected, _countAll;
        private readonly Func<string, bool> _listed;
        private Choice _choice;

        private ReplaceTagPrompt(IList<string> used, IList<string> all, string from, Func<string, int> countSelected,
            Func<string, int> countAll, Func<string, bool> listed)
        {
            _all = all;
            _countSelected = countSelected;
            _countAll = countAll;
            _listed = listed;

            Text = "Replace Tag";
            Subtitle = "The students that have one tag get another in its place";
            Glyph = Theme.IcoTag;
            Resizable = false;
            DimOwner = false;   // the page behind already dims the main window
            Font = new Font(CardFonts.UI, 9.75f);

            _cboFrom = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = BodyWidth, Margin = new Padding(0, 2, 0, 12) };
            foreach (string t in used)
            {
                int i = _cboFrom.Items.Add(new Item(t));
                if (string.Equals(t, from, StringComparison.OrdinalIgnoreCase)) _cboFrom.SelectedIndex = i;
            }
            if (_cboFrom.SelectedIndex < 0 && _cboFrom.Items.Count > 0) _cboFrom.SelectedIndex = 0;

            _cboTo = Lang.Keep(new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown, Width = BodyWidth, MaxLength = StudentTags.MaxTagLength,
                AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems,
                Margin = new Padding(0, 2, 0, 12)
            });

            _rdoSelected = new RadioButton { AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
            _rdoAll = new RadioButton { AutoSize = true, Margin = new Padding(0, 2, 0, 8) };
            _chkRemoveOld = new CheckBox { AutoSize = true, Checked = true, Margin = new Padding(0, 2, 0, 0) };
            _rdoAll.CheckedChanged += (s, e) => UpdateOptions();
            _cboFrom.SelectedIndexChanged += (s, e) => ShowFrom();

            var body = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(22, 16, 22, 8), BackColor = Theme.Surface
            };
            body.Controls.Add(Caption("Replace the tag"));
            body.Controls.Add(_cboFrom);
            body.Controls.Add(Caption("with the tag (choose one, or type a new one)"));
            body.Controls.Add(_cboTo);
            body.Controls.Add(Caption("On"));
            body.Controls.Add(_rdoSelected);
            body.Controls.Add(_rdoAll);
            body.Controls.Add(_chkRemoveOld);

            var footer = ModalUi.Footer();
            PillButton ok = ModalUi.Button("Replace", PillKind.Primary, (s, e) => Finish());
            PillButton cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);   // right-to-left flow: Replace rightmost
            footer.Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(body);
            Controls.Add(footer);

            ShowFrom();
            if (_rdoSelected.Enabled) _rdoSelected.Checked = true; else _rdoAll.Checked = true;
            UpdateOptions();

            int h = body.Padding.Vertical;
            foreach (Control c in body.Controls) h += c.GetPreferredSize(new Size(BodyWidth, 0)).Height + c.Margin.Vertical;
            ClientSize = new Size(BodyWidth + 44, HeaderHeight + h + 20 + ModalUi.FooterHeight);
        }

        private string From { get { var item = _cboFrom.SelectedItem as Item; return item == null ? null : item.Tag; } }

        /// <summary>The counts and the choices of the chosen From tag.</summary>
        private void ShowFrom()
        {
            string from = From ?? "";
            string typed = _cboTo.Text;
            _cboTo.BeginUpdate();
            _cboTo.Items.Clear();
            foreach (string t in _all)
                if (!string.Equals(t, from, StringComparison.OrdinalIgnoreCase)) _cboTo.Items.Add(t);
            _cboTo.EndUpdate();
            _cboTo.Text = typed;

            int selected = _countSelected(from);
            _rdoSelected.Text = Lang.F("The selected students that have it ({0})", selected);
            _rdoSelected.Enabled = selected > 0;
            if (!_rdoSelected.Enabled && _rdoSelected.Checked) _rdoAll.Checked = true;
            _rdoAll.Text = Lang.F("Every student that has it ({0})", _countAll(from));
            _chkRemoveOld.Text = Lang.F("Also remove “{0}” from the tag list (rename the tag)", from);
            _chkRemoveOld.Visible = _listed(from);
            UpdateOptions();
        }

        private void UpdateOptions()
        {
            // Students not chosen may still have the old tag: it stays in the list then.
            _chkRemoveOld.Enabled = _rdoAll.Checked;
        }

        private void Finish()
        {
            string from = From, to = StudentTags.Clean(_cboTo.Text);
            if (from == null) return;
            if (to == null)
            {
                AppDialog.Show(this, Lang.T("Choose or type the new tag."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _cboTo.Focus();
                return;
            }
            if (string.Equals(from, to, StringComparison.Ordinal))
            {
                AppDialog.Show(this, Lang.T("The new tag is the same as the old one."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _cboTo.Focus();
                return;
            }
            _choice = new Choice
            {
                From = from, To = to, OnlySelected = _rdoSelected.Checked,
                RemoveOld = _rdoAll.Checked && _chkRemoveOld.Visible && _chkRemoveOld.Checked
            };
            DialogResult = DialogResult.OK;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _cboTo.Focus();
        }

        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 2) };
        }

        /// <param name="used">The tags some student has: the From list.</param>
        /// <param name="all">Every tag: offered as the new tag.</param>
        /// <param name="from">The From tag chosen at first.</param>
        /// <param name="countSelected">How many selected students have the tag.</param>
        /// <param name="countAll">How many students have the tag.</param>
        /// <param name="listed">Whether the tag is in the tag list.</param>
        /// <returns>Null when cancelled.</returns>
        public static Choice Ask(IWin32Window owner, IList<string> used, IList<string> all, string from,
            Func<string, int> countSelected, Func<string, int> countAll, Func<string, bool> listed)
        {
            using (var form = new ReplaceTagPrompt(used, all, from, countSelected, countAll, listed))
                return form.ShowDialog(owner) == DialogResult.OK ? form._choice : null;
        }
    }
}

namespace NPIC_CARD_APP
{
    /// <summary>The colours of the student tags (<see cref="StudentTags.LoadColors"/>) as they are drawn.</summary>
    internal static class TagColors
    {
        private static readonly Dictionary<int, Bitmap> Swatches = new Dictionary<int, Bitmap>();

        /// <summary>The colour chosen for the tag; Empty when none was chosen.</summary>
        public static Color Chosen(IDictionary<string, Color> colors, string tag)
        {
            Color c;
            return colors != null && tag != null && colors.TryGetValue(tag, out c) ? c : Color.Empty;
        }

        /// <summary>The colour the tag is drawn in: its own, else the app's accent.</summary>
        public static Color Of(IDictionary<string, Color> colors, string tag)
        {
            Color c = Chosen(colors, tag);
            return c.IsEmpty ? Theme.Accent : c;
        }

        /// <summary>Text in the colour that reads on the page (a light yellow tag gets a darker caption).</summary>
        public static Color Ink(Color c)
        {
            return Theme.ReadableInk(c);
        }

        /// <summary>
        /// The colours of the tag: the presets, Custom color… and Default color; the tag's own one is checked. A click calls
        /// <paramref name="set"/> with the colour (null = the default colour).
        /// </summary>
        public static ToolStripMenuItem Menu(IWin32Window owner, IDictionary<string, Color> colors, string tag, Action<Color?> set)
        {
            Color current = Chosen(colors, tag);
            var root = new ToolStripMenuItem(tag) { Image = Swatch(Of(colors, tag)) };
            bool preset = false;
            foreach (KeyValuePair<string, Color> p in StudentTags.Palette)
            {
                Color c = p.Value;
                bool on = !current.IsEmpty && current.ToArgb() == c.ToArgb();
                preset |= on;
                var item = new ToolStripMenuItem(Lang.T(p.Key), Swatch(c)) { Checked = on };
                item.Click += (s, e) => set(c);
                root.DropDownItems.Add(item);
            }
            root.DropDownItems.Add(new ToolStripSeparator());
            var custom = new ToolStripMenuItem(Lang.T("Custom color…"), current.IsEmpty || preset ? null : Swatch(current))
            {
                Checked = !current.IsEmpty && !preset
            };
            custom.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, AnyColor = true, Color = Of(colors, tag) })
                {
                    dlg.CustomColors = StudentTags.Palette.Select(p => ColorTranslator.ToWin32(p.Value)).ToArray();
                    if (dlg.ShowDialog(owner) == DialogResult.OK) set(dlg.Color);
                }
            };
            root.DropDownItems.Add(custom);
            var reset = new ToolStripMenuItem(Lang.T("Default color"), Swatch(Theme.Accent)) { Checked = current.IsEmpty };
            reset.Click += (s, e) => set(null);
            root.DropDownItems.Add(reset);
            return root;
        }

        /// <summary>Round swatch for menus; shared, never disposed (a handful of colours).</summary>
        public static Bitmap Swatch(Color c)
        {
            Bitmap bmp;
            if (Swatches.TryGetValue(c.ToArgb(), out bmp)) return bmp;
            bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(c)) g.FillEllipse(b, 1.5f, 1.5f, 12.5f, 12.5f);
                using (var pen = new Pen(Color.FromArgb(60, Color.Black))) g.DrawEllipse(pen, 1.5f, 1.5f, 12.5f, 12.5f);
            }
            Swatches[c.ToArgb()] = bmp;
            return bmp;
        }
    }
}
