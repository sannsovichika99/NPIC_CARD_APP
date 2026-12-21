using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>One group chat of a Telegram Desktop export (Telegram → Import Chat Export…), as messages to save.</summary>
    public sealed class TelegramChatExport
    {
        public TelegramChatExport()
        {
            Messages = new List<TelegramMessage>();
        }

        /// <summary>The group's name in the export.</summary>
        public string Title { get; set; }

        /// <summary>
        /// The group's chat id as the bot sees it (-100… for a supergroup), from a JSON export; null for an HTML export,
        /// which does not have it: the group to save the messages under is then chosen when importing.
        /// </summary>
        public long? GroupId { get; set; }

        /// <summary>"group" or "supergroup".</summary>
        public string ChatType { get; set; }

        /// <summary>
        /// The messages with text or a caption, oldest first, with <see cref="TelegramMessage.GroupId"/> = <see cref="GroupId"/>
        /// (0 for an HTML export until <see cref="AssignGroup"/>). The sender ids are only in a JSON export.
        /// </summary>
        public List<TelegramMessage> Messages { get; private set; }

        /// <summary>Messages left out because they have no text (photos and voice messages without a caption, stickers…).</summary>
        public int WithoutText { get; set; }

        /// <summary>The forum topics the messages are in.</summary>
        public int TopicCount
        {
            get { return Messages.Where(m => m.MessageThreadId.HasValue).Select(m => m.MessageThreadId.Value).Distinct().Count(); }
        }

        /// <summary>Saves the messages under this group (id and title) and as read by this bot (null = every bot).</summary>
        public void AssignGroup(long groupId, string title, long? botId)
        {
            foreach (TelegramMessage m in Messages)
            {
                m.GroupId = groupId;
                m.GroupTitle = title ?? "";
                m.BotId = botId;
            }
        }
    }

    /// <summary>
    /// Reads the chat history Telegram Desktop exports (a group's ⋮ menu → Export chat history), for the messages a bot
    /// cannot read: those sent before it was added. Two formats:
    /// <list type="bullet">
    /// <item>HTML (the default): messages.html, messages2.html… in one folder. It names no chat id and no sender id.</item>
    /// <item>Machine-readable JSON: result.json, of one chat or a whole account (its groups are read).</item>
    /// </list>
    /// A message in a forum topic is known by what it replies to: the topic's "created topic «…»" message, or another message
    /// of the topic. Messages with neither text nor caption are left out, as the reader leaves them out.
    /// </summary>
    public static class TelegramChatExportReader
    {
        /// <summary>
        /// Ids given to a group known only from an HTML export (no real chat id): -2 000 000 000 000 and below, never a real
        /// Telegram chat id (supergroups are -100…, about -1 000 000 000 000 to -1 999 999 999 999).
        /// </summary>
        private const long ImportedOnlyBase = -2000000000000L;

        /// <summary>The Open dialog's filter.</summary>
        public const string FileFilter = "Telegram chat export (messages.html, result.json)|messages*.html;result.json|All files (*.*)|*.*";

        /// <summary>
        /// The group chats of the export at <paramref name="path"/>: its messages.html / result.json, or the folder with
        /// them. An HTML export is read with every messagesN.html next to it. Throws <see cref="InvalidDataException"/> with
        /// a message for the user when it is not a Telegram chat export, or has no group chat.
        /// </summary>
        public static List<TelegramChatExport> Read(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentNullException("path");
            string folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
            string json = Path.Combine(folder ?? "", "result.json");
            bool readJson = Directory.Exists(path)
                ? !HtmlPages(folder).Any() && File.Exists(json)
                : string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase);

            List<TelegramChatExport> chats = readJson ? ReadJson(Directory.Exists(path) ? json : path) : new List<TelegramChatExport> { ReadHtml(folder) };
            chats.RemoveAll(c => c == null);
            if (chats.Count == 0)
                throw new InvalidDataException(Lang.F("{0} has no group chat. Export the history of a group or supergroup " +
                    "in Telegram Desktop (the group's ⋮ menu → Export chat history).", path));
            return chats;
        }

        /// <summary>The id a group known only from an HTML export is saved under: the same for the same name, every import.</summary>
        public static long ImportedOnlyId(string title)
        {
            // FNV-1a of the name (spaces taken out, case ignored): stable across runs, unlike string.GetHashCode.
            ulong hash = 14695981039346656037UL;
            foreach (char c in NameKey(title))
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
            return ImportedOnlyBase - (long)(hash % 1000000000000UL);
        }

        /// <summary>A group id given by <see cref="ImportedOnlyId"/> (not a real chat id).</summary>
        public static bool IsImportedOnlyId(long groupId)
        {
            return groupId <= ImportedOnlyBase;
        }

        /// <summary>A group name to compare: spaces taken out, case ignored ("NPIC - ក្រុម ធ្វើកាត" = "NPIC-ក្រុមធ្វើកាត").</summary>
        public static string NameKey(string title)
        {
            var sb = new StringBuilder();
            foreach (char c in title ?? "")
                if (!char.IsWhiteSpace(c) && c != '\u200B') sb.Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }

        // ===================== HTML =====================

        private static readonly Regex MessageStart = new Regex("<div class=\"message ([^\"]*)\" id=\"message(-?\\d+)\"", RegexOptions.Compiled);
        private static readonly Regex DateTitle = new Regex("class=\"pull_right date details\" title=\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly Regex FromName = new Regex("<div class=\"from_name\">(.*?)</div>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex TextDiv = new Regex("<div class=\"text\">(.*?)</div>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex ServiceBody = new Regex("<div class=\"body details\">(.*?)</div>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex ReplyTo = new Regex("go_to_message(\\d+)", RegexOptions.Compiled);
        private static readonly Regex Header = new Regex("<div class=\"page_header\">.*?<div class=\"text bold\">(.*?)</div>",
            RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex Quoted = new Regex("«(.+?)»", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex Spans = new Regex("<span[^>]*>.*?</span>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex LineBreak = new Regex("<br\\s*/?>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Tags = new Regex("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex PageNumber = new Regex("^messages(\\d*)\\.html$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>messages.html, messages2.html, messages3.html… of the folder, in page order.</summary>
        private static List<string> HtmlPages(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return new List<string>();
            return Directory.GetFiles(folder, "messages*.html")
                .Select(f => new { File = f, Match = PageNumber.Match(Path.GetFileName(f)) })
                .Where(x => x.Match.Success)
                .OrderBy(x => x.Match.Groups[1].Value.Length == 0 ? 1 : int.Parse(x.Match.Groups[1].Value, CultureInfo.InvariantCulture))
                .Select(x => x.File)
                .ToList();
        }

        private static TelegramChatExport ReadHtml(string folder)
        {
            List<string> pages = HtmlPages(folder);
            if (pages.Count == 0)
                throw new InvalidDataException(Lang.F("{0} has no messages.html. Choose the messages.html or result.json of a " +
                    "chat exported by Telegram Desktop.", folder));

            var chat = new TelegramChatExport { ChatType = "supergroup" };
            var parsed = new List<KeyValuePair<TelegramMessage, long?>>();   // message (text or not), the message it replies to
            var topicNames = new Dictionary<long, string>();                // service messages: the topic they create
            string sender = null;
            foreach (string page in pages)
            {
                string html = File.ReadAllText(page, Encoding.UTF8);
                if (chat.Title == null)
                {
                    Match h = Header.Match(html);
                    if (h.Success) chat.Title = PlainText(h.Groups[1].Value);
                }

                MatchCollection starts = MessageStart.Matches(html);
                if (starts.Count == 0 && html.IndexOf("class=\"page_wrap\"", StringComparison.Ordinal) < 0)
                    throw new InvalidDataException(Lang.F("{0} is not a chat exported by Telegram Desktop.", page));
                for (int i = 0; i < starts.Count; i++)
                {
                    int end = i + 1 < starts.Count ? starts[i + 1].Index : html.Length;
                    string block = html.Substring(starts[i].Index, end - starts[i].Index);
                    string classes = starts[i].Groups[1].Value;
                    long id = long.Parse(starts[i].Groups[2].Value, CultureInfo.InvariantCulture);
                    if (id <= 0) continue;   // the date between days

                    if (HasClass(classes, "service"))
                    {
                        // "X created topic «name»": a message replying to it is in that topic. Only a service message
                        // naming something counts, so a reply to "X joined the group" in a group without topics is not one.
                        Match body = ServiceBody.Match(block);
                        Match q = body.Success ? Quoted.Match(PlainText(body.Groups[1].Value)) : Match.Empty;
                        if (q.Success) topicNames[id] = q.Groups[1].Value.Trim();
                        continue;
                    }
                    if (!HasClass(classes, "default")) continue;

                    // The sender: a "joined" message (sent right after another by the same person) has no name. The name in
                    // a forwarded message's own body is whom it was forwarded from, not the sender.
                    int forwarded = block.IndexOf("class=\"forwarded body\"", StringComparison.Ordinal);
                    Match from = FromName.Match(block);
                    if (!HasClass(classes, "joined") && from.Success && (forwarded < 0 || from.Index < forwarded))
                        sender = PlainText(Spans.Replace(from.Groups[1].Value, ""));

                    Match reply = ReplyTo.Match(block);
                    Match text = TextDiv.Match(block);
                    var m = new TelegramMessage
                    {
                        ChatType = chat.ChatType,
                        MessageId = id,
                        SenderFirstName = sender,
                        Text = text.Success ? HtmlText(text.Groups[1].Value) : ""
                    };
                    DateTimeOffset when;
                    Match date = DateTitle.Match(block);
                    if (date.Success && TryParseHtmlDate(date.Groups[1].Value, out when))
                    {
                        m.MessageDateUtc = when.UtcDateTime;
                        m.ReceivedDateLocal = when;
                    }
                    parsed.Add(new KeyValuePair<TelegramMessage, long?>(m,
                        reply.Success ? long.Parse(reply.Groups[1].Value, CultureInfo.InvariantCulture) : (long?)null));
                }
            }
            if (string.IsNullOrEmpty(chat.Title)) chat.Title = Path.GetFileName(folder.TrimEnd('\\', '/'));
            Finish(chat, parsed, topicNames);
            return chat;
        }

        private static bool HasClass(string classes, string name)
        {
            return (" " + classes + " ").IndexOf(" " + name + " ", StringComparison.Ordinal) >= 0;
        }

        /// <summary>"19.10.2026 17:47:05 GMT+07:00" (older exports: without the time zone, which is then this PC's).</summary>
        private static bool TryParseHtmlDate(string title, out DateTimeOffset when)
        {
            string s = WebUtility.HtmlDecode(title).Split('\n')[0].Trim();
            Match m = Regex.Match(s, "^(\\d{2}\\.\\d{2}\\.\\d{4} \\d{2}:\\d{2}:\\d{2})(?: (?:GMT|UTC)([+-]\\d{2}):?(\\d{2}))?");
            DateTime local;
            if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value, "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out local))
            {
                when = DateTimeOffset.MinValue;
                return false;
            }
            if (!m.Groups[2].Success)
            {
                when = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Local));
                return true;
            }
            int hours = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            int minutes = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            when = new DateTimeOffset(local, new TimeSpan(hours, hours < 0 ? -minutes : minutes, 0));
            return true;
        }

        /// <summary>A message's text in the export's HTML: lines at &lt;br&gt;, links and formatting as plain text.</summary>
        private static string HtmlText(string html)
        {
            string s = html.Replace("\r", "").Replace("\n", "");   // the export puts line breaks as <br> only
            s = LineBreak.Replace(s, "\n");
            return TextNormalizer.Normalize(WebUtility.HtmlDecode(Tags.Replace(s, "")).Trim());
        }

        private static string PlainText(string html)
        {
            return WebUtility.HtmlDecode(Tags.Replace(html, "")).Trim();
        }

        // ===================== JSON =====================

        private static List<TelegramChatExport> ReadJson(string file)
        {
            object root;
            try
            {
                root = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 }
                    .DeserializeObject(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (ArgumentException)
            {
                root = null;
            }
            var o = root as Dictionary<string, object>;
            if (o == null) throw new InvalidDataException(Lang.F("{0} is not a chat exported by Telegram Desktop.", file));

            var chats = new List<TelegramChatExport>();
            if (o.ContainsKey("messages")) chats.Add(JsonChat(o));
            else
            {
                // A whole account: its chats, and the groups left since.
                foreach (string list in new[] { "chats", "left_chats" })
                {
                    var items = TelegramMessage.Json.Obj(o, list);
                    object array;
                    if (items != null && items.TryGetValue("list", out array) && array is object[])
                        chats.AddRange(((object[])array).OfType<Dictionary<string, object>>().Select(JsonChat));
                }
                if (chats.Count == 0) throw new InvalidDataException(Lang.F("{0} is not a chat exported by Telegram Desktop.", file));
            }
            return chats;
        }

        /// <summary>One chat of result.json; null when it is not a group (a personal chat, a channel, saved messages…).</summary>
        private static TelegramChatExport JsonChat(Dictionary<string, object> o)
        {
            string type = TelegramMessage.Json.Str(o, "type") ?? "";
            long? bare = TelegramMessage.Json.Long(o, "id");
            bool super = type == "private_supergroup" || type == "public_supergroup";
            if (!super && type != "private_group") return null;

            var chat = new TelegramChatExport
            {
                Title = TelegramMessage.Json.Str(o, "name") ?? "",
                ChatType = super ? "supergroup" : "group",
                // Telegram Desktop writes the bare id; the bot sees -100<id> for a supergroup and -<id> for a basic group.
                GroupId = !bare.HasValue ? (long?)null : bare.Value < 0 ? bare.Value : super ? -1000000000000L - bare.Value : -bare.Value
            };

            var parsed = new List<KeyValuePair<TelegramMessage, long?>>();
            var topicNames = new Dictionary<long, string>();
            object array;
            if (!o.TryGetValue("messages", out array) || !(array is object[])) return chat;
            foreach (var j in ((object[])array).OfType<Dictionary<string, object>>())
            {
                long? id = TelegramMessage.Json.Long(j, "id");
                if (!id.HasValue || id.Value <= 0) continue;
                if (TelegramMessage.Json.Str(j, "type") == "service")
                {
                    if (TelegramMessage.Json.Str(j, "action") == "topic_created")
                        topicNames[id.Value] = (TelegramMessage.Json.Str(j, "title") ?? "").Trim();
                    continue;
                }
                if (TelegramMessage.Json.Str(j, "type") != "message") continue;

                DateTime? utc = TelegramMessage.Json.UnixUtc(TelegramMessage.Json.Long(j, "date_unixtime"));
                DateTime? edited = TelegramMessage.Json.UnixUtc(TelegramMessage.Json.Long(j, "edited_unixtime"));
                var m = new TelegramMessage
                {
                    GroupId = chat.GroupId ?? 0,
                    GroupTitle = chat.Title,
                    ChatType = chat.ChatType,
                    MessageId = id.Value,
                    SenderId = SenderId(TelegramMessage.Json.Str(j, "from_id")),
                    SenderFirstName = TelegramMessage.Json.Str(j, "from"),
                    Text = JsonText(j),
                    IsEdited = edited.HasValue,
                    EditedDateUtc = edited
                };
                if (utc.HasValue)
                {
                    m.MessageDateUtc = utc.Value;
                    m.ReceivedDateLocal = new DateTimeOffset(utc.Value).ToLocalTime();
                }
                parsed.Add(new KeyValuePair<TelegramMessage, long?>(m, TelegramMessage.Json.Long(j, "reply_to_message_id")));
            }
            Finish(chat, parsed, topicNames);
            return chat;
        }

        /// <summary>"user123" → 123; "channel123" → -100123 (a message sent as the group or a channel); "chat123" → -123.</summary>
        private static long? SenderId(string fromId)
        {
            if (string.IsNullOrEmpty(fromId)) return null;
            Match m = Regex.Match(fromId, "^(user|channel|chat)(\\d+)$");
            long n;
            if (!m.Success || !long.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return null;
            return m.Groups[1].Value == "user" ? n : m.Groups[1].Value == "channel" ? -1000000000000L - n : -n;
        }

        /// <summary>The text: "text_entities" put together, else "text" (a string, or a list of strings and {text} parts).</summary>
        private static string JsonText(Dictionary<string, object> j)
        {
            object value;
            if (!j.TryGetValue("text_entities", out value) || !(value is object[]) || ((object[])value).Length == 0)
                j.TryGetValue("text", out value);
            if (value is string) return TextNormalizer.Normalize(((string)value).Trim());
            var sb = new StringBuilder();
            foreach (object part in value as object[] ?? new object[0])
            {
                if (part is string) sb.Append((string)part);
                else sb.Append(TelegramMessage.Json.Str(part as Dictionary<string, object>, "text"));
            }
            return TextNormalizer.Normalize(sb.ToString().Trim());
        }

        // ===================== Topics =====================

        /// <summary>
        /// The forum topic of each message, from what it replies to (in message order: a reply comes after what it replies
        /// to), then the messages with text kept, oldest first.
        /// </summary>
        private static void Finish(TelegramChatExport chat, List<KeyValuePair<TelegramMessage, long?>> parsed,
            Dictionary<long, string> topicNames)
        {
            var threadOf = new Dictionary<long, long?>();
            foreach (KeyValuePair<TelegramMessage, long?> p in parsed.OrderBy(x => x.Key.MessageId))
            {
                TelegramMessage m = p.Key;
                long? thread = null;
                string root;
                long? via;
                if (p.Value.HasValue && topicNames.TryGetValue(p.Value.Value, out root)) thread = p.Value;
                else if (p.Value.HasValue && threadOf.TryGetValue(p.Value.Value, out via)) thread = via;
                threadOf[m.MessageId] = thread;

                m.MessageThreadId = thread;
                string name;
                if (thread.HasValue && topicNames.TryGetValue(thread.Value, out name) && !string.IsNullOrEmpty(name)) m.TopicName = name;
            }

            foreach (KeyValuePair<TelegramMessage, long?> p in parsed)
            {
                if (string.IsNullOrWhiteSpace(p.Key.Text)) chat.WithoutText++;
                else chat.Messages.Add(p.Key);
            }
            chat.Messages.Sort((a, b) =>
            {
                int c = a.MessageDateUtc.CompareTo(b.MessageDateUtc);
                return c != 0 ? c : a.MessageId.CompareTo(b.MessageId);
            });
            foreach (TelegramMessage m in chat.Messages) m.GroupTitle = chat.Title;
        }
    }
}
