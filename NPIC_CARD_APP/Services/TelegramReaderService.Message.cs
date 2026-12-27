using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// /message, in a private chat with the bot: what the student writes next goes to the staff (<see cref="Messages"/>,
    /// Telegram → Student Messages…), who answer from Card Studio; the bot sends the answer (<see cref="SendStaffMessageAsync"/>).
    /// "/message text" sends at once. Opened by /message, the button under the /update menu, the one under an answer of the
    /// staff, and in a group by the button of the bot's answer.
    /// <para>
    /// The chat stays open, every message goes to the staff, until the student ends it, uses /update or /check, or is
    /// silent for 24 hours. An answer of the staff opens it again, and a Telegram reply to such an answer always goes to the
    /// staff. Only text is sent; one chat can send <see cref="MaxMessagesPerHour"/> messages an hour.
    /// </para>
    /// </summary>
    public sealed partial class TelegramReaderService
    {
        /// <summary>How many messages one student can send to the staff in an hour.</summary>
        public const int MaxMessagesPerHour = 30;

        /// <summary>Longest answer of the staff: with the line above it, one Telegram message.</summary>
        public const int MaxStaffMessageLength = 3500;

        /// <summary>The messages of /message, both ways (student-messages.json next to messages.json).</summary>
        public StudentMessageStore Messages { get; private set; }

        /// <summary>A student wrote to the staff with /message (or changed such a message), and it was saved. Background thread.</summary>
        public event Action<StudentChatMessage> StudentMessageReceived;

        private sealed class MessageSession
        {
            public bool Open;            // what the student writes goes to the staff
            public bool Explained;       // the long "sent" answer was given: the next ones are short
            public string Album;         // the last album refused: its other pictures get no answer
            public DateTime LastUsed;
            public readonly Queue<DateTime> Sent = new Queue<DateTime>();   // of the last hour
        }

        /// <summary>Private chat id → session. Locked: the staff's answers open a chat from the UI thread.</summary>
        private readonly Dictionary<long, MessageSession> _messageSessions = new Dictionary<long, MessageSession>();

        /// <summary>Prefix of the callback_data of the /message buttons (at most 64 bytes in all).</summary>
        private const string MessagePrefix = "m:";
        private const string MessageNew = MessagePrefix + "new", MessageEnd = MessagePrefix + "end";

        /// <summary>What a message has when it is not text.</summary>
        private static readonly string[] MediaKeys =
        {
            "photo", "video", "video_note", "voice", "audio", "document", "animation", "sticker", "location", "contact"
        };

        private static class MessageText
        {
            public const string CommandDescription = "ផ្ញើសារទៅអ្នកគ្រប់គ្រង (admin)";
            public const string Open = "✉️ ផ្ញើសារទៅអ្នកគ្រប់គ្រង";
            public const string Answer = "↩️ ឆ្លើយតប";
            public const string End = "✔️ បញ្ចប់ការផ្ញើសារ";
            public const string Ask = "✉️ ផ្ញើសារទៅអ្នកគ្រប់គ្រង (admin)\n\n"
                + "សូមសរសេរសាររបស់អ្នក រួចផ្ញើមកទីនេះ។ សូមប្រាប់អត្តលេខ (NPIC-ID) និងឈ្មោះរបស់អ្នកផង ដើម្បីងាយស្រួលជួយ។";
            public const string Sent = "✅ សាររបស់អ្នកត្រូវបានផ្ញើទៅអ្នកគ្រប់គ្រងហើយ។ ចម្លើយនឹងមកដល់ក្នុងការជជែកនេះ។\n\n"
                + "អ្នកអាចសរសេរបន្ថែមទៀតបាន ឬចុច «" + End + "»។";
            public const string SentShort = "✅ បានផ្ញើទៅអ្នកគ្រប់គ្រង។";
            public const string Ended = "✔️ បានបញ្ចប់ការផ្ញើសារ។ បើចង់សរសេរទៅអ្នកគ្រប់គ្រងម្ដងទៀត សូមផ្ញើ /message។";
            public const string TextOnly = "⚠️ អាចផ្ញើបានតែសារជាអក្សរប៉ុណ្ណោះ។ រូបភាព សំឡេង ឬឯកសារនេះ មិនត្រូវបានផ្ញើទៅអ្នកគ្រប់គ្រងទេ។"
                + "\n\nដើម្បីផ្ញើរូបថតថ្មីសម្រាប់កាត សូមប្រើ /photo។";
            public const string TooMany = "⏳ អ្នកបានផ្ញើសារច្រើនពេកហើយ។ សារនេះមិនត្រូវបានផ្ញើទេ។ សូមព្យាយាមម្ដងទៀតក្នុងរយៈពេល {0} នាទី។";
            public const string PrivateOnly = "✉️ ដើម្បីផ្ញើសារទៅអ្នកគ្រប់គ្រង សូមប្រើការជជែកផ្ទាល់ជាមួយ bot។";
            public const string FromStaff = "💬 ចម្លើយពីអ្នកគ្រប់គ្រង៖\n\n";
        }

        // ===================== Messages from the student =====================

        /// <summary>
        /// The part of /message in <see cref="HandleStudentCommandAsync"/>: true / false = handled (false: it could not be
        /// saved, the reader stops), null = the message is not for the staff.
        /// </summary>
        /// <param name="text">The text or caption, normalized; empty for a picture, voice message… without a caption.</param>
        private async Task<bool?> HandleStaffMessageAsync(string token, Dictionary<string, object> msg, long chatId, long messageId,
                                                          string text, string command, bool edited, CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            bool isCommand = command == "message";
            if (!isCommand && command == "start" && UpdateArgument(text) == "message")
            {
                if (!edited) await StartMessageAsync(token, chatId, ct).ConfigureAwait(false);
                return true;
            }
            if (command != null && !isCommand) return null;
            if (isCommand) text = TextAfterCommand(text);

            StudentChatMessage saved = null;
            bool answersStaff = false;
            try
            {
                if (edited) saved = Messages.Find(chatId, messageId);
                else
                {
                    long? answered = TelegramMessage.Json.Long(TelegramMessage.Json.Obj(msg, "reply_to_message"), "message_id");
                    StudentChatMessage to = answered.HasValue ? Messages.Find(chatId, answered.Value) : null;
                    answersStaff = to != null && to.FromStaff;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return FailMessage(cts, ex);
            }

            if (edited)
            {
                if (saved == null) return isCommand ? true : (bool?)null;
                if (text.Length == 0 || text == saved.Text) return true;
                saved.Text = text;
                saved.Edited = true;
                saved.Read = false;
                return SaveMessage(saved, cts);
            }

            if (!isCommand && !answersStaff)
            {
                // The question of /check, /photo or an /update field comes first: an answer of the staff may arrive meanwhile.
                if (!MessageOpen(chatId) || AwaitsCheck(chatId) || AwaitsPhoto(chatId) || AwaitsTypedValue(chatId)) return null;
            }

            if (MediaKeys.Any(msg.ContainsKey))
            {
                string album = TelegramMessage.Json.Str(msg, "media_group_id");
                MessageSession refused = MessageSessionOf(chatId);
                if (album == null || refused.Album != album)
                    await SendCheckAsync(token, chatId, MessageText.TextOnly, null, ct).ConfigureAwait(false);
                refused.Album = album;
                return true;
            }
            if (text.Length == 0)
            {
                if (isCommand) await StartMessageAsync(token, chatId, ct).ConfigureAwait(false);
                return true;
            }

            OpenMessage(chatId);
            MessageSession s = MessageSessionOf(chatId);
            DateTime now = DateTime.Now;
            while (s.Sent.Count > 0 && now - s.Sent.Peek() >= TimeSpan.FromHours(1)) s.Sent.Dequeue();
            if (s.Sent.Count >= MaxMessagesPerHour)
            {
                int minutes = Math.Max(1, (int)Math.Ceiling((s.Sent.Peek().AddHours(1) - now).TotalMinutes));
                await SendCheckAsync(token, chatId, string.Format(CultureInfo.InvariantCulture, MessageText.TooMany, minutes), null, ct).ConfigureAwait(false);
                return true;
            }

            var from = TelegramMessage.Json.Obj(msg, "from");
            if (!SaveMessage(new StudentChatMessage
                {
                    ChatId = chatId, MessageId = messageId, AtLocal = now, Text = text,
                    SenderName = ((TelegramMessage.Json.Str(from, "first_name") ?? "") + " " + (TelegramMessage.Json.Str(from, "last_name") ?? "")).Trim(),
                    SenderUsername = TelegramMessage.Json.Str(from, "username")
                }, cts))
                return false;

            s.Sent.Enqueue(now);
            string answer = s.Explained ? MessageText.SentShort : MessageText.Sent;
            s.Explained = true;
            await SendCheckAsync(token, chatId, answer, Markup(Row(RawButton(MessageText.End, MessageEnd))), ct).ConfigureAwait(false);
            return true;
        }

        /// <summary>Asks for the message; a question of /check or /update still open is dropped.</summary>
        private Task StartMessageAsync(string token, long chatId, CancellationToken ct)
        {
            OpenMessage(chatId);
            return SendCheckAsync(token, chatId, MessageText.Ask, Markup(Row(RawButton(MessageText.End, MessageEnd))), ct);
        }

        /// <summary>A /message button was pressed. Always answered, so Telegram stops its spinner.</summary>
        private async Task HandleMessageButtonAsync(string token, Dictionary<string, object> button, CancellationToken ct)
        {
            string buttonId = TelegramMessage.Json.Str(button, "id"), data = TelegramMessage.Json.Str(button, "data") ?? "";
            var msg = TelegramMessage.Json.Obj(button, "message");
            var chat = TelegramMessage.Json.Obj(msg, "chat");
            long? chatId = TelegramMessage.Json.Long(chat, "id"), messageId = TelegramMessage.Json.Long(msg, "message_id");
            if (buttonId == null) return;
            bool isPrivate = chatId.HasValue && TelegramMessage.Json.Str(chat, "type") == "private";
            await AnswerButtonAsync(token, buttonId, isPrivate ? null : ButtonText.PrivateOnly, !isPrivate, ct).ConfigureAwait(false);
            if (!isPrivate) return;

            if (data == MessageNew) await StartMessageAsync(token, chatId.Value, ct).ConfigureAwait(false);
            else if (data == MessageEnd)
            {
                EndMessage(chatId.Value);
                if (messageId.HasValue) await RemoveKeyboardAsync(token, chatId.Value, messageId.Value, ct).ConfigureAwait(false);
                await SendCheckAsync(token, chatId.Value, MessageText.Ended, null, ct).ConfigureAwait(false);
            }
        }

        private bool SaveMessage(StudentChatMessage m, CancellationTokenSource cts)
        {
            try
            {
                Messages.Upsert(m);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return FailMessage(cts, ex);
            }
            Raise(StudentMessageReceived, m);
            return true;
        }

        /// <summary>Stops the reader, so the message is read again on the next connect. Always false.</summary>
        private bool FailMessage(CancellationTokenSource cts, Exception ex)
        {
            Fail(cts, Lang.F("Could not save a student's message to {0}:", Messages.FilePath) + " " + ex.Message
                + "\n" + Lang.T("It will be read again the next time you connect."));
            return false;
        }

        // ===================== Session =====================

        /// <summary>The next messages go to the staff, not to a field of /update or to /check. Reader's thread only.</summary>
        private void OpenMessage(long chatId)
        {
            ButtonSession update = ButtonSessionOf(chatId);
            if (update != null) update.Awaiting = null;
            EndCheck(chatId);
            MessageSessionOf(chatId).Open = true;
        }

        private bool MessageOpen(long chatId)
        {
            lock (_messageSessions)
            {
                MessageSession s;
                return _messageSessions.TryGetValue(chatId, out s) && s.Open && DateTime.Now - s.LastUsed < ButtonSessionLifetime;
            }
        }

        /// <summary>The next message is not for the staff any more: the student ended the chat, or went on with /update or /check.</summary>
        private void EndMessage(long chatId)
        {
            lock (_messageSessions)
            {
                MessageSession s;
                if (!_messageSessions.TryGetValue(chatId, out s)) return;
                s.Open = false;
                s.Explained = false;
            }
        }

        private MessageSession MessageSessionOf(long chatId)
        {
            lock (_messageSessions)
            {
                DateTime now = DateTime.Now;
                foreach (long old in _messageSessions.Where(p => now - p.Value.LastUsed > ButtonSessionLifetime).Select(p => p.Key).ToList())
                    _messageSessions.Remove(old);
                MessageSession s;
                if (!_messageSessions.TryGetValue(chatId, out s)) _messageSessions[chatId] = s = new MessageSession();
                s.LastUsed = now;
                return s;
            }
        }

        // ===================== Answers of the staff =====================

        /// <summary>
        /// Sends an answer of the staff to the student and saves it. Works whether or not the reader is connected. Returns
        /// why the sent answer could not be saved, or null. Throws like <see cref="PostToTopicAsync"/> when it was not sent;
        /// <see cref="ExplainStudentChat"/> gives the reason for the user.
        /// </summary>
        public async Task<string> SendStaffMessageAsync(string token, long chatId, string text, string staffName, CancellationToken ct)
        {
            token = CheckToken(token);
            text = TextNormalizer.Normalize((text ?? "").Trim().Replace("\r\n", "\n"));
            if (text.Length == 0) throw new ArgumentException("An answer needs a text.", "text");
            if (text.Length > MaxStaffMessageLength) text = text.Substring(0, MaxStaffMessageLength);

            var sent = await CallAsync(token, "sendMessage", ct, Form(new[]
            {
                Field("chat_id", chatId), Field("text", MessageText.FromStaff + text),
                Field("reply_markup", Markup(Row(RawButton(MessageText.Answer, MessageNew))))
            })).ConfigureAwait(false) as Dictionary<string, object>;

            // What the student writes next is an answer, unless the bot is waiting for something else from them.
            lock (_messageSessions) MessageSessionOf(chatId).Open = true;

            try
            {
                Messages.Upsert(new StudentChatMessage
                {
                    ChatId = chatId, MessageId = TelegramMessage.Json.Long(sent, "message_id") ?? -DateTime.Now.Ticks,
                    FromStaff = true, Read = true, SenderName = staffName ?? "", AtLocal = DateTime.Now, Text = text
                });
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return ex.Message;
            }
        }

        /// <summary><see cref="Explain"/> for a private chat with a student.</summary>
        public static string ExplainStudentChat(Exception ex)
        {
            var api = ex as TelegramApiException;
            string d = api == null ? "" : api.Message ?? "";
            if (d.IndexOf("blocked by the user", StringComparison.OrdinalIgnoreCase) >= 0
                || d.IndexOf("user is deactivated", StringComparison.OrdinalIgnoreCase) >= 0
                || d.IndexOf("chat not found", StringComparison.OrdinalIgnoreCase) >= 0)
                return Lang.T("The student blocked the bot, deleted their account, or wrote to another bot. The bot can write to them again once they send it a message.");
            return Explain(ex);
        }
    }
}
