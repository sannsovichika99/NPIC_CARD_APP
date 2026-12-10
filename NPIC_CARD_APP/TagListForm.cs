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
    ///   Type in Description to change it (F2 or double-click); tick Active to offer the tag, untick it to take it out of the list.
    ///   Color, Move Up / Move Down (Alt+Up / Alt+Down) change the selected tag; a new tag is typed, then Add Tag (Enter).
    /// Every change is saved at once, for every PC of the workspace. F5 = reload.
    /// </summary>
    public class TagListForm : ModalForm
    {
        private const string DateTimeFormat = "yyyy-MM-dd HH:mm";

        private List<TagDefinition> _list = new List<TagDefinition>();
        private Dictionary<string, int> _used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool _filling;

        private readonly DataGridView _grid;
        private readonly DataGridViewColumn _colDescription, _colColor, _colActive;
        private readonly TextBox _txtNew;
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
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadData();
            _grid.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool editing = _grid.IsCurrentCellInEditMode;
            if (keyData == Keys.F5) { LoadData(); return true; }
            if (keyData == (Keys.Alt | Keys.Up) && !editing) { MoveSelected(-1); return true; }
            if (keyData == (Keys.Alt | Keys.Down) && !editing) { MoveSelected(1); return true; }
            if (keyData == Keys.Enter && _txtNew.Focused) { AddTag(); return true; }
            if (keyData == Keys.Escape && !editing)
            {
                if (_txtNew.Focused && _txtNew.TextLength > 0) _txtNew.Clear();
                else Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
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
            Fill();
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
                               "\n" + Lang.T("Type in Description to change it. Untick Active to take a tag out of the tag buttons.");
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
