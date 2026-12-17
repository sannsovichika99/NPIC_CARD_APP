using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Group Message Reader" page (Telegram menu, Ctrl+Shift+Y): the bot token (masked), Connect / Disconnect, the
    /// reader's status, and the messages saved in messages.json — newest first, updated live while connected, with the
    /// group, forum topic and sender of each. The reader keeps running after the page is closed.
    /// </summary>
    public class TelegramReaderForm : ModalForm
    {
        /// <summary>Rows shown at most (the newest); messages.json keeps them all.</summary>
        private const int MaxRows = 2000;

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;

        private readonly TextBox _txtToken, _txtSearch;
        private readonly CheckBox _chkShowToken, _chkAutoStart;
        private readonly Label _lblState, _lblDetail, _lblBot, _lblFile, _lblCount;
        private readonly ListView _list;
        private readonly PillButton _btnConnect;
        private readonly Dictionary<string, ListViewItem> _rows = new Dictionary<string, ListViewItem>(StringComparer.Ordinal);
        private bool _busy;

        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk (the main window's settings object).</param>
        public TelegramReaderForm(TelegramReaderService reader, AppSettings settings, Action saveSettings)
        {
            _reader = reader;
            _settings = settings;
            _saveSettings = saveSettings;

            Text = "Group Message Reader";
            Subtitle = "New messages from your Telegram groups and forum topics, read by your bot";
            Glyph = Theme.IcoMessage;
            KeyPreview = true;
            Resizable = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1080, work.Width), Math.Min(720, work.Height));
            MinimumSize = new Size(Math.Min(820, work.Width), Math.Min(560, work.Height));

            // ---- Connection ----
            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface,
                Padding = new Padding(22, 14, 22, 4)
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            _txtToken = new TextBox
            {
                Width = 420, UseSystemPasswordChar = true, Text = settings.TelegramBotToken, Margin = new Padding(0, 4, 10, 4)
            };
            _txtToken.HandleCreated += (s, e) => SetCueBanner(_txtToken, "Paste the bot token from @BotFather, e.g. 123456789:AAH…");
            _chkShowToken = new CheckBox { Text = "Show", AutoSize = true, Margin = new Padding(0, 6, 0, 0), ForeColor = Theme.TextMain };
            _chkShowToken.CheckedChanged += (s, e) => _txtToken.UseSystemPasswordChar = !_chkShowToken.Checked;
            var tokenRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Theme.Surface };
            tokenRow.Controls.Add(_txtToken);
            tokenRow.Controls.Add(_chkShowToken);

            _lblState = Value(true);
            _lblDetail = Value(false);
            _lblBot = Value(false);
            _lblFile = Value(false);
            _lblFile.Cursor = Cursors.Hand;
            _lblFile.ForeColor = Theme.Accent;
            _lblFile.Click += (s, e) => OpenFile();
            _chkAutoStart = new CheckBox
            {
                Text = "Connect when Card Studio starts", AutoSize = true, Checked = settings.TelegramReaderEnabled,
                Margin = new Padding(0, 6, 0, 6), ForeColor = Theme.TextMain
            };
            _chkAutoStart.CheckedChanged += (s, e) => { _settings.TelegramReaderEnabled = _chkAutoStart.Checked; _saveSettings(); };

            AddRow(top, "Bot token", tokenRow);
            AddRow(top, "Status", _lblState);
            AddRow(top, "", _lblDetail);
            AddRow(top, "Bot", _lblBot);
            AddRow(top, "Saved to", _lblFile);
            AddRow(top, "", _chkAutoStart);

            var hint = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 52, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                UseMnemonic = false, Padding = new Padding(22, 2, 22, 6),
                Text = "Add the bot to the group. So it can read every message, in @BotFather send /setprivacy → Disable, " +
                       "then remove the bot from the group and add it again (or make it a group admin). " +
                       "Only messages sent after that are read; older chat history cannot be."
            };

            // ---- Messages ----
            var bar = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 40, ColumnCount = 3, BackColor = Theme.Surface, Padding = new Padding(22, 4, 22, 4)
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280f));
            bar.Controls.Add(new Label
            {
                Text = "Messages", AutoSize = true, Font = new Font(Font, FontStyle.Bold), ForeColor = Theme.TextMain,
                Margin = new Padding(0, 7, 10, 0)
            }, 0, 0);
            _lblCount = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 7, 0, 0), UseMnemonic = false };
            bar.Controls.Add(_lblCount, 1, 0);
            _txtSearch = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 0) };
            _txtSearch.HandleCreated += (s, e) => SetCueBanner(_txtSearch, "Search messages, groups, senders… (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) => LoadMessages(false);
            bar.Controls.Add(_txtSearch, 2, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain
            };
            _list.Columns.Add("Received", 120);
            _list.Columns.Add("Group", 170);
            _list.Columns.Add("Topic", 60);
            _list.Columns.Add("From", 170);
            _list.Columns.Add("Message", 400);
            _list.Resize += (s, e) => _list.Columns[4].Width = Math.Max(160, _list.ClientSize.Width - 520 - 4);
            _list.DoubleClick += (s, e) => CopySelected();
            var listHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(22, 0, 22, 10) };
            listHost.Controls.Add(_list);

            // ---- Footer ----
            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            _btnConnect = ModalUi.Button("Connect", PillKind.Primary, (s, e) => ToggleConnect());
            footer.Controls.Add(btnClose);
            footer.Controls.Add(_btnConnect);
            footer.Controls.Add(ModalUi.Button("Open Messages File", PillKind.Secondary, (s, e) => OpenFile()));
            footer.Controls.Add(ModalUi.Button("Copy Message", PillKind.Ghost, (s, e) => CopySelected()));

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(listHost);
            Controls.Add(bar);
            Controls.Add(hint);
            Controls.Add(top);
            Controls.Add(footer);
            CancelButton = btnClose;

            _reader.StatusChanged += OnStatusChanged;
            _reader.MessageReceived += OnMessageReceived;
            RefreshState();
            LoadMessages(true);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_txtToken.TextLength == 0) _txtToken.Focus();
            else _list.Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _reader.StatusChanged -= OnStatusChanged;
            _reader.MessageReceived -= OnMessageReceived;
            base.OnFormClosed(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.F:
                    _txtSearch.Focus();
                    _txtSearch.SelectAll();
                    return true;
                case Keys.Control | Keys.C:
                    if (ActiveControl == _list) { CopySelected(); return true; }
                    break;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ===================== Connect / Disconnect =====================

        private async void ToggleConnect()
        {
            if (_busy) return;
            _busy = true;
            _btnConnect.Enabled = false;
            try
            {
                if (_reader.IsActive)
                {
                    _settings.TelegramReaderEnabled = false;
                    _saveSettings();
                    if (!IsDisposed) _chkAutoStart.Checked = false;
                    await _reader.StopAsync();
                    return;
                }

                string token = _txtToken.Text.Trim();
                if (token.Length == 0)
                {
                    AppDialog.Show(this, "Paste the bot token from @BotFather first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _txtToken.Focus();
                    return;
                }

                if (await _reader.StartAsync(token))
                {
                    // Kept only once Telegram accepted it, DPAPI-encrypted for this Windows user.
                    _settings.TelegramBotToken = token;
                    _settings.TelegramReaderEnabled = true;
                    _saveSettings();
                    if (IsDisposed) return;
                    _chkAutoStart.Checked = true;
                    _txtToken.Text = token;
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
            catch (InvalidOperationException) { }   // the page is closing
        }

        private void RefreshState()
        {
            ReaderStatus status = _reader.Status;
            string detail = _reader.StatusDetail;
            switch (status)
            {
                case ReaderStatus.Validating: SetState(_lblState, "● Checking the bot token…", Theme.Warning); break;
                case ReaderStatus.Connecting: SetState(_lblState, "● Connecting…", Theme.Warning); break;
                case ReaderStatus.Connected: SetState(_lblState, "● Connected — reading new group messages", Theme.Success); break;
                case ReaderStatus.Reconnecting: SetState(_lblState, "● Reconnecting…", Theme.Warning); break;
                case ReaderStatus.Stopping: SetState(_lblState, "● Disconnecting…", Theme.TextMuted); break;
                case ReaderStatus.Error: SetState(_lblState, "● Stopped by a problem", Theme.Danger); break;
                default: SetState(_lblState, "● Disconnected — paste the bot token and press Connect", Theme.TextMuted); break;
            }
            _lblDetail.Text = detail ?? "";
            _lblDetail.ForeColor = status == ReaderStatus.Error ? Theme.Danger : Theme.TextSoft;
            _lblDetail.Visible = !string.IsNullOrEmpty(detail);

            bool active = _reader.IsActive;
            _lblBot.Text = string.IsNullOrEmpty(_reader.BotUsername) ? Lang.T("Not checked yet") : "@" + _reader.BotUsername;
            _lblBot.ForeColor = string.IsNullOrEmpty(_reader.BotUsername) ? Theme.TextSoft : Theme.TextMain;
            _lblFile.Text = _reader.Store.FilePath;
            _btnConnect.Text = Lang.T(active || status == ReaderStatus.Stopping ? "Disconnect" : "Connect");
            _btnConnect.Enabled = !_busy && status != ReaderStatus.Stopping;
            _txtToken.ReadOnly = active;
        }

        private static void SetState(Label label, string text, Color color)
        {
            label.Text = Lang.T(text);
            label.ForeColor = color;
        }

        // ===================== Messages =====================

        private void OnMessageReceived(TelegramMessage message)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!IsDisposed) AddOrUpdate(message, true); })); }
            catch (InvalidOperationException) { }
        }

        /// <summary>
        /// Fills the list (newest first), filtered by the search box. <paramref name="fromDisk"/>: read messages.json again
        /// first — skipped while the reader is active, as it keeps the file loaded.
        /// </summary>
        private void LoadMessages(bool fromDisk)
        {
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
                _lblCount.Text = query.Length == 0
                    ? Lang.F("{0} saved", all.Count.ToString("N0"))
                    : Lang.F("{0} of {1} match", shown.Count.ToString("N0"), all.Count.ToString("N0"));
                _lblCount.ForeColor = Theme.TextSoft;
            }
        }

        /// <param name="live">A message that just arrived: put it on top (or update its row), unless the search hides it.</param>
        private void AddOrUpdate(TelegramMessage m, bool live)
        {
            if (live && !Matches(m, _txtSearch.Text.Trim())) return;
            string key = m.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + m.MessageId.ToString(CultureInfo.InvariantCulture);
            string[] cells =
            {
                m.ReceivedDateLocal == DateTimeOffset.MinValue ? "" : m.ReceivedDateLocal.LocalDateTime.ToString("yyyy-MM-dd HH:mm"),
                m.GroupTitle ?? "",
                m.MessageThreadId.HasValue ? "#" + m.MessageThreadId.Value.ToString(CultureInfo.InvariantCulture) : "",
                m.SenderDisplay,
                (m.IsEdited ? "✎ " : "") + OneLine(m.Text)
            };

            ListViewItem item;
            if (_rows.TryGetValue(key, out item))
            {
                for (int i = 0; i < cells.Length; i++) item.SubItems[i].Text = cells[i];
                item.Tag = m;
                return;
            }
            item = new ListViewItem(cells) { Tag = m, ToolTipText = m.Text };
            _rows[key] = item;
            if (live)
            {
                _list.Items.Insert(0, item);
                while (_list.Items.Count > MaxRows)
                {
                    ListViewItem last = _list.Items[_list.Items.Count - 1];
                    var lm = (TelegramMessage)last.Tag;
                    _rows.Remove(lm.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + lm.MessageId.ToString(CultureInfo.InvariantCulture));
                    _list.Items.RemoveAt(_list.Items.Count - 1);
                }
                _lblCount.Text = Lang.F("{0} saved", _reader.Store.Count.ToString("N0"));
                _lblCount.ForeColor = Theme.TextSoft;
            }
            else _list.Items.Add(item);
        }

        private static bool Matches(TelegramMessage m, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            return Has(m.Text, query) || Has(m.GroupTitle, query) || Has(m.SenderDisplay, query);
        }

        private static bool Has(string text, string query)
        {
            return text != null && text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private static string OneLine(string text)
        {
            return (text ?? "").Replace("\r\n", " ⏎ ").Replace('\n', ' ').Replace('\r', ' ');
        }

        // ===================== Actions =====================

        /// <summary>Copies the text of the selected messages (one per paragraph) to the clipboard.</summary>
        private void CopySelected()
        {
            List<TelegramMessage> picked = _list.SelectedItems.Cast<ListViewItem>().Select(i => (TelegramMessage)i.Tag).ToList();
            if (picked.Count == 0) return;
            var sb = new StringBuilder();
            foreach (TelegramMessage m in picked)
            {
                if (sb.Length > 0) sb.Append("\r\n\r\n");
                sb.Append(m.Text);
            }
            try
            {
                Clipboard.SetText(sb.ToString());
            }
            catch (ExternalException)
            {
                AppDialog.Show(this, "The clipboard is busy. Try again.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenFile()
        {
            string path = _reader.Store.FilePath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", File.Exists(path) ? "/select,\"" + path + "\"" : "\"" + dir + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ===================== Layout helpers =====================

        private static Label Value(bool bold)
        {
            var l = new Label
            {
                AutoSize = true, ForeColor = Theme.TextMain, UseMnemonic = false,
                Margin = new Padding(0, 6, 0, 6), MaximumSize = new Size(760, 0)
            };
            if (bold) l.Font = new Font(Control.DefaultFont, FontStyle.Bold);
            return l;
        }

        private static void AddRow(TableLayoutPanel table, string caption, Control value)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label
            {
                Text = caption, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 6, 8, 6)
            }, 0, table.RowCount);
            table.Controls.Add(value, 1, table.RowCount);
            table.RowCount++;
        }

        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T(text));
        }
    }
}
