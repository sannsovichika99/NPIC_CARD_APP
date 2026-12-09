using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Card Designer…: build your own cards. Add text, student fields, the photo, QR codes, images and shapes to the front and the
    /// back, move and resize them on a live preview (drawn by the same renderer that prints), and edit every detail on the right.
    /// Keeps a library of designs (+ New Design, the design menu to switch, duplicate, rename or delete). Works on a copy of one
    /// design: Save writes it to %AppData%\NPIC_CARD_APP\CardDesigns; Save &amp; Use also prints with it (<see cref="UseDesign"/>,
    /// <see cref="DesignId"/>). Close / Esc / ✕ ask before dropping unsaved changes.
    /// </summary>
    internal sealed class CardDesignerForm : ModalForm
    {
        private const int MaxUndo = 100;

        private readonly AppSettings _settings;
        private readonly Student _student;
        private CustomCardDesign _design;
        private bool _isNew;   // not saved yet (new, duplicated or imported)
        private bool _back;
        /// <summary>Key element of the selection: handles, "Same width / height" and single-element commands use it.</summary>
        private CardElement _selected;
        /// <summary>Every selected element (Ctrl / Shift + click, drag a box, Ctrl+A); contains <see cref="_selected"/>.</summary>
        private readonly List<CardElement> _selection = new List<CardElement>();
        private List<CardElement> _clipboard;
        private bool _alignToCard;   // Align commands line up with the card instead of the selection

        private readonly DesignCanvas _canvas;
        private readonly ListBox _layers;
        private readonly PropertyGrid _grid;
        private readonly Label _status;
        private readonly Label _propsTitle;
        private readonly AlignBar _alignBar;
        private readonly PillButton _tabFront, _tabBack, _btnUndo, _btnRedo, _btnSnap, _btnOutlines, _btnDesign;
        private readonly Timer _renderTimer = new Timer { Interval = 15 };
        private readonly ToolTip _tip = new ToolTip();
        private bool _syncingLayers;

        private readonly List<string> _undo = new List<string>();
        private readonly List<string> _redo = new List<string>();
        private string _committed;   // design as of the last finished change
        private string _saved;       // design as last saved (or as opened / created)

        /// <summary>True after Save &amp; Use: the caller prints with <see cref="DesignId"/> (Custom template).</summary>
        public bool UseDesign { get; private set; }

        /// <summary>True when any design was saved or deleted (previews and the template list must be refreshed).</summary>
        public bool Changed { get; private set; }

        /// <summary>Id of the design open when the page closed ("" if it was never saved).</summary>
        public string DesignId { get { return _design.Id ?? ""; } }

        /// <param name="student">Student drawn on the front; null = a sample student.</param>
        /// <param name="designId">Saved design to open; null = the one in use (or the newest).</param>
        /// <param name="createNew">Start a new, blank design instead.</param>
        public CardDesignerForm(Student student, AppSettings settings, string designId = null, bool createNew = false)
        {
            // Khmer only: property names, help and choices of the elements in Khmer (saved designs stay unchanged).
            LocalizedProperties.Register(typeof(TextElement), typeof(FieldElement), typeof(ImageElement), typeof(PhotoElement),
                typeof(QrElement), typeof(ShapeElement), typeof(CardSideDesign));
            _settings = settings;
            _student = student ?? SampleStudent();

            Text = "Card Designer";
            Glyph = Theme.IcoEdit;
            KeyPreview = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1380, work.Width), Math.Min(900, work.Height));
            MinimumSize = new Size(Math.Min(1080, work.Width), Math.Min(700, work.Height));
            Font = new Font(CardFonts.UI, 9f);

            // ---- Toolbar: design library, side tabs, undo / redo, snapping, outlines ----
            FlowLayoutPanel toolbar = ModalUi.Toolbar(56);
            _btnDesign = Tool(toolbar, "Design ▾", null,
                "Switch to another saved design, duplicate, rename or delete this one, start over, import or export");
            _btnDesign.Click += (s, e) => ShowMenu(_btnDesign, DesignMenu());
            PillButton newDesign = ModalUi.ToolButton("+ New Design", null);
            newDesign.Click += (s, e) => ShowMenu(newDesign, NewDesignMenu());
            toolbar.Controls.Add(newDesign);
            _tip.SetTip(newDesign, "Create another card design (your saved designs stay as they are)");
            newDesign.Margin = new Padding(0, 0, 22, 0);
            _tabFront = Tool(toolbar, "Front", () => ShowSide(false), "Edit the front (student side)");
            _tabBack = Tool(toolbar, "Back", () => ShowSide(true), "Edit the back (same for every student)");
            _tabBack.Margin = new Padding(0, 0, 22, 0);
            _btnUndo = Tool(toolbar, "Undo", Undo, "Undo (Ctrl+Z)");
            _btnRedo = Tool(toolbar, "Redo", Redo, "Redo (Ctrl+Y)");
            _btnRedo.Margin = new Padding(0, 0, 22, 0);
            _btnSnap = Tool(toolbar, "Snap", ToggleSnap, "Snap to a 0.5 mm grid and to the card's edges and centre lines");
            _btnSnap.Checked = true;
            _btnOutlines = Tool(toolbar, "Outlines", ToggleOutlines, "Show the outline of every element and the 1.5 mm safe margin (never printed)");
            _btnOutlines.Checked = true;
            _btnOutlines.Margin = new Padding(0, 0, 22, 0);
            PillButton align = Tool(toolbar, "Align ▾", null,
                "Line up the selected elements, space them evenly or give them the same size. " +
                "Select several with Ctrl+click, Shift+click or by dragging a box on the card");
            align.Click += (s, e) => ShowMenu(align, AlignMenu());

            // ---- Left: add tools + layer list ----
            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Left, Width = 248, ColumnCount = 1, RowCount = 5, BackColor = Theme.Surface,
                Padding = new Padding(14, 12, 10, 12)
            };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Paint += (s, e) => { using (var p = new Pen(Theme.GridLine)) e.Graphics.DrawLine(p, left.Width - 1, 0, left.Width - 1, left.Height); };

            left.Controls.Add(SectionLabel("ADD"), 0, 0);
            var adds = new TableLayoutPanel { ColumnCount = 2, RowCount = 3, AutoSize = true, Dock = DockStyle.Top, BackColor = Theme.Surface, Margin = new Padding(0, 4, 0, 10) };
            adds.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            adds.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            adds.Controls.Add(AddButton("Text", "Fixed text, the same on every card", (b) => AddText()), 0, 0);
            adds.Controls.Add(AddButton("Field ▾", "Student data (name, ID, date of birth…), a custom field from any column of your list, " +
                "or Card Text (director, address…)", (b) => ShowMenu(b, FieldMenu())), 1, 0);
            adds.Controls.Add(AddButton("Image ▾", "Upload your own picture, paste one (Ctrl+V) or use a logo, stamp, signature or icon. " +
                "You can also drag picture files onto the card.", (b) => ShowMenu(b, ImageMenu())), 0, 1);
            adds.Controls.Add(AddButton("Photo", "The student's photo from the photo folder", (b) => AddPhoto()), 1, 1);
            adds.Controls.Add(AddButton("QR ▾", "Student QR, back QR (Card Text) or a QR with your own text", (b) => ShowMenu(b, QrMenu())), 0, 2);
            adds.Controls.Add(AddButton("Shape ▾", "Rectangle, circle / ellipse, triangle, curve or line", (b) => ShowMenu(b, ShapeMenu())), 1, 2);
            left.Controls.Add(adds, 0, 1);

            left.Controls.Add(SectionLabel("LAYERS  ·  TOP FIRST"), 0, 2);
            _layers = new ListBox
            {
                Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 34, IntegralHeight = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextMain, Margin = new Padding(0, 4, 0, 8)
            };
            _layers.DrawItem += DrawLayerItem;
            _layers.SelectionMode = SelectionMode.MultiExtended;   // Ctrl / Shift + click select several layers
            _layers.SelectedIndexChanged += (s, e) => { if (!_syncingLayers) SelectFromLayers(); };
            _layers.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                int i = _layers.IndexFromPoint(e.Location);
                if (i < 0) return;
                // Right-click on a selected layer keeps the whole selection; on another one, selects only that one
                if (!_layers.GetSelected(i)) SelectElement((CardElement)_layers.Items[i]);
                ShowElementMenu(_layers, e.Location);
            };
            left.Controls.Add(_layers, 0, 3);

            var layerButtons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0) };
            SmallTool(layerButtons, "▲", BringForward, "Bring forward (Ctrl+])");
            SmallTool(layerButtons, "▼", SendBackward, "Send backward (Ctrl+[)");
            SmallTool(layerButtons, "Copy", DuplicateSelected, "Duplicate (Ctrl+D)");
            SmallTool(layerButtons, "Delete", DeleteSelected, "Delete (Del)");
            SmallTool(layerButtons, "Group", GroupSelected, "Group the selected elements, so they are picked and moved as one (Ctrl+G)");
            SmallTool(layerButtons, "Ungroup", UngroupSelected, "Take the selected elements out of their group (Ctrl+Shift+G)");
            left.Controls.Add(layerButtons, 0, 4);

            // ---- Right: properties ----
            var right = new Panel { Dock = DockStyle.Right, Width = 340, BackColor = Theme.Surface, Padding = new Padding(12, 12, 14, 12) };
            right.Paint += (s, e) => { using (var p = new Pen(Theme.GridLine)) e.Graphics.DrawLine(p, 0, 0, 0, right.Height); };
            _grid = new PropertyGrid
            {
                Dock = DockStyle.Fill, PropertySort = PropertySort.Categorized, ToolbarVisible = false, HelpVisible = true,
                Font = new Font(CardFonts.UI, 9.25f), BackColor = Theme.Surface, ViewBackColor = Theme.Surface,
                ViewForeColor = Theme.TextMain, ViewBorderColor = Theme.Border, LineColor = Theme.AppBack,
                CategoryForeColor = Theme.Accent, CategorySplitterColor = Theme.Border, HelpBackColor = Theme.SurfaceAlt,
                HelpForeColor = Theme.TextSoft, HelpBorderColor = Theme.Border, SelectedItemWithFocusBackColor = Theme.ButtonA,
                SelectedItemWithFocusForeColor = Color.White, DisabledItemForeColor = Theme.TextMuted
            };
            _grid.PropertyValueChanged += (s, e) =>
            {
                // Card side → Orientation: the card was turned, bring both sides' elements onto the new card shape
                bool turned = e.ChangedItem != null && e.ChangedItem.PropertyDescriptor != null &&
                              e.ChangedItem.PropertyDescriptor.Name == "Orientation" && e.OldValue is CardDesignOrientation &&
                              (CardDesignOrientation)e.OldValue != _design.Orientation;
                if (turned) TurnCard();
                OnPropertyChanged();
                if (turned)
                    _status.Text = Lang.T(_design.IsVertical
                        ? "The card is now vertical (54 x 84.6 mm), front and back. Elements were moved onto it: arrange them, or Ctrl+Z to undo."
                        : "The card is now horizontal (84.6 x 54 mm), front and back. Elements were moved onto it: arrange them, or Ctrl+Z to undo.");
            };
            _propsTitle = new Label
            {
                Dock = DockStyle.Top, Height = 26, Font = Theme.SmallCaps, ForeColor = Theme.TextMuted, BackColor = Theme.Surface,
                TextAlign = ContentAlignment.TopLeft, UseMnemonic = false
            };
            right.Controls.Add(_grid);
            right.Controls.Add(_propsTitle);

            // Alignment icons above the properties (docked last = topmost)
            _alignBar = new AlignBar { Dock = DockStyle.Top, Margin = new Padding(0) };
            Func<int, bool> any = n => n >= 1, three = n => n >= 3;
            _alignBar.Add(AlignIcon.Left, "Align left edges", () => Align(AlignEdge.Left), any);
            _alignBar.Add(AlignIcon.CentreX, "Align centres (horizontally)", () => Align(AlignEdge.CentreX), any);
            _alignBar.Add(AlignIcon.Right, "Align right edges", () => Align(AlignEdge.Right), any);
            _alignBar.AddGroupGap();
            _alignBar.Add(AlignIcon.Top, "Align top edges", () => Align(AlignEdge.Top), any);
            _alignBar.Add(AlignIcon.Middle, "Align middles (vertically)", () => Align(AlignEdge.Middle), any);
            _alignBar.Add(AlignIcon.Bottom, "Align bottom edges", () => Align(AlignEdge.Bottom), any);
            _alignBar.AddGroupGap();
            _alignBar.Add(AlignIcon.DistributeH, "Distribute horizontally (equal gaps) — 3 or more elements", () => Distribute(true), three);
            _alignBar.Add(AlignIcon.DistributeV, "Distribute vertically (equal gaps) — 3 or more elements", () => Distribute(false), three);
            _alignBar.AddGroupGap();
            _alignBar.Add(AlignIcon.ToCard, "Line up with the card (not with each other). One element always lines up with the card.",
                () => { _alignToCard = !_alignToCard; UpdateStatus(); }, n => true, () => _alignToCard);
            right.Controls.Add(_alignBar);

            // ---- Centre: canvas + status line ----
            var centre = new Panel { Dock = DockStyle.Fill, BackColor = Theme.AppBack };
            _canvas = new DesignCanvas { Dock = DockStyle.Fill };
            _canvas.SelectionChanged += (s, e) => SetSelection(_canvas.SelectedItems, _canvas.Selected);
            _canvas.ElementMoving += (s, e) => { RequestRender(); UpdateStatus(); };
            _canvas.ElementMoved += (s, e) => { _grid.Refresh(); Commit(); };
            _canvas.ContextMenuRequested += (s, e) => ShowElementMenu(_canvas, _canvas.PointToClient(Cursor.Position));
            _canvas.Resize += (s, e) => RequestRender();
            _canvas.AllowDrop = true;   // drop picture files on the card
            _canvas.DragEnter += (s, e) => e.Effect = DroppedImages(e.Data).Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            _canvas.DragDrop += (s, e) =>
                AddPictureFiles(DroppedImages(e.Data), _canvas.ClientToMm(_canvas.PointToClient(new Point(e.X, e.Y))));
            _status = new Label
            {
                Dock = DockStyle.Bottom, Height = 30, Font = Theme.Small, ForeColor = Theme.TextSoft, BackColor = Theme.AppBack,
                TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false, AutoEllipsis = true
            };
            centre.Controls.Add(_canvas);
            centre.Controls.Add(_status);

            // ---- Footer ----
            var footer = ModalUi.Footer();
            var saveUse = ModalUi.Button("Save & Use", PillKind.Primary, (s, e) => SaveDesign(true));
            var save = ModalUi.Button("Save", PillKind.Secondary, (s, e) => SaveDesign(false));
            var cancel = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            footer.Controls.Add(saveUse);   // right-to-left flow: first added = rightmost
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            _tip.SetTip(saveUse, "Save the design and print with it from now on (Card Template → Custom)");
            _tip.SetTip(save, "Save the design (Ctrl+S); printing keeps the current template");
            CancelButton = cancel;

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(centre);
            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(toolbar);
            Controls.Add(footer);

            _renderTimer.Tick += (s, e) => { _renderTimer.Stop(); RenderNow(); };

            // Column names offered for custom fields: the preview student's columns, extra (unknown) ones first.
            StudentColumnConverter.Known.Clear();
            Func<string, bool> standard = col => StudentColumns.IsStandard(col) || string.Equals(col, "Department", StringComparison.OrdinalIgnoreCase);
            foreach (string col in _student.Columns.Keys) if (!standard(col)) StudentColumnConverter.Known.Add(col);
            foreach (string col in _student.Columns.Keys) if (standard(col)) StudentColumnConverter.Known.Add(col);

            CustomCardDesign open = createNew ? null
                : CustomCardStore.Find(designId) ?? CustomCardStore.Find(settings.CustomDesignId) ??
                  (CustomCardStore.All().Count > 0 ? CustomCardStore.All()[0] : null);
            if (open != null) LoadDesign(CustomCardStore.Clone(open), false);
            else LoadDesign(CustomCardStore.CreateNew(false), true);
        }

        // =====================================================================
        // DESIGN LIBRARY — open, new, duplicate, rename, delete
        // =====================================================================
        /// <summary>Shows a design in the editor; its undo history starts fresh.</summary>
        private void LoadDesign(CustomCardDesign design, bool isNew)
        {
            _design = design;
            _isNew = isNew;
            _undo.Clear();
            _redo.Clear();
            _committed = _saved = CustomCardStore.Serialize(_design);
            ShowSide(false);
            UpdateTitle();
        }

        private bool IsDirty { get { return CustomCardStore.Serialize(_design) != _saved; } }

        private void UpdateTitle()
        {
            string name = string.IsNullOrWhiteSpace(_design.Name) ? Lang.T("Untitled design") : _design.Name.Trim();
            _btnDesign.Text = (name.Length > 26 ? name.Substring(0, 25) + "…" : name) + "  ▾";
            Subtitle = "“" + name + "”" + (_isNew ? "  ·  new, not saved yet" : "") +
                       "  —  move, resize and edit anything on the front and back";
        }

        /// <summary>Before leaving the open design: save, discard or stay. False = stay.</summary>
        private bool ConfirmLeave()
        {
            if (!IsDirty) return true;
            DialogResult r = AppDialog.Show(this, "Save the changes to “" + _design.Name + "” first?", Text,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
            if (r == DialogResult.Cancel) return false;
            return r == DialogResult.No || SaveDesign(false);
        }

        private void OpenDesign(string id)
        {
            if (string.Equals(id, _design.Id, StringComparison.OrdinalIgnoreCase) || !ConfirmLeave()) return;
            CustomCardDesign d = CustomCardStore.Find(id);
            if (d != null) LoadDesign(CustomCardStore.Clone(d), false);
        }

        private void NewDesign(bool starter)
        {
            if (!ConfirmLeave()) return;
            LoadDesign(CustomCardStore.CreateNew(starter), true);
            _status.Text = starter
                ? "New design “" + _design.Name + "” from the starter layout. Change anything, then click Save."
                : "New blank design “" + _design.Name + "”. Add text, fields, photo, QR, images and shapes from the left, then click Save.";
        }

        private void DuplicateDesign()
        {
            if (!ConfirmLeave()) return;
            LoadDesign(CustomCardStore.Duplicate(_design), true);
            _status.Text = "Copy created as “" + _design.Name + "”. Click Save to keep it.";
        }

        private void RenameDesign()
        {
            string name = DesignNamePrompt.Ask(this, "Rename design", "Name shown in Card Template and in this list", _design.Name);
            if (name == null || string.IsNullOrWhiteSpace(name) || name.Trim() == _design.Name) return;
            _design.Name = CustomCardStore.UniqueName(name.Trim(), _design.Id);
            UpdateTitle();
            Commit();
        }

        private void DeleteDesign()
        {
            bool inUse = !_isNew && _settings.CardTemplate == CardTemplate.Custom &&
                         string.Equals(CustomCardStore.ForSettings(_settings).Id, _design.Id, StringComparison.OrdinalIgnoreCase);
            if (!Confirm("Delete the design “" + _design.Name + "”?" +
                         (inUse ? "\n\nIt is the design printed now; printing goes back to another design." : "") +
                         "\n\nThis cannot be undone."))
                return;
            if (!_isNew)
            {
                try
                {
                    CustomCardStore.Delete(_design.Id);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    AppDialog.Show(this, "Could not delete the design:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Changed = true;
            }
            string deleted = _design.Name;
            IList<CustomCardDesign> left = CustomCardStore.All();
            if (left.Count > 0) LoadDesign(CustomCardStore.Clone(left[0]), false);
            else LoadDesign(CustomCardStore.CreateNew(false), true);
            _status.Text = "Deleted “" + deleted + "”.";
        }

        private ContextMenuStrip DesignMenu()
        {
            ContextMenuStrip m = NewMenu();
            IList<CustomCardDesign> all = CustomCardStore.All();
            m.Items.Add(Header("MY DESIGNS"));
            if (_isNew)
            {
                var current = Item("✓  " + _design.Name + "  (not saved)", () => { });
                current.Font = new Font(current.Font, FontStyle.Bold);
                m.Items.Add(current);
            }
            foreach (CustomCardDesign d in all)
            {
                string id = d.Id;
                bool open = !_isNew && string.Equals(id, _design.Id, StringComparison.OrdinalIgnoreCase);
                ToolStripMenuItem item = Item((open ? "✓  " : "     ") + d.Name, () => OpenDesign(id));
                if (open) item.Font = new Font(item.Font, FontStyle.Bold);
                m.Items.Add(item);
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Rename…", RenameDesign));
            m.Items.Add(Item("Duplicate this design", DuplicateDesign));
            m.Items.Add(Item("Delete this design…", DeleteDesign));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Header("START OVER (undo brings it back)"));
            foreach (ToolStripItem i in StartOverItems()) m.Items.Add(i);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Import design…", ImportDesign));
            m.Items.Add(Item("Export this design…", ExportDesign));
            return m;
        }

        private ContextMenuStrip NewDesignMenu()
        {
            ContextMenuStrip m = NewMenu();
            m.Items.Add(Item("Blank card\tCtrl+N", () => NewDesign(false)));
            m.Items.Add(Item("From the starter layout", () => NewDesign(true)));
            m.Items.Add(Item("Copy of “" + _design.Name + "”", DuplicateDesign));
            return m;
        }

        // =====================================================================
        // SIDE, SELECTION, RENDERING
        // =====================================================================
        private CardSideDesign Side { get { return _back ? _design.Back : _design.Front; } }

        /// <summary>Card width / height in mm for the design's orientation (84.6 x 54, or 54 x 84.6 when vertical).</summary>
        private float CardW { get { return _design.WidthMm; } }
        private float CardH { get { return _design.HeightMm; } }

        private void ShowSide(bool back)
        {
            _back = back;
            _tabFront.Checked = !back;
            _tabBack.Checked = back;
            _canvas.Side = Side;
            SelectElement(null);
            RefreshLayers();
            RenderNow();
        }

        /// <summary>Selects one element only (null = nothing).</summary>
        private void SelectElement(CardElement element)
        {
            SetSelection(element == null ? new CardElement[0] : new[] { element }, element);
        }

        /// <summary>
        /// Selects several elements; <paramref name="primary"/> is the key element (null = the last one). Elements not on this side are
        /// dropped. The property grid edits all of them at once (only the properties they share).
        /// </summary>
        private void SetSelection(IEnumerable<CardElement> items, CardElement primary)
        {
            var keep = new List<CardElement>();
            foreach (CardElement e in items)
                if (e != null && Side.Elements.Contains(e) && !keep.Contains(e)) keep.Add(e);
            _selection.Clear();
            _selection.AddRange(keep);
            if (primary == null || !_selection.Contains(primary)) primary = _selection.Count > 0 ? _selection[_selection.Count - 1] : null;
            _selected = primary;
            _canvas.SetSelection(_selection, primary);
            _alignBar.SelectionCount = SelectionUnits().Count;   // a whole group counts as one block

            if (_selection.Count > 1) _grid.SelectedObjects = _selection.ToArray();
            else _grid.SelectedObject = _selected ?? (object)Side;
            _propsTitle.Text = _selection.Count == 0
                ? Lang.T(_back ? "BACK OF THE CARD" : "FRONT OF THE CARD") + Lang.T("  ·  NOTHING SELECTED")
                : _selection.Count == 1
                    ? Lang.F("{0} PROPERTIES", Lang.T(_selected.Kind).ToUpperInvariant())
                    : WholeGroupId() != null
                        ? Lang.F("GROUP OF {0}  ·  SHARED PROPERTIES", _selection.Count)
                        : Lang.F("{0} ELEMENTS  ·  SHARED PROPERTIES", _selection.Count);

            SyncLayerSelection();
            UpdateStatus();
        }

        /// <summary>The layer list shows the same selection as the canvas.</summary>
        private void SyncLayerSelection()
        {
            _syncingLayers = true;
            _layers.BeginUpdate();
            _layers.ClearSelected();
            for (int i = 0; i < _layers.Items.Count; i++)
                if (_selection.Contains((CardElement)_layers.Items[i])) _layers.SetSelected(i, true);
            _layers.EndUpdate();
            _syncingLayers = false;
        }

        /// <summary>Ctrl / Shift + click in the layer list: the newly clicked layer becomes the key element.</summary>
        private void SelectFromLayers()
        {
            var picked = new List<CardElement>();
            foreach (object o in _layers.SelectedItems) picked.Add((CardElement)o);
            CardElement primary = picked.Find(e => !_selection.Contains(e)) ?? (picked.Contains(_selected) ? _selected : null);
            SetSelection(picked, primary);
        }

        private void RefreshLayers()
        {
            _layers.BeginUpdate();
            _syncingLayers = true;
            _layers.Items.Clear();
            for (int i = Side.Elements.Count - 1; i >= 0; i--) _layers.Items.Add(Side.Elements[i]);
            _syncingLayers = false;
            _layers.EndUpdate();
            SyncLayerSelection();
        }

        /// <summary>Asks for a redraw; mouse moves are combined so the canvas never falls behind.</summary>
        private void RequestRender()
        {
            if (!_renderTimer.Enabled) _renderTimer.Start();
        }

        private void RenderNow()
        {
            RectangleF card = _canvas.CardRect;
            if (card.Width < 10f) return;
            float dpi = Math.Max(100f, Math.Min(400f, card.Width / (CardW / 25.4f)));
            Bitmap bmp;
            try
            {
                bmp = CardRenderer.RenderCustomSide(Side, _back ? null : _student, _settings, dpi, true);
            }
            catch (Exception ex)
            {
                _status.Text = "Could not draw the card: " + ex.Message;
                return;
            }
            _canvas.SetImage(bmp);
        }

        private void UpdateStatus()
        {
            CardElement e = _selected;
            _btnUndo.Enabled = _undo.Count > 0;
            _btnRedo.Enabled = _redo.Count > 0;
            if (e == null)
            {
                _status.Text = "Click an element to select it (Ctrl+click or drag a box for several)  ·  drag to move, handles to resize  ·  " +
                               "arrows nudge 0.1 mm (Shift 1 mm)  ·  right-click for more";
                return;
            }
            if (_selection.Count > 1)
            {
                RectangleF all = SelectionBounds(_selection);
                bool group = WholeGroupId() != null;
                _status.Text = (group ? Lang.F("Group of {0} elements", _selection.Count) : Lang.F("{0} elements selected", _selection.Count)) +
                    string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "      X {0:0.0}   Y {1:0.0}   W {2:0.0}   H {3:0.0} mm", all.X, all.Y, all.Width, all.Height) +
                    (group ? Lang.T("   ·  double-click an element to pick it alone  ·  Ctrl+Shift+G ungroups")
                           : Lang.T("   ·  drag one to move them all  ·  Ctrl+G groups them  ·  right-click → Align"));
                return;
            }
            float angle = e is ShapeElement ? ((ShapeElement)e).Rotation : 0f;
            _status.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}  ·  {1}      X {2:0.0}   Y {3:0.0}   W {4:0.0}   H {5:0.0} mm{6}{7}",
                Lang.T(e.Kind), Lang.T(e.DisplayName), e.X, e.Y, e.Width, e.Height,
                angle != 0f ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "   ↻ {0:0.#}°", angle) : "",
                e.Locked ? Lang.T("   ·  locked") : "") + (_back && e is FieldElement && ((FieldElement)e).IsStudentField
                    ? Lang.T("   ·  student fields print empty on the back") : "");
        }

        // =====================================================================
        // UNDO / REDO — whole-design snapshots, taken after each finished change
        // =====================================================================
        private void Commit()
        {
            DissolveLoneGroups(_design.Front);
            DissolveLoneGroups(_design.Back);
            string now = CustomCardStore.Serialize(_design);
            if (now == _committed) { UpdateStatus(); return; }
            _undo.Add(_committed);
            if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
            _redo.Clear();
            _committed = now;
            _layers.Invalidate();
            UpdateStatus();
        }

        private void Undo() { StepHistory(_undo, _redo); }
        private void Redo() { StepHistory(_redo, _undo); }

        private void StepHistory(List<string> from, List<string> to)
        {
            if (from.Count == 0) return;
            // The same layer positions stay selected after the step
            var indices = new List<int>();
            foreach (CardElement e in _selection) indices.Add(Side.Elements.IndexOf(e));
            int primary = _selected == null ? -1 : Side.Elements.IndexOf(_selected);
            to.Add(_committed);
            _committed = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            Restore(_committed, indices, primary);
        }

        private void Restore(string xml, List<int> selectIndices, int primaryIndex)
        {
            _design = CustomCardStore.Deserialize(xml);
            _canvas.Side = Side;
            RefreshLayers();
            Func<int, CardElement> at = i => i >= 0 && i < Side.Elements.Count ? Side.Elements[i] : null;
            var items = new List<CardElement>();
            foreach (int i in selectIndices) items.Add(at(i));
            SetSelection(items, at(primaryIndex));
            RenderNow();
            UpdateTitle();   // undo may bring back an old name
        }

        /// <summary>Replaces the whole design (Start Over, Import) as one undoable step.</summary>
        private void ReplaceDesign(CustomCardDesign design)
        {
            _design = design;
            _canvas.Side = Side;
            SelectElement(null);
            RefreshLayers();
            RenderNow();
            Commit();
        }

        private void OnPropertyChanged()
        {
            foreach (CardElement e in _selection)
            {
                // Keep sizes usable whatever was typed
                e.Width = Math.Max(0.3f, e.Width);
                e.Height = Math.Max(0.3f, e.Height);
                var field = e as FieldElement;
                if (field != null)
                {
                    field.SpaceLeft = Math.Max(0f, field.SpaceLeft);
                    field.SpaceRight = Math.Max(0f, field.SpaceRight);
                }
            }
            _canvas.Invalidate();
            _layers.Invalidate();
            RenderNow();
            Commit();
        }

        // =====================================================================
        // ORIENTATION — horizontal (84.6 x 54 mm) or vertical (54 x 84.6 mm) card
        // =====================================================================
        /// <summary>
        /// The card was just turned (Orientation changed in the side's properties). Fits the elements of both sides onto the new
        /// card shape: bands across the whole card stay across it, anything touching an edge stays on that edge, the rest keeps
        /// its size (only made smaller if it no longer fits) and moves to the same relative place. A group moves as one block.
        /// Undo (Ctrl+Z) turns the card back with the old layout.
        /// </summary>
        private void TurnCard()
        {
            float newW = CardW, newH = CardH;
            float oldW = newH, oldH = newW;   // the card had the same two sides the other way round
            foreach (CardSideDesign side in new[] { _design.Front, _design.Back })
            {
                var done = new HashSet<CardElement>();
                foreach (CardElement e in side.Elements)
                {
                    if (!done.Add(e)) continue;
                    if (string.IsNullOrEmpty(e.GroupId))
                    {
                        FitSpan(e.X, e.Width, oldW, newW, (x, w) => { e.X = x; e.Width = w; });
                        FitSpan(e.Y, e.Height, oldH, newH, (y, h) => { e.Y = y; e.Height = h; });
                        continue;
                    }
                    // A group keeps its own layout: the whole block moves, nothing inside it is resized
                    List<CardElement> group = side.Elements.FindAll(x => x.GroupId == e.GroupId);
                    foreach (CardElement member in group) done.Add(member);
                    RectangleF b = group[0].Bounds;
                    foreach (CardElement member in group) b = RectangleF.Union(b, member.Bounds);
                    float dx = 0f, dy = 0f;
                    FitSpan(b.X, b.Width, oldW, newW, (x, w) => dx = x - b.X, false);
                    FitSpan(b.Y, b.Height, oldH, newH, (y, h) => dy = y - b.Y, false);
                    foreach (CardElement member in group) { member.X += dx; member.Y += dy; }
                }
            }
        }

        /// <summary>
        /// One axis of <see cref="TurnCard"/>: where a span (start, size) on a card side of oldSpan mm goes on a side of newSpan mm.
        /// A span across the whole side stretches to the new side; one touching an edge stays on it; any other keeps its centre at
        /// the same fraction of the side. <paramref name="mayShrink"/>: a span longer than the new side is cut to fit it.
        /// </summary>
        private static void FitSpan(float start, float size, float oldSpan, float newSpan, Action<float, float> set, bool mayShrink = true)
        {
            const float edge = 0.05f;
            bool atStart = start <= edge, atEnd = start + size >= oldSpan - edge;
            if (atStart && atEnd && mayShrink) { set(0f, newSpan); return; }
            float newSize = mayShrink ? Math.Min(size, newSpan) : size;
            float newStart = atStart ? 0f
                : atEnd ? newSpan - newSize
                : (start + size / 2f) * newSpan / oldSpan - newSize / 2f;
            newStart = Math.Max(0f, Math.Min(newStart, newSpan - newSize));
            set((float)Math.Round(newStart, 2), newSize);
        }

        // =====================================================================
        // ADD ELEMENTS
        // =====================================================================
        private void Add(CardElement e)
        {
            // New elements appear in the middle of the card (a little lower each time, so they do not hide each other)
            float cardW = CardW, cardH = CardH;
            e.Width = Math.Min(e.Width, cardW);   // a 40 mm text box must still fit on a 54 mm wide (vertical) card
            int sameSpot = Side.Elements.FindAll(x => Math.Abs(x.X + x.Width / 2f - cardW / 2f) < 0.01f).Count;
            e.X = (cardW - e.Width) / 2f;
            e.Y = Math.Min(cardH - e.Height, (cardH - e.Height) / 2f + (sameSpot % 6) * 2f);
            Side.Elements.Add(e);
            RefreshLayers();
            SelectElement(e);
            RenderNow();
            Commit();
            _canvas.Focus();
        }

        private void AddText()
        {
            Add(new TextElement { Text = "អត្ថបទថ្មី New text", Width = 40f, Height = 5f, SizePt = 8f });
        }

        private void AddField(CardField field, string label, float labelWidth, Color color, float width)
        {
            Add(new FieldElement
            {
                Field = field, Label = label, LabelWidth = labelWidth, LabelColor = CardColors.Navy, Color = color,
                SizePt = 7f, Width = width, Height = 4f
            });
        }

        private void AddImage(CardImageSource source)
        {
            var e = new ImageElement { Source = source, Width = 12f, Height = 12f };
            switch (source)
            {
                case CardImageSource.Signature: e.Width = 13f; e.Height = 5.6f; break;
                case CardImageSource.Facebook: case CardImageSource.Telegram: case CardImageSource.YouTube: case CardImageSource.TikTok:
                case CardImageSource.Maps:
                case CardImageSource.PinIcon: case CardImageSource.MailIcon: case CardImageSource.GlobeIcon:
                    e.Width = e.Height = 2.5f; break;
                case CardImageSource.BackQrPicture: e.RemoveWhite = false; break;
                case CardImageSource.Ornament: e.Width = 17.2f; e.Height = 5f; break;
                case CardImageSource.WatermarkPattern:
                    e.Width = CardW; e.Height = CardH; e.Locked = true; break;
                case CardImageSource.CustomFile:
                    UploadImages();
                    return;
            }
            Add(e);
        }

        // =====================================================================
        // YOUR OWN PICTURES — upload, drag & drop, paste
        // =====================================================================
        private const string CardImagesFolder = "CardImages";

        /// <summary>Upload image…: pick one or more pictures; each becomes an image element.</summary>
        private void UploadImages()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "Upload image to the card", Multiselect = true,
                Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                AddPictureFiles(new List<string>(dlg.FileNames), null);
            }
        }

        /// <summary>Copies the pictures into the app's settings folder and adds them, centred on atMm (null = card centre).</summary>
        private void AddPictureFiles(List<string> files, PointF? atMm)
        {
            var failed = new List<string>();
            float offset = 0f;
            foreach (string file in files)
            {
                string stored;
                try
                {
                    stored = ImageFileEditor.Import(file, CardImagesFolder, "image_");
                }
                catch (Exception ex)
                {
                    failed.Add(Path.GetFileName(file) + ": " + ex.Message);
                    continue;
                }
                AddPicture(stored, Path.GetFileNameWithoutExtension(file), atMm, offset);
                offset += 2f;
            }
            if (failed.Count > 0)
                AppDialog.Show(this, "These files are not pictures the card can use:\n\n" + string.Join("\n", failed),
                    "Add image", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>Ctrl+V with a picture or picture files on the clipboard (e.g. a screenshot or a copied logo).</summary>
        private bool PastePictureFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsData(ElementClipboardFormat)) return false;   // an element copied here: paste that
                if (Clipboard.ContainsImage())
                {
                    using (Image img = Clipboard.GetImage())
                    {
                        if (img == null) return false;
                        AddPicture(ImageFileEditor.SavePng(img, CardImagesFolder, "pasted_"), "Pasted picture", null, 0f);
                    }
                    return true;
                }
                List<string> files = DroppedImages(Clipboard.GetDataObject());
                if (files.Count > 0) { AddPictureFiles(files, null); return true; }
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is IOException ||
                                       ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                _status.Text = "Could not paste the picture: " + ex.Message;
                return true;
            }
            return false;
        }

        /// <summary>Picture files in a drag &amp; drop or clipboard data object.</summary>
        private static List<string> DroppedImages(IDataObject data)
        {
            var list = new List<string>();
            var files = data == null ? null : data.GetData(DataFormats.FileDrop) as string[];
            if (files == null) return list;
            foreach (string f in files)
                if (Array.IndexOf(ImageFileEditor.ImageExtensions, Path.GetExtension(f).ToLowerInvariant()) >= 0) list.Add(f);
            return list;
        }

        /// <summary>Adds a picture element that keeps the picture's proportions (about 20 mm on its long side).</summary>
        private void AddPicture(string storedPath, string name, PointF? atMm, float offset)
        {
            SizeF size = PictureSize(CardText.ResolveAppPath(storedPath), 20f);
            var e = new ImageElement
            {
                Source = CardImageSource.CustomFile, FilePath = storedPath, Name = name, RemoveWhite = false,
                Width = size.Width, Height = size.Height
            };
            if (!atMm.HasValue) { Add(e); return; }

            e.X = Math.Max(0f, Math.Min(CardW - e.Width, atMm.Value.X - e.Width / 2f + offset));
            e.Y = Math.Max(0f, Math.Min(CardH - e.Height, atMm.Value.Y - e.Height / 2f + offset));
            Side.Elements.Add(e);
            RefreshLayers();
            SelectElement(e);
            RenderNow();
            Commit();
            _canvas.Focus();
        }

        /// <summary>Element size in mm: longSideMm on the long side, the picture's own proportions.</summary>
        private static SizeF PictureSize(string path, float longSideMm)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image img = Image.FromStream(fs, false, false))
                {
                    if (img.Width <= 0 || img.Height <= 0) return new SizeF(longSideMm, longSideMm);
                    return img.Width >= img.Height
                        ? new SizeF(longSideMm, (float)Math.Round(longSideMm * img.Height / img.Width, 2))
                        : new SizeF((float)Math.Round(longSideMm * img.Width / img.Height, 2), longSideMm);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException)
            {
                return new SizeF(longSideMm, longSideMm);
            }
        }

        /// <summary>Change picture…: another file for the selected image element (its box stays; the picture fits inside).</summary>
        private void ChangePicture()
        {
            var img = _selected as ImageElement;
            if (img == null) return;
            using (var dlg = new OpenFileDialog { Title = "Change picture", Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    img.FilePath = ImageFileEditor.Import(dlg.FileName, CardImagesFolder, "image_");
                }
                catch (Exception ex)
                {
                    AppDialog.Show(this, "Could not use this file:\n\n" + ex.Message, "Change picture", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                img.Source = CardImageSource.CustomFile;
                if (string.IsNullOrWhiteSpace(img.Name) || img.Name == "Pasted picture") img.Name = Path.GetFileNameWithoutExtension(dlg.FileName);
                _grid.Refresh();
                _layers.Invalidate();
                RenderNow();
                Commit();
            }
        }

        // =====================================================================
        // CUSTOM FIELD — any column of the student list
        // =====================================================================
        private void AddCustomField()
        {
            string column, label;
            if (!CustomFieldPrompt.Ask(this, _student, out column, out label)) return;
            Add(new FieldElement
            {
                Field = CardField.Custom, Column = column, Label = label, LabelWidth = string.IsNullOrEmpty(label) ? 0f : 13.8f,
                LabelColor = CardColors.Navy, Color = CardColors.Navy, SizePt = 7f, Width = 56f, Height = 4f, Name = column
            });
        }

        private void AddPhoto()
        {
            Add(new PhotoElement { Width = CardRenderer.PhotoWidthMm, Height = CardRenderer.PhotoHeightMm });
        }

        private void AddQr(CardQrContent content)
        {
            var e = new QrElement { Content = content, Width = 12f, Height = 12f };
            if (content == CardQrContent.CustomText) e.CustomText = "https://www.npic.edu.kh";
            Add(e);
        }

        private void AddShape(CardShapeKind shape)
        {
            var e = new ShapeElement { Shape = shape, Width = 30f, Height = 10f };
            if (shape == CardShapeKind.Ellipse) { e.Width = e.Height = 10f; }
            if (shape == CardShapeKind.Triangle) { e.Width = 10f; e.Height = 9f; }
            if (shape == CardShapeKind.Curve)
            {
                // A curved line by default; set a Fill colour to make it a filled arch / corner.
                e.Height = 8f;
                e.FillColor = Color.Empty;
                e.BorderColor = CardColors.Navy;
                e.BorderMm = 0.5f;
            }
            if (shape == CardShapeKind.Line)
            {
                e.Height = 1f;
                e.FillColor = Color.Empty;
                e.BorderColor = CardColors.Navy;
                e.BorderMm = 0.3f;
            }
            Add(e);
        }

        private ContextMenuStrip FieldMenu()
        {
            ContextMenuStrip m = NewMenu();
            m.Items.Add(Header("STUDENT"));
            m.Items.Add(Item("Student ID  ·  អត្តលេខ", () => AddField(CardField.StudentId, "អត្តលេខ: ", 0f, CardColors.IdRed, 24f)));
            m.Items.Add(Item("Name (Khmer)  ·  គោត្តនាម-នាម", () => AddField(CardField.NameKhmer, "គោត្តនាម-នាម", 13.8f, CardColors.Navy, 56f)));
            m.Items.Add(Item("Name (Latin)  ·  អក្សរឡាតាំង", () => AddField(CardField.NameLatin, "អក្សរឡាតាំង", 13.8f, CardColors.Navy, 56f)));
            m.Items.Add(Item("Gender  ·  ភេទ", () => AddField(CardField.Gender, "ភេទ", 13.8f, CardColors.Navy, 40f)));
            m.Items.Add(Item("Date of birth  ·  ថ្ងៃខែឆ្នាំកំណើត", () => AddField(CardField.DateOfBirth, "ថ្ងៃខែឆ្នាំកំណើត", 13.8f, CardColors.Navy, 50f)));
            m.Items.Add(Item("Faculty  ·  មហាវិទ្យាល័យ", () => AddField(CardField.Faculty, "មហាវិទ្យាល័យ", 13.8f, CardColors.Navy, 56f)));
            m.Items.Add(Item("Level  ·  កម្រិត", () => AddField(CardField.Level, "កម្រិត", 13.8f, CardColors.Navy, 56f)));
            m.Items.Add(Item("Generation  ·  ជំនាន់ទី", () => AddField(CardField.Generation, "ជំនាន់ទី: ", 0f, CardColors.Navy, 18f)));
            m.Items.Add(Item("Expiry date  ·  ផុតកំណត់", () => AddField(CardField.ExpiryDate, "", 0f, CardColors.IdRed, 26f)));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Header("ANY COLUMN OF YOUR LIST"));
            ToolStripMenuItem custom = Item("Custom field (any column)…", AddCustomField);
            custom.Font = new Font(custom.Font, FontStyle.Bold);
            custom.ToolTipText = "Print a column the app does not know, e.g. Phone, BloodType, Department";
            m.Items.Add(custom);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Header("CARD TEXT (same on every card)"));
            m.Items.Add(Item("Issue line 1", () => AddField(CardField.IssueLine1, "", 0f, CardColors.Blue, 48f)));
            m.Items.Add(Item("Issue line 2", () => AddField(CardField.IssueLine2, "", 0f, CardColors.Blue, 44f)));
            m.Items.Add(Item("Director title", () => AddField(CardField.DirectorTitle, "", 0f, CardColors.Blue, 25f)));
            m.Items.Add(Item("Director name", () => AddField(CardField.DirectorName, "", 0f, CardColors.Navy, 20f)));
            m.Items.Add(Item("Address", () => AddField(CardField.Address, "", 0f, CardColors.Navy, 56f)));
            m.Items.Add(Item("Email", () => AddField(CardField.Email, "", 0f, CardColors.Navy, 40f)));
            m.Items.Add(Item("Website", () => AddField(CardField.Website, "", 0f, CardColors.Navy, 40f)));
            return m;
        }

        private ContextMenuStrip ImageMenu()
        {
            ContextMenuStrip m = NewMenu();
            m.Items.Add(Header("YOUR OWN PICTURE"));
            ToolStripMenuItem upload = Item("Upload image…", UploadImages);
            upload.Font = new Font(upload.Font, FontStyle.Bold);
            m.Items.Add(upload);
            bool canPaste;
            try { canPaste = Clipboard.ContainsImage() || DroppedImages(Clipboard.GetDataObject()).Count > 0; }
            catch (System.Runtime.InteropServices.ExternalException) { canPaste = false; }
            m.Items.Add(Item("Paste copied picture\tCtrl+V", () => PastePictureFromClipboard(), canPaste));
            m.Items.Add(Header("Tip: you can also drag picture files onto the card"));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Header("BUILT-IN"));
            m.Items.Add(Item("NPIC logo", () => AddImage(CardImageSource.NpicLogo)));
            m.Items.Add(Item("Ministry logo", () => AddImage(CardImageSource.MinistryLogo)));
            m.Items.Add(Item("Stamp", () => AddImage(CardImageSource.Stamp)));
            m.Items.Add(Item("Director signature (Card Text)", () => AddImage(CardImageSource.Signature)));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Facebook", () => AddImage(CardImageSource.Facebook)));
            m.Items.Add(Item("Telegram", () => AddImage(CardImageSource.Telegram)));
            m.Items.Add(Item("YouTube", () => AddImage(CardImageSource.YouTube)));
            m.Items.Add(Item("TikTok", () => AddImage(CardImageSource.TikTok)));
            m.Items.Add(Item("Map", () => AddImage(CardImageSource.Maps)));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Location icon", () => AddImage(CardImageSource.PinIcon)));
            m.Items.Add(Item("Email icon", () => AddImage(CardImageSource.MailIcon)));
            m.Items.Add(Item("Website icon", () => AddImage(CardImageSource.GlobeIcon)));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Ornament (Card Text)", () => AddImage(CardImageSource.Ornament)));
            m.Items.Add(Item("NPIC watermark pattern", () => AddImage(CardImageSource.WatermarkPattern)));
            return m;
        }

        private ContextMenuStrip QrMenu()
        {
            ContextMenuStrip m = NewMenu();
            m.Items.Add(Item("Student QR (changes per student)", () => AddQr(CardQrContent.StudentQr)));
            m.Items.Add(Item("Back QR (from Card Text)", () => AddQr(CardQrContent.BackQr)));
            m.Items.Add(Item("QR with my own text…", () => AddQr(CardQrContent.CustomText)));
            return m;
        }

        private ContextMenuStrip ShapeMenu()
        {
            ContextMenuStrip m = NewMenu();
            m.Items.Add(Item("Rectangle / band", () => AddShape(CardShapeKind.Rectangle)));
            m.Items.Add(Item("Circle / ellipse", () => AddShape(CardShapeKind.Ellipse)));
            m.Items.Add(Item("Triangle", () => AddShape(CardShapeKind.Triangle)));
            m.Items.Add(Item("Curve", () => AddShape(CardShapeKind.Curve)));
            m.Items.Add(Item("Line", () => AddShape(CardShapeKind.Line)));
            return m;
        }

        private IEnumerable<ToolStripItem> StartOverItems()
        {
            yield return Item("Replace both sides with the starter layout", () =>
            {
                if (!Confirm("Replace both sides of “" + _design.Name + "” with the starter layout?\n\nUndo (Ctrl+Z) brings your design back.")) return;
                CustomCardDesign starter = CustomCardStore.CreateStarter();
                starter.Id = _design.Id;
                starter.Name = _design.Name;
                starter.Modified = _design.Modified;
                ReplaceDesign(starter);
            });
            yield return Item("Empty the " + (_back ? "back" : "front"), () =>
            {
                if (!Confirm("Remove everything from the " + (_back ? "back" : "front") + "?\n\nUndo (Ctrl+Z) brings it back.")) return;
                Side.Elements.Clear();
                Side.BackgroundColor = Color.White;
                SelectElement(null);
                RefreshLayers();
                RenderNow();
                Commit();
            });
        }

        // =====================================================================
        // EDIT COMMANDS
        // =====================================================================
        private void DeleteSelected()
        {
            if (_selection.Count == 0) return;
            bool single = _selection.Count == 1;
            int i = Side.Elements.IndexOf(_selected);
            foreach (CardElement e in _selection) Side.Elements.Remove(e);
            _selection.Clear();
            RefreshLayers();
            // One element: select its neighbour (quick deleting); several: nothing
            SelectElement(!single || Side.Elements.Count == 0 ? null : Side.Elements[Math.Max(0, Math.Min(i, Side.Elements.Count - 1))]);
            RenderNow();
            Commit();
        }

        /// <summary>The selected elements from the bottom layer up.</summary>
        private List<CardElement> SelectionInLayerOrder()
        {
            return Side.Elements.FindAll(e => _selection.Contains(e));
        }

        private void DuplicateSelected()
        {
            if (_selection.Count == 0) return;
            var copies = new List<CardElement>();
            foreach (CardElement e in SelectionInLayerOrder()) copies.Add(e.Clone());
            PasteElements(copies, 1.5f);
        }

        /// <summary>Marks the Windows clipboard as "an element copied in Card Designer", so Ctrl+V pastes the element, not a picture.</summary>
        private const string ElementClipboardFormat = "NPIC_CARD_APP.CardElement";

        private void CopySelected()
        {
            if (_selection.Count == 0) return;
            _clipboard = new List<CardElement>();
            foreach (CardElement e in SelectionInLayerOrder()) _clipboard.Add(e.Clone());
            try { Clipboard.SetData(ElementClipboardFormat, "1"); }
            catch (System.Runtime.InteropServices.ExternalException) { }   // clipboard busy: Ctrl+V still pastes the element
        }

        private void Paste()
        {
            if (_clipboard == null || _clipboard.Count == 0) return;
            var copies = new List<CardElement>();
            foreach (CardElement e in _clipboard) copies.Add(e.Clone());
            // Pasting onto the originals: shift the copies so they can be seen
            PasteElements(copies, Side.Elements.Exists(e => e.Bounds == _clipboard[0].Bounds) ? 1.5f : 0f);
        }

        /// <summary>Adds the copies just above the top selected layer (or on top) and selects them.</summary>
        private void PasteElements(List<CardElement> copies, float offset)
        {
            int at = Side.Elements.Count;
            if (_selection.Count > 0)
            {
                at = 0;
                foreach (CardElement e in _selection) at = Math.Max(at, Side.Elements.IndexOf(e) + 1);
            }
            // Copies of a group form a new group of their own; a copy of a single member is not grouped
            var newIds = new Dictionary<string, string>();
            foreach (CardElement copy in copies)
            {
                if (string.IsNullOrEmpty(copy.GroupId)) continue;
                string id;
                if (!newIds.TryGetValue(copy.GroupId, out id))
                    newIds[copy.GroupId] = id = copies.FindAll(c => c.GroupId == copy.GroupId).Count > 1
                        ? "g" + Guid.NewGuid().ToString("N").Substring(0, 8) : null;
                copy.GroupId = id;
            }
            foreach (CardElement copy in copies)
            {
                copy.X = Math.Min(copy.X + offset, CardW - 1f);
                copy.Y = Math.Min(copy.Y + offset, CardH - 1f);
                copy.Locked = false;
                Side.Elements.Insert(at++, copy);
            }
            RefreshLayers();
            SetSelection(copies, copies[copies.Count - 1]);
            RenderNow();
            Commit();
        }

        private void BringForward() { MoveLayer(1); }
        private void SendBackward() { MoveLayer(-1); }

        /// <summary>
        /// +1 / -1 = one step up / down; int.MaxValue / int.MinValue = to the top / bottom.
        /// Several selected layers move together and keep their order.
        /// </summary>
        private void MoveLayer(int step)
        {
            if (_selection.Count == 0) return;
            List<CardElement> list = Side.Elements;
            bool changed = false;
            if (step == int.MaxValue || step == int.MinValue)
            {
                List<CardElement> picked = SelectionInLayerOrder();
                List<CardElement> rest = list.FindAll(e => !_selection.Contains(e));
                var order = new List<CardElement>();
                if (step == int.MaxValue) { order.AddRange(rest); order.AddRange(picked); }
                else { order.AddRange(picked); order.AddRange(rest); }
                for (int i = 0; i < order.Count && !changed; i++) changed = order[i] != list[i];
                if (changed) { list.Clear(); list.AddRange(order); }
            }
            else if (step > 0)
            {
                for (int i = list.Count - 2; i >= 0; i--)
                    if (_selection.Contains(list[i]) && !_selection.Contains(list[i + 1])) { Swap(list, i, i + 1); changed = true; }
            }
            else
            {
                for (int i = 1; i < list.Count; i++)
                    if (_selection.Contains(list[i]) && !_selection.Contains(list[i - 1])) { Swap(list, i, i - 1); changed = true; }
            }
            if (!changed) return;
            RefreshLayers();
            RenderNow();
            Commit();
        }

        private static void Swap(List<CardElement> list, int a, int b)
        {
            CardElement t = list[a];
            list[a] = list[b];
            list[b] = t;
        }

        private void Nudge(float dx, float dy)
        {
            if (_selection.Count == 0) return;
            foreach (CardElement e in _selection) MoveBy(e, dx, dy);
            AfterArrange();
        }

        private void ToggleLock()
        {
            if (_selection.Count == 0) return;
            bool lockAll = _selection.Exists(e => !e.Locked);
            foreach (CardElement e in _selection) e.Locked = lockAll;
            _grid.Refresh();
            _canvas.Invalidate();
            Commit();
        }

        private void ShowElementMenu(Control owner, Point at)
        {
            ContextMenuStrip m = NewMenu();
            bool has = _selection.Count > 0;
            if (_selection.Count > 1) m.Items.Add(Header(Lang.F("{0} ELEMENTS SELECTED", _selection.Count)));
            m.Items.Add(Item("Bring to front", () => MoveLayer(int.MaxValue), has));
            m.Items.Add(Item("Bring forward\tCtrl+]", BringForward, has));
            m.Items.Add(Item("Send backward\tCtrl+[", SendBackward, has));
            m.Items.Add(Item("Send to back", () => MoveLayer(int.MinValue), has));
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem align = ThemedMenu.SubMenu("Align", has);
            align.Image = AlignIcons.MenuImage(AlignIcon.Left);
            align.ImageScaling = ToolStripItemImageScaling.None;
            FillAlignItems(align.DropDownItems);
            m.Items.Add(align);
            m.Items.Add(IconItem(AlignIcon.CentreOnCardH, "Centre horizontally on the card", () => Centre(true, false), has));
            m.Items.Add(IconItem(AlignIcon.CentreOnCardV, "Centre vertically on the card", () => Centre(false, true), has));
            m.ShowImageMargin = true;
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Duplicate\tCtrl+D", DuplicateSelected, has));
            m.Items.Add(Item("Copy\tCtrl+C", CopySelected, has));
            m.Items.Add(Item("Paste\tCtrl+V", Paste, _clipboard != null && _clipboard.Count > 0));
            if (_selection.Count == 1 && _selected is ImageElement) m.Items.Add(Item("Change picture…", ChangePicture));
            m.Items.Add(Item(has && !_selection.Exists(e => !e.Locked) ? "Unlock" : "Lock", ToggleLock, has));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(IconItem(AlignIcon.Group, "Group\tCtrl+G", GroupSelected, _selection.Count >= 2 && WholeGroupId() == null));
            m.Items.Add(IconItem(AlignIcon.Ungroup, "Ungroup\tCtrl+Shift+G", UngroupSelected,
                _selection.Exists(e => !string.IsNullOrEmpty(e.GroupId))));
            ShapeElement shape = _selection.Find(e => e is ShapeElement) as ShapeElement;
            if (shape != null)
            {
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(Item("Rotate 90° right", () => RotateSelected(90f)));
                m.Items.Add(Item("Rotate 90° left", () => RotateSelected(-90f)));
                m.Items.Add(Item("Reset rotation", () => RotateSelected(0f),
                    _selection.Exists(e => e is ShapeElement && ((ShapeElement)e).Rotation != 0f)));
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Item("Select all\tCtrl+A", SelectAll, Side.Elements.Count > 0));
            m.Items.Add(Item("Delete\tDel", DeleteSelected, has));
            m.Show(owner, at);
        }

        /// <summary>Turns the selected shapes by <paramref name="delta"/> degrees clockwise; 0 = back to upright.</summary>
        private void RotateSelected(float delta)
        {
            bool any = false;
            foreach (CardElement e in _selection)
            {
                var shape = e as ShapeElement;
                if (shape == null) continue;
                shape.Rotation = delta == 0f ? 0f : shape.Rotation + delta;
                any = true;
            }
            if (any) AfterArrange();
        }

        /// <summary>Centres the selection on the card as one block (the elements keep their places relative to each other).</summary>
        private void Centre(bool horizontal, bool vertical)
        {
            if (_selection.Count == 0) return;
            RectangleF b = SelectionBounds(_selection);
            float dx = horizontal ? (CardW - b.Width) / 2f - b.X : 0f;
            float dy = vertical ? (CardH - b.Height) / 2f - b.Y : 0f;
            foreach (CardElement e in _selection) MoveBy(e, dx, dy);
            AfterArrange();
        }

        /// <summary>Every element of this side that can be clicked (visible and not locked).</summary>
        private void SelectAll()
        {
            List<CardElement> all = Side.Elements.FindAll(e => e.Visible && !e.Locked);
            SetSelection(all, _selection.Contains(_selected) ? _selected : null);
            _canvas.Focus();
        }

        // =====================================================================
        // GROUPS — elements sharing a GroupId are picked, moved, aligned and copied as one block
        // =====================================================================

        /// <summary>Groups the selection (Ctrl+G). Earlier groups inside it merge into the new one; the members become neighbours
        /// in the layer list, at the place of the top-most member.</summary>
        private void GroupSelected()
        {
            if (_selection.Count < 2 || WholeGroupId() != null) return;
            string id = "g" + Guid.NewGuid().ToString("N").Substring(0, 8);
            List<CardElement> members = SelectionInLayerOrder();
            int top = Side.Elements.IndexOf(members[members.Count - 1]);
            int above = top - members.Count + 1;   // index of the first member once they are side by side
            foreach (CardElement e in members) e.GroupId = id;
            Side.Elements.RemoveAll(e => members.Contains(e));
            Side.Elements.InsertRange(Math.Max(0, Math.Min(above, Side.Elements.Count)), members);
            RefreshLayers();
            SetSelection(members, _selected);
            RenderNow();
            Commit();
            _status.Text = Lang.F("Grouped {0} elements. Click one to pick the whole group; double-click to pick one inside it.", members.Count);
        }

        /// <summary>Takes the selected elements out of their groups (Ctrl+Shift+G).</summary>
        private void UngroupSelected()
        {
            bool any = false;
            foreach (CardElement e in _selection)
                if (!string.IsNullOrEmpty(e.GroupId)) { e.GroupId = null; any = true; }
            if (!any) return;
            DissolveLoneGroups(Side);
            _layers.Invalidate();
            SetSelection(new List<CardElement>(_selection), _selected);
            Commit();
        }

        /// <summary>A group left with one member (the others deleted or taken out) is no group any more.</summary>
        private static void DissolveLoneGroups(CardSideDesign side)
        {
            if (side == null) return;
            var count = new Dictionary<string, int>();
            foreach (CardElement e in side.Elements)
                if (!string.IsNullOrEmpty(e.GroupId)) count[e.GroupId] = (count.ContainsKey(e.GroupId) ? count[e.GroupId] : 0) + 1;
            foreach (CardElement e in side.Elements)
                if (!string.IsNullOrEmpty(e.GroupId) && count[e.GroupId] < 2) e.GroupId = null;
        }

        /// <summary>Id of the group when the selection is exactly one whole group, else null.</summary>
        private string WholeGroupId()
        {
            if (_selection.Count < 2) return null;
            string id = _selection[0].GroupId;
            if (string.IsNullOrEmpty(id) || !_selection.TrueForAll(e => e.GroupId == id)) return null;
            return IsWholeGroupSelected(id) ? id : null;
        }

        private bool IsWholeGroupSelected(string id)
        {
            return Side.Elements.TrueForAll(e => e.GroupId != id || _selection.Contains(e));
        }

        /// <summary>The selection as blocks: each fully selected group is one block, every other element its own.</summary>
        private List<List<CardElement>> SelectionUnits()
        {
            var units = new List<List<CardElement>>();
            var byGroup = new Dictionary<string, List<CardElement>>();
            foreach (CardElement e in _selection)
            {
                List<CardElement> unit;
                if (!string.IsNullOrEmpty(e.GroupId) && IsWholeGroupSelected(e.GroupId))
                {
                    if (!byGroup.TryGetValue(e.GroupId, out unit))
                    {
                        unit = new List<CardElement>();
                        byGroup[e.GroupId] = unit;
                        units.Add(unit);
                    }
                    unit.Add(e);
                }
                else units.Add(new List<CardElement> { e });
            }
            return units;
        }

        // =====================================================================
        // ALIGN / DISTRIBUTE / SAME SIZE
        // =====================================================================
        private enum AlignEdge { Left, CentreX, Right, Top, Middle, Bottom }

        /// <summary>Align menu (toolbar button and right-click → Align).</summary>
        private ContextMenuStrip AlignMenu()
        {
            ContextMenuStrip m = NewMenu();
            FillAlignItems(m.Items);
            return m;
        }

        private void FillAlignItems(ToolStripItemCollection items)
        {
            int n = SelectionUnits().Count;   // a whole group counts as one block
            bool toCard = _alignToCard || n == 1;
            items.Add(Header(n == 0 ? Lang.T("SELECT ELEMENTS FIRST")
                : toCard ? Lang.T("LINE UP WITH THE CARD")
                : Lang.F("LINE UP {0} ELEMENTS WITH EACH OTHER", n)));
            items.Add(IconItem(AlignIcon.Left, "Align left edges", () => Align(AlignEdge.Left), n > 0));
            items.Add(IconItem(AlignIcon.CentreX, "Align centres (horizontally)", () => Align(AlignEdge.CentreX), n > 0));
            items.Add(IconItem(AlignIcon.Right, "Align right edges", () => Align(AlignEdge.Right), n > 0));
            items.Add(new ToolStripSeparator());
            items.Add(IconItem(AlignIcon.Top, "Align top edges", () => Align(AlignEdge.Top), n > 0));
            items.Add(IconItem(AlignIcon.Middle, "Align middles (vertically)", () => Align(AlignEdge.Middle), n > 0));
            items.Add(IconItem(AlignIcon.Bottom, "Align bottom edges", () => Align(AlignEdge.Bottom), n > 0));
            items.Add(new ToolStripSeparator());
            items.Add(IconItem(AlignIcon.DistributeH, "Distribute horizontally (equal gaps)", () => Distribute(true), n >= 3));
            items.Add(IconItem(AlignIcon.DistributeV, "Distribute vertically (equal gaps)", () => Distribute(false), n >= 3));
            items.Add(new ToolStripSeparator());
            string key = _selected == null ? "" : "  (" + Lang.T(_selected.DisplayName) + ")";
            items.Add(IconItem(AlignIcon.SameWidth, Lang.T("Same width as the key element") + key, () => MatchSize(true, false), _selection.Count >= 2));
            items.Add(IconItem(AlignIcon.SameHeight, Lang.T("Same height as the key element") + key, () => MatchSize(false, true), _selection.Count >= 2));
            items.Add(IconItem(AlignIcon.SameSize, Lang.T("Same size as the key element") + key, () => MatchSize(true, true), _selection.Count >= 2));
            items.Add(new ToolStripSeparator());
            ToolStripMenuItem cardToggle = IconItem(AlignIcon.ToCard, "Line up with the card (not with each other)",
                () => { _alignToCard = !_alignToCard; _alignBar.Invalidate(); }, n != 1);
            cardToggle.Checked = _alignToCard;
            items.Add(cardToggle);
            ShowImages(items);
        }

        private static ToolStripMenuItem IconItem(AlignIcon icon, string text, Action action, bool enabled = true)
        {
            ToolStripMenuItem item = Item(text, action, enabled);
            item.Image = AlignIcons.MenuImage(icon);
            item.ImageScaling = ToolStripItemImageScaling.None;
            return item;
        }

        /// <summary>Turns on the icon column of the menu that holds these items.</summary>
        private static void ShowImages(ToolStripItemCollection items)
        {
            if (items.Count == 0) return;
            var menu = items[0].Owner as ToolStripDropDownMenu;
            if (menu == null) return;
            menu.ShowImageMargin = true;
            menu.ShowCheckMargin = false;
        }

        /// <summary>
        /// Lines up the selection: with each other (the edge or centre of the whole selection), or with the card when only one
        /// element is selected or "Line up with the card" is on. Turned shapes line up by what is drawn, not by their box.
        /// </summary>
        private void Align(AlignEdge edge)
        {
            if (_selection.Count == 0) return;
            List<List<CardElement>> units = SelectionUnits();   // a selected group lines up as one block
            bool toCard = _alignToCard || units.Count == 1;
            RectangleF target = toCard ? new RectangleF(0f, 0f, CardW, CardH) : SelectionBounds(_selection);
            foreach (List<CardElement> unit in units)
            {
                RectangleF v = SelectionBounds(unit);
                float dx = 0f, dy = 0f;
                switch (edge)
                {
                    case AlignEdge.Left: dx = target.Left - v.Left; break;
                    case AlignEdge.CentreX: dx = (target.Left + target.Width / 2f) - (v.Left + v.Width / 2f); break;
                    case AlignEdge.Right: dx = target.Right - v.Right; break;
                    case AlignEdge.Top: dy = target.Top - v.Top; break;
                    case AlignEdge.Middle: dy = (target.Top + target.Height / 2f) - (v.Top + v.Height / 2f); break;
                    case AlignEdge.Bottom: dy = target.Bottom - v.Bottom; break;
                }
                foreach (CardElement e in unit) MoveBy(e, dx, dy);
            }
            AfterArrange();
        }

        /// <summary>Equal gaps between 3+ blocks (elements or whole groups); the first and the last stay where they are.</summary>
        private void Distribute(bool horizontal)
        {
            List<List<CardElement>> units = SelectionUnits();
            if (units.Count < 3) return;
            units.Sort((a, b) =>
            {
                RectangleF ra = SelectionBounds(a), rb = SelectionBounds(b);
                return horizontal ? (ra.Left + ra.Width / 2f).CompareTo(rb.Left + rb.Width / 2f)
                                  : (ra.Top + ra.Height / 2f).CompareTo(rb.Top + rb.Height / 2f);
            });
            RectangleF first = SelectionBounds(units[0]), last = SelectionBounds(units[units.Count - 1]);
            float start = horizontal ? first.Left : first.Top;
            float end = horizontal ? last.Right : last.Bottom;
            float total = 0f;
            foreach (List<CardElement> u in units) total += horizontal ? SelectionBounds(u).Width : SelectionBounds(u).Height;
            float gap = (end - start - total) / (units.Count - 1);

            float pos = start;
            foreach (List<CardElement> u in units)
            {
                RectangleF v = SelectionBounds(u);
                float d = pos - (horizontal ? v.Left : v.Top);
                foreach (CardElement e in u) MoveBy(e, horizontal ? d : 0f, horizontal ? 0f : d);
                pos += (horizontal ? v.Width : v.Height) + gap;
            }
            AfterArrange();
        }

        /// <summary>Gives every selected element the width and / or height of the key element (the last one clicked).</summary>
        private void MatchSize(bool width, bool height)
        {
            if (_selected == null || _selection.Count < 2) return;
            foreach (CardElement e in _selection)
            {
                if (e == _selected) continue;
                if (width) e.Width = _selected.Width;
                if (height) e.Height = _selected.Height;
            }
            AfterArrange();
        }

        private static void MoveBy(CardElement e, float dx, float dy)
        {
            e.X = (float)Math.Round(e.X + dx, 2);
            e.Y = (float)Math.Round(e.Y + dy, 2);
        }

        /// <summary>After moving or changing selected elements: refresh everything and make it one undo step.</summary>
        private void AfterArrange()
        {
            _grid.Refresh();
            _canvas.Invalidate();
            RenderNow();
            Commit();
        }

        /// <summary>What is drawn, in mm: the box, or the box around a turned shape.</summary>
        internal static RectangleF VisualBounds(CardElement e)
        {
            var shape = e as ShapeElement;
            if (shape == null || shape.Rotation == 0f) return e.Bounds;
            double a = shape.Rotation * Math.PI / 180.0;
            float cos = (float)Math.Abs(Math.Cos(a)), sin = (float)Math.Abs(Math.Sin(a));
            float w = e.Width * cos + e.Height * sin, h = e.Width * sin + e.Height * cos;
            float cx = e.X + e.Width / 2f, cy = e.Y + e.Height / 2f;
            return new RectangleF(cx - w / 2f, cy - h / 2f, w, h);
        }

        /// <summary>The box around everything drawn by the elements, in mm.</summary>
        internal static RectangleF SelectionBounds(IEnumerable<CardElement> items)
        {
            bool any = false;
            RectangleF all = RectangleF.Empty;
            foreach (CardElement e in items)
            {
                RectangleF v = VisualBounds(e);
                all = any ? RectangleF.Union(all, v) : v;
                any = true;
            }
            return all;
        }

        private void ToggleSnap()
        {
            _btnSnap.Checked = !_btnSnap.Checked;
            _canvas.Snap = _btnSnap.Checked;
        }

        private void ToggleOutlines()
        {
            _btnOutlines.Checked = !_btnOutlines.Checked;
            _canvas.ShowOutlines = _btnOutlines.Checked;
        }

        // =====================================================================
        // SAVE / IMPORT / EXPORT / CLOSE
        // =====================================================================
        /// <summary>Saves the open design; false when it could not be written.</summary>
        private bool SaveDesign(bool use)
        {
            try
            {
                CustomCardStore.Save(_design);   // gives a new design its id
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                AppDialog.Show(this, "Could not save the design:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            _saved = _committed = CustomCardStore.Serialize(_design);
            _isNew = false;
            Changed = true;
            UpdateTitle();
            if (use)
            {
                UseDesign = true;
                DialogResult = DialogResult.OK;   // closes
                return true;
            }
            _status.Text = "“" + _design.Name + "” saved.  Pick it in Card Template… (or click Save & Use) to print with it.";
            return true;
        }

        /// <summary>Opens a design file as a new design (saved designs are not touched until Save).</summary>
        private void ImportDesign()
        {
            using (var dlg = new OpenFileDialog { Title = "Import card design", Filter = "Card design (*.xml)|*.xml|All files (*.*)|*.*" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || !ConfirmLeave()) return;
                try
                {
                    CustomCardDesign imported = CustomCardStore.ReadFile(dlg.FileName);
                    imported.Id = "";
                    imported.Name = CustomCardStore.UniqueName(string.IsNullOrWhiteSpace(imported.Name) || imported.Name == "Custom card"
                        ? Path.GetFileNameWithoutExtension(dlg.FileName) : imported.Name);
                    LoadDesign(imported, true);
                    _status.Text = "Imported " + Path.GetFileName(dlg.FileName) + " as “" + _design.Name + "”. Click Save to keep it.";
                }
                catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    AppDialog.Show(this, ex.Message, "Import card design", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ExportDesign()
        {
            using (var dlg = new SaveFileDialog
            {
                Title = "Export card design", Filter = "Card design (*.xml)|*.xml", FileName = SafeFileName(_design.Name) + ".xml", OverwritePrompt = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    CustomCardStore.WriteFile(dlg.FileName, _design);
                    _status.Text = "Exported to " + dlg.FileName +
                                   ". Pictures chosen with From file… stay on this PC: copy them along if you move the design.";
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    AppDialog.Show(this, "Could not export the design:\n\n" + ex.Message, "Export card design", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!UseDesign && e.CloseReason == CloseReason.UserClosing && IsDirty &&
                !Confirm("Close without saving?\n\nYour changes to “" + _design.Name + "” will be lost."))
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // While a value is being typed in the property grid, its text box gets the keys (Ctrl+Z, Del, arrows…).
            bool typing = _grid.ContainsFocus;
            switch (keyData)
            {
                case Keys.Control | Keys.S: SaveDesign(false); return true;
                case Keys.Control | Keys.N: NewDesign(false); return true;
            }
            if (!typing)
            {
                switch (keyData)
                {
                    case Keys.Control | Keys.Z: Undo(); return true;
                    case Keys.Control | Keys.Y:
                    case Keys.Control | Keys.Shift | Keys.Z: Redo(); return true;
                    case Keys.Control | Keys.A: SelectAll(); return true;
                    case Keys.Control | Keys.G: GroupSelected(); return true;
                    case Keys.Control | Keys.Shift | Keys.G: UngroupSelected(); return true;
                    case Keys.Control | Keys.D: DuplicateSelected(); return true;
                    case Keys.Control | Keys.C: CopySelected(); return true;
                    case Keys.Control | Keys.V: if (!PastePictureFromClipboard()) Paste(); return true;
                    case Keys.Control | Keys.OemCloseBrackets: BringForward(); return true;
                    case Keys.Control | Keys.OemOpenBrackets: SendBackward(); return true;
                    case Keys.Delete: DeleteSelected(); return true;
                }
                if (_canvas.Focused && _selected != null)
                {
                    float step = (keyData & Keys.Shift) != 0 ? 1f : 0.1f;
                    switch (keyData & ~Keys.Shift)
                    {
                        case Keys.Left: Nudge(-step, 0f); return true;
                        case Keys.Right: Nudge(step, 0f); return true;
                        case Keys.Up: Nudge(0f, -step); return true;
                        case Keys.Down: Nudge(0f, step); return true;
                    }
                }
                if (keyData == Keys.Escape && _selected != null && (_canvas.Focused || _layers.Focused))
                {
                    SelectElement(null);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            NarrowNameColumn(130);
            RenderNow();
            _canvas.Focus();
        }

        /// <summary>The grid splits 50/50 by default; values need the room. No public API, so via reflection (cosmetic only).</summary>
        private void NarrowNameColumn(int width)
        {
            try
            {
                foreach (Control c in _grid.Controls)
                {
                    if (c.GetType().Name != "PropertyGridView") continue;
                    MethodInfo move = c.GetType().GetMethod("MoveSplitterTo", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (move != null) move.Invoke(c, new object[] { width });
                }
            }
            catch (Exception)
            {
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _renderTimer.Dispose();
                _tip.Dispose();
                if (_lastMenu != null) _lastMenu.Dispose();
            }
            base.Dispose(disposing);
        }

        // =====================================================================
        // SMALL UI HELPERS
        // =====================================================================
        private static string SafeFileName(string name)
        {
            string s = string.IsNullOrWhiteSpace(name) ? "card-design" : name.Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        private bool Confirm(string text)
        {
            return AppDialog.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private PillButton Tool(Control parent, string text, Action action, string tip)
        {
            PillButton b = ModalUi.ToolButton(text, action == null ? null : (EventHandler)((s, e) => action()));
            parent.Controls.Add(b);
            _tip.SetTip(b, tip);
            return b;
        }

        private void SmallTool(Control parent, string text, Action action, string tip)
        {
            PillButton b = Tool(parent, text, action, tip);
            b.MinimumSize = new Size(0, 30);
            b.Padding = new Padding(6, 0, 6, 0);
            b.Margin = new Padding(0, 0, 4, 4);
        }

        private PillButton AddButton(string text, string tip, Action<PillButton> action)
        {
            var b = new PillButton(PillKind.Secondary)
            {
                Text = text, Dock = DockStyle.Fill, Height = 34, Margin = new Padding(0, 0, 6, 6), MinimumSize = new Size(0, 34)
            };
            b.Click += (s, e) => action(b);
            _tip.SetTip(b, tip);
            return b;
        }

        private static Label SectionLabel(string text)
        {
            return new Label
            {
                Text = text, Font = Theme.SmallCaps, ForeColor = Theme.TextMuted, BackColor = Theme.Surface, AutoSize = true,
                Margin = new Padding(0, 4, 0, 2)
            };
        }

        private ContextMenuStrip _lastMenu;

        /// <summary>
        /// New one-shot menu. The previous one is disposed only now: a menu command may still be running (e.g. a file dialog)
        /// after its menu has closed.
        /// </summary>
        private ContextMenuStrip NewMenu()
        {
            if (_lastMenu != null) _lastMenu.Dispose();
            _lastMenu = ThemedMenu.Create();
            Lang.Hook(_lastMenu);   // Khmer only: items are translated when the menu opens
            return _lastMenu;
        }

        private static ToolStripMenuItem Item(string text, Action action, bool enabled = true)
        {
            return ThemedMenu.Item(text, action, enabled);
        }

        private static ToolStripLabel Header(string text)
        {
            return ThemedMenu.Header(text);
        }

        private static void ShowMenu(Control under, ContextMenuStrip menu)
        {
            menu.Show(under, new Point(0, under.Height + 2));
        }

        private void DrawLayerItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var el = (CardElement)_layers.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Graphics g = e.Graphics;
            using (var back = new SolidBrush(Theme.Surface)) g.FillRectangle(back, e.Bounds);
            Theme.HighQuality(g);
            var row = new RectangleF(e.Bounds.X + 1, e.Bounds.Y + 2, e.Bounds.Width - 3, e.Bounds.Height - 4);
            if (!string.IsNullOrEmpty(el.GroupId)) { row.X += 8f; row.Width -= 8f; }   // leave room for the group bracket
            if (selected)
                using (GraphicsPath p = Theme.RoundRect(row, 8))
                using (var b = new SolidBrush(Theme.AccentSoft))
                    g.FillPath(b, p);

            // Group bracket: an accent bar down the left of every member, joined across neighbouring rows of the same group
            if (!string.IsNullOrEmpty(el.GroupId))
            {
                Func<int, bool> same = i => i >= 0 && i < _layers.Items.Count && ((CardElement)_layers.Items[i]).GroupId == el.GroupId;
                float top = same(e.Index - 1) ? e.Bounds.Top : e.Bounds.Top + 5f;
                float bottom = same(e.Index + 1) ? e.Bounds.Bottom : e.Bounds.Bottom - 5f;
                using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, e.Bounds.X + 2f, top, 3f, bottom - top);
            }

            // Kind badge
            var badge = new RectangleF(row.X + 6, row.Y + (row.Height - 18) / 2f, 44, 18);
            using (GraphicsPath p = Theme.RoundRect(badge, 9))
            using (var b = new SolidBrush(selected ? Theme.Surface : Theme.Tile))
                g.FillPath(b, p);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Theme.DrawText(g, Lang.T(el.Kind), Theme.SmallCaps, selected ? Theme.Accent : Theme.TextSoft, badge, StringAlignment.Center);

            string flags = (el.Locked ? Lang.T("  · locked") : "") + (el.Visible ? "" : Lang.T("  hidden"));
            Color fore = !el.Visible ? Theme.TextMuted : selected ? Theme.Accent : Theme.TextMain;
            TextRenderer.DrawText(g, Lang.T(el.DisplayName) + flags, _layers.Font,
                Rectangle.Round(new RectangleF(badge.Right + 8, row.Y, row.Right - badge.Right - 12, row.Height)), fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private static Student SampleStudent()
        {
            return new Student
            {
                StudentId = "NPIC24001", NameKh = "សុខ សុភា", NameEn = "Sok Sophea", Gender = "F",
                DateOfBirth = "15-Mar-2005", Faculty = "បច្ចេកវិទ្យាព័ត៌មាន", Level = "បរិញ្ញាបត្របច្ចេកវិទ្យា",
                Generation = "17", ValidUntil = "30-Dec-2027"
            };
        }

    }

    /// <summary>Pop-up menus in the app's light / dark colours (Card Designer, Card Template).</summary>
    internal static class ThemedMenu
    {
        public static ContextMenuStrip Create()
        {
            return new ContextMenuStrip
            {
                Font = new Font(CardFonts.UI, 9.25f), ShowImageMargin = false, BackColor = Theme.Surface, ForeColor = Theme.TextMain,
                Renderer = new ToolStripProfessionalRenderer(new MenuColors())
            };
        }

        /// <summary>Menu command; "Text\tCtrl+D" shows the part after the tab as its shortcut.</summary>
        public static ToolStripMenuItem Item(string text, Action action, bool enabled = true)
        {
            string shortcut = null;
            int tab = text.IndexOf('\t');
            if (tab >= 0) { shortcut = text.Substring(tab + 1); text = text.Substring(0, tab); }
            var item = new ToolStripMenuItem(text) { Enabled = enabled, ForeColor = Theme.TextMain, ShortcutKeyDisplayString = shortcut };
            item.Click += (s, e) => action();
            return item;
        }

        /// <summary>Renderer in the app's colours, for menus and the main window's menu bar.</summary>
        public static ToolStripRenderer Renderer()
        {
            return new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false };
        }

        /// <summary>
        /// Modern renderer of the main window's menu bar and its drop-downs: flat bar, the open / hovered menu title in a
        /// rounded soft-accent pill with accent text, drop-down rows highlighted by an inset rounded pill.
        /// </summary>
        public static ToolStripRenderer BarRenderer()
        {
            return new ModernBarRenderer();
        }

        private sealed class ModernBarRenderer : ToolStripProfessionalRenderer
        {
            public ModernBarRenderer() : base(new MenuColors()) { RoundedEdges = false; }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                if (e.ToolStrip is ToolStripDropDown) { base.OnRenderToolStripBackground(e); return; }
                using (var b = new SolidBrush(Theme.EffectiveBack(e.ToolStrip))) e.Graphics.FillRectangle(b, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                if (e.ToolStrip is ToolStripDropDown) base.OnRenderToolStripBorder(e);   // the bar itself has no border
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                ToolStripItem item = e.Item;
                bool hot = item.Enabled && (item.Selected || item.Pressed);
                if (!hot) return;
                Graphics g = e.Graphics;
                Theme.HighQuality(g);
                RectangleF r = item.IsOnDropDown
                    ? new RectangleF(4, 1, item.Width - 7, item.Height - 2)      // inset pill inside the drop-down
                    : new RectangleF(1, 2, item.Width - 2, item.Height - 4);     // pill around the menu title
                bool open = !item.IsOnDropDown && item.Pressed;
                using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(r, item.IsOnDropDown ? 6 : 8))
                using (var b = new SolidBrush(open ? Theme.AccentSoftDown : Theme.AccentSoft))
                    g.FillPath(b, p);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var item = e.Item as ToolStripMenuItem;
                if (item != null && item.Enabled)
                {
                    bool hot = item.Selected || item.Pressed;
                    bool shortcut = item.IsOnDropDown && !string.IsNullOrEmpty(item.ShortcutKeyDisplayString)
                                    && e.Text == item.ShortcutKeyDisplayString;
                    if (shortcut) e.TextColor = hot ? Theme.TextSoft : Theme.TextMuted;   // shortcut column quieter
                    else if (hot) e.TextColor = Theme.Accent;
                }
                base.OnRenderItemText(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = e.Item != null && e.Item.Selected ? Theme.Accent : Theme.TextMuted;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                Graphics g = e.Graphics;
                using (var pen = new Pen(Theme.Border))
                {
                    if (e.Vertical)
                    {
                        int x = e.Item.Width / 2;
                        g.DrawLine(pen, x, 6, x, e.Item.Height - 6);
                    }
                    else
                    {
                        int y = e.Item.Height / 2;
                        g.DrawLine(pen, 10, y, e.Item.Width - 10, y);
                    }
                }
            }
        }

        public static ToolStripLabel Header(string text)
        {
            return new ToolStripLabel(text) { Font = Theme.SmallCaps, ForeColor = Theme.TextMuted, Margin = new Padding(6, 6, 0, 2) };
        }

        /// <summary>Menu item that opens a themed submenu (the item owns and disposes it).</summary>
        public static ToolStripMenuItem SubMenu(string text, bool enabled = true)
        {
            var item = new ToolStripMenuItem(text) { Enabled = enabled, ForeColor = Theme.TextMain };
            var drop = (ToolStripDropDownMenu)item.DropDown;
            drop.ShowImageMargin = false;
            drop.BackColor = Theme.Surface;
            drop.Font = new Font(CardFonts.UI, 9.25f);
            drop.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
            return item;
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Theme.Surface; } }
            // Menu bar of the main window: flat, the menu that is open highlighted like a hovered item.
            public override Color MenuStripGradientBegin { get { return Theme.Surface; } }
            public override Color MenuStripGradientEnd { get { return Theme.Surface; } }
            public override Color MenuItemPressedGradientBegin { get { return Theme.AccentSoft; } }
            public override Color MenuItemPressedGradientMiddle { get { return Theme.AccentSoft; } }
            public override Color MenuItemPressedGradientEnd { get { return Theme.AccentSoft; } }
            public override Color MenuBorder { get { return Theme.Border; } }
            public override Color MenuItemBorder { get { return Theme.AccentSoft; } }
            public override Color MenuItemSelected { get { return Theme.AccentSoft; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.AccentSoft; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.AccentSoft; } }
            public override Color SeparatorDark { get { return Theme.Border; } }
            public override Color SeparatorLight { get { return Theme.Surface; } }
            // Image column (menus with ShowImageMargin, e.g. the language menu's flags): same colour as the menu.
            public override Color ImageMarginGradientBegin { get { return Theme.Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.Surface; } }
            public override Color ImageMarginGradientEnd { get { return Theme.Surface; } }
        }
    }

    /// <summary>
    /// Custom field…: choose the column of the student list to print (any header, also ones the app does not know) and an
    /// optional label. Shows the value of the preview student, so the right column is easy to spot.
    /// </summary>
    internal sealed class CustomFieldPrompt : ModalForm
    {
        private readonly ComboBox _column;
        private readonly TextBox _label;
        private readonly Label _sample;
        private readonly Student _student;
        private bool _labelEdited;

        private CustomFieldPrompt(Student student)
        {
            _student = student;
            Text = "Custom field";
            Subtitle = "Print any column of your student list (Excel, CSV, Google Sheet, API or SQL)";
            Glyph = Theme.IcoEdit;
            Resizable = false;
            DimOwner = false;
            Size = new Size(540, 360);
            Font = new Font(CardFonts.UI, 9.75f);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(22, 14, 22, 0), BackColor = Theme.Surface
            };
            for (int i = 0; i < 6; i++) body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            body.Controls.Add(Caption("Column  (header of the column in your list — pick one or type it)"), 0, 0);
            _column = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDown, Margin = new Padding(0, 2, 0, 4) };
            foreach (string c in StudentColumnConverter.Known) _column.Items.Add(c);
            body.Controls.Add(_column, 0, 1);

            _sample = new Label
            {
                Dock = DockStyle.Top, Height = 22, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 10), AutoEllipsis = true
            };
            body.Controls.Add(_sample, 0, 2);

            body.Controls.Add(Caption("Label printed in front  (optional, e.g. លេខទូរស័ព្ទ)"), 0, 3);
            _label = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 0, 4) };
            _label.TextChanged += (s, e) => { if (_label.Focused) _labelEdited = true; };
            body.Controls.Add(_label, 0, 4);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Add Field", PillKind.Primary, (s, e) =>
            {
                if (_column.Text.Trim().Length == 0)
                {
                    AppDialog.Show(this, "Type or pick the column to print.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _column.Focus();
                    return;
                }
                DialogResult = DialogResult.OK;
            });
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;

            _column.TextChanged += (s, e) => ColumnChanged();
            if (_column.Items.Count > 0) _column.SelectedIndex = 0;
            ColumnChanged();
        }

        private Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface, Margin = new Padding(0, 4, 0, 0) };
        }

        private void ColumnChanged()
        {
            string col = _column.Text.Trim();
            if (col.Length == 0)
                _sample.Text = StudentColumnConverter.Known.Count == 0
                    ? "No student list loaded: type the column header exactly as it is in your list."
                    : "";
            else if (_student.Columns.ContainsKey(col) || _student.Columns.ContainsKey(StudentColumns.Canonical(col)))
            {
                string v = _student.Column(col);
                _sample.Text = "Example (" + (_student.StudentId ?? "") + "):  " + (v.Length == 0 ? "(empty)" : v);
            }
            else
                _sample.Text = StudentColumnConverter.Known.Count == 0
                    ? "Shown as [" + col + "] in the designer until a list with this column is loaded."
                    : "The loaded list has no column “" + col + "”: it prints empty until a list with it is loaded.";
            if (!_labelEdited) _label.Text = col;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _column.Focus();
            _column.SelectAll();
        }

        /// <summary>False when cancelled.</summary>
        public static bool Ask(IWin32Window owner, Student student, out string column, out string label)
        {
            using (var form = new CustomFieldPrompt(student))
            {
                bool ok = form.ShowDialog(owner) == DialogResult.OK;
                column = form._column.Text.Trim();
                label = form._label.Text.Trim();
                return ok;
            }
        }
    }

    /// <summary>Small popup asking for a design name (Rename… in Card Designer and Card Template).</summary>
    internal sealed class DesignNamePrompt : ModalForm
    {
        private readonly TextBox _txtName;

        private DesignNamePrompt(string title, string subtitle, string initial)
        {
            Text = title;
            Subtitle = subtitle;
            Glyph = Theme.IcoEdit;
            Resizable = false;
            DimOwner = false;   // the page behind already dims the main window
            Size = new Size(480, 228);
            Font = new Font(CardFonts.UI, 9.75f);

            var label = new Label { Dock = DockStyle.Top, Height = 24, Text = "Design name", ForeColor = Theme.TextSoft, BackColor = Theme.Surface };
            _txtName = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, Text = initial ?? "", MaxLength = 80 };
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

        /// <summary>The typed name, or null when cancelled.</summary>
        public static string Ask(IWin32Window owner, string title, string subtitle, string initial)
        {
            using (var form = new DesignNamePrompt(title, subtitle, initial))
                return form.ShowDialog(owner) == DialogResult.OK ? form._txtName.Text : null;
        }
    }

    /// <summary>
    /// Live card canvas of Card Designer: shows the rendered side, outlines, the selection with 8 resize handles and snap guides.
    /// Mouse: click selects, drag moves, handles resize (Shift keeps the shape). Works in mm; the form owns the design.
    /// </summary>
    internal sealed class DesignCanvas : Control
    {
        private const int Pad = 28;
        private const float HandlePx = 8f;
        private const float GridMm = 0.5f;
        private const float SafeMm = 1.5f;
        private const float RotateGapPx = 26f;   // distance of the rotate knob above the top edge
        private const int RotateHandle = 8;      // index of the rotate knob in HandlePoints

        private Bitmap _image;
        private CardElement _selected, _hover;                            // _selected = key element of the selection
        private readonly List<CardElement> _sel = new List<CardElement>();   // every selected element
        private bool _snap = true, _outlines = true;

        // Drag state
        private enum Drag { None, Move, Resize, Rotate, Box }
        private Drag _drag;
        private int _handle;
        private PointF _startMm;
        private RectangleF _startBounds;
        private bool _moved;
        private float? _guideX, _guideY;
        private readonly List<KeyValuePair<CardElement, PointF>> _moveStart = new List<KeyValuePair<CardElement, PointF>>();
        private Point _boxStart, _boxEnd;              // selection box, client pixels
        private bool _boxAdd;                          // Ctrl / Shift held: the box adds to the selection

        public event EventHandler SelectionChanged, ElementMoving, ElementMoved, ContextMenuRequested;

        public DesignCanvas()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint | ControlStyles.Selectable, true);
            BackColor = Theme.AppBack;
            TabStop = true;
        }

        public CardSideDesign Side { get; set; }

        /// <summary>Card size in mm: follows the design's orientation (84.6 x 54, or 54 x 84.6 when vertical).</summary>
        private float CardWmm { get { return Side != null ? Side.WidthMm : CardRenderer.CardWidthMm; } }
        private float CardHmm { get { return Side != null ? Side.HeightMm : CardRenderer.CardHeightMm; } }

        /// <summary>Key element of the selection (null = nothing selected).</summary>
        public CardElement Selected { get { return _selected; } }

        /// <summary>Every selected element.</summary>
        public IList<CardElement> SelectedItems { get { return _sel.AsReadOnly(); } }

        /// <summary>Shows the form's selection (no event).</summary>
        public void SetSelection(IList<CardElement> items, CardElement primary)
        {
            _sel.Clear();
            _sel.AddRange(items);
            _selected = primary;
            Invalidate();
        }

        /// <summary>Changes the selection from the mouse and tells the form.</summary>
        private void ChangeSelection(List<CardElement> items, CardElement primary)
        {
            SetSelection(items, primary);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        private bool IsSelected(CardElement e) { return e != null && _sel.Contains(e); }

        /// <summary>The element's whole group (every member on this side), or just the element when it is not grouped.</summary>
        private List<CardElement> GroupOf(CardElement e)
        {
            if (e == null || string.IsNullOrEmpty(e.GroupId) || Side == null) return new List<CardElement> { e };
            List<CardElement> members = Side.Elements.FindAll(x => x.GroupId == e.GroupId);
            return members.Count > 0 ? members : new List<CardElement> { e };
        }

        public bool Snap { get { return _snap; } set { _snap = value; } }
        public bool ShowOutlines { get { return _outlines; } set { _outlines = value; Invalidate(); } }

        /// <summary>Takes ownership of the bitmap.</summary>
        public void SetImage(Bitmap image)
        {
            Bitmap old = _image;
            _image = image;
            if (old != null) old.Dispose();
            Invalidate();
        }

        /// <summary>Where the card is drawn, in pixels (as large as fits).</summary>
        public RectangleF CardRect
        {
            get
            {
                float ratio = CardWmm / CardHmm;
                float w = Math.Max(1f, Math.Min(Width - 2f * Pad, (Height - 2f * Pad) * ratio));
                float h = w / ratio;
                return new RectangleF((float)Math.Round((Width - w) / 2f), (float)Math.Round((Height - h) / 2f), (float)Math.Round(w), (float)Math.Round(h));
            }
        }

        private float PxPerMm { get { return CardRect.Width / CardWmm; } }

        private RectangleF ToPx(RectangleF mm)
        {
            RectangleF c = CardRect;
            float s = PxPerMm;
            return new RectangleF(c.X + mm.X * s, c.Y + mm.Y * s, mm.Width * s, mm.Height * s);
        }

        /// <summary>A point on the canvas (client pixels) in card millimetres.</summary>
        public PointF ClientToMm(Point px) { return ToMm(px); }

        private PointF ToMm(Point px)
        {
            RectangleF c = CardRect;
            float s = PxPerMm;
            return new PointF((px.X - c.X) / s, (px.Y - c.Y) / s);
        }

        // ---- Rotation helpers (only shapes rotate) ----

        private static float AngleOf(CardElement e)
        {
            var shape = e as ShapeElement;
            return shape == null ? 0f : shape.Rotation;
        }

        private static PointF Centre(RectangleF r) { return new PointF(r.X + r.Width / 2f, r.Y + r.Height / 2f); }

        /// <summary>Turns p clockwise around c, the same way the renderer turns the shape.</summary>
        private static PointF Turn(PointF p, PointF c, float degrees)
        {
            if (degrees == 0f) return p;
            double a = degrees * Math.PI / 180.0, cos = Math.Cos(a), sin = Math.Sin(a);
            float dx = p.X - c.X, dy = p.Y - c.Y;
            return new PointF(c.X + (float)(dx * cos - dy * sin), c.Y + (float)(dx * sin + dy * cos));
        }

        /// <summary>Outline of the element's box on the canvas, turned with the shape.</summary>
        private void DrawBox(Graphics g, Pen pen, CardElement e)
        {
            RectangleF r = ToPx(e.Bounds);
            float a = AngleOf(e);
            if (a == 0f) { g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height); return; }
            PointF c = Centre(r);
            g.DrawPolygon(pen, new[]
            {
                Turn(new PointF(r.Left, r.Top), c, a), Turn(new PointF(r.Right, r.Top), c, a),
                Turn(new PointF(r.Right, r.Bottom), c, a), Turn(new PointF(r.Left, r.Bottom), c, a)
            });
        }

        /// <summary>Is p inside the element's (turned) box, grown by the given pixels on each side?</summary>
        private bool HitBox(CardElement e, PointF p, float growX, float growY)
        {
            RectangleF r = ToPx(e.Bounds);
            PointF local = Turn(p, Centre(r), -AngleOf(e));
            r.Inflate(growX, growY);
            return r.Contains(local);
        }

        // ---- Painting ----
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.AppBack);
            Theme.HighQuality(g);
            RectangleF card = CardRect;
            float radius = 3.18f * PxPerMm;   // CR80 corner

            var shadow = card;
            shadow.Offset(0f, 3f);
            using (GraphicsPath sp = Theme.RoundRect(shadow, radius))
            using (var b = new SolidBrush(Color.FromArgb(Theme.Dark ? 80 : 30, Color.Black)))
                g.FillPath(b, sp);

            using (GraphicsPath cp = Theme.RoundRect(card, radius))
            {
                Region oldClip = g.Clip;
                g.SetClip(cp, CombineMode.Intersect);
                g.FillRectangle(Brushes.White, card);
                if (_image != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(_image, card);
                }
                g.Clip = oldClip;
                using (var pen = new Pen(Color.FromArgb(60, Theme.Dark ? Color.White : Color.Black))) g.DrawPath(pen, cp);
            }

            if (Side != null && _outlines)
            {
                // Safe margin: keep text inside it, the printer may shift the card a little
                RectangleF safe = ToPx(new RectangleF(SafeMm, SafeMm, CardWmm - 2 * SafeMm, CardHmm - 2 * SafeMm));
                using (var pen = new Pen(Color.FromArgb(70, 0, 150, 200)) { DashStyle = DashStyle.Dash })
                    g.DrawRectangle(pen, safe.X, safe.Y, safe.Width, safe.Height);
                using (var pen = new Pen(Color.FromArgb(90, 120, 120, 140)) { DashStyle = DashStyle.Dot })
                    foreach (CardElement el in Side.Elements)
                        if (!IsSelected(el) && el.Visible)
                            DrawBox(g, pen, el);
            }

            if (Side != null && Side.Elements.Count == 0)
            {
                // Blank side: say how to start (never printed — the canvas only)
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                var hint = new RectangleF(card.X + 20, card.Y + card.Height / 2f - 30, card.Width - 40, 60);
                Theme.DrawText(g, Lang.T("Blank card"), Theme.CardTitle, Color.FromArgb(150, 150, 165),
                    new RectangleF(hint.X, hint.Y, hint.Width, 28), StringAlignment.Center);
                Theme.DrawText(g, Lang.T("Add Text, Field, Image, Photo, QR or Shape from the panel on the left"), Theme.Small,
                    Color.FromArgb(150, 150, 165), new RectangleF(hint.X, hint.Y + 30, hint.Width, 22), StringAlignment.Center);
            }

            if (_hover != null && !IsSelected(_hover) && _drag != Drag.Box && Side != null && Side.Elements.Contains(_hover))
            {
                using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1.2f)) DrawBox(g, pen, _hover);
                if (!string.IsNullOrEmpty(_hover.GroupId))
                {
                    // Grouped: show the whole group that a click will pick
                    RectangleF all = ToPx(CardDesignerForm.SelectionBounds(GroupOf(_hover)));
                    all.Inflate(3f, 3f);
                    using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1f) { DashStyle = DashStyle.Dash })
                        g.DrawRectangle(pen, all.X, all.Y, all.Width, all.Height);
                }
            }

            // Selection box: what it touches is outlined until the mouse is released
            if (_drag == Drag.Box && _moved)
            {
                using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1.2f))
                    foreach (CardElement el in BoxHits()) DrawBox(g, pen, el);
                Rectangle box = BoxRect();
                using (var fill = new SolidBrush(Color.FromArgb(40, Theme.Accent))) g.FillRectangle(fill, box);
                using (var pen = new Pen(Theme.Accent, 1f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pen, box);
            }

            // Snap guides while dragging
            using (var guide = new Pen(Color.FromArgb(230, 40, 160), 1f) { DashStyle = DashStyle.Dash })
            {
                if (_guideX.HasValue) { float x = card.X + _guideX.Value * PxPerMm; g.DrawLine(guide, x, card.Y - 10, x, card.Bottom + 10); }
                if (_guideY.HasValue) { float y = card.Y + _guideY.Value * PxPerMm; g.DrawLine(guide, card.X - 10, y, card.Right + 10, y); }
            }

            if (_sel.Count > 1)
            {
                // Several selected: each outlined (the key element a little bolder), a dashed frame around them all, no handles
                foreach (CardElement el in _sel)
                    using (var pen = new Pen(Theme.Accent, el == _selected ? 2.2f : 1.4f) { DashStyle = el.Locked ? DashStyle.Dash : DashStyle.Solid })
                        DrawBox(g, pen, el);
                RectangleF all = ToPx(CardDesignerForm.SelectionBounds(_sel));
                all.Inflate(3f, 3f);
                using (var pen = new Pen(Color.FromArgb(170, Theme.Accent), 1f) { DashStyle = DashStyle.Dash })
                    g.DrawRectangle(pen, all.X, all.Y, all.Width, all.Height);
            }
            else if (_selected != null)
            {
                using (var pen = new Pen(Theme.Accent, 1.6f) { DashStyle = _selected.Locked ? DashStyle.Dash : DashStyle.Solid })
                    DrawBox(g, pen, _selected);
                if (!_selected.Locked)
                {
                    PointF[] hs = HandlePoints(_selected);
                    using (var fill = new SolidBrush(Color.White))
                    using (var pen = new Pen(Theme.Accent, 1.4f))
                    {
                        if (hs.Length > RotateHandle)
                        {
                            // Rotate knob: a round handle on a stem above the top edge
                            PointF knob = hs[RotateHandle];
                            using (var stem = new Pen(Theme.Accent, 1.2f)) g.DrawLine(stem, hs[1], knob);
                            RectangleF k = HandleRect(knob);
                            k.Inflate(1.5f, 1.5f);
                            using (var knobFill = new SolidBrush(_drag == Drag.Rotate ? Theme.Accent : Color.White))
                                g.FillEllipse(knobFill, k);
                            g.DrawEllipse(pen, k);
                        }
                        for (int i = 0; i < Math.Min(8, hs.Length); i++)
                        {
                            RectangleF h = HandleRect(hs[i]);
                            g.FillRectangle(fill, h);
                            g.DrawRectangle(pen, h.X, h.Y, h.Width, h.Height);
                        }
                    }
                    if (_drag == Drag.Rotate && hs.Length > RotateHandle) DrawAngleBadge(g, hs[RotateHandle], AngleOf(_selected));
                }
            }

            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Theme.Border) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
        }

        /// <summary>Handle centres, turned with the shape: TL, T, TR, R, BR, B, BL, L, then the rotate knob (shapes only).</summary>
        private PointF[] HandlePoints(CardElement e)
        {
            RectangleF r = ToPx(e.Bounds);
            PointF c = Centre(r);
            var pts = new List<PointF>
            {
                new PointF(r.Left, r.Top), new PointF(c.X, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, c.Y),
                new PointF(r.Right, r.Bottom), new PointF(c.X, r.Bottom), new PointF(r.Left, r.Bottom), new PointF(r.Left, c.Y)
            };
            if (e is ShapeElement) pts.Add(new PointF(c.X, r.Top - RotateGapPx));
            float a = AngleOf(e);
            for (int i = 0; i < pts.Count; i++) pts[i] = Turn(pts[i], c, a);
            return pts.ToArray();
        }

        private static RectangleF HandleRect(PointF centre)
        {
            return new RectangleF(centre.X - HandlePx / 2f, centre.Y - HandlePx / 2f, HandlePx, HandlePx);
        }

        private int HandleAt(Point p)
        {
            if (_selected == null || _selected.Locked || _sel.Count != 1) return -1;   // handles only on a single element
            PointF[] hs = HandlePoints(_selected);
            for (int i = hs.Length - 1; i >= 0; i--)   // the rotate knob first
            {
                RectangleF h = HandleRect(hs[i]);
                h.Inflate(3f, 3f);
                if (h.Contains(p)) return i;
            }
            return -1;
        }

        /// <summary>"45°" pill next to the rotate knob while rotating.</summary>
        private void DrawAngleBadge(Graphics g, PointF knob, float degrees)
        {
            string text = degrees.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "°";
            SizeF size = g.MeasureString(text, Theme.Small);
            var box = new RectangleF(knob.X + 12f, knob.Y - size.Height / 2f - 3f, size.Width + 10f, size.Height + 6f);
            if (box.Right > Width - 4) box.X = knob.X - 12f - box.Width;
            using (GraphicsPath p = Theme.RoundRect(box, box.Height / 2f))
            using (var b = new SolidBrush(Theme.Accent))
                g.FillPath(b, p);
            using (var b = new SolidBrush(Color.White))
                g.DrawString(text, Theme.Small, b, box.X + 5f, box.Y + 3f);
        }

        /// <summary>Points the shape's top at the mouse. Shift = 15° steps; with Snap on, 0 / 90 / 180 / 270° pull within 3°.</summary>
        private void RotateTowards(Point p, bool steps)
        {
            var shape = _selected as ShapeElement;
            if (shape == null) return;
            PointF c = Centre(ToPx(shape.Bounds));
            float vx = p.X - c.X, vy = p.Y - c.Y;
            if (vx * vx + vy * vy < 9f) return;   // too close to the centre to tell a direction
            double deg = Math.Atan2(vx, -vy) * 180.0 / Math.PI;
            if (steps) deg = Math.Round(deg / 15.0) * 15.0;
            else
            {
                deg = Math.Round(deg);
                double right = Math.Round(deg / 90.0) * 90.0;
                if (_snap && Math.Abs(deg - right) <= 3.0) deg = right;
            }
            shape.Rotation = (float)deg;
        }

        /// <summary>Top-most visible, unlocked element under the point (a tiny element gets a few extra pixels).</summary>
        private CardElement ElementAt(Point p)
        {
            if (Side == null) return null;
            for (int i = Side.Elements.Count - 1; i >= 0; i--)
            {
                CardElement el = Side.Elements[i];
                if (!el.Visible || el.Locked) continue;
                RectangleF r = ToPx(el.Bounds);
                if (HitBox(el, p, Math.Max(0f, 6f - r.Width) / 2f + 1f, Math.Max(0f, 6f - r.Height) / 2f + 1f)) return el;
            }
            return null;
        }

        // ---- Mouse ----
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
            bool add = (ModifierKeys & (Keys.Control | Keys.Shift)) != 0;
            int handle = e.Button == MouseButtons.Left && !add ? HandleAt(e.Location) : -1;
            _moved = false;
            _startMm = ToMm(e.Location);

            if (handle < 0)
            {
                CardElement hit = ElementAt(e.Location);
                // Clicking inside a selected (maybe locked) element keeps the selection
                if (hit == null) hit = _sel.FindLast(s => HitBox(s, e.Location, 0f, 0f));

                if (e.Button == MouseButtons.Left && add)
                {
                    if (hit != null)
                    {
                        // Ctrl / Shift + click: add the element (with its group) to the selection, or take it out
                        var list = new List<CardElement>(_sel);
                        List<CardElement> unit = GroupOf(hit);
                        if (IsSelected(hit))
                        {
                            foreach (CardElement u in unit) list.Remove(u);
                            ChangeSelection(list, list.Contains(_selected) ? _selected : null);
                        }
                        else
                        {
                            foreach (CardElement u in unit) if (!list.Contains(u)) list.Add(u);
                            ChangeSelection(list, hit);
                        }
                    }
                    else StartBox(e.Location, true);
                    return;
                }

                if (hit == null)
                {
                    if (_sel.Count > 0) ChangeSelection(new List<CardElement>(), null);
                    if (e.Button == MouseButtons.Left) StartBox(e.Location, false);   // drag on empty card: select with a box
                    else if (e.Button == MouseButtons.Right) ContextMenuRequested?.Invoke(this, EventArgs.Empty);
                    return;
                }
                if (!IsSelected(hit)) ChangeSelection(GroupOf(hit), hit);   // a grouped element brings its whole group
                else if (hit != _selected) ChangeSelection(new List<CardElement>(_sel), hit);   // clicked one becomes the key element
            }

            if (e.Button == MouseButtons.Right)
            {
                ContextMenuRequested?.Invoke(this, EventArgs.Empty);
                return;
            }
            if (e.Button != MouseButtons.Left || _selected == null) return;

            if (handle >= 0)
            {
                if (_selected.Locked) return;
                _drag = handle == RotateHandle ? Drag.Rotate : Drag.Resize;
                _startBounds = _selected.Bounds;
            }
            else
            {
                // Move every selected, unlocked element together; snapping uses the box around all of them
                _moveStart.Clear();
                bool any = false;
                foreach (CardElement s in _sel)
                {
                    if (s.Locked) continue;
                    _moveStart.Add(new KeyValuePair<CardElement, PointF>(s, new PointF(s.X, s.Y)));
                    _startBounds = any ? RectangleF.Union(_startBounds, s.Bounds) : s.Bounds;
                    any = true;
                }
                if (!any) return;
                _drag = Drag.Move;
            }
            _handle = handle;
            Capture = true;
        }

        private void StartBox(Point at, bool add)
        {
            _drag = Drag.Box;
            _boxStart = _boxEnd = at;
            _boxAdd = add;
            Capture = true;
        }

        private Rectangle BoxRect()
        {
            return Rectangle.FromLTRB(Math.Min(_boxStart.X, _boxEnd.X), Math.Min(_boxStart.Y, _boxEnd.Y),
                                      Math.Max(_boxStart.X, _boxEnd.X), Math.Max(_boxStart.Y, _boxEnd.Y));
        }

        /// <summary>Visible, unlocked elements the selection box touches (bottom layer first).</summary>
        private List<CardElement> BoxHits()
        {
            var hits = new List<CardElement>();
            if (Side == null) return hits;
            Rectangle box = BoxRect();
            foreach (CardElement el in Side.Elements)
                if (el.Visible && !el.Locked && ToPx(CardDesignerForm.VisualBounds(el)).IntersectsWith(box)) hits.Add(el);
            return hits;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_drag == Drag.None)
            {
                int h = HandleAt(e.Location);
                Cursor = h == RotateHandle ? Cursors.Hand
                    : h >= 0 ? HandleCursor(h, AngleOf(_selected))
                    : ElementAt(e.Location) != null ? Cursors.SizeAll : Cursors.Default;
                CardElement hover = ElementAt(e.Location);
                if (hover != _hover) { _hover = hover; Invalidate(); }
                return;
            }

            PointF now = ToMm(e.Location);
            float dx = now.X - _startMm.X, dy = now.Y - _startMm.Y;
            if (!_moved && Math.Abs(dx) * PxPerMm < 2f && Math.Abs(dy) * PxPerMm < 2f) return;   // ignore click jitter
            _moved = true;
            bool shift = (ModifierKeys & Keys.Shift) != 0;

            if (_drag == Drag.Box)
            {
                _boxEnd = e.Location;
                Invalidate();
                return;
            }

            if (_drag == Drag.Move)
            {
                RectangleF moved = MoveRect(dx, dy);
                float mx = moved.X - _startBounds.X, my = moved.Y - _startBounds.Y;
                foreach (KeyValuePair<CardElement, PointF> s in _moveStart)
                {
                    s.Key.X = (float)Math.Round(s.Value.X + mx, 2);
                    s.Key.Y = (float)Math.Round(s.Value.Y + my, 2);
                }
                Invalidate();
                ElementMoving?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (_drag == Drag.Rotate)
            {
                RotateTowards(e.Location, shift);
                Invalidate();
                ElementMoving?.Invoke(this, EventArgs.Empty);
                return;
            }

            RectangleF r = ResizeTurned(dx, dy, shift);
            _selected.Bounds =new RectangleF((float)Math.Round(r.X, 2), (float)Math.Round(r.Y, 2), (float)Math.Round(r.Width, 2), (float)Math.Round(r.Height, 2));
            Invalidate();
            ElementMoving?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_drag == Drag.None) return;
            Drag was = _drag;
            _drag = Drag.None;
            Capture = false;
            _guideX = _guideY = null;
            _moveStart.Clear();
            Invalidate();
            if (was == Drag.Box)
            {
                if (!_moved) return;   // a plain click on the empty card only cleared the selection
                var list = _boxAdd ? new List<CardElement>(_sel) : new List<CardElement>();
                foreach (CardElement el in BoxHits())
                    foreach (CardElement u in GroupOf(el))   // touching one member picks the whole group
                        if (!list.Contains(u)) list.Add(u);
                ChangeSelection(list, _boxAdd ? _selected : null);
                return;
            }
            if (_moved) ElementMoved?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Double-click on a grouped element: pick it alone, to move or edit it inside its group.</summary>
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            CardElement hit = ElementAt(e.Location);
            if (hit == null || string.IsNullOrEmpty(hit.GroupId) || (_sel.Count == 1 && _sel[0] == hit)) return;
            _drag = Drag.None;   // the second press started a move of the whole group: drop it
            _moveStart.Clear();
            Capture = false;
            ChangeSelection(new List<CardElement> { hit }, hit);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != null) { _hover = null; Invalidate(); }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & ~Keys.Shift)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        /// <summary>Resize cursor of a handle, following the shape's rotation in 45° steps.</summary>
        private static Cursor HandleCursor(int h, float degrees)
        {
            switch (((h + (int)Math.Round(degrees / 45f)) % 8 + 8) % 8)
            {
                case 0: case 4: return Cursors.SizeNWSE;
                case 2: case 6: return Cursors.SizeNESW;
                case 1: case 5: return Cursors.SizeNS;
                default: return Cursors.SizeWE;
            }
        }

        // ---- Snapping ----
        private RectangleF MoveRect(float dx, float dy)
        {
            var r = new RectangleF(_startBounds.X + dx, _startBounds.Y + dy, _startBounds.Width, _startBounds.Height);
            _guideX = _guideY = null;
            if (!_snap) return r;

            float tol = 6f / PxPerMm;   // 6 px
            float W = CardWmm, H = CardHmm;
            float snapped;
            if (SnapEdges(r.X, r.Width, new[] { 0f, SafeMm, W / 2f, W - SafeMm, W }, tol, out snapped, out _guideX)) r.X = snapped;
            else r.X = Round(r.X);
            if (SnapEdges(r.Y, r.Height, new[] { 0f, SafeMm, H / 2f, H - SafeMm, H }, tol, out snapped, out _guideY)) r.Y = snapped;
            else r.Y = Round(r.Y);
            return r;
        }

        /// <summary>Snaps the start, centre or end of a span to the nearest target line within tol.</summary>
        private static bool SnapEdges(float start, float size, float[] targets, float tol, out float newStart, out float? guide)
        {
            newStart = start;
            guide = null;
            float best = tol;
            float[] offsets = { 0f, size / 2f, size };
            foreach (float t in targets)
                foreach (float o in offsets)
                {
                    float d = Math.Abs(start + o - t);
                    if (d < best) { best = d; newStart = t - o; guide = t; }
                }
            return guide.HasValue;
        }

        private float Round(float mm) { return _snap ? (float)Math.Round(mm / GridMm) * GridMm : mm; }

        /// <summary>
        /// Resize along the shape's own (turned) sides: the mouse move is turned back into the shape's frame,
        /// and the box is shifted so the opposite handle stays where it is on the card.
        /// </summary>
        private RectangleF ResizeTurned(float dx, float dy, bool keepRatio)
        {
            float a = AngleOf(_selected);
            if (a == 0f) return ResizeRect(dx, dy, keepRatio, true);
            PointF local = Turn(new PointF(dx, dy), PointF.Empty, -a);
            RectangleF n = ResizeRect(local.X, local.Y, keepRatio, false);   // the mm grid does not apply to turned sides
            PointF centre = Turn(Centre(n), Centre(_startBounds), a);
            return new RectangleF(centre.X - n.Width / 2f, centre.Y - n.Height / 2f, n.Width, n.Height);
        }

        private RectangleF ResizeRect(float dx, float dy, bool keepRatio, bool grid)
        {
            float l = _startBounds.Left, t = _startBounds.Top, r = _startBounds.Right, b = _startBounds.Bottom;
            bool left = _handle == 0 || _handle == 6 || _handle == 7;
            bool right = _handle == 2 || _handle == 3 || _handle == 4;
            bool top = _handle == 0 || _handle == 1 || _handle == 2;
            bool bottom = _handle == 4 || _handle == 5 || _handle == 6;
            if (left) l = grid ? Round(l + dx) : l + dx;
            if (right) r = grid ? Round(r + dx) : r + dx;
            if (top) t = grid ? Round(t + dy) : t + dy;
            if (bottom) b = grid ? Round(b + dy) : b + dy;

            const float min = 0.5f;
            if (r - l < min) { if (left) l = r - min; else r = l + min; }
            if (b - t < min) { if (top) t = b - min; else b = t + min; }

            bool corner = (left || right) && (top || bottom);
            if (keepRatio && corner && _startBounds.Height > 0f)
            {
                float ratio = _startBounds.Width / _startBounds.Height;
                float w = r - l, h = b - t;
                if (w / ratio > h) h = w / ratio; else w = h * ratio;
                if (left) l = r - w; else r = l + w;
                if (top) t = b - h; else b = t + h;
            }
            _guideX = _guideY = null;
            return RectangleF.FromLTRB(l, t, r, b);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _image != null) { _image.Dispose(); _image = null; }
            base.Dispose(disposing);
        }
    }

    internal enum AlignIcon
    {
        Left, CentreX, Right, Top, Middle, Bottom, DistributeH, DistributeV,
        SameWidth, SameHeight, SameSize, ToCard, CentreOnCardH, CentreOnCardV, Group, Ungroup
    }

    /// <summary>
    /// Alignment icons, drawn as vectors on a 16-unit grid so they stay sharp at any size: the accent line is the edge or centre
    /// things line up on, the bars are the elements. Vertical variants are the horizontal ones turned on their side.
    /// </summary>
    internal static class AlignIcons
    {
        private static readonly Dictionary<AlignIcon, Bitmap> MenuImages = new Dictionary<AlignIcon, Bitmap>();

        /// <summary>16 x 16 picture for a menu item (made once, kept for the session).</summary>
        public static Bitmap MenuImage(AlignIcon icon)
        {
            Bitmap bmp;
            if (MenuImages.TryGetValue(icon, out bmp)) return bmp;
            bmp = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                Draw(g, icon, new RectangleF(0f, 0f, 16f, 16f), Theme.Accent, Theme.TextSoft);
            }
            MenuImages[icon] = bmp;
            return bmp;
        }

        public static void Draw(Graphics g, AlignIcon icon, RectangleF box, Color line, Color bar)
        {
            float k = Math.Min(box.Width, box.Height) / 16f;
            float ox = box.X + (box.Width - 16f * k) / 2f, oy = box.Y + (box.Height - 16f * k) / 2f;
            bool turn = icon == AlignIcon.Top || icon == AlignIcon.Middle || icon == AlignIcon.Bottom ||
                        icon == AlignIcon.DistributeV || icon == AlignIcon.SameHeight || icon == AlignIcon.CentreOnCardV;

            // Grid units → pixels; "turn" swaps x and y, so one drawing serves both directions
            Func<float, float, PointF> P = (x, y) => turn ? new PointF(ox + y * k, oy + x * k) : new PointF(ox + x * k, oy + y * k);
            Func<float, float, float, float, RectangleF> R = (x, y, w, h) =>
            {
                PointF a = P(x, y), b = P(x + w, y + h);
                return RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            };

            using (var bars = new SolidBrush(bar))
            using (var pen = new Pen(line, Math.Max(1f, 1.5f * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var thin = new Pen(line, Math.Max(1f, 1.1f * k)))
            {
                Action<float, float, float, float> Bar = (x, y, w, h) =>
                {
                    using (GraphicsPath p = Theme.RoundRect(R(x, y, w, h), 1f * k)) g.FillPath(bars, p);
                };
                Action<float, float, float, float> Line = (x1, y1, x2, y2) => g.DrawLine(pen, P(x1, y1), P(x2, y2));

                switch (icon)
                {
                    case AlignIcon.Left:
                    case AlignIcon.Top:
                        Bar(3.5f, 3f, 10f, 3.5f);
                        Bar(3.5f, 9.5f, 6.5f, 3.5f);
                        Line(1.75f, 1f, 1.75f, 15f);
                        break;
                    case AlignIcon.Right:
                    case AlignIcon.Bottom:
                        Bar(2.5f, 3f, 10f, 3.5f);
                        Bar(6f, 9.5f, 6.5f, 3.5f);
                        Line(14.25f, 1f, 14.25f, 15f);
                        break;
                    case AlignIcon.CentreX:
                    case AlignIcon.Middle:
                        Bar(2f, 3f, 12f, 3.5f);
                        Bar(4.5f, 9.5f, 7f, 3.5f);
                        Line(8f, 1f, 8f, 15f);
                        break;
                    case AlignIcon.DistributeH:
                    case AlignIcon.DistributeV:
                        // Three elements with equal gaps between two edge lines
                        Bar(3.5f, 4.5f, 2.5f, 7f);
                        Bar(6.75f, 2.5f, 2.5f, 11f);
                        Bar(10f, 5.5f, 2.5f, 5f);
                        Line(1.25f, 1f, 1.25f, 15f);
                        Line(14.75f, 1f, 14.75f, 15f);
                        break;
                    case AlignIcon.SameWidth:
                    case AlignIcon.SameHeight:
                        // Two equal bars and a double arrow
                        Bar(2.5f, 1.5f, 11f, 3.5f);
                        Bar(2.5f, 11f, 11f, 3.5f);
                        Line(3f, 8f, 13f, 8f);
                        Line(3f, 8f, 5f, 6.5f); Line(3f, 8f, 5f, 9.5f);
                        Line(13f, 8f, 11f, 6.5f); Line(13f, 8f, 11f, 9.5f);
                        break;
                    case AlignIcon.SameSize:
                        Bar(6f, 6f, 8.5f, 8.5f);
                        using (GraphicsPath p = Theme.RoundRect(R(1.75f, 1.75f, 8.5f, 8.5f), 1f * k)) g.DrawPath(thin, p);
                        break;
                    case AlignIcon.ToCard:
                        using (GraphicsPath p = Theme.RoundRect(R(1f, 3f, 14f, 10f), 2f * k)) g.DrawPath(thin, p);
                        Bar(3f, 5f, 4.5f, 6f);
                        break;
                    case AlignIcon.Group:
                        // Two elements inside one dashed frame
                        using (var frame = new Pen(line, Math.Max(1f, 1.1f * k)) { DashStyle = DashStyle.Dash })
                        {
                            RectangleF f = R(1f, 1f, 14f, 14f);
                            g.DrawRectangle(frame, f.X, f.Y, f.Width, f.Height);
                        }
                        Bar(3.5f, 3.5f, 5f, 5f);
                        Bar(7.5f, 7.5f, 5f, 5f);
                        break;
                    case AlignIcon.Ungroup:
                        // The same two elements, each in a frame of its own
                        Bar(2.5f, 2.5f, 5f, 5f);
                        Bar(8.5f, 8.5f, 5f, 5f);
                        using (var frame = new Pen(line, Math.Max(1f, 1f * k)) { DashStyle = DashStyle.Dash })
                        {
                            RectangleF a = R(1f, 1f, 8f, 8f), b = R(7f, 7f, 8f, 8f);
                            g.DrawRectangle(frame, a.X, a.Y, a.Width, a.Height);
                            g.DrawRectangle(frame, b.X, b.Y, b.Width, b.Height);
                        }
                        break;
                    case AlignIcon.CentreOnCardH:
                    case AlignIcon.CentreOnCardV:
                        using (var card = new Pen(bar, Math.Max(1f, 1.1f * k)))
                        using (GraphicsPath p = Theme.RoundRect(R(1f, 3f, 14f, 10f), 2f * k)) g.DrawPath(card, p);
                        Bar(5.5f, 5.5f, 5f, 5f);
                        using (var dash = new Pen(line, Math.Max(1f, 1.1f * k)) { DashStyle = DashStyle.Dash })
                            g.DrawLine(dash, P(8f, 0.5f), P(8f, 15.5f));
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Row of alignment icon buttons above the properties: line up, distribute, and the "with the card" toggle.
    /// Each button knows from the selection size whether it can be used; hover shows its name.
    /// </summary>
    internal sealed class AlignBar : Control
    {
        private const float Cell = 30f, Gap = 2f, GroupGap = 12f;

        private sealed class Button
        {
            public AlignIcon Icon;
            public string Tip;
            public Action Click;
            public Func<int, bool> Usable;
            public Func<bool> Checked;
            public RectangleF Bounds;
        }

        private readonly List<Button> _buttons = new List<Button>();
        private readonly HashSet<int> _groupStarts = new HashSet<int>();
        private readonly ToolTip _tip = new ToolTip();
        private int _hover = -1, _count;

        public AlignBar()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
            BackColor = Theme.Surface;
            Height = 40;
            AccessibleRole = AccessibleRole.ToolBar;
            AccessibleName = "Align";
        }

        /// <summary>Number of selected elements; decides which buttons can be used.</summary>
        public int SelectionCount
        {
            get { return _count; }
            set { if (_count == value) return; _count = value; Invalidate(); }
        }

        public void Add(AlignIcon icon, string tip, Action click, Func<int, bool> usable, Func<bool> isChecked = null)
        {
            _buttons.Add(new Button { Icon = icon, Tip = tip, Click = click, Usable = usable, Checked = isChecked });
            Layout2();
        }

        /// <summary>The next button starts a new group (a little more space before it).</summary>
        public void AddGroupGap() { _groupStarts.Add(_buttons.Count); }

        private void Layout2()
        {
            float x = 0f, y = (Height - Cell) / 2f;
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_groupStarts.Contains(i) && i > 0) x += GroupGap - Gap;
                _buttons[i].Bounds = new RectangleF(x, y, Cell, Cell);
                x += Cell + Gap;
            }
            Invalidate();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Layout2(); }

        private bool Usable(Button b) { return Enabled && b.Usable(_count); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            Theme.HighQuality(g);
            for (int i = 0; i < _buttons.Count; i++)
            {
                Button b = _buttons[i];
                bool usable = Usable(b), on = b.Checked != null && b.Checked();
                if ((usable && i == _hover) || on)
                {
                    var r = RectangleF.Inflate(b.Bounds, -1f, -1f);
                    using (GraphicsPath p = Theme.RoundRect(r, 7))
                    {
                        using (var fill = new SolidBrush(on && i == _hover ? Theme.AccentSoftDown : Theme.AccentSoft)) g.FillPath(fill, p);
                        if (on) using (var pen = new Pen(Theme.AccentLight)) g.DrawPath(pen, p);
                    }
                }
                var icon = RectangleF.Inflate(b.Bounds, -6f, -6f);
                AlignIcons.Draw(g, b.Icon, icon, usable ? Theme.Accent : Theme.TextMuted, usable ? Theme.TextSoft : Theme.Border);
            }
        }

        private int ButtonAt(Point p)
        {
            for (int i = 0; i < _buttons.Count; i++) if (_buttons[i].Bounds.Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = ButtonAt(e.Location);
            if (i == _hover) return;
            _hover = i;
            Cursor = i >= 0 && Usable(_buttons[i]) ? Cursors.Hand : Cursors.Default;
            _tip.Hide(this);
            _tip.SetToolTip(this, i >= 0 ? Lang.T(_buttons[i].Tip) : null);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int i = ButtonAt(e.Location);
            if (i >= 0 && Usable(_buttons[i])) _buttons[i].Click();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }
    }
}
