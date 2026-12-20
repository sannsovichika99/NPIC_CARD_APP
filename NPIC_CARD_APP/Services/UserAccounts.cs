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
        /// <summary>Photo Folder, Upload / paste / drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Clothes.</summary>
        EditPhotos,
        /// <summary>Card Template, Card Designer, Card Text, PDF Designer.</summary>
        DesignCards,
        /// <summary>Student Tags, Tag Today's Prints, RFID Cards.</summary>
        TagsAndRfid,
        /// <summary>The Report menu and the Student Dashboard.</summary>
        ViewReports,
        /// <summary>The Telegram menu, the Group Message Reader and the Telegram Bot settings.</summary>
        Telegram,
        /// <summary>Mobile App… (pairing the phone app).</summary>
        MobileApp,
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
            { Permission.PrintCards, Permission.EditPhotos, Permission.TagsAndRfid, Permission.ViewReports };

        public static string Title(Permission p)
        {
            switch (p)
            {
                case Permission.ImportData: return "Import & Edit Student Data";
                case Permission.PrintCards: return "Print Cards";
                case Permission.EditPhotos: return "Upload & Edit Photos";
                case Permission.DesignCards: return "Design Cards";
                case Permission.TagsAndRfid: return "Student Tags & RFID Cards";
                case Permission.ViewReports: return "Reports & Dashboard";
                case Permission.Telegram: return "Telegram";
                case Permission.MobileApp: return "Mobile App";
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
                case Permission.EditPhotos:
                    return "Photo Folder, Upload Photos, paste or drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Add Clothes";
                case Permission.DesignCards: return "Card Template, Card Designer, Card Text and PDF Designer";
                case Permission.TagsAndRfid: return "Student Tags, Tag Today's Prints and RFID Cards";
                case Permission.ViewReports: return "The Report menu and the Student Dashboard";
                case Permission.Telegram: return "The Telegram menu, the Group Message Reader and the Telegram Bot settings";
                case Permission.MobileApp: return "Connect the Card Studio phone app";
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

        /// <summary>Empty lists (XmlSerializer adds the saved items to them). A new install: <see cref="CreateNew"/>.</summary>
        public UserDatabase()
        {
            Accounts = new List<UserAccount>();
            MemberPermissions = new List<string>();
        }

        /// <summary>No users yet, and Members get <see cref="PermissionInfo.MemberDefaults"/>.</summary>
        public static UserDatabase CreateNew()
        {
            var db = new UserDatabase();
            db.SetMemberPermissions(PermissionInfo.MemberDefaults);
            return db;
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
