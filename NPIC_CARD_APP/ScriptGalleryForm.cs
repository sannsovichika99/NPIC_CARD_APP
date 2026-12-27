using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>What the user did in the script cards.</summary>
    internal enum ScriptChoice
    {
        /// <summary>Closed without choosing.</summary>
        None,
        /// <summary>Clicked a card: use its SQL as the filter.</summary>
        Use,
        /// <summary>Edit in the SQL editor (a card's SQL, or "" for a new script).</summary>
        Edit,
        /// <summary>Turn the filter off.</summary>
        TurnOff
    }

    /// <summary>
    /// Data › SQL Scripts › Show as cards (Ctrl+Shift+K), and the PDF Designer's Data ▾ › SQL script cards: every saved
    /// script (<see cref="SqlScriptStore"/>) as a card with its topic, name, description, the SQL in colour and how many
    /// students it keeps on the data. Clicking a card uses the script; right-click edits, renames or deletes it. The
    /// counts are worked out one card at a time after the window opens, so it shows straight away on a long list.
    /// </summary>
    internal sealed class ScriptGalleryForm : ModalForm
    {
        private readonly IList<Student> _source;
        private readonly IList<SqlFilterColumn> _computed;
        private readonly string _inUse;               // normalized SQL of the filter in use, null = none
        private readonly Func<string, bool> _isColumn;
        private readonly FlowLayoutPanel _cards;
        private readonly TextBox _search;
        private readonly Label _lblEmpty;
        private readonly Label _hdrPinned, _hdrAll;   // ★ PINNED / ALL SCRIPTS, while something is pinned
        private readonly FlowLayoutPanel _chipBar;    // topic filter chips
        private const string AllTopics = "\u0001all", PinnedTopic = "\u0001pinned";
        private readonly HashSet<string> _topics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // selected; none = all
        private readonly Dictionary<string, KeyValuePair<int, string>> _counted =   // normalized SQL → count, error
            new Dictionary<string, KeyValuePair<int, string>>(StringComparer.Ordinal);
        private readonly Timer _countTimer = new Timer { Interval = 1 };
        private readonly Queue<ScriptCard> _toCount = new Queue<ScriptCard>();
        private readonly ToolTip _tip = new ToolTip { InitialDelay = 500, AutoPopDelay = 20000 };

        private ScriptChoice _choice;
        private string _chosenSql;

        private ScriptGalleryForm(bool global, IList<Student> source, IList<SqlFilterColumn> computed, string currentSql)
        {
            _source = source ?? new List<Student>();
            _computed = computed;
            _inUse = string.IsNullOrWhiteSpace(currentSql) ? null : SqlScript.Normalize(currentSql);
            var known = new HashSet<string>(StudentSqlFilter.DescribeColumns(_source, computed).Select(c => c.Name),
                StringComparer.OrdinalIgnoreCase);
            _isColumn = name =>
            {
                if (known.Contains(name)) return true;
                string column = StudentColumns.Find(name);
                return column != null && known.Contains(column);
            };

            Text = "SQL Scripts";
            Subtitle = _source.Count == 0   // English: the Subtitle setter translates (by template for the number)
                ? "Click a card to use the script · no student list loaded yet"
                : string.Format(global ? "Click a card to use the script for the whole app · {0} students loaded"
                                       : "Click a card to use the script in this design · {0} records", _source.Count.ToString("N0"));
            Glyph = Theme.IcoDatabase;
            DimOwner = global;   // from the PDF Designer, the designer already dims the main window
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1060, work.Width - 40), Math.Min(720, work.Height - 40));
            MinimumSize = new Size(720, 480);

            // ---- Top: search and the folder buttons ----
            var searchField = new SearchField(Theme.UiFont(9.75f)) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
            _search = searchField.Box;
            _search.TextChanged += (s, e) => ApplySearch();
            _search.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter)
                {
                    ScriptCard first = _cards.Controls.OfType<ScriptCard>().FirstOrDefault(c => c.Visible);
                    if (first != null) first.Focus();
                    e.SuppressKeyPress = true;
                }
            };
            _search.HandleCreated += (s, e) => CueBanner(_search, Lang.T("Search the scripts by name, description or SQL…"));
            Button samples = ModalUi.ToolButton("Add the sample scripts", (s, e) => AddSamples());
            Button folder = ModalUi.ToolButton("Folder", (s, e) => OpenFolder());
            _tip.SetTip(samples, "Put back the sample scripts that are missing (changed ones are kept)");
            _tip.SetTip(folder, "Open the folder of the scripts: one .sql file each, which can also be written in Notepad, copied or shared");
            foreach (Button b in new[] { samples, folder }) b.Margin = new Padding(6, 0, 0, 0);

            // ---- Topic chips: All · ★ Pinned · Print · Photo · … · My script (filled = selected; several can be) ----
            _chipBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                Margin = new Padding(0, 10, 0, 0), Padding = new Padding(0), BackColor = Theme.Surface
            };

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 2,
                Padding = new Padding(20, 12, 20, 4), BackColor = Theme.Surface
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.Controls.Add(searchField, 0, 0);
            top.Controls.Add(samples, 1, 0);
            top.Controls.Add(folder, 2, 0);
            top.Controls.Add(_chipBar, 0, 1);
            top.SetColumnSpan(_chipBar, 3);

            // ---- Body: the cards ----
            _cards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, BackColor = Theme.AppBack,
                Padding = new Padding(14, 12, 14, 14), Margin = new Padding(0)
            };
            _lblEmpty = new Label
            {
                AutoSize = true, ForeColor = Theme.TextMuted, Font = Theme.UiFont(9.75f), Visible = false,
                Margin = new Padding(8, 12, 0, 0), Text = "No script matches the search."
            };
            _hdrPinned = SectionHeader("★  PINNED", StarHeader);
            _hdrAll = SectionHeader("ALL SCRIPTS", Theme.TextSoft);
            _cards.ClientSizeChanged += (s, e) =>
            {
                // The headers follow the panel's width (also when the scroll bar comes or goes)
                _cards.SuspendLayout();
                SizeHeaders();
                _cards.ResumeLayout(true);
            };

            // ---- Footer ----
            var footer = ModalUi.Footer();
            Button close = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            Button write = ModalUi.Button("Write a new script…", PillKind.Primary, (s, e) => Choose(ScriptChoice.Edit, ""));
            footer.Controls.Add(write);
            footer.Controls.Add(close);
            if (_inUse != null)
            {
                Button off = ModalUi.Button(global ? "Turn off the SQL data filter" : "Turn off the SQL filter", PillKind.Secondary,
                    (s, e) => Choose(ScriptChoice.TurnOff, null));
                footer.Controls.Add(off);
            }
            CancelButton = close;

            Controls.Add(_cards);
            Controls.Add(top);
            Controls.Add(footer);

            _countTimer.Tick += (s, e) => CountNext();
            _scrollTimer.Tick += (s, e) => ScrollWhileDragging();
            FillCards(null);
        }

        /// <summary>
        /// Shows the cards. Returns what the user chose; <paramref name="sql"/> is the script to use or edit ("" = a new one).
        /// </summary>
        /// <param name="global">For the main window's SQL data filter (else the PDF Designer's SQL filter).</param>
        /// <param name="currentSql">The filter in use now (its card is marked), null when there is none.</param>
        public static ScriptChoice Ask(IWin32Window owner, bool global, IList<Student> source, IList<SqlFilterColumn> computed,
                                       string currentSql, out string sql)
        {
            using (var form = new ScriptGalleryForm(global, source, computed, currentSql))
            {
                form.ShowDialog(owner);
                sql = form._chosenSql;
                return form._choice;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _search.Focus();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _countTimer.Dispose();
                _scrollTimer.Dispose();
                _tip.Dispose();
            }
            base.Dispose(disposing);
        }

        // ===================== Cards =====================

        /// <summary>Reads the scripts folder again and makes a card for each script; <paramref name="focus"/> gets the focus.</summary>
        private void FillCards(string focus)
        {
            _countTimer.Stop();
            _toCount.Clear();
            _cards.SuspendLayout();
            foreach (ScriptCard c in _cards.Controls.OfType<ScriptCard>().ToList()) c.Dispose();   // the labels are kept
            _cards.Controls.Clear();

            // ★ PINNED: the pinned cards · ALL SCRIPTS: "+ new script", then the others (the headers only when something is pinned)
            List<SqlScript> scripts = SqlScriptStore.List();
            _cards.Controls.Add(_hdrPinned);
            ScriptCard focused = null;
            foreach (SqlScript script in scripts.Where(s => s.Pinned))
                focused = AddCard(script, focus) ?? focused;
            _cards.Controls.Add(_hdrAll);

            var newCard = new ScriptCard(null, null) { Margin = CardMargin() };
            newCard.Click += (s, e) => Choose(ScriptChoice.Edit, "");
            _tip.SetTip(newCard, "Write a new script in the SQL editor, then save it with Save as…");
            _cards.Controls.Add(newCard);
            foreach (SqlScript script in scripts.Where(s => !s.Pinned))
                focused = AddCard(script, focus) ?? focused;
            _cards.Controls.Add(_lblEmpty);
            BuildChips();
            _cards.ResumeLayout(true);
            ApplySearch();
            if (focused != null)
            {
                focused.Focus();
                _cards.ScrollControlIntoView(focused);
            }
            if (_toCount.Count > 0) _countTimer.Start();
        }

        private static readonly Color StarHeader = Theme.Dark ? Color.FromArgb(255, 200, 70) : Color.FromArgb(176, 120, 0);

        private Label SectionHeader(string text, Color color)
        {
            // As wide as the panel (see SizeHeaders) rather than a flow break: FlowLayoutPanel makes a row that ends in a
            // flow break as tall as the next card, which left a card-high gap under the header.
            int gap = (int)Math.Round(6 * DeviceDpi / 96f);
            return new Label
            {
                AutoSize = false, Text = text, ForeColor = color, Font = Theme.SmallCaps, Visible = false,
                Height = Theme.SmallCaps.Height + gap, TextAlign = ContentAlignment.BottomLeft, UseMnemonic = false,
                Margin = new Padding(gap, gap + 2, gap, 0)
            };
        }

        /// <summary>The section headers fill the width of the cards panel, so each is a row of its own.</summary>
        private void SizeHeaders()
        {
            int width = _cards.ClientSize.Width - _cards.Padding.Horizontal - _hdrPinned.Margin.Horizontal - 2;
            if (width < 50) return;
            _hdrPinned.Width = width;
            _hdrAll.Width = width;
        }

        /// <summary>Adds the card of <paramref name="script"/>; returns it when it is the one to focus.</summary>
        private ScriptCard AddCard(SqlScript script, string focus)
        {
            var card = new ScriptCard(script, _isColumn)
            {
                Margin = CardMargin(),
                InUse = _inUse != null && SqlScript.Normalize(script.Sql) == _inUse,
                NoData = _source.Count == 0
            };
            SqlScript chosen = script;
            card.Click += (s, e) =>
            {
                if (!DragJustEnded()) UseScript(chosen);   // the release at the end of a drag is not a click
            };
            card.MouseDown += OnCardMouseDown;
            card.MouseMove += OnCardMouseMove;
            card.MouseUp += OnCardMouseUp;
            card.MouseCaptureChanged += (s, e) => { if (_dragging) EndDrag(true); };   // Alt+Tab, a message box…
            card.MoveRequested += MoveCardByKey;
            card.PinToggled += TogglePin;
            card.EditRequested += c => BeginInvoke((Action)(() => EditScript(c.Script)));   // after the click: the cards are rebuilt
            card.TopicClicked += c => ShowOnlyTopic(c.Topic);
            card.ContextMenuStrip = CardMenu(card);
            _tip.SetToolTip(card, script.Sql + "\n\n" +
                Lang.T("Click to use this script · ✎ or F2 edits it · ☆ pins it to the top · drag to change the order · right-click for more"));
            _cards.Controls.Add(card);

            // The count: from the cache when this SQL was counted already (cards are rebuilt after a pin, a rename…)
            KeyValuePair<int, string> known;
            if (_source.Count == 0) { }
            else if (_counted.TryGetValue(SqlScript.Normalize(script.Sql), out known)) ShowCount(card, known.Key, known.Value);
            else _toCount.Enqueue(card);
            return focus != null && string.Equals(script.Name, focus, StringComparison.OrdinalIgnoreCase) ? card : null;
        }

        private void ShowCount(ScriptCard card, int count, string error)
        {
            card.SetCount(count, error);
            if (error != null) _tip.SetToolTip(card, card.Script.Sql + "\n\n✖ " + error);
        }

        /// <summary>
        /// ★ PINNED and ALL SCRIPTS headers, each on its own row, shown only while a pinned card is shown; the last pinned
        /// card ends its row so ALL SCRIPTS starts on a new one. Run after the cards, the search or the order change.
        /// </summary>
        private void ArrangeSections()
        {
            List<ScriptCard> all = _cards.Controls.OfType<ScriptCard>().ToList();
            ScriptCard lastPinned = all.LastOrDefault(c => c.Pinned && c.Visible);
            bool sections = lastPinned != null;
            _cards.SuspendLayout();
            _hdrPinned.Visible = sections;
            _hdrAll.Visible = sections && all.Any(c => !c.Pinned && c.Visible);
            // With how many scripts each part shows now: "★  PINNED   3"
            _hdrPinned.Text = Lang.T("★  PINNED") + "   " + all.Count(c => c.Pinned && c.Visible).ToString("N0");
            _hdrAll.Text = Lang.T("ALL SCRIPTS") + "   " + all.Count(c => !c.Pinned && c.Visible && c.Script != null).ToString("N0");
            SizeHeaders();
            // The full-width headers make their own rows; no flow breaks are needed (they would add a card-high gap)
            foreach (ScriptCard c in all) _cards.SetFlowBreak(c, false);
            _cards.ResumeLayout(true);
        }

        /// <summary>★ on a card (or right-click › Pin / Unpin): pinned cards move to the PINNED part at the top, everywhere.</summary>
        private void TogglePin(ScriptCard card)
        {
            if (card.Script == null) return;
            try
            {
                SqlScriptStore.SetPinned(card.Script.Name, !card.Pinned);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not save the pinned scripts:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            FillCards(card.Script.Name);
        }

        private Padding CardMargin()
        {
            int gap = (int)Math.Round(1 * DeviceDpi / 96f);   // + the room each card keeps around itself for its shadow
            return new Padding(gap, gap, gap, gap);
        }

        /// <summary>One card per timer tick: how many students the script keeps (or why it does not fit this data).</summary>
        private void CountNext()
        {
            while (_toCount.Count > 0)
            {
                ScriptCard card = _toCount.Dequeue();
                if (card.IsDisposed) continue;
                int count;
                string error = null;
                try
                {
                    count = StudentSqlFilter.Apply(card.Script.Sql, _source, _computed).Count;
                }
                catch (SqlFilterException ex)
                {
                    count = -1;
                    error = ex.Message;
                }
                _counted[SqlScript.Normalize(card.Script.Sql)] = new KeyValuePair<int, string>(count, error);
                ShowCount(card, count, error);
                return;   // the next one on the next tick: the window stays responsive
            }
            _countTimer.Stop();
        }

        /// <summary>
        /// Shows only the cards whose name, description or SQL contains every word of the search, and — when topic chips
        /// are selected — whose topic is one of them (or that are pinned, with ★ Pinned).
        /// </summary>
        private void ApplySearch()
        {
            string[] words = (_search.Text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            bool byTopic = _topics.Count > 0;
            int shown = 0;
            _cards.SuspendLayout();
            foreach (ScriptCard card in _cards.Controls.OfType<ScriptCard>())
            {
                if (card.Script == null)
                {
                    card.Visible = words.Length == 0 && !byTopic;   // the "new script" card: only when nothing is filtered
                    continue;
                }
                string hay = card.Script.Name + " " + card.Script.Description + " " + card.Script.Sql;
                bool match = words.All(w => hay.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0) &&
                             (!byTopic || _topics.Contains(card.Topic) || (card.Pinned && _topics.Contains(PinnedTopic)));
                card.Visible = match;
                if (match) shown++;
            }
            _lblEmpty.Text = Lang.T(byTopic && words.Length == 0 ? "No script has this topic." : "No script matches the search.");
            _lblEmpty.Visible = (words.Length > 0 || byTopic) && shown == 0;
            _cards.ResumeLayout(true);
            ArrangeSections();
        }

        /// <summary>
        /// The topic chips, from the scripts on the cards: All, ★ Pinned (when something is pinned), each topic by name
        /// with its number of scripts, then My script. Selected topics that no longer exist are dropped.
        /// </summary>
        private void BuildChips()
        {
            List<ScriptCard> cards = _cards.Controls.OfType<ScriptCard>().Where(c => c.Script != null).ToList();
            // Each topic as first written ("Print"), with its number of scripts
            var topics = new Dictionary<string, KeyValuePair<string, int>>(StringComparer.OrdinalIgnoreCase);
            foreach (ScriptCard c in cards)
            {
                KeyValuePair<string, int> t;
                topics[c.Topic] = topics.TryGetValue(c.Topic, out t)
                    ? new KeyValuePair<string, int>(t.Key, t.Value + 1)
                    : new KeyValuePair<string, int>(c.Topic == ScriptCard.MineTopic ? Lang.T("My script") : c.Topic, 1);
            }
            int pinned = cards.Count(c => c.Pinned);
            _topics.RemoveWhere(k => !(k == PinnedTopic ? pinned > 0 : topics.ContainsKey(k)));

            _chipBar.SuspendLayout();
            foreach (Control c in _chipBar.Controls.Cast<Control>().ToList()) c.Dispose();
            _chipBar.Controls.Clear();
            AddChip(AllTopics, Lang.T("All"), cards.Count, Theme.Accent, Theme.AccentSoft);
            if (pinned > 0)
                AddChip(PinnedTopic, "★ " + Lang.T("Pinned"), pinned, Theme.Dark ? Color.FromArgb(255, 200, 70) : Color.FromArgb(176, 120, 0),
                        Theme.Dark ? Color.FromArgb(72, 56, 20) : Color.FromArgb(255, 244, 214));
            foreach (KeyValuePair<string, KeyValuePair<string, int>> t in topics
                         .OrderBy(t => t.Key == ScriptCard.MineTopic ? 1 : 0)
                         .ThenBy(t => t.Value.Key, StringComparer.CurrentCultureIgnoreCase))
            {
                Color[] colors = ScriptCard.TopicColors(t.Key);
                AddChip(t.Key, t.Value.Key, t.Value.Value, colors[0], colors[1]);
            }
            _chipBar.ResumeLayout(true);
            UpdateChips();
        }

        private void AddChip(string key, string text, int count, Color fore, Color back)
        {
            var chip = new TopicChip(key, text, count, fore, back, key != AllTopics && key != PinnedTopic);
            chip.Click += (s, e) => ToggleTopic(key);
            _tip.SetToolTip(chip, key == AllTopics
                ? Lang.T("Show the scripts of every topic")
                : Lang.T("Show only the scripts of this topic; click more topics to add them"));
            _chipBar.Controls.Add(chip);
        }

        /// <summary>The chips look selected as <see cref="_topics"/> says; All is selected when no topic is.</summary>
        private void UpdateChips()
        {
            foreach (TopicChip chip in _chipBar.Controls.OfType<TopicChip>())
                chip.Selected = chip.Key == AllTopics ? _topics.Count == 0 : _topics.Contains(chip.Key);
        }

        /// <summary>A chip clicked: All clears the topics; another chip is added to or taken out of the selection.</summary>
        private void ToggleTopic(string key)
        {
            if (key == AllTopics) _topics.Clear();
            else if (!_topics.Remove(key)) _topics.Add(key);
            UpdateChips();
            ApplySearch();
            _cards.AutoScrollPosition = Point.Empty;
        }

        /// <summary>
        /// The topic chip on a card clicked: only that topic is shown; clicking it again (while it is the only one shown)
        /// shows every topic again.
        /// </summary>
        private void ShowOnlyTopic(string topic)
        {
            if (topic == null) return;
            bool only = _topics.Count == 1 && _topics.Contains(topic);
            _topics.Clear();
            if (!only) _topics.Add(topic);
            UpdateChips();
            ApplySearch();
            _cards.AutoScrollPosition = Point.Empty;
        }

        /// <summary>A menu command that rebuilds the cards runs after the menu has closed: its own menu is disposed with its card.</summary>
        private Action Later(Action action)
        {
            return () => BeginInvoke(action);
        }

        private ContextMenuStrip CardMenu(ScriptCard card)
        {
            SqlScript script = card.Script;
            ContextMenuStrip menu = ThemedMenu.Create();
            menu.Items.Add(ThemedMenu.Item(Lang.T("Use this script"), () => UseScript(script)));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Edit script…") + "\tF2", Later(() => EditScript(script))));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Edit in the SQL editor…"), () =>
            {
                SqlScript fresh = SqlScriptStore.Find(script.Name) ?? script;
                Choose(ScriptChoice.Edit, fresh.Sql);
            }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(ThemedMenu.Item(Lang.T(card.Pinned ? "★ Unpin" : "☆ Pin to the top"), Later(() => TogglePin(card))));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Move to the start"), () => MoveCardTo(card, 0)));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Move to the end"), () => MoveCardTo(card, int.MaxValue)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(ThemedMenu.Item(Lang.T("Rename…"), Later(() => RenameScript(script))));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Delete"), Later(() => DeleteScript(script))));
            return menu;
        }

        // ===================== Order: drag and drop, Ctrl+arrows, Move to… =====================

        private ScriptCard _dragCard;          // the card pressed with the left button (a drag once it moves far enough)
        private Point _dragStart;              // where it was pressed, on the screen
        private int _dragFrom;                 // its place before the drag (Esc puts it back)
        private bool _dragging;
        private DateTime _dragEnded = DateTime.MinValue;
        private readonly Timer _scrollTimer = new Timer { Interval = 30 };   // scrolls while dragging near the top / bottom

        private void OnCardMouseDown(object sender, MouseEventArgs e)
        {
            var card = (ScriptCard)sender;
            if (e.Button != MouseButtons.Left || card.Script == null || card.HitControl(e.Location)) return;   // star / topic chip
            _dragCard = card;
            _dragStart = Control.MousePosition;
            _dragFrom = _cards.Controls.GetChildIndex(card);
        }

        private void OnCardMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragCard == null || (Control.MouseButtons & MouseButtons.Left) == 0) return;
            Point now = Control.MousePosition;
            if (!_dragging)
            {
                Size slop = SystemInformation.DragSize;
                if (Math.Abs(now.X - _dragStart.X) <= slop.Width && Math.Abs(now.Y - _dragStart.Y) <= slop.Height) return;
                _dragging = true;
                _dragCard.Dragging = true;
                _tip.Hide(_dragCard);
                _scrollTimer.Start();
            }
            DragTo(now);
        }

        private void OnCardMouseUp(object sender, MouseEventArgs e)
        {
            if (_dragging) EndDrag(true);
            _dragCard = null;
        }

        /// <summary>
        /// The dragged card takes the place of the card under the mouse; the others move up or down one place. Only within
        /// its own part: a pinned card among the pinned ones, the others among the others (the ★ moves a card between them).
        /// </summary>
        private void DragTo(Point screen)
        {
            if (_dragCard == null) return;
            Point at = _cards.PointToClient(screen);
            ScriptCard target = _cards.Controls.OfType<ScriptCard>()
                .FirstOrDefault(c => c != _dragCard && c.Visible && c.Script != null && c.Pinned == _dragCard.Pinned && c.Bounds.Contains(at));
            if (target == null) return;   // over a gap, the "new script" card, the other part or outside: stay
            MoveCard(_dragCard, _cards.Controls.GetChildIndex(target));
        }

        /// <summary>Puts the card at that index of the cards panel and lays out the parts again.</summary>
        private void MoveCard(ScriptCard card, int index)
        {
            if (index == _cards.Controls.GetChildIndex(card)) return;
            _cards.SuspendLayout();
            _cards.Controls.SetChildIndex(card, index);
            _cards.ResumeLayout(false);
            ArrangeSections();   // the last pinned card may have changed
        }

        /// <summary>Near the top or bottom edge of the cards while dragging: scroll, faster the closer to the edge.</summary>
        private void ScrollWhileDragging()
        {
            if (!_dragging) { _scrollTimer.Stop(); return; }
            Point at = _cards.PointToClient(Control.MousePosition);
            int edge = (int)Math.Round(56 * DeviceDpi / 96f);
            int delta = at.Y < edge ? -(edge - Math.Max(0, at.Y))
                      : at.Y > _cards.ClientSize.Height - edge ? edge - Math.Max(0, _cards.ClientSize.Height - at.Y) : 0;
            if (delta == 0) return;
            int y = Math.Max(0, -_cards.AutoScrollPosition.Y + delta / 2);
            _cards.AutoScrollPosition = new Point(0, y);
            DragTo(Control.MousePosition);
        }

        /// <summary>Ends a drag: the new order is saved (<paramref name="keep"/>), or the card goes back to its place (Esc).</summary>
        private void EndDrag(bool keep)
        {
            if (!_dragging) return;
            _dragging = false;
            _scrollTimer.Stop();
            _dragEnded = DateTime.UtcNow;
            ScriptCard card = _dragCard;
            _dragCard = null;
            if (card == null || card.IsDisposed) return;
            card.Dragging = false;
            if (!keep) MoveCard(card, _dragFrom);
            if (keep && _cards.Controls.GetChildIndex(card) != _dragFrom) SaveOrder();
            card.Focus();
        }

        /// <summary>True right after a drag: the button release that ends it must not use the script.</summary>
        private bool DragJustEnded()
        {
            return _dragging || (DateTime.UtcNow - _dragEnded).TotalMilliseconds < 400;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_dragging && keyData == Keys.Escape)
            {
                EndDrag(false);   // Esc while dragging puts the card back (rather than closing the window)
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Ctrl+← → one place, Ctrl+↑ ↓ one row (among the cards shown).</summary>
        private void MoveCardByKey(ScriptCard card, bool forward, bool row)
        {
            List<ScriptCard> shown = _cards.Controls.OfType<ScriptCard>()
                .Where(c => c.Visible && c.Script != null && c.Pinned == card.Pinned).ToList();   // within its own part
            int i = shown.IndexOf(card);
            if (i < 0) return;
            int perRow = Math.Max(1, _cards.Controls.OfType<ScriptCard>().Count(c => c.Visible && c.Top == card.Top));
            int to = Math.Max(0, Math.Min(shown.Count - 1, i + (forward ? 1 : -1) * (row ? perRow : 1)));
            if (to == i) return;
            MoveCard(card, _cards.Controls.GetChildIndex(shown[to]));
            SaveOrder();
            card.Focus();
            _cards.ScrollControlIntoView(card);
        }

        /// <summary>Right-click › Move to the start (0) / Move to the end (int.MaxValue).</summary>
        private void MoveCardTo(ScriptCard card, int place)
        {
            List<ScriptCard> scripts = _cards.Controls.OfType<ScriptCard>().Where(c => c.Script != null && c.Pinned == card.Pinned).ToList();
            if (scripts.Count < 2) return;
            ScriptCard target = place <= 0 ? scripts[0] : scripts[scripts.Count - 1];   // the start / end of its own part
            if (target == card) return;
            MoveCard(card, _cards.Controls.GetChildIndex(target));
            SaveOrder();
            card.Focus();
            _cards.ScrollControlIntoView(card);
        }

        /// <summary>The order of the cards now, saved for every list of scripts (cards, menus, My scripts).</summary>
        private void SaveOrder()
        {
            try
            {
                SqlScriptStore.SaveOrder(_cards.Controls.OfType<ScriptCard>().Where(c => c.Script != null).Select(c => c.Script.Name));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not save the order of the scripts:") + "\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ===================== Actions =====================

        private void Choose(ScriptChoice choice, string sql)
        {
            _choice = choice;
            _chosenSql = sql;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Click on a card: the script as it is in its file now (it may have been edited in Notepad meanwhile).</summary>
        private void UseScript(SqlScript script)
        {
            SqlScript fresh = SqlScriptStore.Find(script.Name) ?? script;
            if (string.IsNullOrWhiteSpace(SqlScript.Normalize(fresh.Sql)))
            {
                AppDialog.Show(this, Lang.F("The script \"{0}\" has no SQL yet. Right-click it and choose Edit in the SQL editor….", fresh.Name),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Choose(ScriptChoice.Use, fresh.Sql);
        }

        /// <summary>
        /// ✎ on a card, F2 or right-click › Edit script…: its name, description and SQL in <see cref="ScriptEditForm"/>,
        /// saved back to its own file. Save and use also makes it the filter (and closes the cards).
        /// </summary>
        private void EditScript(SqlScript script)
        {
            if (script == null || IsDisposed) return;
            SqlScript fresh = SqlScriptStore.Find(script.Name);   // as it is in its file now (Notepad may have changed it)
            if (fresh == null)
            {
                AppDialog.Show(this, Lang.F("The script \"{0}\" is no longer in the scripts folder.", script.Name), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                FillCards(null);
                return;
            }
            bool use;
            SqlScript saved = ScriptEditForm.Ask(this, fresh, _source, _computed, _isColumn, out use);
            if (saved == null) return;
            if (use)
            {
                Choose(ScriptChoice.Use, saved.Sql);
                return;
            }
            FillCards(saved.Name);
        }

        private void RenameScript(SqlScript script)
        {
            string name = DesignNamePrompt.Ask(this, "Rename script", "A new name for this script", script.Name);
            string clean = SqlScriptStore.CleanName(name);
            if (clean == null) return;
            try
            {
                if (!SqlScriptStore.Rename(script.Name, clean))
                {
                    AppDialog.Show(this, Lang.F("A script called \"{0}\" already exists. Choose another name.", clean), Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not rename the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            FillCards(clean);
        }

        private void DeleteScript(SqlScript script)
        {
            if (AppDialog.Show(this, Lang.F("Delete the script \"{0}\"?", script.Name) + "\n\n" + script.OneLine(200), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                SqlScriptStore.Delete(script.Name);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not delete the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            FillCards(null);
        }

        private void AddSamples()
        {
            int written;
            try
            {
                written = SqlScriptSamples.InstallMissing();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (written == 0)
                AppDialog.Show(this, Lang.F("All {0} sample scripts are already in Data › SQL Scripts.", SqlScriptSamples.Count), Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            FillCards(null);
        }

        private void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(SqlScriptStore.Folder);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + SqlScriptStore.Folder + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// Back in the app from Explorer / Notepad (WM_ACTIVATEAPP): scripts may have been added or changed there, so the
        /// cards are read again. Not on every activation: closing a question of a card's own menu must not rebuild the
        /// cards while that menu command is still running.
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            const int WM_ACTIVATEAPP = 0x001C;
            if (m.Msg != WM_ACTIVATEAPP || m.WParam == IntPtr.Zero || !IsHandleCreated || IsDisposed) return;
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed || !Visible) return;
                ScriptCard focused = ActiveControl as ScriptCard;
                FillCards(focused != null && focused.Script != null ? focused.Script.Name : null);
            }));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void CueBanner(TextBox box, string text)
        {
            SendMessage(box.Handle, 0x1501, (IntPtr)1, text);   // EM_SETCUEBANNER
        }
    }

    /// <summary>
    /// One script as a card: a coloured topic chip ("Print", "Photo"… from "Print – Ready to print"), the name, the
    /// description, the SQL in colour and the number of students it keeps. Click, Enter or Space uses it. Without a script
    /// it is the dashed "+ Write a new script" card.
    /// </summary>
    internal sealed class ScriptCard : Control
    {
        private static readonly Font TitleFont = Theme.UiFont(10.5f, true);
        private static readonly Font TextFont = Theme.UiFont(8.75f);
        private static readonly Font ChipFont = Theme.UiFont(7.75f, true);
        private static readonly Font CodeFont = new Font("Consolas", 8.75f);
        private static readonly Font CodeBold = new Font("Consolas", 8.75f, FontStyle.Bold);
        private static readonly Font CodeItalic = new Font("Consolas", 8.75f, FontStyle.Italic);
        private static readonly Font PlusFont = Theme.UiFont(22f);
        private static readonly Font CountFont = Theme.UiFont(8.75f, true);
        private static readonly Font StarFont = new Font("Segoe UI Symbol", 13f);
        private static readonly Color StarGold = Theme.Dark ? Color.FromArgb(255, 200, 70) : Color.FromArgb(214, 150, 0);

        private readonly float _scale = DeviceDpiScale();
        private bool _starHover, _downOnStar;

        /// <summary>Pinned as a favourite: a gold ★ in the corner, and the card sits in the PINNED part at the top.</summary>
        public bool Pinned { get { return Script != null && Script.Pinned; } }

        /// <summary>A click on the star: pin or unpin the script (it is not used).</summary>
        public event Action<ScriptCard> PinToggled;

        /// <summary>The card itself, inside the control: the room around it is for its shadow and the focus ring.</summary>
        private Rectangle CardBox
        {
            get
            {
                int side = (int)(5 * _scale), top = (int)(3 * _scale), bottom = (int)(7 * _scale);
                return new Rectangle(side, top, Width - 2 * side - 1, Height - top - bottom - 1);
            }
        }

        /// <summary>The star in the top-right corner (a little larger than drawn, to be easy to hit).</summary>
        private Rectangle StarRect
        {
            get
            {
                Rectangle card = CardBox;
                int size = (int)(28 * _scale);
                return new Rectangle(card.Right - (int)(8 * _scale) - size, card.Top + (int)(10 * _scale), size, size);
            }
        }

        /// <summary>The ✎ edit button, left of the star (shown while the mouse is over the card or it has the focus).</summary>
        private Rectangle EditRect
        {
            get
            {
                Rectangle star = StarRect;
                return new Rectangle(star.Left - star.Width, star.Top, star.Width, star.Height);
            }
        }

        /// <summary>The ✎ clicked, or F2: edit the script's name, description and SQL.</summary>
        public event Action<ScriptCard> EditRequested;

        private bool _editHover, _downOnEdit;

        /// <summary>True when <paramref name="point"/> is on the ✎: a press there neither drags nor uses the card.</summary>
        public bool HitEdit(Point point)
        {
            return Script != null && EditRequested != null && EditRect.Contains(point);
        }

        /// <summary>True when <paramref name="point"/> (card coordinates) is on the star: a press there neither drags nor uses the card.</summary>
        public bool HitStar(Point point)
        {
            return Script != null && StarRect.Contains(point);
        }

        /// <summary>Topic key of a script without "Topic – " in its name (the user's own): shown as "My script".</summary>
        public const string MineTopic = "\u0001mine";

        /// <summary>The script's topic: "Print" for "Print – Ready to print", <see cref="MineTopic"/> without one; null for the new card.</summary>
        public string Topic { get { return Script == null ? null : _group ?? MineTopic; } }

        private bool _downOnChip, _chipHover;

        /// <summary>The topic chip's text: the topic, or "My script".</summary>
        private string ChipText { get { return _group ?? Lang.T("My script"); } }

        /// <summary>The topic chip in the top-left corner (worked out, not taken from the last paint, so it is right before one).</summary>
        private Rectangle ChipRect
        {
            get
            {
                if (Script == null) return Rectangle.Empty;
                Rectangle card = CardBox;
                int chipH = (int)(20 * _scale);
                int chipW = TextRenderer.MeasureText(ChipText, ChipFont, Size.Empty, TextFormatFlags.NoPadding).Width + (int)(16 * _scale);
                return new Rectangle(card.Left + (int)(18 * _scale), card.Top + (int)(14 * _scale), Math.Min(chipW, card.Width / 2), chipH);
            }
        }

        /// <summary>A click on the card's topic chip: show only the scripts of that topic (the script is not used).</summary>
        public event Action<ScriptCard> TopicClicked;

        /// <summary>True when <paramref name="point"/> is on the topic chip: a press there neither drags nor uses the card.</summary>
        public bool HitChip(Point point)
        {
            return Script != null && TopicClicked != null && ChipRect.Contains(point);
        }

        /// <summary>A press on the star, the ✎ or the topic chip: no drag starts from it.</summary>
        public bool HitControl(Point point)
        {
            return HitStar(point) || HitChip(point) || HitEdit(point);
        }

        private const TextFormatFlags Line = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                                             TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        private readonly Func<string, bool> _isColumn;
        private readonly string _group, _title;
        private bool _hover;
        private int? _count;          // null = not counted yet, -1 = the SQL does not fit the data
        private string _error;

        public ScriptCard(SqlScript script, Func<string, bool> isColumn)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            Script = script;
            _isColumn = isColumn;
            Cursor = Cursors.Hand;
            TabStop = true;
            BackColor = Color.Transparent;
            float s = DeviceDpiScale();
            // A 300 × 202 card (room for 2 lines of SQL under a Khmer description) and the room for its shadow
            Size = new Size((int)Math.Round(310 * s), (int)Math.Round(212 * s));
            if (script != null) SplitName(script.Name, out _group, out _title);
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = script == null ? Lang.T("Write a new script") : script.Name;
        }

        /// <summary>The script (null = the "new script" card).</summary>
        public SqlScript Script { get; private set; }

        /// <summary>The filter in use now is this script.</summary>
        public bool InUse { get; set; }

        /// <summary>No student list is loaded: no count to show.</summary>
        public bool NoData { get; set; }

        private bool _dragging;

        /// <summary>The card is being dragged to another place: drawn lifted (soft accent, dashed accent edge).</summary>
        public bool Dragging
        {
            get { return _dragging; }
            set
            {
                if (_dragging == value) return;
                _dragging = value;
                Cursor = value ? Cursors.SizeAll : Cursors.Hand;
                Invalidate();
            }
        }

        /// <summary>Ctrl+arrow key: move this card one place (left / right) or one row (up / down). forward = right / down.</summary>
        public event Action<ScriptCard, bool, bool> MoveRequested;

        public void SetCount(int count, string error)
        {
            _count = count;
            _error = error;
            Invalidate();
        }

        /// <summary>Screen scale (1 = 96 dpi), read without creating this control's window.</summary>
        private static float DeviceDpiScale()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && ContextMenuStrip != null) ContextMenuStrip.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>"Print – Ready to print" → "Print" + "Ready to print"; a name without " – " is one of the user's own.</summary>
        private static void SplitName(string name, out string group, out string title)
        {
            Match m = Regex.Match(name ?? "", @"^\s*(.+?)\s+[–—-]\s+(.+)$");
            if (m.Success)
            {
                group = m.Groups[1].Value.Trim();
                title = m.Groups[2].Value.Trim();
            }
            else
            {
                group = null;
                title = (name ?? "").Trim();
            }
        }

        // ---- Topic chip colours (fore, back), light and dark ----
        private static readonly Color[][] ChipColors =
        {
            Pair(0, 84, 196, 225, 236, 252, 130, 180, 255, 30, 45, 75),      // blue
            Pair(0, 122, 138, 220, 243, 245, 94, 210, 222, 20, 55, 60),      // teal
            Pair(176, 96, 0, 255, 240, 220, 240, 165, 70, 72, 52, 24),       // orange
            Pair(190, 40, 110, 252, 228, 240, 255, 140, 190, 75, 30, 50),    // pink
            Pair(120, 60, 200, 238, 230, 252, 190, 160, 255, 50, 38, 80),    // violet
            Pair(16, 128, 70, 222, 245, 232, 120, 214, 150, 24, 60, 40),     // green
            Pair(80, 90, 120, 232, 234, 242, 170, 175, 200, 45, 48, 64)      // slate
        };

        private static readonly Dictionary<string, int> KnownGroups = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Print", 0 }, { "Photo", 1 }, { "Fee", 2 }, { "Gender", 3 }, { "Faculty", 4 }, { "Generation", 5 },
            { "Batch", 6 }, { "Name", 1 }, { "Date", 2 }, { "ID", 6 }, { "RFID", 5 }
        };

        private static Color[] Pair(int lr, int lg, int lb, int lbr, int lbg, int lbb, int dr, int dg, int db, int dbr, int dbg, int dbb)
        {
            return Theme.Dark
                ? new[] { Color.FromArgb(dr, dg, db), Color.FromArgb(dbr, dbg, dbb) }
                : new[] { Color.FromArgb(lr, lg, lb), Color.FromArgb(lbr, lbg, lbb) };
        }

        /// <summary>Text and fill colour of a topic (the same on the cards and the topic filter chips).</summary>
        public static Color[] TopicColors(string topic)
        {
            if (topic == null || topic == MineTopic) return new[] { Theme.Accent, Theme.AccentSoft };
            return ChipColorsFor(topic);
        }

        private static Color[] ChipColorsFor(string group)
        {
            int i;
            if (!KnownGroups.TryGetValue(group, out i))
            {
                int hash = 0;
                foreach (char c in group.ToUpperInvariant()) hash = hash * 31 + c;
                i = (hash & 0x7fffffff) % ChipColors.Length;
            }
            return ChipColors[i];
        }

        // ===================== Input =====================

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _starHover = false; _editHover = false; _chipHover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _downOnStar = e.Button == MouseButtons.Left && HitStar(e.Location);
            _downOnChip = e.Button == MouseButtons.Left && HitChip(e.Location);
            _downOnEdit = e.Button == MouseButtons.Left && HitEdit(e.Location);
            Focus();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = HitStar(e.Location);
            if (over != _starHover)
            {
                _starHover = over;
                Invalidate(StarRect);
            }
            bool onEdit = HitEdit(e.Location);
            if (onEdit != _editHover)
            {
                _editHover = onEdit;
                Invalidate(EditRect);
            }
            bool onChip = HitChip(e.Location);
            if (onChip != _chipHover)
            {
                _chipHover = onChip;
                Invalidate(Rectangle.Inflate(ChipRect, 2, 2));
            }
            base.OnMouseMove(e);
        }

        /// <summary>Only a left click uses the card (the right button opens its menu); a click on the star pins it instead.</summary>
        protected override void OnClick(EventArgs e)
        {
            var me = e as MouseEventArgs;
            if (me != null && me.Button != MouseButtons.Left) return;
            if (me != null && _downOnStar)
            {
                _downOnStar = false;
                if (HitStar(me.Location) && PinToggled != null) PinToggled(this);
                return;
            }
            if (me != null && _downOnEdit)
            {
                _downOnEdit = false;
                if (HitEdit(me.Location)) EditRequested(this);
                return;
            }
            if (me != null && _downOnChip)
            {
                _downOnChip = false;
                if (HitChip(me.Location)) TopicClicked(this);
                return;
            }
            base.OnClick(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
            else if (e.KeyCode == Keys.F2 && Script != null && EditRequested != null)
            {
                e.SuppressKeyPress = true;
                EditRequested(this);
            }
            else if (e.KeyCode == Keys.Apps && ContextMenuStrip != null)
            {
                ContextMenuStrip.Show(this, new Point(Width / 3, Height / 2));
            }
            else if (e.Control && Script != null && MoveRequested != null &&
                     (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down))
            {
                e.SuppressKeyPress = true;
                MoveRequested(this, e.KeyCode == Keys.Right || e.KeyCode == Keys.Down, e.KeyCode == Keys.Up || e.KeyCode == Keys.Down);
            }
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Up) MoveFocus(false, e.KeyCode == Keys.Up);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down) MoveFocus(true, e.KeyCode == Keys.Down);
        }

        /// <summary>Arrow keys: the next / previous visible card, or the one above / below in the grid.</summary>
        private void MoveFocus(bool forward, bool row)
        {
            if (Parent == null) return;
            List<ScriptCard> cards = Parent.Controls.OfType<ScriptCard>().Where(c => c.Visible).ToList();
            int i = cards.IndexOf(this);
            if (i < 0) return;
            int step = 1;
            if (row)
            {
                // cards on the same row as this one = the step to the row above / below
                step = Math.Max(1, cards.Count(c => c.Top == Top));
            }
            int to = i + (forward ? step : -step);
            if (to < 0 || to >= cards.Count) return;
            cards[to].Focus();
            var scroll = Parent as ScrollableControl;
            if (scroll != null) scroll.ScrollControlIntoView(cards[to]);
        }

        // ===================== Drawing =====================

        /// <summary>The back of the SQL box (also behind the "…" where the SQL is cut off).</summary>
        private static Color CodeBack { get { return Theme.Dark ? Theme.AppBack : Theme.Tile; } }

        /// <summary>Text on a fill of the accent or a topic's strong colour: readable in both themes.</summary>
        internal static Color InkOnStrong { get { return Theme.Dark ? Color.FromArgb(20, 21, 32) : Color.White; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            float s = g.DpiX / 96f;
            Rectangle card = CardBox;
            var box = new RectangleF(card.X, card.Y, card.Width, card.Height);
            float radius = 12 * s;
            bool focus = Focused && ShowFocusCues;

            if (Script == null)
            {
                PaintNewCard(g, box, radius, s, focus);
                return;
            }

            // Shadow: soft at rest, deeper while the mouse is over the card or it is being dragged
            bool lifted = _hover || _dragging;
            Theme.DrawShadow(g, box, radius, Color.Black, (int)Math.Round((lifted ? 6 : 4) * s),
                Theme.Dark ? (lifted ? 90 : 55) : (lifted ? 34 : 18), (lifted ? 3f : 1.5f) * s);

            // The card, with the topic's colour along its left edge (the inner fill leaves a crescent of it at the corners)
            Color[] topic = TopicColors(Topic);
            Color back = _dragging ? Theme.AccentSoft : Theme.Surface;
            using (GraphicsPath path = Theme.RoundRect(box, radius))
            {
                using (var b = new SolidBrush(topic[0])) g.FillPath(b, path);
                var inner = new RectangleF(box.X + 4 * s, box.Y, box.Width - 4 * s, box.Height);
                using (GraphicsPath p = Theme.RoundRect(inner, radius))
                using (var b = new SolidBrush(back))
                    g.FillPath(b, p);
                bool strong = InUse || _dragging;
                Color edge = strong ? Theme.Accent : _hover ? Theme.AccentOutline : Theme.Border;
                using (var pen = new Pen(edge, strong ? 2f * s : 1f))
                {
                    if (_dragging) pen.DashStyle = DashStyle.Dash;
                    g.DrawPath(pen, path);
                }
            }
            if (focus)
            {
                RectangleF ring = box;
                ring.Inflate(2.5f * s, 2.5f * s);
                using (GraphicsPath p = Theme.RoundRect(ring, radius + 2.5f * s))
                using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1.5f * s))
                    g.DrawPath(pen, p);
            }

            int padL = (int)(18 * s), padR = (int)(14 * s);
            int x = card.X + padL, w = card.Width - padL - padR;

            // Top row: the topic chip (click = only this topic) and the star
            Rectangle chipBox = ChipRect;   // the same box the clicks are tested against
            using (GraphicsPath p = Theme.RoundRect(chipBox, chipBox.Height / 2f))
            {
                using (var b = new SolidBrush(topic[1]))
                    g.FillPath(b, p);
                if (_chipHover)
                    using (var pen = new Pen(topic[0], 1.25f * s))
                        g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, ChipText, ChipFont, chipBox, topic[0], Line | TextFormatFlags.HorizontalCenter);

            // Star: gold ★ when pinned; an outline ☆ to click while the mouse is over the card (or it has the focus)
            Rectangle star = StarRect;
            if (Pinned || _hover || focus)
            {
                if (_starHover)
                    using (var b = new SolidBrush(Theme.Dark ? Theme.SurfaceHover : Theme.Tile))
                        g.FillEllipse(b, Rectangle.Inflate(star, -(int)(2 * s), -(int)(2 * s)));
                TextRenderer.DrawText(g, Pinned ? "★" : "☆", StarFont, star, Pinned || _starHover ? StarGold : Theme.TextMuted,
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            // ✎ edit, left of the star: while the mouse is over the card or it has the focus
            if ((_hover || focus) && EditRequested != null)
            {
                Rectangle edit = EditRect;
                if (_editHover)
                    using (var b = new SolidBrush(Theme.Dark ? Theme.SurfaceHover : Theme.Tile))
                        g.FillEllipse(b, Rectangle.Inflate(edit, -(int)(2 * s), -(int)(2 * s)));
                Color ink = _editHover ? Theme.Accent : Theme.TextMuted;
                if (Theme.IconFamily != null) Theme.DrawIcon(g, Theme.IcoEdit, 14 * s, ink, edit);
                else TextRenderer.DrawText(g, "✎", StarFont, edit, ink,
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            int y = chipBox.Bottom + (int)(10 * s);

            // Name
            int titleH = TitleFont.Height + (int)(2 * s);
            TextRenderer.DrawText(g, _title, TitleFont, new Rectangle(x, y, w, titleH), Theme.TextMain, Line);
            y += titleH + (int)(2 * s);

            // Description (2 lines at most)
            string about = Script.Description;
            int aboutH = TextFont.Height * 2 + (int)(2 * s);
            if (about.Length > 0)
                TextRenderer.DrawText(g, about, TextFont, new Rectangle(x, y, w, aboutH), Theme.TextSoft,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding |
                    TextFormatFlags.TextBoxControl);
            y += aboutH + (int)(6 * s);

            // Footer: the count on the left; "In use" (or "Use →" under the mouse) on the right
            int footerH = (int)(24 * s);
            var footer = new Rectangle(x, card.Bottom - (int)(12 * s) - footerH, w, footerH);

            // SQL in colour (2 lines at most) on a soft box
            var codeBox = new Rectangle(x, y, w, Math.Max(CodeFont.Height + (int)(10 * s), footer.Top - (int)(8 * s) - y));
            using (GraphicsPath p = Theme.RoundRect(codeBox, 6 * s))
            using (var b = new SolidBrush(CodeBack))
                g.FillPath(b, p);
            PaintSql(g, Rectangle.Inflate(codeBox, -(int)(8 * s), -(int)(5 * s)), s);

            int right = footer.Right;
            if (InUse)
            {
                string text = "✔ " + Lang.T("In use");
                int pw = TextRenderer.MeasureText(g, text, CountFont, Size.Empty, TextFormatFlags.NoPadding).Width + (int)(20 * s);
                var pill = new Rectangle(footer.Right - pw, footer.Top, pw, footerH);
                using (GraphicsPath p = Theme.RoundRect(pill, footerH / 2f))
                using (var b = new SolidBrush(Theme.Accent))
                    g.FillPath(b, p);
                TextRenderer.DrawText(g, text, CountFont, pill, InkOnStrong, Line | TextFormatFlags.HorizontalCenter);
                right = pill.Left - (int)(8 * s);
            }
            else if (_hover || focus)
            {
                string text = Lang.T("Use") + "  →";
                int tw = TextRenderer.MeasureText(g, text, CountFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, text, CountFont, new Rectangle(footer.Right - tw, footer.Top, tw, footerH), Theme.Accent, Line);
                right = footer.Right - tw - (int)(8 * s);
            }
            PaintCount(g, new Rectangle(footer.Left, footer.Top, Math.Max(0, right - footer.Left), footerH), s);
        }

        /// <summary>How many students the script keeps, as a soft badge in the colour of the result.</summary>
        private void PaintCount(Graphics g, Rectangle area, float s)
        {
            string text;
            Color tone;
            bool dot = true;
            if (NoData) { text = Lang.T("No student list loaded"); tone = Theme.TextMuted; dot = false; }
            else if (_count == null) { text = Lang.T("Counting…"); tone = Theme.TextMuted; dot = false; }
            else if (_count < 0) { text = Lang.T("Does not fit this data"); tone = Theme.Danger; }
            else if (_count == 0) { text = Lang.T("No student matches"); tone = Theme.Warning; }
            else { text = Lang.F(_count == 1 ? "{0} student" : "{0} students", _count.Value.ToString("N0")); tone = Theme.Success; }

            int padX = (int)(10 * s), dotD = (int)Math.Round(7 * s), dotGap = (int)(6 * s);
            int lead = padX + (dot ? dotD + dotGap : 0);
            int tw = TextRenderer.MeasureText(g, text, CountFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            var pill = new Rectangle(area.Left, area.Top, Math.Min(area.Width, lead + tw + padX), area.Height);
            if (pill.Width <= lead) return;
            Color fill = dot ? AccentPalette.Mix(Theme.Surface, tone, Theme.Dark ? 0.2 : 0.11) : (Theme.Dark ? Theme.SurfaceHover : Theme.Tile);
            using (GraphicsPath p = Theme.RoundRect(pill, pill.Height / 2f))
            using (var b = new SolidBrush(fill))
                g.FillPath(b, p);
            if (dot)
                using (var b = new SolidBrush(tone))
                    g.FillEllipse(b, pill.Left + padX, pill.Top + (pill.Height - dotD) / 2f, dotD, dotD);
            TextRenderer.DrawText(g, text, CountFont, new Rectangle(pill.Left + lead, pill.Top, pill.Width - lead - padX / 2, pill.Height),
                tone, Line);
        }

        /// <summary>The dashed "+ Write a new script" card: no shadow, a round + that fills with the accent under the mouse.</summary>
        private void PaintNewCard(Graphics g, RectangleF box, float radius, float s, bool focus)
        {
            bool hot = _hover || focus;
            using (GraphicsPath path = Theme.RoundRect(box, radius))
            {
                if (hot)
                    using (var b = new SolidBrush(Theme.AccentSoft))
                        g.FillPath(b, path);
                using (var pen = new Pen(hot ? Theme.Accent : Theme.AccentOutline, 1.5f * s) { DashPattern = new[] { 4f, 3f } })
                    g.DrawPath(pen, path);
            }

            float d = 48 * s;
            float mid = box.Top + box.Height / 2f;
            var circle = new RectangleF(box.Left + (box.Width - d) / 2f, mid - d - 4 * s, d, d);
            using (var b = new SolidBrush(hot ? Theme.Accent : Theme.AccentSoft))
                g.FillEllipse(b, circle);
            Color plus = hot ? InkOnStrong : Theme.Accent;
            if (Theme.IconFamily != null) Theme.DrawIcon(g, "", 20 * s, plus, circle);   // Add
            else TextRenderer.DrawText(g, "+", PlusFont, Rectangle.Round(circle), plus, Line | TextFormatFlags.HorizontalCenter);

            int top = (int)(mid + 10 * s);
            var row = new Rectangle((int)box.Left, top, (int)box.Width, TitleFont.Height + 4);
            TextRenderer.DrawText(g, Lang.T("Write a new script"), TitleFont, row, Theme.Accent, Line | TextFormatFlags.HorizontalCenter);
            row = new Rectangle(row.Left, row.Bottom + (int)(2 * s), row.Width, TextFont.Height + 4);
            TextRenderer.DrawText(g, Lang.T("Opens the SQL editor"), TextFont, row, Theme.TextSoft, Line | TextFormatFlags.HorizontalCenter);
        }

        /// <summary>The SQL (comments left out, on one line) in its colours, wrapped between words, "…" when it does not fit.</summary>
        private void PaintSql(Graphics g, Rectangle area, float s)
        {
            string text = SqlScript.Normalize(Script.Sql);
            if (text.Length == 0) return;
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

            // Text → pieces with their colour: the coloured spans, the normal text between them
            var pieces = new List<KeyValuePair<string, SqlSpan>>();
            int pos = 0;
            foreach (SqlSpan span in SqlEditorBox.Spans(text, _isColumn))
            {
                if (span.Start > pos) pieces.Add(Piece(text.Substring(pos, span.Start - pos), Theme.TextMain));
                pieces.Add(new KeyValuePair<string, SqlSpan>(text.Substring(span.Start, span.Length), span));
                pos = span.Start + span.Length;
            }
            if (pos < text.Length) pieces.Add(Piece(text.Substring(pos), Theme.TextMain));

            int lineH = CodeFont.Height;
            int lines = Math.Max(1, area.Height / lineH);
            int ellipsis = TextRenderer.MeasureText(g, "…", CodeFont, Size.Empty, flags).Width;
            int x = 0, line = 0;
            foreach (KeyValuePair<string, SqlSpan> piece in pieces)
            {
                Font font = piece.Value.Bold ? CodeBold : piece.Value.Italic ? CodeItalic : CodeFont;
                foreach (Match m in Regex.Matches(piece.Key, @"\S+|\s+"))
                {
                    bool space = char.IsWhiteSpace(m.Value[0]);
                    if (space && x == 0) continue;   // no space at the start of a line
                    int width = TextRenderer.MeasureText(g, m.Value, font, Size.Empty, flags).Width;
                    if (x + width > area.Width && x > 0)
                    {
                        if (line + 1 >= lines)
                        {
                            // No room for more: "…" at the end of the last line
                            int ex = Math.Min(x, area.Width - ellipsis);
                            using (var cover = new SolidBrush(CodeBack))
                                g.FillRectangle(cover, area.Left + ex, area.Top + line * lineH, area.Width - ex, lineH);
                            TextRenderer.DrawText(g, "…", CodeFont, new Point(area.Left + ex, area.Top + line * lineH), Theme.TextMuted, flags);
                            return;
                        }
                        line++;
                        x = 0;
                        if (space) continue;
                    }
                    TextRenderer.DrawText(g, m.Value, font, new Point(area.Left + x, area.Top + line * lineH), piece.Value.Color, flags);
                    x += width;
                }
            }
        }

        private static KeyValuePair<string, SqlSpan> Piece(string text, Color color)
        {
            return new KeyValuePair<string, SqlSpan>(text, new SqlSpan(0, text.Length, color));
        }
    }

    /// <summary>
    /// One topic of the filter row above the cards: an outlined pill "● Print  4" (dot in the topic's colour, the number
    /// in a small badge); selected, it takes the topic's soft fill and strong edge. Click, Space or Enter toggles it.
    /// </summary>
    internal sealed class TopicChip : Control
    {
        private static readonly Font ChipFont = Theme.UiFont(8.75f, true);
        private static readonly Font CountFont = Theme.UiFont(8.25f);

        private readonly string _text, _count;
        private readonly Color _fore, _back;
        private readonly bool _dot;
        private bool _hover, _selected;

        /// <param name="dot">A dot in the topic's colour before the text (topics; not All or ★ Pinned).</param>
        public TopicChip(string key, string text, int count, Color fore, Color back, bool dot)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            Key = key;
            _text = text;
            _count = count < 0 ? "" : count.ToString("N0");
            _fore = fore;
            _back = back;
            _dot = dot;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = text;

            float s;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f;
            ChipParts parts = Measure(s);
            Size = new Size(parts.Width, (int)(30 * s));
            Margin = new Padding(0, 0, (int)(6 * s), (int)(6 * s));
        }

        /// <summary>The topic (or "all" / "pinned") this chip filters on.</summary>
        public string Key { get; private set; }

        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                AccessibleDescription = value ? Lang.T("Selected") : null;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnClick(EventArgs e)
        {
            var me = e as MouseEventArgs;
            if (me != null && me.Button != MouseButtons.Left) return;
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
        }

        /// <summary>Where the parts of the chip go, left to right (worked out the same for its size and its paint).</summary>
        private struct ChipParts
        {
            public int Dot, Text, TextWidth, Badge, BadgeWidth, Width;
        }

        private ChipParts Measure(float s)
        {
            var l = new ChipParts();
            int x = (int)((_dot ? 11 : 13) * s);
            if (_dot)
            {
                l.Dot = x;
                x += (int)(7 * s) + (int)(7 * s);
            }
            l.Text = x;
            l.TextWidth = TextRenderer.MeasureText(_text, ChipFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            x += l.TextWidth;
            if (_count.Length > 0)
            {
                x += (int)(8 * s);
                l.Badge = x;
                l.BadgeWidth = Math.Max((int)(20 * s),
                    TextRenderer.MeasureText(_count, CountFont, Size.Empty, TextFormatFlags.NoPadding).Width + (int)(12 * s));
                x += l.BadgeWidth + (int)(5 * s);
            }
            else x += (int)(13 * s);
            l.Width = x;
            return l;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            float s = g.DpiX / 96f;
            bool focus = Focused && ShowFocusCues;
            ChipParts l = Measure(s);
            var box = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);

            // Unselected: plain outlined pill · selected: the topic's soft fill and its strong colour as the edge
            Color fill = _selected ? _back : _hover ? Theme.SurfaceHover : Theme.Surface;
            Color edge = _selected || focus ? _fore : _hover ? AccentPalette.Mix(Theme.Border, _fore, 0.5) : Theme.Border;
            float width = (focus ? 2f : _selected ? 1.5f : 1f) * s;
            using (GraphicsPath p = Theme.RoundRect(box, box.Height / 2f))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                using (var pen = new Pen(edge, width)) g.DrawPath(pen, p);
            }

            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                                          TextFormatFlags.VerticalCenter;
            if (_dot)
            {
                float d = 7 * s;
                using (var b = new SolidBrush(_fore))
                    g.FillEllipse(b, l.Dot, (Height - d) / 2f, d, d);
            }
            TextRenderer.DrawText(g, _text, ChipFont, new Rectangle(l.Text, 0, l.TextWidth + 2, Height),
                _selected ? _fore : Theme.TextMain, flags);
            if (_count.Length > 0)
            {
                float bh = 18 * s;
                var badge = new RectangleF(l.Badge, (Height - bh) / 2f, l.BadgeWidth, bh);
                Color badgeBack = _selected ? _fore : Theme.Dark ? Theme.SurfaceHover : Theme.Tile;
                using (GraphicsPath p = Theme.RoundRect(badge, bh / 2f))
                using (var b = new SolidBrush(badgeBack))
                    g.FillPath(b, p);
                TextRenderer.DrawText(g, _count, CountFont, Rectangle.Round(badge), _selected ? ScriptCard.InkOnStrong : Theme.TextSoft,
                    flags | TextFormatFlags.HorizontalCenter);
            }
        }
    }
}
