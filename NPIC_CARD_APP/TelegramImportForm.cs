using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Telegram → Import Chat Export…: shows what a Telegram Desktop export holds (its group, messages, dates and topics)
    /// and, for an HTML export (which names no chat id), which group the messages are saved under: a group the bot reads
    /// (the one with the same name is chosen at first), or a group of their own. On Import the messages of every chat are
    /// given their group (<see cref="TelegramChatExport.AssignGroup"/>); saving them is the caller's.
    /// The filter (From / To day, ticked to use, and a search on text, sender and topic) narrows what is imported.
    /// </summary>
    internal sealed class TelegramImportForm : ModalForm
    {
        private const string Caption = "Import Chat Export";

        /// <summary>A group of the saved messages, for the Save in box.</summary>
        internal sealed class GroupChoice
        {
            public long Id;
            public string Title;
            /// <summary>The bot that read the group (of its newest message that says), or null.</summary>
            public long? BotId;
            /// <summary>Not a group of the saved messages: the export's group, saved under an id of its own.</summary>
            public bool IsNew;
            public override string ToString()
            {
                return IsNew ? Lang.F("{0} (a group of its own)", Title) : Title;
            }
        }

        private readonly List<TelegramChatExport> _chats;
        private readonly List<GroupChoice> _groups;
        private readonly long? _botId;
        private readonly ComboBox _cboGroup;
        private readonly Label _lblTarget;
        private readonly CheckBox _chkCorrections;
        private readonly ListView _list;
        private readonly DateTimePicker _dtFrom, _dtTo;
        private readonly TextBox _txtSearch;
        private readonly Label _lblCount;
        private readonly PillButton _btnImport;
        private readonly Timer _searchDelay = new Timer { Interval = 250 };

        /// <param name="chats">The group chats of the export.</param>
        /// <param name="groups">The groups of the saved messages (for the bot in use), by name.</param>
        /// <param name="botId">The bot in use, for the messages of a group no saved message is from; null = every bot.</param>
        public TelegramImportForm(List<TelegramChatExport> chats, IList<GroupChoice> groups, long? botId)
        {
            _chats = chats;
            _groups = groups.ToList();
            _botId = botId;

            Text = Caption;
            Subtitle = "Messages sent before the bot was in the group, from a chat exported by Telegram Desktop";
            Glyph = Theme.IcoUpload;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(760, work.Width), Math.Min(560, work.Height));
            MinimumSize = new Size(Math.Min(560, work.Width), Math.Min(420, work.Height));

            // ---- Filter: only the messages of these days, and/or with this text (in the message, sender or topic) ----
            List<TelegramMessage> all = chats.SelectMany(c => c.Messages).ToList();
            DateTime oldest = all.Count > 0 ? all.Min(m => m.ReceivedDateLocal).LocalDateTime.Date : DateTime.Today;
            DateTime newest = all.Count > 0 ? all.Max(m => m.ReceivedDateLocal).LocalDateTime.Date : DateTime.Today;
            _dtFrom = MakeDatePicker(oldest);
            _dtTo = MakeDatePicker(newest);
            _txtSearch = new TextBox { Width = 200, Margin = new Padding(6, 5, 0, 3) };
            _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search messages, senders, topics…");
            _txtSearch.TextChanged += (s, e) => { _searchDelay.Stop(); _searchDelay.Start(); };
            _searchDelay.Tick += (s, e) => { _searchDelay.Stop(); ApplyFilter(); };
            var filter = new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0), Padding = new Padding(0)
            };
            filter.Controls.Add(CaptionLabel("From"));
            filter.Controls.Add(_dtFrom);
            filter.Controls.Add(CaptionLabel("To"));
            filter.Controls.Add(_dtTo);
            filter.Controls.Add(_txtSearch);

            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, Margin = new Padding(0, 4, 0, 2)
            };
            ListView list = _list;
            list.Columns.Add("Group", 250);
            list.Columns.Add("Messages", 80, HorizontalAlignment.Right);
            list.Columns.Add("From", 115);
            list.Columns.Add("To", 115);
            list.Columns.Add("Topics", 60, HorizontalAlignment.Right);
            list.Resize += (s, e) => list.Columns[0].Width = Math.Max(160, list.ClientSize.Width - 80 - 115 - 115 - 60 - 4);

            _lblCount = Lang.Keep(new Label
            {
                AutoSize = true, Font = Theme.Small, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 6)
            });

            int withoutText = chats.Sum(c => c.WithoutText);
            var lblSkipped = Lang.Keep(new Label
            {
                AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Theme.TextSoft, BackColor = Theme.Surface, UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 8), Visible = withoutText > 0,
                Text = Lang.F("{0} messages without text (photos, voice messages, stickers…) are left out, as the bot leaves them out.",
                    withoutText.ToString("N0"))
            });

            // An HTML export names no chat id: the group is chosen here. A JSON export has it, so nothing to choose.
            _cboGroup = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440, Margin = new Padding(0, 4, 0, 4) });
            _lblTarget = Lang.Keep(new Label
            {
                AutoSize = true, MaximumSize = new Size(560, 0), Font = Theme.Small, ForeColor = Theme.TextSoft, BackColor = Theme.Surface,
                UseMnemonic = false, Margin = new Padding(0, 2, 0, 6)
            });
            TelegramChatExport choose = chats.Count == 1 && !chats[0].GroupId.HasValue ? chats[0] : null;
            if (choose != null)
            {
                string key = TelegramChatExportReader.NameKey(choose.Title);
                GroupChoice same = _groups.Where(g => TelegramChatExportReader.NameKey(g.Title) == key)
                    .OrderBy(g => TelegramChatExportReader.IsImportedOnlyId(g.Id)).FirstOrDefault();   // a group the bot reads first
                long ownId = TelegramChatExportReader.ImportedOnlyId(choose.Title);
                var choices = new List<GroupChoice>(_groups.Where(g => g.Id != ownId));
                choices.Add(_groups.FirstOrDefault(g => g.Id == ownId) ?? new GroupChoice { Id = ownId, Title = choose.Title, BotId = botId, IsNew = true });
                _cboGroup.Items.AddRange(choices.ToArray<object>());
                _cboGroup.SelectedItem = same ?? choices[choices.Count - 1];
                _cboGroup.SelectedIndexChanged += (s, e) => ShowTarget();
            }

            // The corrections students wrote in the group (or sent with /update): to Student Corrections too.
            // Its text and visibility follow the filter (ApplyFilter); ticked at first when the export has any.
            _chkCorrections = Lang.Keep(new CheckBox
            {
                AutoSize = true, BackColor = Theme.Surface, Margin = new Padding(0, 6, 0, 4),
                Checked = StudentCorrectionTextReader.FromMessages(all).Count > 0
            });

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, BackColor = Theme.Surface, Padding = new Padding(0), Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 7; i++) grid.RowStyles.Add(i == 1 ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(CaptionLabel("Filter"), 0, 0);
            grid.Controls.Add(filter, 1, 0);
            grid.Controls.Add(CaptionLabel("Chat export"), 0, 1);
            grid.Controls.Add(list, 1, 1);
            grid.Controls.Add(_lblCount, 1, 2);
            grid.Controls.Add(lblSkipped, 1, 3);
            if (choose != null)
            {
                grid.Controls.Add(CaptionLabel("Save in group"), 0, 4);
                grid.Controls.Add(_cboGroup, 1, 4);
                grid.Controls.Add(_lblTarget, 1, 5);
            }
            grid.Controls.Add(_chkCorrections, 1, 6);

            var hint = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 46, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                Font = Theme.Small, UseMnemonic = false, Padding = new Padding(0, 8, 0, 0),
                Text = "Messages saved already are kept as they are, so a chat can be imported again. " +
                       "An HTML export does not have the senders' Telegram ids: only their names are saved."
            };

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(22, 14, 22, 8) };
            body.Controls.Add(grid);
            body.Controls.Add(hint);

            var footer = ModalUi.Footer();
            _btnImport = ModalUi.Button("Import", PillKind.Primary, (s, e) => Import());
            var btnCancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(_btnImport);   // right-to-left flow: Import rightmost
            footer.Controls.Add(btnCancel);
            AcceptButton = _btnImport;
            CancelButton = btnCancel;

            Controls.Add(body);
            Controls.Add(footer);
            if (choose != null) ShowTarget();
            ApplyFilter();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _searchDelay.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>The messages of <paramref name="chat"/> the filter keeps: of the days chosen and with the text searched for.</summary>
        private IEnumerable<TelegramMessage> Filtered(TelegramChatExport chat)
        {
            DateTime? from = _dtFrom.Checked ? _dtFrom.Value.Date : (DateTime?)null;
            DateTime? to = _dtTo.Checked ? _dtTo.Value.Date : (DateTime?)null;
            string query = _txtSearch.Text.Trim();
            return chat.Messages.Where(m =>
            {
                DateTime day = m.ReceivedDateLocal.LocalDateTime.Date;
                if (from.HasValue && day < from.Value) return false;
                if (to.HasValue && day > to.Value) return false;
                return query.Length == 0 || Has(m.Text, query) || Has(m.SenderDisplay, query) || Has(m.TopicName, query);
            });
        }

        /// <summary>Shows, for each chat, the messages the filter keeps; the count, the corrections and Import follow it.</summary>
        private void ApplyFilter()
        {
            var kept = new List<TelegramMessage>();
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (TelegramChatExport c in _chats)
                {
                    List<TelegramMessage> shown = Filtered(c).ToList();
                    kept.AddRange(shown);
                    DateTimeOffset first = shown.Count > 0 ? shown.Min(m => m.ReceivedDateLocal) : DateTimeOffset.MinValue;
                    DateTimeOffset last = shown.Count > 0 ? shown.Max(m => m.ReceivedDateLocal) : DateTimeOffset.MinValue;
                    int topics = shown.Where(m => m.MessageThreadId.HasValue).Select(m => m.MessageThreadId.Value).Distinct().Count();
                    _list.Items.Add(new ListViewItem(new[]
                    {
                        c.Title, shown.Count.ToString("N0"), Day(first), Day(last), topics.ToString("N0")
                    }));
                }
            }
            finally
            {
                _list.EndUpdate();
            }

            int total = _chats.Sum(c => c.Messages.Count);
            _lblCount.Text = kept.Count == total
                ? Lang.F("All {0} messages are imported.", total.ToString("N0"))
                : Lang.F("{0} of {1} messages are imported (the filter leaves out the others).", kept.Count.ToString("N0"), total.ToString("N0"));
            _lblCount.ForeColor = kept.Count == 0 ? Theme.Warning : Theme.TextSoft;

            int corrections = StudentCorrectionTextReader.FromMessages(kept).Count;
            _chkCorrections.Visible = corrections > 0;
            _chkCorrections.Text = Lang.F("Add the {0} correction messages to Student Corrections (wrong names, gender, date of birth…)",
                corrections.ToString("N0"));
            _btnImport.Enabled = kept.Count > 0;
        }

        private DateTimePicker MakeDatePicker(DateTime value)
        {
            var dt = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom, CustomFormat = AppDate.DateFormat, Width = 120, ShowCheckBox = true,
                Value = value, Checked = false, Margin = new Padding(3, 4, 10, 3)
            };
            dt.ValueChanged += (s, e) => ApplyFilter();   // also fires when the checkbox is ticked / unticked
            return dt;
        }

        private static bool Has(string value, string q)
        {
            return value != null && value.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>The messages to save, each with its group, once Import was pressed.</summary>
        public List<TelegramMessage> Messages { get; private set; }

        /// <summary>The group the messages of the HTML export go to, for the status line; null for a JSON export.</summary>
        public string TargetTitle { get; private set; }

        /// <summary>The correction messages are to be added to Student Corrections too.</summary>
        public bool AddCorrections
        {
            get { return _chkCorrections.Visible && _chkCorrections.Checked; }
        }

        private void ShowTarget()
        {
            var g = _cboGroup.SelectedItem as GroupChoice;
            if (g == null) return;
            _lblTarget.Text = g.IsNew || TelegramChatExportReader.IsImportedOnlyId(g.Id)
                ? Lang.T("No group the bot has read is chosen: the messages are kept as a group of their own. Once the bot reads " +
                         "this group, import the export again and choose the group here, to see all its messages together.")
                : Lang.T("The messages are saved with those the bot read from this group, under its topics.");
            _lblTarget.ForeColor = g.IsNew ? Theme.Warning : Theme.TextSoft;
        }

        private void Import()
        {
            var g = _cboGroup.SelectedItem as GroupChoice;
            foreach (TelegramChatExport c in _chats)
            {
                if (!c.GroupId.HasValue)
                {
                    if (g == null) continue;
                    c.AssignGroup(g.Id, g.Title, g.BotId ?? _botId);
                    TargetTitle = g.Title;
                    continue;
                }
                GroupChoice known = _groups.FirstOrDefault(k => k.Id == c.GroupId.Value);
                c.AssignGroup(c.GroupId.Value, known != null ? known.Title : c.Title, known != null && known.BotId.HasValue ? known.BotId : _botId);
            }
            Messages = _chats.Where(c => c.GroupId.HasValue || g != null).SelectMany(Filtered).ToList();
            DialogResult = DialogResult.OK;
        }

        private static string Day(DateTimeOffset t)
        {
            return t == DateTimeOffset.MinValue ? "" : t.LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static Label CaptionLabel(string caption)
        {
            return new Label
            {
                Text = caption, AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 7, 8, 6)
            };
        }
    }
}
