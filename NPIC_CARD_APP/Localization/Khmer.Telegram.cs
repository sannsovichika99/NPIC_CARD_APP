namespace NPIC_CARD_APP
{
    // Telegram menu, Group Message Reader in the main window (TelegramReaderView.cs, the Telegram tab) and the messages of Services\TelegramReaderService.cs
    // and Services\JsonStorageService.cs.
    internal static partial class KhmerStrings
    {
        private static void Telegram()
        {
            // ---- Menu ----
            A("Telegram", "Telegram");
            A("Show the messages of your Telegram groups and forum topics in the main window instead of the cards: read by your bot " +
              "and saved to messages.json (Ctrl+Shift+Y)",
                "បង្ហាញសារពីក្រុម Telegram និងប្រធានបទ (Topics) របស់អ្នកក្នុងផ្ទាំងមេ ជំនួសកាត៖ អានដោយ bot របស់អ្នក " +
                "ហើយរក្សាទុកក្នុង messages.json (Ctrl+Shift+Y)");
            A("Cards: the card preview, the student and the print setup  ·  Students: every loaded student as a list  ·  " +
              "Dashboard: charts of the students (Ctrl+Shift+6)  ·  Telegram: the group messages read by your bot (Ctrl+Shift+Y)",
                "កាត៖ មើលកាតជាមុន និស្សិត និងការកំណត់បោះពុម្ព  ·  និស្សិត៖ បញ្ជីនិស្សិតដែលបានផ្ទុកទាំងអស់  ·  " +
                "ផ្ទាំងវិភាគ៖ ក្រាហ្វិកនិស្សិត (Ctrl+Shift+6)  ·  Telegram៖ សារក្រុមដែល bot របស់អ្នកបានអាន (Ctrl+Shift+Y)");
            A("Connect", "ភ្ជាប់");
            A("Disconnect", "ផ្ដាច់");
            A("Start or stop reading the groups with the saved bot token", "ចាប់ផ្ដើម ឬបញ្ឈប់ការអានក្រុម ដោយប្រើ bot token ដែលបានរក្សាទុក");
            A("Open Messages File", "បើកឯកសារសារ");
            A("Show messages.json, where the group messages are saved, in Windows Explorer",
                "បង្ហាញ messages.json ដែលរក្សាទុកសារក្រុម ក្នុង Windows Explorer");

            // ---- Page ----
            A("Group Message Reader", "អានសារក្រុម Telegram");
            A("New messages from your Telegram groups and forum topics, read by your bot",
                "សារថ្មីពីក្រុម Telegram និងប្រធានបទ (Topics) របស់អ្នក ដែល bot បានអាន");
            A("Bot token", "Bot token");
            A("Bot", "Bot");
            A("Connect when Card Studio starts", "ភ្ជាប់នៅពេល Card Studio បើក");
            A("Paste the bot token from @BotFather, e.g. 123456789:AAH…", "បិទភ្ជាប់ bot token ពី @BotFather ឧ. 123456789:AAH…");
            A("Add the bot to the group. So it can read every message, in @BotFather send /setprivacy → Disable, " +
              "then remove the bot from the group and add it again (or make it a group admin). " +
              "Only messages sent after that are read; older chat history cannot be.",
                "បន្ថែម bot ទៅក្នុងក្រុម។ ដើម្បីឱ្យវាអានសារទាំងអស់បាន សូមផ្ញើ /setprivacy → Disable ទៅ @BotFather " +
                "បន្ទាប់មកដក bot ចេញពីក្រុម ហើយបន្ថែមវាម្ដងទៀត (ឬដាក់វាជាអ្នកគ្រប់គ្រងក្រុម)។ " +
                "មានតែសារដែលផ្ញើក្រោយពេលនោះប៉ុណ្ណោះដែលត្រូវបានអាន មិនអាចអានប្រវត្តិសារចាស់បានទេ។");
            A("Messages", "សារ");
            A("Search messages, groups, senders… (Ctrl+F)", "ស្វែងរកសារ ក្រុម អ្នកផ្ញើ… (Ctrl+F)");
            A("Topic", "ប្រធានបទ");
            A("All groups and topics", "គ្រប់ក្រុម និងប្រធានបទ");
            A("All topics", "គ្រប់ប្រធានបទ");
            A("(no topic)", "(គ្មានប្រធានបទ)");
            A("All groups and topics of @{0}", "គ្រប់ក្រុម និងប្រធានបទរបស់ @{0}");
            A("Show the messages of every group, of one group, or of one forum topic of a group read by the bot in use",
                "បង្ហាញសារនៃគ្រប់ក្រុម ក្រុមមួយ ឬប្រធានបទមួយនៃក្រុម ដែល bot កំពុងប្រើបានអាន");
            A("Message", "សារ");
            A("Copy Message", "ចម្លងសារ");
            A("Copy Name", "ចម្លងឈ្មោះ");
            A("Find Student ›", "ស្វែងរកនិស្សិត ›");
            A("Show the card of the student named in the selected message (Enter)", "បង្ហាញកាតរបស់និស្សិតដែលមានឈ្មោះក្នុងសារដែលបានជ្រើស (Enter)");
            A("Find Student: {0}", "ស្វែងរកនិស្សិត៖ {0}");
            A("Find Student (no name found)", "ស្វែងរកនិស្សិត (រកមិនឃើញឈ្មោះ)");
            A("✓ Printed {0} ›", "✓ បានបោះពុម្ព {0} ›");
            A("The card of {0} was already printed on {1}.", "កាតរបស់ {0} បានបោះពុម្ពរួចហើយ នៅ {1}។");
            A("The card of {0} was already printed {1} times, last on {2}.", "កាតរបស់ {0} បានបោះពុម្ពរួចហើយ {1} ដង ចុងក្រោយនៅ {2}។");
            A("Copy the student name of the selected messages, found after the Name after phrases (Ctrl+Shift+C)",
                "ចម្លងឈ្មោះនិស្សិតពីសារដែលបានជ្រើស ដែលរកឃើញនៅក្រោយឃ្លា ឈ្មោះនៅក្រោយ (Ctrl+Shift+C)");
            A("Copy the text of the selected messages (Ctrl+C)", "ចម្លងអត្ថបទនៃសារដែលបានជ្រើស (Ctrl+C)");
            A("Name after:", "ឈ្មោះនៅក្រោយ៖");
            A("New phrase, e.g. ខ្ញុំបាទឈ្មោះ", "ឃ្លាថ្មី ឧ. ខ្ញុំបាទឈ្មោះ");
            A("Put back the phrases Card Studio starts with", "ដាក់ឃ្លាដើមរបស់ Card Studio វិញ");
            A("Copy the name after \"{0}\" in the selected message, or remove this phrase", "ចម្លងឈ្មោះនៅក្រោយ \"{0}\" ក្នុងសារដែលបានជ្រើស ឬលុបឃ្លានេះ");
            A("No phrases: add the words that come before a student's name", "គ្មានឃ្លា៖ សូមបន្ថែមពាក្យដែលនៅមុខឈ្មោះនិស្សិត");
            A("Copy \"{0}\"", "ចម្លង \"{0}\"");
            A("Copy the name after this phrase (select a message that has it)", "ចម្លងឈ្មោះនៅក្រោយឃ្លានេះ (ជ្រើសសារដែលមានឃ្លានេះ)");
            A("Remove \"{0}\"", "លុប \"{0}\"");
            A("Select a message first.", "សូមជ្រើសសារជាមុនសិន។");
            A("No name found in the selected message. Add the words that come before the name under Name after.", "រកមិនឃើញឈ្មោះក្នុងសារដែលបានជ្រើសទេ។ សូមបន្ថែមពាក្យដែលនៅមុខឈ្មោះ នៅត្រង់ ឈ្មោះនៅក្រោយ។");
            A("Copied: {0}", "បានចម្លង៖ {0}");
            A("Copy Name: {0}", "ចម្លងឈ្មោះ៖ {0}");
            A("Copy Name (none found)", "ចម្លងឈ្មោះ (រកមិនឃើញ)");
            A("{0} saved", "បានរក្សាទុក {0}");
            A("{0} of {1} match", "ត្រូវគ្នា {0} ក្នុងចំណោម {1}");
            A("Not checked yet", "មិនទាន់បានពិនិត្យ");
            A("● Checking the bot token…", "● កំពុងពិនិត្យ bot token…");
            A("● Connecting…", "● កំពុងភ្ជាប់…");
            A("● Connected — reading new group messages", "● បានភ្ជាប់ — កំពុងអានសារក្រុមថ្មី");
            A("● Reconnecting…", "● កំពុងភ្ជាប់ឡើងវិញ…");
            A("● Disconnecting…", "● កំពុងផ្ដាច់…");
            A("● Stopped by a problem", "● បានឈប់ដោយសារបញ្ហា");
            A("● Disconnected — paste the bot token and press Connect", "● បានផ្ដាច់ — បិទភ្ជាប់ bot token ហើយចុច ភ្ជាប់");
            A("Paste the bot token from @BotFather first.", "សូមបិទភ្ជាប់ bot token ពី @BotFather ជាមុនសិន។");
            A("● No bot set up yet — open Bot Settings… and paste its token", "● មិនទាន់មាន bot — បើក ការកំណត់ Bot… ហើយបិទភ្ជាប់ token របស់វា");
            A("● Disconnected — press Connect to read the groups", "● បានផ្ដាច់ — ចុច ភ្ជាប់ ដើម្បីអានក្រុម");

            // ---- Bot settings (Settings & Help → Telegram Bot…, Bot Settings… on the reader) ----
            A("Telegram Bot", "Telegram Bot");
            A("Telegram Bot…", "Telegram Bot…");
            A("TELEGRAM", "TELEGRAM");
            A("Bot Settings…", "ការកំណត់ Bot…");
            A("The bot that reads your Telegram groups and forum topics for the Group Message Reader",
                "bot ដែលអានក្រុម Telegram និងប្រធានបទ (Topics) របស់អ្នក សម្រាប់ អានសារក្រុម Telegram");
            A("The bot token, connecting when Card Studio starts, and where the messages are saved",
                "bot token ការភ្ជាប់នៅពេល Card Studio បើក និងកន្លែងរក្សាទុកសារ");
            A("The bot that reads your Telegram groups for the Group Message Reader: its token, connect or disconnect, " +
              "connect when Card Studio starts, and where the messages are saved.",
                "bot ដែលអានក្រុម Telegram របស់អ្នក សម្រាប់ អានសារក្រុម Telegram៖ token របស់វា ការភ្ជាប់ ឬផ្ដាច់ " +
                "ការភ្ជាប់នៅពេល Card Studio បើក និងកន្លែងរក្សាទុកសារ។");
            A("Not set up", "មិនទាន់កំណត់");
            A("Connecting", "កំពុងភ្ជាប់");
            A("Disconnected", "បានផ្ដាច់");
            A("The clipboard is busy. Try again.", "Clipboard កំពុងជាប់រវល់។ សូមព្យាយាមម្ដងទៀត។");

            // ---- Reader messages ----
            A("This is not a bot token. Copy it again from @BotFather: it looks like 123456789:AAH…",
                "នេះមិនមែនជា bot token ទេ។ សូមចម្លងវាម្ដងទៀតពី @BotFather៖ វាមានរាងដូច 123456789:AAH…");
            A("Telegram did not accept this bot token (wrong or revoked). Get the token again from @BotFather.",
                "Telegram មិនទទួលយក bot token នេះទេ (ខុស ឬត្រូវបានដកហូត)។ សូមយក token ម្ដងទៀតពី @BotFather។");
            A("Could not reach Telegram. Check the internet connection, then connect again.",
                "មិនអាចភ្ជាប់ទៅ Telegram បានទេ។ សូមពិនិត្យអ៊ីនធឺណិត រួចភ្ជាប់ម្ដងទៀត។");
            A("Telegram no longer accepts the bot token (it was revoked or changed). Get the new token from @BotFather and connect again.",
                "Telegram លែងទទួលយក bot token នេះហើយ (ត្រូវបានដកហូត ឬប្ដូរ)។ សូមយក token ថ្មីពី @BotFather ហើយភ្ជាប់ម្ដងទៀត។");
            A("Another program is already reading this bot's messages, or the bot has a webhook. " +
              "Close the other reader (another Card Studio, another PC), or delete the webhook, then connect again.",
                "មានកម្មវិធីផ្សេងកំពុងអានសាររបស់ bot នេះរួចហើយ ឬ bot មាន webhook។ " +
                "សូមបិទកម្មវិធីអានផ្សេងនោះ (Card Studio ផ្សេង ឬកុំព្យូទ័រផ្សេង) ឬលុប webhook រួចភ្ជាប់ម្ដងទៀត។");
            A("Telegram asked to wait {0} s (too many requests).", "Telegram ស្នើឱ្យរង់ចាំ {0} វិនាទី (សំណើច្រើនពេក)។");
            A("Connection problem — trying again in {0} s.", "បញ្ហាការភ្ជាប់ — នឹងព្យាយាមម្ដងទៀតក្នុង {0} វិនាទី។");
            A("Telegram: {0}", "Telegram៖ {0}");
            A("No answer from Telegram (timed out).", "គ្មានចម្លើយពី Telegram (អស់ពេល)។");
            A("Could not save a message to {0}:", "មិនអាចរក្សាទុកសារទៅ {0} បានទេ៖");
            A("It will be read again the next time you connect.", "វានឹងត្រូវបានអានម្ដងទៀតនៅពេលអ្នកភ្ជាប់លើកក្រោយ។");
            A("Cannot read {0}:", "មិនអាចអាន {0} បានទេ៖");
            A("{0} is damaged (not a JSON list of messages). It was left as it is: " +
              "fix it, or move it to another folder so a new one is started, then connect again.",
                "{0} ខូច (មិនមែនជាបញ្ជីសារ JSON)។ វាត្រូវបានទុកដដែល៖ " +
                "សូមជួសជុលវា ឬផ្លាស់វាទៅថតផ្សេង ដើម្បីចាប់ផ្ដើមឯកសារថ្មី រួចភ្ជាប់ម្ដងទៀត។");

            // ---- Status line ----
            A("Telegram group reader disconnected.", "បានផ្ដាច់កម្មវិធីអានសារក្រុម Telegram។");
            A("Connecting to Telegram…", "កំពុងភ្ជាប់ទៅ Telegram…");
            A("Telegram group reader connected as @{0}.", "កម្មវិធីអានសារក្រុម Telegram បានភ្ជាប់ជា @{0}។");
            A("Telegram group reader error:", "កំហុសកម្មវិធីអានសារក្រុម Telegram៖");
        }
    }
}
