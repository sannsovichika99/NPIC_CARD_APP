using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Data workspaces ("data prefixes"): each prefix is its own set of app data — settings, loaded student list, photos,
    /// CSV / Excel folders, card designs, print history, RFID cards and backups — so one PC can keep e.g. "2025" and "2026"
    /// apart. The default workspace (no prefix) is %AppData%\NPIC_CARD_APP itself, where older versions kept everything;
    /// every other one is %AppData%\NPIC_CARD_APP\Workspaces\&lt;prefix&gt;.
    /// <para>
    /// The workspace in use is read once per run (from <see cref="PointerFile"/>): creating or switching one saves the new
    /// prefix and restarts the app, which then opens with that workspace's data (empty for a new one: import data again).
    /// The license is not part of a workspace.
    /// </para>
    /// </summary>
    public static class DataWorkspace
    {
        public const int MaxNameLength = 40;

        /// <summary>Folder names inside <see cref="RootFolder"/> a prefix may not take (case-insensitive).</summary>
        private static readonly string[] Reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "LPT1", "LPT2", "LPT3" };

        /// <summary>Letters (any language), digits, space, - _ . and parentheses; must start with a letter or digit.</summary>
        private static readonly Regex NamePattern = new Regex(@"^[\p{L}\p{M}\p{N}][\p{L}\p{M}\p{N} _.()\-]*$");

        /// <summary>
        /// Carried over to a new workspace when "copy the card setup" is chosen: designs, card text pictures and SQL scripts.
        /// Student data (photos, CSV / Excel files, print history, RFID cards, backups) never is.
        /// </summary>
        private static readonly string[] SetupFolders = { "CardDesigns", "PdfDesigns", "SqlScripts", "Logos", "CardImages", "Signatures" };
        private static readonly string[] SetupFiles = { "custom-card.xml" };

        /// <summary>Left in a new workspace's folder until its first start (<see cref="ConsumeNewFlag"/>).</summary>
        private const string NewFlagFile = "new-workspace.flag";

        private static string _active;

        /// <summary>%AppData%\NPIC_CARD_APP — the default workspace, and home of the others.</summary>
        public static string RootFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NPIC_CARD_APP"); }
        }

        /// <summary>%AppData%\NPIC_CARD_APP\Workspaces</summary>
        public static string WorkspacesFolder { get { return Path.Combine(RootFolder, "Workspaces"); } }

        /// <summary>%AppData%\NPIC_CARD_APP\workspace.txt: the prefix in use (missing or empty = the default workspace).</summary>
        public static string PointerFile { get { return Path.Combine(RootFolder, "workspace.txt"); } }

        /// <summary>The prefix of the workspace this run uses; "" = default. Fixed for the whole run.</summary>
        public static string Active
        {
            get
            {
                if (_active == null) _active = ReadPointer();
                return _active;
            }
        }

        public static bool IsDefault(string name) { return string.IsNullOrEmpty(name); }

        /// <summary>The data folder of the workspace this run uses (where settings.xml lives).</summary>
        public static string DataFolder { get { return FolderOf(Active); } }

        /// <summary>The data folder of a workspace; "" = the default one.</summary>
        public static string FolderOf(string name)
        {
            return IsDefault(name) ? RootFolder : Path.Combine(WorkspacesFolder, name);
        }

        /// <summary>"Default" for the default workspace, else the prefix.</summary>
        public static string DisplayName(string name) { return IsDefault(name) ? "Default" : name; }

        /// <summary>Every workspace: the default one ("") first, then the prefixes A–Z.</summary>
        public static List<string> List()
        {
            var names = new List<string> { "" };
            try
            {
                if (Directory.Exists(WorkspacesFolder))
                    names.AddRange(Directory.GetDirectories(WorkspacesFolder)
                        .Select(Path.GetFileName)
                        .Where(n => Validate(n) == null)
                        .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            // The one in use is always listed, also when its folder was removed behind the app's back.
            if (!names.Contains(Active, StringComparer.OrdinalIgnoreCase)) names.Add(Active);
            return names;
        }

        public static bool Exists(string name)
        {
            return IsDefault(name) || Directory.Exists(FolderOf(name));
        }

        /// <summary>Why <paramref name="name"/> cannot be a prefix, or null when it can.</summary>
        public static string Validate(string name)
        {
            name = name ?? "";
            if (name.Trim().Length == 0) return "Type a prefix name.";
            if (name != name.Trim()) return "A prefix cannot start or end with a space.";
            if (name.Length > MaxNameLength) return Lang.F("A prefix can be at most {0} characters long.", MaxNameLength);
            if (!NamePattern.IsMatch(name) || name.EndsWith(".", StringComparison.Ordinal))
                return "Use letters, digits, spaces, - _ . ( ) only, starting with a letter or digit.";
            if (Reserved.Any(r => string.Equals(r, name, StringComparison.OrdinalIgnoreCase)))
                return "Windows reserves this name. Choose another prefix.";
            if (string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase))
                return "\"Default\" is the name of the default workspace. Choose another prefix.";
            return null;
        }

        /// <summary>
        /// Creates the workspace folder of <paramref name="name"/>. With <paramref name="copySetupFrom"/> (a workspace prefix,
        /// "" = default; null = start blank) the settings, card designs, card text pictures and SQL scripts are copied from it,
        /// with the student data left behind: no student list, the new workspace's own photo / CSV / Excel folders and RFID
        /// file, and the SQL data filter off.
        /// </summary>
        /// <exception cref="InvalidOperationException">The name is not valid or the workspace exists already.</exception>
        public static void Create(string name, string copySetupFrom)
        {
            string error = Validate(name);
            if (error != null) throw new InvalidOperationException(Lang.T(error));
            string target = FolderOf(name);
            if (Directory.Exists(target)) throw new InvalidOperationException(Lang.F("The prefix \"{0}\" exists already.", name));

            Directory.CreateDirectory(target);
            try
            {
                if (copySetupFrom != null) CopySetup(FolderOf(copySetupFrom), target);
                File.WriteAllText(Path.Combine(target, NewFlagFile), "");
            }
            catch
            {
                TryDelete(target);   // half a workspace is worse than none
                throw;
            }
        }

        /// <summary>
        /// True once, on the first start of a workspace made by <see cref="Create"/>: the main window then opens Import
        /// Students, since a new workspace has no student data yet.
        /// </summary>
        public static bool ConsumeNewFlag()
        {
            string flag = Path.Combine(DataFolder, NewFlagFile);
            try
            {
                if (!File.Exists(flag)) return false;
                File.Delete(flag);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
        }

        /// <summary>Makes <paramref name="name"/> the workspace the next start opens ("" = default). Restart to use it.</summary>
        public static void SetNext(string name)
        {
            Directory.CreateDirectory(RootFolder);
            File.WriteAllText(PointerFile, IsDefault(name) ? "" : name, new UTF8Encoding(false));
        }

        /// <summary>
        /// Deletes a workspace and all its data. The default workspace and the one in use cannot be deleted.
        /// </summary>
        /// <exception cref="InvalidOperationException">Default or active workspace.</exception>
        public static void Delete(string name)
        {
            if (IsDefault(name)) throw new InvalidOperationException(Lang.T("The default workspace cannot be deleted."));
            if (string.Equals(name, Active, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(Lang.T("Switch to another workspace before deleting this one."));
            if (Validate(name) != null) throw new InvalidOperationException(Lang.T("Not a workspace."));
            string folder = FolderOf(name);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        /// <summary>Short description of a workspace for the list: its student list file and how many photos.</summary>
        public static string Describe(string name)
        {
            string folder = FolderOf(name);
            if (!Directory.Exists(folder)) return Lang.T("Empty: import data after switching to it");
            AppSettings s = null;
            string file = Path.Combine(folder, "settings.xml");
            try { if (File.Exists(file)) s = AppSettings.ReadRaw(file); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) { }

            var parts = new List<string>();
            string list = s == null ? null : s.LastCsvPath;
            parts.Add(string.IsNullOrEmpty(list) ? Lang.T("No student list") : Lang.F("List: {0}", Path.GetFileName(list)));
            string photos = s != null && !string.IsNullOrEmpty(s.PhotoFolder) ? s.PhotoFolder : Path.Combine(folder, "Photos");
            parts.Add(Lang.F("{0} photo(s)", CountPhotos(photos)));
            return string.Join("  ·  ", parts);
        }

        // ===================== Helpers =====================

        private static string ReadPointer()
        {
            try
            {
                if (!File.Exists(PointerFile)) return "";
                string name = File.ReadAllText(PointerFile).Trim();
                return Validate(name) == null ? name : "";   // a damaged pointer opens the default workspace
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "";
            }
        }

        private static void CopySetup(string source, string target)
        {
            if (!Directory.Exists(source)) return;

            foreach (string dir in SetupFolders)
            {
                string from = Path.Combine(source, dir);
                if (Directory.Exists(from)) CopyFolder(from, Path.Combine(target, dir), source, target);
            }
            foreach (string file in SetupFiles)
            {
                string from = Path.Combine(source, file);
                if (File.Exists(from)) CopyFile(from, Path.Combine(target, file), source, target);
            }

            string settingsFile = Path.Combine(source, "settings.xml");
            if (!File.Exists(settingsFile)) return;
            string newSettings = Path.Combine(target, "settings.xml");
            CopyFile(settingsFile, newSettings, source, target);

            // Keep the printer, card design, theme, language and connections; drop the student data.
            AppSettings s = AppSettings.ReadRaw(newSettings);
            s.SetLastSource("");   // nothing to reload at the first start of the new workspace
            s.PhotoFolder = "";
            s.CsvFolder = "";
            s.ExcelFolder = "";
            s.RfidCsvPath = "";
            s.DataFilterOn = false;
            // A default bot folder belongs to its workspace: the new one gets its own (a folder chosen elsewhere is kept).
            if (AppSettings.SameFolderPath(s.TelegramBotFolder, Path.Combine(source, "TelegramBot")) ||
                AppSettings.IsDefaultTelegramBotFolder(s.TelegramBotFolder))
                s.TelegramBotFolder = "";
            AppSettings.WriteFile(newSettings, s);
        }

        private static void CopyFolder(string from, string to, string oldRoot, string newRoot)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
                CopyFile(file, Path.Combine(to, Path.GetFileName(file)), oldRoot, newRoot);
            foreach (string dir in Directory.GetDirectories(from))
                CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)), oldRoot, newRoot);
        }

        /// <summary>
        /// Copies a file. XML files (settings, designs) may name pictures by full path inside the old workspace: those paths
        /// are pointed at the copies in the new workspace, so the two workspaces never share a file.
        /// </summary>
        private static void CopyFile(string from, string to, string oldRoot, string newRoot)
        {
            if (!string.Equals(Path.GetExtension(from), ".xml", StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(from, to, true);
                return;
            }
            string text = File.ReadAllText(from);
            string oldPrefix = oldRoot.TrimEnd('\\') + "\\";
            string newPrefix = newRoot.TrimEnd('\\') + "\\";
            // Only paths straight inside the old folder, never another workspace below it (oldRoot\Workspaces\…).
            string pattern = Regex.Escape(oldPrefix) + "(?!Workspaces\\\\)";
            text = Regex.Replace(text, pattern, newPrefix.Replace("$", "$$"), RegexOptions.IgnoreCase);
            File.WriteAllText(to, text, new UTF8Encoding(false));
        }

        private static int CountPhotos(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return 0;
                return Directory.EnumerateFiles(folder).Count(f =>
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp";
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return 0; }
        }

        private static void TryDelete(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
    }
}
