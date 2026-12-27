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
            A("Remember password", "ចងចាំពាក្យសម្ងាត់");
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
            A("Reports", "របាយការណ៍");
            A("App Settings", "ការកំណត់កម្មវិធី");
            A("Import Students, CSV and Excel Files, Enroll Student, SQL Data Filter and SQL Scripts",
                "នាំចូលសិស្ស ឯកសារ CSV និង Excel ចុះឈ្មោះសិស្ស តម្រងទិន្នន័យ SQL និងស្គ្រីប SQL");
            A("Print Selected, Print Back, and printing from the phone app",
                "បោះពុម្ពដែលបានជ្រើស បោះពុម្ពខាងក្រោយ និងការបោះពុម្ពពីកម្មវិធីទូរស័ព្ទ");
            A("Print Queue: see the jobs waiting in Windows for the card printer, and cancel them",
                "ជួរបោះពុម្ព៖ មើលការងារដែលកំពុងរង់ចាំក្នុង Windows សម្រាប់ម៉ាស៊ីនបោះពុម្ពកាត ហើយបោះបង់វា");
            A("Photo Folder, Upload Photos, paste or drop photos, Google Drive / OneDrive, Remove Background, Edit Photo, Add Clothes",
                "ថតរូបថត ផ្ទុករូបថតឡើង បិទភ្ជាប់ ឬទម្លាក់រូបថត Google Drive / OneDrive លុបផ្ទៃខាងក្រោយ កែរូបថត បន្ថែមសម្លៀកបំពាក់");
            A("Card Template, Card Designer, Card Text and PDF Designer", "គំរូកាត អ្នករចនាកាត អត្ថបទកាត និងអ្នករចនា PDF");
            A("Student Tags, Tag Today's Prints and RFID Cards", "ស្លាកសិស្ស ដាក់ស្លាកលើការបោះពុម្ពថ្ងៃនេះ និងកាត RFID");
            A("Photo Reports, Student Groups by File and Card Stock (the Report menu)",
                "របាយការណ៍រូបថត ក្រុមនិស្សិតតាមឯកសារ និងស្តុកកាត (ម៉ឺនុយរបាយការណ៍)");
            // "Student Dashboard" (the title) is in Khmer.Reports.cs
            A("The Dashboard tab: charts of the students by faculty, gender, degree, fee status, photos and printed cards",
                "ផ្ទាំង Dashboard៖ គំនូសតាងនិស្សិតតាមមហាវិទ្យាល័យ ភេទ កម្រិតសិក្សា ស្ថានភាពបង់ថ្លៃ រូបថត និងកាតដែលបានបោះពុម្ព");
            // "Group Message Reader" (the title) is in Khmer.Telegram.cs
            A("The Telegram tab: read and search the group messages, find the students named in them, copy names",
                "ផ្ទាំង Telegram៖ អាន និងស្វែងរកសារក្រុម រកនិស្សិតដែលមានឈ្មោះក្នុងសារ និងចម្លងឈ្មោះ");
            A("Telegram Bot & Corrections", "Telegram Bot និងការកែតម្រូវ");
            A("Connect the bot, Bot Settings, the messages file, Create Topic, delete messages, Student Corrections, Messages and Photos",
                "ភ្ជាប់ Bot ការកំណត់ Bot ឯកសារសារ បង្កើតប្រធានបទ លុបសារ ការកែតម្រូវព័ត៌មាននិស្សិត សារ និងរូបថតពីនិស្សិត");
            A("● Disconnected — someone who manages the Telegram bot has to connect it",
                "● មិនបានភ្ជាប់ — អ្នកដែលគ្រប់គ្រង Telegram Bot ត្រូវភ្ជាប់វា");
            A("Connect the Card Studio phone app", "ភ្ជាប់កម្មវិធីទូរស័ព្ទ Card Studio");
            A("All Settings, Folders, Backup & Restore and License",
                "ការកំណត់ទាំងអស់ ថតឯកសារ បម្រុងទុក និងស្ដារ និងអាជ្ញាប័ណ្ណ");
            A("Driver Setup", "ការដំឡើង Driver");
            A("Test Print: print a calibration card on the card printer to tune the slot X / Y",
                "បោះពុម្ពសាកល្បង៖ បោះពុម្ពកាតក្រិតតាមខ្នាតលើម៉ាស៊ីនបោះពុម្ពកាត ដើម្បីកែតម្រូវ X / Y របស់រន្ធ");
            A("Check Printer: the page setup and any problem with the card printer (offline, error, stuck jobs, driver not set up)",
                "ពិនិត្យម៉ាស៊ីនបោះពុម្ព៖ ការកំណត់ទំព័រ និងបញ្ហាណាមួយរបស់ម៉ាស៊ីនបោះពុម្ពកាត (មិនភ្ជាប់ កំហុស ការងារជាប់គាំង driver មិនទាន់ដំឡើង)");
            A("Epson Driver Setup: choose the Epson card printer and save its paper source, paper type and quality",
                "ការដំឡើង Epson Driver៖ ជ្រើសម៉ាស៊ីនបោះពុម្ពកាត Epson ហើយរក្សាទុកប្រភពក្រដាស ប្រភេទក្រដាស និងគុណភាពរបស់វា");
            A("Create, switch and delete data workspaces", "បង្កើត ប្ដូរ និងលុបកន្លែងទិន្នន័យ");
            A("Print Setup", "ការកំណត់បោះពុម្ព");
            A("Choose the card printer and the tray: slot positions, cards per load, card orientation " +
              "and rotation (without it the Print setup card is view only)",
                "ជ្រើសម៉ាស៊ីនបោះពុម្ពកាត និងថាស៖ ទីតាំងរន្ធ ចំនួនកាតក្នុងមួយដង ទិសកាត និងការបង្វិល " +
                "(បើគ្មានសិទ្ធិនេះ ផ្ទាំងការកំណត់បោះពុម្ពគ្រាន់តែអាចមើលបាន)");
            A("RFID Tab", "ផ្ទាំង RFID");
            A("The RFID tab: save the printed card's chip number for the student (Upload) and choose the RFID file (Change…)",
                "ផ្ទាំង RFID៖ រក្សាទុកលេខឈីបរបស់កាតដែលបានបោះពុម្ពសម្រាប់និស្សិត (Upload) និងជ្រើសឯកសារ RFID (Change…)");
            // After printing without the RFID Tab permission (MainForm.cs › PrintSelected)
            A("Done: {0} card(s), {1} side.", "រួចរាល់៖ កាត {0} ផ្នែក{1}។");
            // Print setup card without the permission (MainForm.cs)
            A("View only", "មើលប៉ុណ្ណោះ");
            A("You can see the printer and tray setup but not change it. Ask the administrator for the Print Setup permission.",
                "អ្នកអាចមើលការកំណត់ម៉ាស៊ីនបោះពុម្ព និងថាសបាន ប៉ុន្តែមិនអាចប្ដូរបានទេ។ សូមស្នើសិទ្ធិ Print Setup ពីអ្នកគ្រប់គ្រង។");
            // "Print History" and "Gallery" (the titles) are in Khmer.Main.cs, "Student List" in Khmer.Reports.cs,
            // "Card Preview" in Khmer.Cards.cs
            A("Enlarge / Full Screen, 3D View, Preview & PDF and Copy Card Image (the cards on the main window show anyway)",
                "ពង្រីក / ពេញអេក្រង់ ទិដ្ឋភាព 3D មើលជាមុន និង PDF និងចម្លងរូបភាពកាត (កាតនៅលើផ្ទាំងមេនៅតែបង្ហាញ)");
            A("The Students tab and All Students: every loaded student as a list, to search, sort and filter",
                "ផ្ទាំង Students និង All Students៖ និស្សិតដែលបានផ្ទុកទាំងអស់ជាបញ្ជី ដើម្បីស្វែងរក តម្រៀប និងត្រង");
            A("Export Student List", "នាំចេញបញ្ជីនិស្សិត");
            A("Export Dashboard", "នាំចេញ Dashboard");
            A("Export Reports", "នាំចេញរបាយការណ៍");
            // "Copy Full Info", "Copy Student Info" and "Copy Phone" (the titles) are in Khmer.Reports.cs
            A("Copy the phone numbers: Phone and Phone · Name · ID in Student Groups by File, Ctrl+C in its table, " +
              "and Copy Phone on the card's right-click menu",
                "ចម្លងលេខទូរស័ព្ទ៖ ទូរស័ព្ទ និង ទូរស័ព្ទ · ឈ្មោះ · អត្តលេខ ក្នុងក្រុមនិស្សិតតាមឯកសារ Ctrl+C ក្នុងតារាងរបស់វា " +
                "និង ចម្លងលេខទូរស័ព្ទ ក្នុងម៉ឺនុយចុចស្ដាំលើកាត");
            // "Copy Name" (the title) is in Khmer.Telegram.cs, "Copy NPIC-ID" in Khmer.Reports.cs
            A("Copy the RFID card numbers: Copy RFID under a card and on its right-click menu, and Copy Card No. " +
              "(Ctrl+C) in RFID Cards",
                "ចម្លងលេខកាត RFID៖ ចម្លង RFID នៅក្រោមកាត និងក្នុងម៉ឺនុយចុចស្ដាំរបស់វា និង ចម្លងលេខកាត (Ctrl+C) " +
                "ក្នុងកាត RFID");
            A("Copy the NPIC-IDs: NPIC-ID and Phone · Name · ID in Student Groups by File, Ctrl+C in its table, " +
              "and Copy NPIC-ID on the card's right-click menu",
                "ចម្លងអត្តលេខ NPIC៖ អត្តលេខ និង ទូរស័ព្ទ · ឈ្មោះ · អត្តលេខ ក្នុងក្រុមនិស្សិតតាមឯកសារ Ctrl+C ក្នុងតារាងរបស់វា " +
                "និង ចម្លងអត្តលេខ ក្នុងម៉ឺនុយចុចស្ដាំលើកាត");
            A("Copy the English names: Name (English) and Phone · Name · ID in Student Groups by File, Ctrl+C in its " +
              "table, and Copy Name (English) on the card's right-click menu",
                "ចម្លងឈ្មោះជាភាសាអង់គ្លេស៖ ឈ្មោះ (អង់គ្លេស) និង ទូរស័ព្ទ · ឈ្មោះ · អត្តលេខ ក្នុងក្រុមនិស្សិតតាមឯកសារ Ctrl+C ក្នុង" +
                "តារាងរបស់វា និង ចម្លងឈ្មោះ (អង់គ្លេស) ក្នុងម៉ឺនុយចុចស្ដាំលើកាត");
            A("Copy Student Info in Student Groups by File: ID, name, gender, date of birth, phone, faculty, level and " +
              "generation, for a Telegram message",
                "ចម្លងព័ត៌មាននិស្សិតក្នុងក្រុមនិស្សិតតាមឯកសារ៖ អត្តលេខ ឈ្មោះ ភេទ ថ្ងៃខែឆ្នាំកំណើត ទូរស័ព្ទ មហាវិទ្យាល័យ កម្រិត និង" +
                "ជំនាន់ សម្រាប់សារ Telegram");
            A("Copy Full Info in Student Groups by File: every Excel column, RFID card, photo, checks and note of the students",
                "ចម្លងព័ត៌មានពេញក្នុងក្រុមនិស្សិតតាមឯកសារ៖ ជួរឈរ Excel ទាំងអស់ កាត RFID រូបថត ការពិនិត្យ និងកំណត់ចំណាំរបស់និស្សិត");
            A("Export to Excel… in the Photo Reports: the summary and the students with and without a photo",
                "នាំចេញទៅ Excel… ក្នុងរបាយការណ៍រូបថត៖ សេចក្ដីសង្ខេប និងនិស្សិតដែលមាន និងគ្មានរូបថត");
            A("Export the numbers of every Dashboard chart as an Excel workbook, one sheet per chart",
                "នាំចេញលេខនៃគំនូសតាង Dashboard នីមួយៗជាឯកសារ Excel មួយសន្លឹកក្នុងមួយគំនូសតាង");
            A("Export the students shown as Excel, CSV or the student list with RFID, or copy them to the clipboard " +
              "(Student List and Student Dashboard)",
                "នាំចេញនិស្សិតដែលកំពុងបង្ហាញជា Excel, CSV ឬបញ្ជីនិស្សិតជាមួយ RFID ឬចម្លងទៅក្ដារតម្បៀតខ្ទាស់ " +
                "(បញ្ជីនិស្សិត និង Dashboard និស្សិត)");
            A("Student Card", "កាតព័ត៌មាននិស្សិត");
            A("The Student card: the selected student's ID, names, date of birth, faculty, level, print status and tags",
                "កាតព័ត៌មាននិស្សិត៖ អត្តលេខ ឈ្មោះ ថ្ងៃខែឆ្នាំកំណើត មហាវិទ្យាល័យ កម្រិត ស្ថានភាពបោះពុម្ព និងស្លាករបស់និស្សិតដែលបានជ្រើស");
            // Student card without the permission (MainForm.cs › UpdateStudentInfo)
            A("The student's details are hidden.", "ព័ត៌មានលម្អិតរបស់និស្សិតត្រូវបានលាក់។");
            A("Ask the administrator for the Student Card permission to see them.",
                "សូមស្នើសិទ្ធិ Student Card ពីអ្នកគ្រប់គ្រង ដើម្បីមើលវា។");
            A("Open the Gallery: photos, details and print status of every loaded student",
                "បើកវិចិត្រសាល៖ រូបថត ព័ត៌មានលម្អិត និងស្ថានភាពបោះពុម្ពរបស់និស្សិតដែលបានផ្ទុកទាំងអស់");
            A("Open the Print History: every card printed, by whom and when, to search and filter",
                "បើកប្រវត្តិបោះពុម្ព៖ កាតនីមួយៗដែលបានបោះពុម្ព ដោយនរណា និងពេលណា ដើម្បីស្វែងរក និងត្រង");
            A("Export Print History", "នាំចេញប្រវត្តិបោះពុម្ព");
            A("Export CSV… in the Print History: save the rows shown as a CSV file for Excel",
                "នាំចេញ CSV… ក្នុងប្រវត្តិបោះពុម្ព៖ រក្សាទុកជួរដែលកំពុងបង្ហាញជាឯកសារ CSV សម្រាប់ Excel");
            A("Delete Print History", "លុបប្រវត្តិបោះពុម្ព");
            A("Delete entries from the Print History (Delete Selected, Clear History…); the printed cards are not affected",
                "លុបកំណត់ត្រាចេញពីប្រវត្តិបោះពុម្ព (លុបដែលបានជ្រើស សម្អាតប្រវត្តិ…) កាតដែលបានបោះពុម្ពមិនរងផលប៉ះពាល់ទេ");

            A("Create Members", "បង្កើត Member");
            A("App › Add Member…: create new Member accounts on this PC (not Admins; roles and deleting users stay with the administrator)",
                "កម្មវិធី › បន្ថែម Member…៖ បង្កើតគណនី Member ថ្មីនៅលើកុំព្យូទ័រនេះ (មិនមែន Admin ទេ ការប្ដូរតួនាទី និងការលុបអ្នកប្រើនៅតែជាសិទ្ធិរបស់អ្នកគ្រប់គ្រង)");
            // App › Add Member… (AddMemberForm.cs, MainForm.Roles.cs)
            A("Add Member…", "បន្ថែម Member…");
            A("Add Member", "បន្ថែម Member");
            A("Create a Member account that can sign in to Card Studio on this PC",
                "បង្កើតគណនី Member ដែលអាចចូលប្រើ Card Studio នៅលើកុំព្យូទ័រនេះ");
            A("A new Member who can sign in to Card Studio on this PC", "Member ថ្មីដែលអាចចូលប្រើ Card Studio នៅលើកុំព្យូទ័រនេះ");
            A("The new user is a Member: they can do what Member Permissions allow.",
                "អ្នកប្រើថ្មីជា Member៖ ពួកគេអាចធ្វើអ្វីដែលសិទ្ធិ Member អនុញ្ញាត។");
            A("The new user could not be saved:", "មិនអាចរក្សាទុកអ្នកប្រើថ្មីបានទេ៖");
            A("You do not have every Member permission, so the new user gets only the ones you have too. " +
              "The administrator can change them in Card Studio Admin.",
                "អ្នកមិនមានសិទ្ធិ Member គ្រប់យ៉ាងទេ ដូច្នេះអ្នកប្រើថ្មីទទួលបានតែសិទ្ធិដែលអ្នកមានប៉ុណ្ណោះ។ " +
                "អ្នកគ្រប់គ្រងអាចប្ដូរវាបាននៅក្នុង Card Studio Admin។");
            A("Member {0} ({1}) added. They can sign in now.", "បានបន្ថែម Member {0} ({1})។ ពួកគេអាចចូលប្រើបានឥឡូវនេះ។");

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
            A("Ask the administrator to allow it for you in Card Studio Admin › Users & Permissions….",
                "សូមស្នើអ្នកគ្រប់គ្រងឱ្យអនុញ្ញាតវាសម្រាប់អ្នក នៅក្នុង Card Studio Admin › អ្នកប្រើ និងសិទ្ធិ…។");
            A("Permission Required", "ត្រូវការសិទ្ធិ");
            A("Your password is changed.", "ពាក្យសម្ងាត់របស់អ្នកត្រូវបានប្ដូរ។");
            A("Sign out of Card Studio?", "ចាកចេញពី Card Studio ឬ?");
            A("The app closes and opens the Sign In window again. Your settings are saved.",
                "កម្មវិធីនឹងបិទ ហើយបើកផ្ទាំងចូលប្រើម្ដងទៀត។ ការកំណត់របស់អ្នកត្រូវបានរក្សាទុក។");
            A("A print asked for by {0} was not sent: {1} does not have permission to print cards.",
                "ការបោះពុម្ពដែលស្នើដោយ {0} មិនត្រូវបានផ្ញើទេ៖ {1} មិនមានសិទ្ធិបោះពុម្ពកាតទេ។");

            // Changes made from Card Studio Admin (MainForm.Admin.cs)
            A("The administrator made you {0}. The menus of your new role are shown now.",
                "អ្នកគ្រប់គ្រងបានប្ដូរអ្នកឱ្យទៅជា {0}។ ម៉ឺនុយនៃតួនាទីថ្មីរបស់អ្នកត្រូវបានបង្ហាញឥឡូវនេះ។");
            A("The administrator changed the users or the Member permissions. The menus are updated.",
                "អ្នកគ្រប់គ្រងបានប្ដូរអ្នកប្រើ ឬសិទ្ធិរបស់ Member។ ម៉ឺនុយត្រូវបានធ្វើបច្ចុប្បន្នភាពហើយ។");
            A("The administrator has disabled or deleted your account. Card Studio signs out now.",
                "អ្នកគ្រប់គ្រងបានបិទ ឬលុបគណនីរបស់អ្នក។ Card Studio នឹងចាកចេញឥឡូវនេះ។");
        }
    }
}
