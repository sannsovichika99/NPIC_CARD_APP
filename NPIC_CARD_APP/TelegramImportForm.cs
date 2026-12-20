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

            var list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, Margin = new Padding(0, 4, 0, 6)
            };
            list.Columns.Add("Group", 250);
            list.Columns.Add("Messages", 80, HorizontalAlignment.Right);
            list.Columns.Add("From", 115);
            list.Columns.Add("To", 115);
            list.Columns.Add("Topics", 60, HorizontalAlignment.Right);
            foreach (TelegramChatExport c in chats)
            {
                DateTimeOffset first = c.Messages.Count > 0 ? c.Messages.Min(m => m.ReceivedDateLocal) : DateTimeOffset.MinValue;
                DateTimeOffset last = c.Messages.Count > 0 ? c.Messages.Max(m => m.ReceivedDateLocal) : DateTimeOffset.MinValue;
                list.Items.Add(new ListViewItem(new[]
                {
                    c.Title, c.Messages.Count.ToString("N0"), Day(first), Day(last), c.TopicCount.ToString("N0")
                }));
            }
            list.Resize += (s, e) => list.Columns[0].Width = Math.Max(160, list.ClientSize.Width - 80 - 115 - 115 - 60 - 4);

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
            int corrections = StudentCorrectionTextReader.FromMessages(chats.SelectMany(c => c.Messages)).Count;
            _chkCorrections = Lang.Keep(new CheckBox
            {
                AutoSize = true, Checked = corrections > 0, Visible = corrections > 0, BackColor = Theme.Surface, Margin = new Padding(0, 6, 0, 4),
                Text = Lang.F("Add the {0} correction messages to Student Corrections (wrong names, gender, date of birth…)",
                    corrections.ToString("N0"))
            });

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, BackColor = Theme.Surface, Padding = new Padding(0), Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 5; i++) grid.RowStyles.Add(i == 0 ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(CaptionLabel("Chat export"), 0, 0);
            grid.Controls.Add(list, 1, 0);
            grid.Controls.Add(lblSkipped, 1, 1);
            if (choose != null)
            {
                grid.Controls.Add(CaptionLabel("Save in group"), 0, 2);
                grid.Controls.Add(_cboGroup, 1, 2);
                grid.Controls.Add(_lblTarget, 1, 3);
            }
            grid.Controls.Add(_chkCorrections, 1, 4);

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
            var btnImport = ModalUi.Button("Import", PillKind.Primary, (s, e) => Import());
            var btnCancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            btnImport.Enabled = chats.Any(c => c.Messages.Count > 0);
            footer.Controls.Add(btnImport);   // right-to-left flow: Import rightmost
            footer.Controls.Add(btnCancel);
            AcceptButton = btnImport;
            CancelButton = btnCancel;

            Controls.Add(body);
            Controls.Add(footer);
            if (choose != null) ShowTarget();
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
            Messages = _chats.Where(c => c.GroupId.HasValue || g != null).SelectMany(c => c.Messages).ToList();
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
