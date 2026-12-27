using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Telegram → Student Messages…: what students wrote to the staff with /message, one chat per student, the newest
    /// first. Pick one to read it and type an answer, which the bot sends to the student. New messages appear while the
    /// page is open; a chat is read once it is shown in front. An answer typed and not sent stays with its chat.
    /// </summary>
    internal sealed class TelegramMessagesForm : ModalForm
    {
        private static readonly Font HeadFont = new Font(CardFonts.UI, 8.25f, FontStyle.Bold);
        private static readonly Font BodyFont = new Font(CardFonts.UI, 10.5f);

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly ListView _list;
        private readonly Font _unreadFont;
        private readonly Label _lblWho, _lblId, _lblStatus;
        private readonly RichTextBox _chat;
        private readonly TextBox _txtAnswer;
        private readonly Button _btnSend;
        private readonly Dictionary<long, string> _drafts = new Dictionary<long, string>();

        private List<StudentChatMessage> _all = new List<StudentChatMessage>();
        private long? _shown;      // the chat on the right
        private bool _filling, _busy;

        /// <param name="chatId">The chat to show first; null = the newest one.</param>
        public TelegramMessagesForm(TelegramReaderService reader, AppSettings settings, long? chatId)
        {
            _reader = reader;
            _settings = settings;
            _shown = chatId;

            Text = "Student Messages";
            Subtitle = "Messages students sent with /message: your answer is sent to them by the bot";
            Glyph = Theme.IcoMessage;
            DimOwner = false;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(960, work.Width), Math.Min(660, work.Height));
            MinimumSize = new Size(Math.Min(760, work.Width), Math.Min(480, work.Height));

            // ---- Chats (left) ----
            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextMain, HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _unreadFont = new Font(_list.Font, FontStyle.Bold);
            _list.Columns.Add("Name", 160);
            _list.Columns.Add("Last message", 100);
            _list.Columns.Add("Unread", 70);
            _list.SelectedIndexChanged += (s, e) =>
            {
                if (_filling || _list.SelectedItems.Count == 0) return;
                var picked = (long)_list.SelectedItems[0].Tag;
                BeginInvoke((Action)(() =>   // later: showing a chat fills the list again, which its own event must not do
                {
                    if (IsDisposed || _busy || picked == _shown) return;
                    ShowStatus("", Theme.TextSoft);
                    ShowChat(picked);
                }));
            };
            var left = new Panel { Dock = DockStyle.Left, Width = 340, BackColor = Theme.Surface, Padding = new Padding(8, 8, 0, 0) };
            left.Controls.Add(_list);
            var divider = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Border };

            // ---- Chat (right). Names and messages are data: never looked up in the Khmer table. ----
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Theme.Surface, Padding = new Padding(18, 10, 18, 4)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 92f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _lblWho = Lang.Keep(new Label
            {
                AutoSize = true, Font = new Font(CardFonts.UI, 10.5f, FontStyle.Bold), ForeColor = Theme.TextMain, UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 2)
            });
            _lblId = Lang.Keep(new Label { AutoSize = true, ForeColor = Theme.TextSoft, UseMnemonic = false, Margin = new Padding(0, 0, 0, 6) });
            _chat = Lang.Keep(new ModernRichTextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = false, BorderStyle = BorderStyle.FixedSingle, WordWrap = true,
                BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, Font = BodyFont, ScrollBars = RichTextBoxScrollBars.Vertical,
                Margin = new Padding(0, 0, 0, 8)
            });
            _txtAnswer = Lang.Keep(new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Font = BodyFont,
                BackColor = Theme.Surface, ForeColor = Theme.TextMain, MaxLength = TelegramReaderService.MaxStaffMessageLength,
                Margin = new Padding(0, 0, 0, 4)
            });
            _lblStatus = Lang.Keep(new Label { AutoSize = true, MaximumSize = new Size(560, 0), UseMnemonic = false, Margin = new Padding(0, 2, 0, 2) });
            body.Controls.Add(_lblWho, 0, 0);
            body.Controls.Add(_lblId, 0, 1);
            body.Controls.Add(_chat, 0, 2);
            body.Controls.Add(new Label
            {
                Text = "Your answer (Ctrl+Enter sends it):", AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 4)
            }, 0, 3);
            body.Controls.Add(_txtAnswer, 0, 4);
            body.Controls.Add(_lblStatus, 0, 5);

            // ---- Buttons ----
            FlowLayoutPanel footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnSend = ModalUi.Button("Send Answer", PillKind.Primary, (s, e) => SendAnswer());
            footer.Controls.Add(btnClose);   // right-to-left flow
            footer.Controls.Add(_btnSend);
            new ToolTip().SetTip(_btnSend, "Send the answer to the student (Ctrl+Enter)");

            Controls.Add(body);
            Controls.Add(divider);
            Controls.Add(left);
            Controls.Add(footer);
            CancelButton = btnClose;
        }

        /// <summary>"First Last (@username)" of the student who wrote it.</summary>
        public static string NameOf(StudentChatMessage m)
        {
            string name = m.SenderName ?? "";
            if (!string.IsNullOrEmpty(m.SenderUsername)) name = (name + " (@" + m.SenderUsername + ")").Trim();
            return name.Length > 0 ? name : m.ChatId.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Shows this chat while the page is open already (the alert of a message was clicked).</summary>
        public void ShowChat(long? chatId)
        {
            if (!chatId.HasValue || _busy || IsDisposed) return;
            KeepDraft();
            _shown = chatId;
            Reload(true);
        }

        /// <summary>A student wrote (UI thread): the list again, and the chat shown when it is theirs.</summary>
        public void MessageArrived()
        {
            if (IsHandleCreated && !IsDisposed) Reload(false);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!_reader.IsActive)
                ShowStatus("The bot is not connected: what students write arrives after Telegram › Connect.", Theme.Warning);
            Reload(true);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (_all.Count > 0) Reload(false);   // what arrived while another window was in front is read now
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            KeepDraft();
            if (_busy) e.Cancel = true;   // the answer is being sent
            else if (e.CloseReason == CloseReason.UserClosing && _drafts.Count > 0
                && AppDialog.Show(this, Lang.T("The answer you typed was not sent. Close anyway?"), Lang.T("Student Messages"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _unreadFont.Dispose();
            base.Dispose(disposing);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter))
            {
                SendAnswer();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ===================== Chats =====================

        /// <summary>
        /// Reads the messages again and shows the chats, the newest first. The chat shown is marked read when this window is
        /// in front. <paramref name="opened"/>: the chat was just opened, so its answer box is filled too.
        /// </summary>
        private void Reload(bool opened)
        {
            try
            {
                _all = _reader.Messages.Items;
                if (_shown == null && _all.Count > 0) _shown = _all.OrderBy(m => m.AtLocal).Last().ChatId;
                if (_shown != null && ActiveForm == this && _reader.Messages.MarkRead(_shown.Value)) _all = _reader.Messages.Items;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowStatus(Lang.F("Could not read or save the messages in {0}:", _reader.Messages.FilePath) + " " + ex.Message, Theme.Danger);
            }
            FillList();
            ShowSelected(opened);
        }

        private void FillList()
        {
            _filling = true;
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (var chat in _all.GroupBy(m => m.ChatId).OrderByDescending(g => g.Max(m => m.AtLocal)))
                {
                    int unread = chat.Count(m => !m.Read);
                    var item = new ListViewItem(new[]
                    {
                        ChatName(chat), chat.Max(m => m.AtLocal).ToString("dd-MMM HH:mm", CultureInfo.InvariantCulture),
                        unread == 0 ? "" : unread.ToString(CultureInfo.InvariantCulture)
                    }) { Tag = chat.Key };
                    if (unread > 0) item.Font = _unreadFont;
                    _list.Items.Add(item);
                    if (chat.Key != _shown) continue;
                    item.Selected = item.Focused = true;
                    item.EnsureVisible();
                }
            }
            finally
            {
                _list.EndUpdate();
                _filling = false;
            }
        }

        /// <summary>The student's name as in their last message.</summary>
        private static string ChatName(IEnumerable<StudentChatMessage> chat)
        {
            StudentChatMessage last = chat.LastOrDefault(m => !m.FromStaff);
            return last != null ? NameOf(last) : chat.First().ChatId.ToString(CultureInfo.InvariantCulture);
        }

        private void ShowSelected(bool opened)
        {
            List<StudentChatMessage> chat = _all.Where(m => m.ChatId == _shown).ToList();
            bool any = chat.Count > 0;
            _txtAnswer.Enabled = any && !_busy;
            _btnSend.Enabled = any && !_busy;
            if (!any)
            {
                _lblWho.Text = _lblId.Text = "";
                _chat.Text = _all.Count == 0 ? Lang.T("No student has written yet. Students send /message to the bot.") : "";
                return;
            }

            if (opened)
            {
                string draft;
                _txtAnswer.Text = _drafts.TryGetValue(_shown.Value, out draft) ? draft : "";
                if (chat.Any(m => !m.Read) && ActiveForm == this)
                {
                    Reload(false);   // marks it read, then shows it
                    return;
                }
            }
            _lblWho.Text = ChatName(chat);
            _lblId.Text = StudentHint(_shown.Value);
            _lblId.Visible = _lblId.Text.Length > 0;

            _chat.Clear();
            foreach (StudentChatMessage m in chat)
            {
                if (_chat.TextLength > 0) Append("\n", BodyFont, Theme.TextMain);
                string head = (m.FromStaff ? "↩ " + (string.IsNullOrEmpty(m.SenderName) ? "Admin" : m.SenderName) : NameOf(m))
                    + "  ·  " + m.AtLocal.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture)
                    + (m.Edited ? "  ·  " + Lang.T("edited") : "");
                Append(head + "\n", HeadFont, m.FromStaff ? Theme.Accent : Theme.TextSoft);
                Append((m.Text ?? "").Replace("\r\n", "\n") + "\n", BodyFont, Theme.TextMain);
            }
            _chat.SelectionStart = _chat.TextLength;
            _chat.ScrollToCaret();
        }

        private void Append(string text, Font font, Color color)
        {
            _chat.SelectionStart = _chat.TextLength;
            _chat.SelectionLength = 0;
            _chat.SelectionFont = font;
            _chat.SelectionColor = color;
            _chat.AppendText(text);
        }

        /// <summary>
        /// Who the student may be: the NPIC-ID of the last correction sent from this Telegram account, with the name in the
        /// loaded list. Only a hint: Telegram does not say which student writes, and one may correct a friend's data.
        /// </summary>
        private string StudentHint(long chatId)
        {
            StudentCorrection c = _reader.Corrections.Items.LastOrDefault(x => x.SenderId == chatId && !string.IsNullOrWhiteSpace(x.StudentId));
            if (c == null) return "";
            TelegramReaderService.StudentFinder find = _reader.FindStudent;
            bool loaded;
            Student s = find == null ? null : find(c.StudentId, out loaded);
            string name = s == null ? "" : string.IsNullOrEmpty(s.NameKh) ? s.NameEn : s.NameKh;
            return Lang.F("NPIC-ID in their last /update: {0}", c.StudentId) + (string.IsNullOrEmpty(name) ? "" : "  ·  " + name);
        }

        private void KeepDraft()
        {
            if (_shown == null) return;
            if (_txtAnswer.Text.Trim().Length == 0) _drafts.Remove(_shown.Value);
            else _drafts[_shown.Value] = _txtAnswer.Text;
        }

        // ===================== Answer =====================

        private async void SendAnswer()
        {
            if (_busy || _shown == null || !_btnSend.Enabled) return;
            string text = _txtAnswer.Text.Trim();
            if (text.Length == 0)
            {
                ShowStatus("Type the answer first.", Theme.Warning);
                _txtAnswer.Focus();
                return;
            }
            string token = _settings.TelegramBotToken;
            if (string.IsNullOrEmpty(token))
            {
                ShowStatus("No bot token is saved. Connect the bot in Telegram › Bot Settings… first.", Theme.Danger);
                return;
            }

            SetBusy(true);
            ShowStatus("Sending…", Theme.TextSoft);
            bool sent = false;
            try
            {
                string problem = await _reader.SendStaffMessageAsync(token, _shown.Value, text,
                    Session.Current != null ? Session.Current.Name : "", CancellationToken.None);
                sent = true;
                if (problem == null) ShowStatus("The answer was sent.", Theme.Success);
                else ShowStatus(Lang.T("The answer was sent, but could not be saved here:") + " " + problem, Theme.Warning);
            }
            catch (Exception ex)
            {
                // Everything is shown here: escaping this async void handler would end the program.
                ShowStatus(Lang.T("The answer was not sent:") + " " + TelegramReaderService.ExplainStudentChat(ex), Theme.Danger);
            }
            if (IsDisposed) return;
            SetBusy(false);
            if (sent)
            {
                _drafts.Remove(_shown.Value);
                _txtAnswer.Clear();
            }
            Reload(false);
            _txtAnswer.Focus();
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _list.Enabled = _txtAnswer.Enabled = _btnSend.Enabled = !busy;
            UseWaitCursor = busy;
        }

        private void ShowStatus(string text, Color color)
        {
            _lblStatus.Text = Lang.T(text);
            _lblStatus.ForeColor = color;
        }
    }
}
