using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Report menu → Card Stock (Ctrl+Shift+5): how many card lanyards, card holders, blank cards and back-printed cards are
    /// in stock, and how many cards are finished (front + back printed) and received by the students.
    ///
    /// Stock comes in with Add Stock…, blank cards become back-printed cards with Print Backs…, and Stock Count… sets an
    /// item to what was counted by hand; each is one line of the ledger (<see cref="CardStock"/>, card-stock.csv).
    /// A card received by a student is the Complete check of Report → Student Groups by File: ticking it opens
    /// <see cref="CardReceivedPrompt"/> to choose what the student received (the back-printed card, a lanyard, a holder),
    /// which is taken out of the stock; clearing the check puts it back.
    /// </summary>
    internal sealed class CardStockForm : ModalForm
    {
        private static readonly Color AppBack   = Theme.AppBack;
        private static readonly Color Surface   = Theme.Surface;
        private static readonly Color SurfaceAlt = Theme.SurfaceAlt;
        private static readonly Color GridLine  = Theme.GridLine;
        private static readonly Color Accent    = Theme.Accent;
        private static readonly Color AccentSoft = Theme.AccentSoft;
        private static readonly Color TextMain  = Theme.TextMain;
        private static readonly Color TextMuted = Theme.TextSoft;
        private static readonly Color Success   = Theme.Success;
        private static readonly Color Warning   = Theme.Warning;
        private static readonly Color Danger    = Theme.Danger;
        private static readonly Color BlueA  = Color.FromArgb(64, 132, 230),  BlueB  = Color.FromArgb(130, 190, 250);
        private static readonly Color SlateA = Color.FromArgb(96, 110, 140),  SlateB = Color.FromArgb(160, 175, 200);
        private static readonly Color AmberA = Color.FromArgb(230, 140, 40),  AmberB = Color.FromArgb(250, 200, 110);
        private static readonly Color GreenA = Color.FromArgb(34, 160, 100),  GreenB = Color.FromArgb(120, 210, 160);
        private static readonly Font BoldFont = new Font(CardFonts.UI, 9f, FontStyle.Bold);

        private List<StockEntry> _ledger = new List<StockEntry>();
        private Dictionary<string, ContactRecord> _contacts = new Dictionary<string, ContactRecord>(StringComparer.OrdinalIgnoreCase);
        private StockSummary _stock = new StockSummary();
        private string _error;   // a file could not be read

        private readonly StatCard _tileLanyard, _tileHolder, _tileBlank, _tileBack, _tileFinished;
        private readonly ComboBox _cboShow;   // 0 = every change, 1 = stock changes, 2 = cards received
        private readonly DataGridView _grid;
        private readonly Label _lblEmpty, _lblStatus;
        private readonly Button _btnDelete;

        public CardStockForm()
        {
            Text = "Card Stock";
            Subtitle = "Lanyards, holders and cards in stock, and the cards the students received";
            Glyph = Theme.IcoList;
            DimOwner = false;
            StartPosition = FormStartPosition.CenterParent;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1120, work.Width), Math.Min(720, work.Height));
            MinimumSize = new Size(Math.Min(860, work.Width), Math.Min(520, work.Height));
            BackColor = AppBack;
            KeyPreview = true;
            var tip = new ToolTip();

            // ---- Toolbar ----
            var toolbar = ModalUi.Toolbar();
            Button btnAdd = ModalUi.ToolButton("Add Stock…", (s, e) => Change(StockPrompt.Mode.Add));
            Button btnBacks = ModalUi.ToolButton("Print Backs…", (s, e) => Change(StockPrompt.Mode.PrintBacks));
            Button btnCount = ModalUi.ToolButton("Stock Count…", (s, e) => Change(StockPrompt.Mode.Count));
            Button btnRefresh = ModalUi.ToolButton("Refresh", (s, e) => Reload());
            _cboShow = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 4, 14, 0) };
            _cboShow.Items.AddRange(new object[] { "Every change", "Stock changes", "Cards received" });
            _cboShow.SelectedIndex = 0;
            _cboShow.SelectedIndexChanged += (s, e) => FillGrid();
            toolbar.Controls.Add(btnAdd);
            toolbar.Controls.Add(btnBacks);
            toolbar.Controls.Add(btnCount);
            toolbar.Controls.Add(btnRefresh);
            toolbar.Controls.Add(new Label { Text = "Show", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(12, 8, 0, 0) });
            toolbar.Controls.Add(_cboShow);
            tip.SetTip(btnAdd, "Lanyards, holders or blank cards received, or taken out when damaged or lost (Ctrl+N)");
            tip.SetTip(btnBacks, "Blank cards whose back was printed: they move from Blank cards to Back-printed cards (Ctrl+B)");
            tip.SetTip(btnCount, "Set an item to the number counted by hand (Ctrl+K)");
            tip.SetTip(btnRefresh, "Read the stock and the Complete checks again (F5)");

            // ---- Tiles ----
            _tileLanyard = new StatCard(CardStock.NameOf(StockItem.Lanyard), Theme.IcoList, Theme.VioletA, Theme.VioletB);
            _tileHolder = new StatCard(CardStock.NameOf(StockItem.Holder), Theme.IcoTemplate, BlueA, BlueB);
            _tileBlank = new StatCard(CardStock.NameOf(StockItem.Blank), Theme.IcoDocument, SlateA, SlateB);
            _tileBack = new StatCard(CardStock.NameOf(StockItem.BackPrinted), Theme.IcoPrint, AmberA, AmberB);
            _tileFinished = new StatCard("Finished cards", Theme.IcoCheck, GreenA, GreenB);
            var tiles = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 124, ColumnCount = 5, RowCount = 1, BackColor = AppBack, Padding = new Padding(4, 2, 4, 0)
            };
            for (int i = 0; i < 5; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            tiles.Controls.Add(_tileLanyard, 0, 0);
            tiles.Controls.Add(_tileHolder, 1, 0);
            tiles.Controls.Add(_tileBlank, 2, 0);
            tiles.Controls.Add(_tileBack, 3, 0);
            tiles.Controls.Add(_tileFinished, 4, 0);

            // ---- Ledger ----
            _grid = NewGrid();
            _grid.MultiSelect = false;
            _grid.CellFormatting += FormatCell;
            _grid.SelectionChanged += (s, e) => UpdateButtons();
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Date", Width = 160 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Item", HeaderText = "Stock item", Width = 300 });
            var change = new DataGridViewTextBoxColumn { Name = "Change", HeaderText = "In / out", Width = 90 };
            change.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns.Add(change);
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Note", HeaderText = "Note", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 160
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "User", HeaderText = "User", Width = 120 });
            foreach (DataGridViewColumn c in _grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            _lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextMuted, BackColor = Surface,
                Visible = false, UseMnemonic = false
            };
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
            host.Controls.Add(_grid);
            host.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 6, 16, 10), BackColor = AppBack };
            body.Controls.Add(host);
            body.Controls.Add(tiles);

            // ---- Status + footer ----
            _lblStatus = new Label { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblStatus);

            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnDelete = ModalUi.Button("Delete Change", PillKind.Secondary, (s, e) => DeleteSelected());
            footer.Controls.Add(btnClose);
            footer.Controls.Add(_btnDelete);   // right to left: Delete Change | Close
            tip.SetTip(_btnDelete, "Remove the selected change from the stock, e.g. one entered by mistake (Delete). " +
                                   "A card received is cleared with the Complete check in Student Groups by File.");

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(body);
            Controls.Add(toolbar);
            Controls.Add(_lblStatus);
            Controls.Add(footer);

            Reload();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_grid.Rows.Count > 0) _grid.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F5: Reload(); return true;
                case Keys.Escape: Close(); return true;
                case Keys.Control | Keys.N: Change(StockPrompt.Mode.Add); return true;
                case Keys.Control | Keys.B: Change(StockPrompt.Mode.PrintBacks); return true;
                case Keys.Control | Keys.K: Change(StockPrompt.Mode.Count); return true;
                case Keys.Delete:
                    if (_grid.Focused) { DeleteSelected(); return true; }
                    break;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ===================== Reading =====================
        private void Reload()
        {
            _error = null;
            try { _ledger = CardStock.Load(); }
            catch (Exception ex) when (IsFileError(ex))
            {
                _ledger = new List<StockEntry>();
                _error = Lang.F("Cannot read the stock list: {0}", ex.Message);
            }
            try { _contacts = ContactLog.Load(); }
            catch (Exception ex) when (IsFileError(ex))
            {
                _contacts = new Dictionary<string, ContactRecord>(StringComparer.OrdinalIgnoreCase);
                _error = (_error == null ? "" : _error + "   ·   ") + Lang.F("Cannot read the contact list: {0}", ex.Message);
            }
            _stock = CardStock.Summarize(_ledger, _contacts.Values);
            ShowTiles();
            FillGrid();
            UpdateStatus();
        }

        // ===================== View =====================
        private void ShowTiles()
        {
            SetTile(_tileLanyard, _stock.Lanyards, "in stock");
            SetTile(_tileHolder, _stock.Holders, "in stock");
            SetTile(_tileBlank, _stock.Blank, "not printed yet");
            SetTile(_tileBack, _stock.BackPrinted, "back printed, waiting for the front");
            SetTile(_tileFinished, _stock.Finished, "front + back, received by the student");
        }

        private static void SetTile(StatCard tile, int value, string caption)
        {
            tile.Value = value.ToString("N0");
            tile.Caption = value < 0 ? "below zero: check with Stock Count…" : caption;
        }

        /// <summary>One line of the grid: a change of the ledger (Tag = the <see cref="StockEntry"/>), or a card received.</summary>
        private sealed class Line
        {
            public DateTime At;
            public string Item, Note, User;
            public int Change;
            public StockEntry Entry;   // null for a card received (from the Complete check)
        }

        private List<Line> Lines()
        {
            var lines = new List<Line>();
            if (_cboShow.SelectedIndex != 2)
                lines.AddRange(_ledger.Select(e => new Line
                {
                    At = e.At, Item = Lang.T(CardStock.NameOf(e.Item)), Change = e.Change, Note = e.Note ?? "", User = e.User ?? "", Entry = e
                }));
            if (_cboShow.SelectedIndex != 1)
                lines.AddRange(_contacts.Values.Where(c => c.Complete).Select(c => new Line
                {
                    At = c.CompleteAt ?? DateTime.MinValue, Item = ReceivedText(c), Change = CardStock.ReceivedItems(c).Count > 0 ? -1 : 0,
                    Note = Lang.F("Received by {0}", c.StudentId), User = c.User ?? ""
                }));
            return lines.OrderByDescending(l => l.At).ToList();
        }

        /// <summary>"Card received: Back-printed cards + Card lanyards + …" for a student ticked Complete.</summary>
        internal static string ReceivedText(ContactRecord c)
        {
            List<StockItem> items = CardStock.ReceivedItems(c);
            return Lang.T("Card received") + ": " + (items.Count == 0 ? Lang.T("nothing from the stock")
                : string.Join(" + ", items.Select(i => Lang.T(CardStock.NameOf(i)))));
        }

        private void FillGrid()
        {
            StockEntry keep = SelectedEntry;
            _grid.Rows.Clear();
            List<Line> lines = Lines();
            int select = -1;
            foreach (Line l in lines)
            {
                string date = l.At == DateTime.MinValue ? "" : AppDate.FormatWithTime(l.At);
                string change = l.Change > 0 ? "+" + l.Change.ToString("N0") : l.Change.ToString("N0");
                int i = _grid.Rows.Add(date, l.Item, change, l.Note, l.User);
                _grid.Rows[i].Tag = l;
                if (l.Entry == null && l.Change != 0) _grid.Rows[i].Cells["Change"].ToolTipText = Lang.T("One of each item received");
                if (keep != null && ReferenceEquals(l.Entry, keep)) select = i;
            }
            if (select >= 0) _grid.CurrentCell = _grid.Rows[select].Cells[0];

            _lblEmpty.Visible = lines.Count == 0;
            _lblEmpty.Text = _cboShow.SelectedIndex == 2
                ? Lang.T("No student has received a card yet.\nTick Complete in Report → Student Groups by File when a student receives the card.")
                : Lang.T("No stock yet.\nClick Add Stock… to enter the lanyards, holders and blank cards you have.");
            UpdateButtons();
        }

        private void FormatCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            var l = _grid.Rows[e.RowIndex].Tag as Line;
            if (l == null) return;
            string col = _grid.Columns[e.ColumnIndex].Name;
            if (col == "Change") e.CellStyle.ForeColor = l.Change > 0 ? Success : l.Change < 0 ? Danger : TextMuted;
            else if (col == "Item" && l.Entry == null) e.CellStyle.ForeColor = Accent;
        }

        private void UpdateStatus()
        {
            var parts = new List<string>
            {
                Lang.T("A student ticked Complete in Student Groups by File takes a back-printed card, and the lanyard and holder chosen in the popup.")
            };
            var low = new List<string>();
            foreach (StockItem item in CardStock.Items)
                if (_stock.Of(item) < 0) low.Add(Lang.T(CardStock.NameOf(item)));
            string second = _error ?? (low.Count > 0
                ? Lang.F("Below zero: {0}. More cards were received than stocked: enter the stock with Add Stock… or Stock Count….",
                         string.Join(", ", low))
                : Lang.F("Stock file: {0}", CardStock.FilePath));
            _lblStatus.Text = string.Join("   ·   ", parts) + "\n" + second;
            _lblStatus.ForeColor = _error != null ? Danger : low.Count > 0 ? Warning : TextMuted;
        }

        private StockEntry SelectedEntry
        {
            get
            {
                var l = _grid.CurrentRow == null ? null : _grid.CurrentRow.Tag as Line;
                return l == null ? null : l.Entry;
            }
        }

        private void UpdateButtons()
        {
            _btnDelete.Enabled = SelectedEntry != null;
        }

        // ===================== Changes =====================
        private void Change(StockPrompt.Mode mode)
        {
            Reload();   // the stock may have changed in another window (Student Groups by File)
            if (_error != null)
            {
                AppDialog.Show(this, _error, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            List<StockEntry> entries = StockPrompt.Ask(this, mode, _stock);
            if (entries == null || entries.Count == 0) return;
            try { CardStock.Add(entries); }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(this, Lang.F("Could not save the stock list:\n\n{0}", ex.Message) + "\n\n" + CardStock.FilePath,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Reload();
            if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];   // newest first: the change just made
        }

        private void DeleteSelected()
        {
            StockEntry entry = SelectedEntry;
            if (entry == null) return;
            string what = Lang.T(CardStock.NameOf(entry.Item)) + "  " + (entry.Change > 0 ? "+" : "") + entry.Change.ToString("N0")
                        + "  (" + AppDate.FormatWithTime(entry.At) + ")";
            if (AppDialog.Show(this, Lang.F("Delete this change from the stock?\n\n{0}", what), Text, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                // Read the file again and remove the same line from it, so changes made meanwhile are kept.
                List<StockEntry> all = CardStock.Load();
                StockEntry same = all.FirstOrDefault(e => e.At == entry.At && e.Item == entry.Item && e.Change == entry.Change &&
                                                          (e.Note ?? "") == (entry.Note ?? "") && (e.User ?? "") == (entry.User ?? ""));
                if (same != null)
                {
                    all.Remove(same);
                    CardStock.Save(all);
                }
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                AppDialog.Show(this, Lang.F("Could not save the stock list:\n\n{0}", ex.Message) + "\n\n" + CardStock.FilePath,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            Reload();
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
                ColumnHeadersHeight = 34, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, ShowCellToolTips = true, StandardTab = true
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

        private static bool IsFileError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                   ex is ArgumentException || ex is NotSupportedException;
        }
    }

    /// <summary>Add Stock… / Print Backs… / Stock Count… of the Card Stock page: what changes, how many, and a note.</summary>
    internal sealed class StockPrompt : ModalForm
    {
        public enum Mode { Add, PrintBacks, Count }

        private readonly Mode _mode;
        private readonly StockSummary _stock;
        private readonly ComboBox _cboItem;      // Add, Count: the item
        private readonly ComboBox _cboWay;       // Add: 0 = received, 1 = taken out (damaged, lost…)
        private readonly NumericUpDown _numQty;
        private readonly TextBox _txtNote;
        private readonly Label _lblNow, _lblError;
        private List<StockEntry> _result;

        private StockPrompt(Mode mode, StockSummary stock)
        {
            _mode = mode;
            _stock = stock;
            Text = mode == Mode.Add ? "Add Stock" : mode == Mode.PrintBacks ? "Print Backs" : "Stock Count";
            Subtitle = mode == Mode.Add ? "Lanyards, holders or blank cards received, or taken out"
                     : mode == Mode.PrintBacks ? "Blank cards whose back was printed"
                     : "Set an item to the number counted by hand";
            Glyph = mode == Mode.PrintBacks ? Theme.IcoPrint : Theme.IcoList;
            Resizable = false;
            ClientSize = new Size(500, mode == Mode.PrintBacks ? 330 : mode == Mode.Add ? 420 : 380);

            var font = new Font(CardFonts.UI, 10.5f);
            _cboItem = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Font = font };
            foreach (StockItem item in CardStock.Items) _cboItem.Items.Add(CardStock.NameOf(item));
            _cboItem.SelectedIndex = 0;
            _cboItem.SelectedIndexChanged += (s, e) => { ShowNow(); _lblError.Text = ""; };

            _cboWay = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Font = font };
            _cboWay.Items.AddRange(new object[] { "Received: add to the stock", "Damaged or lost: take out of the stock" });
            _cboWay.SelectedIndex = 0;
            _cboWay.SelectedIndexChanged += (s, e) => _lblError.Text = "";

            _numQty = new NumericUpDown
            {
                Dock = DockStyle.Top, Font = font, Minimum = mode == Mode.Count ? 0 : 1, Maximum = 1000000, ThousandsSeparator = true,
                TextAlign = HorizontalAlignment.Right
            };
            _numQty.ValueChanged += (s, e) => _lblError.Text = "";
            _txtNote = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, Font = font, MaxLength = 200 };
            _lblNow = new Label
            {
                Dock = DockStyle.Top, Height = 28, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _lblError = new Label
            {
                Dock = DockStyle.Top, Height = 44, ForeColor = Theme.Danger, BackColor = Theme.Surface, UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            };

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 0), BackColor = Theme.Surface };
            // Docked to the top in reverse add order: the last added sits highest.
            body.Controls.Add(_lblError);
            body.Controls.Add(_txtNote);
            body.Controls.Add(Caption("Note (optional)"));
            body.Controls.Add(_lblNow);
            body.Controls.Add(_numQty);
            body.Controls.Add(Caption(mode == Mode.Count ? "Counted now" : mode == Mode.PrintBacks ? "Cards printed" : "How many"));
            if (mode == Mode.Add)
            {
                body.Controls.Add(Gap());
                body.Controls.Add(_cboWay);
                body.Controls.Add(Caption("What happened"));
            }
            if (mode != Mode.PrintBacks)
            {
                body.Controls.Add(Gap());
                body.Controls.Add(_cboItem);
                body.Controls.Add(Caption("Stock item"));
            }

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button(mode == Mode.Add ? "Save" : mode == Mode.PrintBacks ? "Save" : "Set Count", PillKind.Primary,
                (s, e) => TryAccept());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;
            ShowNow();
            if (mode == Mode.Count) _numQty.Value = Math.Max(0, Math.Min(_numQty.Maximum, _stock.Of(Item)));
        }

        private static Label Caption(string text)
        {
            return new Label
            {
                Dock = DockStyle.Top, Height = 24, Text = text, ForeColor = Theme.TextSoft, BackColor = Theme.Surface,
                TextAlign = ContentAlignment.BottomLeft
            };
        }

        private static Control Gap() { return new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Theme.Surface }; }

        private StockItem Item
        {
            get { return _mode == Mode.PrintBacks ? StockItem.Blank : CardStock.Items[Math.Max(0, _cboItem.SelectedIndex)]; }
        }

        private void ShowNow()
        {
            _lblNow.Text = _mode == Mode.PrintBacks
                ? Lang.F("In stock now: {0} blank card(s), {1} back-printed card(s)", _stock.Blank.ToString("N0"), _stock.BackPrinted.ToString("N0"))
                : Lang.F("In stock now: {0}", _stock.Of(Item).ToString("N0"));
            if (_mode == Mode.Count && IsHandleCreated) _numQty.Value = Math.Max(0, Math.Min(_numQty.Maximum, _stock.Of(Item)));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _numQty.Focus();
            _numQty.Select(0, _numQty.Text.Length);
        }

        private void TryAccept()
        {
            int qty = (int)_numQty.Value;
            string note = _txtNote.Text.Trim();
            string user = Environment.UserName;
            DateTime now = DateTime.Now;
            StockItem item = Item;
            int have = _stock.Of(item);
            string name = Lang.T(CardStock.NameOf(item));

            if (_mode == Mode.PrintBacks)
            {
                if (qty > _stock.Blank)
                {
                    Fail(Lang.F("Only {0} blank card(s) in stock: add the blank cards first (Add Stock…).", _stock.Blank.ToString("N0")));
                    return;
                }
                string text = note.Length > 0 ? note : Lang.T("Back printed");
                _result = new List<StockEntry>
                {
                    new StockEntry { At = now, Item = StockItem.Blank, Change = -qty, Note = text, User = user },
                    new StockEntry { At = now, Item = StockItem.BackPrinted, Change = qty, Note = text, User = user }
                };
            }
            else if (_mode == Mode.Count)
            {
                int delta = qty - have;
                if (delta == 0)
                {
                    Fail(Lang.F("{0}: the count is the same as the stock, nothing to change.", name));
                    return;
                }
                _result = new List<StockEntry>
                {
                    new StockEntry
                    {
                        At = now, Item = item, Change = delta, User = user,
                        Note = Lang.F("Stock count: {0}", qty.ToString("N0")) + (note.Length > 0 ? " · " + note : "")
                    }
                };
            }
            else
            {
                bool takeOut = _cboWay.SelectedIndex == 1;
                if (takeOut && qty > have)
                {
                    Fail(Lang.F("Only {0} in stock: {1}.", have.ToString("N0"), name));
                    return;
                }
                _result = new List<StockEntry>
                {
                    new StockEntry
                    {
                        At = now, Item = item, Change = takeOut ? -qty : qty, User = user,
                        Note = note.Length > 0 ? note : Lang.T(takeOut ? "Damaged or lost" : "Received")
                    }
                };
            }
            DialogResult = DialogResult.OK;
        }

        private void Fail(string text)
        {
            _lblError.Text = text;
            _numQty.Focus();
            _numQty.Select(0, _numQty.Text.Length);
        }

        /// <summary>The changes to add to the ledger, or null when cancelled.</summary>
        public static List<StockEntry> Ask(IWin32Window owner, Mode mode, StockSummary stock)
        {
            using (var form = new StockPrompt(mode, stock))
                return form.ShowDialog(owner) == DialogResult.OK ? form._result : null;
        }
    }

    /// <summary>
    /// Opens when a student is ticked Complete (Student Groups by File → student list): the stock entered in Card Stock, and
    /// what the student received with the card: a lanyard, a holder. The chosen items (and the back-printed card) are taken out of the
    /// stock for every student ticked; Cancel leaves the students not complete.
    /// </summary>
    internal sealed class CardReceivedPrompt : ModalForm
    {
        /// <summary>The last choice, offered again next time (while the app runs).</summary>
        private static List<StockItem> _lastChoice = new List<StockItem>(CardStock.ChoiceItems);

        private readonly int _students;
        private readonly StockSummary _stock;
        private readonly bool _hasStock;
        private readonly Dictionary<StockItem, CheckBox> _checks = new Dictionary<StockItem, CheckBox>();
        private readonly Dictionary<StockItem, Label> _counts = new Dictionary<StockItem, Label>();
        private readonly Label _lblNote;

        private CardReceivedPrompt(string who, int students, StockSummary stock, bool hasStock)
        {
            _students = students;
            _stock = stock;
            _hasStock = hasStock;
            Text = "Card Received";
            Subtitle = who;
            Glyph = Theme.IcoCheck;
            Resizable = false;
            ClientSize = new Size(540, 340);

            var intro = new Label
            {
                Dock = DockStyle.Top, Height = 46, ForeColor = Theme.TextMain, BackColor = Theme.Surface, UseMnemonic = false,
                Text = students == 1 ? "What did the student receive? It is taken out of the card stock."
                                     : Lang.F("What did each of the {0} students receive? It is taken out of the card stock.", students.ToString("N0"))
            };
            var header = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Theme.Surface };
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, Text = "Received", ForeColor = Theme.TextSoft, Font = Theme.SmallCaps, TextAlign = ContentAlignment.BottomLeft
            });
            header.Controls.Add(new Label
            {
                Dock = DockStyle.Right, Width = 220, Text = "In stock  →  after", ForeColor = Theme.TextSoft, Font = Theme.SmallCaps,
                TextAlign = ContentAlignment.BottomRight
            });

            var rows = new List<Control>();
            foreach (StockItem item in CardStock.ChoiceItems)
            {
                var row = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Surface };
                var check = new CheckBox
                {
                    Dock = DockStyle.Fill, Text = CardStock.NameOf(item), Checked = _lastChoice.Contains(item),
                    Font = new Font(CardFonts.UI, 10.5f), BackColor = Theme.Surface
                };
                check.CheckedChanged += (s, e) => ShowCounts();
                var count = new Label
                {
                    Dock = DockStyle.Right, Width = 220, TextAlign = ContentAlignment.MiddleRight, UseMnemonic = false,
                    Font = new Font(CardFonts.UI, 10.5f), BackColor = Theme.Surface
                };
                row.Controls.Add(check);
                row.Controls.Add(count);
                row.Paint += (s, e) =>
                {
                    using (var pen = new Pen(Theme.GridLine))
                        e.Graphics.DrawLine(pen, 0, row.Height - 1, row.Width, row.Height - 1);
                };
                _checks[item] = check;
                _counts[item] = count;
                rows.Add(row);
            }

            _lblNote = new Label
            {
                Dock = DockStyle.Top, Height = 58, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, UseMnemonic = false,
                Padding = new Padding(0, 8, 0, 0)
            };

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 14, 22, 0), BackColor = Theme.Surface };
            // Docked to the top in reverse add order: the last added sits highest.
            body.Controls.Add(_lblNote);
            for (int i = rows.Count - 1; i >= 0; i--) body.Controls.Add(rows[i]);
            body.Controls.Add(header);
            body.Controls.Add(intro);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Mark as Complete", PillKind.Primary, (s, e) => Accept());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;
            ShowCounts();
        }

        private List<StockItem> Chosen
        {
            get { return CardStock.ChoiceItems.Where(i => _checks[i].Checked).ToList(); }
        }

        /// <summary>"990  →  989" per item: the stock now, and after the chosen items are taken out.</summary>
        private void ShowCounts()
        {
            var below = new List<string>();
            foreach (StockItem item in CardStock.ChoiceItems)
            {
                int now = _stock.Of(item);
                bool taken = _checks[item].Checked;
                int after = taken ? now - _students : now;
                Label l = _counts[item];
                l.Text = taken ? now.ToString("N0") + "  →  " + after.ToString("N0") : now.ToString("N0");
                l.ForeColor = !taken ? Theme.TextSoft : after < 0 ? Theme.Danger : Theme.TextMain;
                if (taken && after < 0) below.Add(Lang.T(CardStock.NameOf(item)));
            }

            if (!_hasStock)
            {
                _lblNote.Text = Lang.T("No stock entered yet: enter it in Report → Card Stock… (the counts then start from there).");
                _lblNote.ForeColor = Theme.TextSoft;
            }
            else if (below.Count > 0)
            {
                _lblNote.Text = Lang.F("Not enough in stock: {0}. The student can still be marked complete; correct the stock in Report → Card Stock….",
                    string.Join(", ", below));
                _lblNote.ForeColor = Theme.Warning;
            }
            else if (Chosen.Count == 0)
            {
                _lblNote.Text = Lang.T("Nothing ticked: the student is marked complete, with no lanyard or holder taken out of the stock.");
                _lblNote.ForeColor = Theme.TextSoft;
            }
            else
            {
                _lblNote.Text = Lang.T("Clear the Complete check later to put these items back in the stock.");
                _lblNote.ForeColor = Theme.TextSoft;
            }
        }

        private void Accept()
        {
            _lastChoice = Chosen;
            DialogResult = DialogResult.OK;
        }

        /// <summary>
        /// Asks what <paramref name="students"/> student(s) received. Null when cancelled. The stock shown is read from
        /// card-stock.csv and <paramref name="contacts"/> (the Complete checks as they are now).
        /// </summary>
        public static List<StockItem> Ask(IWin32Window owner, string who, int students, IEnumerable<ContactRecord> contacts)
        {
            List<StockEntry> ledger;
            try { ledger = CardStock.Load(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                ledger = new List<StockEntry>();   // the stock cannot be read: still ask what was received
            }
            StockSummary stock = CardStock.Summarize(ledger, contacts);
            using (var form = new CardReceivedPrompt(who, students, stock, ledger.Count > 0))
                return form.ShowDialog(owner) == DialogResult.OK ? form.Chosen : null;
        }
    }
}
