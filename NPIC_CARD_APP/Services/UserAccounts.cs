using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Role of a Card Studio user. An <see cref="Admin"/> can do everything; a <see cref="Member"/> can do what the
    /// administrator allows Members (<see cref="UserDatabase.MemberPermissions"/>). Users, roles and Member permissions are
    /// managed in Card Studio Admin (ADMIN_CARD › Users &amp; Permissions…, <see cref="UserAdmin"/>). Saved by name: keep the names.
    /// </summary>
    public enum UserRole
    {
        Admin,
        Member
    }

    /// <summary>
    /// One thing a user may be allowed to do. Admins have them all; Members have the ones ticked in Card Studio Admin ›
    /// Users &amp; Permissions… › Member Permissions…. Saved and sent by name: keep the names (the order is the order of that list).
    /// </summary>
    public enum Permission
    {
        /// <summary>Import Students, CSV / Excel Files, Enroll Student, SQL Data Filter and Scripts, lists dropped on the window.</summary>
        ImportData,
        /// <summary>Print Selected, Print Back…, Print Queue, and prints asked for from the phone app.</summary>
        PrintCards,
        /// <summary>
        /// Print setup card of the main window: choose the printer (and Show all), Test Print, and the Tray page (slot X / Y,
        /// per tray load, card on tray, rotate 180°, Save). Without it the card is read-only. Driver Setup is App Settings.
        /// </summary>
        PrintSetup,
        /// <summary>
        /// The RFID tab of the Print setup card: save a printed card's chip number for the student (Upload, the USB reader's
        /// Enter) and choose the RFID CSV file (Change…). The RFID Cards list is <see cref="TagsAndRfid"/>.
        /// </summary>
        RfidTab,
        /// <summary>Print History (Ctrl+H): every card printed, by whom and when, and deleting its records.</summary>
        PrintHistory,
        /// <summary>Gallery (Ctrl+G, View List): photos, details and print status of every loaded student.</summary>
        Gallery,
        /// <summary>The Students tab and All Students: every loaded student as a list (search, sort, filter, export).</summary>
        StudentList,
        /// <summary>
        /// The Student card of the main window: the selected student's ID, names, date of birth, faculty, level, generation,
        /// print status and tags. Without it the card says the details are hidden; the card preview shows anyway.
        /// </summary>
        StudentCard,
        /// <summary>
        /// The card preview tools: Enlarge / Full Screen (F11, double-click a card), 3D View (Shift+F11), Preview &amp; PDF
        /// (Ctrl+Shift+V) and Copy Card Image (Ctrl+Alt+C, right-click a card). The cards on the main window show anyway.
        /// </summary>
        CardPreview,
        /// <summary>Photo Folder, Upload / paste / drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Clothes.</summary>
        EditPhotos,
        /// <summary>Card Template, Card Designer, Card Text, PDF Designer.</summary>
        DesignCards,
        /// <summary>Student Tags, Tag Today's Prints, RFID Cards.</summary>
        TagsAndRfid,
        /// <summary>
        /// The reports of the Report menu: Photo Reports, Student Groups by File, Card Stock. (Saved name kept from when it also
        /// covered the Student Dashboard.)
        /// </summary>
        ViewReports,
        /// <summary>The Student Dashboard: the Dashboard tab, Report › Student Dashboard (Ctrl+Shift+6).</summary>
        StudentDashboard,
        /// <summary>
        /// The Group Message Reader: the Telegram tab, Telegram › Group Message Reader (Ctrl+Shift+Y). Read, search, Find
        /// Student, copy names and messages, Sent History. Managing the bot needs <see cref="Telegram"/>.
        /// </summary>
        TelegramReader,
        /// <summary>
        /// The Telegram bot and corrections: Connect, Bot Settings, the messages file, Create Topic, deleting messages, Student
        /// Corrections. (Saved name kept from when it also covered the reader.)
        /// </summary>
        Telegram,
        /// <summary>Mobile App… (pairing the phone app).</summary>
        MobileApp,
        /// <summary>
        /// App › Add Member…: create Member accounts on this PC (never Admins). Changing roles, disabling and deleting users
        /// stay in Card Studio Admin. Not given to Members unless the administrator ticks it.
        /// </summary>
        CreateMembers,
        /// <summary>All Settings, Folders, Backup &amp; Restore, Epson Driver Setup, License.</summary>
        ManageSettings,
        /// <summary>Data Workspaces (create, switch, delete data prefixes).</summary>
        ManageWorkspaces
    }

    /// <summary>Names and descriptions of the permissions, for the Member Permissions list and the "not allowed" message.</summary>
    public static class PermissionInfo
    {
        /// <summary>Every permission a Member can be given, in list order.</summary>
        public static readonly Permission[] Grantable = (Permission[])Enum.GetValues(typeof(Permission));

        /// <summary>What a Member may do on a new install: the daily card work, not the setup.</summary>
        public static readonly Permission[] MemberDefaults =
            {
                Permission.PrintCards, Permission.RfidTab, Permission.PrintHistory, Permission.Gallery, Permission.StudentList,
                Permission.StudentCard, Permission.CardPreview, Permission.EditPhotos, Permission.TagsAndRfid, Permission.ViewReports,
                Permission.StudentDashboard
            };

        public static string Title(Permission p)
        {
            switch (p)
            {
                case Permission.ImportData: return "Import & Edit Student Data";
                case Permission.PrintCards: return "Print Cards";
                case Permission.PrintSetup: return "Print Setup";
                case Permission.RfidTab: return "RFID Tab";
                case Permission.PrintHistory: return "Print History";
                case Permission.Gallery: return "Gallery";
                case Permission.StudentList: return "Student List";
                case Permission.StudentCard: return "Student Card";
                case Permission.CardPreview: return "Card Preview";
                case Permission.EditPhotos: return "Upload & Edit Photos";
                case Permission.DesignCards: return "Design Cards";
                case Permission.TagsAndRfid: return "Student Tags & RFID Cards";
                case Permission.ViewReports: return "Reports";
                case Permission.StudentDashboard: return "Student Dashboard";
                case Permission.TelegramReader: return "Group Message Reader";
                case Permission.Telegram: return "Telegram Bot & Corrections";
                case Permission.MobileApp: return "Mobile App";
                case Permission.CreateMembers: return "Create Members";
                case Permission.ManageSettings: return "App Settings";
                case Permission.ManageWorkspaces: return "Data Workspaces";
                default: return p.ToString();
            }
        }

        public static string Describe(Permission p)
        {
            switch (p)
            {
                case Permission.ImportData:
                    return "Import Students, CSV and Excel Files, Enroll Student, SQL Data Filter and SQL Scripts";
                case Permission.PrintCards: return "Print Selected, Print Back, Print Queue, and printing from the phone app";
                case Permission.PrintSetup:
                    return "Choose the card printer, Test Print, and the tray: slot positions, cards per load, card orientation " +
                           "and rotation (without it the Print setup card is view only)";
                case Permission.RfidTab:
                    return "The RFID tab: save the printed card's chip number for the student (Upload) and choose the RFID file (Change…)";
                case Permission.PrintHistory: return "Open the Print History: every card printed, by whom and when, and delete its records";
                case Permission.Gallery: return "Open the Gallery: photos, details and print status of every loaded student";
                case Permission.CardPreview:
                    return "Enlarge / Full Screen, 3D View, Preview & PDF and Copy Card Image (the cards on the main window show anyway)";
                case Permission.StudentList:
                    return "The Students tab and All Students: every loaded student as a list, to search, sort, filter and export to Excel";
                case Permission.StudentCard:
                    return "The Student card: the selected student's ID, names, date of birth, faculty, level, print status and tags";
                case Permission.EditPhotos:
                    return "Photo Folder, Upload Photos, paste or drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Add Clothes";
                case Permission.DesignCards: return "Card Template, Card Designer, Card Text and PDF Designer";
                case Permission.TagsAndRfid: return "Student Tags, Tag Today's Prints and RFID Cards";
                case Permission.ViewReports: return "Photo Reports, Student Groups by File and Card Stock (the Report menu)";
                case Permission.StudentDashboard:
                    return "The Dashboard tab: charts of the students by faculty, gender, degree, fee status, photos and printed cards";
                case Permission.TelegramReader:
                    return "The Telegram tab: read and search the group messages, find the students named in them, copy names";
                case Permission.Telegram:
                    return "Connect the bot, Bot Settings, the messages file, Create Topic, delete messages and Student Corrections";
                case Permission.MobileApp: return "Connect the Card Studio phone app";
                case Permission.CreateMembers:
                    return "App › Add Member…: create new Member accounts on this PC (not Admins; roles and deleting users stay with the administrator)";
                case Permission.ManageSettings:
                    return "All Settings, Folders, Backup & Restore, Epson Driver Setup and License";
                case Permission.ManageWorkspaces: return "Create, switch and delete data workspaces";
                default: return "";
            }
        }
    }

    /// <summary>One person who can sign in to Card Studio on this PC.</summary>
    public class UserAccount
    {
        /// <summary>Sign-in name, unique without regard to case (<see cref="UserDatabase.ValidateUsername"/>).</summary>
        public string Username { get; set; }
        /// <summary>Name shown in the header and the user list; empty = <see cref="Username"/>.</summary>
        public string DisplayName { get; set; }
        public UserRole Role { get; set; }

        /// <summary>PBKDF2-SHA256 of the password (Base64). Never the password itself.</summary>
        public string PasswordHash { get; set; }
        public string PasswordSalt { get; set; }
        public int PasswordIterations { get; set; }

        /// <summary>A disabled user cannot sign in; their account is kept.</summary>
        public bool Disabled { get; set; }
        public DateTime Created { get; set; }
        /// <summary>Last successful sign-in; null = never.</summary>
        public DateTime? LastSignIn { get; set; }

        [XmlIgnore]
        public string Name { get { return string.IsNullOrWhiteSpace(DisplayName) ? Username : DisplayName.Trim(); } }

        [XmlIgnore]
        public bool IsAdmin { get { return Role == UserRole.Admin; } }
    }

    /// <summary>
    /// The users of Card Studio and what Members may do: %AppData%\NPIC_CARD_APP\users.xml, shared by every data workspace
    /// of this Windows user. Passwords are kept only as salted PBKDF2-SHA256 hashes. Every save rewrites the file atomically;
    /// a file that cannot be read is never overwritten (<see cref="Load"/> throws instead).
    /// </summary>
    [XmlRoot("Users")]
    public class UserDatabase
    {
        public const int MinPasswordLength = 6;
        public const int MaxUsernameLength = 32;
        private const int Iterations = 120000;
        private const int SaltBytes = 16, HashBytes = 32;
        private static readonly Regex UsernamePattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._-]{2,31}$");

        [XmlArray("Accounts"), XmlArrayItem("User")]
        public List<UserAccount> Accounts { get; set; }

        /// <summary>What every Member may do, by <see cref="Permission"/> name.</summary>
        [XmlArray("MemberPermissions"), XmlArrayItem("Permission")]
        public List<string> MemberPermissions { get; set; }

        /// <summary>User name typed at the last successful sign-in, filled in on the next start.</summary>
        public string LastUsername { get; set; }

        /// <summary>
        /// Password of <see cref="LastUsername"/> when "Remember password" was ticked at Sign In, encrypted with Windows DPAPI
        /// for this Windows user only (NPIC_CARD_APP's SavedPassword reads and writes it); empty = not remembered.
        /// </summary>
        public string RememberedPassword { get; set; }

        /// <summary>
        /// Which permissions existed when the Member permissions were last saved; 0 = a file from before it was kept.
        /// <see cref="Load"/> gives Members the permissions added since (<see cref="UpgradePermissions"/>), so a command that
        /// was open to everyone does not disappear for them when the update gives it a permission of its own.
        /// </summary>
        public int PermissionsVersion { get; set; }

        /// <summary>
        /// 1: Print History got its own permission; 2: Gallery did; 3: the Student List did (before, everyone could open them);
        /// 4: the Student Dashboard did (before, it came with Reports); 5: the Group Message Reader did (before, it came with
        /// Telegram); 6: the Card Preview tools did; 7: Print Setup did; 8: the RFID tab did; 9: the Student card did (before, everyone could use them).
        /// </summary>
        public const int CurrentPermissionsVersion = 9;

        /// <summary>Empty lists (XmlSerializer adds the saved items to them). A new install: <see cref="CreateNew"/>.</summary>
        public UserDatabase()
        {
            Accounts = new List<UserAccount>();
            MemberPermissions = new List<string>();
        }

        /// <summary>No users yet, and Members get <see cref="PermissionInfo.MemberDefaults"/>.</summary>
        public static UserDatabase CreateNew()
        {
            var db = new UserDatabase { PermissionsVersion = CurrentPermissionsVersion };
            db.SetMemberPermissions(PermissionInfo.MemberDefaults);
            return db;
        }

        /// <summary>
        /// A user list saved before a permission existed: Members keep what they could do then. Saved with the next save (the
        /// next sign-in), and done again on every load until then.
        /// </summary>
        private void UpgradePermissions()
        {
            if (PermissionsVersion >= CurrentPermissionsVersion) return;
            if (PermissionsVersion < 1 && !MemberHas(Permission.PrintHistory))
                MemberPermissions.Add(Permission.PrintHistory.ToString());   // Print History was open to everyone
            if (PermissionsVersion < 2 && !MemberHas(Permission.Gallery))
                MemberPermissions.Add(Permission.Gallery.ToString());        // so was the Gallery
            if (PermissionsVersion < 3 && !MemberHas(Permission.StudentList))
                MemberPermissions.Add(Permission.StudentList.ToString());    // and the Student List
            if (PermissionsVersion < 4 && MemberHas(Permission.ViewReports) && !MemberHas(Permission.StudentDashboard))
                MemberPermissions.Add(Permission.StudentDashboard.ToString());   // the dashboard came with Reports
            if (PermissionsVersion < 5 && MemberHas(Permission.Telegram) && !MemberHas(Permission.TelegramReader))
                MemberPermissions.Add(Permission.TelegramReader.ToString());     // the reader came with Telegram
            if (PermissionsVersion < 6 && !MemberHas(Permission.CardPreview))
                MemberPermissions.Add(Permission.CardPreview.ToString());        // the preview tools were open to everyone
            if (PermissionsVersion < 7 && !MemberHas(Permission.PrintSetup))
                MemberPermissions.Add(Permission.PrintSetup.ToString());         // so was the Print setup card
            if (PermissionsVersion < 8 && !MemberHas(Permission.RfidTab))
                MemberPermissions.Add(Permission.RfidTab.ToString());            // and its RFID tab
            if (PermissionsVersion < 9 && !MemberHas(Permission.StudentCard))
                MemberPermissions.Add(Permission.StudentCard.ToString());        // and the Student card
            PermissionsVersion = CurrentPermissionsVersion;
        }

        public static string FilePath { get { return Path.Combine(DataWorkspace.RootFolder, "users.xml"); } }

        /// <summary>True until the first administrator is created.</summary>
        [XmlIgnore]
        public bool IsEmpty { get { return Accounts.Count == 0; } }

        // ===================== Load / save =====================

        /// <summary>
        /// Reads users.xml; a missing file = no users yet. Throws <see cref="InvalidDataException"/> with a message for the
        /// user when the file exists but cannot be read, so it is never replaced by an empty list.
        /// </summary>
        public static UserDatabase Load()
        {
            string path = FilePath;
            if (!File.Exists(path)) return CreateNew();
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    var db = (UserDatabase)new XmlSerializer(typeof(UserDatabase)).Deserialize(stream);
                    if (db.Accounts == null) db.Accounts = new List<UserAccount>();
                    db.Accounts.RemoveAll(a => a == null || string.IsNullOrWhiteSpace(a.Username));
                    if (db.MemberPermissions == null) db.MemberPermissions = new List<string>();
                    db.UpgradePermissions();
                    return db;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                throw new InvalidDataException(Lang.F("The user list {0} cannot be read:", path) + " " +
                                               (ex.InnerException ?? ex).Message, ex);
            }
        }

        /// <summary>Writes users.xml (a .tmp file first, then swapped in). Throws IOException / UnauthorizedAccessException.</summary>
        public void Save()
        {
            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                new XmlSerializer(typeof(UserDatabase)).Serialize(stream, this);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        // ===================== Users =====================

        public UserAccount Find(string username)
        {
            string name = (username ?? "").Trim();
            return Accounts.FirstOrDefault(a => string.Equals(a.Username, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Number of administrators who can sign in.</summary>
        public int ActiveAdminCount { get { return Accounts.Count(a => a.IsAdmin && !a.Disabled); } }

        /// <summary>
        /// Null when <paramref name="account"/> may be deleted, disabled or made a Member; otherwise why not (in the app's
        /// language, like every message of this class): the last administrator who can sign in must stay.
        /// </summary>
        public string CheckKeepsAnAdmin(UserAccount account)
        {
            if (account != null && account.IsAdmin && !account.Disabled && ActiveAdminCount <= 1)
                return Lang.T("There must always be at least one active administrator. Make another user an administrator first.");
            return null;
        }

        /// <summary>True when <paramref name="username"/> has the shape of a user name (whether it is taken is not checked).</summary>
        public static bool IsWellFormedUsername(string username)
        {
            return UsernamePattern.IsMatch((username ?? "").Trim());
        }

        /// <summary>Null when the name can be used for a new user; otherwise why not.</summary>
        public string ValidateUsername(string username)
        {
            string name = (username ?? "").Trim();
            if (name.Length == 0) return Lang.T("Enter a user name.");
            if (!UsernamePattern.IsMatch(name))
                return Lang.T("A user name has 3 to 32 letters (a–z), digits, dots, dashes or underscores, and starts with a letter or digit.");
            if (Find(name) != null) return Lang.F("The user name \"{0}\" is taken already.", name);
            return null;
        }

        /// <summary>Null when the password is long enough and typed the same twice; otherwise why not.</summary>
        public static string ValidatePassword(string password, string confirm)
        {
            if (string.IsNullOrEmpty(password)) return Lang.T("Enter a password.");
            if (password.Length < MinPasswordLength)
                return Lang.F("The password needs at least {0} characters.", MinPasswordLength);
            if (password != confirm) return Lang.T("The two passwords are not the same.");
            return null;
        }

        /// <summary>Adds a user (name already checked with <see cref="ValidateUsername"/>). Not saved yet.</summary>
        public UserAccount Add(string username, string displayName, UserRole role, string password)
        {
            var account = new UserAccount
            {
                Username = username.Trim(), DisplayName = (displayName ?? "").Trim(), Role = role, Created = DateTime.Now
            };
            SetPassword(account, password);
            Accounts.Add(account);
            return account;
        }

        public static void SetPassword(UserAccount account, string password)
        {
            byte[] salt = new byte[SaltBytes];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            account.PasswordSalt = Convert.ToBase64String(salt);
            account.PasswordIterations = Iterations;
            account.PasswordHash = Convert.ToBase64String(Hash(password, salt, Iterations));
        }

        public static bool CheckPassword(UserAccount account, string password)
        {
            if (account == null || string.IsNullOrEmpty(account.PasswordHash) || string.IsNullOrEmpty(password)) return false;
            try
            {
                byte[] salt = Convert.FromBase64String(account.PasswordSalt ?? "");
                byte[] expected = Convert.FromBase64String(account.PasswordHash);
                int iterations = account.PasswordIterations > 0 ? account.PasswordIterations : Iterations;
                return FixedTimeEquals(Hash(password, salt, iterations), expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// The account for this user name and password, or null with <paramref name="error"/> set. Does not save
        /// (<see cref="UserAccount.LastSignIn"/> is set by the caller).
        /// </summary>
        public UserAccount SignIn(string username, string password, out string error)
        {
            UserAccount account = Find(username);
            // The same answer for an unknown name and a wrong password, so names cannot be guessed one by one.
            if (account == null || !CheckPassword(account, password))
            {
                error = Lang.T("The user name or password is wrong.");
                return null;
            }
            if (account.Disabled)
            {
                error = Lang.T("This account is disabled. Ask an administrator to enable it.");
                return null;
            }
            error = null;
            return account;
        }

        // ===================== Permissions =====================

        public bool MemberHas(Permission permission)
        {
            string name = permission.ToString();
            return MemberPermissions.Any(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));
        }

        public void SetMemberPermissions(IEnumerable<Permission> permissions)
        {
            MemberPermissions = permissions.Distinct().Select(p => p.ToString()).ToList();
        }

        public bool Can(UserAccount account, Permission permission)
        {
            if (account == null || account.Disabled) return false;
            return account.IsAdmin || MemberHas(permission);
        }

        // ===================== Hashing =====================

        private static byte[] Hash(string password, byte[] salt, int iterations)
        {
            using (var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256))
                return kdf.GetBytes(HashBytes);
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }

    /// <summary>The user signed in to this run of Card Studio (set by the Sign In window before the main window opens).</summary>
    public static class Session
    {
        public static UserDatabase Users { get; private set; }
        public static UserAccount Current { get; private set; }

        public static bool IsAdmin
        {
            get { return Current != null && Current.IsAdmin && !Current.Disabled && Users != null && Users.Accounts.Contains(Current); }
        }

        public static void Start(UserDatabase users, UserAccount account)
        {
            Users = users;
            Current = account;
        }

        /// <summary>
        /// True when the signed-in user may do this (nobody signed in = nothing). Checked live: an account the administrator
        /// deletes or disables from Card Studio Admin loses its rights at once, a new Member permission applies at once too.
        /// </summary>
        public static bool Can(Permission permission)
        {
            return Users != null && Current != null && Users.Accounts.Contains(Current) && Users.Can(Current, permission);
        }
    }
}
