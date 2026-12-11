using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Tag List" (from Student Tags): every tag of student-tag-list.csv (<see cref="TagDefinition"/>) with its ID, name,
    /// description, colour, order, whether it is offered as a button, how many students carry it, and who created and changed it.
    ///   Double-click a Description (or F2) to change it; tick Active to offer the tag, untick it to take it out of the list.
    ///   Color, Move Up / Move Down (Alt+Up / Alt+Down) change the selected tag; a new tag is typed, then Add Tag (Enter).
    ///   Find (Ctrl+F) takes the RFID card number a reader types when a card is tapped (rfid-cards.csv), or an NPIC-ID:
    ///   Enter marks the tags that student carries.
    /// Every change is saved at once, for every PC of the workspace. F5 = reload.
    /// </summary>
    public class TagListForm : ModalForm
    {
        private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

        private List<TagDefinition> _list = new List<TagDefinition>();
        private Dictionary<string, int> _used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool _filling;

        // Find by RFID card: the text searched (null = no search), the tags of the student found, and the line shown for it.
        private string _findQuery;
        private HashSet<string> _found;
        private string _findNote;
        private InputLanguage _inputBeforeFind;   // the keyboard language before the Find box switched it to English
        private static readonly Color FoundBack = Blend(Theme.Surface, Theme.Warning, 0.22);

        private readonly DataGridView _grid;
        private readonly DataGridViewColumn _colDescription, _colColor, _colActive;
        private readonly TextBox _txtNew, _txtFind;
        private readonly PillButton _btnAdd, _btnColor, _btnUp, _btnDown;
        private readonly Label _lblSummary;
        private readonly ToolTip _tip = new ToolTip();

        public TagListForm()
        {
            Text = "Tag List";
            Subtitle = "Every tag with its ID, description and color  ·  " + StudentTags.DefinitionPath;
            Glyph = Theme.IcoTag;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1180, work.Width), Math.Min(560, work.Height));
            MinimumSize = new Size(Math.Min(760, work.Width), Math.Min(380, work.Height));
            Font = new Font(CardFonts.UI, 9f);

            // ---- Commands ----
            var toolbar = ModalUi.Toolbar();
            _txtNew = new TextBox { Width = 170, BorderStyle = BorderStyle.FixedSingle, MaxLength = StudentTags.MaxTagLength, Margin = new Padding(3, 5, 6, 0) };
            _txtNew.HandleCreated += (s, e) => Lang.SetCueBanner(_txtNew, "New tag…");
            _txtNew.TextChanged += (s, e) => UpdateButtons();
            _btnAdd = ModalUi.ToolButton("Add Tag", (s, e) => AddTag());
            _btnColor = ModalUi.ToolButton("Color", null);
            _btnColor.DropDown = true;
            _btnColor.Click += (s, e) => ShowColorMenu();
            _btnUp = ModalUi.ToolButton("Move Up", (s, e) => MoveSelected(-1));
            _btnDown = ModalUi.ToolButton("Move Down", (s, e) => MoveSelected(1));
            toolbar.Controls.Add(_txtNew);
            toolbar.Controls.Add(_btnAdd);
            toolbar.Controls.Add(_btnColor);
            toolbar.Controls.Add(_btnUp);
            toolbar.Controls.Add(_btnDown);
            toolbar.Controls.Add(ModalUi.ToolButton("Reload (F5)", (s, e) => LoadData()));
            toolbar.Controls.Add(ModalUi.ToolButton("Open in Excel", (s, e) => OpenFile()));
            _txtFind = new TextBox { Width = 200, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(18, 5, 6, 0) };
            _txtFind.HandleCreated += (s, e) => Lang.SetCueBanner(_txtFind, "Find RFID card or NPIC-ID…  (Ctrl+F)");
            _txtFind.TextChanged += (s, e) => { if (_txtFind.TextLength == 0 && _findQuery != null) ClearFind(); };
            // The reader types like a keyboard: with a Khmer layout active the card number would come out as Khmer letters.
            _txtFind.Enter += (s, e) => SwitchToEnglishInput();
            _txtFind.Leave += (s, e) => RestoreInputLanguage();
            FormClosed += (s, e) => PutBackInputLanguage();   // closed while the Find box has the focus: Leave may not come
            toolbar.Controls.Add(_txtFind);

            // ---- List ----
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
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

            AddColumn("ID", 56, typeof(int), centre: true).DefaultCellStyle.Font = Theme.UiFont(9f, true);
            AddColumn("Tag", 140, fill: 20);
            _colDescription = AddColumn("Description", 220, fill: 45);
            _colDescription.ReadOnly = false;
            _colColor = AddColumn("Color", 104);
            AddColumn("Order", 64, typeof(int), centre: true);
            _colActive = new DataGridViewCheckBoxColumn { HeaderText = "Active", Width = 64, SortMode = DataGridViewColumnSortMode.NotSortable };
            _colActive.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            _grid.Columns.Add(_colActive);
            AddColumn("Students", 78, typeof(int), centre: true);
            AddColumn("Created", 124, typeof(DateTime));
            AddColumn("By", 90);
            AddColumn("Updated", 124, typeof(DateTime));
            AddColumn("By", 90);
            GridHeader.Attach(_grid);

            _grid.CellPainting += PaintColorCell;
            _grid.SelectionChanged += (s, e) => UpdateButtons();
            _grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                // A tick is saved at once, not when the row is left.
                if (_grid.IsCurrentCellDirty && _grid.CurrentCell.OwningColumn == _colActive)
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            _grid.CellValueChanged += OnCellValueChanged;
            _grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == _colColor.Index) ShowColorMenu();
                else if (e.RowIndex >= 0 && e.ColumnIndex == _colDescription.Index && !_grid.IsCurrentCellInEditMode) _grid.BeginEdit(true);
            };

            _lblSummary = new Label { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblSummary);

            Controls.Add(_grid);
            Controls.Add(toolbar);
            Controls.Add(_lblSummary);

            _tip.SetTip(_txtNew, "Type a new tag, then Add Tag (Enter): it is added at the end of the list");
            _tip.SetTip(_btnColor, "Choose the color of the selected tag (or double-click its Color)");
            _tip.SetTip(_btnUp, "Move the selected tag one place to the left among the tag buttons (Alt+Up)");
            _tip.SetTip(_btnDown, "Move the selected tag one place to the right among the tag buttons (Alt+Down)");
            _tip.SetTip(_txtFind, "Tap a student's RFID card on the reader (or type an NPIC-ID), then press Enter: " +
                                  "the tags the student carries are marked in the list");
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadData();
            _txtFind.Focus();   // ready for a card at once: the reader types into the control that has the focus
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool editing = _grid.IsCurrentCellInEditMode;
            if (keyData == Keys.F5) { LoadData(); return true; }
            if (keyData == (Keys.Alt | Keys.Up) && !editing) { MoveSelected(-1); return true; }
            if (keyData == (Keys.Alt | Keys.Down) && !editing) { MoveSelected(1); return true; }
            if (keyData == (Keys.Control | Keys.F)) { _txtFind.Focus(); _txtFind.SelectAll(); return true; }
            if (keyData == Keys.Enter && _txtNew.Focused) { AddTag(); return true; }
            if (keyData == Keys.Enter && _txtFind.Focused)
            {
                // An RFID reader types the card number and then Enter, like a keyboard.
                FindStudent(_txtFind.Text.Trim(), false);
                _txtFind.SelectAll();   // the next card tapped replaces it
                return true;
            }
            if (keyData == Keys.Escape && !editing)
            {
                // First Esc clears the box (and the search), the next one closes the window.
                if (_txtNew.Focused && _txtNew.TextLength > 0) _txtNew.Clear();
                else if (_txtFind.Focused && _txtFind.TextLength > 0) _txtFind.Clear();
                else Close();
                return true;
            }
            // A card tapped while the focus is on the list or a button: the reader's first key moves the focus to Find and is
            // typed there, the rest of the card number and its Enter follow it. (Typed into the list it would start editing the
            // selected tag's Description and save the card number as its description.)
            char c = CardChar(keyData);
            if (c != '\0' && !editing && !_txtFind.Focused && !_txtNew.Focused)
            {
                _txtFind.Focus();
                _txtFind.SelectAll();
                _txtFind.SelectedText = c.ToString();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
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

        // ===================== Data =====================

        private void LoadData()
        {
            try
            {
                _list = StudentTags.LoadDefinitions();
            }
            catch (Exception ex)
            {
                _list = new List<TagDefinition>();
                AppDialog.Show(this, Lang.T("Could not read the tag list:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            _used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string tag in StudentTags.Load().Values.SelectMany(e => e.Tags))
                {
                    int n;
                    _used.TryGetValue(tag, out n);
                    _used[tag] = n + 1;
                }
            }
            catch (Exception)
            {
                // Unreadable student tags: the Students column stays at 0.
            }
            if (_findQuery != null) FindStudent(_findQuery, true);   // the student's tags as they are now
            else Fill();
        }

        /// <summary>Shows <see cref="_list"/>; the selected tag stays selected.</summary>
        private void Fill(string select = null)
        {
            select = select ?? SelectedTag();
            _filling = true;
            _grid.Rows.Clear();
            foreach (TagDefinition d in _list)
            {
                int used;
                _used.TryGetValue(d.TagName, out used);
                int i = _grid.Rows.Add(d.TagId, d.TagName, d.TagDescription,
                    d.TagColor.HasValue ? StudentTags.ToHex(d.TagColor.Value) : Lang.T("Default"),
                    d.IsActive ? (object)d.SortOrder : null, d.IsActive, used,
                    d.CreatedAt, d.CreatedBy, d.UpdatedAt, d.UpdatedBy);
                DataGridViewRow row = _grid.Rows[i];
                row.Tag = d;
                if (!d.IsActive) row.DefaultCellStyle.ForeColor = Theme.TextSoft;
                if (_found != null && _found.Contains(d.TagName))
                {
                    row.DefaultCellStyle.BackColor = FoundBack;
                    row.DefaultCellStyle.Font = Theme.UiFont(9f, true);
                }
            }
            _filling = false;

            DataGridViewRow chosen = select == null ? null : _grid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(r => ((TagDefinition)r.Tag).Is(select));
            _grid.ClearSelection();
            if (chosen != null)
            {
                _grid.CurrentCell = chosen.Cells[1];
                chosen.Selected = true;
            }

            int active = _list.Count(d => d.IsActive);
            _lblSummary.Text = Lang.F("{0} tag(s): {1} active, {2} not in the list (kept for the students who carry them).", _list.Count, active, _list.Count - active) +
                               "\n" + (_findNote ?? Lang.T("Double-click a Description (or F2) to change it. Untick Active to take a tag out of the tag buttons."));
            UpdateButtons();
        }

        private string SelectedTag()
        {
            DataGridViewRow row = _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0] : _grid.CurrentRow;
            var d = row == null ? null : row.Tag as TagDefinition;
            return d == null ? null : d.TagName;
        }

        private void OnCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_filling || e.RowIndex < 0) return;
            var d = _grid.Rows[e.RowIndex].Tag as TagDefinition;
            if (d == null) return;
            object value = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            string tag = d.TagName;
            if (e.ColumnIndex == _colDescription.Index)
                Save(() => StudentTags.SaveDescription(tag, Convert.ToString(value)), tag);
            else if (e.ColumnIndex == _colActive.Index)
                Save(() => StudentTags.SetActive(tag, value is bool && (bool)value), tag);
        }

        /// <summary>
        /// Runs the change and shows the tag list as it is then. Shown later, not from inside the grid's own event
        /// (refilling the grid there is a reentrant call).
        /// </summary>
        private void Save(Func<List<TagDefinition>> change, string select)
        {
            try
            {
                _list = change();
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not save the tag list:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                BeginInvoke(new Action(LoadData));
                return;
            }
            BeginInvoke(new Action(() => Fill(select)));
        }

        // ===================== Commands =====================

        private void AddTag()
        {
            string tag = StudentTags.Clean(_txtNew.Text);
            if (tag == null) { _txtNew.Focus(); return; }
            TagDefinition known = _list.FirstOrDefault(d => d.Is(tag));
            if (known != null && known.IsActive)
            {
                _txtNew.Clear();
                Fill(known.TagName);
                return;
            }
            _txtNew.Clear();
            string name = known != null ? known.TagName : tag;
            Save(() => StudentTags.SaveTagList(StudentTags.ActiveNames(_list).Concat(new[] { name })), name);
        }

        private void MoveSelected(int step)
        {
            string tag = SelectedTag();
            if (tag == null || !_list.Any(d => d.Is(tag) && d.IsActive)) return;
            Save(() => StudentTags.Move(tag, step), tag);
        }

        private void ShowColorMenu()
        {
            string tag = SelectedTag();
            if (tag == null) return;
            ToolStripMenuItem root = TagColors.Menu(this, StudentTags.ColorsOf(_list), tag,
                c => Save(() => { StudentTags.SaveColor(tag, c); return StudentTags.LoadDefinitions(); }, tag));
            var menu = new ContextMenuStrip { Renderer = ThemedMenu.BarRenderer() };
            foreach (ToolStripItem item in root.DropDownItems.Cast<ToolStripItem>().ToList()) menu.Items.Add(item);
            menu.Closed += (s, e) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(_btnColor, new Point(0, _btnColor.Height));
        }

        private void OpenFile()
        {
            try
            {
                if (!File.Exists(StudentTags.DefinitionPath)) _list = StudentTags.UpdateDefinitions(l => false);   // writes it first
                Process.Start(StudentTags.DefinitionPath);
                AppDialog.Show(this, Lang.T("Close the file in Excel before changing tags here — Excel locks it.") + "\n\n" +
                    Lang.T("Click Reload (F5) here after editing it."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, Lang.T("Could not open the file:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateButtons()
        {
            string tag = SelectedTag();
            List<string> active = StudentTags.ActiveNames(_list);
            int i = tag == null ? -1 : active.FindIndex(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
            _btnColor.Enabled = tag != null;
            _btnUp.Enabled = i > 0;
            _btnDown.Enabled = i >= 0 && i < active.Count - 1;
            _btnAdd.Enabled = StudentTags.Clean(_txtNew.Text) != null;
        }

        // ===================== Find by RFID card =====================

        /// <summary>
        /// The student whose saved RFID card number (rfid-cards.csv, the RFID tab) is <paramref name="q"/> or, when no card is,
        /// whose NPIC-ID it is: the tags the student carries are marked in the list and named under it, the first one selected.
        /// <paramref name="quiet"/> = no beep when nobody is found (Reload).
        /// </summary>
        private void FindStudent(string q, bool quiet)
        {
            if (string.IsNullOrEmpty(q)) { ClearFind(); return; }
            _findQuery = q;
            _found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string error = null;
            List<RfidRecord> cards;
            try { cards = RfidCardWriter.Load(RfidCardWriter.FilePath(AppSettings.Load())); }
            catch (Exception ex)
            {
                cards = new List<RfidRecord>();
                error = Lang.F("Cannot read the RFID file: {0}", FirstLine(ex.Message));
            }
            Dictionary<string, StudentTagEntry> students;
            try { students = StudentTags.Load(); }
            catch (Exception ex)
            {
                students = new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
                error = error ?? Lang.T("Could not read the student tags:") + " " + FirstLine(ex.Message);
            }

            string card = CardKey(q);
            RfidRecord rfid = card.Length == 0 ? null
                : cards.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.StudentId) && CardKey(c.RfidUid) == card);
            string id = rfid != null ? rfid.StudentId.Trim() : null;
            StudentTagEntry entry;
            if (id != null) students.TryGetValue(id, out entry);
            else if (students.TryGetValue(q, out entry)) id = entry.StudentId;
            else
            {
                rfid = cards.FirstOrDefault(c => string.Equals((c.StudentId ?? "").Trim(), q, StringComparison.OrdinalIgnoreCase));
                if (rfid != null) id = rfid.StudentId.Trim();
            }

            if (id == null)
            {
                if (!quiet) System.Media.SystemSounds.Beep.Play();
                _findNote = error ?? Lang.F("No student found with RFID card or NPIC-ID “{0}”.", q);
                Fill();
                return;
            }

            List<string> tags = entry != null && entry.Tags != null ? entry.Tags : new List<string>();
            _found.UnionWith(tags);
            string who = string.Join("  ", new[]
            {
                id,
                Pick(entry != null ? entry.NameKh : null, rfid != null ? rfid.NameKh : null),
                Pick(entry != null ? entry.NameEn : null, rfid != null ? rfid.NameEn : null)
            }.Where(s => s.Length > 0));
            _findNote = tags.Count == 0
                ? Lang.F("{0} — no tag.", who)
                : Lang.F("{0} — {1} tag(s), marked in the list: {2}", who, tags.Count, string.Join(", ", tags));
            TagDefinition first = _list.FirstOrDefault(d => _found.Contains(d.TagName));
            Fill(first != null ? first.TagName : null);
        }

        private void ClearFind()
        {
            _findQuery = null;
            _found = null;
            _findNote = null;
            Fill();
        }

        /// <summary>A card number to compare: letters and digits only, upper case ("04:a1 B2" → "04A1B2").</summary>
        private static string CardKey(string uid)
        {
            return new string((uid ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        private static string Pick(string a, string b)
        {
            return !string.IsNullOrWhiteSpace(a) ? a.Trim() : (b ?? "").Trim();
        }

        private static string FirstLine(string text)
        {
            string s = (text ?? "").Trim();
            int i = s.IndexOfAny(new[] { '\r', '\n' });
            return i < 0 ? s : s.Substring(0, i);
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
                PutBackInputLanguage();
            }));
        }

        private void PutBackInputLanguage()
        {
            InputLanguage previous = _inputBeforeFind;
            _inputBeforeFind = null;
            if (previous == null) return;
            try { InputLanguage.CurrentInputLanguage = previous; }
            catch (Exception) { }
        }

        private static Color Blend(Color a, Color b, double amount)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
        }

        // ===================== Drawing =====================

        /// <summary>The Color column: a round swatch of the tag's colour, then its "#RRGGBB" (or Default).</summary>
        private void PaintColorCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != _colColor.Index) return;
            var d = _grid.Rows[e.RowIndex].Tag as TagDefinition;
            if (d == null) return;
            bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
            e.PaintBackground(e.ClipBounds, selected);
            Graphics g = e.Graphics;
            Rectangle cell = e.CellBounds;
            Color color = d.TagColor ?? Theme.Accent;
            const int size = 14;
            var dot = new Rectangle(cell.X + e.CellStyle.Padding.Left, cell.Y + (cell.Height - size) / 2, size, size);
            SmoothingMode mode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(color)) g.FillEllipse(b, dot);
            using (var pen = new Pen(Color.FromArgb(60, Color.Black))) g.DrawEllipse(pen, dot);
            g.SmoothingMode = mode;
            var text = new Rectangle(dot.Right + 6, cell.Y, cell.Right - dot.Right - 8, cell.Height);
            TextRenderer.DrawText(g, Convert.ToString(e.FormattedValue), e.CellStyle.Font ?? _grid.Font, text,
                selected ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis);
            e.Handled = true;
        }

        /// <param name="fill">0 = fixed width; else the column's share of the room left (<paramref name="width"/> = its minimum).</param>
        /// <param name="centre">Header name and cells centred.</param>
        private DataGridViewColumn AddColumn(string title, int width, Type type = null, int fill = 0, bool centre = false)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = title, Width = width, ValueType = type ?? typeof(string), ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable   // the rows are in the order of the tag buttons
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
    }

    /// <summary>Small popup asking for a tag's description (Student Tags › right-click a tag › Edit description…).</summary>
    internal sealed class TagDescriptionPrompt : ModalForm
    {
        private readonly TextBox _txt;

        private TagDescriptionPrompt(string tag, string initial)
        {
            Text = "Tag description";
            using (Lang.Suspend()) Subtitle = tag;   // a tag is data: shown as typed
            Glyph = Theme.IcoEdit;
            Resizable = false;
            DimOwner = false;   // the page behind already dims the main window
            Size = new Size(520, 260);
            Font = new Font(CardFonts.UI, 9.75f);

            var label = new Label
            {
                Dock = DockStyle.Top, Height = 24, Text = "What the tag means (shown when the mouse is over it)",
                ForeColor = Theme.TextSoft, BackColor = Theme.Surface
            };
            _txt = new TextBox
            {
                Dock = DockStyle.Top, Height = 52, Multiline = true, BorderStyle = BorderStyle.FixedSingle,
                Text = initial ?? "", MaxLength = StudentTags.MaxDescriptionLength
            };
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 0), BackColor = Theme.Surface };
            body.Controls.Add(_txt);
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

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Enter saves (a description is one line); the multiline box would take it as a new line.
            if (keyData == Keys.Enter) { DialogResult = DialogResult.OK; return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txt.Focus();
            _txt.SelectAll();
        }

        /// <summary>The typed description ("" = none), or null when cancelled.</summary>
        public static string Ask(IWin32Window owner, string tag, string initial)
        {
            using (var form = new TagDescriptionPrompt(tag, initial))
                return form.ShowDialog(owner) == DialogResult.OK ? form._txt.Text : null;
        }
    }
}
