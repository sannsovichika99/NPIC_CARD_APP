namespace NPIC_CARD_APP
{
    // Student Gallery, Print History and RFID Cards pages.
    internal static partial class KhmerStrings
    {
        private static void Students()
        {
            // ---- Student Gallery ----
            A("Student Gallery", "វិចិត្រសាលនិស្សិត");
            A("Photos and print status of every student", "រូបថត និងស្ថានភាពបោះពុម្ពរបស់និស្សិតគ្រប់រូប");
            A("Search ID, name or faculty…  (Ctrl+F)", "ស្វែងរកអត្តលេខ ឈ្មោះ ឬមហាវិទ្យាល័យ…  (Ctrl+F)");
            A("All students", "និស្សិតទាំងអស់");
            A("Missing photo", "ខ្វះរូបថត");
            A("Not printed yet", "មិនទាន់បោះពុម្ព");
            A("Partly printed", "បោះពុម្ពខ្លះ");
            A("Fully printed", "បោះពុម្ពពេញលេញ");
            A("Fee paid", "បានបង់ថ្លៃសិក្សា");
            A("Fee not paid", "មិនទាន់បង់ថ្លៃសិក្សា");
            A("No fee status", "គ្មានស្ថានភាពបង់ថ្លៃ");
            A("Fee status", "ស្ថានភាពបង់ថ្លៃ");
            A("The student list has no fee_status column.", "បញ្ជីនិស្សិតគ្មានជួរឈរ fee_status ទេ។");
            A("Add a fee_status column to the list (Paid / Unpaid), then import it again to use the fee filters.",
                "បន្ថែមជួរឈរ fee_status ទៅក្នុងបញ្ជី (Paid / Unpaid) រួចនាំចូលម្ដងទៀត ដើម្បីប្រើតម្រងបង់ថ្លៃ។");
            A("Show", "បង្ហាញ");
            A("Reload Photos (F5)", "ផ្ទុករូបថតឡើងវិញ (F5)");
            A("No photo", "គ្មានរូបថត");
            A("Loading…", "កំពុងផ្ទុក…");
            A("Select in List", "ជ្រើសក្នុងបញ្ជី");
            A("Select {0} in List", "ជ្រើស {0} ក្នុងបញ្ជី");
            A("Choose at most {0} students", "ជ្រើសបានច្រើនបំផុត {0} នាក់");
            A("You can choose at most {0} students: one card per tray slot.",
                "អ្នកអាចជ្រើសនិស្សិតបានច្រើនបំផុត {0} នាក់៖ កាតមួយក្នុងមួយរន្ធថាស។");
            A("Open Photo", "បើករូបថត");
            A("Show in Folder", "បង្ហាញក្នុងថត");
            A("Remove Background… (Ctrl+B)", "លុបផ្ទៃខាងក្រោយ… (Ctrl+B)");
            A("Edit Photo… (Ctrl+R)", "កែរូបថត… (Ctrl+R)");
            A("No students loaded.", "មិនទាន់ផ្ទុកនិស្សិតទេ។");
            A("Import a student list in the main window first.", "សូមនាំចូលបញ្ជីនិស្សិតក្នុងផ្ទាំងមេជាមុនសិន។");
            A("No students match the search or the “Show” filter.", "គ្មាននិស្សិតត្រូវនឹងការស្វែងរក ឬតម្រង “បង្ហាញ” ទេ។");
            A("{0} of {1} students shown   ·   {2} with photo, {3} missing   ·   {4} fully printed   ·   Photo folder: {5}",
                "បង្ហាញនិស្សិត {0} ក្នុងចំណោម {1}   ·   មានរូបថត {2} ខ្វះ {3}   ·   បោះពុម្ពពេញលេញ {4}   ·   ថតរូបថត៖ {5}");
            A("(not chosen)", "(មិនទាន់ជ្រើស)");
            A("Gen {0}", "ជំនាន់ {0}");
            A("NO PHOTO", "គ្មានរូបថត");
            A("NOT PRINTED", "មិនទាន់បោះពុម្ព");
            A("FRONT ✓", "មុខ ✓");
            A("FRONT –", "មុខ –");
            A("BACK ✓", "ក្រោយ ✓");
            A("BACK –", "ក្រោយ –");
            A("REPRINTED", "បោះពុម្ពឡើងវិញ");
            A("Generation", "ជំនាន់");
            A("Printed", "បានបោះពុម្ព");
            A("Missing — expected {0}.jpg / .png", "ខ្វះ — ត្រូវមាន {0}.jpg / .png");
            A("Front {0}×, Back {1}×\nLast {2}", "មុខ {0}× ក្រោយ {1}×\nចុងក្រោយ {2}");
            A("Could not open the photo", "មិនអាចបើករូបថតបានទេ");
            A("Could not open the folder", "មិនអាចបើកថតបានទេ");

            // ---- Print History ----
            A("Every card side sent to the printer", "រាល់ផ្នែកកាតដែលបានផ្ញើទៅម៉ាស៊ីនបោះពុម្ព");
            A("Search ID, name, faculty, RFID… (Ctrl+F)", "ស្វែងរកអត្តលេខ ឈ្មោះ មហាវិទ្យាល័យ RFID… (Ctrl+F)");
            A("All", "ទាំងអស់");
            A("Every print", "រាល់ការបោះពុម្ព");
            A("Per student", "តាមនិស្សិត");
            A("From", "ពី");
            A("To", "ដល់");
            A("View", "មើល");
            A("Reload (F5)", "ផ្ទុកឡើងវិញ (F5)");
            A("Export CSV…", "នាំចេញ CSV…");
            A("Delete Selected", "លុបដែលបានជ្រើស");
            A("Clear History…", "សម្អាតប្រវត្តិ…");
            A("Untick to show prints from any date", "ដោះធីក ដើម្បីបង្ហាញការបោះពុម្ពពីគ្រប់កាលបរិច្ឆេទ");
            A("Untick to show prints up to today", "ដោះធីក ដើម្បីបង្ហាញការបោះពុម្ពរហូតដល់ថ្ងៃនេះ");
            A("Every print = one row per card side sent to the printer.\n" +
              "Per student = one row per student with front / back counts.",
                "រាល់ការបោះពុម្ព = មួយជួរសម្រាប់ផ្នែកកាតនីមួយៗដែលបានផ្ញើទៅម៉ាស៊ីនបោះពុម្ព។\n" +
                "តាមនិស្សិត = មួយជួរសម្រាប់និស្សិតម្នាក់ៗ ជាមួយចំនួនផ្នែកមុខ / ក្រោយ។");
            A("Remove the selected entries from the history (Del). The cards are not affected.",
                "ដកធាតុដែលបានជ្រើសចេញពីប្រវត្តិ (Del)។ កាតមិនមានការប៉ះពាល់ទេ។");
            A("Save the rows shown now as a CSV file for Excel", "រក្សាទុកជួរដែលបង្ហាញឥឡូវជាឯកសារ CSV សម្រាប់ Excel");
            A("Could not read the print history:", "មិនអាចអានប្រវត្តិបោះពុម្ពបានទេ៖");
            A("{0} card side(s) printed for {1} student(s)  ·  {2} front, {3} back{4}{5}\n{6}",
                "បានបោះពុម្ព {0} ផ្នែកកាត សម្រាប់និស្សិត {1} នាក់  ·  មុខ {2} ក្រោយ {3}{4}{5}\n{6}");
            A("   ·   filtered from {0} total", "   ·   ត្រងពីសរុប {0}");
            A("Double-click a row to select the student in the main list.   Saved in {0}",
                "ចុចពីរដងលើជួរ ដើម្បីជ្រើសនិស្សិតក្នុងបញ្ជីមេ។   រក្សាទុកក្នុង {0}");
            A("Double-click a row to select the student in the main list.", "ចុចពីរដងលើជួរ ដើម្បីជ្រើសនិស្សិតក្នុងបញ្ជីមេ។");
            A("No cards printed yet.", "មិនទាន់បានបោះពុម្ពកាតទេ។");
            A("Every card side sent with  Print Selected  is recorded here.",
                "រាល់ផ្នែកកាតដែលបានផ្ញើដោយ  បោះពុម្ពដែលបានជ្រើស  ត្រូវបានកត់ត្រានៅទីនេះ។");
            A("No prints match the filters.", "គ្មានការបោះពុម្ពត្រូវនឹងតម្រងទេ។");
            A("Clear the search or untick the From / To dates.", "សម្អាតការស្វែងរក ឬដោះធីកកាលបរិច្ឆេទ ពី / ដល់។");
            A("Student ID", "អត្តលេខ");
            A("Slot", "រន្ធ");
            A("User", "អ្នកប្រើ");
            A("First printed", "បោះពុម្ពដំបូង");
            A("Last printed", "បោះពុម្ពចុងក្រោយ");
            A("Done (reprinted)", "រួចរាល់ (បោះពុម្ពឡើងវិញ)");
            A("Done", "រួចរាល់");
            A("Back missing", "ខ្វះផ្នែកក្រោយ");
            A("Front missing", "ខ្វះផ្នែកមុខ");
            A("{0} is not in the student list that is loaded now.", "{0} មិនមាននៅក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុកឥឡូវនេះទេ។");
            A("Import the list that contains this student, then try again.", "នាំចូលបញ្ជីដែលមាននិស្សិតនេះ រួចព្យាយាមម្ដងទៀត។");
            A("Delete this entry from the print history?", "លុបធាតុនេះចេញពីប្រវត្តិបោះពុម្ព?");
            A("Delete {0} entries from the print history?", "លុបធាតុ {0} ចេញពីប្រវត្តិបោះពុម្ព?");
            A("Delete ALL {0} entries from the print history?", "លុបធាតុទាំងអស់ {0} ចេញពីប្រវត្តិបោះពុម្ព?");
            A("Use Export CSV… first if you want to keep a copy. This cannot be undone.",
                "ប្រើ នាំចេញ CSV… ជាមុន ប្រសិនបើអ្នកចង់រក្សាច្បាប់ចម្លង។ សកម្មភាពនេះមិនអាចត្រឡប់វិញបានទេ។");
            A("Could not save the print history:", "មិនអាចរក្សាទុកប្រវត្តិបោះពុម្ពបានទេ៖");
            A("Export print history", "នាំចេញប្រវត្តិបោះពុម្ព");
            A("Could not open the folder:", "មិនអាចបើកថតបានទេ៖");

            // ---- RFID Cards ----
            A("Card numbers saved for printed cards  ·  {0}", "លេខកាតដែលបានរក្សាទុកសម្រាប់កាតដែលបានបោះពុម្ព  ·  {0}");
            A("Search ID, name, card number… (Ctrl+F)", "ស្វែងរកអត្តលេខ ឈ្មោះ លេខកាត… (Ctrl+F)");
            A("Saved cards", "កាតដែលបានរក្សាទុក");
            A("Loaded students without a card", "និស្សិតដែលបានផ្ទុក តែគ្មានកាត");
            A("Copy Card No.", "ចម្លងលេខកាត");
            A("Open in Excel", "បើកក្នុង Excel");
            A("Saved cards = every card number in the RFID file.\n" +
              "Loaded students without a card = students in the main list whose card has not been tapped yet.",
                "កាតដែលបានរក្សាទុក = រាល់លេខកាតក្នុងឯកសារ RFID។\n" +
                "និស្សិតដែលបានផ្ទុក តែគ្មានកាត = និស្សិតក្នុងបញ្ជីមេ ដែលកាតរបស់ពួកគេមិនទាន់បានប៉ះ។");
            A("Copy the card numbers of the selected rows (Ctrl+C)", "ចម្លងលេខកាតនៃជួរដែលបានជ្រើស (Ctrl+C)");
            A("Remove the selected cards from the RFID file (Del), with the reason. The card numbers are kept in the card history; " +
              "lost cards are blocked.",
                "ដកកាតដែលបានជ្រើសចេញពីឯកសារ RFID (Del) ជាមួយមូលហេតុ។ លេខកាតត្រូវបានរក្សាទុកក្នុងប្រវត្តិកាត ហើយកាតដែលបាត់ត្រូវបានបិទ។");
            A("Could not read the RFID file:", "មិនអាចអានឯកសារ RFID បានទេ៖");
            A("No student list loaded", "មិនទាន់ផ្ទុកបញ្ជីនិស្សិត");
            A("{0} of {1} loaded students have a card", "និស្សិត {0} ក្នុងចំណោម {1} ដែលបានផ្ទុក មានកាត");
            A("{0} card(s) saved  ·  {1}{2}{3}\nDouble-click a row to select the student in the main list.",
                "បានរក្សាទុកកាត {0}  ·  {1}{2}{3}\nចុចពីរដងលើជួរ ដើម្បីជ្រើសនិស្សិតក្នុងបញ្ជីមេ។");
            A("  ·  {0} match the search", "  ·  {0} ត្រូវនឹងការស្វែងរក");
            A("  ·  {0} card number(s) saved for more than one student (red) — fix them in Excel",
                "  ·  លេខកាត {0} ត្រូវបានរក្សាទុកសម្រាប់និស្សិតច្រើនជាងម្នាក់ (ក្រហម) — កែវាក្នុង Excel");
            A("No student list is loaded.", "មិនទាន់ផ្ទុកបញ្ជីនិស្សិតទេ។");
            A("Import the students first to see who still needs a card.", "នាំចូលនិស្សិតជាមុនសិន ដើម្បីមើលថាអ្នកណានៅត្រូវការកាត។");
            A("No students without a card match the search.", "គ្មាននិស្សិតគ្មានកាត ដែលត្រូវនឹងការស្វែងរកទេ។");
            A("Every loaded student has a card saved. ✓", "និស្សិតដែលបានផ្ទុកទាំងអស់មានកាតបានរក្សាទុក។ ✓");
            A("No RFID cards saved yet.", "មិនទាន់មានកាត RFID បានរក្សាទុកទេ។");
            A("After printing, tap each card on the reader on the RFID tab of the main window.",
                "ក្រោយបោះពុម្ព ប៉ះកាតនីមួយៗលើឧបករណ៍អាន នៅផ្ទាំង RFID នៃផ្ទាំងមេ។");
            A("No cards match the search.", "គ្មានកាតត្រូវនឹងការស្វែងរកទេ។");
            A("Today", "ថ្ងៃនេះ");
            A("Yesterday", "ម្សិលមិញ");
            A("All dates", "គ្រប់កាលបរិច្ឆេទ");
            A("Last 7 days", "៧ ថ្ងៃចុងក្រោយ");
            A("Last 30 days", "៣០ ថ្ងៃចុងក្រោយ");
            A("This month", "ខែនេះ");
            A("Last month", "ខែមុន");
            A("Show only the cards saved (tapped) in this period: pick a quick choice, " +
              "or the first and the last day on the calendar",
                "បង្ហាញតែកាតដែលបានរក្សាទុក (បានប៉ះ) ក្នុងរយៈពេលនេះ៖ ជ្រើសជម្រើសរហ័ស ឬថ្ងៃដំបូង និងថ្ងៃចុងក្រោយលើប្រតិទិន");
            A("All generations", "គ្រប់ជំនាន់");
            A("Don't group", "មិនដាក់ជាក្រុម");
            A("Group by saved date", "ដាក់ជាក្រុមតាមថ្ងៃរក្សាទុក");
            A("No saved date", "គ្មានថ្ងៃរក្សាទុក");
            A("No cards of this generation were saved in this period.", "គ្មានកាតនៃជំនាន់នេះ បានរក្សាទុកក្នុងរយៈពេលនេះទេ។");
            A("No cards were saved in this period.", "គ្មានកាតបានរក្សាទុកក្នុងរយៈពេលនេះទេ។");
            A("No cards saved in this period match the search.", "គ្មានកាតដែលបានរក្សាទុកក្នុងរយៈពេលនេះ ត្រូវនឹងការស្វែងរកទេ។");
            A("Show only the students of this generation (gen_no)", "បង្ហាញតែនិស្សិតនៃជំនាន់នេះ (gen_no)");
            A("No cards saved for this generation.", "គ្មានកាតបានរក្សាទុកសម្រាប់ជំនាន់នេះទេ។");
            A("No cards of this generation match the search.", "គ្មានកាតនៃជំនាន់នេះ ត្រូវនឹងការស្វែងរកទេ។");
            A("Every loaded student of this generation has a card saved. ✓",
                "និស្សិតដែលបានផ្ទុកទាំងអស់នៃជំនាន់នេះ មានកាតបានរក្សាទុក។ ✓");
            A("  ·  {0} shown ({1})", "  ·  បង្ហាញ {0} ({1})");

            A("Group by generation", "ដាក់ជាក្រុមតាមជំនាន់");
            A("Group by saved date = one group per day the cards were saved (Saved cards view).\n" +
              "Group by generation = one group per gen_no (of the RFID file, or of the loaded student list when it is empty).\n" +
              "Click a group heading (or press Space on it) to collapse or expand it.",
                "ដាក់ជាក្រុមតាមថ្ងៃរក្សាទុក = ក្រុមមួយសម្រាប់ថ្ងៃនីមួយៗដែលកាតត្រូវបានរក្សាទុក (ទិដ្ឋភាពកាតដែលបានរក្សាទុក)។\n" +
                "ដាក់ជាក្រុមតាមជំនាន់ = ក្រុមមួយសម្រាប់ gen_no នីមួយៗ (នៃឯកសារ RFID ឬនៃបញ្ជីនិស្សិតដែលបានផ្ទុក ពេលវាទទេ)។\n" +
                "ចុចលើចំណងជើងក្រុម (ឬចុច Space) ដើម្បីបង្រួម ឬពង្រីកវា។");
            A("Generation {0}", "ជំនាន់ទី {0}");
            A("No generation", "គ្មានជំនាន់");
            A("Not in the loaded student list", "មិនមានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុក");
            A("{0} card(s)", "កាត {0}");
            A("{0} student(s) without a card", "និស្សិត {0} នាក់គ្មានកាត");

            // ---- RFID Cards: scan a card ----
            A("Scan", "ស្កេន");
            A("Tap a card on the reader…", "ប៉ះកាតលើឧបករណ៍អាន…");
            A("Tap a card on the reader (it can also be tapped while the list has the focus).\n" +
              "A saved card: its row is shown.\n" +
              "A new card: select the student in “Loaded students without a card” first — the card is saved " +
              "for that student and the register row is copied.",
                "ប៉ះកាតលើឧបករណ៍អាន (អាចប៉ះពេលកំពុងនៅលើបញ្ជីក៏បាន)។\n" +
                "កាតដែលបានរក្សាទុក៖ បង្ហាញជួររបស់វា។\n" +
                "កាតថ្មី៖ ជ្រើសនិស្សិតក្នុង “និស្សិតដែលបានផ្ទុក តែគ្មានកាត” ជាមុនសិន — កាតត្រូវបានរក្សាទុកសម្រាប់និស្សិតនោះ " +
                "ហើយជួរចុះឈ្មោះត្រូវបានចម្លង។");
            A("“{0}” is not an RFID card number. Tap the card again.", "“{0}” មិនមែនជាលេខកាត RFID ទេ។ ប៉ះកាតម្ដងទៀត។");
            A("Card {0} belongs to {1}  ·  saved {2}", "កាត {0} ជារបស់ {1}  ·  បានរក្សាទុក {2}");
            A("Card {0} is not saved for any student. To add it: choose “Loaded students without a card”, " +
              "select the student, then tap the card again.",
                "កាត {0} មិនទាន់រក្សាទុកសម្រាប់និស្សិតណាទេ។ ដើម្បីបន្ថែម៖ ជ្រើស “និស្សិតដែលបានផ្ទុក តែគ្មានកាត” " +
                "ជ្រើសនិស្សិត រួចប៉ះកាតម្ដងទៀត។");
            A("Save RFID card {0} for {1}?", "រក្សាទុកកាត RFID {0} សម្រាប់ {1}?");
            A("This student has no printed card in the print history.", "និស្សិតនេះគ្មានកាតបានបោះពុម្ពក្នុងប្រវត្តិបោះពុម្ពទេ។");
            A("Not saved: card {0} for {1}.", "មិនបានរក្សាទុក៖ កាត {0} សម្រាប់ {1}។");
            A("{0} already has RFID card {1}.\n\nReplace it with {2}?", "{0} មានកាត RFID {1} រួចហើយ។\n\nជំនួសវាដោយ {2}?");
            A("Not saved: kept card {0} for {1}.", "មិនបានរក្សាទុក៖ រក្សាកាត {0} សម្រាប់ {1}។");

            // ---- Replace RFID Card (reason for the card history) ----
            A("Replace RFID Card", "ជំនួសកាត RFID");
            A("Replace it with {0}? The old card number is kept in the card history.",
                "ជំនួសវាដោយ {0}? លេខកាតចាស់ត្រូវបានរក្សាទុកក្នុងប្រវត្តិកាត។");
            A("Why is the card replaced?", "ហេតុអ្វីបានជាជំនួសកាត?");
            A("Lost (the card is blocked from now on)", "បាត់ (កាតត្រូវបានបិទចាប់ពីពេលនេះ)");
            A("Damaged", "ខូច");
            A("Reprinted (new design or misprint)", "បោះពុម្ពឡើងវិញ (ម៉ូដថ្មី ឬបោះពុម្ពខុស)");
            A("Correction (the wrong card was saved)", "កែតម្រូវ (បានរក្សាទុកកាតខុស)");
            A("Other (write a note)", "ផ្សេងៗ (សរសេរកំណត់ចំណាំ)");
            A("Note (optional), e.g. receipt number", "កំណត់ចំណាំ (មិនចាំបាច់) ឧ. លេខបង្កាន់ដៃ");
            A("Replace Card", "ជំនួសកាត");
            A("Keep Old Card", "រក្សាកាតចាស់");
            A("Choose a reason.", "សូមជ្រើសមូលហេតុ។");
            A("Write a note that says why.", "សូមសរសេរកំណត់ចំណាំអំពីមូលហេតុ។");

            // ---- RFID Card History ----
            A("RFID Card History", "ប្រវត្តិកាត RFID");
            A("History…", "ប្រវត្តិ…");
            A("Card History…", "ប្រវត្តិកាត…");
            A("The cards the selected student had before: replaced, deleted, lost (no student selected: every student)",
                "កាតដែលនិស្សិតដែលបានជ្រើសធ្លាប់មាន៖ បានជំនួស បានលុប បាត់ (មិនបានជ្រើសនិស្សិត៖ និស្សិតទាំងអស់)");
            A("The cards the selected student had before: replaced, deleted, lost. With no row selected: every student.",
                "កាតដែលនិស្សិតដែលបានជ្រើសធ្លាប់មាន៖ បានជំនួស បានលុប បាត់។ មិនបានជ្រើសជួរ៖ និស្សិតទាំងអស់។");
            A("Search ID, name, card number, reason… (Ctrl+F)", "ស្វែងរក ID ឈ្មោះ លេខកាត មូលហេតុ… (Ctrl+F)");
            A("Show All Students", "បង្ហាញនិស្សិតទាំងអស់");
            A("Show the card changes of every student (double-click a row to see one student again)",
                "បង្ហាញការផ្លាស់ប្ដូរកាតរបស់និស្សិតទាំងអស់ (ចុចពីរដងលើជួរ ដើម្បីមើលនិស្សិតម្នាក់ម្ដងទៀត)");
            A("Every student", "និស្សិតទាំងអស់");
            A("When", "ពេលវេលា");
            A("Change", "ការផ្លាស់ប្ដូរ");
            A("Old card", "កាតចាស់");
            A("New card", "កាតថ្មី");
            A("Reason", "មូលហេតុ");
            A("Replaced", "បានជំនួស");
            A("Deleted", "បានលុប");
            A("Saved again", "បានរក្សាទុកម្ដងទៀត");
            A("Lost", "បាត់");
            A("Lost · blocked", "បាត់ · ត្រូវបានបិទ");
            A("Reprinted", "បោះពុម្ពឡើងវិញ");
            A("Correction", "កែតម្រូវ");
            A("Left or graduated", "បានឈប់ ឬបញ្ចប់ការសិក្សា");
            A("Unblocked by an administrator", "បានបើកវិញដោយអ្នកគ្រប់គ្រង");
            A("No card change matches “{0}”.", "គ្មានការផ្លាស់ប្ដូរកាតណាត្រូវនឹង “{0}” ទេ។");
            A("No card change has been recorded for {0}.", "មិនទាន់មានការផ្លាស់ប្ដូរកាតណាត្រូវបានកត់ត្រាសម្រាប់ {0} ទេ។");
            A("No card change has been recorded yet.", "មិនទាន់មានការផ្លាស់ប្ដូរកាតណាត្រូវបានកត់ត្រាទេ។");
            A("Changes are recorded when a card is replaced or deleted.", "ការផ្លាស់ប្ដូរត្រូវបានកត់ត្រា នៅពេលកាតត្រូវបានជំនួស ឬលុប។");
            A("Card now: {0}", "កាតបច្ចុប្បន្ន៖ {0}");
            A("none", "គ្មាន");
            A("{0} change(s)", "ការផ្លាស់ប្ដូរ {0}");
            A("{0} card(s) lost, {1} still blocked", "កាតបាត់ {0} នៅតែបិទ {1}");
            A("{0} card(s) blocked as lost", "កាត {0} ត្រូវបានបិទថាបាត់");
            A("Double-click a row to see that student only.", "ចុចពីរដងលើជួរ ដើម្បីមើលតែនិស្សិតនោះ។");
            A("No card change has been recorded yet, so the history file does not exist:",
                "មិនទាន់មានការផ្លាស់ប្ដូរកាតណាត្រូវបានកត់ត្រាទេ ដូច្នេះឯកសារប្រវត្តិមិនទាន់មាន៖");
            A("Close the history file in Excel before replacing or deleting a card: Excel locks it, so cards cannot be replaced or deleted while it is open.",
                "សូមបិទឯកសារប្រវត្តិក្នុង Excel មុនពេលជំនួស ឬលុបកាត៖ Excel ចាក់សោវា ដូច្នេះមិនអាចជំនួស ឬលុបកាតបានទេ ពេលវាកំពុងបើក។");

            // ---- Delete RFID Card (reason for the card history) ----
            A("Delete RFID Card", "លុបកាត RFID");
            A("Delete RFID Cards", "លុបកាត RFID");
            A("{0} card(s) selected", "បានជ្រើសកាត {0}");
            A("The card numbers are removed from the RFID file and kept in the card history.",
                "លេខកាតត្រូវបានដកចេញពីឯកសារ RFID ហើយរក្សាទុកក្នុងប្រវត្តិកាត។");
            A("Why is the card deleted?", "ហេតុអ្វីបានជាលុបកាត?");
            A("Why are the cards deleted?", "ហេតុអ្វីបានជាលុបកាតទាំងនេះ?");
            A("The student left or graduated", "និស្សិតបានឈប់ ឬបញ្ចប់ការសិក្សា");
            A("Delete Card", "លុបកាត");
            A("Delete Cards", "លុបកាត");
            A("{0} card(s) deleted and kept in the card history.", "បានលុបកាត {0} ហើយរក្សាទុកក្នុងប្រវត្តិកាត។");
            A("They are blocked as lost.", "កាតទាំងនេះត្រូវបានបិទថាបាត់។");

            // ---- Lost cards are blocked ----
            A("RFID card {0} was reported lost by {1} on {2}.", "កាត RFID {0} ត្រូវបានរាយការណ៍ថាបាត់ដោយ {1} នៅ {2}។");
            A("A lost card cannot be saved for any student: give the student a new card.",
                "កាតដែលបាត់មិនអាចរក្សាទុកសម្រាប់និស្សិតណាម្នាក់បានទេ៖ សូមផ្ដល់កាតថ្មីដល់និស្សិត។");
            A("If the card was marked lost by mistake, ask an administrator to save it.",
                "ប្រសិនបើកាតត្រូវបានកត់ថាបាត់ដោយច្រឡំ សូមស្នើអ្នកគ្រប់គ្រងឱ្យរក្សាទុកវា។");
            A("A lost card should not be used again: whoever found it could use it.",
                "កាតដែលបាត់មិនគួរប្រើម្ដងទៀតទេ៖ អ្នកដែលរើសបានអាចប្រើវាបាន។");
            A("Save it anyway? Only do this if the card was marked lost by mistake.",
                "នៅតែរក្សាទុកឬ? ធ្វើបែបនេះតែក្នុងករណីកាតត្រូវបានកត់ថាបាត់ដោយច្រឡំប៉ុណ្ណោះ។");

            // ---- Export Lost Cards (for the gate system) ----
            A("Export Lost Cards…", "នាំចេញកាតដែលបាត់…");
            A("Export Lost Cards", "នាំចេញកាតដែលបាត់");
            A("Lost cards for the gate (.xlsx / .csv)…", "កាតដែលបាត់សម្រាប់ទ្វារ (.xlsx / .csv)…");
            A("Save the RFID cards reported lost, so the gate and attendance systems can block them",
                "រក្សាទុកកាត RFID ដែលត្រូវបានរាយការណ៍ថាបាត់ ដើម្បីឱ្យប្រព័ន្ធទ្វារ និងវត្តមានអាចបិទវាបាន");
            A("Save the RFID cards reported lost, so the gate and attendance systems can block them (.xlsx or .csv)",
                "រក្សាទុកកាត RFID ដែលត្រូវបានរាយការណ៍ថាបាត់ ដើម្បីឱ្យប្រព័ន្ធទ្វារ និងវត្តមានអាចបិទវាបាន (.xlsx ឬ .csv)");
            A("Export lost RFID cards", "នាំចេញកាត RFID ដែលបាត់");
            A("Could not read the RFID card history file:", "មិនអាចអានឯកសារប្រវត្តិកាត RFID បានទេ៖");
            A("No RFID card has been reported lost, so there is nothing to export.",
                "មិនទាន់មានកាត RFID ណាត្រូវបានរាយការណ៍ថាបាត់ទេ ដូច្នេះគ្មានអ្វីត្រូវនាំចេញទេ។");
            A("A card is reported lost when it is replaced with the reason Lost.",
                "កាតត្រូវបានរាយការណ៍ថាបាត់ នៅពេលវាត្រូវបានជំនួសដោយមូលហេតុ «បាត់»។");
            A("That is the RFID file or its card history. Choose another file name for the export.",
                "នោះជាឯកសារ RFID ឬប្រវត្តិកាតរបស់វា។ សូមជ្រើសឈ្មោះឯកសារផ្សេងសម្រាប់ការនាំចេញ។");
            A("{0} lost card(s) are saved to:\n{1}", "កាតដែលបាត់ {0} ត្រូវបានរក្សាទុកទៅ៖\n{1}");
            A("Import this list into the gate system so these cards stop working there too.",
                "សូមនាំចូលបញ្ជីនេះទៅប្រព័ន្ធទ្វារ ដើម្បីឱ្យកាតទាំងនេះឈប់ដំណើរការនៅទីនោះដែរ។");
            A("Not saved: card {0} belongs to student {1}.", "មិនបានរក្សាទុក៖ កាត {0} ជារបស់និស្សិត {1}។");
            A("RFID card {0} is already saved for student {1}.\n\nNothing was changed.",
                "កាត RFID {0} បានរក្សាទុកសម្រាប់និស្សិត {1} រួចហើយ។\n\nគ្មានអ្វីត្រូវបានផ្លាស់ប្ដូរទេ។");
            A("✓ Card {0} saved for {1}", "✓ បានរក្សាទុកកាត {0} សម្រាប់ {1}");
            A("Register row copied: paste it in the sheet (Ctrl+V).", "បានចម្លងជួរចុះឈ្មោះ៖ បិទភ្ជាប់វាក្នុងសន្លឹក (Ctrl+V)។");
            A("Could not copy the register row: the clipboard is in use.", "មិនអាចចម្លងជួរចុះឈ្មោះបានទេ៖ ក្ដារតម្បៀតខ្ទាស់កំពុងប្រើ។");
            A("Not saved:", "មិនបានរក្សាទុក៖");
            A("Could not save the card:", "មិនអាចរក្សាទុកកាតបានទេ៖");
            A("Copy Register Row", "ចម្លងជួរចុះឈ្មោះ");
            A("Copy the register row of the selected cards, one line per card, to paste in the sheet (Ctrl+Shift+C).\n" +
              "Students not in the loaded list get only their ID, names and gen_no.",
                "ចម្លងជួរចុះឈ្មោះនៃកាតដែលបានជ្រើស មួយបន្ទាត់ក្នុងមួយកាត ដើម្បីបិទភ្ជាប់ក្នុងសន្លឹក (Ctrl+Shift+C)។\n" +
                "និស្សិតដែលមិនមានក្នុងបញ្ជីដែលបានផ្ទុក មានតែអត្តលេខ ឈ្មោះ និង gen_no ប៉ុណ្ណោះ។");
            A("Register row of {0} card(s) copied: paste it in the sheet (Ctrl+V).",
                "បានចម្លងជួរចុះឈ្មោះនៃកាត {0}៖ បិទភ្ជាប់វាក្នុងសន្លឹក (Ctrl+V)។");
            A("{0} not in the loaded student list: only ID, names and gen_no filled.",
                "{0} មិនមានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុក៖ បំពេញតែអត្តលេខ ឈ្មោះ និង gen_no។");

            // ---- Student Tags ----
            A("Student Tags", "ស្លាកនិស្សិត");
            A("No tag  ·  click to add", "គ្មានស្លាក  ·  ចុចដើម្បីបន្ថែម");
            A("No tag", "គ្មានស្លាក");
            A("Tag the printed cards", "ដាក់ស្លាកលើកាតដែលបានបោះពុម្ព");
            A("{0} card(s) printed: {1}", "បានបោះពុម្ពកាត {0}៖ {1}");
            A("Click the tags to add to these students (or press 1–9), then Save Tags. Skip if none is needed now.",
                "ចុចលើស្លាកដែលត្រូវដាក់លើនិស្សិតទាំងនេះ (ឬចុច 1–9) រួចចុច រក្សាទុកស្លាក។ ចុច រំលង ប្រសិនបើមិនត្រូវការឥឡូវនេះ។");
            A("Ask after every print", "សួររាល់ពេលបោះពុម្ព");
            A("Save Tags", "រក្សាទុកស្លាក");
            A("Skip", "រំលង");
            A("Turned off: no tags are offered after printing. Turn it on again in Data › Student Tags.",
                "បិទ៖ មិនស្នើដាក់ស្លាកក្រោយបោះពុម្ពទៀតទេ។ បើកវាវិញនៅ ទិន្នន័យ › ស្លាកនិស្សិត។");
            A("Offer tags after printing", "ស្នើដាក់ស្លាកក្រោយបោះពុម្ព");
            A("Right after printing, offer to tag the students whose cards were printed (once per student and session)",
                "ភ្លាមៗក្រោយបោះពុម្ព ស្នើដាក់ស្លាកលើនិស្សិតដែលកាតបានបោះពុម្ព (ម្ដងក្នុងមួយនិស្សិត និងមួយវគ្គ)");
            A("With a tag", "មានស្លាក");
            A("Search ID, name, faculty, tag or RFID…  (Ctrl+F)", "ស្វែងរកអត្តលេខ ឈ្មោះ មហាវិទ្យាល័យ ស្លាក ឬ RFID…  (Ctrl+F)");
            A("Click to add or remove tags (Student Tags, Ctrl+Shift+J)", "ចុចដើម្បីបន្ថែម ឬដកស្លាក (ស្លាកនិស្សិត, Ctrl+Shift+J)");
            A("Status labels for students after their card is printed (Ctrl+Shift+J)",
                "ស្លាកស្ថានភាពសម្រាប់និស្សិត ក្រោយបោះពុម្ពកាត (Ctrl+Shift+J)");
            A("Status labels for students whose card is printed  ·  {0}", "ស្លាកស្ថានភាពសម្រាប់និស្សិតដែលបានបោះពុម្ពកាត  ·  {0}");
            A("Search ID, name, tag, RFID… (Ctrl+F)", "ស្វែងរកអត្តលេខ ឈ្មោះ ស្លាក RFID… (Ctrl+F)");
            A("Show", "បង្ហាញ");
            A("Printed students", "និស្សិតដែលបានបោះពុម្ព");
            A("Printed today", "បានបោះពុម្ពថ្ងៃនេះ");
            A("Loaded students", "និស្សិតដែលបានផ្ទុក");
            A("Tagged students", "និស្សិតដែលមានស្លាក");
            A("Tag", "ស្លាក");
            A("Tags", "ស្លាក");
            A("Tagged", "ដាក់ស្លាក");
            A("All tags", "គ្រប់ស្លាក");
            A("Without a tag", "គ្មានស្លាក");
            A("Tag the selected students:", "ដាក់ស្លាកលើនិស្សិតដែលបានជ្រើស៖");
            A("Select students, then click a tag:", "ជ្រើសនិស្សិត រួចចុចលើស្លាក៖");
            A("Tag the {0} selected student(s):", "ដាក់ស្លាកលើនិស្សិត {0} នាក់ដែលបានជ្រើស៖");
            A("New tag…", "ស្លាកថ្មី…");
            A("Add Tag", "បន្ថែមស្លាក");
            A("Clear Tags", "សម្អាតស្លាក");
            A("Printed students = every student in the print history, newest first.\n" +
              "Printed today = the students whose card was printed today, all selected: click a tag, or type a new one.\n" +
              "Loaded students = the student list of the main window.\n" +
              "Tagged students = every student with at least one tag.",
                "និស្សិតដែលបានបោះពុម្ព = និស្សិតទាំងអស់ក្នុងប្រវត្តិបោះពុម្ព ថ្មីបំផុតមុនគេ។\n" +
                "បានបោះពុម្ពថ្ងៃនេះ = និស្សិតដែលកាតបានបោះពុម្ពថ្ងៃនេះ ដែលបានជ្រើសទាំងអស់៖ ចុចលើស្លាក ឬវាយស្លាកថ្មី។\n" +
                "និស្សិតដែលបានផ្ទុក = បញ្ជីនិស្សិតនៃផ្ទាំងមេ។\n" +
                "និស្សិតដែលមានស្លាក = និស្សិតទាំងអស់ដែលមានស្លាកយ៉ាងហោចណាស់មួយ។");
            A("Show only the students with this tag, or without any tag", "បង្ហាញតែនិស្សិតដែលមានស្លាកនេះ ឬគ្មានស្លាកសោះ");
            A("Type a new tag, then Add Tag (Enter): it joins the tag buttons and is added to the selected students",
                "វាយស្លាកថ្មី រួចចុច បន្ថែមស្លាក (Enter)៖ វាចូលក្នុងប៊ូតុងស្លាក ហើយត្រូវបានដាក់លើនិស្សិតដែលបានជ្រើស");
            A("Add this tag to the list of tags and to the selected students (Enter)",
                "បន្ថែមស្លាកនេះទៅបញ្ជីស្លាក និងទៅនិស្សិតដែលបានជ្រើស (Enter)");
            A("Remove every tag from the selected students (Del)", "ដកស្លាកទាំងអស់ចេញពីនិស្សិតដែលបានជ្រើស (Del)");
            A("Could not read the student tags:", "មិនអាចអានស្លាកនិស្សិតបានទេ៖");
            A("Add “{0}” to the selected students; click again to remove it",
                "ដាក់ “{0}” លើនិស្សិតដែលបានជ្រើស; ចុចម្ដងទៀតដើម្បីដកវាចេញ");
            A("Only found on students: right-click to add it to the list.", "មានតែលើនិស្សិតប៉ុណ្ណោះ៖ ចុចកណ្ដុរស្ដាំ ដើម្បីបន្ថែមវាទៅបញ្ជី។");
            A("Show only students with “{0}”", "បង្ហាញតែនិស្សិតដែលមាន “{0}”");
            A("Remove “{0}” from the tag list…", "ដក “{0}” ចេញពីបញ្ជីស្លាក…");
            A("Add “{0}” to the tag list", "បន្ថែម “{0}” ទៅបញ្ជីស្លាក");
            A("without a tag: {0}", "គ្មានស្លាក៖ {0}");
            A(", {0} shown", ", បង្ហាញ {0}");
            A("{0} student(s){1}  ·  {2}\nSelect students, then click a tag (or press 1–9). Double-click a row to select the student in the main list.",
                "និស្សិត {0}{1}  ·  {2}\nជ្រើសនិស្សិត រួចចុចលើស្លាក (ឬចុច 1–9)។ ចុចពីរដងលើជួរ ដើម្បីជ្រើសនិស្សិតក្នុងបញ្ជីមេ។");
            A("No student has a tag yet.", "មិនទាន់មាននិស្សិតណាមានស្លាកទេ។");
            A("No card has been printed yet.", "មិនទាន់បានបោះពុម្ពកាតណាមួយទេ។");
            A("No card has been printed today.", "ថ្ងៃនេះមិនទាន់បានបោះពុម្ពកាតណាមួយទេ។");
            A("Tag Today's Prints", "ដាក់ស្លាកកាតបោះពុម្ពថ្ងៃនេះ");
            A("Student Tags with the students printed today all selected: click a tag, or type a new one",
                "ស្លាកនិស្សិត ដោយជ្រើសនិស្សិតដែលបានបោះពុម្ពថ្ងៃនេះទាំងអស់៖ ចុចលើស្លាក ឬវាយស្លាកថ្មី");
            A("No students match the search or the tag filter.", "គ្មាននិស្សិតត្រូវនឹងការស្វែងរក ឬតម្រងស្លាកទេ។");
            A("Select the students to tag first (Ctrl+A = all the students shown).",
                "ជ្រើសនិស្សិតដែលត្រូវដាក់ស្លាកជាមុនសិន (Ctrl+A = និស្សិតទាំងអស់ដែលបានបង្ហាញ)។");
            A("Remove every tag from {0} student(s)?", "ដកស្លាកទាំងអស់ចេញពីនិស្សិត {0} នាក់?");
            A("Could not save the tag list:", "មិនអាចរក្សាទុកបញ្ជីស្លាកបានទេ៖");
            A("Remove the tag “{0}” from the list?", "ដកស្លាក “{0}” ចេញពីបញ្ជី?");
            A("{0} student(s) have the tag “{1}”.\n\nRemove it from them too?\n\nYes = from the list and from the students.\nNo = from the list only (the students keep it).",
                "និស្សិត {0} នាក់មានស្លាក “{1}”។\n\nដកវាចេញពីពួកគេផងដែរ?\n\nបាទ/ចាស = ពីបញ្ជី និងពីនិស្សិត។\nទេ = ពីបញ្ជីតែប៉ុណ្ណោះ (និស្សិតនៅរក្សាវា)។");
            A("Could not change the tags:", "មិនអាចផ្លាស់ប្ដូរស្លាកបានទេ៖");

            // ---- Replace Tag ----
            A("Replace Tag…", "ជំនួសស្លាក…");
            A("Replace Tag", "ជំនួសស្លាក");
            A("Replace", "ជំនួស");
            A("Change one tag into another (e.g. “Paid” → “Card given”) on the selected students or on every student",
                "ប្ដូរស្លាកមួយទៅជាស្លាកមួយទៀត (ឧ. “Paid” → “Card given”) លើនិស្សិតដែលបានជ្រើស ឬលើនិស្សិតទាំងអស់");
            A("Replace “{0}” with another tag…", "ជំនួស “{0}” ដោយស្លាកផ្សេង…");
            A("The students that have one tag get another in its place", "និស្សិតដែលមានស្លាកមួយ ទទួលបានស្លាកមួយទៀតជំនួសវិញ");
            A("Replace the tag", "ជំនួសស្លាក");
            A("with the tag (choose one, or type a new one)", "ដោយស្លាក (ជ្រើសមួយ ឬវាយស្លាកថ្មី)");
            A("On", "លើ");
            A("The selected students that have it ({0})", "និស្សិតដែលបានជ្រើស ដែលមានវា ({0})");
            A("Every student that has it ({0})", "និស្សិតទាំងអស់ដែលមានវា ({0})");
            A("Also remove “{0}” from the tag list (rename the tag)", "ដក “{0}” ចេញពីបញ្ជីស្លាកផងដែរ (ប្ដូរឈ្មោះស្លាក)");
            A("Choose or type the new tag.", "ជ្រើស ឬវាយស្លាកថ្មី។");
            A("The new tag is the same as the old one.", "ស្លាកថ្មីដូចគ្នានឹងស្លាកចាស់។");
            A("Replace “{0}” with “{1}” on {2} student(s)?", "ជំនួស “{0}” ដោយ “{1}” លើនិស្សិត {2} នាក់?");
            A("Tag Color", "ពណ៌ស្លាក");
            A("Choose the color of each tag (or right-click a tag)", "ជ្រើសពណ៌នៃស្លាកនីមួយៗ (ឬចុចកណ្ដុរស្ដាំលើស្លាក)");
            A("Right-click to choose its color.", "ចុចកណ្ដុរស្ដាំ ដើម្បីជ្រើសពណ៌របស់វា។");
            A("Color", "ពណ៌");
            A("Custom color…", "ពណ៌ផ្ទាល់ខ្លួន…");
            A("Default color", "ពណ៌លំនាំដើម");
            A("No tag yet: type one, then Add Tag.", "មិនទាន់មានស្លាក៖ វាយស្លាកមួយ រួចចុច បន្ថែមស្លាក។");
            A("Could not save the tag color:", "មិនអាចរក្សាទុកពណ៌ស្លាកបានទេ៖");
            A("Red", "ក្រហម");
            A("Yellow", "លឿង");
            A("Brown", "ត្នោត");
            A("Grey", "ប្រផេះ");
            A("Export student tags", "នាំចេញស្លាកនិស្សិត");
            A("That is the student tags file itself. Choose another file name for the export.",
                "នោះជាឯកសារស្លាកនិស្សិតផ្ទាល់។ ជ្រើសឈ្មោះឯកសារផ្សេងសម្រាប់ការនាំចេញ។");
            A("No student has a tag yet, so the file does not exist:", "មិនទាន់មាននិស្សិតណាមានស្លាក ដូច្នេះឯកសារមិនទាន់មានទេ៖");
            A("Close the file in Excel before tagging more students here — Excel locks it.",
                "បិទឯកសារក្នុង Excel មុនដាក់ស្លាកនិស្សិតបន្ថែមនៅទីនេះ — Excel ចាក់សោវា។");
            A("Click Reload (F5) here after editing it.", "ចុច ផ្ទុកឡើងវិញ (F5) នៅទីនេះ ក្រោយកែវា។");
            A("The student tags file is open in another program (Excel?), so it cannot be changed.",
                "ឯកសារស្លាកនិស្សិតកំពុងបើកក្នុងកម្មវិធីផ្សេង (Excel?) ដូច្នេះមិនអាចផ្លាស់ប្ដូរបានទេ។");

            // ---- Default tags (SystemTags) ----
            A("The student has an RFID card (added after the card is scanned)", "និស្សិតមានកាត RFID (បន្ថែមក្រោយស្កេនកាត)");
            A("The card was printed successfully (the print job finished)", "កាតបានបោះពុម្ពដោយជោគជ័យ (ការបោះពុម្ពបានបញ្ចប់)");
            A("The card was sent to the printer", "កាតបានផ្ញើទៅម៉ាស៊ីនបោះពុម្ព");
            A("The card was printed today (removed when the day is over)", "កាតបានបោះពុម្ពថ្ងៃនេះ (ដកចេញពេលផុតថ្ងៃ)");

            // ---- Tag List (student-tag-list.csv) ----
            A("Tag List", "បញ្ជីស្លាក");
            A("Tag List…", "បញ្ជីស្លាក…");
            A("Every tag with its ID, description, color and order (student-tag-list.csv)",
                "ស្លាកទាំងអស់ ជាមួយលេខសម្គាល់ ការពិពណ៌នា ពណ៌ និងលំដាប់ (student-tag-list.csv)");
            A("Could not read the tag list:", "មិនអាចអានបញ្ជីស្លាកបានទេ៖");
            A("Edit description…", "កែការពិពណ៌នា…");
            A("Tag description", "ការពិពណ៌នាស្លាក");
            A("What the tag means (shown when the mouse is over it)", "អត្ថន័យនៃស្លាក (បង្ហាញពេលដាក់កណ្ដុរលើវា)");
            A("Description", "ការពិពណ៌នា");
            A("Order", "លំដាប់");
            A("Created", "បានបង្កើត");
            A("Updated", "បានកែប្រែ");
            A("Move Up", "រំកិលឡើង");
            A("Move Down", "រំកិលចុះ");
            A("Type a new tag, then Add Tag (Enter): it is added at the end of the list",
                "វាយស្លាកថ្មី រួចចុច បន្ថែមស្លាក (Enter)៖ វាត្រូវបានបន្ថែមនៅចុងបញ្ជី");
            A("Choose the color of the selected tag (or double-click its Color)", "ជ្រើសពណ៌នៃស្លាកដែលបានជ្រើស (ឬចុចពីរដងលើពណ៌របស់វា)");
            A("Move the selected tag one place to the left among the tag buttons (Alt+Up)",
                "រំកិលស្លាកដែលបានជ្រើសទៅឆ្វេងមួយកន្លែងក្នុងចំណោមប៊ូតុងស្លាក (Alt+Up)");
            A("Move the selected tag one place to the right among the tag buttons (Alt+Down)",
                "រំកិលស្លាកដែលបានជ្រើសទៅស្ដាំមួយកន្លែងក្នុងចំណោមប៊ូតុងស្លាក (Alt+Down)");
            A("{0} tag(s): {1} active, {2} not in the list (kept for the students who carry them).",
                "ស្លាក {0}៖ សកម្ម {1}, មិននៅក្នុងបញ្ជី {2} (រក្សាទុកសម្រាប់និស្សិតដែលមានវា)។");
            A("Double-click a Description (or F2) to change it. Untick Active to take a tag out of the tag buttons.",
                "ចុចពីរដងលើ ការពិពណ៌នា (ឬ F2) ដើម្បីកែវា។ ដកធីក សកម្ម ដើម្បីដកស្លាកចេញពីប៊ូតុងស្លាក។");
            A("Close the file in Excel before changing tags here — Excel locks it.",
                "បិទឯកសារក្នុង Excel មុនផ្លាស់ប្ដូរស្លាកនៅទីនេះ — Excel ចាក់សោវា។");
            A("The tag list file is open in another program (Excel?), so it cannot be changed.",
                "ឯកសារបញ្ជីស្លាកកំពុងបើកក្នុងកម្មវិធីផ្សេង (Excel?) ដូច្នេះមិនអាចផ្លាស់ប្ដូរបានទេ។");
            A("Find RFID card or NPIC-ID…  (Ctrl+F)", "ស្វែងរកកាត RFID ឬអត្តលេខ…  (Ctrl+F)");
            A("Tap a student's RFID card on the reader (or type an NPIC-ID), then press Enter: the tags the student carries are marked in the list",
                "ប៉ះកាត RFID របស់និស្សិតលើឧបករណ៍អាន (ឬវាយអត្តលេខ) រួចចុច Enter៖ ស្លាកដែលនិស្សិតមាន ត្រូវបានសម្គាល់ក្នុងបញ្ជី");
            A("No student found with RFID card or NPIC-ID “{0}”.", "រកមិនឃើញនិស្សិតដែលមានកាត RFID ឬអត្តលេខ “{0}” ទេ។");
            // A card scanned with the phone app (Scan tab → Find on PC)
            A("Scanned on the phone {0}", "បានស្កេនលើទូរស័ព្ទ {0}");
            A("the phone", "ទូរស័ព្ទ");
            A("Scan a card or type a StudentId.", "សូមស្កេនកាត ឬវាយអត្តលេខនិស្សិត។");
            A("{0} — no tag.", "{0} — គ្មានស្លាកទេ។");
            A("{0} — {1} tag(s), marked in the list: {2}", "{0} — ស្លាក {1}, បានសម្គាល់ក្នុងបញ្ជី៖ {2}");

            // ---- Date range calendar ----
            A("Go to today", "ទៅថ្ងៃនេះ");
            A("{0} day(s)", "{0} ថ្ងៃ");
            A("Click the first day, then the last day", "ចុចថ្ងៃដំបូង រួចចុចថ្ងៃចុងក្រោយ");
            A("Now click the last day  (Esc = start again)", "ឥឡូវចុចថ្ងៃចុងក្រោយ  (Esc = ចាប់ផ្ដើមម្ដងទៀត)");
            A("Card number", "លេខកាត");
            A("Saved", "បានរក្សាទុក");
            A("By", "ដោយ");
            A("Computer", "កុំព្យូទ័រ");
            A("Could not copy to the clipboard:", "មិនអាចចម្លងទៅក្ដារតម្បៀតខ្ទាស់បានទេ៖");
            A("Delete the RFID card of {0} ({1})?", "លុបកាត RFID របស់ {0} ({1})?");
            A("Delete the RFID cards of {0} students?", "លុបកាត RFID របស់និស្សិត {0} នាក់?");
            A("The card number(s) are removed from the RFID file. A backup of the file is kept as {0}.bak.",
                "លេខកាតនឹងត្រូវដកចេញពីឯកសារ RFID។ ច្បាប់បម្រុងទុកនៃឯកសារត្រូវបានរក្សាទុកជា {0}.bak។");
            A("Could not delete the cards:", "មិនអាចលុបកាតបានទេ៖");
            A("Export RFID cards", "នាំចេញកាត RFID");
            A("That is the RFID file itself. Choose another file name for the export.",
                "នោះជាឯកសារ RFID ផ្ទាល់។ សូមជ្រើសឈ្មោះឯកសារផ្សេងសម្រាប់ការនាំចេញ។");
            A("No RFID card has been saved yet, so the file does not exist:", "មិនទាន់មានកាត RFID បានរក្សាទុកទេ ដូច្នេះឯកសារមិនទាន់មាន៖");
            A("Close the file in Excel before tapping the next card — Excel locks it, so card numbers cannot be saved while it is open.",
                "បិទឯកសារក្នុង Excel មុនពេលប៉ះកាតបន្ទាប់ — Excel ចាក់សោវា ដូច្នេះមិនអាចរក្សាទុកលេខកាតបាននៅពេលវាបើក។");
            A("Click Reload (F5) here after editing it.", "ចុច ផ្ទុកឡើងវិញ (F5) នៅទីនេះ បន្ទាប់ពីកែវា។");
            A("Could not open the file:", "មិនអាចបើកឯកសារបានទេ៖");
        }
    }
}
