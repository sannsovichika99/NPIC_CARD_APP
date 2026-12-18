using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// posted-students.tsv, next to messages.json: which student was posted in which forum topic by Create Topic…, so a
    /// student is never posted twice in the same topic. One line per student and topic:
    /// "group id TAB topic id TAB student key TAB posted at (ISO local) TAB text posted TAB group title TAB topic name" (the
    /// last two since Sent History; older lines have none). Lines are only ever added.
    /// </summary>
    public sealed class TelegramPostLog
    {
        /// <summary>One student posted in one topic.</summary>
        public sealed class Entry
        {
            public long GroupId, ThreadId;
            public string StudentKey, Text, GroupTitle, TopicName;
            public DateTime PostedAt;   // MinValue when not known
        }

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private readonly Dictionary<string, DateTime> _posted = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private readonly List<Entry> _entries = new List<Entry>();

        private TelegramPostLog(string path)
        {
            FilePath = path;
        }

        public string FilePath { get; private set; }

        /// <summary>The log next to <paramref name="messagesPath"/> (messages.json), read now; a missing file = nothing posted yet.</summary>
        public static TelegramPostLog Load(string messagesPath)
        {
            var log = new TelegramPostLog(Path.Combine(Path.GetDirectoryName(messagesPath) ?? "", "posted-students.tsv"));
            if (!File.Exists(log.FilePath)) return log;
            foreach (string line in File.ReadAllLines(log.FilePath, Utf8NoBom))
            {
                string[] f = line.Split('\t');
                long group, thread;
                DateTime at;
                if (f.Length < 4 || f[2].Length == 0
                    || !long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out group)
                    || !long.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out thread))
                    continue;
                if (!DateTime.TryParse(f[3], CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) at = DateTime.MinValue;
                log._posted[Key(group, thread, f[2])] = at;
                log._entries.Add(new Entry
                {
                    GroupId = group, ThreadId = thread, StudentKey = f[2], PostedAt = at,
                    Text = f.Length > 4 ? f[4] : "", GroupTitle = f.Length > 5 ? f[5] : "", TopicName = f.Length > 6 ? f[6] : ""
                });
            }
            return log;
        }

        /// <summary>Every student posted, in the order they were posted (oldest first).</summary>
        public List<Entry> Entries
        {
            get { return new List<Entry>(_entries); }
        }

        /// <summary>When the student was posted in this topic; null when never.</summary>
        public DateTime? PostedAt(long groupId, long threadId, string studentKey)
        {
            DateTime at;
            return _posted.TryGetValue(Key(groupId, threadId, studentKey), out at) ? at : (DateTime?)null;
        }

        /// <summary>
        /// Records the students as posted in the topic now: in memory first (so they are not sent again in this session),
        /// then in the file. Throws IOException / UnauthorizedAccessException when the file cannot be written.
        /// </summary>
        public void Add(long groupId, long threadId, string groupTitle, string topicName,
            IEnumerable<KeyValuePair<string, string>> keysAndTexts)
        {
            DateTime now = DateTime.Now;
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, string> s in keysAndTexts)
            {
                var e = new Entry
                {
                    GroupId = groupId, ThreadId = threadId, StudentKey = Clean(s.Key), PostedAt = now, Text = Clean(s.Value),
                    GroupTitle = Clean(groupTitle), TopicName = Clean(topicName)
                };
                _posted[Key(groupId, threadId, e.StudentKey)] = now;
                _entries.Add(e);
                AppendLine(sb, e);
            }
            if (sb.Length == 0) return;
            string dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.AppendAllText(FilePath, sb.ToString(), Utf8NoBom);
        }

        /// <summary>
        /// Deletes these entries (from <see cref="Entries"/>) and writes the file again: the students can then be posted in
        /// those topics again. How many were deleted. Throws IOException / UnauthorizedAccessException when the file
        /// cannot be written; the log in memory is then unchanged.
        /// </summary>
        public int Remove(IEnumerable<Entry> entries)
        {
            var doomed = new HashSet<Entry>(entries);
            List<Entry> kept = _entries.Where(e => !doomed.Contains(e)).ToList();
            int removed = _entries.Count - kept.Count;
            if (removed == 0) return 0;

            var sb = new StringBuilder();
            foreach (Entry e in kept) AppendLine(sb, e);
            WriteAtomic(FilePath, sb.ToString());

            _entries.Clear();
            _entries.AddRange(kept);
            _posted.Clear();
            foreach (Entry e in kept) _posted[Key(e.GroupId, e.ThreadId, e.StudentKey)] = e.PostedAt;
            return removed;
        }

        private static void AppendLine(StringBuilder sb, Entry e)
        {
            sb.Append(e.GroupId.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(e.ThreadId.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(Clean(e.StudentKey)).Append('\t')
              .Append(e.PostedAt == DateTime.MinValue ? "" : e.PostedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\t')
              .Append(Clean(e.Text)).Append('\t')
              .Append(Clean(e.GroupTitle)).Append('\t')
              .Append(Clean(e.TopicName)).Append("\r\n");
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

        private static string Key(long groupId, long threadId, string studentKey)
        {
            return groupId.ToString(CultureInfo.InvariantCulture) + "/" + threadId.ToString(CultureInfo.InvariantCulture) + "/"
                + Clean(studentKey).ToUpperInvariant();
        }

        private static string Clean(string s)
        {
            return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }
    }
}
