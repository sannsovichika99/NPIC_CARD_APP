using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NPIC_CARD_APP.Services
{
    /// <summary>One saved SQL filter script: its name (the file name) and its SQL.</summary>
    public sealed class SqlScript
    {
        public string Name { get; internal set; }
        public string Path { get; internal set; }
        public string Sql { get; internal set; }
        public DateTime Modified { get; internal set; }

        /// <summary>Pinned as a favourite (<see cref="SqlScriptStore.FavoritesFile"/>): listed before the others everywhere.</summary>
        public bool Pinned { get; internal set; }

        /// <summary>The first -- comment line of the script (what it is for), "" when it has none.</summary>
        public string Description
        {
            get
            {
                foreach (string line in (Sql ?? "").Split('\n'))
                {
                    string t = line.Trim();
                    if (t.Length == 0) continue;
                    return t.StartsWith("--", StringComparison.Ordinal) ? t.Substring(2).Trim() : "";
                }
                return "";
            }
        }

        /// <summary>The SQL on one line without its comments, for lists and menus.</summary>
        public string OneLine(int max)
        {
            string text = Normalize(Sql);
            return text.Length > max ? text.Substring(0, max - 1) + "…" : text;
        }

        /// <summary>SQL without comments, on one line with single spaces: two texts that run the same compare equal.</summary>
        public static string Normalize(string sql)
        {
            string text = Regex.Replace(sql ?? "", @"--[^\n]*|/\*.*?(\*/|$)", " ", RegexOptions.Singleline);
            return Regex.Replace(text, @"\s+", " ").Trim();
        }
    }

    /// <summary>
    /// The user's own SQL filter scripts: one UTF-8 <c>.sql</c> file each in %AppData%\NPIC_CARD_APP\SqlScripts (so Backup
    /// &amp; Restore keeps them, and a script can also be written in Notepad, copied in or shared as a file). The SQL
    /// editor saves, renames and deletes them; Data › SQL Scripts and the PDF Designer's Filter menu run them.
    /// </summary>
    public static class SqlScriptStore
    {
        public const string Extension = ".sql";
        private const long MaxBytes = 256 * 1024;   // a filter is a few lines: a bigger file is not one of ours

        /// <summary>%AppData%\NPIC_CARD_APP\SqlScripts</summary>
        public static string Folder
        {
            get { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(AppSettings.FilePath), "SqlScripts"); }
        }

        /// <summary>
        /// order.txt in the scripts folder: the order the user dragged the script cards into, one script name per line
        /// (lines starting with # are notes). Scripts it does not name (new ones) follow, by name.
        /// </summary>
        public static string OrderFile
        {
            get { return System.IO.Path.Combine(Folder, "order.txt"); }
        }

        /// <summary>favorites.txt in the scripts folder: the pinned scripts, one name per line (lines starting with # are notes).</summary>
        public static string FavoritesFile
        {
            get { return System.IO.Path.Combine(Folder, "favorites.txt"); }
        }

        /// <summary>
        /// Every script of the folder: the pinned ones first, each part in the user's order (<see cref="OrderFile"/>), then
        /// by name. Files that cannot be read are left out.
        /// </summary>
        public static List<SqlScript> List()
        {
            List<SqlScript> byName = ListByName();
            var pinned = new HashSet<string>(ReadNames(FavoritesFile), StringComparer.OrdinalIgnoreCase);
            foreach (SqlScript s in byName) s.Pinned = pinned.Contains(s.Name);
            List<string> order = ReadNames(OrderFile);
            var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < order.Count; i++)
                if (!rank.ContainsKey(order[i])) rank[order[i]] = i;
            // OrderBy is stable: the scripts order.txt does not name keep their order by name, after the others
            return byName.OrderBy(s => s.Pinned ? 0 : 1)
                         .ThenBy(s => { int r; return rank.TryGetValue(s.Name, out r) ? r : int.MaxValue; }).ToList();
        }

        /// <summary>Pins the script (a favourite, listed first) or unpins it. Throws IOException when Windows refuses.</summary>
        public static void SetPinned(string name, bool pinned)
        {
            string clean = CleanName(name);
            if (clean == null) return;
            List<string> names = ReadNames(FavoritesFile);
            names.RemoveAll(n => string.Equals(n, clean, StringComparison.OrdinalIgnoreCase));
            if (pinned) names.Add(clean);
            WriteNames(FavoritesFile, names,
                "# Pinned SQL scripts (★ on the script cards): listed first everywhere. One script name per line.");
        }

        /// <summary>Saves the order of the script cards (the names, first to last). Throws IOException when Windows refuses.</summary>
        public static void SaveOrder(IEnumerable<string> names)
        {
            WriteNames(OrderFile, names,
                "# Order of the SQL script cards (Data › SQL Scripts › Show as cards): one script name per line.",
                "# Written when the cards are dragged; scripts not named here come last, by name.");
        }

        /// <summary>The names of a list file (order.txt, favorites.txt); none when it is missing or unreadable.</summary>
        private static List<string> ReadNames(string file)
        {
            try
            {
                if (!File.Exists(file)) return new List<string>();
                return File.ReadAllLines(file, Encoding.UTF8).Select(l => l.Trim())
                           .Where(l => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new List<string>();
            }
        }

        private static void WriteNames(string file, IEnumerable<string> names, params string[] notes)
        {
            Directory.CreateDirectory(Folder);
            var lines = new List<string>(notes);
            lines.AddRange(names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase));
            File.WriteAllLines(file, lines, new UTF8Encoding(false));
        }

        /// <summary>
        /// A renamed script keeps its place and its pin; a deleted one (<paramref name="newName"/> null) leaves order.txt
        /// and favorites.txt.
        /// </summary>
        private static void UpdateLists(string oldName, string newName)
        {
            foreach (string file in new[] { OrderFile, FavoritesFile })
            {
                List<string> names = ReadNames(file);
                int at = names.FindIndex(n => string.Equals(n, oldName, StringComparison.OrdinalIgnoreCase));
                if (at < 0) continue;
                if (newName == null) names.RemoveAt(at);
                else names[at] = newName;
                try
                {
                    if (file == OrderFile) SaveOrder(names);
                    else WriteNames(file, names, "# Pinned SQL scripts (★ on the script cards): listed first everywhere. One script name per line.");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }   // only the order / pin is lost
            }
        }

        private static List<SqlScript> ListByName()
        {
            var list = new List<SqlScript>();
            string[] files;
            try
            {
                if (!Directory.Exists(Folder)) return list;
                files = Directory.GetFiles(Folder, "*" + Extension);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return list;
            }
            foreach (string file in files)
            {
                SqlScript script = Read(file);
                if (script != null) list.Add(script);
            }
            return list.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>The script called <paramref name="name"/>, or null.</summary>
        public static SqlScript Find(string name)
        {
            string clean = CleanName(name);
            if (clean == null) return null;
            // Through the folder listing, so the name comes back as the file is really called (Windows ignores case)
            return List().FirstOrDefault(s => string.Equals(s.Name, clean, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The name as a file name can hold it: spaces trimmed, characters Windows refuses (\ / : * ? " &lt; &gt; |) left out,
        /// at most 80 characters. Null when nothing is left.
        /// </summary>
        public static string CleanName(string name)
        {
            var invalid = new HashSet<char>(System.IO.Path.GetInvalidFileNameChars());
            string clean = new string((name ?? "").Where(c => !invalid.Contains(c)).ToArray()).Trim().TrimEnd('.');
            if (clean.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) clean = clean.Substring(0, clean.Length - Extension.Length).Trim();
            if (clean.Length > 80) clean = clean.Substring(0, 80).Trim();
            return clean.Length == 0 ? null : clean;
        }

        public static bool Exists(string name)
        {
            string clean = CleanName(name);
            return clean != null && File.Exists(PathOf(clean));
        }

        /// <summary>Writes (or replaces) the script. Throws IOException / UnauthorizedAccessException when Windows refuses.</summary>
        public static SqlScript Save(string name, string sql)
        {
            string clean = CleanName(name);
            if (clean == null) throw new ArgumentException("A script needs a name.", "name");
            Directory.CreateDirectory(Folder);
            string path = PathOf(clean);
            string text = (sql ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return Read(path);
        }

        /// <summary>Gives the script another name; false when a script of that name is already there.</summary>
        public static bool Rename(string oldName, string newName)
        {
            string from = CleanName(oldName), to = CleanName(newName);
            if (from == null || to == null) throw new ArgumentException("A script needs a name.");
            if (string.Equals(from, to, StringComparison.Ordinal)) return true;
            string fromPath = PathOf(from), toPath = PathOf(to);
            bool caseOnly = string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
            if (!caseOnly && File.Exists(toPath)) return false;
            if (caseOnly)
            {
                // Windows file names ignore case: go through a temporary name to change only the case
                string temp = PathOf(Guid.NewGuid().ToString("N"));
                File.Move(fromPath, temp);
                File.Move(temp, toPath);
            }
            else File.Move(fromPath, toPath);
            UpdateLists(from, to);   // the card keeps its place and its pin
            return true;
        }

        public static void Delete(string name)
        {
            string clean = CleanName(name);
            if (clean == null || !File.Exists(PathOf(clean))) return;
            File.Delete(PathOf(clean));
            UpdateLists(clean, null);
        }

        private static string PathOf(string cleanName)
        {
            return System.IO.Path.Combine(Folder, cleanName + Extension);
        }

        private static SqlScript Read(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > MaxBytes) return null;
                string sql = File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n").Trim();
                return new SqlScript
                {
                    Name = System.IO.Path.GetFileNameWithoutExtension(path), Path = path, Sql = sql, Modified = info.LastWriteTime
                };
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
