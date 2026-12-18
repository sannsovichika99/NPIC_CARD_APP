using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Create Topic… on the Group Message Reader: the bot posts the list of students whose card is printed (taken from the
    /// selected messages) in a forum topic of a group it reads ("Printed cards 2026-12-18"). When the group already has a
    /// topic with that name, the list goes in it; else the bot creates the topic first. To create a topic the group must have
    /// Topics turned on and the bot must be an admin there with the "Manage topics" right.
    /// <para>
    /// No student is posted twice in the same topic: those already posted there (<see cref="TelegramPostLog"/>) are shown
    /// greyed out and cannot be ticked, and every student is recorded as soon as the message with them was sent.
    /// </para>
    /// <para>
    /// Telegram cannot list a group's topics: the topics known are those of the saved messages and those made here before
    /// (<see cref="KnownTopic"/>, given by the reader).
    /// </para>
    /// </summary>
    internal sealed class TelegramCreateTopicForm : ModalForm
    {
        private const string Caption = "Create Topic";

        /// <summary>A group the bot reads, for the Group box.</summary>
        internal sealed class GroupChoice
        {
            public long Id;
            public string Title;
            public override string ToString() { return Title; }
        }

        /// <summary>A forum topic known to exist in a group, newest first in the list given.</summary>
        internal sealed class KnownTopic
        {
            public long GroupId;
            public long ThreadId;
            public string Name;
        }

        /// <summary>A student to post: <see cref="Key"/> (student ID, else the name) tells whether they were posted already.</summary>
        internal sealed class StudentEntry
        {
            public string Key;
            public string Text;   // "សុខ ដារ៉ា — SOK DARA (e20240012)", numbered when posted
        }

        private readonly TelegramReaderService _reader;
        private readonly string _token;
        private readonly List<KnownTopic> _topics;
        private readonly TelegramPostLog _log;
        private readonly Action<long, long, string> _created;
        private readonly Action<long, long> _gone;
        private readonly ComboBox _cboGroup;
        private readonly TextBox _txtName, _txtHeader;
        private readonly ListView _lstStudents;
        private readonly Label _lblExists, _lblCount, _lblError;
        private readonly PillButton _btnCreate;
        private readonly Button _btnCancel;
        private readonly HashSet<string> _unticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _sending, _filling;
        private int _sent;   // students posted by the Send in progress, counted as each message goes

        /// <param name="groups">The groups to choose from (the bot's, by name).</param>
        /// <param name="groupId">The group chosen at first (the group of the first selected message).</param>
        /// <param name="topics">The topics known in the groups, newest first.</param>
        /// <param name="created">A topic was created: group id, topic id, name (to remember it).</param>
        /// <param name="gone">A known topic was found deleted in Telegram: group id, topic id (to forget it).</param>
        /// <param name="log">Who was posted in which topic.</param>
        /// <param name="header">The first line of the message, above the numbered students.</param>
        /// <param name="note">A line under the students (e.g. names left out because their card is not printed), or null.</param>
        public TelegramCreateTopicForm(TelegramReaderService reader, string token, IList<GroupChoice> groups, long groupId,
            IEnumerable<KnownTopic> topics, Action<long, long, string> created, Action<long, long>  gone, TelegramPostLog log,
            string topicName, string header, IList<StudentEntry> students, string note)
        {
            _reader = reader;
            _token = token;
            _topics = topics.ToList();
            _created = created;
            _gone = gone;
            _log = log;

            Text = Caption;
            Subtitle = "The bot posts the printed students in a forum topic of the group, made first when the group does not have it";
            Glyph = Theme.IcoSend;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(760, work.Width), Math.Min(660, work.Height));
            MinimumSize = new Size(Math.Min(580, work.Width), Math.Min(500, work.Height));

            // Group titles, the topic name, the heading and the students are data: never translated.
            _cboGroup = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 440, Margin = new Padding(0, 4, 0, 4) });
            _cboGroup.Items.AddRange(groups.ToArray<object>());
            int at = groups.ToList().FindIndex(g => g.Id == groupId);
            _cboGroup.SelectedIndex = at >= 0 ? at : 0;
            _cboGroup.SelectedIndexChanged += (s, e) => ShowTarget();

            _txtName = Lang.Keep(new TextBox
            {
                Width = 440, MaxLength = TelegramReaderService.MaxTopicNameLength, Text = topicName, Margin = new Padding(0, 4, 0, 0)
            });
            _txtName.TextChanged += (s, e) => ShowTarget();
            _lblExists = Lang.Keep(new Label
            {
                AutoSize = true, MaximumSize = new Size(560, 0), Font = Theme.Small, BackColor = Theme.Surface, UseMnemonic = false,
                Margin = new Padding(0, 2, 0, 6)
            });

            _txtHeader = Lang.Keep(new TextBox { Dock = DockStyle.Fill, Text = header ?? "", Margin = new Padding(0, 4, 0, 4) });

            _lstStudents = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, Margin = new Padding(0, 4, 0, 2)
            };
            _lstStudents.Columns.Add("Student", 330);
            _lstStudents.Columns.Add("In this topic", 200);
            foreach (StudentEntry s in students)
                _lstStudents.Items.Add(new ListViewItem(new[] { s.Text, "" }) { Tag = s, UseItemStyleForSubItems = true });
            _lstStudents.ItemCheck += (s, e) =>
            {
                // A student already posted in this topic cannot be ticked.
                if (!_filling && PostedAt((StudentEntry)_lstStudents.Items[e.Index].Tag).HasValue) e.NewValue = CheckState.Unchecked;
            };
            _lstStudents.ItemChecked += (s, e) =>
            {
                if (_filling) return;
                var entry = (StudentEntry)e.Item.Tag;
                if (!PostedAt(entry).HasValue)
                {
                    if (e.Item.Checked) _unticked.Remove(entry.Key);
                    else _unticked.Add(entry.Key);
                }
                ShowCount();
            };
            _lstStudents.Resize += (s, e) => _lstStudents.Columns[0].Width = Math.Max(160, _lstStudents.ClientSize.Width - 200 - 4);

            _lblCount = Lang.Keep(new Label
            {
                AutoSize = true, MaximumSize = new Size(560, 0), BackColor = Theme.Surface, UseMnemonic = false, Margin = new Padding(0, 2, 0, 2)
            });

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8, BackColor = Theme.Surface, Padding = new Padding(0), Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 8; i++) grid.RowStyles.Add(i == 4 ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(CaptionLabel("Group"), 0, 0);
            grid.Controls.Add(_cboGroup, 1, 0);
            grid.Controls.Add(CaptionLabel("Topic name"), 0, 1);
            grid.Controls.Add(_txtName, 1, 1);
            grid.Controls.Add(_lblExists, 1, 2);
            grid.Controls.Add(CaptionLabel("Heading"), 0, 3);
            grid.Controls.Add(_txtHeader, 1, 3);
            grid.Controls.Add(CaptionLabel("Students"), 0, 4);
            grid.Controls.Add(_lstStudents, 1, 4);
            grid.Controls.Add(_lblCount, 1, 5);

            if (!string.IsNullOrEmpty(note))
                grid.Controls.Add(Lang.Keep(new Label
                {
                    Text = note, AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Theme.Warning, BackColor = Theme.Surface,
                    UseMnemonic = false, Margin = new Padding(0, 2, 0, 4)
                }), 1, 6);

            _lblError = Lang.Keep(new Label
            {
                AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Theme.Danger, BackColor = Theme.Surface,
                UseMnemonic = false, Margin = new Padding(0, 2, 0, 4), Visible = false
            });
            grid.Controls.Add(_lblError, 1, 7);

            var hint = new Label
            {
                Dock = DockStyle.Bottom, AutoSize = false, Height = 46, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                Font = Theme.Small, UseMnemonic = false, Padding = new Padding(0, 8, 0, 0),
                Text = "The group must have Topics turned on, and the bot must be a group admin with the Manage topics right."
            };

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(22, 14, 22, 8) };
            body.Controls.Add(grid);
            body.Controls.Add(hint);

            // ---- Footer: Cancel · Create Topic / Post to Topic ----
            var footer = ModalUi.Footer();
            _btnCreate = ModalUi.Button("Create Topic", PillKind.Primary, (s, e) => Send());
            _btnCancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(_btnCreate);   // right-to-left flow: Create rightmost
            footer.Controls.Add(_btnCancel);
            CancelButton = _btnCancel;

            Controls.Add(body);
            Controls.Add(footer);
            ShowTarget();
        }

        /// <summary>What was done, for the reader's status line, once it was.</summary>
        public string Result { get; private set; }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txtName.Focus();
            _txtName.SelectAll();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Closed half-way, nobody would know what was sent: wait for Telegram's answer.
            if (_sending && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }

        // ===================== Target topic =====================

        /// <summary>
        /// The topic of the group with this name (trimmed, spaces folded, case ignored), the newest when there are more;
        /// null when the group has none.
        /// </summary>
        private KnownTopic FindTopic(long groupId, string name)
        {
            string key = NameKey(name);
            if (key.Length == 0) return null;
            return _topics.FirstOrDefault(t => t.GroupId == groupId && NameKey(t.Name) == key);
        }

        private static string NameKey(string name)
        {
            return string.Join(" ", (name ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        }

        /// <summary>The topic the list goes to now (group and name chosen), or null when a new topic would be made.</summary>
        private KnownTopic Target()
        {
            var group = _cboGroup.SelectedItem as GroupChoice;
            return group == null ? null : FindTopic(group.Id, _txtName.Text);
        }

        /// <summary>When this student was posted in the topic chosen now; null when never (or the topic is new).</summary>
        private DateTime? PostedAt(StudentEntry s)
        {
            KnownTopic topic = Target();
            return topic == null ? null : _log.PostedAt(topic.GroupId, topic.ThreadId, s.Key);
        }

        /// <summary>The line under the topic name, the button, and which students can be ticked, for the topic chosen now.</summary>
        private void ShowTarget()
        {
            KnownTopic topic = Target();
            if (topic != null)
            {
                _lblExists.Text = Lang.T("The group already has this topic: the list is posted in it, no new topic is made.");
                _lblExists.ForeColor = Theme.Success;
            }
            else
            {
                _lblExists.Text = Lang.T("A new topic with this name is made in the group.");
                _lblExists.ForeColor = Theme.TextSoft;
            }
            if (!_sending) _btnCreate.Text = Lang.T(topic != null ? "Post to Topic" : "Create Topic");

            _filling = true;
            _lstStudents.BeginUpdate();
            try
            {
                foreach (ListViewItem item in _lstStudents.Items)
                {
                    var entry = (StudentEntry)item.Tag;
                    DateTime? posted = PostedAt(entry);
                    item.Checked = !posted.HasValue && !_unticked.Contains(entry.Key);
                    item.ForeColor = posted.HasValue ? Theme.TextMuted : Theme.TextMain;
                    item.SubItems[1].Text = !posted.HasValue ? ""
                        : posted.Value == DateTime.MinValue ? Lang.T("Already posted")
                        : Lang.F("Already posted {0}", posted.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                }
            }
            finally
            {
                _lstStudents.EndUpdate();
                _filling = false;
            }
            ShowCount();
        }

        private void ShowCount()
        {
            int ticked = Ticked().Count;
            int posted = _lstStudents.Items.Cast<ListViewItem>().Count(i => PostedAt((StudentEntry)i.Tag).HasValue);
            _lblCount.Text = posted == 0
                ? Lang.F("{0} of {1} students will be posted.", ticked, _lstStudents.Items.Count)
                : Lang.F("{0} of {1} students will be posted; {2} already posted in this topic are not sent again.",
                    ticked, _lstStudents.Items.Count, posted);
            _lblCount.ForeColor = ticked == 0 ? Theme.Warning : Theme.TextSoft;
        }

        /// <summary>The ticked students not posted in the topic chosen now, in list order.</summary>
        private List<StudentEntry> Ticked()
        {
            return _lstStudents.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => (StudentEntry)i.Tag)
                .Where(s => !PostedAt(s).HasValue).ToList();
        }

        // ===================== Send =====================

        private async void Send()
        {
            if (_sending) return;
            var group = _cboGroup.SelectedItem as GroupChoice;
            string name = _txtName.Text.Trim();
            if (group == null) return;
            if (name.Length == 0)
            {
                ShowError(Lang.T("Type a name for the topic."));
                _txtName.Focus();
                return;
            }
            List<StudentEntry> students = Ticked();
            if (students.Count == 0)
            {
                bool allPosted = _lstStudents.Items.Cast<ListViewItem>().All(i => PostedAt((StudentEntry)i.Tag).HasValue);
                ShowError(allPosted
                    ? Lang.T("Every student here was already posted in this topic: nothing new to send.")
                    : Lang.T("Tick at least one student to post."));
                return;
            }

            _sending = true;
            SetBusy(true);
            bool made = false;
            string logError = null;
            _sent = 0;
            try
            {
                List<Chunk> chunks = Chunks(_txtHeader.Text.Trim(), students);
                KnownTopic topic = Target();
                if (topic != null)
                {
                    try
                    {
                        await PostAsync(group, topic.ThreadId, topic.Name, chunks, e => logError = e);
                        Done(Lang.F("{0} students posted in the topic \"{1}\" of {2}.", _sent, topic.Name, group.Title), logError);
                        return;
                    }
                    catch (Exception ex) when (_sent == 0 && TelegramReaderService.IsTopicGone(ex))
                    {
                        // Deleted in Telegram since: forget it, and make it again below.
                        _topics.RemoveAll(t => t.GroupId == group.Id && t.ThreadId == topic.ThreadId);
                        if (_gone != null) _gone(group.Id, topic.ThreadId);
                    }
                }

                long threadId = await _reader.CreateTopicAsync(_token, group.Id, name, CancellationToken.None);
                made = true;
                _topics.Insert(0, new KnownTopic { GroupId = group.Id, ThreadId = threadId, Name = name });
                if (_created != null) _created(group.Id, threadId, name);
                await PostAsync(group, threadId, name, chunks, e => logError = e);
                Done(Lang.F("Topic \"{0}\" created in {1} with {2} students.", name, group.Title, _sent), logError);
            }
            catch (Exception ex) when (IsTelegramProblem(ex))
            {
                string reason = TelegramReaderService.Explain(ex);
                if (!made && _sent == 0)
                {
                    ShowError(reason);
                    return;
                }
                // Part was done (the topic exists, or some students were posted): those are remembered, so pressing
                // Post to Topic again sends only the rest.
                string what = _sent > 0
                    ? Lang.F("{0} students were posted, but the rest could not be:", _sent)
                    : Lang.F("The topic \"{0}\" was created in {1}, but the list could not be posted in it:", name, group.Title);
                AppDialog.Show(this, what + "\n\n" + reason + "\n\n" + Lang.T("Press Post to Topic to send the students not posted yet."),
                    Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _sending = false;
                if (!IsDisposed)
                {
                    SetBusy(false);
                    ShowTarget();
                    if (logError != null && DialogResult != DialogResult.OK) ShowError(logError);
                }
            }
        }

        /// <summary>One message to send: its text and the students in it.</summary>
        private sealed class Chunk
        {
            public string Text;
            public List<StudentEntry> Students = new List<StudentEntry>();
        }

        /// <summary>The heading and the numbered students, in messages of at most <see cref="TelegramReaderService.MaxMessageLength"/>.</summary>
        private static List<Chunk> Chunks(string header, List<StudentEntry> students)
        {
            var chunks = new List<Chunk>();
            var current = new Chunk { Text = header };
            for (int i = 0; i < students.Count; i++)
            {
                string line = (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + students[i].Text;
                if (current.Students.Count > 0 && current.Text.Length + 1 + line.Length > TelegramReaderService.MaxMessageLength)
                {
                    chunks.Add(current);
                    current = new Chunk { Text = "" };
                }
                current.Text = current.Text.Length == 0 ? line : current.Text + "\n" + line;
                current.Students.Add(students[i]);
            }
            chunks.Add(current);
            return chunks;
        }

        /// <summary>
        /// Sends the messages one by one, recording their students in the log and in <see cref="_sent"/> as soon as each
        /// one was sent. A log that cannot be written goes to <paramref name="logFailed"/> (the posting goes on).
        /// </summary>
        private async Task PostAsync(GroupChoice group, long threadId, string topicName, List<Chunk> chunks, Action<string> logFailed)
        {
            foreach (Chunk c in chunks)
            {
                await _reader.PostToTopicAsync(_token, group.Id, threadId, c.Text, CancellationToken.None);
                _sent += c.Students.Count;
                try
                {
                    _log.Add(group.Id, threadId, group.Title, topicName, c.Students.Select(s => new KeyValuePair<string, string>(s.Key, s.Text)));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    logFailed(Lang.F("Posted, but could not record it in {0}, so these students could be posted again later:", _log.FilePath)
                        + " " + ex.Message);
                }
            }
        }

        private void Done(string result, string logError)
        {
            _sending = false;
            if (logError != null)
                AppDialog.Show(this, logError, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Result = result;
            DialogResult = DialogResult.OK;
        }

        private static bool IsTelegramProblem(Exception ex)
        {
            return ex is TelegramApiException || ex is System.Net.Http.HttpRequestException || ex is OperationCanceledException
                || ex is System.Net.WebException || ex is IOException;
        }

        private void SetBusy(bool busy)
        {
            _btnCreate.Enabled = !busy;
            if (busy) _btnCreate.Text = Lang.T("Sending…");
            _btnCancel.Enabled = _cboGroup.Enabled = _txtName.Enabled = _lstStudents.Enabled = !busy;
            _txtHeader.ReadOnly = busy;
            if (busy) _lblError.Visible = false;
            UseWaitCursor = busy;
        }

        private void ShowError(string text)
        {
            _lblError.Text = text;
            _lblError.Visible = true;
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
