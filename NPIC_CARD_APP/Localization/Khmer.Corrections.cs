namespace NPIC_CARD_APP
{
    // Student corrections sent to the Telegram bot with /update (Services\StudentCorrections.cs, MainForm.Telegram.cs,
    // TelegramCorrectionToast.cs) and their messages with /message (TelegramMessagesForm.cs). What the bot answers the students is always Khmer and is not in this table.
    internal static partial class KhmerStrings
    {
        private static void Corrections()
        {
            // ---- Menu ----
            A("Student Corrections (Excel)", "សំណើកែព័ត៌មាននិស្សិត (Excel)");
            A("Open student-corrections.xlsx: the corrections students sent to the bot with /update (Khmer name, Latin name, " +
              "gender, date of birth…), with their values now and the new ones",
                "បើក student-corrections.xlsx៖ សំណើកែព័ត៌មានដែលនិស្សិតផ្ញើទៅ bot ដោយ /update (ឈ្មោះខ្មែរ ឈ្មោះឡាតាំង " +
                "ភេទ ថ្ងៃខែឆ្នាំកំណើត…) ជាមួយតម្លៃបច្ចុប្បន្ន និងតម្លៃថ្មី");
            A("Copy /update Form for Students", "ចម្លងទម្រង់ /update សម្រាប់និស្សិត");
            A("Copy the instructions and the /update form, to post in your Telegram group: students fill in what is wrong " +
              "and send it to the bot",
                "ចម្លងការណែនាំ និងទម្រង់ /update ដើម្បីផ្សាយក្នុងក្រុម Telegram៖ និស្សិតបំពេញព័ត៌មានដែលខុស " +
                "រួចផ្ញើទៅ bot");

            // ---- Student Messages… (/message) ----
            A("Student Messages…", "សារពីនិស្សិត…");
            A("Student Messages", "សារពីនិស្សិត");
            A("Read what students wrote to you with /message in a private chat with the bot, and answer them",
                "អានសារដែលនិស្សិតសរសេរមកអ្នកដោយ /message ក្នុងការជជែកផ្ទាល់ជាមួយ bot ហើយឆ្លើយតបពួកគេ");
            A("Messages students sent with /message: your answer is sent to them by the bot",
                "សារដែលនិស្សិតផ្ញើដោយ /message៖ bot នឹងផ្ញើចម្លើយរបស់អ្នកទៅពួកគេ");
            A("Message from a student", "សារពីនិស្សិត");
            A("Message on Telegram from {0}", "សារតាម Telegram ពី {0}");
            A("Click to read it and answer", "ចុចដើម្បីអាន និងឆ្លើយតប");
            A("Unread messages from students: {0}", "សារពីនិស្សិតដែលមិនទាន់អាន៖ {0}");
            A("Could not save a student's message to {0}:", "មិនអាចរក្សាទុកសាររបស់និស្សិតទៅ {0}៖");
            A("Could not read or save the messages in {0}:", "មិនអាចអាន ឬរក្សាទុកសារក្នុង {0}៖");
            A("Unread", "មិនទាន់អាន");
            A("Last message", "សារចុងក្រោយ");
            A("Send Answer", "ផ្ញើចម្លើយ");
            A("Send the answer to the student (Ctrl+Enter)", "ផ្ញើចម្លើយទៅនិស្សិត (Ctrl+Enter)");
            A("Your answer (Ctrl+Enter sends it):", "ចម្លើយរបស់អ្នក (Ctrl+Enter ដើម្បីផ្ញើ)៖");
            A("NPIC-ID in their last /update: {0}", "អត្តលេខក្នុង /update ចុងក្រោយរបស់ពួកគេ៖ {0}");
            A("edited", "បានកែ");
            A("No student has written yet. Students send /message to the bot.", "មិនទាន់មាននិស្សិតណាសរសេរមកទេ។ និស្សិតផ្ញើ /message ទៅ bot។");
            A("Type the answer first.", "សូមវាយចម្លើយជាមុនសិន។");
            A("Sending…", "កំពុងផ្ញើ…");
            A("The answer was sent.", "ចម្លើយត្រូវបានផ្ញើហើយ។");
            A("The answer was sent, but could not be saved here:", "ចម្លើយត្រូវបានផ្ញើហើយ ប៉ុន្តែមិនអាចរក្សាទុកនៅទីនេះបានទេ៖");
            A("The answer was not sent:", "ចម្លើយមិនត្រូវបានផ្ញើទេ៖");
            A("No bot token is saved. Connect the bot in Telegram › Bot Settings… first.",
                "មិនមាន bot token ដែលបានរក្សាទុកទេ។ សូមភ្ជាប់ bot ក្នុង Telegram › ការកំណត់ Bot… ជាមុនសិន។");
            A("The bot is not connected: what students write arrives after Telegram › Connect.",
                "bot មិនបានភ្ជាប់ទេ៖ សារដែលនិស្សិតសរសេរនឹងមកដល់ បន្ទាប់ពី Telegram › ភ្ជាប់។");
            A("The answer you typed was not sent. Close anyway?", "ចម្លើយដែលអ្នកបានវាយមិនទាន់ផ្ញើទេ។ បិទមែនទេ?");
            A("The student blocked the bot, deleted their account, or wrote to another bot. The bot can write to them again once they send it a message.",
                "និស្សិតបានបិទ (block) bot លុបគណនី ឬបានសរសេរទៅ bot ផ្សេង។ bot អាចសរសេរទៅពួកគេវិញ ពេលពួកគេផ្ញើសារមកវា។");

            // ---- Student Photos… (/photo) ----
            A("Student Photos…", "រូបថតពីនិស្សិត…");
            A("Check the photos students sent to the bot with /photo, and put them on their cards or reject them",
                "ពិនិត្យរូបថតដែលនិស្សិតផ្ញើទៅ bot ដោយ /photo ហើយដាក់លើកាត ឬបដិសេធ");
            A("Photos students sent with /photo: compare them with the card photo, then use or reject them",
                "រូបថតដែលនិស្សិតផ្ញើដោយ /photo៖ ប្រៀបធៀបជាមួយរូបលើកាត រួចប្រើ ឬបដិសេធ");
            A("Photo from a student", "រូបថតពីនិស្សិត");
            A("New photo on Telegram for {0}", "រូបថតថ្មីតាម Telegram សម្រាប់ {0}");
            A("Click to check it", "ចុចដើម្បីពិនិត្យ");
            A("Photos from students to check: {0}", "រូបថតពីនិស្សិតដែលត្រូវពិនិត្យ៖ {0}");
            A("Could not save a student's photo to {0}:", "មិនអាចរក្សាទុករូបថតរបស់និស្សិតទៅ {0}៖");
            A("Could not read the photos in {0}:", "មិនអាចអានរូបថតក្នុង {0}៖");
            A("No photo is waiting. Students send /photo to the bot.", "មិនមានរូបថតរង់ចាំទេ។ និស្សិតផ្ញើ /photo ទៅ bot។");
            A("Sent from Telegram by {0}", "ផ្ញើតាម Telegram ដោយ {0}");
            A("On the card now", "រូបលើកាតបច្ចុប្បន្ន");
            A("New photo", "រូបថតថ្មី");
            A("no photo yet", "មិនទាន់មានរូបថត");
            A("cannot be read", "មិនអាចអានបាន");
            A("not found in the loaded list", "រកមិនឃើញក្នុងបញ្ជីដែលបានបើក");
            A("Reason, when you reject it (sent to the student):", "មូលហេតុ ពេលបដិសេធ (ផ្ញើទៅនិស្សិត)៖");
            A("Use This Photo", "ប្រើរូបថតនេះ");
            A("Save it as the student's photo. The photo it replaces is kept in _replaced",
                "រក្សាទុកជារូបថតរបស់និស្សិត។ រូបថតចាស់ត្រូវបានរក្សាទុកក្នុង _replaced");
            A("Delete this photo: the card photo is not changed", "លុបរូបថតនេះ៖ រូបថតលើកាតមិនផ្លាស់ប្ដូរទេ");
            A("The photo could not be saved:", "មិនអាចរក្សាទុករូបថតបានទេ៖");
            A("Reject the photo for {0}? It is deleted, and the card photo is not changed.",
                "បដិសេធរូបថតសម្រាប់ {0}? វានឹងត្រូវលុប ហើយរូបថតលើកាតមិនផ្លាស់ប្ដូរទេ។");
            A("The photo for {0} was rejected.", "រូបថតសម្រាប់ {0} ត្រូវបានបដិសេធ។");

            // ---- Alert, notifications, status line ----
            A("Student correction from Telegram", "សំណើកែព័ត៌មាននិស្សិតពី Telegram");
            A("Correction request from Telegram: {0} — {1}", "សំណើកែព័ត៌មានពី Telegram៖ {0} — {1}");
            A("not in the list", "មិនមានក្នុងបញ្ជី");
            A("The message gives no NPIC-ID: type it on Student Corrections.",
                "សារនេះគ្មានអត្តលេខទេ៖ សូមវាយវានៅក្នុង សំណើកែព័ត៌មាននិស្សិត។");
            A("Click to check it and update the student", "ចុចដើម្បីពិនិត្យ និងកែព័ត៌មាននិស្សិត");
            A("Corrections workbook not updated", "មិនទាន់បានធ្វើបច្ចុប្បន្នភាពឯកសារ Excel សំណើកែព័ត៌មាន");
            A("Student Corrections", "សំណើកែព័ត៌មាននិស្សិត");
            A("No student has sent a correction yet. Students send /update to the bot, " +
              "with the form from Telegram → Copy /update Form for Students.",
                "មិនទាន់មាននិស្សិតណាផ្ញើសំណើកែព័ត៌មាននៅឡើយទេ។ និស្សិតផ្ញើ /update ទៅ bot " +
                "ដោយប្រើទម្រង់ពី Telegram → ចម្លងទម្រង់ /update សម្រាប់និស្សិត។");
            A("The /update form was copied: paste it in your Telegram group.",
                "បានចម្លងទម្រង់ /update៖ សូមបិទភ្ជាប់វាក្នុងក្រុម Telegram របស់អ្នក។");

            // ---- Student Corrections… page (TelegramCorrectionsForm.cs) ----
            A("Student Corrections…", "សំណើកែព័ត៌មាននិស្សិត…");
            A("Check the corrections students sent to the bot with /update, and update their name_kh, name_en, gender and " +
              "date of birth in the student list with one click",
                "ពិនិត្យសំណើកែព័ត៌មានដែលនិស្សិតផ្ញើទៅ bot ដោយ /update ហើយកែ name_kh, name_en, ភេទ និង" +
                "ថ្ងៃខែឆ្នាំកំណើត ក្នុងបញ្ជីនិស្សិត ដោយចុចតែម្ដង");
            A("Corrections students sent to the bot with /update or wrote in the group: check them, then update the student",
                "សំណើកែព័ត៌មានដែលនិស្សិតផ្ញើទៅ bot ដោយ /update ឬសរសេរក្នុងក្រុម៖ ពិនិត្យ រួចកែព័ត៌មាននិស្សិត");
            A("Show updated and rejected", "បង្ហាញសំណើដែលបានកែ និងបានបដិសេធ");
            A("Show updated and rejected ({0})", "បង្ហាញសំណើដែលបានកែ និងបានបដិសេធ ({0})");
            A("Now (in the list)", "បច្ចុប្បន្ន (ក្នុងបញ្ជី)");
            A("New (from the student) — you can change it", "ថ្មី (ពីនិស្សិត) — អាចកែបាន");
            A("Khmer name", "ឈ្មោះខ្មែរ");
            A("Latin name", "ឈ្មោះឡាតាំង");
            A("Phone / note", "ទូរស័ព្ទ / ផ្សេងៗ");
            A("Update Student", "កែព័ត៌មាននិស្សិត");
            A("Reject…", "បដិសេធ…");
            A("Tell the student on Telegram", "ប្រាប់និស្សិតតាម Telegram");
            A("Write the ticked fields (name_kh, name_en, gender, dob) into the student's record, and mark the request updated",
                "សរសេរព័ត៌មានដែលបានធីក (name_kh, name_en, ភេទ, ថ្ងៃកំណើត) ទៅក្នុងទិន្នន័យនិស្សិត ហើយសម្គាល់សំណើថាបានកែ");
            A("Mark the request rejected: nothing is changed", "សម្គាល់សំណើថាបានបដិសេធ៖ មិនមានអ្វីត្រូវបានកែទេ");
            A("Open student-corrections.xlsx: every request, with the values now and the new ones",
                "បើក student-corrections.xlsx៖ សំណើទាំងអស់ ជាមួយតម្លៃបច្ចុប្បន្ន និងតម្លៃថ្មី");
            A("Answer the student's /update message in Telegram: updated, or not accepted",
                "ឆ្លើយតបសារ /update របស់និស្សិតក្នុង Telegram៖ បានកែ ឬមិនទទួលយក");
            A("No correction is waiting", "មិនមានសំណើកំពុងរង់ចាំទេ");
            A("{0} correction is waiting", "មានសំណើ {0} កំពុងរង់ចាំ");
            A("{0} corrections are waiting", "មានសំណើ {0} កំពុងរង់ចាំ");
            A("Rejected", "បានបដិសេធ");
            A("ID not found", "រកមិនឃើញអត្តលេខ");
            A("Private chat", "សារឯកជន");
            A("not found in the loaded student list", "រកមិនឃើញក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុក");
            A("No correction is waiting. Students send /update to the bot.", "មិនមានសំណើកំពុងរង់ចាំទេ។ និស្សិតផ្ញើ /update ទៅ bot។");
            A("{0} on {1}.", "{0} នៅ {1}។");
            A("The date of birth the student typed could not be read: type it as dd-MMM-yyyy, e.g. 15-Mar-2007.",
                "មិនអាចអានថ្ងៃខែឆ្នាំកំណើតដែលនិស្សិតវាយបានទេ៖ សូមវាយជា dd-MMM-yyyy ឧ. 15-Mar-2007។");
            A("This NPIC-ID is not in the loaded student list: check it, or load the list it is in.",
                "អត្តលេខនេះមិនមានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុកទេ៖ សូមពិនិត្យវា ឬផ្ទុកបញ្ជីដែលមាននិស្សិតនេះ។");
            A("Tick the fields to change, then click Update Student.", "ធីកព័ត៌មានដែលត្រូវកែ រួចចុច កែព័ត៌មាននិស្សិត។");
            A("{0}: type the new value, or untick it.", "{0}៖ សូមវាយតម្លៃថ្មី ឬដកការធីកចេញ។");
            A("Type the date of birth as dd-MMM-yyyy, e.g. 15-Mar-2007.", "សូមវាយថ្ងៃខែឆ្នាំកំណើតជា dd-MMM-yyyy ឧ. 15-Mar-2007។");
            A("Tick at least one field to update.", "សូមធីកយ៉ាងហោចណាស់ព័ត៌មានមួយដែលត្រូវកែ។");
            A("Update {0}?", "កែព័ត៌មាន {0}?");
            A("The student could not be updated:", "មិនអាចកែព័ត៌មាននិស្សិតបានទេ៖");
            A("✔  {0} was updated: {1}", "✔  បានកែព័ត៌មាន {0}៖ {1}");
            A("Reject the correction of {0}? Nothing is changed.", "បដិសេធសំណើកែព័ត៌មានរបស់ {0}? មិនមានអ្វីត្រូវបានកែទេ។");
            A("The student is told on Telegram that it was not accepted.", "និស្សិតនឹងត្រូវបានប្រាប់តាម Telegram ថាសំណើមិនត្រូវបានទទួលយក។");
            A("The correction of {0} was rejected.", "បានបដិសេធសំណើកែព័ត៌មានរបស់ {0}។");
            A("No bot token is saved, so the student was not told.", "មិនមាន bot token ទេ ដូច្នេះមិនបានប្រាប់និស្សិតទេ។");
            A("Telling the student on Telegram…", "កំពុងប្រាប់និស្សិតតាម Telegram…");
            A("The student was told on Telegram.", "បានប្រាប់និស្សិតតាម Telegram ហើយ។");
            A("The student could not be told on Telegram:", "មិនអាចប្រាប់និស្សិតតាម Telegram បានទេ៖");

            // ---- Writing the update (MainForm.Telegram.cs) ----
            A("{0} is open in Excel. Close it there, then click Update Student again.",
                "{0} កំពុងបើកក្នុង Excel។ សូមបិទវា រួចចុច កែព័ត៌មាននិស្សិត ម្ដងទៀត។");
            A("saved in {0}, row {1}", "បានរក្សាទុកក្នុង {0} ជួរទី {1}");
            A("Student {0} updated from a Telegram correction ({1}).", "បានកែព័ត៌មាននិស្សិត {0} តាមសំណើពី Telegram ({1})។");
            A("{0} is not in the loaded student list, nor in the Excel file(s) it was loaded from.",
                "{0} មិនមានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុក ហើយក៏មិនមានក្នុងឯកសារ Excel ដែលបានផ្ទុកដែរ។");
            A("{0} is not in the loaded student list. Load the list the student is in, then try again.",
                "{0} មិនមានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុកទេ។ សូមផ្ទុកបញ្ជីដែលមាននិស្សិតនេះ រួចសាកម្ដងទៀត។");
            A("its source", "ប្រភពរបស់វា");
            A("{0} was not found in an Excel workbook Card Studio can change (the list was loaded from {1}).",
                "រកមិនឃើញ {0} ក្នុងឯកសារ Excel ដែល Card Studio អាចកែបានទេ (បញ្ជីត្រូវបានផ្ទុកពី {1})។");
            A("The student list was loaded from {0}, which Card Studio cannot change.",
                "បញ្ជីនិស្សិតត្រូវបានផ្ទុកពី {0} ដែល Card Studio មិនអាចកែបានទេ។");
            A("Change the student in Card Studio only, until the list is loaded again? " +
              "Change it where the list comes from too, or the old values come back.",
                "កែព័ត៌មាននិស្សិតក្នុង Card Studio តែប៉ុណ្ណោះ រហូតដល់ផ្ទុកបញ្ជីម្ដងទៀតឬ? " +
                "សូមកែនៅប្រភពបញ្ជីផងដែរ បើមិនដូច្នេះទេ តម្លៃចាស់នឹងត្រឡប់មកវិញ។");
            A("changed in Card Studio only, not where the list comes from", "បានកែក្នុង Card Studio តែប៉ុណ្ណោះ មិនមែននៅប្រភពបញ្ជីទេ");

            // ---- Corrections from an imported chat export (MainForm.Telegram.cs, TelegramImportForm.cs) ----
            A("No NPIC-ID", "គ្មានអត្តលេខ");
            A("The student's NPIC-ID. A message from an imported chat export gives none: type it, then press Enter",
                "អត្តលេខនិស្សិត។ សារពីប្រវត្តិសារដែលបាននាំចូល មិនមានអត្តលេខទេ៖ សូមវាយវា រួចចុច Enter");
            A("The message gives no NPIC-ID: type it here", "សារនេះគ្មានអត្តលេខទេ៖ សូមវាយវានៅទីនេះ");
            A("This message from the group gives no NPIC-ID, and no one student in the loaded list has the names in it. " +
              "Find the student (the row number is in the note), type their NPIC-ID above and press Enter.",
                "សារពីក្រុមនេះគ្មានអត្តលេខទេ ហើយគ្មាននិស្សិតតែម្នាក់ក្នុងបញ្ជីដែលបានផ្ទុក មានឈ្មោះដូចក្នុងសារនោះទេ។ " +
                "សូមរកនិស្សិត (លេខរៀងមាននៅក្នុងកំណត់សម្គាល់) វាយអត្តលេខរបស់គេខាងលើ រួចចុច Enter។");
            A("The values were read again for this student: check them, then click Update Student.",
                "តម្លៃត្រូវបានអានម្ដងទៀតសម្រាប់និស្សិតនេះ៖ សូមពិនិត្យ រួចចុច កែព័ត៌មាននិស្សិត។");
            A("Type the student's NPIC-ID first, then press Enter.", "សូមវាយអត្តលេខនិស្សិតជាមុនសិន រួចចុច Enter។");
            A("The student was not told: the request is from a chat export of a group the bot does not read.",
                "មិនបានជូនដំណឹងនិស្សិតទេ៖ សំណើនេះមកពីប្រវត្តិសារនៃក្រុមដែល bot មិនអាន។");
            A("Add the {0} correction messages to Student Corrections (wrong names, gender, date of birth…)",
                "បន្ថែមសារកែព័ត៌មានចំនួន {0} ទៅសំណើកែព័ត៌មាននិស្សិត (ឈ្មោះខុស ភេទ ថ្ងៃខែឆ្នាំកំណើត…)");
            A("Student corrections from the chat export", "សំណើកែព័ត៌មាននិស្សិតពីប្រវត្តិសារ");
            A("{0} corrections were added to Student Corrections.", "បានបន្ថែមសំណើកែព័ត៌មាន {0} ទៅសំណើកែព័ត៌មាននិស្សិត។");
            A("{0} of them need the student's NPIC-ID: the message does not give it.",
                "{0} ក្នុងចំណោមនោះ ត្រូវការអត្តលេខនិស្សិត៖ សារមិនមានអត្តលេខទេ។");
            A("Their corrections were in Student Corrections already.", "សំណើកែព័ត៌មានរបស់ពួកគេ មានក្នុងសំណើកែព័ត៌មាននិស្សិតរួចហើយ។");

            // ---- Reader (Services\TelegramReaderService.cs) ----
            A("Could not save a student's correction to {0}:", "មិនអាចរក្សាទុកសំណើកែព័ត៌មានរបស់និស្សិតទៅ {0} បានទេ៖");
            A("{0} could not be written (is it open in Excel?). The request is saved and will be in it next time.",
                "មិនអាចសរសេរ {0} បានទេ (តើវាកំពុងបើកក្នុង Excel ឬ?)។ សំណើត្រូវបានរក្សាទុក ហើយនឹងមានក្នុងវាពេលក្រោយ។");
        }
    }
}
