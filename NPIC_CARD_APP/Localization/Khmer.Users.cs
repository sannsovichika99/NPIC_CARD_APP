namespace NPIC_CARD_APP
{
    // Sign In / Create Administrator, Change Password, and the "permission required" messages of the main window
    // (LoginForm.cs, ChangePasswordForm.cs, MainForm.Roles.cs, MainForm.Admin.cs, Services\UserAccounts.cs). Users, roles and
    // Member permissions are managed in Card Studio Admin (ADMIN_CARD), which is English only.
    internal static partial class KhmerStrings
    {
        private static void Users()
        {
            // Sign In / Create Administrator
            A("Sign In", "ចូលប្រើ");
            A("Create Administrator", "បង្កើតអ្នកគ្រប់គ្រង");
            A("First start: create the account that manages Card Studio", "ការចាប់ផ្ដើមដំបូង៖ បង្កើតគណនីដែលគ្រប់គ្រង Card Studio");
            A("Card Studio · ID Card Printer", "Card Studio · ម៉ាស៊ីនបោះពុម្ពកាត");
            A("This administrator can do everything in Card Studio. More users, their roles and what Members may do " +
              "are managed in Card Studio Admin (Users & Permissions…), which can also reset a forgotten password.",
                "អ្នកគ្រប់គ្រងនេះអាចធ្វើបានគ្រប់យ៉ាងនៅក្នុង Card Studio។ អ្នកប្រើបន្ថែម តួនាទីរបស់ពួកគេ និងអ្វីដែល Member អាចធ្វើបាន " +
                "ត្រូវបានគ្រប់គ្រងនៅក្នុង Card Studio Admin (អ្នកប្រើ និងសិទ្ធិ…) ដែលក៏អាចកំណត់ពាក្យសម្ងាត់ដែលភ្លេចឡើងវិញបានដែរ។");
            A("FULL NAME", "ឈ្មោះពេញ");
            A("USER NAME", "ឈ្មោះអ្នកប្រើ");
            A("PASSWORD", "ពាក្យសម្ងាត់");
            A("CONFIRM PASSWORD", "បញ្ជាក់ពាក្យសម្ងាត់");
            A("Create & Sign In", "បង្កើត និងចូលប្រើ");
            A("Card Studio cannot open until the file is fixed or restored from a backup.",
                "Card Studio មិនអាចបើកបានទេ រហូតដល់ឯកសារនេះត្រូវបានជួសជុល ឬស្ដារពីការបម្រុងទុក។");
            A("Enter your user name.", "សូមបញ្ចូលឈ្មោះអ្នកប្រើរបស់អ្នក។");
            A("Too many wrong passwords. Try again in {0} seconds.", "ពាក្យសម្ងាត់ខុសច្រើនដងពេក។ សូមព្យាយាមម្ដងទៀតក្នុងរយៈពេល {0} វិនាទី។");
            A("The account could not be saved:", "មិនអាចរក្សាទុកគណនីបានទេ៖");

            // Checks (Services\UserAccounts.cs)
            A("The user list {0} cannot be read:", "មិនអាចអានបញ្ជីអ្នកប្រើ {0} បានទេ៖");
            A("There must always be at least one active administrator. Make another user an administrator first.",
                "ត្រូវតែមានអ្នកគ្រប់គ្រងសកម្មយ៉ាងហោចណាស់ម្នាក់ជានិច្ច។ សូមធ្វើឱ្យអ្នកប្រើម្នាក់ទៀតជាអ្នកគ្រប់គ្រងជាមុនសិន។");
            A("Enter a user name.", "សូមបញ្ចូលឈ្មោះអ្នកប្រើ។");
            A("A user name has 3 to 32 letters (a–z), digits, dots, dashes or underscores, and starts with a letter or digit.",
                "ឈ្មោះអ្នកប្រើមានពី 3 ដល់ 32 តួ ជាអក្សរ (a–z) លេខ ចំណុច សញ្ញាដក ឬសញ្ញាគូសក្រោម ហើយចាប់ផ្ដើមដោយអក្សរ ឬលេខ។");
            A("The user name \"{0}\" is taken already.", "ឈ្មោះអ្នកប្រើ \"{0}\" មានគេប្រើរួចហើយ។");
            A("Enter a password.", "សូមបញ្ចូលពាក្យសម្ងាត់។");
            A("The password needs at least {0} characters.", "ពាក្យសម្ងាត់ត្រូវមានយ៉ាងហោចណាស់ {0} តួ។");
            A("The two passwords are not the same.", "ពាក្យសម្ងាត់ទាំងពីរមិនដូចគ្នាទេ។");
            A("The user name or password is wrong.", "ឈ្មោះអ្នកប្រើ ឬពាក្យសម្ងាត់មិនត្រឹមត្រូវ។");
            A("This account is disabled. Ask an administrator to enable it.", "គណនីនេះត្រូវបានបិទ។ សូមស្នើអ្នកគ្រប់គ្រងឱ្យបើកវាវិញ។");

            // Permissions
            A("Import & Edit Student Data", "នាំចូល និងកែទិន្នន័យសិស្ស");
            A("Print Cards", "បោះពុម្ពកាត");
            A("Upload & Edit Photos", "ផ្ទុកឡើង និងកែរូបថត");
            A("Design Cards", "រចនាកាត");
            A("Student Tags & RFID Cards", "ស្លាកសិស្ស និងកាត RFID");
            A("Reports & Dashboard", "របាយការណ៍ និងផ្ទាំងសង្ខេប");
            A("App Settings", "ការកំណត់កម្មវិធី");
            A("Import Students, CSV and Excel Files, Enroll Student, SQL Data Filter and SQL Scripts",
                "នាំចូលសិស្ស ឯកសារ CSV និង Excel ចុះឈ្មោះសិស្ស តម្រងទិន្នន័យ SQL និងស្គ្រីប SQL");
            A("Print Selected, Print Back, Print Queue, and printing from the phone app",
                "បោះពុម្ពដែលបានជ្រើស បោះពុម្ពខាងក្រោយ ជួរបោះពុម្ព និងការបោះពុម្ពពីកម្មវិធីទូរស័ព្ទ");
            A("Photo Folder, Upload Photos, paste or drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Add Clothes",
                "ថតរូបថត ផ្ទុករូបថតឡើង បិទភ្ជាប់ ឬទម្លាក់រូបថត Google Drive / OneDrive លុបផ្ទៃខាងក្រោយ កែរូបថត បន្ថែមសម្លៀកបំពាក់");
            A("Card Template, Card Designer, Card Text and PDF Designer", "គំរូកាត អ្នករចនាកាត អត្ថបទកាត និងអ្នករចនា PDF");
            A("Student Tags, Tag Today's Prints and RFID Cards", "ស្លាកសិស្ស ដាក់ស្លាកលើការបោះពុម្ពថ្ងៃនេះ និងកាត RFID");
            A("The Report menu and the Student Dashboard", "ម៉ឺនុយរបាយការណ៍ និងផ្ទាំងសង្ខេបសិស្ស");
            A("The Telegram menu, the Group Message Reader and the Telegram Bot settings",
                "ម៉ឺនុយ Telegram កម្មវិធីអានសារក្រុម និងការកំណត់ Telegram Bot");
            A("Connect the Card Studio phone app", "ភ្ជាប់កម្មវិធីទូរស័ព្ទ Card Studio");
            A("All Settings, Folders, Backup & Restore, Epson Driver Setup and License",
                "ការកំណត់ទាំងអស់ ថតឯកសារ បម្រុងទុក និងស្ដារ ការដំឡើង Epson Driver និងអាជ្ញាប័ណ្ណ");
            A("Create, switch and delete data workspaces", "បង្កើត ប្ដូរ និងលុបកន្លែងទិន្នន័យ");

            A("Admin", "Admin");
            A("Member", "Member");

            // Change Password
            A("Change Password", "ប្ដូរពាក្យសម្ងាត់");
            A("CURRENT PASSWORD", "ពាក្យសម្ងាត់បច្ចុប្បន្ន");
            A("NEW PASSWORD", "ពាក្យសម្ងាត់ថ្មី");
            A("CONFIRM NEW PASSWORD", "បញ្ជាក់ពាក្យសម្ងាត់ថ្មី");
            A("The current password is wrong.", "ពាក្យសម្ងាត់បច្ចុប្បន្នមិនត្រឹមត្រូវ។");
            A("The new password could not be saved:", "មិនអាចរក្សាទុកពាក្យសម្ងាត់ថ្មីបានទេ៖");

            // Main window (MainForm.Roles.cs)
            A("Change Password…", "ប្ដូរពាក្យសម្ងាត់…");
            A("Change the password you sign in with", "ប្ដូរពាក្យសម្ងាត់ដែលអ្នកប្រើដើម្បីចូល");
            A("Close Card Studio and open the Sign In window, for another user to sign in",
                "បិទ Card Studio ហើយបើកផ្ទាំងចូលប្រើ សម្រាប់អ្នកប្រើម្នាក់ទៀតចូល");
            A("Signed in as {0} ({1}) · {2}", "បានចូលប្រើជា {0} ({1}) · {2}");
            A("You are signed in as {0} ({1}).", "អ្នកបានចូលប្រើជា {0} ({1})។");
            A("You do not have permission for {0}.", "អ្នកមិនមានសិទ្ធិសម្រាប់ {0} ទេ។");
            A("Ask the administrator to allow it for Members in Card Studio Admin › Users & Permissions….",
                "សូមស្នើអ្នកគ្រប់គ្រងឱ្យអនុញ្ញាតវាសម្រាប់ Member នៅក្នុង Card Studio Admin › អ្នកប្រើ និងសិទ្ធិ…។");
            A("Permission Required", "ត្រូវការសិទ្ធិ");
            A("Your password is changed.", "ពាក្យសម្ងាត់របស់អ្នកត្រូវបានប្ដូរ។");
            A("Sign out of Card Studio?", "ចាកចេញពី Card Studio ឬ?");
            A("The app closes and opens the Sign In window again. Your settings are saved.",
                "កម្មវិធីនឹងបិទ ហើយបើកផ្ទាំងចូលប្រើម្ដងទៀត។ ការកំណត់របស់អ្នកត្រូវបានរក្សាទុក។");
            A("A print asked for by {0} was not sent: {1} does not have permission to print cards.",
                "ការបោះពុម្ពដែលស្នើដោយ {0} មិនត្រូវបានផ្ញើទេ៖ {1} មិនមានសិទ្ធិបោះពុម្ពកាតទេ។");

            // Changes made from Card Studio Admin (MainForm.Admin.cs)
            A("The administrator made you {0}. Sign out and in again to see the menus of your new role.",
                "អ្នកគ្រប់គ្រងបានប្ដូរអ្នកឱ្យទៅជា {0}។ សូមចាកចេញ ហើយចូលប្រើម្ដងទៀត ដើម្បីមើលម៉ឺនុយនៃតួនាទីថ្មីរបស់អ្នក។");
            A("The administrator changed the users or the Member permissions. They apply now; " +
              "sign out and in again to update the menus.",
                "អ្នកគ្រប់គ្រងបានប្ដូរអ្នកប្រើ ឬសិទ្ធិរបស់ Member។ ការប្ដូរនេះមានប្រសិទ្ធភាពភ្លាមៗ " +
                "សូមចាកចេញ ហើយចូលប្រើម្ដងទៀត ដើម្បីធ្វើបច្ចុប្បន្នភាពម៉ឺនុយ។");
            A("The administrator has disabled or deleted your account. Card Studio signs out now.",
                "អ្នកគ្រប់គ្រងបានបិទ ឬលុបគណនីរបស់អ្នក។ Card Studio នឹងចាកចេញឥឡូវនេះ។");
        }
    }
}
