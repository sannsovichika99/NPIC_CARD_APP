namespace NPIC_CARD_APP
{
    // Team… window (TeamForm.cs), its status bar label and print warning (MainForm.Team.cs), and Services\Team*.cs.
    internal static partial class KhmerStrings
    {
        private static void Team()
        {
            // ---- Menu, permission ----
            A("Team…", "ក្រុម…");
            A("Team", "ក្រុម");
            A("Share print history, student tags and RFID cards with Card Studio on other PCs of this network",
                "ចែករំលែកប្រវត្តិបោះពុម្ព ស្លាកនិស្សិត និងកាត RFID ជាមួយ Card Studio លើកុំព្យូទ័រផ្សេងក្នុងបណ្ដាញនេះ");
            A("Share print history, student tags and RFID cards with other PCs on the same network",
                "ចែករំលែកប្រវត្តិបោះពុម្ព ស្លាកនិស្សិត និងកាត RFID ជាមួយកុំព្យូទ័រផ្សេងក្នុងបណ្ដាញតែមួយ");
            A("App › Team…: create, join or leave the team of PCs that share print history, student tags and RFID cards",
                "App › ក្រុម…៖ បង្កើត ចូលរួម ឬចាកចេញពីក្រុមកុំព្យូទ័រដែលចែករំលែកប្រវត្តិបោះពុម្ព ស្លាកនិស្សិត និងកាត RFID");

            // ---- Create or join ----
            A("Join a team", "ចូលរួមក្រុម");
            A("Choose the team, then type the team code shown on the host PC (App › Team…).",
                "ជ្រើសរើសក្រុម រួចវាយលេខកូដក្រុមដែលបង្ហាញលើកុំព្យូទ័រមេ (App › ក្រុម…)។");
            A("Host PC", "កុំព្យូទ័រមេ");
            A("Search Again", "ស្វែងរកម្ដងទៀត");
            A("Searching…", "កំពុងស្វែងរក…");
            A("No team found. You can type the address.", "រកមិនឃើញក្រុមទេ។ អ្នកអាចវាយអាសយដ្ឋាន។");
            A("Address of the host PC", "អាសយដ្ឋានកុំព្យូទ័រមេ");
            A("Team code", "លេខកូដក្រុម");
            A("Join Team", "ចូលរួមក្រុម");
            A("Joining…", "កំពុងចូលរួម…");
            A("Create a team", "បង្កើតក្រុម");
            A("This PC becomes the host. The other PCs join it with the team code, and sync while Card Studio is open here.",
                "កុំព្យូទ័រនេះក្លាយជាមេ។ កុំព្យូទ័រផ្សេងចូលរួមដោយលេខកូដក្រុម ហើយធ្វើសមកាលកម្មនៅពេល Card Studio បើកនៅទីនេះ។");
            A("Team name", "ឈ្មោះក្រុម");
            A("Create Team", "បង្កើតក្រុម");
            A("What the team shares", "អ្វីដែលក្រុមចែករំលែក");
            A("Print history, student tags with the tag list, and RFID cards with their history (lost cards are blocked on every PC).",
                "ប្រវត្តិបោះពុម្ព ស្លាកនិស្សិតព្រមទាំងបញ្ជីស្លាក និងកាត RFID ព្រមទាំងប្រវត្តិ (កាតបាត់ត្រូវបានបិទលើគ្រប់កុំព្យូទ័រ)។");
            A("Student photos: the other PCs download them from the host PC with Team Photos…, when they choose to.",
                "រូបថតនិស្សិត៖ កុំព្យូទ័រផ្សេងទាញយកពីកុំព្យូទ័រមេដោយ រូបថតក្រុម… នៅពេលពួកគេជ្រើសរើស។");
            A("Not shared: student lists, card designs, settings and users.",
                "មិនចែករំលែក៖ បញ្ជីនិស្សិត រចនាប័ទ្មកាត ការកំណត់ និងអ្នកប្រើ។");
            A("When two PCs change the same thing, the newest change is kept. Print history deleted on one PC stays on the others.",
                "ពេលកុំព្យូទ័រពីរកែរបស់តែមួយ ការកែថ្មីបំផុតត្រូវបានរក្សាទុក។ ប្រវត្តិបោះពុម្ពដែលលុបលើកុំព្យូទ័រមួយ នៅតែមានលើកុំព្យូទ័រផ្សេង។");
            A("Choose a team in the list, or type the address of the host PC.", "ជ្រើសរើសក្រុមក្នុងបញ្ជី ឬវាយអាសយដ្ឋានកុំព្យូទ័រមេ។");
            A("A team code has 10 letters and digits, like K7QMP-4XWRT.", "លេខកូដក្រុមមានអក្សរ និងលេខ 10 តួ ដូចជា K7QMP-4XWRT។");
            A("Join the team \"{0}\"?", "ចូលរួមក្រុម \"{0}\"?");
            A("The print history, student tags and RFID cards of this PC and of the team are put together on every PC. " +
              "This cannot be undone: make a backup first if you may need to go back.",
                "ប្រវត្តិបោះពុម្ព ស្លាកនិស្សិត និងកាត RFID របស់កុំព្យូទ័រនេះ និងរបស់ក្រុម ត្រូវបានបញ្ចូលគ្នាលើគ្រប់កុំព្យូទ័រ។ " +
                "មិនអាចត្រឡប់វិញបានទេ៖ សូមបម្រុងទុកជាមុន ប្រសិនបើអ្នកអាចត្រូវការត្រឡប់ទៅដើម។");

            // ---- In a team ----
            A("This PC is the host", "កុំព្យូទ័រនេះជាមេ");
            A("Connected", "បានភ្ជាប់");
            A("This PC goes on working, and syncs when the host is back.",
                "កុំព្យូទ័រនេះបន្តដំណើរការ ហើយធ្វើសមកាលកម្មពេលកុំព្យូទ័រមេត្រឡប់មកវិញ។");
            A("On the other PC: App › Team… › Join a team, then type this code. Give it only to staff.",
                "លើកុំព្យូទ័រផ្សេង៖ App › ក្រុម… › ចូលរួមក្រុម រួចវាយលេខកូដនេះ។ ផ្ដល់វាតែដល់បុគ្គលិកប៉ុណ្ណោះ។");
            A("Last sync", "សមកាលកម្មចុងក្រោយ");
            A("Not yet", "មិនទាន់មាន");
            A("PCs in the team", "កុំព្យូទ័រក្នុងក្រុម");
            A("PC", "កុំព្យូទ័រ");
            A("Online", "លើបណ្ដាញ");
            A("Offline since {0}", "ក្រៅបណ្ដាញតាំងពី {0}");
            A("Host", "មេ");
            A("Host, this PC", "មេ, កុំព្យូទ័រនេះ");
            A("This PC", "កុំព្យូទ័រនេះ");
            A("New Team Code", "លេខកូដក្រុមថ្មី");
            A("Remove PC", "ដកកុំព្យូទ័រចេញ");
            A("End Team", "បញ្ចប់ក្រុម");
            A("Leave Team", "ចាកចេញពីក្រុម");
            A("Sync Now", "ធ្វើសមកាលកម្មឥឡូវ");
            A("Make a new team code?", "បង្កើតលេខកូដក្រុមថ្មី?");
            A("Every other PC must leave the team and join it again with the new code. Use this when the code was shared by mistake.",
                "កុំព្យូទ័រផ្សេងទាំងអស់ត្រូវចាកចេញពីក្រុម ហើយចូលរួមម្ដងទៀតដោយលេខកូដថ្មី។ ប្រើវានៅពេលលេខកូដត្រូវបានចែកដោយច្រឡំ។");
            A("Remove {0} from the team?", "ដក {0} ចេញពីក្រុម?");
            A("It keeps the data it has, and no longer syncs. To keep it from joining again, also make a new team code.",
                "វារក្សាទិន្នន័យដែលមាន ហើយលែងធ្វើសមកាលកម្ម។ ដើម្បីកុំឱ្យវាចូលរួមម្ដងទៀត សូមបង្កើតលេខកូដក្រុមថ្មីផង។");
            A("End the team?", "បញ្ចប់ក្រុម?");
            A("The other PCs stop syncing. Every PC keeps the data it has.",
                "កុំព្យូទ័រផ្សេងឈប់ធ្វើសមកាលកម្ម។ គ្រប់កុំព្យូទ័ររក្សាទិន្នន័យដែលមាន។");
            A("Leave the team?", "ចាកចេញពីក្រុម?");
            A("This PC stops syncing and keeps the data it has.", "កុំព្យូទ័រនេះឈប់ធ្វើសមកាលកម្ម ហើយរក្សាទិន្នន័យដែលមាន។");
            A("Windows Firewall now lets PCs on private networks reach the team on port {0}.",
                "ឥឡូវ Windows Firewall អនុញ្ញាតឱ្យកុំព្យូទ័រក្នុងបណ្ដាញឯកជនភ្ជាប់ទៅក្រុមតាមច្រក {0}។");

            // ---- Activity and problems ----
            A("Joined the team", "បានចូលរួមក្រុម");
            A("Removed from the team", "បានដកចេញពីក្រុម");
            A("New team code: the other PCs must join again with it", "លេខកូដក្រុមថ្មី៖ កុំព្យូទ័រផ្សេងត្រូវចូលរួមម្ដងទៀតដោយលេខកូដនេះ");
            A("Refused: wrong team code", "បានបដិសេធ៖ លេខកូដក្រុមខុស");
            A("Refused for 1 minute: too many wrong team codes", "បានបដិសេធ 1 នាទី៖ លេខកូដក្រុមខុសច្រើនដងពេក");
            A("{0} printed card side(s)", "ផ្នែកកាតដែលបានបោះពុម្ព {0}");
            A("{0} RFID card(s)", "កាត RFID {0}");
            A("{0} tag change(s)", "ការកែស្លាក {0}");
            A("The changes could not be saved: {0}", "មិនអាចរក្សាទុកការកែបានទេ៖ {0}");
            A("{0} could not save the changes: {1}", "{0} មិនអាចរក្សាទុកការកែបានទេ៖ {1}");
            A("RFID card {0} was saved for {1} and for {2}. It was kept for {2}, where it was saved last.",
                "កាត RFID {0} ត្រូវបានរក្សាទុកសម្រាប់ {1} និង {2}។ វាត្រូវបានទុកឱ្យ {2} ដែលបានរក្សាទុកចុងក្រោយ។");
            A("The folder of the RFID file is not available: {0}", "ថតនៃឯកសារ RFID មិនអាចប្រើបានទេ៖ {0}");
            A("There is no Card Studio team at this address.", "គ្មានក្រុម Card Studio នៅអាសយដ្ឋាននេះទេ។");
            A("The team code is not right.", "លេខកូដក្រុមមិនត្រឹមត្រូវទេ។");
            A("The team code cannot be read on this PC. Leave the team, then join it again.",
                "មិនអាចអានលេខកូដក្រុមលើកុំព្យូទ័រនេះបានទេ។ សូមចាកចេញពីក្រុម រួចចូលរួមម្ដងទៀត។");
            A("The team could not start on port {0}: {1}", "ក្រុមមិនអាចចាប់ផ្ដើមលើច្រក {0} បានទេ៖ {1}");
            A("The connection to {0} was lost.", "ការភ្ជាប់ទៅ {0} ត្រូវបានដាច់។");
            A("The host PC does not answer at {0}. Check that Card Studio is open there and that Windows Firewall allows it.",
                "កុំព្យូទ័រមេមិនឆ្លើយតបនៅ {0} ទេ។ សូមពិនិត្យថា Card Studio បើកនៅទីនោះ ហើយ Windows Firewall អនុញ្ញាតវា។");
            A("{0} removed this PC from the team.", "{0} បានដកកុំព្យូទ័រនេះចេញពីក្រុម។");
            A("The PCs of the team have different versions of Card Studio. Update all of them.",
                "កុំព្យូទ័រក្នុងក្រុមមានកំណែ Card Studio ខុសគ្នា។ សូមធ្វើបច្ចុប្បន្នភាពទាំងអស់។");
            A("{0} is the host of another team now. Leave this team, then join the new one.",
                "ឥឡូវ {0} ជាមេនៃក្រុមផ្សេង។ សូមចាកចេញពីក្រុមនេះ រួចចូលរួមក្រុមថ្មី។");
            A("The host changed the team code. Leave the team, then join it again with the new code.",
                "កុំព្យូទ័រមេបានប្ដូរលេខកូដក្រុម។ សូមចាកចេញពីក្រុម រួចចូលរួមម្ដងទៀតដោយលេខកូដថ្មី។");
            A("The clock of this PC differs from the clock of {0} by more than 5 minutes. Set the date and time on both PCs.",
                "នាឡិកាកុំព្យូទ័រនេះខុសពីនាឡិការបស់ {0} លើសពី 5 នាទី។ សូមកំណត់កាលបរិច្ឆេទ និងម៉ោងលើកុំព្យូទ័រទាំងពីរ។");
            A("This PC was removed from the team. It keeps the data it has.", "កុំព្យូទ័រនេះត្រូវបានដកចេញពីក្រុម។ វារក្សាទិន្នន័យដែលមាន។");

            // ---- Team Photos (TeamPhotoSource.cs, Services\TeamLink.Photos.cs) ----
            A("Team Photos…", "រូបថតក្រុម…");
            A("Team Photos", "រូបថតក្រុម");
            A("Team Settings", "ការកំណត់ក្រុម");
            A("Open Team Settings", "បើកការកំណត់ក្រុម");
            A("Download student photos from the host PC of your team (App › Team…) into the photo folder.",
                "ទាញយករូបថតនិស្សិតពីកុំព្យូទ័រមេនៃក្រុមរបស់អ្នក (App › ក្រុម…) ចូលថតរូបថត។");
            A("Download student photos from the host PC of the team", "ទាញយករូបថតនិស្សិតពីកុំព្យូទ័រមេនៃក្រុម");
            A("Photo folder of {0}", "ថតរូបថតរបស់ {0}");
            A("1.  Card Studio must be open on the host PC, with the photos in its photo folder.",
                "1.  Card Studio ត្រូវតែបើកនៅលើកុំព្យូទ័រមេ ដោយមានរូបថតក្នុងថតរូបថតរបស់វា។");
            A("2.  Click Scan Folder (F5), check the Student Photos tab, then Download.",
                "2.  ចុច ស្កេនថត (F5) ពិនិត្យផ្ទាំង រូបថតនិស្សិត រួច ទាញយក។");
            A("Only new and changed photos are downloaded. A photo that is newer on this PC, or was edited here, is kept.",
                "មានតែរូបថតថ្មី និងរូបថតដែលបានផ្លាស់ប្ដូរប៉ុណ្ណោះដែលត្រូវទាញយក។ រូបថតដែលថ្មីជាងលើកុំព្យូទ័រនេះ ឬបានកែនៅទីនេះ ត្រូវរក្សាទុក។");
            A("A photo that is replaced is kept in _replaced in the photo folder. Photos of this PC are not sent to the host.",
                "រូបថតដែលត្រូវជំនួសរក្សាទុកក្នុង _replaced ក្នុងថតរូបថត។ រូបថតរបស់កុំព្យូទ័រនេះមិនត្រូវបានផ្ញើទៅកុំព្យូទ័រមេទេ។");
            A("The photo folder of the host PC has no pictures.", "ថតរូបថតរបស់កុំព្យូទ័រមេគ្មានរូបភាពទេ។");
            A("Add the photos there, then scan again.", "បន្ថែមរូបថតនៅទីនោះ រួចស្កេនម្ដងទៀត។");
            A("This PC is not connected to a team.", "កុំព្យូទ័រនេះមិនបានភ្ជាប់ទៅក្រុមទេ។");
            A("The team is still connecting. Try again in a moment.", "ក្រុមកំពុងភ្ជាប់នៅឡើយ។ សូមព្យាយាមម្ដងទៀតបន្តិចទៀត។");
            A("Kept — newer on this PC", "រក្សាទុក — ថ្មីជាងលើកុំព្យូទ័រនេះ");
            A("{0} newer here", "{0} ថ្មីជាងនៅទីនេះ");
            A("{0} has no photo folder, or the folder is not available now.", "{0} គ្មានថតរូបថតទេ ឬថតមិនអាចប្រើបាននៅពេលនេះ។");
            A("The photo is no longer on {0}. Scan again.", "រូបថតលែងមាននៅលើ {0} ទៀតហើយ។ សូមស្កេនម្ដងទៀត។");
            A("The photo is larger than {0} MB.", "រូបថតធំជាង {0} MB។");
            A("Card Studio on {0} is too old to share its photos. Update it.",
                "Card Studio លើ {0} ចាស់ពេកមិនអាចចែករំលែករូបថតបានទេ។ សូមធ្វើបច្ចុប្បន្នភាពវា។");
            A("This PC is the host of the team: the other PCs download the photos of its photo folder.",
                "កុំព្យូទ័រនេះជាមេនៃក្រុម៖ កុំព្យូទ័រផ្សេងទាញយករូបថតពីថតរូបថតរបស់វា។");
            A("Open Photo Folder… › Team Photos… on the other PCs.", "បើក ថតរូបថត… › រូបថតក្រុម… លើកុំព្យូទ័រផ្សេង។");
            A("This PC is not in a team yet. Join the team of the PC that has the photos first.",
                "កុំព្យូទ័រនេះមិនទាន់នៅក្នុងក្រុមទេ។ សូមចូលរួមក្រុមរបស់កុំព្យូទ័រដែលមានរូបថតជាមុន។");
            A("Open the Team window now?", "បើកបង្អួចក្រុមឥឡូវនេះ?");

            // ---- Main window ----
            A("Team: {0} PC(s) online", "ក្រុម៖ កុំព្យូទ័រ {0} លើបណ្ដាញ");
            A("Team: connecting…", "ក្រុម៖ កំពុងភ្ជាប់…");
            A("Team: host offline", "ក្រុម៖ កុំព្យូទ័រមេក្រៅបណ្ដាញ");
            A("Team: not syncing", "ក្រុម៖ មិនធ្វើសមកាលកម្ម");
            A("Click to open the Team window", "ចុចដើម្បីបើកបង្អួចក្រុម");
            A("Another PC of the team has already printed this side:", "កុំព្យូទ័រផ្សេងក្នុងក្រុមបានបោះពុម្ពផ្នែកនេះរួចហើយ៖");
            A("and {0} more", "និង {0} ទៀត");
        }
    }
}
