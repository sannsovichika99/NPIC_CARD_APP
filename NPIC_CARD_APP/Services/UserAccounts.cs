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
    /// administrator allows Members (<see cref="UserDatabase.MemberPermissions"/>), or what that one user is allowed
    /// (<see cref="UserAccount.OwnPermissions"/>). Users, roles and Member permissions are
    /// managed in Card Studio Admin (ADMIN_CARD › Users &amp; Permissions…, <see cref="UserAdmin"/>). Saved by name: keep the names.
    /// </summary>
    public enum UserRole
    {
        Admin,
        Member
    }

    /// <summary>
    /// One thing a user may be allowed to do. Admins have them all; Members have the ones ticked in Card Studio Admin ›
    /// Users &amp; Permissions… › Member Permissions…. Saved and sent by name: keep the names. That list shows them by area (<see cref="PermissionInfo.Groups"/>): put a new one in a group there.
    /// </summary>
    public enum Permission
    {
        /// <summary>Import Students, CSV / Excel Files, Enroll Student, SQL Data Filter and Scripts, lists dropped on the window.</summary>
        ImportData,
        /// <summary>Print Selected, Print Back…, and prints asked for from the phone app. (Print Queue is <see cref="PrintQueue"/>.)</summary>
        PrintCards,
        /// <summary>
        /// Print Queue (Data › Print Queue, the Print setup card's Print Queue…): the Windows jobs waiting for the card printer,
        /// and cancelling them. (Before, it came with <see cref="PrintCards"/>.)
        /// </summary>
        PrintQueue,
        /// <summary>
        /// Print setup card of the main window: choose the printer (and Show all) and the Tray page (slot X / Y,
        /// per tray load, card on tray, rotate 180°, Save). Without it the card is read-only. Driver Setup is <see cref="DriverSetup"/>.
        /// </summary>
        PrintSetup,
        /// <summary>
        /// Epson Driver Setup (the Print setup card's Driver Setup…, Settings &amp; Help, Ctrl+Shift+E): choose the Epson card
        /// printer and save its paper source, paper type and quality. (Before, it came with <see cref="ManageSettings"/>.)
        /// </summary>
        DriverSetup,
        /// <summary>
        /// Check Printer (the Print setup card, the "No card printer found" notification): the page setup and every problem
        /// found with the card printer (offline, error, stuck jobs, driver not set up).
        /// </summary>
        CheckPrinter,
        /// <summary>
        /// Test Print on the Print setup card: print a calibration card to tune the slot X / Y. (Before, it came with
        /// <see cref="PrintSetup"/>.)
        /// </summary>
        TestPrint,
        /// <summary>
        /// The RFID tab of the Print setup card: save a printed card's chip number for the student (Upload, the USB reader's
        /// Enter) and choose the RFID CSV file (Change…). The RFID Cards list is <see cref="TagsAndRfid"/>.
        /// </summary>
        RfidTab,
        /// <summary>
        /// Print History (Ctrl+H): every card printed, by whom and when (search, filter). Exporting is
        /// <see cref="ExportPrintHistory"/>, deleting <see cref="DeletePrintHistory"/>.
        /// </summary>
        PrintHistory,
        /// <summary>Export CSV… in the Print History. (Before, it came with <see cref="PrintHistory"/>.)</summary>
        ExportPrintHistory,
        /// <summary>
        /// Delete Selected (Del) and Clear History… in the Print History. (Before, it came with <see cref="PrintHistory"/>.)
        /// The cards themselves are not affected.
        /// </summary>
        DeletePrintHistory,
        /// <summary>Gallery (Ctrl+G, View List): photos, details and print status of every loaded student.</summary>
        Gallery,
        /// <summary>The Students tab and All Students: every loaded student as a list (search, sort, filter, export).</summary>
        StudentList,
        /// <summary>
        /// Export the students shown: the Student List's Export (Excel, CSV, Student list with RFID, Copy to the clipboard,
        /// Ctrl+S, Ctrl+Shift+H) and the Student Dashboard's Student list with RFID. (Before, it came with the list.)
        /// </summary>
        ExportStudents,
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
        /// <summary>
        /// Export to Excel… (Ctrl+S) of the Photo Reports: the Summary, With Photo and Without Photo sheets. (Before, it came
        /// with <see cref="ViewReports"/>.) Student Groups by File and Card Stock have no export.
        /// </summary>
        ExportReports,
        /// <summary>
        /// Copy Full Info in Student Groups by File (the Full info button, the right-click menu, Ctrl+Shift+C): every Excel
        /// column, RFID card, photo, checks and note of the students. (Before, it came with <see cref="ViewReports"/>.)
        /// The other copy buttons (phone, name, ID) stay with Reports; Student info is <see cref="CopyStudentInfo"/>.
        /// </summary>
        CopyFullInfo,
        /// <summary>
        /// Copy Student Info in Student Groups by File (the Student info button, the right-click menu): the students' details
        /// for a Telegram message. (Before, it came with <see cref="ViewReports"/>.)
        /// </summary>
        CopyStudentInfo,
        /// <summary>
        /// Copy the phone numbers: in Student Groups by File the Phone and Phone · Name · ID buttons, their right-click items
        /// and Ctrl+C in the table (it has a Phone column); on the main window the card's right-click Copy Phone. (Before,
        /// everyone could use the card's.)
        /// </summary>
        CopyPhone,
        /// <summary>
        /// Copy the English names: in Student Groups by File the Name (English) and Phone · Name · ID buttons, their right-click
        /// items and Ctrl+C in the table; on the main window the card's right-click Copy Name (English). (Before, everyone
        /// could use the card's.) The Group Message Reader's Copy Name (a name found in a message) is <see cref="TelegramReader"/>.
        /// </summary>
        CopyName,
        /// <summary>
        /// Copy the NPIC-IDs: in Student Groups by File the NPIC-ID and Phone · Name · ID buttons, their right-click items and
        /// Ctrl+C in the table; on the main window the card's right-click Copy NPIC-ID. (Before, everyone could use the card's.)
        /// </summary>
        CopyNpicId,
        /// <summary>
        /// Copy the RFID card numbers: the Copy RFID pill under a card and on the card's right-click menu, and Copy Card No.
        /// (Ctrl+C) in RFID Cards. (Before, everyone could use them; Copy Card No. came with <see cref="TagsAndRfid"/>.) The
        /// register rows copied when a card is saved stay with the RFID permissions.
        /// </summary>
        CopyRfid,
        /// <summary>The Student Dashboard: the Dashboard tab, Report › Student Dashboard (Ctrl+Shift+6).</summary>
        StudentDashboard,
        /// <summary>
        /// The Student Dashboard's Export › Chart numbers (.xlsx) (Ctrl+S): the numbers of every chart, one sheet per chart.
        /// (Before, it came with <see cref="StudentDashboard"/>.) Its Student list with RFID is <see cref="ExportStudents"/>.
        /// </summary>
        ExportDashboard,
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
        /// App › Team…: create, join or leave the team this PC shares its print history, student tags and RFID cards with. Not
        /// given to Members unless the administrator ticks it. The sharing itself goes on whoever is signed in.
        /// </summary>
        Team,
        /// <summary>
        /// App › Add Member…: create Member accounts on this PC (never Admins). Changing roles, disabling and deleting users
        /// stay in Card Studio Admin. Not given to Members unless the administrator ticks it.
        /// </summary>
        CreateMembers,
        /// <summary>All Settings, Folders, Backup &amp; Restore, License. (Epson Driver Setup is <see cref="DriverSetup"/>.)</summary>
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
                Permission.PrintCards, Permission.PrintQueue, Permission.CheckPrinter, Permission.RfidTab, Permission.PrintHistory, Permission.ExportPrintHistory, Permission.Gallery, Permission.StudentList, Permission.ExportStudents,
                Permission.StudentCard, Permission.CardPreview, Permission.EditPhotos, Permission.TagsAndRfid, Permission.ViewReports, Permission.ExportReports, Permission.CopyFullInfo,
                Permission.CopyStudentInfo, Permission.CopyPhone, Permission.CopyName, Permission.CopyNpicId, Permission.CopyRfid,
                Permission.StudentDashboard, Permission.ExportDashboard
            };

        /// <summary>
        /// The permissions by area, in the order the permission lists of Card Studio Admin show them. Every
        /// <see cref="Grantable"/> permission is in exactly one group; one left out (a new one) is shown under "Other".
        /// </summary>
        public static readonly PermissionGroup[] Groups = BuildGroups(
            new PermissionGroup("Students",
                Permission.StudentList, Permission.StudentCard, Permission.CardPreview, Permission.Gallery, Permission.EditPhotos,
                Permission.TagsAndRfid, Permission.ImportData, Permission.ExportStudents),
            new PermissionGroup("Printing",
                Permission.PrintCards, Permission.PrintQueue, Permission.CheckPrinter, Permission.RfidTab, Permission.PrintSetup,
                Permission.TestPrint, Permission.DriverSetup, Permission.DesignCards),
            new PermissionGroup("Print History",
                Permission.PrintHistory, Permission.ExportPrintHistory, Permission.DeletePrintHistory),
            new PermissionGroup("Copy",
                Permission.CopyFullInfo, Permission.CopyStudentInfo, Permission.CopyName, Permission.CopyNpicId, Permission.CopyPhone,
                Permission.CopyRfid),
            new PermissionGroup("Reports & Dashboard",
                Permission.ViewReports, Permission.ExportReports, Permission.StudentDashboard, Permission.ExportDashboard),
            new PermissionGroup("Telegram & Phone",
                Permission.TelegramReader, Permission.Telegram, Permission.MobileApp),
            new PermissionGroup("Administration",
                Permission.CreateMembers, Permission.Team, Permission.ManageSettings, Permission.ManageWorkspaces));

        private static PermissionGroup[] BuildGroups(params PermissionGroup[] groups)
        {
            Permission[] left = Grantable.Where(p => !groups.Any(g => g.Items.Contains(p))).ToArray();
            return left.Length == 0 ? groups : groups.Concat(new[] { new PermissionGroup("Other", left) }).ToArray();
        }

        public static string Title(Permission p)
        {
            switch (p)
            {
                case Permission.ImportData: return "Import & Edit Student Data";
                case Permission.PrintCards: return "Print Cards";
                case Permission.PrintQueue: return "Print Queue";
                case Permission.PrintSetup: return "Print Setup";
                case Permission.DriverSetup: return "Driver Setup";
                case Permission.CheckPrinter: return "Check Printer";
                case Permission.TestPrint: return "Test Print";
                case Permission.RfidTab: return "RFID Tab";
                case Permission.PrintHistory: return "Print History";
                case Permission.ExportPrintHistory: return "Export Print History";
                case Permission.DeletePrintHistory: return "Delete Print History";
                case Permission.Gallery: return "Gallery";
                case Permission.StudentList: return "Student List";
                case Permission.ExportStudents: return "Export Student List";
                case Permission.StudentCard: return "Student Card";
                case Permission.CardPreview: return "Card Preview";
                case Permission.EditPhotos: return "Upload & Edit Photos";
                case Permission.DesignCards: return "Design Cards";
                case Permission.TagsAndRfid: return "Student Tags & RFID Cards";
                case Permission.ViewReports: return "Reports";
                case Permission.ExportReports: return "Export Reports";
                case Permission.CopyFullInfo: return "Copy Full Info";
                case Permission.CopyStudentInfo: return "Copy Student Info";
                case Permission.CopyPhone: return "Copy Phone";
                case Permission.CopyName: return "Copy Name";
                case Permission.CopyNpicId: return "Copy NPIC-ID";
                case Permission.CopyRfid: return "Copy RFID";
                case Permission.StudentDashboard: return "Student Dashboard";
                case Permission.ExportDashboard: return "Export Dashboard";
                case Permission.TelegramReader: return "Group Message Reader";
                case Permission.Telegram: return "Telegram Bot & Corrections";
                case Permission.MobileApp: return "Mobile App";
                case Permission.Team: return "Team";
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
                case Permission.PrintCards: return "Print Selected, Print Back, and printing from the phone app";
                case Permission.PrintQueue: return "Print Queue: see the jobs waiting in Windows for the card printer, and cancel them";
                case Permission.PrintSetup:
                    return "Choose the card printer and the tray: slot positions, cards per load, card orientation " +
                           "and rotation (without it the Print setup card is view only)";
                case Permission.DriverSetup:
                    return "Epson Driver Setup: choose the Epson card printer and save its paper source, paper type and quality";
                case Permission.CheckPrinter:
                    return "Check Printer: the page setup and any problem with the card printer (offline, error, stuck jobs, driver not set up)";
                case Permission.TestPrint:
                    return "Test Print: print a calibration card on the card printer to tune the slot X / Y";
                case Permission.RfidTab:
                    return "The RFID tab: save the printed card's chip number for the student (Upload) and choose the RFID file (Change…)";
                case Permission.PrintHistory: return "Open the Print History: every card printed, by whom and when, to search and filter";
                case Permission.ExportPrintHistory: return "Export CSV… in the Print History: save the rows shown as a CSV file for Excel";
                case Permission.DeletePrintHistory:
                    return "Delete entries from the Print History (Delete Selected, Clear History…); the printed cards are not affected";
                case Permission.Gallery: return "Open the Gallery: photos, details and print status of every loaded student";
                case Permission.CardPreview:
                    return "Enlarge / Full Screen, 3D View, Preview & PDF and Copy Card Image (the cards on the main window show anyway)";
                case Permission.StudentList:
                    return "The Students tab and All Students: every loaded student as a list, to search, sort and filter";
                case Permission.ExportStudents:
                    return "Export the students shown as Excel, CSV or the student list with RFID, or copy them to the clipboard " +
                           "(Student List and Student Dashboard)";
                case Permission.StudentCard:
                    return "The Student card: the selected student's ID, names, date of birth, faculty, level, print status and tags";
                case Permission.EditPhotos:
                    return "Photo Folder, Upload Photos, paste or drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Add Clothes";
                case Permission.DesignCards: return "Card Template, Card Designer, Card Text and PDF Designer";
                case Permission.TagsAndRfid: return "Student Tags, Tag Today's Prints and RFID Cards";
                case Permission.ViewReports: return "Photo Reports, Student Groups by File and Card Stock (the Report menu)";
                case Permission.ExportReports:
                    return "Export to Excel… in the Photo Reports: the summary and the students with and without a photo";
                case Permission.CopyFullInfo:
                    return "Copy Full Info in Student Groups by File: every Excel column, RFID card, photo, checks and note of the students";
                case Permission.CopyPhone:
                    return "Copy the phone numbers: Phone and Phone · Name · ID in Student Groups by File, Ctrl+C in its table, " +
                           "and Copy Phone on the card's right-click menu";
                case Permission.CopyName:
                    return "Copy the English names: Name (English) and Phone · Name · ID in Student Groups by File, Ctrl+C in its " +
                           "table, and Copy Name (English) on the card's right-click menu";
                case Permission.CopyNpicId:
                    return "Copy the NPIC-IDs: NPIC-ID and Phone · Name · ID in Student Groups by File, Ctrl+C in its table, " +
                           "and Copy NPIC-ID on the card's right-click menu";
                case Permission.CopyRfid:
                    return "Copy the RFID card numbers: Copy RFID under a card and on its right-click menu, and Copy Card No. " +
                           "(Ctrl+C) in RFID Cards";
                case Permission.CopyStudentInfo:
                    return "Copy Student Info in Student Groups by File: ID, name, gender, date of birth, phone, faculty, level and " +
                           "generation, for a Telegram message";
                case Permission.StudentDashboard:
                    return "The Dashboard tab: charts of the students by faculty, gender, degree, fee status, photos and printed cards";
                case Permission.ExportDashboard:
                    return "Export the numbers of every Dashboard chart as an Excel workbook, one sheet per chart";
                case Permission.TelegramReader:
                    return "The Telegram tab: read and search the group messages, find the students named in them, copy names";
                case Permission.Telegram:
                    return "Connect the bot, Bot Settings, the messages file, Create Topic, delete messages, Student Corrections, Messages and Photos";
                case Permission.MobileApp: return "Connect the Card Studio phone app";
                case Permission.Team:
                    return "App › Team…: create, join or leave the team of PCs that share print history, student tags and RFID cards";
                case Permission.CreateMembers:
                    return "App › Add Member…: create new Member accounts on this PC (not Admins; roles and deleting users stay with the administrator)";
                case Permission.ManageSettings:
                    return "All Settings, Folders, Backup & Restore and License";
                case Permission.ManageWorkspaces: return "Create, switch and delete data workspaces";
                default: return "";
            }
        }
    }

    /// <summary>A heading of the permission lists and the permissions under it (<see cref="PermissionInfo.Groups"/>).</summary>
    public sealed class PermissionGroup
    {
        public PermissionGroup(string title, params Permission[] items)
        {
            Title = title;
            Items = items;
        }

        public string Title { get; private set; }
        public Permission[] Items { get; private set; }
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

        /// <summary>
        /// True when this Member has permissions of their own (<see cref="Permissions"/>) instead of the Member Permissions
        /// every other Member shares. Ignored while the user is an Admin (Admins can do everything), and kept for when they
        /// are a Member again. Set in Card Studio Admin › Users &amp; Permissions… › Permissions….
        /// </summary>
        public bool OwnPermissions { get; set; }

        /// <summary>This user's own permissions, by <see cref="Permission"/> name; used only with <see cref="OwnPermissions"/>.</summary>
        [XmlArray("Permissions"), XmlArrayItem("Permission")]
        public List<string> Permissions { get; set; }

        public UserAccount()
        {
            Permissions = new List<string>();
        }

        // Written to users.xml only for users who have permissions of their own.
        public bool ShouldSerializeOwnPermissions() { return OwnPermissions; }
        public bool ShouldSerializePermissions() { return OwnPermissions; }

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
        /// Telegram); 6: the Card Preview tools did; 7: Print Setup did; 8: the RFID tab did; 9: the Student card did (before, everyone could use them);
        /// 10: Driver Setup did (before, it came with App Settings); 11: Check Printer did (before, everyone could use it);
        /// 12: Test Print did (before, it came with Print Setup); 13: Print Queue did (before, it came with Print Cards);
        /// 14: deleting the Print History did; 15: exporting it did (before, both came with Print History);
        /// 16: exporting the student list did (before, it came with the Student List and the Student Dashboard);
        /// 17: exporting the Dashboard's chart numbers did (before, it came with the Student Dashboard);
        /// 18: exporting the Photo Reports did; 19: Copy Full Info did; 20: Copy Student Info did;
        /// 21: Copy Phone did; 22: Copy Name did; 23: Copy NPIC-ID did;
        /// 24: Copy RFID did (before, the card's right-click menu let everyone copy them). The same additions are made to the
        /// permissions of users who have their own (<see cref="UserAccount.OwnPermissions"/>).
        /// </summary>
        public const int CurrentPermissionsVersion = 24;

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
            Upgrade(MemberPermissions, PermissionsVersion);
            foreach (UserAccount account in Accounts)
                if (account.OwnPermissions) Upgrade(account.Permissions, PermissionsVersion);
            PermissionsVersion = CurrentPermissionsVersion;
        }

        /// <summary>Adds to <paramref name="list"/> the permissions given since version <paramref name="from"/>.</summary>
        private static void Upgrade(List<string> list, int from)
        {
            Func<Permission, bool> has = p => Has(list, p);
            Action<Permission> add = p => { if (!has(p)) list.Add(p.ToString()); };
            if (from < 1) add(Permission.PrintHistory);   // Print History was open to everyone
            if (from < 2) add(Permission.Gallery);        // so was the Gallery
            if (from < 3) add(Permission.StudentList);    // and the Student List
            if (from < 4 && has(Permission.ViewReports)) add(Permission.StudentDashboard);   // the dashboard came with Reports
            if (from < 5 && has(Permission.Telegram)) add(Permission.TelegramReader);        // the reader came with Telegram
            if (from < 6) add(Permission.CardPreview);    // the preview tools were open to everyone
            if (from < 7) add(Permission.PrintSetup);     // so was the Print setup card
            if (from < 8) add(Permission.RfidTab);        // and its RFID tab
            if (from < 9) add(Permission.StudentCard);    // and the Student card
            if (from < 10 && has(Permission.ManageSettings)) add(Permission.DriverSetup);   // Driver Setup came with App Settings
            if (from < 11) add(Permission.CheckPrinter);  // Check Printer was open to everyone
            if (from < 12 && has(Permission.PrintSetup)) add(Permission.TestPrint);   // Test Print came with Print Setup
            if (from < 13 && has(Permission.PrintCards)) add(Permission.PrintQueue);  // Print Queue came with Print Cards
            if (from < 14 && has(Permission.PrintHistory)) add(Permission.DeletePrintHistory);   // deleting came with it
            if (from < 15 && has(Permission.PrintHistory)) add(Permission.ExportPrintHistory);   // and exporting
            if (from < 16 && (has(Permission.StudentList) || has(Permission.StudentDashboard)))
                add(Permission.ExportStudents);   // the Student List and the Dashboard could export the students
            if (from < 17 && has(Permission.StudentDashboard)) add(Permission.ExportDashboard);   // chart numbers came with it
            if (from < 18 && has(Permission.ViewReports)) add(Permission.ExportReports);   // the report export came with Reports
            if (from < 19 && has(Permission.ViewReports)) add(Permission.CopyFullInfo);    // and Copy Full Info
            if (from < 20 && has(Permission.ViewReports)) add(Permission.CopyStudentInfo); // and Copy Student Info
            if (from < 21) add(Permission.CopyPhone);     // the card's right-click Copy Phone was open to everyone
            if (from < 22) add(Permission.CopyName);      // and its Copy Name (English)
            if (from < 23) add(Permission.CopyNpicId);    // and its Copy NPIC-ID
            if (from < 24) add(Permission.CopyRfid);      // and Copy RFID (also the pill under each card)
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
                    foreach (UserAccount a in db.Accounts)
                        if (a.Permissions == null) a.Permissions = new List<string>();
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
            return Has(MemberPermissions, permission);
        }

        private static bool Has(List<string> list, Permission permission)
        {
            string name = permission.ToString();
            return list != null && list.Any(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Gives <paramref name="account"/> permissions of their own; null = back to the Member Permissions every Member
        /// shares (their own list is forgotten).
        /// </summary>
        public static void SetOwnPermissions(UserAccount account, IEnumerable<Permission> permissions)
        {
            account.OwnPermissions = permissions != null;
            account.Permissions = permissions == null
                ? new List<string>()
                : permissions.Distinct().Select(p => p.ToString()).ToList();
        }

        /// <summary>Everything <paramref name="account"/> may do now, in list order.</summary>
        public List<Permission> PermissionsOf(UserAccount account)
        {
            return PermissionInfo.Grantable.Where(p => Can(account, p)).ToList();
        }

        public void SetMemberPermissions(IEnumerable<Permission> permissions)
        {
            MemberPermissions = permissions.Distinct().Select(p => p.ToString()).ToList();
        }

        public bool Can(UserAccount account, Permission permission)
        {
            if (account == null || account.Disabled) return false;
            if (account.IsAdmin) return true;
            return account.OwnPermissions ? Has(account.Permissions, permission) : MemberHas(permission);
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
