using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace NPIC_CARD_APP.Services
{
    /// <summary>One message between a student and the staff, through /message of the Telegram bot (a private chat).</summary>
    public sealed class StudentChatMessage
    {
        public long ChatId { get; set; }
        public long MessageId { get; set; }
        /// <summary>True = an answer of the staff, sent by the bot; false = written by the student.</summary>
        public bool FromStaff { get; set; }
        /// <summary>The student's name in Telegram, or the Card Studio user who answered (never sent to the student).</summary>
        public string SenderName { get; set; }
        /// <summary>The student's @username without the @, or null.</summary>
        public string SenderUsername { get; set; }
        public DateTime AtLocal { get; set; }
        public string Text { get; set; }
        /// <summary>The student changed the message in Telegram after sending it.</summary>
        public bool Edited { get; set; }
        /// <summary>The staff have seen it (always true for an answer of the staff).</summary>
        public bool Read { get; set; }

        public StudentChatMessage Clone()
        {
            return (StudentChatMessage)MemberwiseClone();
        }
    }

    /// <summary>
    /// The messages of /message, both ways: student-messages.json next to messages.json. Used from the reader's background
    /// thread and the UI thread; every message handed out is a copy. Methods throw IOException /
    /// UnauthorizedAccessException when the file cannot be read or written, and then change nothing.
    /// </summary>
    public sealed class StudentMessageStore
    {
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
        private readonly object _gate = new object();
        private List<StudentChatMessage> _items;   // null = not read yet

        public StudentMessageStore(string messagesPath)
        {
            FilePath = Path.Combine(Path.GetDirectoryName(messagesPath) ?? "", "student-messages.json");
        }

        public string FilePath { get; private set; }

        /// <summary>Every message, in the order they were saved.</summary>
        public List<StudentChatMessage> Items
        {
            get { lock (_gate) return Loaded().Select(m => m.Clone()).ToList(); }
        }

        public int UnreadCount
        {
            get { lock (_gate) return Loaded().Count(m => !m.Read); }
        }

        /// <summary>The saved message, or null.</summary>
        public StudentChatMessage Find(long chatId, long messageId)
        {
            lock (_gate)
            {
                StudentChatMessage m = Loaded().FirstOrDefault(x => x.ChatId == chatId && x.MessageId == messageId);
                return m == null ? null : m.Clone();
            }
        }

        /// <summary>Adds the message; one saved already (read again after a failure, or edited) is replaced.</summary>
        public void Upsert(StudentChatMessage message)
        {
            lock (_gate)
            {
                var next = new List<StudentChatMessage>(Loaded());
                int at = next.FindIndex(x => x.ChatId == message.ChatId && x.MessageId == message.MessageId);
                if (at >= 0) next[at] = message.Clone();
                else next.Add(message.Clone());
                Save(next);
            }
        }

        /// <summary>The staff opened this chat: its messages are read. False when they all were already.</summary>
        public bool MarkRead(long chatId)
        {
            lock (_gate)
            {
                if (!Loaded().Any(m => m.ChatId == chatId && !m.Read)) return false;
                Save(_items.Select(m =>
                {
                    if (m.ChatId != chatId || m.Read) return m;
                    StudentChatMessage read = m.Clone();
                    read.Read = true;
                    return read;
                }).ToList());
                return true;
            }
        }

        // ---------- JSON ----------

        private List<StudentChatMessage> Loaded()
        {
            return _items ?? (_items = JsonListFile.Read(FilePath, FromDict));
        }

        /// <summary>Writes the file, then keeps the list.</summary>
        private void Save(List<StudentChatMessage> items)
        {
            JsonListFile.Write(FilePath, items.Select(ToDict));
            _items = items;
        }

        private static Dictionary<string, object> ToDict(StudentChatMessage m)
        {
            return new Dictionary<string, object>
            {
                { "chat_id", m.ChatId }, { "message_id", m.MessageId }, { "from_staff", m.FromStaff },
                { "sender_name", m.SenderName ?? "" }, { "sender_username", m.SenderUsername },
                { "at", m.AtLocal.ToString(TimeFormat, CultureInfo.InvariantCulture) }, { "text", m.Text ?? "" },
                { "edited", m.Edited }, { "read", m.Read }
            };
        }

        private static StudentChatMessage FromDict(Dictionary<string, object> d)
        {
            long? chat = TelegramMessage.Json.Long(d, "chat_id"), message = TelegramMessage.Json.Long(d, "message_id");
            if (!chat.HasValue || !message.HasValue) return null;
            DateTime at;
            DateTime.TryParseExact(TelegramMessage.Json.Str(d, "at"), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at);
            return new StudentChatMessage
            {
                ChatId = chat.Value, MessageId = message.Value, FromStaff = TelegramMessage.Json.Bool(d, "from_staff"),
                SenderName = TelegramMessage.Json.Str(d, "sender_name") ?? "", SenderUsername = TelegramMessage.Json.Str(d, "sender_username"),
                AtLocal = at, Text = TelegramMessage.Json.Str(d, "text") ?? "",
                Edited = TelegramMessage.Json.Bool(d, "edited"), Read = TelegramMessage.Json.Bool(d, "read")
            };
        }
    }
}
