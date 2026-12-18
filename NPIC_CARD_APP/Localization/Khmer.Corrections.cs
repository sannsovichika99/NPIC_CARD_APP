namespace NPIC_CARD_APP
{
    // Student corrections sent to the Telegram bot with /update (Services\StudentCorrections.cs, MainForm.Telegram.cs,
    // TelegramCorrectionToast.cs). What the bot answers the students is always Khmer and is not in this table.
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

            // ---- Alert, notifications, status line ----
            A("Student correction from Telegram", "សំណើកែព័ត៌មាននិស្សិតពី Telegram");
            A("Correction request from Telegram: {0} — {1}", "សំណើកែព័ត៌មានពី Telegram៖ {0} — {1}");
            A("not in the list", "មិនមានក្នុងបញ្ជី");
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
            A("Corrections students sent to the bot with /update: check them, then update the student",
                "សំណើកែព័ត៌មានដែលនិស្សិតផ្ញើទៅ bot ដោយ /update៖ ពិនិត្យ រួចកែព័ត៌មាននិស្សិត");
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

            // ---- Reader (Services\TelegramReaderService.cs) ----
            A("Could not save a student's correction to {0}:", "មិនអាចរក្សាទុកសំណើកែព័ត៌មានរបស់និស្សិតទៅ {0} បានទេ៖");
            A("{0} could not be written (is it open in Excel?). The request is saved and will be in it next time.",
                "មិនអាចសរសេរ {0} បានទេ (តើវាកំពុងបើកក្នុង Excel ឬ?)។ សំណើត្រូវបានរក្សាទុក ហើយនឹងមានក្នុងវាពេលក្រោយ។");
        }
    }
}
