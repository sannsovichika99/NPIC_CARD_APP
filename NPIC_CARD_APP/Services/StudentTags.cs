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

    /// <summary>One tag of the tag list (a row of student-tag-list.csv).</summary>
    public class TagDefinition
    {
        /// <summary>Number of the tag, never reused: the first free one above the highest when a tag is added.</summary>
        public int TagId { get; set; }
        /// <summary>The tag as students carry it in student-tags.csv (<see cref="StudentTags.Clean"/>).</summary>
        public string TagName { get; set; }
        /// <summary>What the tag means; "" = none.</summary>
        public string TagDescription { get; set; }
        /// <summary>Null = drawn in the app's accent colour.</summary>
        public Color? TagColor { get; set; }
        /// <summary>Position of its button, from 1.</summary>
        public int SortOrder { get; set; }
        /// <summary>
        /// True = offered as a tag button. False = taken out of the list: the row stays so its ID, description and colour are
        /// kept for the students that still carry it, and for when it is added again.
        /// </summary>
        public bool IsActive { get; set; }
        public DateTime? CreatedAt { get; set; }
        public string CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string UpdatedBy { get; set; }

        public TagDefinition()
        {
            TagDescription = "";
            IsActive = true;
        }

        public bool Is(string tag)
        {
            return string.Equals(TagName, tag, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Stamps the change with now and the Windows user.</summary>
        public void Touch()
        {
            UpdatedAt = DateTime.Now;
            UpdatedBy = Environment.UserName ?? "";
            if (!CreatedAt.HasValue) { CreatedAt = UpdatedAt; CreatedBy = UpdatedBy; }
        }
    }

    /// <summary>
    /// Status labels (such as "Paid" or "Card given") added to students after their card is printed. The user adds their own
    /// next to the default tags, which Card Studio sets by itself (<see cref="SystemTags"/>). Kept in the data folder
    /// of the workspace in use, so every PC that shares it sees the same tags:
    ///   student-tags.csv     — <c>StudentId, NameKh, NameEn, Tags, UpdatedAt, UpdatedBy</c>; Tags = "Paid; Card given".
    ///                          UTF-8 with BOM (Excel shows the Khmer names); locked while it is changed.
    ///   student-tag-list.csv — the tag list (<see cref="TagDefinition"/>): <c>tag_id, tag_name, tag_description, tag_color,
    ///                          sort_order, is_active, created_at, created_by, updated_at, updated_by</c>; tag_color = "#RRGGBB"
    ///                          or empty, is_active = 1 / 0. Same encoding and lock. When missing it is made from the files of
    ///                          earlier versions (student-tag-list.txt and student-tag-colors.txt), else it has the default tags only.
    /// </summary>
    public static class StudentTags
    {
        public const string FileName = "student-tags.csv", DefinitionFileName = "student-tag-list.csv";
        /// <summary>Tag list and colours of earlier versions: read once, to make <see cref="DefinitionFileName"/>.</summary>
        public const string LegacyListFileName = "student-tag-list.txt", LegacyColorFileName = "student-tag-colors.txt";
        public const int MaxTagLength = 40, MaxDescriptionLength = 200;
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private const string Separator = "; ";
        private const int LockRetries = 15;   // × 200 ms
        private const int SharingViolation = 32, LockViolation = 33;

        private static readonly string[] Columns = { "StudentId", "NameKh", "NameEn", "Tags", "UpdatedAt", "UpdatedBy" };
        private static readonly string[] DefinitionColumns =
        {
            "tag_id", "tag_name", "tag_description", "tag_color", "sort_order", "is_active",
            "created_at", "created_by", "updated_at", "updated_by"
        };
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        public static string FilePath { get { return Path.Combine(DataWorkspace.DataFolder, FileName); } }
        public static string DefinitionPath { get { return Path.Combine(DataWorkspace.DataFolder, DefinitionFileName); } }
        private static string LegacyListPath { get { return Path.Combine(DataWorkspace.DataFolder, LegacyListFileName); } }
        private static string LegacyColorPath { get { return Path.Combine(DataWorkspace.DataFolder, LegacyColorFileName); } }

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

        /// <summary>A typed description → its stored form: one line, spaces collapsed, at most <see cref="MaxDescriptionLength"/>.</summary>
        public static string CleanDescription(string text)
        {
            string t = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            return t.Length > MaxDescriptionLength ? t.Substring(0, MaxDescriptionLength).Trim() : t;
        }

        // ===================== Tag list (student-tag-list.csv) =====================

        /// <summary>
        /// Every tag of the list, active or not, by <see cref="TagDefinition.SortOrder"/>, the default tags included (not saved
        /// here when the file does not have them). When the file is missing: made from the files of earlier versions.
        /// Reads while Excel has it open.
        /// </summary>
        public static List<TagDefinition> LoadDefinitions()
        {
            List<TagDefinition> list = ReadDefinitions();
            AddDefaults(list);
            return list;
        }

        /// <summary>Saves the default tags in the tag list when one is missing there, so every PC gives them the same ID.</summary>
        internal static void SaveDefaults()
        {
            if (AddDefaults(ReadDefinitions())) UpdateDefinitions(list => false);
        }

        /// <summary>
        /// Adds each default tag the list does not have, at the end. One the user took out of the list is still in it, not
        /// active, so it does not come back.
        /// </summary>
        private static bool AddDefaults(List<TagDefinition> list)
        {
            bool added = false;
            foreach (TagDefinition d in SystemTags.Definitions().Where(x => !list.Any(y => y.Is(x.TagName))))
            {
                d.TagId = NextId(list);
                d.SortOrder = list.Select(x => x.SortOrder).DefaultIfEmpty(0).Max() + 1;
                d.Touch();
                list.Add(d);
                added = true;
            }
            return added;
        }

        private static List<TagDefinition> ReadDefinitions()
        {
            if (!File.Exists(DefinitionPath)) return Normalize(LegacyDefinitions());
            string text;
            using (var stream = new FileStream(DefinitionPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                text = reader.ReadToEnd();
            return Normalize(ParseDefinitions(text));
        }

        /// <summary>
        /// Locked read → change → write of the tag list, so a change made meanwhile on another PC is kept. <paramref name="change"/>
        /// returns true when the file must be rewritten. Returns the tag list after the change.
        /// </summary>
        public static List<TagDefinition> UpdateDefinitions(Func<List<TagDefinition>, bool> change)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DefinitionPath));
            using (FileStream file = OpenLocked(DefinitionPath))
            {
                string text;
                using (var reader = new StreamReader(file, Encoding.UTF8, true, 4096, true))
                    text = reader.ReadToEnd();
                bool created = string.IsNullOrWhiteSpace(text);
                List<TagDefinition> list = Normalize(created ? LegacyDefinitions() : ParseDefinitions(text));
                bool added = AddDefaults(list);

                if (!change(list) && !created && !added) return list;

                // The order of the list is the new order (a tag moved or added): number it before Normalize sorts by it.
                for (int i = 0; i < list.Count; i++) list[i].SortOrder = i + 1;
                list = Normalize(list);
                for (int i = 0; i < list.Count; i++) list[i].SortOrder = i + 1;
                byte[] bom = Utf8Bom.GetPreamble();
                byte[] data = Utf8Bom.GetBytes(SerializeDefinitions(list));
                file.SetLength(0);
                file.Write(bom, 0, bom.Length);
                file.Write(data, 0, data.Length);
                file.Flush(true);
                return list;
            }
        }

        /// <summary>The tags offered as buttons (the active ones), in order.</summary>
        public static List<string> LoadTagList()
        {
            return ActiveNames(LoadDefinitions());
        }

        public static List<string> ActiveNames(IEnumerable<TagDefinition> definitions)
        {
            return definitions.Where(d => d.IsActive).Select(d => d.TagName).ToList();
        }

        /// <summary>
        /// Makes <paramref name="tags"/> the tags offered, in this order: a tag already known keeps its ID, description and colour;
        /// a new one is added; the others stay in the file, no longer active.
        /// </summary>
        public static List<TagDefinition> SaveTagList(IEnumerable<string> tags)
        {
            List<string> wanted = Distinct(tags.Select(Clean));
            return UpdateDefinitions(list =>
            {
                bool changed = false;
                var ordered = new List<TagDefinition>();
                foreach (string tag in wanted)
                {
                    TagDefinition d = list.FirstOrDefault(x => x.Is(tag));
                    if (d == null)
                    {
                        d = new TagDefinition { TagId = NextId(list.Concat(ordered)), TagName = tag };
                        d.Touch();
                        changed = true;
                    }
                    else if (!d.IsActive)
                    {
                        d.IsActive = true;
                        d.Touch();
                        changed = true;
                    }
                    ordered.Add(d);
                }
                foreach (TagDefinition d in list.Where(x => !ordered.Contains(x)))
                {
                    if (d.IsActive) { d.IsActive = false; d.Touch(); changed = true; }
                    ordered.Add(d);
                }
                changed |= !ordered.SequenceEqual(list);
                list.Clear();
                list.AddRange(ordered);
                return changed;
            });
        }

        /// <summary>Sets the tag's description ("" = none). A tag only found on students joins the file, not active.</summary>
        public static List<TagDefinition> SaveDescription(string tag, string description)
        {
            string text = CleanDescription(description);
            return Edit(tag, d =>
            {
                if (d.TagDescription == text) return false;
                d.TagDescription = text;
                return true;
            });
        }

        /// <summary>Offers the tag as a button (true), or takes it out of the list (false); it keeps its place, ID and colour.</summary>
        public static List<TagDefinition> SetActive(string tag, bool active)
        {
            return Edit(tag, d =>
            {
                if (d.IsActive == active) return false;
                d.IsActive = active;
                return true;
            });
        }

        /// <summary>
        /// Changes the tag's definition; adds the tag (not active) when it is not in the list yet. <paramref name="change"/>
        /// returns true when it changed something.
        /// </summary>
        private static List<TagDefinition> Edit(string tag, Func<TagDefinition, bool> change)
        {
            tag = Clean(tag);
            if (tag == null) return LoadDefinitions();
            return UpdateDefinitions(list =>
            {
                TagDefinition d = list.FirstOrDefault(x => x.Is(tag));
                bool added = d == null;
                if (added)
                {
                    d = new TagDefinition { TagId = NextId(list), TagName = tag, IsActive = false };
                    list.Add(d);
                }
                if (!change(d) && !added) return false;
                d.Touch();
                return true;
            });
        }

        /// <summary>Moves the tag one place up (-1) or down (+1) among the active tags.</summary>
        public static List<TagDefinition> Move(string tag, int step)
        {
            return UpdateDefinitions(list =>
            {
                List<TagDefinition> active = list.Where(d => d.IsActive).ToList();
                int i = active.FindIndex(d => d.Is(tag)), j = i + Math.Sign(step);
                if (i < 0 || j < 0 || j >= active.Count) return false;
                int a = list.IndexOf(active[i]), b = list.IndexOf(active[j]);
                TagDefinition t = list[a];
                list[a] = list[b];
                list[b] = t;
                return true;
            });
        }

        private static int NextId(IEnumerable<TagDefinition> list)
        {
            return list.Select(d => d.TagId).DefaultIfEmpty(0).Max() + 1;
        }

        /// <summary>
        /// Valid and unique: rows without a name are dropped, a name seen twice keeps its first row (in file order), a missing or
        /// repeated ID gets a new one. Ordered by sort_order (rows without one at the end, in file order).
        /// </summary>
        private static List<TagDefinition> Normalize(IEnumerable<TagDefinition> rows)
        {
            var list = new List<TagDefinition>();
            foreach (TagDefinition d in rows)
            {
                d.TagName = Clean(d.TagName);
                if (d.TagName == null || list.Any(x => x.Is(d.TagName))) continue;
                d.TagDescription = CleanDescription(d.TagDescription);
                list.Add(d);
            }
            var ids = new HashSet<int>();
            foreach (TagDefinition d in list)
                if (d.TagId <= 0 || !ids.Add(d.TagId)) d.TagId = 0;
            foreach (TagDefinition d in list.Where(x => x.TagId == 0))
            {
                d.TagId = NextId(list);
                ids.Add(d.TagId);
            }
            return list.Select((d, i) => new { d, i })
                .OrderBy(x => x.d.SortOrder > 0 ? x.d.SortOrder : int.MaxValue).ThenBy(x => x.i).Select(x => x.d).ToList();
        }

        /// <summary>
        /// The tag list before student-tag-list.csv: student-tag-list.txt (one tag per line) and student-tag-colors.txt
        /// ("#RRGGBB&lt;Tab&gt;Tag"). Empty when there was none: the tag list starts with the default tags only.
        /// </summary>
        private static List<TagDefinition> LegacyDefinitions()
        {
            var list = new List<TagDefinition>();
            DateTime now = DateTime.Now;
            string user = Environment.UserName ?? "";
            Func<string, bool, TagDefinition> make = (name, active) =>
            {
                var d = new TagDefinition
                {
                    TagId = list.Count + 1, TagName = name,
                    SortOrder = list.Count + 1, IsActive = active, CreatedAt = now, CreatedBy = user, UpdatedAt = now, UpdatedBy = user
                };
                list.Add(d);
                return d;
            };

            if (File.Exists(LegacyListPath))
                foreach (string name in Distinct(File.ReadAllLines(LegacyListPath, Encoding.UTF8).Select(Clean))) make(name, true);

            if (File.Exists(LegacyColorPath))
            {
                foreach (string line in File.ReadAllLines(LegacyColorPath, Encoding.UTF8))
                {
                    int tab = line.IndexOf('\t');
                    if (tab < 0) continue;
                    Color color;
                    string tag = Clean(line.Substring(tab + 1));
                    if (tag == null || !TryParseHex(line.Substring(0, tab), out color)) continue;
                    TagDefinition d = list.FirstOrDefault(x => x.Is(tag)) ?? make(tag, false);
                    d.TagColor = color;
                }
            }
            return list;
        }

        private static List<TagDefinition> ParseDefinitions(string text)
        {
            var list = new List<TagDefinition>();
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
                    if (!map.ContainsKey("tag_name"))
                        throw new InvalidDataException("This file is not a tag list (it needs the column tag_name):\n" + DefinitionPath);
                    continue;
                }

                int id, order;
                Color color;
                list.Add(new TagDefinition
                {
                    TagId = int.TryParse(Get(cells, map, "tag_id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out id) ? id : 0,
                    TagName = Get(cells, map, "tag_name"),
                    TagDescription = Get(cells, map, "tag_description"),
                    TagColor = TryParseHex(Get(cells, map, "tag_color"), out color) ? color : (Color?)null,
                    SortOrder = int.TryParse(Get(cells, map, "sort_order"), NumberStyles.Integer, CultureInfo.InvariantCulture, out order) ? order : 0,
                    IsActive = ParseBool(Get(cells, map, "is_active")),
                    CreatedAt = ParseDate(Get(cells, map, "created_at")),
                    CreatedBy = Get(cells, map, "created_by"),
                    UpdatedAt = ParseDate(Get(cells, map, "updated_at")),
                    UpdatedBy = Get(cells, map, "updated_by")
                });
            }
            return list;
        }

        private static string SerializeDefinitions(IEnumerable<TagDefinition> list)
        {
            var sb = new StringBuilder(string.Join(",", DefinitionColumns)).Append("\r\n");
            foreach (TagDefinition d in list)
            {
                string[] cells =
                {
                    d.TagId.ToString(CultureInfo.InvariantCulture), d.TagName, d.TagDescription,
                    d.TagColor.HasValue ? ToHex(d.TagColor.Value) : "", d.SortOrder.ToString(CultureInfo.InvariantCulture),
                    d.IsActive ? "1" : "0", FormatDate(d.CreatedAt), d.CreatedBy, FormatDate(d.UpdatedAt), d.UpdatedBy
                };
                sb.Append(string.Join(",", cells.Select(Escape))).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Empty = true (a row typed in Excel without is_active is a tag to offer).</summary>
        private static bool ParseBool(string text)
        {
            string t = (text ?? "").Trim().ToLowerInvariant();
            return !(t == "0" || t == "false" || t == "no" || t == "n");
        }

        private static DateTime? ParseDate(string text)
        {
            DateTime at;
            if (DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at) ||
                DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out at))
                return at;
            return null;
        }

        private static string FormatDate(DateTime? at)
        {
            return at.HasValue ? at.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "";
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

        /// <summary>The colour of each tag that has one (tag → colour, case ignored), from the tag list. Empty when none was chosen.</summary>
        public static Dictionary<string, Color> LoadColors()
        {
            return ColorsOf(LoadDefinitions());
        }

        public static Dictionary<string, Color> ColorsOf(IEnumerable<TagDefinition> definitions)
        {
            var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
            foreach (TagDefinition d in definitions)
                if (d.TagColor.HasValue) map[d.TagName] = d.TagColor.Value;
            return map;
        }

        /// <summary>The description of each tag that has one (tag → description, case ignored).</summary>
        public static Dictionary<string, string> DescriptionsOf(IEnumerable<TagDefinition> definitions)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (TagDefinition d in definitions)
                if (!string.IsNullOrEmpty(d.TagDescription)) map[d.TagName] = d.TagDescription;
            return map;
        }

        /// <summary>
        /// Sets the tag's colour; null = back to the default colour. A tag only found on students joins the tag list, not active.
        /// Returns every tag colour after the change.
        /// </summary>
        public static Dictionary<string, Color> SaveColor(string tag, Color? color)
        {
            Color? value = color.HasValue ? Color.FromArgb(color.Value.R, color.Value.G, color.Value.B) : (Color?)null;
            return ColorsOf(Edit(tag, d =>
            {
                if (d.TagColor.HasValue == value.HasValue && (!value.HasValue || d.TagColor.Value.ToArgb() == value.Value.ToArgb()))
                    return false;
                d.TagColor = value;
                return true;
            }));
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

        /// <summary>
        /// Replaces the tag <paramref name="from"/> with <paramref name="to"/> on the students of <paramref name="studentIds"/>
        /// (null = every student) that have it: the new tag takes the old one's place, or the old one just goes when the
        /// student has both. Students without <paramref name="from"/> are left as they are. The file is read again under a
        /// lock, so a student tagged meanwhile on another PC is included. <paramref name="replaced"/> = how many students changed.
        /// </summary>
        public static Dictionary<string, StudentTagEntry> Replace(string from, string to, IEnumerable<string> studentIds,
            out int replaced)
        {
            string oldTag = Clean(from), newTag = Clean(to);
            if (oldTag == null || newTag == null) throw new ArgumentException("A tag is empty.");
            HashSet<string> ids = studentIds == null ? null
                : new HashSet<string>(studentIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()),
                    StringComparer.OrdinalIgnoreCase);

            if (string.Equals(oldTag, newTag, StringComparison.Ordinal)) { replaced = 0; return Load(); }
            // Same tag spelled otherwise ("paid" → "Paid"): only its spelling changes.
            bool respell = string.Equals(oldTag, newTag, StringComparison.OrdinalIgnoreCase);

            int count = 0;
            Dictionary<string, StudentTagEntry> result = Update(entries =>
            {
                foreach (StudentTagEntry e in entries.Values)
                {
                    if (ids != null && !ids.Contains(e.StudentId)) continue;
                    int at = e.Tags.FindIndex(x => string.Equals(x, oldTag, StringComparison.OrdinalIgnoreCase));
                    if (at < 0) continue;
                    if (!respell && e.Has(newTag)) e.Tags.RemoveAt(at);   // has both: keeps the new one where it is
                    else e.Tags[at] = newTag;                             // the new tag takes the old one's place
                    count++;
                    e.UpdatedAt = DateTime.Now;
                    e.UpdatedBy = Environment.UserName ?? "";
                }
                return count > 0;
            });
            replaced = count;
            return result;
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

        /// <summary>
        /// Removes <paramref name="tag"/> from the students chosen by the filter <paramref name="getFilter"/> makes
        /// (StudentId → remove it?). The filter is made while the file is locked. Returns how many had it removed.
        /// </summary>
        internal static int RemoveWhere(string tag, Func<Func<string, bool>> getFilter)
        {
            int count = 0;
            Update(entries =>
            {
                Func<string, bool> filter = getFilter();
                foreach (StudentTagEntry e in entries.Values.Where(x => filter(x.StudentId)))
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

        // ===================== Team =====================

        /// <summary>A tag put on or taken off a student on another PC of the team (<see cref="TeamLink"/>).</summary>
        internal sealed class TeamTag
        {
            public string StudentId, NameKh, NameEn, Tag, ChangedBy;
            public bool Present;
            public DateTime? ChangedAt;
        }

        /// <summary>Writes tag changes made on other PCs of the team; the student's other tags stay as they are here.</summary>
        internal static void MergeTeam(IList<TeamTag> changes)
        {
            if (changes.Count == 0) return;
            Update(entries =>
            {
                bool changed = false;
                foreach (TeamTag c in changes)
                {
                    StudentTagEntry e;
                    if (!entries.TryGetValue(c.StudentId, out e))
                    {
                        if (!c.Present) continue;
                        entries[c.StudentId] = e = new StudentTagEntry { StudentId = c.StudentId, Tags = new List<string>() };
                    }
                    int at = e.Tags.FindIndex(x => string.Equals(x, c.Tag, StringComparison.OrdinalIgnoreCase));
                    if (c.Present ? at >= 0 && e.Tags[at] == c.Tag : at < 0) continue;
                    if (!c.Present) e.Tags.RemoveAt(at);
                    else if (at >= 0) e.Tags[at] = c.Tag;   // the same tag, spelled otherwise
                    else e.Tags.Add(c.Tag);
                    if (string.IsNullOrEmpty(e.NameKh)) e.NameKh = c.NameKh;
                    if (string.IsNullOrEmpty(e.NameEn)) e.NameEn = c.NameEn;
                    if (c.ChangedAt.HasValue && (!e.UpdatedAt.HasValue || e.UpdatedAt.Value < c.ChangedAt.Value))
                    {
                        e.UpdatedAt = c.ChangedAt;
                        e.UpdatedBy = c.ChangedBy ?? "";
                    }
                    changed = true;
                }
                return changed;
            });
        }

        /// <summary>
        /// Writes changes of the tag list made on other PCs of the team: description, colour and Active of each tag. IDs and the
        /// order of the buttons are this PC's own; a tag not in the list yet goes at the end.
        /// </summary>
        internal static void MergeTeamDefinitions(IList<TagDefinition> changes)
        {
            if (changes.Count == 0) return;
            UpdateDefinitions(list =>
            {
                foreach (TagDefinition c in changes)
                {
                    TagDefinition d = list.FirstOrDefault(x => x.Is(c.TagName));
                    if (d == null)
                    {
                        d = new TagDefinition { TagId = NextId(list), CreatedAt = c.UpdatedAt, CreatedBy = c.UpdatedBy };
                        list.Add(d);
                    }
                    d.TagName = c.TagName;
                    d.TagDescription = c.TagDescription;
                    d.TagColor = c.TagColor;
                    d.IsActive = c.IsActive;
                    if (!c.UpdatedAt.HasValue) continue;
                    d.UpdatedAt = c.UpdatedAt;
                    d.UpdatedBy = c.UpdatedBy;
                }
                return true;
            });
        }

        internal static Color? ParseColor(string hex)
        {
            Color color;
            return TryParseHex(hex, out color) ? color : (Color?)null;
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
                            (path == DefinitionPath
                                ? "The tag list file is open in another program (Excel?), so it cannot be changed.\n\n"
                                : "The student tags file is open in another program (Excel?), so it cannot be changed.\n\n") +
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
