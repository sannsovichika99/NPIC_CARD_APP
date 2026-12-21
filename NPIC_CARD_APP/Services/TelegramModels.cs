using System;
using System.Collections.Generic;
using System.Globalization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Where the Telegram group reader is (Telegram › Group Message Reader).</summary>
    public enum ReaderStatus { Disconnected, Validating, Connecting, Connected, Reconnecting, Stopping, Error }

    /// <summary>
    /// One text message (or media caption) read from a Telegram group / supergroup, as saved in messages.json.
    /// A message is identified by (<see cref="GroupId"/>, <see cref="MessageId"/>): an edit replaces the saved record.
    /// </summary>
    public sealed class TelegramMessage
    {
        /// <summary>Id of the bot that read the message (from getMe); null for messages saved before it was recorded.</summary>
        public long? BotId { get; set; }
        public long GroupId { get; set; }
        public string GroupTitle { get; set; }
        /// <summary>"group" or "supergroup".</summary>
        public string ChatType { get; set; }
        /// <summary>Forum topic of the message (supergroups with Topics on); null outside topics.</summary>
        public long? MessageThreadId { get; set; }
        /// <summary>
        /// Name of the forum topic, when Telegram sent it with this message: only a message posted in a topic without
        /// replying to another one carries it (as the "topic created" message it answers). Null otherwise. A message imported
        /// from a chat export (Telegram → Import Chat Export…) carries it whenever the export names its topic.
        /// </summary>
        public string TopicName { get; set; }
        public long MessageId { get; set; }
        public long UpdateId { get; set; }
        public long? SenderId { get; set; }
        public string SenderFirstName { get; set; }
        public string SenderLastName { get; set; }
        public string SenderUsername { get; set; }
        public string Text { get; set; }
        public DateTime MessageDateUtc { get; set; }
        public DateTimeOffset ReceivedDateLocal { get; set; }
        public bool IsEdited { get; set; }
        public DateTime? EditedDateUtc { get; set; }
        /// <summary>
        /// The text as read from Telegram, when it was changed in Card Studio (Edit Message… in the Group Message Reader);
        /// null when the text is as Telegram sent it. An edit made in Telegram afterwards replaces both.
        /// </summary>
        public string OriginalText { get; set; }

        /// <summary>The text was changed in Card Studio (see <see cref="OriginalText"/>).</summary>
        public bool IsEditedHere
        {
            get { return OriginalText != null; }
        }

        public TelegramMessage Clone()
        {
            return (TelegramMessage)MemberwiseClone();
        }

        /// <summary>"First Last (@username)", or what part of it is known.</summary>
        public string SenderDisplay
        {
            get
            {
                string name = ((SenderFirstName ?? "") + " " + (SenderLastName ?? "")).Trim();
                if (!string.IsNullOrEmpty(SenderUsername)) name = name.Length == 0 ? "@" + SenderUsername : name + " (@" + SenderUsername + ")";
                return name.Length > 0 ? name : SenderId.HasValue ? SenderId.Value.ToString(CultureInfo.InvariantCulture) : "";
            }
        }

        /// <summary>
        /// The message of a getUpdates update (message or edited_message), or null when it is not one to keep: not from a
        /// group / supergroup, or with neither text nor caption (stickers, joins and leaves, photos without a caption…).
        /// </summary>
        public static TelegramMessage FromUpdate(Dictionary<string, object> update, DateTimeOffset receivedLocal)
        {
            if (update == null) return null;
            bool edited = false;
            var msg = Json.Obj(update, "message");
            if (msg == null)
            {
                msg = Json.Obj(update, "edited_message");
                edited = msg != null;
            }
            if (msg == null) return null;

            var chat = Json.Obj(msg, "chat");
            string chatType = Json.Str(chat, "type");
            if (chatType != "group" && chatType != "supergroup") return null;

            string text = Json.Str(msg, "text");
            if (string.IsNullOrEmpty(text)) text = Json.Str(msg, "caption");
            if (string.IsNullOrEmpty(text)) return null;
            text = TextNormalizer.Normalize(text);   // any language; Khmer in Unicode order (ស+ី+ុ = ស+៊+ី)

            long? groupId = Json.Long(chat, "id"), messageId = Json.Long(msg, "message_id");
            if (!groupId.HasValue || !messageId.HasValue) return null;

            var m = new TelegramMessage
            {
                GroupId = groupId.Value,
                GroupTitle = Json.Str(chat, "title") ?? "",
                ChatType = chatType,
                MessageThreadId = Json.Long(msg, "message_thread_id"),
                MessageId = messageId.Value,
                UpdateId = Json.Long(update, "update_id") ?? 0,
                Text = text,
                MessageDateUtc = Json.UnixUtc(Json.Long(msg, "date")) ?? receivedLocal.UtcDateTime,
                ReceivedDateLocal = receivedLocal,
                IsEdited = edited,
                EditedDateUtc = edited ? Json.UnixUtc(Json.Long(msg, "edit_date")) ?? receivedLocal.UtcDateTime : (DateTime?)null
            };

            // Forum topic name: a message of a topic that replies to nothing "replies" to the topic's creation message.
            if (Json.Bool(msg, "is_topic_message"))
            {
                string topic = Json.Str(Json.Obj(Json.Obj(msg, "reply_to_message"), "forum_topic_created"), "name");
                if (!string.IsNullOrWhiteSpace(topic)) m.TopicName = TextNormalizer.Normalize(topic.Trim());
            }

            // Sender: the user, or — when Telegram sends none (anonymous admin, linked channel) — the chat it was sent as.
            var from = Json.Obj(msg, "from");
            if (from != null)
            {
                m.SenderId = Json.Long(from, "id");
                m.SenderFirstName = TextNormalizer.Normalize(Json.Str(from, "first_name"));
                m.SenderLastName = TextNormalizer.Normalize(Json.Str(from, "last_name"));
                m.SenderUsername = Json.Str(from, "username");
            }
            else
            {
                var senderChat = Json.Obj(msg, "sender_chat");
                if (senderChat != null)
                {
                    m.SenderId = Json.Long(senderChat, "id");
                    m.SenderFirstName = Json.Str(senderChat, "title");
                    m.SenderUsername = Json.Str(senderChat, "username");
                }
            }
            return m;
        }

        /// <summary>Small readers for the Dictionary / object[] trees JavaScriptSerializer.DeserializeObject returns.</summary>
        internal static class Json
        {
            public static Dictionary<string, object> Obj(Dictionary<string, object> o, string key)
            {
                object v;
                return o != null && o.TryGetValue(key, out v) ? v as Dictionary<string, object> : null;
            }

            public static string Str(Dictionary<string, object> o, string key)
            {
                object v;
                return o != null && o.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;
            }

            public static long? Long(Dictionary<string, object> o, string key)
            {
                object v;
                if (o == null || !o.TryGetValue(key, out v) || v == null) return null;
                if (v is int || v is long || v is decimal || v is double) return Convert.ToInt64(v, CultureInfo.InvariantCulture);
                long parsed;
                return long.TryParse(v as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : (long?)null;
            }

            public static bool Bool(Dictionary<string, object> o, string key)
            {
                object v;
                return o != null && o.TryGetValue(key, out v) && v is bool && (bool)v;
            }

            public static DateTime? UnixUtc(long? seconds)
            {
                if (!seconds.HasValue) return null;
                return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds.Value);
            }
        }
    }
}
