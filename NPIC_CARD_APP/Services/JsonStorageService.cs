using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// messages.json of the Telegram group reader: an indented JSON array of <see cref="TelegramMessage"/> in the data
    /// folder of the workspace in use (…\Telegram\messages.json). One record per (group_id, message_id): an edited message
    /// replaces its record. Every change rewrites the file atomically (a .tmp file written through to disk, then
    /// File.Replace), in UTF-8 without BOM so Khmer text stays readable. A file that cannot be read is never overwritten.
    /// Thread-safe.
    /// </summary>
    public sealed class JsonStorageService
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly object _gate = new object();
        private readonly List<TelegramMessage> _items = new List<TelegramMessage>();
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);
        private bool _loaded;

        public JsonStorageService(string filePath)
        {
            FilePath = filePath;
        }

        /// <summary>…\NPIC_CARD_APP[\Workspaces\&lt;prefix&gt;]\Telegram\messages.json of the workspace in use.</summary>
        public static string DefaultPath
        {
            get { return Path.Combine(DataWorkspace.DataFolder, "Telegram", "messages.json"); }
        }

        public string FilePath { get; private set; }

        public int Count
        {
            get { lock (_gate) return _items.Count; }
        }

        /// <summary>
        /// Reads the file again (a missing or empty file = no messages yet). Throws <see cref="InvalidDataException"/>
        /// with a message for the user when it is not a JSON array of messages; the file is then left as it is and nothing
        /// can be saved until it is fixed or moved away.
        /// </summary>
        public void Load()
        {
            lock (_gate)
            {
                _loaded = false;
                _items.Clear();
                _index.Clear();
                if (!File.Exists(FilePath))
                {
                    _loaded = true;
                    return;
                }

                string text;
                try
                {
                    text = File.ReadAllText(FilePath, Utf8NoBom);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new InvalidDataException(Lang.F("Cannot read {0}:", FilePath) + " " + ex.Message, ex);
                }
                if (text.Trim().Length == 0)
                {
                    _loaded = true;
                    return;
                }

                object[] array;
                try
                {
                    array = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text) as object[];
                }
                catch (ArgumentException)
                {
                    array = null;
                }
                if (array == null)
                    throw new InvalidDataException(Lang.F("{0} is damaged (not a JSON list of messages). It was left as it is: " +
                        "fix it, or move it to another folder so a new one is started, then connect again.", FilePath));

                foreach (var o in array.OfType<Dictionary<string, object>>())
                {
                    TelegramMessage m = FromJson(o);
                    if (m == null) continue;
                    string key = Key(m);
                    int at;
                    if (_index.TryGetValue(key, out at)) _items[at] = m;
                    else
                    {
                        _index[key] = _items.Count;
                        _items.Add(m);
                    }
                }
                _loaded = true;
            }
        }

        /// <summary>Every saved message, in the order they were first received (oldest first).</summary>
        public List<TelegramMessage> Snapshot()
        {
            lock (_gate) return new List<TelegramMessage>(_items);
        }

        /// <summary>
        /// Adds the message, or updates the saved one with the same group and message id, and saves the file.
        /// <paramref name="changed"/> = false when nothing new was learnt (the same update read twice, or an older edit
        /// than the one saved). Throws IOException / UnauthorizedAccessException when the file cannot be written; the
        /// list in memory is then unchanged.
        /// </summary>
        public TelegramMessage Upsert(TelegramMessage message, out bool changed)
        {
            if (message == null) throw new ArgumentNullException("message");
            lock (_gate)
            {
                if (!_loaded) Load();
                string key = Key(message);
                int at;
                bool exists = _index.TryGetValue(key, out at);
                TelegramMessage old = exists ? _items[at] : null;
                if (old != null && !IsNewer(message, old))
                {
                    changed = false;
                    return old;
                }

                TelegramMessage saved = message;
                if (old != null && message.IsEdited)
                {
                    // Keep when it was first seen; take the edited text and sender details.
                    message.ReceivedDateLocal = old.ReceivedDateLocal;
                    message.MessageDateUtc = old.MessageDateUtc;
                }
                if (old != null && string.IsNullOrEmpty(message.TopicName)) message.TopicName = old.TopicName;   // an edit may not carry it
                if (old != null && !message.BotId.HasValue) message.BotId = old.BotId;

                if (exists) _items[at] = saved;
                else
                {
                    _index[key] = _items.Count;
                    _items.Add(saved);
                }
                try
                {
                    WriteAtomic(FilePath, ToJson(_items));
                }
                catch
                {
                    if (exists) _items[at] = old;
                    else
                    {
                        _items.RemoveAt(_items.Count - 1);
                        _index.Remove(key);
                    }
                    throw;
                }
                changed = true;
                return saved;
            }
        }

        /// <summary>
        /// Adds the messages not saved yet (by group and message id) and saves the file once: for an imported chat export.
        /// A message saved already is kept as it is (what the bot read has the sender ids an HTML export lacks). The list
        /// stays in date order, the older imported messages put before those read since. Returns how many were added.
        /// Throws IOException / UnauthorizedAccessException when the file cannot be written (the list in memory is then
        /// unchanged), InvalidDataException when the file cannot be read.
        /// </summary>
        public int AddMissing(IEnumerable<TelegramMessage> messages)
        {
            if (messages == null) throw new ArgumentNullException("messages");
            lock (_gate)
            {
                if (!_loaded) Load();
                var added = new List<TelegramMessage>();
                var keys = new HashSet<string>(_index.Keys, StringComparer.Ordinal);
                foreach (TelegramMessage m in messages)
                    if (m != null && keys.Add(Key(m))) added.Add(m);
                if (added.Count == 0) return 0;

                // Stable: messages with the same date keep their order, those read by the bot first.
                List<TelegramMessage> all = _items.Concat(added).OrderBy(m => m.ReceivedDateLocal).ToList();
                WriteAtomic(FilePath, ToJson(all));
                _items.Clear();
                _index.Clear();
                foreach (TelegramMessage m in all)
                {
                    _index[Key(m)] = _items.Count;
                    _items.Add(m);
                }
                return added.Count;
            }
        }

        /// <summary>
        /// Removes the saved messages with the same group and message id as <paramref name="messages"/> and saves the file.
        /// Returns how many were removed. Throws IOException / UnauthorizedAccessException when the file cannot be written
        /// (the list in memory is then unchanged), InvalidDataException when the file cannot be read.
        /// </summary>
        public int Remove(IEnumerable<TelegramMessage> messages)
        {
            if (messages == null) throw new ArgumentNullException("messages");
            lock (_gate)
            {
                if (!_loaded) Load();
                var keys = new HashSet<string>(messages.Where(m => m != null).Select(Key), StringComparer.Ordinal);
                List<TelegramMessage> kept = _items.Where(m => !keys.Contains(Key(m))).ToList();
                int removed = _items.Count - kept.Count;
                if (removed == 0) return 0;

                WriteAtomic(FilePath, ToJson(kept));
                _items.Clear();
                _index.Clear();
                foreach (TelegramMessage m in kept)
                {
                    _index[Key(m)] = _items.Count;
                    _items.Add(m);
                }
                return removed;
            }
        }

        /// <summary>
        /// Edit Message… in the Group Message Reader: changes the text of the saved message (same group and message id) and
        /// saves the file. The text Telegram sent is kept in <see cref="TelegramMessage.OriginalText"/>; a text equal to it
        /// puts the message back as Telegram sent it. Returns the saved message, or null when it is no longer saved.
        /// Throws IOException / UnauthorizedAccessException when the file cannot be written (the list in memory is then
        /// unchanged), InvalidDataException when the file cannot be read.
        /// </summary>
        public TelegramMessage EditText(TelegramMessage message, string text)
        {
            if (message == null) throw new ArgumentNullException("message");
            lock (_gate)
            {
                if (!_loaded) Load();
                int at;
                if (!_index.TryGetValue(Key(message), out at)) return null;
                TelegramMessage old = _items[at];
                string original = old.OriginalText ?? old.Text ?? "";
                TelegramMessage saved = old.Clone();
                saved.Text = text ?? "";
                saved.OriginalText = string.Equals(saved.Text, original, StringComparison.Ordinal) ? null : original;
                if (string.Equals(saved.Text, old.Text, StringComparison.Ordinal) && saved.OriginalText == old.OriginalText) return old;

                _items[at] = saved;
                try
                {
                    WriteAtomic(FilePath, ToJson(_items));
                }
                catch
                {
                    _items[at] = old;
                    throw;
                }
                return saved;
            }
        }

        /// <summary>Whether <paramref name="incoming"/> should replace <paramref name="saved"/> (same group and message).</summary>
        private static bool IsNewer(TelegramMessage incoming, TelegramMessage saved)
        {
            if (!incoming.IsEdited) return false;   // the original again (read twice): the saved one is as new or newer
            if (!saved.IsEdited) return true;
            return (incoming.EditedDateUtc ?? DateTime.MinValue) > (saved.EditedDateUtc ?? DateTime.MinValue)
                || (incoming.EditedDateUtc == saved.EditedDateUtc && incoming.Text != saved.Text);
        }

        private static string Key(TelegramMessage m)
        {
            return m.GroupId.ToString(CultureInfo.InvariantCulture) + "/" + m.MessageId.ToString(CultureInfo.InvariantCulture);
        }

        // ===================== File =====================

        private static void WriteAtomic(string path, string json)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                byte[] bytes = Utf8NoBom.GetBytes(json);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        // ===================== JSON =====================

        private static string ToJson(IList<TelegramMessage> items)
        {
            var sb = new StringBuilder(256 + items.Count * 512);
            sb.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                TelegramMessage m = items[i];
                sb.Append(i == 0 ? "\n" : ",\n").Append("  {\n");
                Prop(sb, "bot_id", m.BotId.HasValue ? Num(m.BotId.Value) : "null", false);
                Prop(sb, "group_id", Num(m.GroupId), false);
                Prop(sb, "group_title", Quote(m.GroupTitle), false);
                Prop(sb, "chat_type", Quote(m.ChatType), false);
                Prop(sb, "message_thread_id", m.MessageThreadId.HasValue ? Num(m.MessageThreadId.Value) : "null", false);
                Prop(sb, "topic_name", Quote(m.TopicName), false);
                Prop(sb, "message_id", Num(m.MessageId), false);
                Prop(sb, "update_id", Num(m.UpdateId), false);
                Prop(sb, "sender_id", m.SenderId.HasValue ? Num(m.SenderId.Value) : "null", false);
                Prop(sb, "sender_first_name", Quote(m.SenderFirstName), false);
                Prop(sb, "sender_last_name", Quote(m.SenderLastName), false);
                Prop(sb, "sender_username", Quote(m.SenderUsername), false);
                Prop(sb, "text", Quote(m.Text), false);
                Prop(sb, "message_date_utc", Quote(Utc(m.MessageDateUtc)), false);
                Prop(sb, "received_date_local",
                    Quote(m.ReceivedDateLocal.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture)), false);
                Prop(sb, "is_edited", m.IsEdited ? "true" : "false", false);
                Prop(sb, "edited_date_utc", m.EditedDateUtc.HasValue ? Quote(Utc(m.EditedDateUtc.Value)) : "null", m.OriginalText == null);
                if (m.OriginalText != null) Prop(sb, "original_text", Quote(m.OriginalText), true);
                sb.Append("  }");
            }
            sb.Append(items.Count > 0 ? "\n]\n" : "]\n");
            return sb.ToString();
        }

        private static void Prop(StringBuilder sb, string name, string value, bool last)
        {
            sb.Append("    \"").Append(name).Append("\": ").Append(value).Append(last ? "\n" : ",\n");
        }

        private static string Num(long n) { return n.ToString(CultureInfo.InvariantCulture); }

        private static string Utc(DateTime t)
        {
            return DateTime.SpecifyKind(t, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }

        /// <summary>JSON string literal; Khmer and other non-ASCII letters are written as they are (UTF-8).</summary>
        private static string Quote(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c == '\u2028' || c == '\u2029') sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        private static TelegramMessage FromJson(Dictionary<string, object> o)
        {
            long? groupId = TelegramMessage.Json.Long(o, "group_id"), messageId = TelegramMessage.Json.Long(o, "message_id");
            if (!groupId.HasValue || !messageId.HasValue) return null;
            return new TelegramMessage
            {
                BotId = TelegramMessage.Json.Long(o, "bot_id"),
                GroupId = groupId.Value,
                GroupTitle = TelegramMessage.Json.Str(o, "group_title") ?? "",
                ChatType = TelegramMessage.Json.Str(o, "chat_type") ?? "",
                MessageThreadId = TelegramMessage.Json.Long(o, "message_thread_id"),
                TopicName = TelegramMessage.Json.Str(o, "topic_name"),
                MessageId = messageId.Value,
                UpdateId = TelegramMessage.Json.Long(o, "update_id") ?? 0,
                SenderId = TelegramMessage.Json.Long(o, "sender_id"),
                SenderFirstName = TelegramMessage.Json.Str(o, "sender_first_name"),
                SenderLastName = TelegramMessage.Json.Str(o, "sender_last_name"),
                SenderUsername = TelegramMessage.Json.Str(o, "sender_username"),
                Text = TelegramMessage.Json.Str(o, "text") ?? "",
                MessageDateUtc = ParseUtc(TelegramMessage.Json.Str(o, "message_date_utc")) ?? DateTime.MinValue,
                ReceivedDateLocal = ParseOffset(TelegramMessage.Json.Str(o, "received_date_local")),
                IsEdited = TelegramMessage.Json.Bool(o, "is_edited"),
                EditedDateUtc = ParseUtc(TelegramMessage.Json.Str(o, "edited_date_utc")),
                OriginalText = TelegramMessage.Json.Str(o, "original_text")
            };
        }

        private static DateTime? ParseUtc(string s)
        {
            DateTime t;
            return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)
                ? t : (DateTime?)null;
        }

        private static DateTimeOffset ParseOffset(string s)
        {
            DateTimeOffset t;
            return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : DateTimeOffset.MinValue;
        }
    }
}
