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
            A("Delete the messages shown in the list (of the topic and search in use) from messages.json",
                "លុបសារដែលបង្ហាញក្នុងបញ្ជី (នៃប្រធានបទ និងការស្វែងរកដែលកំពុងប្រើ) ចេញពី messages.json");
            A("No messages to clear.", "គ្មានសារដើម្បីសម្អាតទេ។");
            A("Delete all {0} saved messages from messages.json?", "លុបសារដែលបានរក្សាទុកទាំង {0} ចេញពី messages.json?");
            A("Delete the {0} messages shown (of the topic and search in use) from messages.json?",
                "លុបសារ {0} ដែលបង្ហាញ (នៃប្រធានបទ និងការស្វែងរកដែលកំពុងប្រើ) ចេញពី messages.json?");
            A("This cannot be undone.", "សកម្មភាពនេះមិនអាចត្រឡប់វិញបានទេ។");
            A("{0} messages cleared.", "បានសម្អាតសារ {0}។");
            A("Delete Message", "លុបសារ");
            A("Delete {0} Messages", "លុបសារ {0}");
            A("Delete this message from messages.json?\n\n{0}", "លុបសារនេះចេញពី messages.json?\n\n{0}");
            A("Delete the {0} selected messages from messages.json?", "លុបសារ {0} ដែលបានជ្រើស ចេញពី messages.json?");
            A("{0} messages deleted.", "បានលុបសារ {0}។");

            // ---- Create Topic (TelegramCreateTopicForm.cs) ----
            A("Create Topic…", "បង្កើតប្រធានបទ…");
            A("Create Topic", "បង្កើតប្រធានបទ");
            A("Create Topic for Printed Students…", "បង្កើតប្រធានបទសម្រាប់និស្សិតដែលបានបោះពុម្ព…");
            A("The bot creates a forum topic in a group and posts the students of the selected messages whose card is printed",
                "bot បង្កើតប្រធានបទ (Topic) ក្នុងក្រុម ហើយផ្ញើបញ្ជីនិស្សិតពីសារដែលបានជ្រើស ដែលកាតត្រូវបានបោះពុម្ពរួច");
            A("Select the messages of the students first.", "សូមជ្រើសសាររបស់និស្សិតជាមុនសិន។");
            A("None of the selected students has a printed card yet.", "គ្មាននិស្សិតណាម្នាក់ក្នុងសារដែលបានជ្រើស មានកាតបានបោះពុម្ពរួចទេ។");
            A("Student cards printed and ready to collect:", "កាតនិស្សិតបានបោះពុម្ពរួច អាចមកយកបាន៖");
            A("Left out, card not printed yet: {0}", "មិនបានដាក់ចូល ព្រោះកាតមិនទាន់បោះពុម្ព៖ {0}");
            A("Left out, no name found: {0} messages", "មិនបានដាក់ចូល ព្រោះរកមិនឃើញឈ្មោះ៖ សារ {0}");
            A("Printed cards {0}", "កាតបានបោះពុម្ព {0}");
            A("Topic name", "ឈ្មោះប្រធានបទ");
            A("The bot posts the printed students in a forum topic of the group, made first when the group does not have it",
                "bot ផ្ញើបញ្ជីនិស្សិតដែលបានបោះពុម្ពកាត ទៅក្នុងប្រធានបទ (Topic) នៃក្រុម ហើយបង្កើតវាជាមុន ប្រសិនបើក្រុមមិនទាន់មាន");
            A("The group already has this topic: the list is posted in it, no new topic is made.",
                "ក្រុមមានប្រធានបទនេះរួចហើយ៖ បញ្ជីនឹងត្រូវផ្ញើទៅក្នុងនោះ មិនបង្កើតប្រធានបទថ្មីទេ។");
            A("A new topic with this name is made in the group.", "ប្រធានបទថ្មីដែលមានឈ្មោះនេះ នឹងត្រូវបង្កើតក្នុងក្រុម។");
            A("Post to Topic", "ផ្ញើទៅប្រធានបទ");
            A("Sending…", "កំពុងផ្ញើ…");

            // ---- Sent History (TelegramSentHistoryForm.cs) ----
            A("Sent History", "ប្រវត្តិការផ្ញើ");
            A("Sent History…", "ប្រវត្តិការផ្ញើ…");
            A("The students the bot posted in forum topics with Create Topic…: when, the group and the topic",
                "និស្សិតដែល bot បានផ្ញើទៅប្រធានបទ (Topics) ដោយ បង្កើតប្រធានបទ…៖ ពេលវេលា ក្រុម និងប្រធានបទ");
            A("The students the bot posted in forum topics with Create Topic…, newest first",
                "និស្សិតដែល bot បានផ្ញើទៅប្រធានបទ (Topics) ដោយ បង្កើតប្រធានបទ… ថ្មីបំផុតមុន");
            A("Sent", "បានផ្ញើ");
            A("Search students, groups, topics… (Ctrl+F)", "ស្វែងរកនិស្សិត ក្រុម ប្រធានបទ… (Ctrl+F)");
            A("{0} students sent", "បានផ្ញើនិស្សិត {0}");
            A("Delete the {0} selected rows from the sent history?", "លុបជួរដែលបានជ្រើស {0} ចេញពីប្រវត្តិការផ្ញើ?");
            A("No rows are selected. Delete the whole sent history ({0} rows)?", "មិនបានជ្រើសជួរណាទេ។ លុបប្រវត្តិការផ្ញើទាំងអស់ ({0} ជួរ)?");
            A("No rows are selected. Delete the {0} rows shown from the sent history?", "មិនបានជ្រើសជួរណាទេ។ លុបជួរ {0} ដែលបង្ហាញ ចេញពីប្រវត្តិការផ្ញើ?");
            A("Telegram keeps the messages already posted. Create Topic… will no longer know these students were posted, " +
              "so they can be posted in the same topic again.",
                "សារដែលបានផ្ញើរួចនៅតែមានក្នុង Telegram។ បង្កើតប្រធានបទ… នឹងលែងដឹងថានិស្សិតទាំងនេះត្រូវបានផ្ញើហើយ " +
                "ដូច្នេះពួកគេអាចត្រូវផ្ញើក្នុងប្រធានបទដដែលម្ដងទៀត។");
            A("{0} rows deleted.", "បានលុប {0} ជួរ។");
            A("Nothing sent yet: Create Topic… posts the printed students and they are listed here.",
                "មិនទាន់បានផ្ញើអ្វីទេ៖ បង្កើតប្រធានបទ… ផ្ញើនិស្សិតដែលបានបោះពុម្ពកាត ហើយពួកគេនឹងបង្ហាញនៅទីនេះ។");
            A("In this topic", "ក្នុងប្រធានបទនេះ");
            A("Already posted", "បានផ្ញើរួចហើយ");
            A("Already posted {0}", "បានផ្ញើរួចហើយ {0}");
            A("{0} of {1} students will be posted.", "និស្សិត {0} ក្នុងចំណោម {1} នឹងត្រូវផ្ញើ។");
            A("{0} of {1} students will be posted; {2} already posted in this topic are not sent again.",
                "និស្សិត {0} ក្នុងចំណោម {1} នឹងត្រូវផ្ញើ។ និស្សិត {2} ដែលបានផ្ញើក្នុងប្រធានបទនេះរួចហើយ នឹងមិនផ្ញើម្ដងទៀតទេ។");
            A("Every student here was already posted in this topic: nothing new to send.",
                "និស្សិតទាំងអស់នេះត្រូវបានផ្ញើក្នុងប្រធានបទនេះរួចហើយ៖ គ្មានអ្វីថ្មីត្រូវផ្ញើទេ។");
            A("Tick at least one student to post.", "សូមធីកនិស្សិតយ៉ាងហោចណាស់ម្នាក់ ដើម្បីផ្ញើ។");
            A("{0} students posted in the topic \"{1}\" of {2}.", "បានផ្ញើនិស្សិត {0} ទៅប្រធានបទ \"{1}\" នៃ {2}។");
            A("Topic \"{0}\" created in {1} with {2} students.", "បានបង្កើតប្រធានបទ \"{0}\" ក្នុង {1} ជាមួយនិស្សិត {2}។");
            A("{0} students were posted, but the rest could not be:", "បានផ្ញើនិស្សិត {0} ប៉ុន្តែមិនអាចផ្ញើនិស្សិតដែលនៅសល់បានទេ៖");
            A("Press Post to Topic to send the students not posted yet.", "ចុច ផ្ញើទៅប្រធានបទ ដើម្បីផ្ញើនិស្សិតដែលមិនទាន់បានផ្ញើ។");
            A("Posted, but could not record it in {0}, so these students could be posted again later:",
                "បានផ្ញើហើយ ប៉ុន្តែមិនអាចកត់ត្រាក្នុង {0} បានទេ ដូច្នេះនិស្សិតទាំងនេះអាចត្រូវផ្ញើម្ដងទៀតនៅពេលក្រោយ៖");
            A("This topic is closed. Reopen it in Telegram, or type another topic name, then try again.",
                "ប្រធានបទនេះត្រូវបានបិទ។ សូមបើកវាឡើងវិញក្នុង Telegram ឬវាយឈ្មោះប្រធានបទផ្សេង រួចព្យាយាមម្ដងទៀត។");
            A("The group must have Topics turned on, and the bot must be a group admin with the Manage topics right.",
                "ក្រុមត្រូវបើក Topics ហើយ bot ត្រូវជាអ្នកគ្រប់គ្រងក្រុម ដែលមានសិទ្ធិ Manage topics។");
            A("Type a name for the topic.", "សូមវាយឈ្មោះប្រធានបទ។");
            A("The topic \"{0}\" was created in {1}, but the list could not be posted in it:",
                "ប្រធានបទ \"{0}\" ត្រូវបានបង្កើតក្នុង {1} ប៉ុន្តែមិនអាចផ្ញើបញ្ជីទៅក្នុងនោះបានទេ៖");
            A("Topics are not turned on in this group. In the group's settings turn on Topics, then try again.",
                "ក្រុមនេះមិនទាន់បើក Topics ទេ។ សូមបើក Topics ក្នុងការកំណត់ក្រុម រួចព្យាយាមម្ដងទៀត។");
            A("The bot cannot create topics in this group. Make it a group admin with the Manage topics right, then try again.",
                "bot មិនអាចបង្កើតប្រធានបទក្នុងក្រុមនេះបានទេ។ សូមដាក់វាជាអ្នកគ្រប់គ្រងក្រុម ដែលមានសិទ្ធិ Manage topics រួចព្យាយាមម្ដងទៀត។");
            A("The bot is no longer in this group. Add it to the group again, then try again.",
                "bot លែងនៅក្នុងក្រុមនេះហើយ។ សូមបន្ថែមវាទៅក្រុមម្ដងទៀត រួចព្យាយាមម្ដងទៀត។");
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
            A("Copy Telegram User", "ចម្លងអ្នកប្រើ Telegram");
            A("Copy SQL Script", "ចម្លងស្គ្រីប SQL");
            A("Copy an SQL script that chooses the students named in the messages of the list, to run in Data › SQL Scripts",
                "ចម្លងស្គ្រីប SQL ដែលជ្រើសនិស្សិតមានឈ្មោះក្នុងសារនៃបញ្ជី ដើម្បីប្រើក្នុង Data › SQL Scripts");
            A("Copy SQL Script (Selected)", "ចម្លងស្គ្រីប SQL (សារដែលបានជ្រើស)");
            A("No messages in the list.", "គ្មានសារក្នុងបញ្ជីទេ។");
            A("No name found in these messages. Add the words that come before the name under Name after in Bot Settings.",
                "រកមិនឃើញឈ្មោះក្នុងសារទាំងនេះទេ។ សូមបន្ថែមពាក្យដែលនៅមុខឈ្មោះ នៅត្រង់ ឈ្មោះនៅក្រោយ ក្នុង ការកំណត់ Bot។");
            A("Not found: {0}", "រកមិនឃើញ៖ {0}");
            A("Several students named {0}: {1}", "និស្សិតច្រើននាក់ឈ្មោះ {0}៖ {1}");
            A("No script copied: no name matches exactly one student.", "មិនបានចម្លងស្គ្រីបទេ៖ គ្មានឈ្មោះណាត្រូវនឹងនិស្សិតតែម្នាក់។");
            A("Students from Telegram messages: {0}", "និស្សិតពីសារ Telegram៖ {0}");
            A("SQL script copied, students: {0}", "បានចម្លងស្គ្រីប SQL និស្សិត៖ {0}");
            A("SQL script copied, students: {0}; names left out: {1} (see the script's comments)",
                "បានចម្លងស្គ្រីប SQL និស្សិត៖ {0}; ឈ្មោះមិនបានដាក់បញ្ចូល៖ {1} (មើលកំណត់ចំណាំក្នុងស្គ្រីប)");
            A("Copy Telegram User: {0}", "ចម្លងអ្នកប្រើ Telegram៖ {0}");
            A("Copy Telegram User (none)", "ចម្លងអ្នកប្រើ Telegram (គ្មាន)");
            A("Copy the Telegram @username of the senders of the selected messages, or their Telegram name when they have no username",
                "ចម្លង @username Telegram របស់អ្នកផ្ញើសារដែលបានជ្រើស ឬឈ្មោះ Telegram របស់គេ ពេលគេគ្មាន username");
            A("The sender of the selected message has no Telegram username or name.", "អ្នកផ្ញើសារដែលបានជ្រើសមិនមាន username ឬឈ្មោះ Telegram ទេ។");
            A("{0} saved", "បានរក្សាទុក {0}");
            A("{0} of {1} match", "ត្រូវគ្នា {0} ក្នុងចំណោម {1}");
            A("Printed or not", "បោះពុម្ព ឬមិនទាន់");

            // ---- Contacted: the check box of each message ----
            A("Mark as Contacted", "សម្គាល់ថាបានទាក់ទងរួច");
            A("Mark as Not Contacted", "សម្គាល់ថាមិនទាន់ទាក់ទង");
            A("✓ Contacted already.", "✓ បានទាក់ទងរួចហើយ។");
            A("✓ Contacted on {0}.", "✓ បានទាក់ទងនៅ {0}។");
            A("{0} marked as contacted.", "បានសម្គាល់ {0} ថាបានទាក់ទងរួច។");
            A("{0} marked as not contacted.", "បានសម្គាល់ {0} ថាមិនទាន់ទាក់ទង។");
            A("Cannot save {0}:", "មិនអាចរក្សាទុក {0} បានទេ៖");
            A("Not contacted yet", "មិនទាន់ទាក់ទង");

            // ---- Confirmed: the information in each message was checked ----
            A("Confirmed", "បានបញ្ជាក់");
            A("Mark as Confirmed", "សម្គាល់ថាបានបញ្ជាក់ព័ត៌មាន");
            A("Mark as Not Confirmed", "សម្គាល់ថាមិនទាន់បញ្ជាក់ព័ត៌មាន");
            A("☑ Information confirmed.", "☑ ព័ត៌មានត្រូវបានបញ្ជាក់រួចហើយ។");
            A("☑ Information confirmed on {0}.", "☑ ព័ត៌មានត្រូវបានបញ្ជាក់នៅ {0}។");
            A("{0} marked as confirmed.", "បានសម្គាល់ {0} ថាបានបញ្ជាក់ព័ត៌មាន។");
            A("{0} marked as not confirmed.", "បានសម្គាល់ {0} ថាមិនទាន់បញ្ជាក់ព័ត៌មាន។");
            A("Not confirmed yet", "មិនទាន់បញ្ជាក់");
            A("Show every message, or only those whose information was confirmed already (☑), or not confirmed yet",
                "បង្ហាញសារទាំងអស់ ឬតែសារដែលព័ត៌មានត្រូវបានបញ្ជាក់រួច (☑) ឬមិនទាន់បញ្ជាក់");

            // ---- Success: the student's card was ready and the student took it ----
            A("Success", "ជោគជ័យ");
            A("Not taken yet", "មិនទាន់យកកាត");
            A("Mark as Success (Card Taken)", "សម្គាល់ថាជោគជ័យ (បានយកកាតរួច)");
            A("Mark as Card Not Taken Yet", "សម្គាល់ថាមិនទាន់យកកាត");
            A("☑ Success: the student took the card.", "☑ ជោគជ័យ៖ និស្សិតបានយកកាតរួចហើយ។");
            A("☑ Success: the student took the card on {0}.", "☑ ជោគជ័យ៖ និស្សិតបានយកកាតនៅ {0}។");
            A("{0} marked as card taken (success).", "បានសម្គាល់ {0} ថាបានយកកាតរួច (ជោគជ័យ)។");
            A("{0} marked as card not taken yet.", "បានសម្គាល់ {0} ថាមិនទាន់យកកាត។");
            A("Show every message, or only those whose student took the card already (Success ☑), or not taken yet",
                "បង្ហាញសារទាំងអស់ ឬតែសារដែលនិស្សិតបានយកកាតរួច (ជោគជ័យ ☑) ឬមិនទាន់យកកាត");

            // ---- Edit Message… ----
            A("Edit Message…", "កែសារ…");
            A("Edit Message", "កែសារ");
            A("Change the text of the selected message as saved in messages.json, e.g. to fix a misspelt name (F2). The message in Telegram stays as it is.",
                "កែអត្ថបទនៃសារដែលបានជ្រើស ដែលរក្សាទុកក្នុង messages.json ឧ. ដើម្បីកែឈ្មោះដែលសរសេរខុស (F2)។ សារក្នុង Telegram នៅដដែល។");
            A("MESSAGE", "សារ");
            A("Only the copy saved in messages.json changes: the message in Telegram stays as it is.",
                "មានតែច្បាប់ចម្លងដែលរក្សាទុកក្នុង messages.json ប៉ុណ្ណោះដែលត្រូវកែ៖ សារក្នុង Telegram នៅដដែល។");
            A("Put Back Original", "ដាក់អត្ថបទដើមវិញ");
            A("Student name found: {0}", "ឈ្មោះនិស្សិតដែលរកឃើញ៖ {0}");
            A("No student name found after the Name after phrases.", "រកមិនឃើញឈ្មោះនិស្សិតនៅក្រោយឃ្លា ឈ្មោះនៅក្រោយ ទេ។");
            A("✎ Edited in Card Studio. Telegram sent:", "✎ បានកែក្នុង Card Studio។ Telegram បានផ្ញើ៖");
            A("This message is no longer saved.", "សារនេះលែងត្រូវបានរក្សាទុកហើយ។");
            A("Message saved.", "បានរក្សាទុកសារ។");
            A("Message put back as Telegram sent it.", "បានដាក់សារវិញដូចដែល Telegram បានផ្ញើ។");
            A("Show every message, or only those whose student was contacted already (ticked), or not contacted yet",
                "បង្ហាញសារទាំងអស់ ឬតែសារដែលនិស្សិតបានទាក់ទងរួច (បានធីក) ឬមិនទាន់ទាក់ទង");

            // ---- Dashboard layout: Groups & topics sidebar, Printed switch ----
            A("Groups & topics", "ក្រុម និងប្រធានបទ");
            A("Every message", "សារទាំងអស់");
            A("Search messages, groups, senders…", "ស្វែងរកសារ ក្រុម អ្នកផ្ញើ…");

            // ---- Name after, on Bot Settings… ----
            A("Name after", "ឈ្មោះនៅក្រោយ");
            A("The words a student's name comes after in a group message, e.g. ខ្ញុំបាទឈ្មោះ. The Group Message Reader " +
              "finds the student with them (Find Student, Copy Name, Create Topic…). Click a phrase to remove it.",
                "ពាក្យដែលនៅមុខឈ្មោះនិស្សិតក្នុងសារក្រុម ឧ. ខ្ញុំបាទឈ្មោះ។ កម្មវិធីអានសារក្រុមប្រើពាក្យទាំងនេះដើម្បីរកនិស្សិត " +
                "(ស្វែងរកនិស្សិត ចម្លងឈ្មោះ បង្កើតប្រធានបទ…)។ ចុចលើឃ្លាមួយដើម្បីលុបវា។");
            A("No name found in the selected message. Add the words that come before the name under Name after in Bot Settings.",
                "រកមិនឃើញឈ្មោះក្នុងសារដែលបានជ្រើសទេ។ សូមបន្ថែមពាក្យដែលនៅមុខឈ្មោះ នៅត្រង់ ឈ្មោះនៅក្រោយ ក្នុង ការកំណត់ Bot។");
            A("Show every message, or only those whose student's card is printed already, or not printed yet",
                "បង្ហាញសារទាំងអស់ ឬតែសារដែលកាតនិស្សិតបានបោះពុម្ពរួច ឬមិនទាន់បោះពុម្ព");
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

            // ---- Import Chat Export… (TelegramImportForm.cs, Services\TelegramChatExportReader.cs) ----
            A("Import Chat Export…", "នាំចូលប្រវត្តិសារ…");
            A("Import Chat Export", "នាំចូលប្រវត្តិសារ");
            A("Add the messages of a group's history exported by Telegram Desktop (messages.html or result.json) to the " +
              "Group Message Reader: also those sent before the bot was in the group",
                "បន្ថែមសារពីប្រវត្តិក្រុមដែលនាំចេញដោយ Telegram Desktop (messages.html ឬ result.json) ទៅកម្មវិធីអានសារក្រុម៖ " +
                "រួមទាំងសារដែលផ្ញើមុនពេល bot ចូលក្រុមផង");
            A("Import a Telegram chat export", "នាំចូលប្រវត្តិសារ Telegram");
            A("Reading the Telegram chat export…", "កំពុងអានប្រវត្តិសារ Telegram…");
            A("Messages sent before the bot was in the group, from a chat exported by Telegram Desktop",
                "សារដែលផ្ញើមុនពេល bot ចូលក្រុម ពីប្រវត្តិសារដែលនាំចេញដោយ Telegram Desktop");
            A("Chat export", "ប្រវត្តិសារ");
            A("Save in group", "រក្សាទុកក្នុងក្រុម");
            A("Filter", "តម្រង");
            A("Search messages, senders, topics…", "ស្វែងរកសារ អ្នកផ្ញើ ប្រធានបទ…");
            A("All {0} messages are imported.", "សារទាំង {0} នឹងត្រូវបាននាំចូល។");
            A("{0} of {1} messages are imported (the filter leaves out the others).",
                "សារ {0} ក្នុងចំណោម {1} នឹងត្រូវបាននាំចូល (តម្រងទុកសារផ្សេងទៀតចោល)។");
            A("Topics", "ប្រធានបទ");
            A("Import", "នាំចូល");
            A("{0} (a group of its own)", "{0} (ក្រុមដាច់ដោយឡែក)");
            A("{0} messages without text (photos, voice messages, stickers…) are left out, as the bot leaves them out.",
                "សារ {0} ដែលគ្មានអក្សរ (រូបថត សារជាសំឡេង ស្ទីកឃ័រ…) មិនត្រូវបាននាំចូលទេ ដូចដែល bot មិនរក្សាទុកវាដែរ។");
            A("No group the bot has read is chosen: the messages are kept as a group of their own. Once the bot reads " +
              "this group, import the export again and choose the group here, to see all its messages together.",
                "មិនបានជ្រើសក្រុមដែល bot បានអានទេ៖ សារត្រូវបានរក្សាទុកជាក្រុមដាច់ដោយឡែក។ នៅពេល bot អានក្រុមនេះ " +
                "សូមនាំចូលប្រវត្តិសារម្ដងទៀត ហើយជ្រើសក្រុមនោះនៅទីនេះ ដើម្បីមើលសារទាំងអស់របស់វាជាមួយគ្នា។");
            A("The messages are saved with those the bot read from this group, under its topics.",
                "សារត្រូវបានរក្សាទុកជាមួយសារដែល bot បានអានពីក្រុមនេះ តាមប្រធានបទរបស់វា។");
            A("Messages saved already are kept as they are, so a chat can be imported again. " +
              "An HTML export does not have the senders' Telegram ids: only their names are saved.",
                "សារដែលបានរក្សាទុករួចហើយ ត្រូវបានទុកដដែល ដូច្នេះអាចនាំចូលប្រវត្តិសារម្ដងទៀតបាន។ " +
                "ប្រវត្តិសារជា HTML មិនមានលេខសម្គាល់ Telegram របស់អ្នកផ្ញើទេ៖ មានតែឈ្មោះប៉ុណ្ណោះដែលត្រូវបានរក្សាទុក។");
            A("Could not save the messages to {0}:", "មិនអាចរក្សាទុកសារទៅ {0} បានទេ៖");
            A("{0} messages of {1} imported from the Telegram chat export.", "បាននាំចូលសារ {0} របស់ {1} ពីប្រវត្តិសារ Telegram។");
            A("{0} messages of {1} imported from the Telegram chat export; {2} were saved already.",
                "បាននាំចូលសារ {0} របស់ {1} ពីប្រវត្តិសារ Telegram។ សារ {2} បានរក្សាទុករួចហើយ។");
            A("{0} has no group chat. Export the history of a group or supergroup in Telegram Desktop " +
              "(the group's ⋮ menu → Export chat history).",
                "{0} គ្មានប្រវត្តិសារក្រុមទេ។ សូមនាំចេញប្រវត្តិសាររបស់ក្រុម ឬ supergroup ក្នុង Telegram Desktop " +
                "(ម៉ឺនុយ ⋮ របស់ក្រុម → Export chat history)។");
            A("{0} has no messages.html. Choose the messages.html or result.json of a chat exported by Telegram Desktop.",
                "{0} គ្មាន messages.html ទេ។ សូមជ្រើស messages.html ឬ result.json នៃប្រវត្តិសារដែលនាំចេញដោយ Telegram Desktop។");
            A("{0} is not a chat exported by Telegram Desktop.", "{0} មិនមែនជាប្រវត្តិសារដែលនាំចេញដោយ Telegram Desktop ទេ។");

            // ---- Status line ----
            A("Telegram group reader disconnected.", "បានផ្ដាច់កម្មវិធីអានសារក្រុម Telegram។");
            A("Connecting to Telegram…", "កំពុងភ្ជាប់ទៅ Telegram…");
            A("Telegram group reader connected as @{0}.", "កម្មវិធីអានសារក្រុម Telegram បានភ្ជាប់ជា @{0}។");
            A("Telegram group reader error:", "កំហុសកម្មវិធីអានសារក្រុម Telegram៖");
        }
    }
}
