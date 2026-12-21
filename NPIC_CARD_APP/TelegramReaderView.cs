using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Group Message Reader, shown in the main window in place of the card preview (Cards | … | Telegram in the greeting
    /// row, Telegram → Group Message Reader, Ctrl+Shift+Y), like the Student Dashboard: Connect / Disconnect, the reader's
    /// status, and the messages saved in messages.json — newest first, updated live while connected, with the group, forum
    /// topic and sender of each. The Topic box shows every message, one group, or one group › forum topic. The bot itself
    /// (token, auto-connect, where messages are saved) is set up on <see cref="TelegramBotSettingsForm"/> (Bot Settings…).
    /// The reader keeps running while another view is shown.
    /// </summary>
    internal sealed class TelegramReaderView : UserControl
    {
        /// <summary>Rows shown at most (the newest); messages.json keeps them all.</summary>
        private const int MaxRows = 2000;
        private const string Caption = "Group Message Reader";

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;

        private readonly TextBox _txtSearch;
        private readonly Label _lblState, _lblDetail, _lblBot, _lblCount;
        private readonly ListView _list;
        private readonly PillButton _btnConnect;
        /// <summary>Bot Settings…, Open Messages File, Connect, Create Topic…, Clear: shown only with <see cref="CanManage"/>.</summary>
        private readonly List<Control> _manageButtons = new List<Control>();
        private bool _canManage = true;
        private readonly Dictionary<string, ListViewItem> _rows = new Dictionary<string, ListViewItem>(StringComparer.Ordinal);
        private bool _busy;

        // ---- Topic: all messages, one group, or one group › topic ----
        private const int TopicColumn = 2;
        private readonly ComboBox _cboTopic;
        private string _topicFilter = "";   // TopicChoice.Key of the choice in use; "" = every group and topic
        private bool _fillingTopics;
        private bool _loaded;          // LoadMessages ran once
        private long? _shownBotId;     // the bot whose groups and topics the box and the list show (null = every bot)
        /// <summary>Forum topic names known from the saved messages, by <see cref="BucketKey"/>.</summary>
        private readonly Dictionary<string, string> _topicNames = new Dictionary<string, string>(StringComparer.Ordinal);

        // ---- Printed: every message, or only those whose student's card is (not yet) in print-history.csv ----
        private enum PrintedFilter { Any = 0, Printed = 1, NotPrinted = 2 }
        private readonly ComboBox _cboPrinted;
        private PrintedFilter _printedFilter = PrintedFilter.Any;

        /// <summary>One choice of the Topic box.</summary>
        private sealed class TopicChoice
        {
            public string Key;    // "" every message; "g:<group id>" one whole group; else BucketKey (one group › topic)
            public string Text;
            public override string ToString() { return Text; }
        }

        // ---- Name after: the phrases a student's name follows ("ខ្ញុំបាទឈ្មោះ", "នាងខ្ញុំ"…), one button each ----
        private const int NameColumn = 4;
        /// <summary>"Find Student ›" on each message with a name: a click shows that student's card.</summary>
        private const int FindColumn = 5;
        private readonly Action<string> _findStudent;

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
        private List<string> _markers;
        private readonly FlowLayoutPanel _phrases;
        private readonly TextBox _txtPhrase;
        private readonly PillButton _btnAddPhrase, _btnResetPhrases;
        private readonly ToolTip _tip = new ToolTip();

        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk (the main window's settings object).</param>
        /// <param name="findStudent">Shows the student with this name on the card page (the main window's Find Student).</param>
        public TelegramReaderView(TelegramReaderService reader, AppSettings settings, Action saveSettings, Action<string> findStudent)
        {
            _findStudent = findStudent;
            _reader = reader;
            _settings = settings;
            _saveSettings = saveSettings;
            DoubleBuffered = true;
            BackColor = Theme.AppBack;
            Margin = new Padding(0);

            // ---- Card header: title and subtitle | Open Messages File, Connect ----
            var titles = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left,
                BackColor = Theme.Surface, Margin = new Padding(0)
            };
            titles.Controls.Add(new Label
            {
                Text = Caption, AutoSize = true, Font = Theme.UiFont(12f, true), ForeColor = Theme.TextMain,
                BackColor = Theme.Surface, Margin = new Padding(0)
            });
            titles.Controls.Add(new Label
            {
                Text = "New messages from your Telegram groups and forum topics, read by your bot", AutoSize = true,
                Font = Theme.Small, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 2, 0, 0)
            });

            Button btnBot = ModalUi.Button("Bot Settings…", PillKind.Secondary, (s, e) => ShowBotSettings());
            btnBot.Margin = new Padding(8, 0, 0, 0);
            _tip.SetTip(btnBot, "The bot token, connecting when Card Studio starts, and where the messages are saved");
            Button btnHistory = ModalUi.Button("Sent History…", PillKind.Secondary, (s, e) => ShowSentHistory());
            btnHistory.Margin = new Padding(8, 0, 0, 0);
            _tip.SetTip(btnHistory, "The students the bot posted in forum topics with Create Topic…: when, the group and the topic");
            Button btnFile = ModalUi.Button("Open Messages File", PillKind.Secondary, (s, e) => OpenFile());
            btnFile.Margin = new Padding(8, 0, 0, 0);
            _tip.SetTip(btnFile, "Show messages.json, where the group messages are saved, in Windows Explorer");
            _btnConnect = ModalUi.Button("Connect", PillKind.Primary, (s, e) => ToggleConnect());
            _btnConnect.Margin = new Padding(8, 0, 0, 0);
            var actions = new FlowLayoutPanel
            {
                Anchor = AnchorStyles.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                BackColor = Theme.Surface, Margin = new Padding(12, 0, 0, 0)
            };
            actions.Controls.Add(btnBot);
            actions.Controls.Add(btnHistory);
            actions.Controls.Add(btnFile);
            actions.Controls.Add(_btnConnect);
            _manageButtons.AddRange(new Control[] { btnBot, btnFile, _btnConnect });

            var headerRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 58, ColumnCount = 2, RowCount = 1, BackColor = Theme.Surface,
                Padding = new Padding(0, 0, 0, 4), Margin = new Padding(0)
            };
            headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            headerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            headerRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            headerRow.Controls.Add(titles, 0, 0);
            headerRow.Controls.Add(actions, 1, 0);

            // ---- Status: "● Connected — reading new group messages   @bot", the last problem under it ----
            _lblState = Value(true);
            _lblBot = Value(false);
            _lblBot.Margin = new Padding(14, 6, 0, 6);
            _lblDetail = Value(false);
            _lblDetail.MaximumSize = new Size(900, 0);
            var stateRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Theme.Surface };
            stateRow.Controls.Add(_lblState);
            stateRow.Controls.Add(_lblBot);
            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, RowCount = 2, BackColor = Theme.Surface,
                Padding = new Padding(0, 4, 0, 2), Margin = new Padding(0)
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.Controls.Add(stateRow, 0, 0);
            top.Controls.Add(_lblDetail, 0, 1);

            // ---- Name after ----
            _markers = TelegramNameFinder.ParseMarkers(settings.TelegramNameMarkers);
            _phrases = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                BackColor = Theme.Surface, Padding = new Padding(0, 6, 0, 4)
            };
            _txtPhrase = new TextBox { Width = 170, Margin = new Padding(6, 5, 6, 0) };
            _txtPhrase.HandleCreated += (s, e) => Lang.SetCueBanner(_txtPhrase, "New phrase, e.g. ខ្ញុំបាទឈ្មោះ");
            _txtPhrase.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                AddPhrase();
            };
            _btnAddPhrase = ModalUi.ToolButton("Add", (s, e) => AddPhrase());
            _btnResetPhrases = ModalUi.ToolButton("Reset", (s, e) => ResetPhrases());
            _tip.SetToolTip(_btnResetPhrases, Lang.T("Put back the phrases Card Studio starts with"));
            BuildPhraseButtons();

            // ---- Messages: title, topic, count | Find Student, Copy Name, Copy Message, Create Topic, Clear, search ----
            var bar = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 46, ColumnCount = 10, RowCount = 1, BackColor = Theme.Surface,
                Padding = new Padding(0, 4, 0, 4), Margin = new Padding(0)
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300f));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            bar.Controls.Add(new Label
            {
                Text = "Messages", AutoSize = true, Font = Theme.UiFont(10f, true), ForeColor = Theme.TextMain,
                BackColor = Theme.Surface, Margin = new Padding(0, 9, 10, 0)
            }, 0, 0);
            // Group and topic names are data: the box is filled with its texts already translated.
            _cboTopic = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Margin = new Padding(0, 6, 12, 0) });
            _cboTopic.SelectedIndexChanged += (s, e) =>
            {
                if (_fillingTopics) return;
                var choice = _cboTopic.SelectedItem as TopicChoice;
                _topicFilter = choice == null ? "" : choice.Key;
                LoadMessages(false);
            };
            _tip.SetTip(_cboTopic, "Show the messages of every group, of one group, or of one forum topic of a group read by the bot in use");
            bar.Controls.Add(_cboTopic, 1, 0);
            // Its texts are put in translated already (FillPrintedChoices), and again when the language changes.
            _cboPrinted = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 6, 12, 0) });
            FillPrintedChoices();
            _cboPrinted.SelectedIndexChanged += (s, e) =>
            {
                if (_cboPrinted.SelectedIndex < 0) return;
                var chosen = (PrintedFilter)_cboPrinted.SelectedIndex;
                if (chosen == _printedFilter) return;
                _printedFilter = chosen;
                LoadMessages(false);
            };
            _tip.SetTip(_cboPrinted, "Show every message, or only those whose student's card is printed already, or not printed yet");
            bar.Controls.Add(_cboPrinted, 2, 0);
            _lblCount = new Label
            {
                AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 10, 0, 0), UseMnemonic = false
            };
            bar.Controls.Add(_lblCount, 3, 0);
            PillButton btnFind = ModalUi.ToolButton("Find Student", (s, e) => FindStudent());
            _tip.SetTip(btnFind, "Show the card of the student named in the selected message (Enter)");
            PillButton btnCopyName = ModalUi.ToolButton("Copy Name", (s, e) => CopyName());
            _tip.SetTip(btnCopyName, "Copy the student name of the selected messages, found after the Name after phrases (Ctrl+Shift+C)");
            PillButton btnCopyMessage = ModalUi.ToolButton("Copy Message", (s, e) => CopySelected());
            _tip.SetTip(btnCopyMessage, "Copy the text of the selected messages (Ctrl+C)");
            bar.Controls.Add(btnFind, 4, 0);
            bar.Controls.Add(btnCopyName, 5, 0);
            bar.Controls.Add(btnCopyMessage, 6, 0);
            PillButton btnClear = ModalUi.ToolButton("Clear", (s, e) => ClearMessages());
            _tip.SetTip(btnClear, "Delete the messages shown in the list (of the topic and search in use) from messages.json");
            PillButton btnTopic = ModalUi.ToolButton("Create Topic…", (s, e) => CreateTopic());
            _tip.SetTip(btnTopic, "The bot creates a forum topic in a group and posts the students of the selected messages whose card is printed");
            bar.Controls.Add(btnTopic, 7, 0);
            bar.Controls.Add(btnClear, 8, 0);
            _manageButtons.Add(btnTopic);
            _manageButtons.Add(btnClear);
            _txtSearch = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(8, 7, 0, 0) };
            _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search messages, groups, senders… (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => LoadMessages(false);
            bar.Controls.Add(_txtSearch, 9, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, ShowItemToolTips = true
            };
            _list.Columns.Add("Received", 120);
            _list.Columns.Add("Group", 150);
            _list.Columns.Add("Topic", 130);
            _list.Columns.Add("From", 150);
            _list.Columns.Add("Name", 140);
            _list.Columns.Add("Student", 170);
            _list.Columns.Add("Message", 400);
            _list.Resize += (s, e) => _list.Columns[6].Width = Math.Max(160, _list.ClientSize.Width - 860 - 4);
            // The "Find Student ›" cell works like a link: a hand over it, a click shows the student.
            _list.MouseMove += (s, e) => _list.Cursor = FindCellAt(e.Location) != null ? Cursors.Hand : Cursors.Default;
            _list.MouseLeave += (s, e) => _list.Cursor = Cursors.Default;
            _list.MouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                ListViewItem item = FindCellAt(e.Location);
                if (item != null) FindStudent((TelegramMessage)item.Tag);
            };
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter || e.Modifiers != Keys.None) return;
                e.SuppressKeyPress = true;
                FindStudent();
            };
            _list.MouseDoubleClick += (s, e) =>
            {
                // Double-click the Name cell copies the name; anywhere else, the message.
                ListViewHitTestInfo hit = _list.HitTest(e.Location);
                if (hit.Item != null && hit.SubItem != null && hit.Item.SubItems.IndexOf(hit.SubItem) == NameColumn) CopyName();
                else if (FindCellAt(e.Location) == null) CopySelected();   // the Find cell already acted on the click
            };
            _list.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowRowMenu(e.Location); };

            var card = new ShadowCard(new Padding(20, 10, 20, 14));
            // Docking runs in reverse add order: the fill control first, the edges last.
            card.Controls.Add(_list);
            card.Controls.Add(bar);
            card.Controls.Add(_phrases);
            card.Controls.Add(Hairline());
            card.Controls.Add(top);
            card.Controls.Add(Gap(6));
            card.Controls.Add(Hairline());
            card.Controls.Add(headerRow);
            Controls.Add(card);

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
                _tip.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) return;
            RefreshState();   // Connect / Disconnect of the Telegram menu may have run while another view was shown
            // Cards may have been printed on the card page meanwhile: with the Printed box in use, they may move out of the list.
            if (_loaded && RefreshPrinted())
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
            _lblState.Text = Lang.T(text);
            _lblState.ForeColor = color;
            _lblDetail.Text = detail ?? "";
            _lblDetail.ForeColor = status == ReaderStatus.Error ? Theme.Danger : Theme.TextSoft;
            _lblDetail.Visible = !string.IsNullOrEmpty(detail);

            bool active = _reader.IsActive;
            _lblBot.Text = string.IsNullOrEmpty(_reader.BotUsername) ? "" : "@" + _reader.BotUsername;
            _lblBot.Visible = _lblBot.Text.Length > 0;
            _btnConnect.Text = Lang.T(active || status == ReaderStatus.Stopping ? "Disconnect" : "Connect");
            _btnConnect.Enabled = !_busy && status != ReaderStatus.Stopping;

            // Another bot connected: its groups and topics in the Topic box, its messages in the list.
            FillPrintedChoices();   // the language may have changed
            if (_loaded && ActiveBotId() != _shownBotId) LoadMessages(false);
            else if (_loaded && _cboTopic.Items.Count > 0 && _cboTopic.Items[0].ToString() != AllChoiceText()) RefreshTopics();
        }

        /// <summary>Bot Settings…: the token, auto-connect and file of the bot (Settings &amp; Help → Telegram Bot…).</summary>
        private void ShowBotSettings()
        {
            if (!_canManage) return;
            using (var form = new TelegramBotSettingsForm(_reader, _settings, _saveSettings)) form.ShowDialog(FindForm());
            if (!IsDisposed) RefreshState();
        }

        // ===================== Messages =====================

        private void OnMessageReceived(TelegramMessage message)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!IsDisposed) AddOrUpdate(message, true); })); }
            catch (InvalidOperationException) { }
        }

        /// <summary>Shows the saved messages again, after messages were added to them outside the reader (Import Chat Export…).</summary>
        public void ReloadMessages()
        {
            LoadMessages(false);
        }

        /// <summary>
        /// Fills the list (newest first), filtered by the search box. <paramref name="fromDisk"/>: read messages.json again
        /// first — skipped while the reader is active, as it keeps the file loaded.
        /// </summary>
        private void LoadMessages(bool fromDisk)
        {
            RefreshPrinted();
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
            if (live && TopicIsNew(m)) RefreshTopics();  // a new group or topic for the Topic box, or a topic's name learnt
            if (live && !Matches(m, _txtSearch.Text.Trim())) return;
            string key = m.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + m.MessageId.ToString(CultureInfo.InvariantCulture);
            string name = TelegramNameFinder.Find(m.Text, _markers);
            string[] cells =
            {
                m.ReceivedDateLocal == DateTimeOffset.MinValue ? "" : m.ReceivedDateLocal.LocalDateTime.ToString("yyyy-MM-dd HH:mm"),
                m.GroupTitle ?? "",
                m.MessageThreadId.HasValue ? TopicLabel(m.GroupId, m.MessageThreadId) : "",
                m.SenderDisplay,
                name ?? "",
                "",   // SetStudentCell
                (m.IsEdited ? "✎ " : "") + OneLine(m.Text)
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
            return query.Length == 0 && _topicFilter.Length == 0 && _printedFilter == PrintedFilter.Any;
        }

        /// <summary>The Printed box's choices, in the language in use; the choice in use stays chosen.</summary>
        private void FillPrintedChoices()
        {
            string[] texts = { Lang.T("Printed or not"), Lang.T("Printed"), Lang.T("Not printed yet") };
            if (_cboPrinted.Items.Count == texts.Length && _cboPrinted.Items.Cast<object>().Select(o => o.ToString()).SequenceEqual(texts)) return;
            _cboPrinted.BeginUpdate();
            try
            {
                _cboPrinted.Items.Clear();
                _cboPrinted.Items.AddRange(texts);
            }
            finally
            {
                _cboPrinted.EndUpdate();
            }
            _cboPrinted.SelectedIndex = (int)_printedFilter;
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
        /// Fills the Topic box from <paramref name="all"/>: every group and topic, then for each group (by name) the whole
        /// group when it has more than one topic, and each topic. The choice in use stays chosen; when its group or topic is
        /// no longer in the messages, every message is shown again.
        /// </summary>
        private void FillTopics(List<TelegramMessage> all)
        {
            _topicNames.Clear();
            var titles = new Dictionary<long, string>();
            var threads = new Dictionary<long, List<long?>>();
            foreach (TelegramMessage m in all.OrderBy(x => x.ReceivedDateLocal))   // the newest title and topic name win
            {
                titles[m.GroupId] = string.IsNullOrEmpty(m.GroupTitle) ? m.GroupId.ToString(CultureInfo.InvariantCulture) : m.GroupTitle;
                List<long?> list;
                if (!threads.TryGetValue(m.GroupId, out list)) threads[m.GroupId] = list = new List<long?>();
                if (!list.Contains(m.MessageThreadId)) list.Add(m.MessageThreadId);
                if (!string.IsNullOrEmpty(m.TopicName)) _topicNames[BucketKey(m.GroupId, m.MessageThreadId)] = m.TopicName;
            }

            var choices = new List<TopicChoice> { new TopicChoice { Key = "", Text = AllChoiceText() } };
            foreach (KeyValuePair<long, string> g in titles.OrderBy(t => t.Value, StringComparer.CurrentCultureIgnoreCase))
            {
                List<long?> list = threads[g.Key].OrderBy(t => t.HasValue).ThenBy(t => t ?? 0).ToList();   // no topic first
                if (list.Count > 1) choices.Add(new TopicChoice { Key = GroupKey(g.Key), Text = g.Value + "  ›  " + Lang.T("All topics") });
                foreach (long? t in list)
                    choices.Add(new TopicChoice { Key = BucketKey(g.Key, t), Text = g.Value + "  ›  " + TopicLabel(g.Key, t) });
            }

            int keep = choices.FindIndex(c => c.Key == _topicFilter);
            if (keep < 0)
            {
                keep = 0;
                _topicFilter = "";
            }
            bool same = _cboTopic.Items.Count == choices.Count
                && _cboTopic.Items.Cast<TopicChoice>().Select(c => c.Key + "\n" + c.Text).SequenceEqual(choices.Select(c => c.Key + "\n" + c.Text));
            _fillingTopics = true;
            try
            {
                if (!same)
                {
                    _cboTopic.BeginUpdate();
                    try
                    {
                        _cboTopic.Items.Clear();
                        _cboTopic.Items.AddRange(choices.ToArray<object>());
                    }
                    finally
                    {
                        _cboTopic.EndUpdate();
                    }
                    int widest = choices.Max(c => TextRenderer.MeasureText(c.Text, _cboTopic.Font).Width);
                    _cboTopic.DropDownWidth = Math.Max(_cboTopic.Width, Math.Min(widest + SystemInformation.VerticalScrollBarWidth + 12, 640));
                }
                if (_cboTopic.SelectedIndex != keep) _cboTopic.SelectedIndex = keep;
            }
            finally
            {
                _fillingTopics = false;
            }
        }

        /// <summary>The first choice of the Topic box: "All groups and topics", with the bot's @username once it is known.</summary>
        private string AllChoiceText()
        {
            string bot = _shownBotId.HasValue && _reader.BotId == _shownBotId ? _reader.BotUsername : null;
            return string.IsNullOrEmpty(bot) ? Lang.T("All groups and topics") : Lang.F("All groups and topics of @{0}", bot);
        }

        /// <summary>A live message from a group or topic the Topic box does not have yet, or with a topic name not known yet.</summary>
        private bool TopicIsNew(TelegramMessage m)
        {
            string key = BucketKey(m.GroupId, m.MessageThreadId);
            if (!_cboTopic.Items.Cast<TopicChoice>().Any(c => c.Key == key)) return true;
            string known;
            return !string.IsNullOrEmpty(m.TopicName) && (!_topicNames.TryGetValue(key, out known) || known != m.TopicName);
        }

        /// <summary>Fills the Topic box again from the saved messages and shows the topic names learnt in the Topic column.</summary>
        private void RefreshTopics()
        {
            FillTopics(_reader.Store.Snapshot().Where(ForActiveBot).ToList());
            foreach (ListViewItem row in _list.Items)
            {
                var rm = (TelegramMessage)row.Tag;
                if (rm.MessageThreadId.HasValue) row.SubItems[TopicColumn].Text = TopicLabel(rm.GroupId, rm.MessageThreadId);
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

        /// <summary>The "Name after:" row: one button per phrase, then the box and buttons to add or reset them.</summary>
        private void BuildPhraseButtons()
        {
            _phrases.SuspendLayout();
            _phrases.Controls.Remove(_txtPhrase);
            _phrases.Controls.Remove(_btnAddPhrase);
            _phrases.Controls.Remove(_btnResetPhrases);
            foreach (Control old in _phrases.Controls.Cast<Control>().ToList()) old.Dispose();

            _phrases.Controls.Add(new Label
            {
                Text = "Name after:", AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 9, 8, 0)
            });
            foreach (string marker in _markers)
            {
                string phrase = marker;
                PillButton chip = ModalUi.ToolButton(phrase + "  ▾", null);
                chip.UseMnemonic = false;
                chip.Click += (s, e) => ShowPhraseMenu(chip, phrase);
                _tip.SetToolTip(chip, Lang.F("Copy the name after \"{0}\" in the selected message, or remove this phrase", phrase));
                _phrases.Controls.Add(chip);
            }
            if (_markers.Count == 0)
                _phrases.Controls.Add(new Label
                {
                    Text = "No phrases: add the words that come before a student's name", AutoSize = true,
                    ForeColor = Theme.Warning, BackColor = Theme.Surface, Margin = new Padding(0, 9, 8, 0)
                });
            _phrases.Controls.Add(_txtPhrase);
            _phrases.Controls.Add(_btnAddPhrase);
            _phrases.Controls.Add(_btnResetPhrases);
            _phrases.ResumeLayout(true);
        }

        private void ShowPhraseMenu(Control chip, string phrase)
        {
            ContextMenuStrip menu = ThemedMenu.Create();
            TelegramMessage selected = SelectedMessages().FirstOrDefault();
            string name = selected == null ? null : TelegramNameFinder.Find(selected.Text, new[] { phrase });
            menu.Items.Add(ThemedMenu.Item(
                name != null ? Lang.F("Copy \"{0}\"", name) : Lang.T("Copy the name after this phrase (select a message that has it)"),
                () => CopyToClipboard(name), name != null));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(ThemedMenu.Item(Lang.F("Remove \"{0}\"", phrase), () => RemovePhrase(phrase)));
            menu.Closed += (s, e) => BeginInvoke((Action)menu.Dispose);
            menu.Show(chip, new Point(0, chip.Height + 2));
        }

        private void AddPhrase()
        {
            string phrase = _txtPhrase.Text.Trim();
            if (phrase.Length == 0)
            {
                _txtPhrase.Focus();
                return;
            }
            if (!_markers.Any(m => string.Equals(m, phrase, StringComparison.OrdinalIgnoreCase))) _markers.Add(phrase);
            _txtPhrase.Clear();
            PhrasesChanged();
            _txtPhrase.Focus();
        }

        private void RemovePhrase(string phrase)
        {
            _markers.RemoveAll(m => string.Equals(m, phrase, StringComparison.OrdinalIgnoreCase));
            PhrasesChanged();
        }

        private void ResetPhrases()
        {
            _markers = TelegramNameFinder.DefaultMarkers.ToList();
            PhrasesChanged();
        }

        /// <summary>Saves the phrases, rebuilds their buttons and finds the names of the listed messages again.</summary>
        private void PhrasesChanged()
        {
            _settings.TelegramNameMarkers = TelegramNameFinder.JoinMarkers(_markers);
            _saveSettings();
            BuildPhraseButtons();
            LoadMessages(false);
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
                Flash(Lang.T("No name found in the selected message. Add the words that come before the name under Name after."), Theme.Warning);
                return;
            }
            CopyToClipboard(string.Join("\r\n", names));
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
                Flash(Lang.T("No name found in the selected message. Add the words that come before the name under Name after."), Theme.Warning);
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
                    : Lang.T("No name found in the selected message. Add the words that come before the name under Name after."),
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

        private void CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                Clipboard.SetText(text);
                Flash(Lang.F("Copied: {0}", OneLine(text.Length > 80 ? text.Substring(0, 80) + "…" : text)), Theme.Success);
            }
            catch (ExternalException)
            {
                AppDialog.Show(this, "The clipboard is busy. Try again.", Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            menu.Items.Add(ThemedMenu.Item(Lang.T("Copy Message"), CopySelected));
            if (_canManage)   // posting and deleting manage the bot (Telegram Bot & Corrections permission)
            {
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

        private static Label Value(bool bold)
        {
            var l = new Label
            {
                AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface, UseMnemonic = false,
                Margin = new Padding(0, 6, 0, 6), MaximumSize = new Size(520, 0)
            };
            // The app's UI font: Control.DefaultFont has no Khmer letters, so bold Khmer came out small and clipped.
            if (bold) l.Font = Theme.UiFont(9.75f, true);
            return l;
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
