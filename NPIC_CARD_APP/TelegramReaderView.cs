using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Group Message Reader, shown in the main window in place of the card preview (Cards | … | Telegram in the greeting
    /// row, Telegram → Group Message Reader, Ctrl+Shift+Y), laid out like the Student Dashboard:
    ///   Top bar: the reader's status as a pill (with the bot's @username) | Sent History…, Bot Settings…, Open Messages
    ///            File, Connect / Disconnect.
    ///   Sidebar: Groups &amp; topics with the number of messages of each: every message, one group, or one forum topic.
    ///   Messages: the Printed switch and the search; Find Student, Copy Name, Copy Message, Create Topic…, Clear; the
    ///            messages saved in messages.json — newest first, updated live while connected. The student named in each
    ///            is found after the Name after phrases, set on Bot Settings….
    /// The bot itself (token, auto-connect, where messages are saved) is set up on <see cref="TelegramBotSettingsForm"/>
    /// (Bot Settings…). The reader keeps running while another view is shown.
    /// </summary>
    internal sealed class TelegramReaderView : UserControl
    {
        /// <summary>Rows shown at most (the newest); messages.json keeps them all.</summary>
        private const int MaxRows = 2000;
        private const string Caption = "Group Message Reader";

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;

        private readonly SearchField _search;
        private readonly TextBox _txtSearch;   // the box of _search
        private readonly Label _lblDetail, _lblCount;
        private readonly StatusPill _status;
        private readonly CheckListView _list;
        /// <summary>Taller rows in the message list (a ListView takes its row height from its image list): Khmer needs the room.</summary>
        private readonly ImageList _rowHeight = new ImageList { ImageSize = new Size(1, 28) };
        private readonly PillButton _btnConnect;
        /// <summary>Bot Settings…, Open Messages File, Connect, Create Topic…, Clear: shown only with <see cref="CanManage"/>.</summary>
        private readonly List<Control> _manageButtons = new List<Control>();
        private bool _canManage = true;
        private readonly Dictionary<string, ListViewItem> _rows = new Dictionary<string, ListViewItem>(StringComparer.Ordinal);
        private bool _busy;

        /// <summary>Live messages update the sidebar counts once things are quiet, not once per message.</summary>
        private readonly System.Windows.Forms.Timer _summaryTimer = new System.Windows.Forms.Timer { Interval = 400 };

        // ---- Groups & topics sidebar: all messages, one group, or one group › topic ----
        private const int GroupColumn = 3, TopicColumn = 4, MessageColumn = 8;
        /// <summary>"☐" / "☑": the information in the message was confirmed. A click on it ticks or unticks it.</summary>
        private const int ConfirmColumn = 1;
        /// <summary>"☐" / "☑": success, the student took the card (it was ready). A click on it ticks or unticks it.</summary>
        private const int SuccessColumn = 2;
        private readonly ListBox _topicList;
        private List<TopicChoice> _topics = new List<TopicChoice>();
        private int _hoverTopic = -1;
        private string _topicFilter = "";   // TopicChoice.Key of the choice in use; "" = every group and topic
        private string _columnsFor;         // the kind of choice the Group / Topic columns were last sized for
        private bool _fillingTopics;
        private bool _loaded;          // LoadMessages ran once
        private long? _shownBotId;     // the bot whose groups and topics the sidebar and the list show (null = every bot)
        /// <summary>Forum topic names known from the saved messages, by <see cref="BucketKey"/>.</summary>
        private readonly Dictionary<string, string> _topicNames = new Dictionary<string, string>(StringComparer.Ordinal);

        // ---- Printed: every message, or only those whose student's card is (not yet) in print-history.csv ----
        private enum PrintedFilter { Any = 0, Printed = 1, NotPrinted = 2 }
        private readonly SegmentPicker _segPrinted;
        private PrintedFilter _printedFilter = PrintedFilter.Any;

        // ---- Contacted: every message, or only those whose student was (not yet) contacted (the rows' check boxes) ----
        private enum ContactFilter { Any = 0, Contacted = 1, NotContacted = 2 }
        private readonly SegmentPicker _segContacted;
        private ContactFilter _contactFilter = ContactFilter.Any;

        private enum TopicKind { All, Group, Topic }

        /// <summary>One row of the Groups &amp; topics sidebar.</summary>
        private sealed class TopicChoice
        {
            public string Key;    // "" every message; "g:<group id>" one whole group; else BucketKey (one group › topic)
            public string Text;
            public TopicKind Kind;
            public int Count;     // messages of the bot in it
            public override string ToString() { return Text; }
        }

        // ---- Name after: the phrases a student's name follows ("ខ្ញុំបាទឈ្មោះ", "នាងខ្ញុំ"…), set on Bot Settings… ----
        private const int NameColumn = 6;
        /// <summary>"Find Student ›" on each message with a name: a click shows that student's card.</summary>
        private const int FindColumn = 7;
        private readonly Action<string> _findStudent;
        private readonly Func<IList<string>, List<List<Student>>> _studentsNamed;

        // ---- Printed: names whose card is already in print-history.csv, shown as a note in the Student column ----
        private sealed class PrintedInfo
        {
            public DateTime Last;   // the last time a side of the card was printed
            public int Times;       // front sides printed
            public string StudentId, NameKh, NameEn;   // of the last print
        }
        private Dictionary<string, PrintedInfo> _printed = new Dictionary<string, PrintedInfo>(StringComparer.Ordinal);
        private string _printedPath;
        private DateTime _printedStamp;
        /// <summary>The Name after phrases (set on Bot Settings…), and the settings text they were read from.</summary>
        private List<string> _markers;
        private string _markersText;
        private readonly ToolTip _tip = new ToolTip();

        // ---- Contacted: the check box of each row, kept in contacted.tsv next to messages.json; contacted rows are green ----
        private TelegramContactLog _contacts;
        private string _contactsPath;
        private DateTime _contactsStamp;
        /// <summary>Set while the code (not the user) checks rows: the change is not saved.</summary>
        private bool _settingChecks;

        // ---- Confirmed and Success: two more boxes in each row, each kept in its own file next to messages.json ----
        //   Confirmed (confirmed.tsv): the information in the message was checked.
        //   Success (success.tsv): the student's card is ready and the student took it.
        private enum TickFilter { Any = 0, Ticked = 1, NotTicked = 2 }

        /// <summary>A "☐" / "☑" column of the list, kept in a <see cref="TelegramContactLog"/> file. A click on it ticks or unticks it.</summary>
        private sealed class TickColumn
        {
            public TickColumn(int column, string fileName, string tickedNote, string untickedNote, string tipTicked, string tipTickedOn)
            {
                Column = column;
                FileName = fileName;
                TickedNote = tickedNote;
                UntickedNote = untickedNote;
                TipTicked = tipTicked;
                TipTickedOn = tipTickedOn;
            }

            public readonly int Column;
            public readonly string FileName;
            /// <summary>"{0} marked as …" after ticking / unticking {0} rows.</summary>
            public readonly string TickedNote, UntickedNote;
            /// <summary>The tooltip line of a ticked row: without, and with ({0}), the time it was ticked.</summary>
            public readonly string TipTicked, TipTickedOn;

            public TelegramContactLog Log;
            public string Path;
            public DateTime Stamp;
            public TickFilter Filter = TickFilter.Any;

            public DateTime? TickedAt(TelegramMessage m)
            {
                return Log == null ? null : Log.ContactedAt(m.GroupId, m.MessageId);
            }

            public bool IsTicked(TelegramMessage m)
            {
                return TickedAt(m).HasValue;
            }
        }

        private readonly TickColumn _confirmed = new TickColumn(ConfirmColumn, TelegramContactLog.ConfirmedFile,
            "{0} marked as confirmed.", "{0} marked as not confirmed.",
            "☑ Information confirmed.", "☑ Information confirmed on {0}.");
        private readonly TickColumn _success = new TickColumn(SuccessColumn, TelegramContactLog.SuccessFile,
            "{0} marked as card taken (success).", "{0} marked as card not taken yet.",
            "☑ Success: the student took the card.", "☑ Success: the student took the card on {0}.");
        private readonly SegmentPicker _segConfirmed;
        private readonly SegmentPicker _segSuccess;

        private IEnumerable<TickColumn> TickColumns
        {
            get
            {
                yield return _confirmed;
                yield return _success;
            }
        }

        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk (the main window's settings object).</param>
        /// <param name="findStudent">Shows the student with this name on the card page (the main window's Find Student).</param>
        /// <param name="studentsNamed">For each name, the loaded students with it (Copy SQL Script).</param>
        public TelegramReaderView(TelegramReaderService reader, AppSettings settings, Action saveSettings, Action<string> findStudent,
            Func<IList<string>, List<List<Student>>> studentsNamed)
        {
            _findStudent = findStudent;
            _studentsNamed = studentsNamed;
            _reader = reader;
            _settings = settings;
            _saveSettings = saveSettings;
            DoubleBuffered = true;
            BackColor = Theme.AppBack;
            Margin = new Padding(0);

            // ---- Top bar: the reader's status | Sent History…, Bot Settings…, Open Messages File, Connect ----
            _status = new StatusPill { Margin = new Padding(0, 10, 0, 0) };
            var left = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(Theme.ShadowPad, 0, 0, 0)
            };
            left.Controls.Add(_status);

            PillButton btnHistory = ModalUi.Button("Sent History…", PillKind.Secondary, (s, e) => ShowSentHistory());
            btnHistory.Glyph = Theme.IcoHistory;
            _tip.SetTip(btnHistory, "The students the bot posted in forum topics with Create Topic…: when, the group and the topic");
            PillButton btnBot = ModalUi.Button("Bot Settings…", PillKind.Secondary, (s, e) => ShowBotSettings());
            btnBot.Glyph = Theme.IcoSettings;
            _tip.SetTip(btnBot, "The bot token, connecting when Card Studio starts, and where the messages are saved");
            PillButton btnFile = ModalUi.Button("Open Messages File", PillKind.Secondary, (s, e) => OpenFile());
            btnFile.Glyph = Theme.IcoOpenFolder;
            _tip.SetTip(btnFile, "Show messages.json, where the group messages are saved, in Windows Explorer");
            _btnConnect = ModalUi.Button("Connect", PillKind.Primary, (s, e) => ToggleConnect());
            _btnConnect.Glyph = Theme.IcoSend;
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                BackColor = Color.Transparent, Padding = new Padding(0, 7, Theme.ShadowPad, 0)
            };
            actions.Controls.Add(btnHistory);
            actions.Controls.Add(btnBot);
            actions.Controls.Add(btnFile);
            actions.Controls.Add(_btnConnect);
            _manageButtons.AddRange(new Control[] { btnBot, btnFile, _btnConnect });

            var topBar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.Transparent };
            topBar.Controls.Add(left);
            topBar.Controls.Add(actions);

            // ---- The last problem of the reader, under the status (hidden while there is none) ----
            _lblDetail = Lang.Keep(new Label
            {
                Dock = DockStyle.Top, Height = 20, AutoEllipsis = true, UseMnemonic = false, Font = Theme.Small, Visible = false,
                ForeColor = Theme.TextSoft, BackColor = Color.Transparent, Padding = new Padding(Theme.ShadowPad + 6, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            });

            _summaryTimer.Tick += (s, e) =>
            {
                _summaryTimer.Stop();
                if (!IsDisposed) RefreshTopics();
            };

            // ---- Groups & topics: every message, one group, or one forum topic of a group ----
            // Group and topic names are data: drawn as they are, never translated.
            _topicList = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false,
                ItemHeight = 34, Font = Theme.Nav, BackColor = Theme.Surface, ForeColor = Theme.TextMain
            };
            _topicList.DrawItem += DrawTopic;
            _topicList.SelectedIndexChanged += (s, e) =>
            {
                if (_fillingTopics || _topicList.SelectedIndex < 0 || _topicList.SelectedIndex >= _topics.Count) return;
                string key = _topics[_topicList.SelectedIndex].Key;
                if (key == _topicFilter) return;
                _topicFilter = key;
                LoadMessages(false);
            };
            _topicList.MouseMove += (s, e) =>
            {
                int at = _topicList.IndexFromPoint(e.Location);
                if (at == _hoverTopic) return;
                InvalidateTopic(_hoverTopic);
                _hoverTopic = at;
                InvalidateTopic(at);
            };
            _topicList.MouseLeave += (s, e) =>
            {
                InvalidateTopic(_hoverTopic);
                _hoverTopic = -1;
            };
            _tip.SetTip(_topicList, "Show the messages of every group, of one group, or of one forum topic of a group read by the bot in use");

            var sideCard = new ShadowCard(new Padding(8, 6, 8, 12));
            sideCard.Controls.Add(_topicList);
            sideCard.Controls.Add(Gap(4));
            sideCard.Controls.Add(new CardHeader("Groups & topics") { Padding = new Padding(10, 0, 0, 0) });

            // ---- Messages card: title | Printed, search ----
            _segPrinted = new SegmentPicker(new[] { "Every message", "Printed", "Not printed yet" })
            {
                SelectedIndex = 0, Margin = new Padding(0, 7, 12, 0)
            };
            _segPrinted.SelectedIndexChanged += (s, e) =>
            {
                if (_segPrinted.SelectedIndex < 0) return;
                var chosen = (PrintedFilter)_segPrinted.SelectedIndex;
                if (chosen == _printedFilter) return;
                _printedFilter = chosen;
                LoadMessages(false);
            };
            _tip.SetTip(_segPrinted, "Show every message, or only those whose student's card is printed already, or not printed yet");
            _segContacted = new SegmentPicker(new[] { "All", "Contacted", "Not contacted yet" })
            {
                SelectedIndex = 0, Margin = new Padding(0, 7, 12, 0)
            };
            _segContacted.SelectedIndexChanged += (s, e) =>
            {
                if (_segContacted.SelectedIndex < 0) return;
                var chosen = (ContactFilter)_segContacted.SelectedIndex;
                if (chosen == _contactFilter) return;
                _contactFilter = chosen;
                LoadMessages(false);
            };
            _tip.SetTip(_segContacted, "Show every message, or only those whose student was contacted already (ticked), or not contacted yet");
            _segConfirmed = new SegmentPicker(new[] { "All", "Confirmed", "Not confirmed yet" })
            {
                SelectedIndex = 0, Margin = new Padding(0, 7, 12, 0)
            };
            HookTickFilter(_segConfirmed, _confirmed);
            _tip.SetTip(_segConfirmed, "Show every message, or only those whose information was confirmed already (☑), or not confirmed yet");
            _segSuccess = new SegmentPicker(new[] { "All", "Success", "Not taken yet" })
            {
                SelectedIndex = 0, Margin = new Padding(0, 7, 12, 0)
            };
            HookTickFilter(_segSuccess, _success);
            _tip.SetTip(_segSuccess, "Show every message, or only those whose student took the card already (Success ☑), or not taken yet");
            _search = new SearchField(Theme.Nav)
            {
                Width = 240, Height = 34, Chip = "Ctrl+F", Clearable = true, FocusFill = true, Margin = new Padding(0, 3, 0, 0)
            };
            _txtSearch = _search.Box;
            _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search messages, groups, senders…");
            _txtSearch.TextChanged += (s, e) => LoadMessages(false);
            var header = new CardHeader("Messages", _segPrinted, _segContacted, _segConfirmed, _segSuccess, _search) { Height = 42 };

            // ---- Actions: Find Student, Copy Name, Copy Message · count / notes · Create Topic…, Clear ----
            PillButton btnFind = ModalUi.ToolButton("Find Student", (s, e) => FindStudent());
            btnFind.Glyph = Theme.IcoSearch;
            _tip.SetTip(btnFind, "Show the card of the student named in the selected message (Enter)");
            PillButton btnCopyName = ModalUi.ToolButton("Copy Name", (s, e) => CopyName());
            btnCopyName.Glyph = Theme.IcoPeople;
            _tip.SetTip(btnCopyName, "Copy the student name of the selected messages, found after the Name after phrases (Ctrl+Shift+C)");
            PillButton btnCopyUser = ModalUi.ToolButton("Copy Telegram User", (s, e) => CopyUsername());
            btnCopyUser.Glyph = IcoContact;
            _tip.SetTip(btnCopyUser, "Copy the Telegram @username of the senders of the selected messages, or their Telegram name when they have no username");
            PillButton btnCopyMessage = ModalUi.ToolButton("Copy Message", (s, e) => CopySelected());
            btnCopyMessage.Glyph = Theme.IcoCopy;
            _tip.SetTip(btnCopyMessage, "Copy the text of the selected messages (Ctrl+C)");
            PillButton btnCopySql = ModalUi.ToolButton("Copy SQL Script", (s, e) =>
                CopySqlScript(_list.Items.Cast<ListViewItem>().Select(i => (TelegramMessage)i.Tag).ToList()));
            btnCopySql.Glyph = IcoScript;
            _tip.SetTip(btnCopySql, "Copy an SQL script that chooses the students named in the messages of the list, to run in Data › SQL Scripts");
            PillButton btnEdit = ModalUi.ToolButton("Edit Message…", (s, e) => EditMessage());
            btnEdit.Glyph = Theme.IcoEdit;
            _tip.SetTip(btnEdit, "Change the text of the selected message as saved in messages.json, e.g. to fix a misspelt name (F2). The message in Telegram stays as it is.");
            _manageButtons.Add(btnEdit);
            PillButton btnTopic = ModalUi.ToolButton("Create Topic…", (s, e) => CreateTopic());
            btnTopic.Glyph = Theme.IcoSend;
            _tip.SetTip(btnTopic, "The bot creates a forum topic in a group and posts the students of the selected messages whose card is printed");
            PillButton btnClear = ModalUi.ToolButton("Clear", (s, e) => ClearMessages());
            btnClear.Glyph = Theme.IcoDelete;
            btnClear.Margin = new Padding(0);
            _tip.SetTip(btnClear, "Delete the messages shown in the list (of the topic and search in use) from messages.json");
            _manageButtons.Add(btnTopic);
            _manageButtons.Add(btnClear);

            var tools = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Theme.Surface,
                Margin = new Padding(0), Anchor = AnchorStyles.Left
            };
            tools.Controls.Add(btnFind);
            tools.Controls.Add(btnCopyName);
            tools.Controls.Add(btnCopyUser);
            tools.Controls.Add(btnCopyMessage);
            tools.Controls.Add(btnCopySql);
            tools.Controls.Add(btnEdit);
            _lblCount = new Label
            {
                AutoSize = true, AutoEllipsis = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(8, 0, 8, 0),
                Anchor = AnchorStyles.Left, UseMnemonic = false
            };
            var manage = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Theme.Surface,
                Margin = new Padding(0), Anchor = AnchorStyles.Right
            };
            manage.Controls.Add(btnTopic);
            manage.Controls.Add(btnClear);
            var actionRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 42, ColumnCount = 3, RowCount = 1, BackColor = Theme.Surface,
                Padding = new Padding(0, 2, 0, 4), Margin = new Padding(0)
            };
            actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            actionRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            actionRow.Controls.Add(tools, 0, 0);
            actionRow.Controls.Add(_lblCount, 1, 0);
            actionRow.Controls.Add(manage, 2, 0);

            // ---- Name after: the phrases are set on Bot Settings… ----
            _markersText = settings.TelegramNameMarkers;
            _markers = TelegramNameFinder.ParseMarkers(_markersText);

            // ---- The messages ----
            _list = new CheckListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, CheckBoxes = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None, SmallImageList = _rowHeight,
                BackColor = Theme.Surface, ForeColor = Theme.TextMain, ShowItemToolTips = true
            };
            _list.ItemChecked += (s, e) =>
            {
                if (_settingChecks) return;
                SetContacted(new List<ListViewItem> { e.Item }, e.Item.Checked);
            };
            _list.Columns.Add("Received", 140);
            _list.Columns.Add("Confirmed", 90, HorizontalAlignment.Center);
            _list.Columns.Add("Success", 80, HorizontalAlignment.Center);
            _list.Columns.Add("Group", 150);
            _list.Columns.Add("Topic", 130);
            _list.Columns.Add("From", 150);
            _list.Columns.Add("Name", 140);
            _list.Columns.Add("Student", 170);
            _list.Columns.Add("Message", 400);
            _list.Resize += (s, e) => FitMessageColumn();
            _list.ColumnWidthChanged += (s, e) => { if (e.ColumnIndex != MessageColumn) FitMessageColumn(); };
            // The "Find Student ›" cell works like a link: a hand over it, a click shows the student. The Confirmed and
            // Success cells work like check boxes: a hand over them, a click ticks or unticks them.
            _list.MouseMove += (s, e) =>
            {
                ListViewItem row;
                _list.Cursor = FindCellAt(e.Location) != null || TickCellAt(e.Location, out row) != null ? Cursors.Hand : Cursors.Default;
            };
            _list.MouseLeave += (s, e) => _list.Cursor = Cursors.Default;
            _list.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                ListViewItem tickRow;
                TickColumn tick = TickCellAt(e.Location, out tickRow);
                if (tick != null)
                {
                    ToggleTicked(tick, new List<ListViewItem> { tickRow });
                    return;
                }
                ListViewItem item = FindCellAt(e.Location);
                if (item != null) FindStudent((TelegramMessage)item.Tag);
            };
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Space && e.Modifiers == Keys.Control)
                {
                    // Ctrl+Space: the Confirmed box of the selected rows (Space alone is the Contacted box).
                    e.SuppressKeyPress = true;
                    ToggleTicked(_confirmed, _list.SelectedItems.Cast<ListViewItem>().ToList());
                    return;
                }
                if (e.KeyCode == Keys.Space && e.Modifiers == Keys.Shift)
                {
                    // Shift+Space: the Success box of the selected rows.
                    e.SuppressKeyPress = true;
                    ToggleTicked(_success, _list.SelectedItems.Cast<ListViewItem>().ToList());
                    return;
                }
                if (e.KeyCode != Keys.Enter || e.Modifiers != Keys.None) return;
                e.SuppressKeyPress = true;
                FindStudent();
            };
            _list.MouseDoubleClick += (s, e) =>
            {
                // A double click on the Confirmed or Success cell is a second click on its box; on the Name cell it
                // copies the name; anywhere else, the message.
                ListViewItem tickRow;
                TickColumn tick = TickCellAt(e.Location, out tickRow);
                if (tick != null)
                {
                    ToggleTicked(tick, new List<ListViewItem> { tickRow });
                    return;
                }
                ListViewHitTestInfo hit = _list.HitTest(e.Location);
                if (hit.Location == ListViewHitTestLocations.StateImage) return;   // a double click on the Contacted box
                if (hit.Item != null && hit.SubItem != null && hit.Item.SubItems.IndexOf(hit.SubItem) == NameColumn) CopyName();
                else if (FindCellAt(e.Location) == null) CopySelected();   // the Find cell already acted on the click
            };
            _list.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowRowMenu(e.Location); };

            var messagesCard = new ShadowCard(new Padding(20, 6, 20, 14));
            // Docking runs in reverse add order: the fill control first, the edges last.
            messagesCard.Controls.Add(_list);
            messagesCard.Controls.Add(Hairline());
            messagesCard.Controls.Add(actionRow);
            messagesCard.Controls.Add(header);

            // ---- Sidebar | messages ----
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.AppBack,
                Padding = new Padding(0, 0, 0, 4), Margin = new Padding(0)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.Controls.Add(sideCard, 0, 0);
            body.Controls.Add(messagesCard, 1, 0);

            Controls.Add(body);
            Controls.Add(_lblDetail);
            Controls.Add(topBar);

            _reader.StatusChanged += OnStatusChanged;
            _reader.MessageReceived += OnMessageReceived;
            RefreshState();
            LoadMessages(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _reader.StatusChanged -= OnStatusChanged;
                _reader.MessageReceived -= OnMessageReceived;
                _summaryTimer.Dispose();
                _tip.Dispose();
                _rowHeight.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) return;
            RefreshState();   // Connect / Disconnect of the Telegram menu may have run while another view was shown
            // Cards may have been printed on the card page meanwhile: with the Printed switch in use, they may move out of the list.
            // The Name after phrases may have been changed on Bot Settings… (Telegram menu) meanwhile.
            if (_loaded && SyncMarkers()) LoadMessages(false);
            else if (_loaded && RefreshPrinted())
            {
                if (_printedFilter == PrintedFilter.Any) UpdateStudentCells();
                else LoadMessages(false);
            }
            if (IsHandleCreated)
                BeginInvoke(new Action(() =>
                {
                    if (!Visible || IsDisposed) return;
                    _list.Focus();
                }));
        }

        /// <summary>
        /// Main window keys while the reader is shown: Ctrl+F goes to the search, Ctrl+C copies the selected messages,
        /// Ctrl+Shift+C their names, Delete deletes them (after asking), F5 reads messages.json again, Esc clears the search (and when there is none, the main
        /// window goes back to the cards).
        /// </summary>
        public bool HandleKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.F:
                    _txtSearch.Focus();
                    _txtSearch.SelectAll();
                    return true;
                case Keys.Control | Keys.C:
                    if (!_list.Focused) return false;   // a text box copies its own text
                    CopySelected();
                    return true;
                case Keys.Control | Keys.Shift | Keys.C:
                    CopyName();
                    return true;
                case Keys.Delete:
                    if (!_list.Focused) return false;   // a text box deletes its own text
                    DeleteSelected();
                    return true;
                case Keys.F2:
                    if (!_list.Focused) return false;
                    EditMessage();
                    return true;
                case Keys.F5:
                    LoadMessages(true);
                    return true;
                case Keys.Escape:
                    if (_txtSearch.TextLength == 0) return false;
                    _txtSearch.Clear();
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True (default) when the signed-in user may manage the bot (the Telegram Bot &amp; Corrections permission): Connect,
        /// Bot Settings…, Open Messages File, Create Topic…, Clear and Delete. False: the reader only shows, searches and copies
        /// messages; those buttons are hidden and their keys and menu items do nothing. Set again when the administrator
        /// changes the permissions.
        /// </summary>
        public bool CanManage
        {
            get { return _canManage; }
            set
            {
                _canManage = value;
                foreach (Control c in _manageButtons) c.Visible = value;
                RefreshState();
            }
        }

        // ===================== Connect / Disconnect =====================

        private async void ToggleConnect()
        {
            if (_busy || !_canManage) return;
            _busy = true;
            _btnConnect.Enabled = false;
            try
            {
                if (_reader.IsActive)
                {
                    _settings.TelegramReaderEnabled = false;
                    _saveSettings();
                    await _reader.StopAsync();
                    return;
                }

                string token = _settings.TelegramBotToken;
                if (string.IsNullOrEmpty(token))
                {
                    ShowBotSettings();   // no bot yet: paste its token there
                    return;
                }

                if (await _reader.StartAsync(token))
                {
                    _settings.TelegramReaderEnabled = true;
                    _saveSettings();
                    if (IsDisposed) return;
                    LoadMessages(false);
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed)
                {
                    _btnConnect.Enabled = true;
                    RefreshState();
                }
            }
        }

        private void OnStatusChanged(ReaderStatus status, string detail)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!IsDisposed) RefreshState(); })); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        private void RefreshState()
        {
            ReaderStatus status = _reader.Status;
            string detail = _reader.StatusDetail;
            Color color;
            string text = TelegramBotSettingsForm.StatusText(status, out color);
            if (status == ReaderStatus.Disconnected && !_canManage)
                text = "● Disconnected — someone who manages the Telegram bot has to connect it";
            else if (status == ReaderStatus.Disconnected)
                text = string.IsNullOrEmpty(_settings.TelegramBotToken)
                    ? "● No bot set up yet — open Bot Settings… and paste its token"
                    : "● Disconnected — press Connect to read the groups";
            _status.SetStatus(Lang.T(text), color, string.IsNullOrEmpty(_reader.BotUsername) ? null : "@" + _reader.BotUsername);
            _lblDetail.Text = detail ?? "";
            _lblDetail.ForeColor = status == ReaderStatus.Error ? Theme.Danger : Theme.TextSoft;
            _lblDetail.Visible = !string.IsNullOrEmpty(detail);

            bool active = _reader.IsActive;
            _btnConnect.Text = Lang.T(active || status == ReaderStatus.Stopping ? "Disconnect" : "Connect");
            _btnConnect.Enabled = !_busy && status != ReaderStatus.Stopping;

            // Another bot connected: its groups and topics in the sidebar, its messages in the list.
            if (_loaded && ActiveBotId() != _shownBotId) LoadMessages(false);
        }

        /// <summary>Bot Settings…: the token, auto-connect and file of the bot (Settings &amp; Help → Telegram Bot…).</summary>
        private void ShowBotSettings()
        {
            if (!_canManage) return;
            using (var form = new TelegramBotSettingsForm(_reader, _settings, _saveSettings)) form.ShowDialog(FindForm());
            if (IsDisposed) return;
            RefreshState();
            if (SyncMarkers()) LoadMessages(false);   // the Name after phrases were changed there
        }

        // ===================== Messages =====================

        private void OnMessageReceived(TelegramMessage message)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!IsDisposed) AddOrUpdate(message, true); })); }
            catch (InvalidOperationException) { }
        }

        /// <summary>
        /// Shows the saved messages again, after messages were added to them outside the reader (Import Chat Export…) or the
        /// Name after phrases were changed on Bot Settings… opened from the Telegram menu.
        /// </summary>
        public void ReloadMessages()
        {
            SyncMarkers();
            LoadMessages(false);
        }

        /// <summary>
        /// Fills the list (newest first), filtered by the search box. <paramref name="fromDisk"/>: read messages.json again
        /// first — skipped while the reader is active, as it keeps the file loaded.
        /// </summary>
        private void LoadMessages(bool fromDisk)
        {
            RefreshPrinted();
            RefreshContacts();
            foreach (TickColumn tick in TickColumns) RefreshTicks(tick);
            List<TelegramMessage> all;
            string error = null;
            if (!fromDisk || _reader.IsActive)
                all = _reader.Store.Snapshot();
            else
            {
                try
                {
                    _reader.Store.Load();
                }
                catch (InvalidDataException ex)
                {
                    error = ex.Message;
                }
                all = _reader.Store.Snapshot();
            }

            _loaded = true;
            _shownBotId = ActiveBotId();
            all = all.Where(ForActiveBot).ToList();   // the bot in use: its groups and topics only
            FillTopics(all);
            string query = _txtSearch.Text.Trim();
            List<TelegramMessage> shown = all.Where(m => Matches(m, query))
                .OrderByDescending(m => m.ReceivedDateLocal).ThenByDescending(m => m.MessageId)
                .Take(MaxRows).ToList();

            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                _rows.Clear();
                foreach (TelegramMessage m in shown) AddOrUpdate(m, false);
            }
            finally
            {
                _list.EndUpdate();
            }
            SizeColumns();

            if (error != null)
            {
                _lblCount.Text = error;
                _lblCount.ForeColor = Theme.Danger;
            }
            else
            {
                _lblCount.Text = NoFilter(query)
                    ? Lang.F("{0} saved", all.Count.ToString("N0"))
                    : Lang.F("{0} of {1} match", shown.Count.ToString("N0"), all.Count.ToString("N0"));
                _lblCount.ForeColor = Theme.TextSoft;
            }
        }

        /// <param name="live">A message that just arrived: put it on top (or update its row), unless the search hides it.</param>
        private void AddOrUpdate(TelegramMessage m, bool live)
        {
            if (live && !ForActiveBot(m)) return;
            if (live)
            {
                // The sidebar counts follow (a new group or topic, or a topic's name learnt, too), once things
                // are quiet: a burst of messages fills them once.
                _summaryTimer.Stop();
                _summaryTimer.Start();
                if (!Matches(m, _txtSearch.Text.Trim())) return;
            }
            string key = m.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + m.MessageId.ToString(CultureInfo.InvariantCulture);
            string name = TelegramNameFinder.Find(m.Text, _markers);
            string[] cells =
            {
                m.ReceivedDateLocal == DateTimeOffset.MinValue ? "" : m.ReceivedDateLocal.LocalDateTime.ToString("yyyy-MM-dd HH:mm"),
                "",   // ApplyContact: the Confirmed box
                "",   // ApplyContact: the Success box
                m.GroupTitle ?? "",
                m.MessageThreadId.HasValue ? TopicLabel(m.GroupId, m.MessageThreadId) : "",
                m.SenderDisplay,
                name ?? "",
                "",   // SetStudentCell
                (m.IsEdited || m.IsEditedHere ? "✎ " : "") + OneLine(m.Text)
            };

            ListViewItem item;
            if (_rows.TryGetValue(key, out item))
            {
                for (int i = 0; i < cells.Length; i++) item.SubItems[i].Text = cells[i];
                item.Tag = m;
                SetStudentCell(item, name);
                return;
            }
            item = new ListViewItem(cells) { Tag = m, ToolTipText = m.Text, UseItemStyleForSubItems = false };
            SetStudentCell(item, name);
            _rows[key] = item;
            CodeChecks(() => AddRow(item, live));
        }

        private void AddRow(ListViewItem item, bool live)
        {
            if (live)
            {
                // The list keeps its top row when a row is put above it, so it would look scrolled down by one: at the top,
                // the new message is shown at once; scrolled down to read older ones, the list stays where it is.
                bool atTop = AtTop();
                _list.Items.Insert(0, item);
                while (_list.Items.Count > MaxRows)
                {
                    ListViewItem last = _list.Items[_list.Items.Count - 1];
                    var lm = (TelegramMessage)last.Tag;
                    _rows.Remove(lm.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + lm.MessageId.ToString(CultureInfo.InvariantCulture));
                    _list.Items.RemoveAt(_list.Items.Count - 1);
                }
                if (atTop) _list.EnsureVisible(0);
                int saved = _reader.Store.Snapshot().Count(ForActiveBot);
                if (NoFilter(_txtSearch.Text.Trim())) _lblCount.Text = Lang.F("{0} saved", saved.ToString("N0"));
                else _lblCount.Text = Lang.F("{0} of {1} match", _list.Items.Count.ToString("N0"), saved.ToString("N0"));
                _lblCount.ForeColor = Theme.TextSoft;
            }
            else _list.Items.Add(item);
        }

        /// <summary>The first row is the top one on screen (or the list is empty / not made yet).</summary>
        private bool AtTop()
        {
            if (_list.Items.Count == 0 || !_list.IsHandleCreated) return true;
            ListViewItem top = _list.TopItem;
            return top == null || top.Index == 0;
        }

        private bool Matches(TelegramMessage m, string query)
        {
            if (!MatchesTopic(m)) return false;
            if (!MatchesPrinted(m)) return false;
            if (!MatchesContacted(m)) return false;
            foreach (TickColumn tick in TickColumns) if (!MatchesTick(tick, m)) return false;
            if (string.IsNullOrEmpty(query)) return true;
            return Has(m.Text, query) || Has(m.GroupTitle, query) || Has(m.SenderDisplay, query)
                || (m.MessageThreadId.HasValue && Has(TopicLabel(m.GroupId, m.MessageThreadId), query));
        }

        // ===================== Topic =====================

        /// <summary>
        /// The bot whose groups and topics are shown: the connected one, else the one of the saved token (its id is the number
        /// before the ":"). Null when there is no token yet: every message is shown.
        /// </summary>
        private long? ActiveBotId()
        {
            if (_reader.IsActive && _reader.BotId.HasValue) return _reader.BotId;
            return SecureTokenProvider.BotIdOf(_settings.TelegramBotToken);
        }

        /// <summary>Read by the bot in use. Messages saved before the bot was recorded (no bot id) belong to every bot.</summary>
        private bool ForActiveBot(TelegramMessage m)
        {
            return !_shownBotId.HasValue || !m.BotId.HasValue || m.BotId == _shownBotId;
        }

        /// <summary>One group › topic: "t:<group id>/<topic id>", or "t:<group id>/-" for the messages outside topics.</summary>
        private static string BucketKey(long groupId, long? threadId)
        {
            return "t:" + groupId.ToString(CultureInfo.InvariantCulture) + "/"
                + (threadId.HasValue ? threadId.Value.ToString(CultureInfo.InvariantCulture) : "-");
        }

        private static string GroupKey(long groupId)
        {
            return "g:" + groupId.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The Printed box: Printed keeps the messages naming a student whose card is in print-history.csv; Not printed yet,
        /// those naming a student whose card is not (a message without a name after the phrases names no student: neither).
        /// </summary>
        private bool MatchesPrinted(TelegramMessage m)
        {
            if (_printedFilter == PrintedFilter.Any) return true;
            string name = TelegramNameFinder.Find(m.Text, _markers);
            if (name == null) return false;
            bool printed = _printed.ContainsKey(TelegramNameFinder.NameKey(name));
            return _printedFilter == PrintedFilter.Printed ? printed : !printed;
        }

        /// <summary>No topic, search or Printed choice in use: the list shows every message of the bot.</summary>
        private bool NoFilter(string query)
        {
            return query.Length == 0 && _topicFilter.Length == 0 && _printedFilter == PrintedFilter.Any
                && _contactFilter == ContactFilter.Any && TickColumns.All(t => t.Filter == TickFilter.Any);
        }

        /// <summary>
        /// The Confirmed / Success switch: the second choice keeps the messages with a ticked box; the third, the others.
        /// </summary>
        private static bool MatchesTick(TickColumn tick, TelegramMessage m)
        {
            if (tick.Filter == TickFilter.Any) return true;
            bool ticked = tick.IsTicked(m);
            return tick.Filter == TickFilter.Ticked ? ticked : !ticked;
        }

        /// <summary>The Contacted switch: Contacted keeps the ticked messages; Not contacted yet, the others.</summary>
        private bool MatchesContacted(TelegramMessage m)
        {
            if (_contactFilter == ContactFilter.Any) return true;
            bool contacted = _contacts != null && _contacts.ContactedAt(m.GroupId, m.MessageId).HasValue;
            return _contactFilter == ContactFilter.Contacted ? contacted : !contacted;
        }

        private bool MatchesTopic(TelegramMessage m)
        {
            if (_topicFilter.Length == 0) return true;
            return _topicFilter == GroupKey(m.GroupId) || _topicFilter == BucketKey(m.GroupId, m.MessageThreadId);
        }

        /// <summary>The topic's name when a message brought it, else "#id"; "(no topic)" for the messages outside topics.</summary>
        private string TopicLabel(long groupId, long? threadId)
        {
            if (!threadId.HasValue) return Lang.T("(no topic)");
            string name;
            if (_topicNames.TryGetValue(BucketKey(groupId, threadId), out name)) return name;
            return "#" + threadId.Value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Fills the Groups &amp; topics sidebar from <paramref name="all"/> (the messages of the bot in use), with the number
        /// of messages of each: every group and topic, then each group (by name) and, under a group that has forum topics,
        /// each topic. The choice in use stays chosen; when its group or topic is no longer in the messages, every message is
        /// shown again.
        /// </summary>
        private void FillTopics(List<TelegramMessage> all)
        {
            _topicNames.Clear();
            var titles = new Dictionary<long, string>();
            var threads = new Dictionary<long, List<long?>>();
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (TelegramMessage m in all.OrderBy(x => x.ReceivedDateLocal))   // the newest title and topic name win
            {
                titles[m.GroupId] = string.IsNullOrEmpty(m.GroupTitle) ? m.GroupId.ToString(CultureInfo.InvariantCulture) : m.GroupTitle;
                List<long?> list;
                if (!threads.TryGetValue(m.GroupId, out list)) threads[m.GroupId] = list = new List<long?>();
                if (!list.Contains(m.MessageThreadId)) list.Add(m.MessageThreadId);
                if (!string.IsNullOrEmpty(m.TopicName)) _topicNames[BucketKey(m.GroupId, m.MessageThreadId)] = m.TopicName;
                foreach (string key in new[] { GroupKey(m.GroupId), BucketKey(m.GroupId, m.MessageThreadId) })
                {
                    int n;
                    counts.TryGetValue(key, out n);
                    counts[key] = n + 1;
                }
            }

            var choices = new List<TopicChoice>
            {
                new TopicChoice { Key = "", Text = Lang.T("All groups and topics"), Kind = TopicKind.All, Count = all.Count }
            };
            foreach (KeyValuePair<long, string> g in titles.OrderBy(t => t.Value, StringComparer.CurrentCultureIgnoreCase))
            {
                string groupKey = GroupKey(g.Key);
                choices.Add(new TopicChoice { Key = groupKey, Text = g.Value, Kind = TopicKind.Group, Count = counts[groupKey] });
                List<long?> list = threads[g.Key].OrderBy(t => t.HasValue).ThenBy(t => t ?? 0).ToList();   // no topic first
                if (list.Count == 1 && !list[0].HasValue) continue;   // a group without forum topics: the group row says it all
                foreach (long? t in list)
                {
                    string key = BucketKey(g.Key, t);
                    choices.Add(new TopicChoice { Key = key, Text = TopicLabel(g.Key, t), Kind = TopicKind.Topic, Count = counts[key] });
                }
            }

            int keep = choices.FindIndex(c => c.Key == _topicFilter);
            if (keep < 0)
            {
                keep = 0;
                _topicFilter = "";
            }
            bool sameRows = _topics.Count == choices.Count
                && _topics.Select(c => c.Key + "\n" + c.Text).SequenceEqual(choices.Select(c => c.Key + "\n" + c.Text));
            _fillingTopics = true;
            try
            {
                if (sameRows)
                {
                    // Only the counts changed (a live message): no flicker, the scroll position stays.
                    for (int i = 0; i < choices.Count; i++) _topics[i].Count = choices[i].Count;
                    _topicList.Invalidate();
                }
                else
                {
                    int top = _topicList.TopIndex;
                    _topics = choices;
                    _topicList.BeginUpdate();
                    try
                    {
                        _topicList.Items.Clear();
                        _topicList.Items.AddRange(choices.ToArray<object>());
                    }
                    finally
                    {
                        _topicList.EndUpdate();
                    }
                    if (top > 0 && top < choices.Count) _topicList.TopIndex = top;
                }
                if (_topicList.SelectedIndex != keep) _topicList.SelectedIndex = keep;
            }
            finally
            {
                _fillingTopics = false;
            }
        }

        /// <summary>Fills the sidebar again from the saved messages and shows the topic names learnt in the Topic column.</summary>
        private void RefreshTopics()
        {
            FillTopics(_reader.Store.Snapshot().Where(ForActiveBot).ToList());
            foreach (ListViewItem row in _list.Items)
            {
                var rm = (TelegramMessage)row.Tag;
                if (rm.MessageThreadId.HasValue) row.SubItems[TopicColumn].Text = TopicLabel(rm.GroupId, rm.MessageThreadId);
            }
        }

        // ===================== Sidebar drawing =====================

        private static readonly Font GroupFont = Theme.UiFont(9.75f, true);

        private void InvalidateTopic(int index)
        {
            if (index >= 0 && index < _topicList.Items.Count) _topicList.Invalidate(_topicList.GetItemRectangle(index));
        }

        /// <summary>
        /// One sidebar row: a soft accent band with a bar at the left for the choice in use, a lighter one under the mouse;
        /// the icon (all messages, a group) or "#" (a topic, indented under its group), the name and the count in a pill.
        /// </summary>
        private void DrawTopic(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _topics.Count) return;
            TopicChoice c = _topics[e.Index];
            Graphics g = e.Graphics;
            Rectangle r = e.Bounds;
            using (var back = new SolidBrush(Theme.Surface)) g.FillRectangle(back, r);
            Theme.HighQuality(g);

            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool hover = e.Index == _hoverTopic;
            var band = new RectangleF(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            if (selected || hover)
                using (GraphicsPath p = Theme.RoundRect(band, 8))
                using (var b = new SolidBrush(selected ? Theme.AccentSoft : Theme.SurfaceHover))
                    g.FillPath(b, p);
            if (selected)
                using (GraphicsPath p = Theme.RoundRect(new RectangleF(band.X, band.Y + 7, 3, band.Height - 14), 1.5f))
                using (var bar = new SolidBrush(Theme.Accent))
                    g.FillPath(bar, p);

            float indent = c.Kind == TopicKind.Topic ? 22 : 0;
            var icon = new RectangleF(r.X + 8 + indent, r.Y, 24, r.Height);
            Color iconInk = selected ? Theme.Accent : Theme.TextMuted;
            if (c.Kind == TopicKind.Topic) Theme.DrawText(g, "#", Theme.Nav, iconInk, icon, StringAlignment.Center);
            else Theme.DrawIcon(g, c.Kind == TopicKind.All ? Theme.IcoMessage : Theme.IcoGroup, 15f, iconInk, icon);

            string count = c.Count.ToString("N0");
            float countW = g.MeasureString(count, Theme.Small).Width + 10;
            var pill = new RectangleF(r.Right - countW - 8, r.Y + (r.Height - 20) / 2f, countW, 20);
            using (GraphicsPath p = Theme.RoundRect(pill, 10))
            using (var b = new SolidBrush(selected ? Theme.Surface : Theme.Tile))
                g.FillPath(b, p);
            Theme.DrawText(g, count, Theme.Small, selected ? Theme.Accent : Theme.TextSoft, pill, StringAlignment.Center);

            Color ink = selected ? Theme.Accent : c.Kind == TopicKind.Topic ? Theme.TextSoft : Theme.TextMain;
            Font font = c.Kind == TopicKind.Topic ? Theme.Nav : GroupFont;
            Theme.DrawText(g, c.Text, font, ink, new RectangleF(icon.Right + 4, r.Y, Math.Max(10, pill.X - icon.Right - 10), r.Height));
        }

        // ===================== Columns =====================

        /// <summary>
        /// One group chosen in the sidebar: the Group column says nothing and is hidden; one topic: the Topic column too.
        /// Sized only when the kind of choice changes, so widths the user dragged stay. The Message column takes the rest.
        /// </summary>
        private void SizeColumns()
        {
            string kind = _topicFilter.Length == 0 ? "" : _topicFilter.Substring(0, 2);
            if (kind != _columnsFor)
            {
                _columnsFor = kind;
                _list.Columns[GroupColumn].Width = kind.Length == 0 ? 150 : 0;
                _list.Columns[TopicColumn].Width = kind == "t:" ? 0 : 130;
            }
            FitMessageColumn();
        }

        private bool _fitting;

        private void FitMessageColumn()
        {
            if (_fitting || _list.Columns.Count <= MessageColumn) return;
            _fitting = true;
            try
            {
                int others = 0;
                for (int i = 0; i < _list.Columns.Count; i++) if (i != MessageColumn) others += _list.Columns[i].Width;
                int width = Math.Max(160, _list.ClientSize.Width - others - 4);
                if (_list.Columns[MessageColumn].Width != width) _list.Columns[MessageColumn].Width = width;
            }
            finally
            {
                _fitting = false;
            }
        }

        private static bool Has(string text, string query)
        {
            return text != null && text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private static string OneLine(string text)
        {
            return (text ?? "").Replace("\r\n", " ⏎ ").Replace('\n', ' ').Replace('\r', ' ');
        }

        // ===================== Name after =====================

        /// <summary>
        /// The Name after phrases changed on Bot Settings… (here, or from the Telegram menu while the reader was shown): the
        /// names of the listed messages are found again. True when they had changed.
        /// </summary>
        private bool SyncMarkers()
        {
            if (string.Equals(_settings.TelegramNameMarkers, _markersText, StringComparison.Ordinal)) return false;
            _markersText = _settings.TelegramNameMarkers;
            _markers = TelegramNameFinder.ParseMarkers(_markersText);
            return true;
        }

        // ===================== Actions =====================

        private List<TelegramMessage> SelectedMessages()
        {
            return _list.SelectedItems.Cast<ListViewItem>().Select(i => (TelegramMessage)i.Tag).ToList();
        }

        /// <summary>Copies the text of the selected messages (one per paragraph) to the clipboard.</summary>
        private void CopySelected()
        {
            List<TelegramMessage> picked = SelectedMessages();
            if (picked.Count == 0) return;
            CopyToClipboard(string.Join("\r\n\r\n", picked.Select(m => m.Text)));
        }

        /// <summary>Copies the student name of the selected messages (one per line), found after the "Name after" phrases.</summary>
        private void CopyName()
        {
            List<TelegramMessage> picked = SelectedMessages();
            if (picked.Count == 0)
            {
                Flash(Lang.T("Select a message first."), Theme.Warning);
                return;
            }
            List<string> names = picked.Select(m => TelegramNameFinder.Find(m.Text, _markers)).Where(n => n != null).ToList();
            if (names.Count == 0)
            {
                Flash(Lang.T("No name found in the selected message. Add the words that come before the name under Name after in Bot Settings."), Theme.Warning);
                return;
            }
            CopyToClipboard(string.Join("\r\n", names));
        }

        private const string IcoScript = "\uE943";   // Code (Segoe Fluent Icons / MDL2 Assets): Copy SQL Script

        /// <summary>
        /// Copies an SQL filter that chooses the students named in <paramref name="messages"/> (the button: every message the
        /// list shows; right-click: the selected ones), in their order:
        /// <c>[NPIC-ID] IN (…) ORDER BY FIELD([NPIC-ID])</c>. A name no student has, or several students have, is left out of
        /// the IN list and written in a comment, so a wrong card is never chosen unseen.
        /// </summary>
        private void CopySqlScript(List<TelegramMessage> messages)
        {
            if (messages.Count == 0)
            {
                Flash(Lang.T("No messages in the list."), Theme.Warning);
                return;
            }
            List<string> names = messages.Select(m => TelegramNameFinder.Find(m.Text, _markers)).Where(n => n != null)
                .GroupBy(TelegramNameFinder.NameKey).Select(g => g.First()).ToList();
            if (names.Count == 0)
            {
                Flash(Lang.T("No name found in these messages. Add the words that come before the name under Name after in Bot Settings."), Theme.Warning);
                return;
            }

            var ids = new List<string>();
            var notes = new List<string>();
            List<List<Student>> matches = _studentsNamed(names);
            for (int n = 0; n < names.Count; n++)
            {
                string name = names[n];
                List<Student> found = matches[n].Where(s => !string.IsNullOrWhiteSpace(s.StudentId)).ToList();
                if (found.Count == 0)
                    notes.Add(Lang.F("Not found: {0}", name));
                else if (found.Count > 1)
                    notes.Add(Lang.F("Several students named {0}: {1}", name,
                        string.Join(", ", found.Take(10).Select(s => s.StudentId.Trim())) + (found.Count > 10 ? ", …" : "")));
                else if (!ids.Contains(found[0].StudentId.Trim(), StringComparer.OrdinalIgnoreCase))
                    ids.Add(found[0].StudentId.Trim());
            }
            if (ids.Count == 0)
            {
                // A script of comments only would choose every student.
                Flash(Lang.T("No script copied: no name matches exactly one student.") + "  " + string.Join(" · ", notes.Take(3)), Theme.Warning);
                return;
            }

            string column = StudentSqlFilter.QuoteIfNeeded(StudentColumns.StudentId);
            var lines = new List<string> { "-- " + Lang.F("Students from Telegram messages: {0}", ids.Count.ToString("N0")) };
            lines.AddRange(notes.Select(n => "-- " + n));
            lines.Add(column + " IN (" + string.Join(", ", ids.Select(StudentSqlFilter.Literal)) + ")");
            lines.Add("ORDER BY FIELD(" + column + ")");
            if (!CopyToClipboard(string.Join("\r\n", lines))) return;
            if (notes.Count == 0)
                Flash(Lang.F("SQL script copied, students: {0}", ids.Count.ToString("N0")), Theme.Success);
            else
                Flash(Lang.F("SQL script copied, students: {0}; names left out: {1} (see the script's comments)",
                    ids.Count.ToString("N0"), notes.Count.ToString("N0")), Theme.Warning);
        }

        private const string IcoContact = "\uE77B";   // Contact (Segoe Fluent Icons / MDL2 Assets): Copy Username

        /// <summary>The sender's Telegram "@username", or their Telegram name ("First Last") when they have none; null when neither is known.</summary>
        private static string SenderHandle(TelegramMessage m)
        {
            if (!string.IsNullOrWhiteSpace(m.SenderUsername)) return "@" + m.SenderUsername.Trim().TrimStart('@');
            string name = ((m.SenderFirstName ?? "") + " " + (m.SenderLastName ?? "")).Trim();
            return name.Length > 0 ? name : null;
        }

        /// <summary>
        /// Copies the sender of each selected message (one per line, each once): the Telegram @username, or the Telegram
        /// name when the sender has no username.
        /// </summary>
        private void CopyUsername()
        {
            List<TelegramMessage> picked = SelectedMessages();
            if (picked.Count == 0)
            {
                Flash(Lang.T("Select a message first."), Theme.Warning);
                return;
            }
            List<string> users = picked.Select(SenderHandle).Where(u => u != null)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (users.Count == 0)
            {
                Flash(Lang.T("The sender of the selected message has no Telegram username or name."), Theme.Warning);
                return;
            }
            CopyToClipboard(string.Join("\r\n", users));
        }

        /// <summary>Find Student (button, Enter): the student named in the first selected message.</summary>
        private void FindStudent()
        {
            TelegramMessage m = SelectedMessages().FirstOrDefault();
            if (m == null)
            {
                Flash(Lang.T("Select a message first."), Theme.Warning);
                return;
            }
            FindStudent(m);
        }

        /// <summary>Shows the card of the student named in <paramref name="m"/>, found after the Name after phrases.</summary>
        private void FindStudent(TelegramMessage m)
        {
            string name = TelegramNameFinder.Find(m.Text, _markers);
            if (name == null)
            {
                Flash(Lang.T("No name found in the selected message. Add the words that come before the name under Name after in Bot Settings."), Theme.Warning);
                return;
            }
            if (_findStudent != null) _findStudent(name);
        }

        /// <summary>
        /// Clear: deletes from messages.json, after asking, every message the list shows — of the bot, topic and search in
        /// use (also those past the <see cref="MaxRows"/> shown). Messages that arrive afterwards are kept.
        /// </summary>
        private void ClearMessages()
        {
            if (!_canManage) return;
            string query = _txtSearch.Text.Trim();
            List<TelegramMessage> doomed = _reader.Store.Snapshot().Where(ForActiveBot).Where(m => Matches(m, query)).ToList();
            if (doomed.Count == 0)
            {
                Flash(Lang.T("No messages to clear."), Theme.Warning);
                return;
            }
            bool everything = NoFilter(query);
            string count = doomed.Count.ToString("N0");
            string ask = everything
                ? Lang.F("Delete all {0} saved messages from messages.json?", count)
                : Lang.F("Delete the {0} messages shown (of the topic and search in use) from messages.json?", count);
            ask += "\n\n" + Lang.T("This cannot be undone.");
            int removed = DeleteMessages(doomed, ask);
            if (removed >= 0) Flash(Lang.F("{0} messages cleared.", removed.ToString("N0")), Theme.Success);
        }

        /// <summary>Delete Message (right-click): deletes the selected messages from messages.json, after asking.</summary>
        private void DeleteSelected()
        {
            if (!_canManage) return;
            List<TelegramMessage> picked = SelectedMessages();
            if (picked.Count == 0) return;
            string ask = picked.Count == 1
                ? Lang.F("Delete this message from messages.json?\n\n{0}", OneLine(Shorten(picked[0].Text, 200)))
                : Lang.F("Delete the {0} selected messages from messages.json?", picked.Count.ToString("N0"));
            ask += "\n\n" + Lang.T("This cannot be undone.");
            int removed = DeleteMessages(picked, ask);
            if (removed >= 0) Flash(Lang.F("{0} messages deleted.", removed.ToString("N0")), Theme.Success);
        }

        /// <summary>
        /// Asks <paramref name="ask"/> (No by default), then deletes <paramref name="messages"/> from messages.json and fills
        /// the list again. How many were deleted; -1 when not asked to or the file could not be saved (the user was told).
        /// </summary>
        private int DeleteMessages(List<TelegramMessage> messages, string ask)
        {
            if (AppDialog.Show(this, ask, Lang.T(Caption), MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return -1;

            int removed;
            try
            {
                removed = _reader.Store.Remove(messages);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                AppDialog.Show(this, ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return -1;
            }
            LoadMessages(false);
            return removed;
        }

        private static string Shorten(string text, int max)
        {
            text = text ?? "";
            return text.Length > max ? text.Substring(0, max) + "…" : text;
        }

        // ===================== Create Topic =====================

        /// <summary>
        /// Create Topic…: the students named in the selected messages whose card is printed (once each, in list order), posted
        /// in a forum topic of a group chosen on <see cref="TelegramCreateTopicForm"/>: the topic with that name when the group
        /// has it, else a new one the bot creates.
        /// </summary>
        private void CreateTopic()
        {
            if (!_canManage) return;
            List<TelegramMessage> picked = _list.SelectedItems.Cast<ListViewItem>().OrderBy(i => i.Index)
                .Select(i => (TelegramMessage)i.Tag).ToList();
            if (picked.Count == 0)
            {
                Flash(Lang.T("Select the messages of the students first."), Theme.Warning);
                return;
            }
            if (string.IsNullOrEmpty(_settings.TelegramBotToken))
            {
                ShowBotSettings();   // no bot yet: paste its token there
                return;
            }

            RefreshPrinted();
            var students = new List<TelegramCreateTopicForm.StudentEntry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var notPrinted = new List<string>();
            int noName = 0;
            foreach (TelegramMessage m in picked)
            {
                string name = TelegramNameFinder.Find(m.Text, _markers);
                if (name == null)
                {
                    noName++;
                    continue;
                }
                PrintedInfo info;
                if (!_printed.TryGetValue(TelegramNameFinder.NameKey(name), out info))
                {
                    if (!notPrinted.Contains(name)) notPrinted.Add(name);
                    continue;
                }
                string id = string.IsNullOrWhiteSpace(info.StudentId) ? TelegramNameFinder.NameKey(name) : info.StudentId.Trim();
                if (!seen.Add(id)) continue;
                students.Add(new TelegramCreateTopicForm.StudentEntry { Key = id, Text = StudentLine(info, name) });
            }

            if (students.Count == 0)
            {
                Flash(notPrinted.Count > 0
                    ? Lang.T("None of the selected students has a printed card yet.")
                    : Lang.T("No name found in the selected message. Add the words that come before the name under Name after in Bot Settings."),
                    Theme.Warning);
                return;
            }

            List<TelegramCreateTopicForm.GroupChoice> groups = _reader.Store.Snapshot().Where(ForActiveBot)
                .OrderBy(m => m.ReceivedDateLocal)
                .GroupBy(m => m.GroupId)
                .Select(g => new TelegramCreateTopicForm.GroupChoice
                {
                    Id = g.Key,
                    Title = g.Select(m => m.GroupTitle).LastOrDefault(t => !string.IsNullOrEmpty(t)) ?? g.Key.ToString(CultureInfo.InvariantCulture)
                })
                .OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList();

            TelegramPostLog log;
            try
            {
                log = TelegramPostLog.Load(_reader.Store.FilePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Without it, students already posted could be posted again: do not send.
                AppDialog.Show(this, Lang.F("Cannot read {0}:", Path.Combine(Path.GetDirectoryName(_reader.Store.FilePath) ?? "", "posted-students.tsv"))
                    + " " + ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var notes = new List<string>();
            if (notPrinted.Count > 0)
                notes.Add(Lang.F("Left out, card not printed yet: {0}", string.Join(", ", notPrinted)));
            if (noName > 0)
                notes.Add(Lang.F("Left out, no name found: {0} messages", noName));
            string topicName = Lang.F("Printed cards {0}", DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            long? bot = ActiveBotId();
            using (var form = new TelegramCreateTopicForm(_reader, _settings.TelegramBotToken, groups, picked[0].GroupId,
                KnownTopics(bot), (g, t, n) => RememberTopic(bot, g, t, n), (g, t) => ForgetTopic(bot, g, t),
                log, topicName, Lang.T("Student cards printed and ready to collect:"), students,
                notes.Count == 0 ? null : string.Join("\n", notes)))
            {
                if (form.ShowDialog(FindForm()) == DialogResult.OK && !IsDisposed) Flash(form.Result, Theme.Success);
            }
        }

        /// <summary>Sent History…: every student posted with Create Topic…, newest first.</summary>
        private void ShowSentHistory()
        {
            TelegramPostLog log;
            try
            {
                log = TelegramPostLog.Load(_reader.Store.FilePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.F("Cannot read {0}:", Path.Combine(Path.GetDirectoryName(_reader.Store.FilePath) ?? "", "posted-students.tsv"))
                    + " " + ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Names for the lines written before the log kept them: the newest the saved messages and made topics know.
            var groupTitles = new Dictionary<long, string>();
            foreach (TelegramMessage m in _reader.Store.Snapshot().OrderBy(x => x.ReceivedDateLocal))
                if (!string.IsNullOrEmpty(m.GroupTitle)) groupTitles[m.GroupId] = m.GroupTitle;
            var topicNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (TelegramCreateTopicForm.KnownTopic t in KnownTopics(null).AsEnumerable().Reverse())   // newest wins
                topicNames[t.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + t.ThreadId.ToString(CultureInfo.InvariantCulture)] = t.Name;

            using (var form = new TelegramSentHistoryForm(log, groupTitles, topicNames)) form.ShowDialog(FindForm());
        }

        /// <summary>One topic Create Topic… made, as kept in <see cref="AppSettings.TelegramCreatedTopics"/>.</summary>
        private sealed class CreatedTopic
        {
            public long? BotId;
            public long GroupId, ThreadId;
            public string Name;
            public bool Gone;   // found deleted in Telegram: never posted to again, though old messages still name it
        }

        private List<CreatedTopic> CreatedTopics()
        {
            var list = new List<CreatedTopic>();
            foreach (string line in (_settings.TelegramCreatedTopics ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = line.Split('\t');
                long bot, group, thread;
                if (f.Length < 4 || !long.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out group)
                    || !long.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out thread))
                    continue;
                list.Add(new CreatedTopic
                {
                    BotId = long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out bot) ? bot : (long?)null,
                    GroupId = group, ThreadId = thread, Name = f[3], Gone = f.Length > 4 && f[4] == "gone"
                });
            }
            return list;
        }

        private void SaveCreatedTopics(List<CreatedTopic> list)
        {
            _settings.TelegramCreatedTopics = string.Join("\n", list.Select(t =>
                (t.BotId.HasValue ? t.BotId.Value.ToString(CultureInfo.InvariantCulture) : "") + "\t"
                + t.GroupId.ToString(CultureInfo.InvariantCulture) + "\t" + t.ThreadId.ToString(CultureInfo.InvariantCulture) + "\t"
                + (t.Name ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ') + (t.Gone ? "\tgone" : "")));
            _saveSettings();
        }

        /// <summary>
        /// The forum topics known in the bot's groups, newest first: those Create Topic… made (newest first), then those of
        /// the saved messages (by their newest message). A topic renamed in Telegram goes by the name its messages bring.
        /// </summary>
        private List<TelegramCreateTopicForm.KnownTopic> KnownTopics(long? bot)
        {
            var fromMessages = _reader.Store.Snapshot()
                .Where(m => ForActiveBot(m) && m.MessageThreadId.HasValue && !string.IsNullOrEmpty(m.TopicName))
                .OrderByDescending(m => m.ReceivedDateLocal)
                .GroupBy(m => new { m.GroupId, Thread = m.MessageThreadId.Value })
                .Select(g => new TelegramCreateTopicForm.KnownTopic { GroupId = g.Key.GroupId, ThreadId = g.Key.Thread, Name = g.First().TopicName })
                .ToList();
            List<CreatedTopic> created = CreatedTopics();
            fromMessages.RemoveAll(k => created.Any(t => t.Gone && t.GroupId == k.GroupId && t.ThreadId == k.ThreadId));
            var known = created
                .Where(t => !t.Gone && (!bot.HasValue || !t.BotId.HasValue || t.BotId == bot))
                .Where(t => !fromMessages.Any(k => k.GroupId == t.GroupId && k.ThreadId == t.ThreadId))
                .Select(t => new TelegramCreateTopicForm.KnownTopic { GroupId = t.GroupId, ThreadId = t.ThreadId, Name = t.Name })
                .ToList();
            known.AddRange(fromMessages);
            return known;
        }

        private void RememberTopic(long? bot, long groupId, long threadId, string name)
        {
            List<CreatedTopic> list = CreatedTopics();
            list.RemoveAll(t => t.GroupId == groupId && t.ThreadId == threadId);
            list.Insert(0, new CreatedTopic { BotId = bot, GroupId = groupId, ThreadId = threadId, Name = name });
            SaveCreatedTopics(list);
        }

        /// <summary>A known topic was found deleted in Telegram: kept, marked, so it is not tried again.</summary>
        private void ForgetTopic(long? bot, long groupId, long threadId)
        {
            List<CreatedTopic> list = CreatedTopics();
            list.RemoveAll(t => t.GroupId == groupId && t.ThreadId == threadId);
            list.Add(new CreatedTopic { BotId = bot, GroupId = groupId, ThreadId = threadId, Name = "", Gone = true });
            SaveCreatedTopics(list);
        }

        /// <summary>"សុខ ដារ៉ា — SOK DARA (e20240012)": the names and ID of the last print, else the name found in the message.</summary>
        private static string StudentLine(PrintedInfo info, string found)
        {
            var names = new List<string>();
            if (!string.IsNullOrWhiteSpace(info.NameKh)) names.Add(info.NameKh.Trim());
            if (!string.IsNullOrWhiteSpace(info.NameEn)) names.Add(info.NameEn.Trim());
            if (names.Count == 0) names.Add(found);
            string line = string.Join(" — ", names);
            if (!string.IsNullOrWhiteSpace(info.StudentId)) line += " (" + info.StudentId.Trim() + ")";
            return line;
        }

        // ===================== Printed =====================

        /// <summary>
        /// Reads print-history.csv again when it changed (or the workspace did): the Khmer and English names of every
        /// student printed, with the last time and how many times. True when it was read again.
        /// </summary>
        private bool RefreshPrinted()
        {
            string path = PrintHistory.FilePath;
            DateTime stamp;
            try
            {
                stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
            if (path == _printedPath && stamp == _printedStamp) return false;
            _printedPath = path;
            _printedStamp = stamp;

            var map = new Dictionary<string, PrintedInfo>(StringComparer.Ordinal);
            try
            {
                foreach (PrintRecord r in PrintHistory.Load())
                    foreach (string key in new[] { TelegramNameFinder.NameKey(r.NameKh), TelegramNameFinder.NameKey(r.NameEn) })
                    {
                        if (key.Length == 0) continue;
                        PrintedInfo info;
                        if (!map.TryGetValue(key, out info)) map[key] = info = new PrintedInfo();
                        if (r.PrintedAt >= info.Last)
                        {
                            info.Last = r.PrintedAt;
                            info.StudentId = r.StudentId;
                            info.NameKh = r.NameKh;
                            info.NameEn = r.NameEn;
                        }
                        if (r.IsFront) info.Times++;
                    }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                // No note rather than no reader: the print history page shows what is wrong with the file.
            }
            _printed = map;
            return true;
        }

        /// <summary>
        /// The Student cell of a row: "Find Student ›" (blue) for a name not printed yet, "✓ Printed 2026-12-10 ›" (orange)
        /// for a name whose card is already in the print history, with when and how often in the row's tooltip.
        /// </summary>
        private void SetStudentCell(ListViewItem item, string name)
        {
            var m = (TelegramMessage)item.Tag;
            ListViewItem.ListViewSubItem cell = item.SubItems[FindColumn];
            PrintedInfo printed;
            if (name == null)
            {
                cell.Text = "";
                item.ToolTipText = m.Text;
            }
            else if (_printed.TryGetValue(TelegramNameFinder.NameKey(name), out printed))
            {
                int times = Math.Max(1, printed.Times);
                cell.Text = Lang.F("✓ Printed {0} ›", printed.Last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                cell.ForeColor = Theme.Warning;
                string when = printed.Last.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                item.ToolTipText = (times == 1
                        ? Lang.F("The card of {0} was already printed on {1}.", name, when)
                        : Lang.F("The card of {0} was already printed {1} times, last on {2}.", name, times, when))
                    + "\n\n" + m.Text;
            }
            else
            {
                cell.Text = Lang.T("Find Student ›");
                cell.ForeColor = Theme.Accent;   // reads as a link
                item.ToolTipText = m.Text;
            }
            if (m.IsEditedHere)
                item.ToolTipText += "\n\n" + Lang.T("✎ Edited in Card Studio. Telegram sent:") + "\n" + m.OriginalText;
            ApplyContact(item);
        }

        // ===================== Edit Message =====================

        /// <summary>
        /// Edit Message… (button, F2, right-click): changes the text of the first selected message as saved in messages.json.
        /// The row shows the new text, and the student name found in it, at once.
        /// </summary>
        private void EditMessage()
        {
            if (!_canManage) return;
            ListViewItem item = _list.SelectedItems.Cast<ListViewItem>().OrderBy(i => i.Index).FirstOrDefault();
            if (item == null)
            {
                Flash(Lang.T("Select a message first."), Theme.Warning);
                return;
            }
            var m = (TelegramMessage)item.Tag;
            string text;
            using (var form = new TelegramEditMessageForm(m, _markers))
            {
                if (form.ShowDialog(FindForm()) != DialogResult.OK || IsDisposed) return;
                text = form.MessageText;
            }

            TelegramMessage saved;
            try
            {
                saved = _reader.Store.EditText(m, text);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                AppDialog.Show(this, ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (saved == null)
            {
                Flash(Lang.T("This message is no longer saved."), Theme.Warning);
                LoadMessages(false);
                return;
            }
            if (ReferenceEquals(saved, item.Tag) || (saved.Text == m.Text && saved.OriginalText == m.OriginalText))
            {
                item.Tag = saved;
                return;   // nothing changed
            }
            AddOrUpdate(saved, false);   // the row of this message: new text, name and Student cell
            Flash(saved.IsEditedHere ? Lang.T("Message saved.") : Lang.T("Message put back as Telegram sent it."), Theme.Success);
        }

        // ===================== Contacted =====================

        /// <summary>Reads contacted.tsv again when it changed (or messages.json moved). True when it was read again.</summary>
        private bool RefreshContacts()
        {
            string path = TelegramContactLog.PathFor(_reader.Store.FilePath);
            DateTime stamp;
            try
            {
                stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
            if (_contacts != null && path == _contactsPath && stamp == _contactsStamp) return false;
            _contactsPath = path;
            _contactsStamp = stamp;
            try
            {
                _contacts = TelegramContactLog.Load(_reader.Store.FilePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (_contacts == null) _contacts = TelegramContactLog.Empty(_reader.Store.FilePath);
            }
            return true;
        }

        /// <summary>
        /// The row's Contacted box, and a green row with "✓ Contacted on …" in its tooltip when the student of the message was
        /// contacted already. Called after the tooltip of the Student cell is set.
        /// </summary>
        private void ApplyContact(ListViewItem item)
        {
            var m = (TelegramMessage)item.Tag;
            DateTime? at = _contacts == null ? null : _contacts.ContactedAt(m.GroupId, m.MessageId);
            bool contacted = at.HasValue;
            if (item.Checked != contacted) CodeChecks(() => item.Checked = contacted);
            Color back = contacted ? Theme.SuccessSoft : Theme.Surface;
            item.BackColor = back;
            foreach (ListViewItem.ListViewSubItem cell in item.SubItems) cell.BackColor = back;
            if (contacted)
                item.ToolTipText = (at.Value == DateTime.MinValue
                        ? Lang.T("✓ Contacted already.")
                        : Lang.F("✓ Contacted on {0}.", at.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)))
                    + "\n\n" + item.ToolTipText;

            // The Confirmed and Success boxes: "☑" in green when ticked, else an empty "☐". Their tooltip lines go on top,
            // in column order, with "✓ Contacted on …" (no blank line between them).
            var lines = new List<string>();
            foreach (TickColumn tick in TickColumns)
            {
                DateTime? tickedAt = tick.TickedAt(m);
                ListViewItem.ListViewSubItem box = item.SubItems[tick.Column];
                box.Text = tickedAt.HasValue ? "☑" : "☐";
                box.ForeColor = tickedAt.HasValue ? Theme.Success : Theme.TextMuted;
                if (tickedAt.HasValue)
                    lines.Add(tickedAt.Value == DateTime.MinValue
                        ? Lang.T(tick.TipTicked)
                        : Lang.F(tick.TipTickedOn, tickedAt.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
            }
            if (lines.Count > 0)
                item.ToolTipText = string.Join("\n", lines) + (contacted ? "\n" : "\n\n") + item.ToolTipText;
        }

        /// <summary>
        /// Marks the students of these rows as contacted (or not) in contacted.tsv, then checks and colours the rows. When
        /// the file cannot be written the rows go back to what they were.
        /// </summary>
        private void SetContacted(List<ListViewItem> items, bool contacted)
        {
            if (items.Count == 0) return;
            RefreshContacts();
            int changed;
            try
            {
                changed = _contacts.Set(items.Select(i => (TelegramMessage)i.Tag)
                    .Select(m => new KeyValuePair<long, long>(m.GroupId, m.MessageId)).ToList(), contacted);
                _contactsStamp = File.Exists(_contactsPath) ? File.GetLastWriteTimeUtc(_contactsPath) : DateTime.MinValue;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                changed = -1;
                BeginInvoke((Action)(() =>
                {
                    if (IsDisposed) return;
                    foreach (ListViewItem i in items) RestyleRow(i);
                    AppDialog.Show(this, Lang.F("Cannot save {0}:", _contactsPath) + " " + ex.Message, Lang.T(Caption),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }));
            }
            if (changed < 0) return;
            foreach (ListViewItem i in items) RestyleRow(i);
            if (changed == 0) return;
            string note = contacted
                ? Lang.F("{0} marked as contacted.", changed.ToString("N0"))
                : Lang.F("{0} marked as not contacted.", changed.ToString("N0"));
            if (_contactFilter == ContactFilter.Any)
            {
                Flash(note, Theme.Success);
                return;
            }
            // The Contacted switch is in use: the rows just ticked (or unticked) leave the list. Not from inside the
            // check box's own event, which may still be running.
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed) return;
                LoadMessages(false);
                Flash(note, Theme.Success);
            }));
        }

        /// <summary>The Student cell, tooltip, Contacted box and colour of a row again.</summary>
        private void RestyleRow(ListViewItem item)
        {
            SetStudentCell(item, TelegramNameFinder.Find(((TelegramMessage)item.Tag).Text, _markers));
        }

        // ===================== Confirmed and Success =====================

        /// <summary>The Confirmed / Success switch in the header shows the messages of its choice.</summary>
        private void HookTickFilter(SegmentPicker picker, TickColumn tick)
        {
            picker.SelectedIndexChanged += (s, e) =>
            {
                if (picker.SelectedIndex < 0) return;
                var chosen = (TickFilter)picker.SelectedIndex;
                if (chosen == tick.Filter) return;
                tick.Filter = chosen;
                LoadMessages(false);
            };
        }

        /// <summary>Reads the file of <paramref name="tick"/> again when it changed (or messages.json moved). True when it was read again.</summary>
        private bool RefreshTicks(TickColumn tick)
        {
            string messages = _reader.Store.FilePath;
            string path = TelegramContactLog.PathFor(messages, tick.FileName);
            DateTime stamp;
            try
            {
                stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
            if (tick.Log != null && path == tick.Path && stamp == tick.Stamp) return false;
            tick.Path = path;
            tick.Stamp = stamp;
            try
            {
                tick.Log = TelegramContactLog.Load(messages, tick.FileName);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                if (tick.Log == null) tick.Log = TelegramContactLog.Empty(messages, tick.FileName);
            }
            return true;
        }

        private static bool IsTicked(TickColumn tick, ListViewItem item)
        {
            return tick.IsTicked((TelegramMessage)item.Tag);
        }

        /// <summary>
        /// A click on a Confirmed / Success box, or Ctrl+Space / Shift+Space: unticks the rows when all of them are ticked,
        /// else ticks them all.
        /// </summary>
        private void ToggleTicked(TickColumn tick, List<ListViewItem> items)
        {
            if (items.Count == 0) return;
            RefreshTicks(tick);
            SetTicked(tick, items, !items.All(i => IsTicked(tick, i)));
        }

        /// <summary>
        /// Ticks (or unticks) the <paramref name="tick"/> box of these rows in its file, then shows their boxes again.
        /// When the file cannot be written the rows stay as they were.
        /// </summary>
        private void SetTicked(TickColumn tick, List<ListViewItem> items, bool ticked)
        {
            if (items.Count == 0) return;
            RefreshTicks(tick);
            int changed;
            try
            {
                changed = tick.Log.Set(items.Select(i => (TelegramMessage)i.Tag)
                    .Select(m => new KeyValuePair<long, long>(m.GroupId, m.MessageId)).ToList(), ticked);
                tick.Stamp = File.Exists(tick.Path) ? File.GetLastWriteTimeUtc(tick.Path) : DateTime.MinValue;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.F("Cannot save {0}:", tick.Path) + " " + ex.Message, Lang.T(Caption),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            foreach (ListViewItem i in items) RestyleRow(i);
            if (changed == 0) return;
            string note = Lang.F(ticked ? tick.TickedNote : tick.UntickedNote, changed.ToString("N0"));
            if (tick.Filter == TickFilter.Any)
            {
                Flash(note, Theme.Success);
                return;
            }
            // The switch of this box is in use: the rows just ticked (or unticked) leave the list, after the click's own
            // events are done.
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed) return;
                LoadMessages(false);
                Flash(note, Theme.Success);
            }));
        }

        /// <summary>The Confirmed / Success column at <paramref name="at"/>, with its <paramref name="row"/>; null elsewhere.</summary>
        private TickColumn TickCellAt(Point at, out ListViewItem row)
        {
            row = null;
            ListViewHitTestInfo hit = _list.HitTest(at);
            if (hit.Item == null || hit.SubItem == null) return null;
            int column = hit.Item.SubItems.IndexOf(hit.SubItem);
            TickColumn tick = TickColumns.FirstOrDefault(t => t.Column == column);
            if (tick != null) row = hit.Item;
            return tick;
        }

        /// <summary>Runs <paramref name="change"/>, which checks or unchecks rows from code: allowed, and not saved.</summary>
        private void CodeChecks(Action change)
        {
            bool wasSetting = _settingChecks, wasAllowed = _list.CodeChecks;
            _settingChecks = true;
            _list.CodeChecks = true;
            try
            {
                change();
            }
            finally
            {
                _settingChecks = wasSetting;
                _list.CodeChecks = wasAllowed;
            }
        }

        /// <summary>
        /// The message list. Its check boxes (Contacted) change only with a click on the box, the Space key, or from code: a
        /// ListView would also toggle them on a double click anywhere on the row, which here copies the message.
        /// </summary>
        private sealed class CheckListView : ListView
        {
            private const int WM_KEYDOWN = 0x0100, WM_CHAR = 0x0102, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONDBLCLK = 0x0203, VK_SPACE = 0x20;
            private bool _userChecks;

            /// <summary>True while the code checks or unchecks rows (filling the list, the right-click menu).</summary>
            public bool CodeChecks { get; set; }

            protected override void WndProc(ref Message m)
            {
                bool allow = false;
                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_LBUTTONDBLCLK)
                {
                    long lp = m.LParam.ToInt64();
                    var at = new Point(unchecked((short)(lp & 0xFFFF)), unchecked((short)((lp >> 16) & 0xFFFF)));
                    allow = HitTest(at).Location == ListViewHitTestLocations.StateImage;
                }
                else if ((m.Msg == WM_KEYDOWN || m.Msg == WM_CHAR) && m.WParam.ToInt64() == VK_SPACE)
                    allow = true;

                if (!allow)
                {
                    base.WndProc(ref m);
                    return;
                }
                bool was = _userChecks;
                _userChecks = true;
                try
                {
                    base.WndProc(ref m);
                }
                finally
                {
                    _userChecks = was;
                }
            }

            protected override void OnItemCheck(ItemCheckEventArgs e)
            {
                if (!_userChecks && !CodeChecks) e.NewValue = e.CurrentValue;
                base.OnItemCheck(e);
            }
        }

        /// <summary>The Student cells of every row again, after the print history changed.</summary>
        private void UpdateStudentCells()
        {
            _list.BeginUpdate();
            try
            {
                foreach (ListViewItem row in _list.Items)
                    SetStudentCell(row, TelegramNameFinder.Find(((TelegramMessage)row.Tag).Text, _markers));
            }
            finally
            {
                _list.EndUpdate();
            }
        }

        /// <summary>The row whose "Find Student ›" cell is at <paramref name="at"/>; null elsewhere or on a row without a name.</summary>
        private ListViewItem FindCellAt(Point at)
        {
            ListViewHitTestInfo hit = _list.HitTest(at);
            if (hit.Item == null || hit.SubItem == null || hit.Item.SubItems.IndexOf(hit.SubItem) != FindColumn) return null;
            return hit.SubItem.Text.Length > 0 ? hit.Item : null;
        }

        private bool CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                Clipboard.SetText(text);
                Flash(Lang.F("Copied: {0}", OneLine(text.Length > 80 ? text.Substring(0, 80) + "…" : text)), Theme.Success);
                return true;
            }
            catch (ExternalException)
            {
                AppDialog.Show(this, "The clipboard is busy. Try again.", Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        /// <summary>A short note in place of the message count, until the list changes.</summary>
        private void Flash(string text, Color color)
        {
            _lblCount.Text = text;
            _lblCount.ForeColor = color;
        }

        /// <summary>Right-click on a message: find the student, copy its name or its text, or delete it.</summary>
        private void ShowRowMenu(Point at)
        {
            ListViewItem item = _list.GetItemAt(at.X, at.Y);
            if (item == null) return;
            if (!item.Selected)
            {
                _list.SelectedItems.Clear();
                item.Selected = true;
            }
            var m = (TelegramMessage)item.Tag;
            string name = TelegramNameFinder.Find(m.Text, _markers);
            ContextMenuStrip menu = ThemedMenu.Create();
            menu.Items.Add(ThemedMenu.Item(name != null ? Lang.F("Find Student: {0}", name) : Lang.T("Find Student (no name found)"),
                () => FindStudent(m), name != null));
            menu.Items.Add(ThemedMenu.Item(name != null ? Lang.F("Copy Name: {0}", name) : Lang.T("Copy Name (none found)"),
                CopyName, name != null));
            string sender = SenderHandle(m);
            menu.Items.Add(ThemedMenu.Item(sender != null ? Lang.F("Copy Telegram User: {0}", sender)
                : Lang.T("Copy Telegram User (none)"), CopyUsername, sender != null));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Copy Message"), CopySelected));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Copy SQL Script (Selected)"), () => CopySqlScript(SelectedMessages()),
                name != null || _list.SelectedItems.Count > 1));
            menu.Items.Add(new ToolStripSeparator());
            List<ListViewItem> rows = _list.SelectedItems.Cast<ListViewItem>().ToList();
            bool allContacted = rows.All(r => r.Checked);
            menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Contacted"), () => SetContacted(rows, true), !allContacted));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Not Contacted"), () => SetContacted(rows, false), rows.Any(r => r.Checked)));
            RefreshTicks(_confirmed);
            menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Confirmed") + "\tCtrl+Space", () => SetTicked(_confirmed, rows, true),
                !rows.All(r => IsTicked(_confirmed, r))));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Not Confirmed"), () => SetTicked(_confirmed, rows, false),
                rows.Any(r => IsTicked(_confirmed, r))));
            RefreshTicks(_success);
            menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Success (Card Taken)") + "\tShift+Space", () => SetTicked(_success, rows, true),
                !rows.All(r => IsTicked(_success, r))));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Card Not Taken Yet"), () => SetTicked(_success, rows, false),
                rows.Any(r => IsTicked(_success, r))));
            if (_canManage)   // editing, posting and deleting manage the bot (Telegram Bot & Corrections permission)
            {
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Edit Message…") + "\tF2", EditMessage));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Create Topic for Printed Students…"), CreateTopic));
                menu.Items.Add(new ToolStripSeparator());
                int selected = _list.SelectedItems.Count;
                menu.Items.Add(ThemedMenu.Item((selected == 1 ? Lang.T("Delete Message")
                    : Lang.F("Delete {0} Messages", selected.ToString("N0"))) + "\tDel", DeleteSelected));
            }
            menu.Closed += (s, e) => BeginInvoke((Action)menu.Dispose);
            menu.Show(_list, at);
        }

        private void OpenFile()
        {
            if (!_canManage) return;
            string path = _reader.Store.FilePath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", File.Exists(path) ? "/select,\"" + path + "\"" : "\"" + dir + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                AppDialog.Show(this, ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ===================== Layout helpers =====================

        /// <summary>
        /// The reader's status as a pill on the top bar: a dot in the status colour (with a soft halo while connected), the
        /// status text and the bot's @username. Sizes itself to its text.
        /// </summary>
        private sealed class StatusPill : Control
        {
            // The app's UI font: Control.DefaultFont has no Khmer letters, so bold Khmer came out small and clipped.
            private static readonly Font StateFont = Theme.UiFont(9.75f, true);
            private const int H = 32, DotX = 14, TextX = 30;
            private string _state = "", _bot;
            private Color _color = Theme.TextMuted;

            public StatusPill()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
                BackColor = Color.Transparent;
                Size = new Size(120, H);
                AccessibleRole = AccessibleRole.StaticText;
            }

            /// <param name="state">The status in the app's language; a leading "●" is dropped (the pill draws its own dot).</param>
            /// <param name="bot">"@username", or null while it is not known.</param>
            public void SetStatus(string state, Color color, string bot)
            {
                state = (state ?? "").TrimStart('●', ' ');
                if (state == _state && color == _color && bot == _bot) return;
                _state = state;
                _color = color;
                _bot = bot;
                AccessibleName = string.IsNullOrEmpty(bot) ? state : state + "  " + bot;
                int w = TextX + TextRenderer.MeasureText(_state, StateFont).Width + 14;
                if (!string.IsNullOrEmpty(_bot)) w += TextRenderer.MeasureText(_bot, Theme.Nav).Width + 10;
                Size = new Size(w, H);
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                Theme.HighQuality(g);
                var pill = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath p = Theme.RoundRect(pill, pill.Height / 2f))
                {
                    using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);
                    using (var tint = new SolidBrush(Color.FromArgb(Theme.Dark ? 40 : 22, _color))) g.FillPath(tint, p);
                    using (var pen = new Pen(Color.FromArgb(Theme.Dark ? 90 : 60, _color))) g.DrawPath(pen, p);
                }
                float cy = Height / 2f;
                using (var halo = new SolidBrush(Color.FromArgb(50, _color))) g.FillEllipse(halo, DotX - 7, cy - 7, 14, 14);
                using (var dot = new SolidBrush(_color)) g.FillEllipse(dot, DotX - 4, cy - 4, 8, 8);

                int stateW = TextRenderer.MeasureText(_state, StateFont).Width;
                Theme.DrawText(g, _state, StateFont, Theme.TextMain, new RectangleF(TextX, 0, stateW + 6, Height));
                if (!string.IsNullOrEmpty(_bot))
                    Theme.DrawText(g, _bot, Theme.Nav, Theme.Accent, new RectangleF(TextX + stateW + 8, 0, Width - TextX - stateW - 8, Height));
            }
        }

        private static Panel Hairline()
        {
            return new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.GridLine, Margin = new Padding(0) };
        }

        private static Panel Gap(int height)
        {
            return new Panel { Dock = DockStyle.Top, Height = height, BackColor = Theme.Surface, Margin = new Padding(0) };
        }
    }
}
