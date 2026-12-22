using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// contacted.tsv, next to messages.json: the group messages whose student was already contacted, ticked in the Group
    /// Message Reader. One line per message: "group id TAB message id TAB contacted at (ISO local)".
    /// The same kind of file, confirmed.tsv (<see cref="ConfirmedFile"/>), keeps the messages whose information was confirmed,
    /// and success.tsv (<see cref="SuccessFile"/>) the messages whose student took the card.
    /// </summary>
    public sealed class TelegramContactLog
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private readonly Dictionary<string, DateTime> _contacted = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        /// <summary>The file of the Contacted boxes.</summary>
        public const string ContactedFile = "contacted.tsv";
        /// <summary>The file of the Confirmed boxes: the information in the message was checked.</summary>
        public const string ConfirmedFile = "confirmed.tsv";
        /// <summary>The file of the Success boxes: the student's card was ready and the student took it.</summary>
        public const string SuccessFile = "success.tsv";

        private TelegramContactLog(string path)
        {
            FilePath = path;
        }

        public string FilePath { get; private set; }

        /// <summary>The file next to <paramref name="messagesPath"/> (messages.json), read now; a missing file = nobody contacted yet.</summary>
        /// <param name="fileName"><see cref="ContactedFile"/> or <see cref="ConfirmedFile"/>.</param>
        public static TelegramContactLog Load(string messagesPath, string fileName = ContactedFile)
        {
            var log = new TelegramContactLog(PathFor(messagesPath, fileName));
            if (!File.Exists(log.FilePath)) return log;
            foreach (string line in File.ReadAllLines(log.FilePath, Utf8NoBom))
            {
                string[] f = line.Split('\t');
                long group, message;
                DateTime at;
                if (f.Length < 2
                    || !long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out group)
                    || !long.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out message))
                    continue;
                if (f.Length < 3 || !DateTime.TryParse(f[2], CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) at = DateTime.MinValue;
                log._contacted[Key(group, message)] = at;
            }
            return log;
        }

        /// <summary>Nobody contacted, for when the file cannot be read; <see cref="Set"/> still writes it.</summary>
        public static TelegramContactLog Empty(string messagesPath, string fileName = ContactedFile)
        {
            return new TelegramContactLog(PathFor(messagesPath, fileName));
        }

        public static string PathFor(string messagesPath, string fileName = ContactedFile)
        {
            return Path.Combine(Path.GetDirectoryName(messagesPath) ?? "", fileName);
        }

        public int Count
        {
            get { return _contacted.Count; }
        }

        /// <summary>When the student of this message was marked as contacted; null when not (MinValue when not known).</summary>
        public DateTime? ContactedAt(long groupId, long messageId)
        {
            DateTime at;
            return _contacted.TryGetValue(Key(groupId, messageId), out at) ? at : (DateTime?)null;
        }

        /// <summary>
        /// Marks these messages (group id, message id) as contacted now, or as not contacted, and writes the file again. How many
        /// changed. Throws IOException / UnauthorizedAccessException when the file cannot be written; the log in memory is then unchanged.
        /// </summary>
        public int Set(IEnumerable<KeyValuePair<long, long>> messages, bool contacted)
        {
            var next = new Dictionary<string, DateTime>(_contacted, StringComparer.Ordinal);
            DateTime now = DateTime.Now;
            int changed = 0;
            foreach (KeyValuePair<long, long> m in messages)
            {
                string key = Key(m.Key, m.Value);
                if (contacted)
                {
                    if (next.ContainsKey(key)) continue;
                    next[key] = now;
                    changed++;
                }
                else if (next.Remove(key)) changed++;
            }
            if (changed == 0) return 0;

            var sb = new StringBuilder();
            foreach (KeyValuePair<string, DateTime> e in next.OrderBy(e => e.Value))
            {
                string[] ids = e.Key.Split('/');
                sb.Append(ids[0]).Append('\t').Append(ids[1]).Append('\t')
                  .Append(e.Value == DateTime.MinValue ? "" : e.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                  .Append("\r\n");
            }
            WriteAtomic(FilePath, sb.ToString());

            _contacted.Clear();
            foreach (KeyValuePair<string, DateTime> e in next) _contacted[e.Key] = e.Value;
            return changed;
        }

        /// <summary>A .tmp file written through to disk, then put in place of the file: never half written.</summary>
        private static void WriteAtomic(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                byte[] bytes = Utf8NoBom.GetBytes(text);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        private static string Key(long groupId, long messageId)
        {
            return groupId.ToString(CultureInfo.InvariantCulture) + "/" + messageId.ToString(CultureInfo.InvariantCulture);
        }
    }
}
