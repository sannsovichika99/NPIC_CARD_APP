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
    /// Sent History… on the Group Message Reader: every student the bot posted in a forum topic with Create Topic…
    /// (posted-students.tsv), newest first: when, the group, the topic and the student. The search box filters on all
    /// of them; the Topic box shows one group › topic. Ctrl+C copies the selected rows; Delete deletes them from the history
    /// (those students can then be posted in that topic again).
    /// </summary>
    internal sealed class TelegramSentHistoryForm : ModalForm
    {
        private const string Caption = "Sent History";

        private readonly TelegramPostLog _log;
        private readonly List<Row> _all;
        private readonly ListView _list;
        private readonly TextBox _txtSearch;
        private readonly ComboBox _cboTopic;
        private readonly Label _lblCount;
        private readonly Button _btnDelete;
        private bool _fillingTopics;

        /// <summary>One line of the list.</summary>
        private sealed class Row
        {
            public DateTime At;
            public string Group, Topic, Student, TopicKey;
            public string[] Cells;
            public TelegramPostLog.Entry Entry;
        }

        private sealed class TopicChoice
        {
            public string Key;   // "" = every topic
            public string Text;
            public override string ToString() { return Text; }
        }

        /// <param name="groupTitles">Names of the groups by id, for lines written before names were kept.</param>
        /// <param name="topicNames">Names of the topics by "group id/topic id", likewise.</param>
        public TelegramSentHistoryForm(TelegramPostLog log, IDictionary<long, string> groupTitles, IDictionary<string, string> topicNames)
        {
            _log = log;
            Text = Caption;
            Subtitle = "The students the bot posted in forum topics with Create Topic…, newest first";
            Glyph = Theme.IcoSend;
            KeyPreview = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(900, work.Width), Math.Min(620, work.Height));
            MinimumSize = new Size(Math.Min(620, work.Width), Math.Min(420, work.Height));

            _all = log.Entries.Select(e => ToRow(e, groupTitles, topicNames))
                .OrderByDescending(r => r.At).ToList();

            // ---- Bar: Topic, count | search ----
            var bar = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 40, ColumnCount = 3, RowCount = 1, BackColor = Theme.Surface,
                Padding = new Padding(0, 0, 0, 6), Margin = new Padding(0)
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280f));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Group and topic names are data: the box is filled with its texts already translated.
            _cboTopic = Lang.Keep(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, Margin = new Padding(0, 4, 12, 0) });
            FillTopics();
            _cboTopic.SelectedIndexChanged += (s, e) => { if (!_fillingTopics) Fill(); };
            bar.Controls.Add(_cboTopic, 0, 0);

            _lblCount = Lang.Keep(new Label
            {
                AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 8, 0, 0), UseMnemonic = false
            });
            bar.Controls.Add(_lblCount, 1, 0);

            _txtSearch = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(8, 5, 0, 0) };
            _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search students, groups, topics… (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => Fill();
            bar.Controls.Add(_txtSearch, 2, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain
            };
            _list.Columns.Add("Sent", 130);
            _list.Columns.Add("Group", 170);
            _list.Columns.Add("Topic", 170);
            _list.Columns.Add("Student", 320);
            _list.Resize += (s, e) => _list.Columns[3].Width = Math.Max(160, _list.ClientSize.Width - 470 - 4);

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(22, 12, 22, 8) };
            body.Controls.Add(_list);
            body.Controls.Add(bar);

            // ---- Footer: Open File · Copy · Close ----
            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Primary, (s, e) => DialogResult = DialogResult.Cancel);
            Button btnCopy = ModalUi.Button("Copy", PillKind.Secondary, (s, e) => CopySelected());
            _btnDelete = ModalUi.Button("Delete", PillKind.Secondary, (s, e) => DeleteRows());
            Button btnFile = ModalUi.Button("Open File", PillKind.Secondary, (s, e) => OpenFile());
            footer.Controls.Add(btnClose);   // right-to-left flow: Close rightmost
            footer.Controls.Add(btnCopy);
            footer.Controls.Add(_btnDelete);
            footer.Controls.Add(btnFile);
            CancelButton = btnClose;

            Controls.Add(body);
            Controls.Add(footer);
            Fill();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _list.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                _txtSearch.Focus();
                _txtSearch.SelectAll();
                return true;
            }
            if (keyData == (Keys.Control | Keys.C) && _list.Focused)
            {
                CopySelected();
                return true;
            }
            if (keyData == Keys.Delete && _list.Focused)
            {
                DeleteRows();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static Row ToRow(TelegramPostLog.Entry e, IDictionary<long, string> groupTitles, IDictionary<string, string> topicNames)
        {
            string topicKey = e.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + e.ThreadId.ToString(CultureInfo.InvariantCulture);
            string group = e.GroupTitle, topic = e.TopicName, known;
            if (string.IsNullOrEmpty(group))
                group = groupTitles != null && groupTitles.TryGetValue(e.GroupId, out known) ? known : e.GroupId.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(topic))
                topic = topicNames != null && topicNames.TryGetValue(topicKey, out known) ? known : "#" + e.ThreadId.ToString(CultureInfo.InvariantCulture);
            string student = string.IsNullOrEmpty(e.Text) ? e.StudentKey : e.Text;
            return new Row
            {
                Entry = e, At = e.PostedAt, Group = group, Topic = topic, Student = student, TopicKey = topicKey,
                Cells = new[]
                {
                    e.PostedAt == DateTime.MinValue ? "" : e.PostedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                    group, topic, student
                }
            };
        }

        /// <summary>The Topic box: every group › topic in the history; the one chosen stays chosen while it has rows.</summary>
        private void FillTopics()
        {
            var old = _cboTopic.SelectedItem as TopicChoice;
            var choices = new List<TopicChoice> { new TopicChoice { Key = "", Text = Lang.T("All groups and topics") } };
            choices.AddRange(_all.GroupBy(r => r.TopicKey)
                .Select(g => new TopicChoice { Key = g.Key, Text = g.First().Group + "  ›  " + g.First().Topic })
                .OrderBy(c => c.Text, StringComparer.CurrentCultureIgnoreCase));
            _fillingTopics = true;
            try
            {
                _cboTopic.Items.Clear();
                _cboTopic.Items.AddRange(choices.ToArray<object>());
                int keep = old == null ? 0 : choices.FindIndex(c => c.Key == old.Key);
                _cboTopic.SelectedIndex = Math.Max(0, keep);
            }
            finally
            {
                _fillingTopics = false;
            }
        }

        private void Fill()
        {
            var choice = _cboTopic.SelectedItem as TopicChoice;
            string topic = choice == null ? "" : choice.Key;
            string query = _txtSearch.Text.Trim();
            List<Row> shown = _all.Where(r => (topic.Length == 0 || r.TopicKey == topic)
                && (query.Length == 0 || r.Cells.Any(c => c.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0))).ToList();

            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (Row r in shown) _list.Items.Add(new ListViewItem(r.Cells) { Tag = r });
            }
            finally
            {
                _list.EndUpdate();
            }
            _lblCount.ForeColor = Theme.TextSoft;
            _btnDelete.Enabled = shown.Count > 0;
            _lblCount.Text = _all.Count == 0
                ? Lang.T("Nothing sent yet: Create Topic… posts the printed students and they are listed here.")
                : shown.Count == _all.Count
                    ? Lang.F("{0} students sent", _all.Count.ToString("N0"))
                    : Lang.F("{0} of {1} match", shown.Count.ToString("N0"), _all.Count.ToString("N0"));
        }

        /// <summary>
        /// Delete (button, Delete key): the selected rows, or with none selected every row shown, after asking. The students
        /// can then be posted in those topics again: Create Topic… no longer knows they were.
        /// </summary>
        private void DeleteRows()
        {
            List<Row> rows = _list.SelectedItems.Cast<ListViewItem>().Select(i => (Row)i.Tag).ToList();
            bool shownAll = rows.Count == 0;
            if (shownAll) rows = _list.Items.Cast<ListViewItem>().Select(i => (Row)i.Tag).ToList();
            if (rows.Count == 0) return;

            string count = rows.Count.ToString("N0");
            string ask = !shownAll
                ? Lang.F("Delete the {0} selected rows from the sent history?", count)
                : rows.Count == _all.Count
                    ? Lang.F("No rows are selected. Delete the whole sent history ({0} rows)?", count)
                    : Lang.F("No rows are selected. Delete the {0} rows shown from the sent history?", count);
            ask += "\n\n" + Lang.T("Telegram keeps the messages already posted. Create Topic… will no longer know these students were posted, " +
                "so they can be posted in the same topic again.") + "\n\n" + Lang.T("This cannot be undone.");
            if (AppDialog.Show(this, ask, Lang.T(Caption), MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            int removed;
            try
            {
                removed = _log.Remove(rows.Select(r => r.Entry));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var gone = new HashSet<Row>(rows);
            _all.RemoveAll(gone.Contains);
            FillTopics();
            Fill();
            _lblCount.Text = Lang.F("{0} rows deleted.", removed.ToString("N0"));
            _lblCount.ForeColor = Theme.Success;
        }

        private void CopySelected()
        {
            List<ListViewItem> picked = _list.SelectedItems.Cast<ListViewItem>().ToList();
            if (picked.Count == 0) picked = _list.Items.Cast<ListViewItem>().ToList();   // nothing selected: the whole list shown
            if (picked.Count == 0) return;
            string text = string.Join("\r\n", picked.Select(i => string.Join("\t", ((Row)i.Tag).Cells)));
            try
            {
                Clipboard.SetText(text);
                _lblCount.Text = Lang.F("Copied: {0}", Lang.F("{0} rows", picked.Count.ToString("N0")));
            }
            catch (ExternalException)
            {
                AppDialog.Show(this, "The clipboard is busy. Try again.", Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenFile()
        {
            string path = _log.FilePath;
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
    }
}
