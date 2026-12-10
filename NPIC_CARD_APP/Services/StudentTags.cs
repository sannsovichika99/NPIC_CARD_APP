using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace NPIC_CARD_APP.Services
{
    /// <summary>The tags of one student: a row of the tags file.</summary>
    public class StudentTagEntry
    {
        public string StudentId { get; set; }
        public string NameKh { get; set; }
        public string NameEn { get; set; }
        public List<string> Tags { get; set; }
        /// <summary>When a tag was last added or removed.</summary>
        public DateTime? UpdatedAt { get; set; }
        public string UpdatedBy { get; set; }

        public bool Has(string tag)
        {
            return Tags != null && Tags.Contains(tag, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>A student to tag: ID and the names written next to it in the file (for Excel).</summary>
    public class StudentTagTarget
    {
        public string StudentId, NameKh, NameEn;
    }

    /// <summary>
    /// Status labels ("Card given", "Paid", "Reprint"…) added to students after their card is printed. Kept in the data folder
    /// of the workspace in use, so every PC that shares it sees the same tags:
    ///   student-tags.csv     — <c>StudentId, NameKh, NameEn, Tags, UpdatedAt, UpdatedBy</c>; Tags = "Paid; Card given".
    ///                          UTF-8 with BOM (Excel shows the Khmer names); locked while it is changed.
    ///   student-tag-list.txt — the tags offered as buttons, one per line, in their order (<see cref="DefaultTags"/> when missing).
    ///   student-tag-colors.txt — the colour chosen for a tag, "#RRGGBB&lt;Tab&gt;Tag" per line (<see cref="LoadColors"/>).
    /// </summary>
    public static class StudentTags
    {
        public const string FileName = "student-tags.csv", ListFileName = "student-tag-list.txt", ColorFileName = "student-tag-colors.txt";
        public const int MaxTagLength = 40;
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private const string Separator = "; ";
        private const int LockRetries = 15;   // × 200 ms
        private const int SharingViolation = 32, LockViolation = 33;

        private static readonly string[] Columns = { "StudentId", "NameKh", "NameEn", "Tags", "UpdatedAt", "UpdatedBy" };
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        /// <summary>The tags offered before any is added or removed.</summary>
        public static readonly string[] DefaultTags = { "Card given", "Paid", "Reprint", "Lost card" };

        public static string FilePath { get { return Path.Combine(DataWorkspace.DataFolder, FileName); } }
        public static string ListPath { get { return Path.Combine(DataWorkspace.DataFolder, ListFileName); } }
        public static string ColorPath { get { return Path.Combine(DataWorkspace.DataFolder, ColorFileName); } }

        /// <summary>
        /// A typed tag → its stored form: spaces trimmed and collapsed, ';' and ',' (the separators of the file) removed.
        /// Null when nothing is left.
        /// </summary>
        public static string Clean(string tag)
        {
            string t = Regex.Replace((tag ?? "").Replace(';', ' ').Replace(',', ' '), @"\s+", " ").Trim();
            if (t.Length > MaxTagLength) t = t.Substring(0, MaxTagLength).Trim();
            return t.Length == 0 ? null : t;
        }

        // ===================== Tag list =====================

        /// <summary>The tags offered, in order; <see cref="DefaultTags"/> when the list was never saved.</summary>
        public static List<string> LoadTagList()
        {
            if (!File.Exists(ListPath)) return DefaultTags.ToList();
            return Distinct(File.ReadAllLines(ListPath, Encoding.UTF8).Select(Clean));
        }

        public static void SaveTagList(IEnumerable<string> tags)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ListPath));
            File.WriteAllLines(ListPath, Distinct(tags.Select(Clean)), Utf8Bom);
        }

        // ===================== Tag colours =====================

        /// <summary>Colours offered for a tag, with their names (a tag without a colour is drawn in the app's accent).</summary>
        public static readonly KeyValuePair<string, Color>[] Palette =
        {
            new KeyValuePair<string, Color>("Red", Color.FromArgb(0xDC, 0x26, 0x26)),
            new KeyValuePair<string, Color>("Orange", Color.FromArgb(0xEA, 0x58, 0x0C)),
            new KeyValuePair<string, Color>("Yellow", Color.FromArgb(0xCA, 0x8A, 0x04)),
            new KeyValuePair<string, Color>("Green", Color.FromArgb(0x16, 0xA3, 0x4A)),
            new KeyValuePair<string, Color>("Teal", Color.FromArgb(0x0D, 0x94, 0x88)),
            new KeyValuePair<string, Color>("Blue", Color.FromArgb(0x25, 0x63, 0xEB)),
            new KeyValuePair<string, Color>("Purple", Color.FromArgb(0x93, 0x33, 0xEA)),
            new KeyValuePair<string, Color>("Pink", Color.FromArgb(0xDB, 0x27, 0x77)),
            new KeyValuePair<string, Color>("Brown", Color.FromArgb(0x92, 0x40, 0x0E)),
            new KeyValuePair<string, Color>("Grey", Color.FromArgb(0x64, 0x74, 0x8B)),
        };

        /// <summary>
        /// The colour of each tag that has one (tag → colour, case ignored). Empty when none was chosen.
        /// student-tag-colors.txt: one "#RRGGBB&lt;Tab&gt;Tag" per line (a tag never holds a tab: <see cref="Clean"/>).
        /// </summary>
        public static Dictionary<string, Color> LoadColors()
        {
            var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(ColorPath)) return map;
            foreach (string line in File.ReadAllLines(ColorPath, Encoding.UTF8))
            {
                int tab = line.IndexOf('\t');
                if (tab < 0) continue;
                Color color;
                string tag = Clean(line.Substring(tab + 1));
                if (tag != null && TryParseHex(line.Substring(0, tab), out color)) map[tag] = color;
            }
            return map;
        }

        /// <summary>Sets the tag's colour; null = back to the default colour. Returns every tag colour after the change.</summary>
        public static Dictionary<string, Color> SaveColor(string tag, Color? color)
        {
            tag = Clean(tag);
            Dictionary<string, Color> map = LoadColors();
            if (tag == null) return map;
            if (color.HasValue) map[tag] = Color.FromArgb(color.Value.R, color.Value.G, color.Value.B);
            else map.Remove(tag);
            Directory.CreateDirectory(Path.GetDirectoryName(ColorPath));
            File.WriteAllLines(ColorPath, map.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase)
                .Select(p => ToHex(p.Value) + "\t" + p.Key), Utf8Bom);
            return map;
        }

        public static string ToHex(Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        private static bool TryParseHex(string text, out Color color)
        {
            color = Color.Empty;
            string hex = (text ?? "").Trim().TrimStart('#');
            int value;
            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value)) return false;
            color = Color.FromArgb((value >> 16) & 0xFF, (value >> 8) & 0xFF, value & 0xFF);
            return true;
        }

        // ===================== Student tags =====================

        /// <summary>Every tagged student by StudentId. Empty when the file does not exist yet. Reads while Excel has it open.</summary>
        public static Dictionary<string, StudentTagEntry> Load()
        {
            var map = new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(FilePath)) return map;
            string text;
            using (var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                text = reader.ReadToEnd();
            foreach (StudentTagEntry e in Parse(text)) map[e.StudentId] = e;
            return map;
        }

        /// <summary>
        /// Adds <paramref name="add"/> to and removes <paramref name="remove"/> from every student of <paramref name="targets"/>
        /// (remove null = every tag). The file is read again under a lock, so a change made meanwhile on another PC is kept.
        /// Students left without a tag are taken out of the file. Returns the tags of every student after the change.
        /// </summary>
        public static Dictionary<string, StudentTagEntry> Apply(IEnumerable<StudentTagTarget> targets, IEnumerable<string> add,
            IEnumerable<string> remove)
        {
            List<string> adding = Distinct((add ?? new string[0]).Select(Clean));
            List<string> removing = remove == null ? null : Distinct(remove.Select(Clean));
            List<StudentTagTarget> list = targets.Where(t => t != null && !string.IsNullOrWhiteSpace(t.StudentId)).ToList();

            return Update(entries =>
            {
                bool changed = false;
                foreach (StudentTagTarget t in list)
                {
                    string id = t.StudentId.Trim();
                    StudentTagEntry e;
                    if (!entries.TryGetValue(id, out e))
                    {
                        if (adding.Count == 0) continue;
                        e = new StudentTagEntry { StudentId = id, Tags = new List<string>() };
                        entries[id] = e;
                    }
                    var before = new List<string>(e.Tags);
                    if (removing == null) e.Tags.Clear();
                    else e.Tags.RemoveAll(x => removing.Contains(x, StringComparer.OrdinalIgnoreCase));
                    foreach (string tag in adding)
                        if (!e.Has(tag)) e.Tags.Add(tag);
                    if (before.SequenceEqual(e.Tags, StringComparer.Ordinal)) continue;

                    changed = true;
                    if (!string.IsNullOrWhiteSpace(t.NameKh)) e.NameKh = t.NameKh.Trim();
                    if (!string.IsNullOrWhiteSpace(t.NameEn)) e.NameEn = t.NameEn.Trim();
                    e.UpdatedAt = DateTime.Now;
                    e.UpdatedBy = Environment.UserName ?? "";
                }
                return changed;
            });
        }

        /// <summary>Removes <paramref name="tag"/> from every student that has it. Returns how many had it.</summary>
        public static int RemoveEverywhere(string tag)
        {
            int count = 0;
            Update(entries =>
            {
                foreach (StudentTagEntry e in entries.Values)
                    if (e.Tags.RemoveAll(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase)) > 0)
                    {
                        count++;
                        e.UpdatedAt = DateTime.Now;
                        e.UpdatedBy = Environment.UserName ?? "";
                    }
                return count > 0;
            });
            return count;
        }

        /// <summary>Locked read → change → write. <paramref name="change"/> returns true when the file must be rewritten.</summary>
        private static Dictionary<string, StudentTagEntry> Update(Func<Dictionary<string, StudentTagEntry>, bool> change)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            using (FileStream file = OpenLocked(FilePath))
            {
                string text;
                using (var reader = new StreamReader(file, Encoding.UTF8, true, 4096, true))
                    text = reader.ReadToEnd();
                var entries = new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (StudentTagEntry e in Parse(text)) entries[e.StudentId] = e;

                if (!change(entries)) return entries;

                foreach (string id in entries.Where(p => p.Value.Tags.Count == 0).Select(p => p.Key).ToList())
                    entries.Remove(id);

                byte[] bom = Utf8Bom.GetPreamble();
                byte[] data = Utf8Bom.GetBytes(Serialize(entries.Values));
                file.SetLength(0);
                file.Write(bom, 0, bom.Length);
                file.Write(data, 0, data.Length);
                file.Flush(true);
                return entries;
            }
        }

        private static FileStream OpenLocked(string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException ex) when (IsLocked(ex))
                {
                    if (attempt >= LockRetries)
                        throw new InvalidOperationException(
                            "The student tags file is open in another program (Excel?), so it cannot be changed.\n\n" +
                            "Close the file, then try again.\n\n" + path, ex);
                    Thread.Sleep(200);
                }
            }
        }

        private static bool IsLocked(IOException ex)
        {
            int code = Marshal.GetHRForException(ex) & 0xFFFF;
            return code == SharingViolation || code == LockViolation;
        }

        // ===================== CSV =====================

        private static List<StudentTagEntry> Parse(string text)
        {
            var list = new List<StudentTagEntry>();
            Dictionary<string, int> map = null;
            foreach (string line in (text ?? "").Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                List<string> cells = CsvStudentLoader.ParseLine(line);
                if (map == null)
                {
                    map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < cells.Count; i++)
                    {
                        string name = cells[i].Trim().TrimStart('﻿');
                        if (name.Length > 0 && !map.ContainsKey(name)) map[name] = i;
                    }
                    if (!map.ContainsKey("StudentId") || !map.ContainsKey("Tags"))
                        throw new InvalidDataException("This file is not a student tags list (it needs the columns StudentId and Tags):\n" + FilePath);
                    continue;
                }

                string id = Get(cells, map, "StudentId");
                if (id.Length == 0) continue;
                DateTime at;
                bool dated = DateTime.TryParseExact(Get(cells, map, "UpdatedAt"), DateFormat, CultureInfo.InvariantCulture,
                                 DateTimeStyles.None, out at) ||
                             DateTime.TryParse(Get(cells, map, "UpdatedAt"), CultureInfo.CurrentCulture, DateTimeStyles.None, out at);
                list.Add(new StudentTagEntry
                {
                    StudentId = id,
                    NameKh = Get(cells, map, "NameKh"),
                    NameEn = Get(cells, map, "NameEn"),
                    Tags = Distinct(Get(cells, map, "Tags").Split(';').Select(Clean)),
                    UpdatedAt = dated ? at : (DateTime?)null,
                    UpdatedBy = Get(cells, map, "UpdatedBy")
                });
            }
            return list;
        }

        private static string Serialize(IEnumerable<StudentTagEntry> entries)
        {
            var sb = new StringBuilder(string.Join(",", Columns)).Append("\r\n");
            foreach (StudentTagEntry e in entries.OrderBy(x => x.StudentId, StringComparer.OrdinalIgnoreCase))
            {
                string[] cells =
                {
                    e.StudentId, e.NameKh, e.NameEn, string.Join(Separator, e.Tags),
                    e.UpdatedAt.HasValue ? e.UpdatedAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "",
                    e.UpdatedBy
                };
                sb.Append(string.Join(",", cells.Select(Escape))).Append("\r\n");
            }
            return sb.ToString();
        }

        private static string Escape(string value)
        {
            value = (value ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
            if (value.IndexOfAny(new[] { ',', '"' }) < 0 && value.Trim() == value) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string Get(List<string> cells, Dictionary<string, int> map, string column)
        {
            int index;
            return map.TryGetValue(column, out index) && index < cells.Count ? (cells[index] ?? "").Trim() : "";
        }

        /// <summary>Non-null tags, first spelling kept, in order.</summary>
        private static List<string> Distinct(IEnumerable<string> tags)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return tags.Where(t => t != null && seen.Add(t)).ToList();
        }
    }
}
