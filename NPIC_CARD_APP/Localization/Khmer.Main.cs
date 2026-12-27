namespace NPIC_CARD_APP
{
    // Shared words, the main window and the Settings & Help page.
    internal static partial class KhmerStrings
    {
        /// <summary>Words used on many pages: buttons, sides, yes / no.</summary>
        private static void Common()
        {
            A("OK", "យល់ព្រម");
            A("Cancel", "បោះបង់");
            A("Close", "បិទ");
            A("Yes", "បាទ/ចាស");
            A("No", "ទេ");
            A("Abort", "បញ្ឈប់");
            A("Retry", "ព្យាយាមម្ដងទៀត");
            A("Ignore", "មិនអើពើ");
            A("Restore", "ស្ដារ");
            A("Maximize", "ពង្រីកពេញ");
            A("Save", "រក្សាទុក");
            A("Save…", "រក្សាទុក…");
            A("Delete", "លុប");
            A("Delete…", "លុប…");
            A("Rename…", "ប្ដូរឈ្មោះ…");
            A("Open", "បើក");
            A("Open…", "បើក…");
            A("Open Folder", "បើកថត");
            A("Open File", "បើកឯកសារ");
            A("Browse…", "រកមើល…");
            A("Change…", "ផ្លាស់ប្ដូរ…");
            A("Choose…", "ជ្រើសរើស…");
            A("Refresh", "ផ្ទុកឡើងវិញ");
            A("Copy", "ចម្លង");
            A("Export…", "នាំចេញ…");
            A("Import…", "នាំចូល…");
            A("Apply", "អនុវត្ត");
            A("Reset", "កំណត់ឡើងវិញ");
            A("Default", "លំនាំដើម");
            A("Remove", "ដកចេញ");
            A("Back", "ក្រោយ");
            A("Front", "មុខ");
            A("front", "មុខ");
            A("back", "ក្រោយ");
            A("FRONT", "ខាងមុខ");
            A("BACK", "ខាងក្រោយ");
            A("Both", "ទាំងពីរ");
            A("Auto", "ស្វ័យប្រវត្តិ");
            A("None", "គ្មាន");
            A("Ready.", "រួចរាល់។");
            A("Error", "កំហុស");
            A("Error: {0}", "កំហុស៖ {0}");
            A("Warning", "ការព្រមាន");
            A("Name", "ឈ្មោះ");
            A("Status", "ស្ថានភាព");
            A("File", "ឯកសារ");
            A("Folder", "ថត");
            A("Students", "និស្សិត");
            A("Student", "និស្សិត");
            A("Printer", "ម៉ាស៊ីនបោះពុម្ព");
            A("Tray", "ថាស");
            A("Side", "ផ្នែក");
            A("Date", "កាលបរិច្ឆេទ");
            A("Time", "ម៉ោង");
            A("Size", "ទំហំ");
            A("Modified", "កែប្រែចុងក្រោយ");
            A("Location", "ទីតាំង");
            A("Value", "តម្លៃ");
            A("Setting", "ការកំណត់");
            A("Settings", "ការកំណត់");
            A("Photo", "រូបថត");
            A("Photos", "រូបថត");
            A("never", "មិនដែល");
            A("today (last day)", "ថ្ងៃនេះ (ថ្ងៃចុងក្រោយ)");
            A("tomorrow", "ថ្ងៃស្អែក");
            A("in {0} days", "ក្នុងរយៈពេល {0} ថ្ងៃទៀត");
            A("(Press Ctrl+C to copy this message.)", "(ចុច Ctrl+C ដើម្បីចម្លងសារនេះ។)");
            A("If the file is open in Excel, close it and try again.",
                "ប្រសិនបើឯកសារកំពុងបើកក្នុង Excel សូមបិទវា រួចព្យាយាមម្ដងទៀត។");
            A("Could not save the file:", "មិនអាចរក្សាទុកឯកសារបានទេ៖");
            A("Exported {0} row(s) to:", "បាននាំចេញ {0} ជួរទៅ៖");
            A("Printed cards are not affected.", "កាតដែលបានបោះពុម្ពមិនមានការប៉ះពាល់ទេ។");
            A("The app restarts to apply it. Your settings are saved and a student list opened from a file comes back by itself; " +
              "students imported from the API or SQL Server must be loaded again.",
                "កម្មវិធីនឹងបើកឡើងវិញដើម្បីអនុវត្ត។ ការកំណត់របស់អ្នកត្រូវបានរក្សាទុក ហើយបញ្ជីនិស្សិតដែលបានបើកពីឯកសារ " +
                "នឹងត្រឡប់មកវិញដោយខ្លួនឯង។ និស្សិតដែលបាននាំចូលពី API ឬ SQL Server ត្រូវផ្ទុកម្ដងទៀត។");
        }

        /// <summary>Menu bar, header, summary line, student list, card preview and the Print setup card.</summary>
        private static void MainWindow()
        {
            // ---- Menu bar commands ----
            A("ID Card Printer", "បោះពុម្ពកាតសម្គាល់ខ្លួន");
            A("Dashboard", "ផ្ទាំងគ្រប់គ្រង");
            A("Customize Tabs", "ប្ដូរផ្ទាំងតាមបំណង");
            A("Customize Tabs: choose which tabs show here. A hidden view still opens from its menu or shortcut",
                "ប្ដូរផ្ទាំងតាមបំណង៖ ជ្រើសរើសផ្ទាំងដែលត្រូវបង្ហាញនៅទីនេះ។ ផ្ទាំងដែលបានលាក់នៅតែអាចបើកពីម៉ឺនុយ ឬផ្លូវកាត់របស់វា");
            A("Show these tabs", "បង្ហាញផ្ទាំងទាំងនេះ");
            A("Show All Tabs", "បង្ហាញផ្ទាំងទាំងអស់");
            A("Find a student, check the card preview and print (Ctrl+F searches)",
                "ស្វែងរកនិស្សិត មើលកាតជាមុន និងបោះពុម្ព (Ctrl+F ដើម្បីស្វែងរក)");
            A("Gallery", "វិចិត្រសាល");
            A("Photos and details of every student; shows missing photos and print status (Ctrl+G)",
                "រូបថត និងព័ត៌មានលម្អិតរបស់និស្សិតគ្រប់រូប បង្ហាញរូបថតដែលខ្វះ និងស្ថានភាពបោះពុម្ព (Ctrl+G)");
            A("Print History", "ប្រវត្តិបោះពុម្ព");
            A("Cards already printed: who, which side, when (Ctrl+H)",
                "កាតដែលបានបោះពុម្ពរួច៖ អ្នកណា ផ្នែកណា ពេលណា (Ctrl+H)");
            A("Import Students…", "នាំចូលនិស្សិត…");
            A("Load the student list from Excel, CSV, Google Sheets, the web API or SQL Server, or save an Excel template (Ctrl+L)",
                "ផ្ទុកបញ្ជីនិស្សិតពី Excel, CSV, Google Sheets, web API ឬ SQL Server ឬរក្សាទុកគំរូ Excel (Ctrl+L)");
            A("CSV Files…", "ឯកសារ CSV…");
            A("Student CSV files in one folder: check, preview, create, rename, delete or load them (Ctrl+Shift+C)",
                "ឯកសារ CSV និស្សិតក្នុងថតតែមួយ៖ ពិនិត្យ មើលជាមុន បង្កើត ប្ដូរឈ្មោះ លុប ឬផ្ទុកវា (Ctrl+Shift+C)");
            A("Excel Files…", "ឯកសារ Excel…");
            A("Student Excel workbooks in one folder: check, preview, create from the template, rename, delete or load them (Ctrl+Shift+X)",
                "ឯកសារ Excel និស្សិតក្នុងថតតែមួយ៖ ពិនិត្យ មើលជាមុន បង្កើតពីគំរូ ប្ដូរឈ្មោះ លុប ឬផ្ទុកវា (Ctrl+Shift+X)");

            // ---- Data › SQL Data Filter (GlobalDataFilter): one SQL condition over the loaded list for the whole app ----
            A("SQL Data Filter…", "តម្រងទិន្នន័យ SQL…");
            A("Choose the students the whole app works with by a SQL condition, e.g.  faculty = 'IT' AND HasPhoto = true ORDER BY name_en. Search, Gallery, previews, PDF, RFID and the phone app then show only them, until it is turned off (Ctrl+Shift+Q)",
                "ជ្រើសនិស្សិតដែលកម្មវិធីទាំងមូលប្រើ ដោយលក្ខខណ្ឌ SQL ឧ.  faculty = 'IT' AND HasPhoto = true ORDER BY name_en។ ការស្វែងរក វិចិត្រសាល ការមើលជាមុន PDF RFID និងកម្មវិធីទូរសព្ទ បង្ហាញតែនិស្សិតទាំងនោះ រហូតដល់បិទវា (Ctrl+Shift+Q)");
            A("Edit…", "កែ…");
            A("Turn off", "បិទ");
            A("Change the SQL data filter (Ctrl+Shift+Q)", "ប្ដូរតម្រងទិន្នន័យ SQL (Ctrl+Shift+Q)");
            A("Run the filter again: photos added and cards printed since then count for HasPhoto and Printed",
                "ដំណើរការតម្រងម្ដងទៀត៖ រូបថតដែលបានបន្ថែម និងកាតដែលបានបោះពុម្ពតាំងពីពេលនោះ រាប់សម្រាប់ HasPhoto និង Printed");
            A("Use every loaded student again (the SQL is kept for next time)",
                "ប្រើនិស្សិតដែលបានផ្ទុកទាំងអស់ម្ដងទៀត (SQL ត្រូវបានរក្សាទុកសម្រាប់លើកក្រោយ)");
            A("SQL data filter: {0}", "តម្រងទិន្នន័យ SQL៖ {0}");
            A("SQL data filter: {0} of {1} students · {2}", "តម្រងទិន្នន័យ SQL៖ និស្សិត {0} ក្នុងចំណោម {1} នាក់ · {2}");
            A("SQL data filter error", "កំហុសតម្រងទិន្នន័យ SQL");
            A("SQL data filter error: {0}", "កំហុសតម្រងទិន្នន័យ SQL៖ {0}");
            A("SQL data filter on: {0} of {1} students are used · {2}", "តម្រងទិន្នន័យ SQL បើក៖ ប្រើនិស្សិត {0} ក្នុងចំណោម {1} នាក់ · {2}");
            A("SQL data filter off: all {0} students are used.", "តម្រងទិន្នន័យ SQL បិទ៖ ប្រើនិស្សិតទាំង {0} នាក់។");
            A("Click to change the SQL data filter (Ctrl+Shift+Q)", "ចុចដើម្បីប្ដូរតម្រងទិន្នន័យ SQL (Ctrl+Shift+Q)");
            A("Load a student list first (Import Students…, Ctrl+L): the SQL data filter chooses from its students.",
                "សូមផ្ទុកបញ្ជីនិស្សិតជាមុនសិន (នាំចូលនិស្សិត…, Ctrl+L)៖ តម្រងទិន្នន័យ SQL ជ្រើសពីនិស្សិតក្នុងបញ្ជីនោះ។");
            A("The SQL data filter keeps none of the loaded students.", "តម្រងទិន្នន័យ SQL មិនរក្សានិស្សិតណាម្នាក់ដែលបានផ្ទុកទេ។");
            A("Change it or turn it off with the bar above the card preview, or Data › SQL Data Filter… (Ctrl+Shift+Q).",
                "ប្ដូរ ឬបិទវា ដោយរបារខាងលើការមើលកាតជាមុន ឬ ទិន្នន័យ › តម្រងទិន្នន័យ SQL… (Ctrl+Shift+Q)។");
            A("No student matches the SQL data filter", "គ្មាននិស្សិតត្រូវនឹងតម្រងទិន្នន័យ SQL");

            // ---- "Filter by phone scan": a card scanned on the phone narrows the whole app to that student ----
            A("Filter by phone scan", "ត្រងដោយស្កេនទូរស័ព្ទ");
            A("Filter by phone scan (NPIC-ID)", "ត្រងដោយស្កេនទូរស័ព្ទ (អត្តលេខ)");
            A("Ticked: a card scanned in the phone app (Scan › Find on PC) shows only that student in the whole app. Not ticked: the scan opens the Student Dashboard and changes no list.",
                "បើធីក៖ កាតដែលស្កេនក្នុងកម្មវិធីទូរស័ព្ទ (ស្កេន › ស្វែងរកលើកុំព្យូទ័រ) បង្ហាញតែនិស្សិតនោះក្នុងកម្មវិធីទាំងមូល។ បើមិនធីក៖ ការស្កេនបើកផ្ទាំងគ្រប់គ្រងនិស្សិត ហើយមិនប្ដូរបញ្ជីទេ។");
            A("Show every student again, until the next card is scanned on the phone",
                "បង្ហាញនិស្សិតទាំងអស់ម្ដងទៀត រហូតដល់ស្កេនកាតបន្ទាប់លើទូរស័ព្ទ");
            A("Phone scan: {0}", "ស្កេនទូរស័ព្ទ៖ {0}");
            A("Scan a card on the phone (Scan › Find on PC) to show only that student",
                "ស្កេនកាតលើទូរស័ព្ទ (ស្កេន › ស្វែងរកលើកុំព្យូទ័រ) ដើម្បីបង្ហាញតែនិស្សិតនោះ");
            A("Filter by phone scan is off: scanned cards open the Student Dashboard.",
                "ការត្រងដោយស្កេនទូរស័ព្ទបានបិទ៖ កាតដែលស្កេនបើកផ្ទាំងគ្រប់គ្រងនិស្សិត។");
            A("Card scanned on {0}: only {1} is shown", "កាតបានស្កេនលើ {0}៖ បង្ហាញតែ {1}");
            A("Card scanned on {0}: {1}", "កាតបានស្កេនលើ {0}៖ {1}");
            A("The SQL data filter leaves out {0}.", "តម្រងទិន្នន័យ SQL មិនរាប់បញ្ចូល {0} ទេ។");
            A("All {0} students are shown again.", "បង្ហាញនិស្សិតទាំង {0} នាក់ម្ដងទៀត។");

            // ---- Data › SQL Scripts ▸ (SqlScriptStore): the user's saved scripts ----
            A("SQL Scripts", "ស្គ្រីប SQL");
            A("Your saved SQL scripts: click one to use it as the SQL data filter",
                "ស្គ្រីប SQL ដែលអ្នកបានរក្សាទុក៖ ចុចមួយ ដើម្បីប្រើវាជាតម្រងទិន្នន័យ SQL");
            A("No scripts yet: write one in SQL Data Filter…, then Save as…",
                "មិនទាន់មានស្គ្រីប៖ សរសេរមួយក្នុង តម្រងទិន្នន័យ SQL… រួច រក្សាទុកជា…");
            A("Write or manage scripts…", "សរសេរ ឬគ្រប់គ្រងស្គ្រីប…");
            A("Open the scripts folder", "បើកថតស្គ្រីប");
            A("Add the sample scripts", "បន្ថែមស្គ្រីបគំរូ");
            A("Scripts", "ស្គ្រីប");
            A("Your saved scripts as cards: click one to use it instead (Ctrl+Shift+K)",
                "ស្គ្រីបដែលបានរក្សាទុកជាកាត៖ ចុចមួយ ដើម្បីប្រើវាជំនួស (Ctrl+Shift+K)");
            A("All {0} sample scripts are already in Data › SQL Scripts.", "ស្គ្រីបគំរូទាំង {0} មានរួចហើយក្នុង ទិន្នន័យ › ស្គ្រីប SQL។");
            A("Added {0} sample script(s) to Data › SQL Scripts.", "បានបន្ថែមស្គ្រីបគំរូ {0} ទៅ ទិន្នន័យ › ស្គ្រីប SQL។");
            A("Turn off the SQL data filter", "បិទតម្រងទិន្នន័យ SQL");
            A("SQL data filter on: it is used for the next student list loaded · {0}",
                "តម្រងទិន្នន័យ SQL បើក៖ វានឹងប្រើសម្រាប់បញ្ជីនិស្សិតបន្ទាប់ដែលផ្ទុក · {0}");
            A("SQL data filter error: the script \"{0}\" has no SQL", "កំហុសតម្រងទិន្នន័យ SQL៖ ស្គ្រីប \"{0}\" គ្មាន SQL");
            A("RFID Cards", "កាត RFID");
            A("Card numbers saved for printed cards, and loaded students who have no card yet (Ctrl+Shift+R)",
                "លេខកាតដែលបានរក្សាទុកសម្រាប់កាតដែលបានបោះពុម្ព និងនិស្សិតដែលបានផ្ទុកតែមិនទាន់មានកាត (Ctrl+Shift+R)");
            A("Print Queue", "ជួរបោះពុម្ព");
            A("See or cancel jobs waiting in Windows", "មើល ឬបោះបង់ការងារដែលកំពុងរង់ចាំក្នុង Windows");
            A("CARD", "កាត");
            A("Photo Folder…", "ថតរូបថត…");
            A("Choose or open the folder with photos named {StudentId}.jpg / .png, or download photos into it from Google Drive " +
              "(Ctrl+Shift+D) or OneDrive (Ctrl+Shift+O)",
                "ជ្រើស ឬបើកថតដែលមានរូបថតដាក់ឈ្មោះ {StudentId}.jpg / .png ឬទាញយករូបថតចូលវាពី Google Drive " +
                "(Ctrl+Shift+D) ឬ OneDrive (Ctrl+Shift+O)");
            A("Remove Background…", "លុបផ្ទៃខាងក្រោយ…");
            A("Edit Photo…", "កែរូបថត…");
            // ---- Card › Upload Photos ----
            A("Upload Photos", "ផ្ទុករូបថតឡើង");
            A("Copy photos from this PC (USB stick, Downloads, camera card) into the photo folder",
                "ចម្លងរូបថតពីកុំព្យូទ័រនេះ (USB, Downloads, កាតកាមេរ៉ា) ចូលថតរូបថត");
            A("Photo for Selected Student…", "រូបថតសម្រាប់និស្សិតដែលបានជ្រើស…");
            A("Choose a picture file and save it as the selected student's photo; the card shows it straight away. " +
              "A photo it replaces is kept in _replaced. You can also drop a photo on the window (Ctrl+Shift+U)",
                "ជ្រើសឯកសាររូបភាព ហើយរក្សាទុកជារូបថតរបស់និស្សិតដែលបានជ្រើស កាតបង្ហាញវាភ្លាមៗ។ " +
                "រូបថតដែលត្រូវជំនួសរក្សាទុកក្នុង _replaced។ អ្នកក៏អាចទម្លាក់រូបថតលើបង្អួចបានដែរ (Ctrl+Shift+U)");
            A("Many Photos…", "រូបថតច្រើន…");
            A("Choose many picture files named {StudentId}.jpg / .png and copy them all into the photo folder. " +
              "Photos they replace are kept in _replaced",
                "ជ្រើសឯកសាររូបភាពច្រើនដែលដាក់ឈ្មោះ {StudentId}.jpg / .png ហើយចម្លងទាំងអស់ចូលថតរូបថត។ " +
                "រូបថតដែលត្រូវជំនួសរក្សាទុកក្នុង _replaced");
            A("The StudentId \"{0}\" cannot be used as a file name, so no photo can be saved for it.",
                "StudentId \"{0}\" មិនអាចប្រើជាឈ្មោះឯកសារបានទេ ដូច្នេះមិនអាចរក្សាទុករូបថតសម្រាប់វាបានទេ។");
            A("Upload photo for {0}", "ផ្ទុករូបថតឡើងសម្រាប់ {0}");
            A("{0} has a photo already. Replace it with the new one?\n\nThe old photo is kept in {1}.",
                "{0} មានរូបថតរួចហើយ។ ជំនួសវាដោយរូបថតថ្មីឬ?\n\nរូបថតចាស់រក្សាទុកក្នុង {1}។");
            A("Photo uploaded for {0}: {1}", "បានផ្ទុករូបថតឡើងសម្រាប់ {0}៖ {1}");
            A("(old photo kept in {0})", "(រូបថតចាស់រក្សាទុកក្នុង {0})");
            A("Ctrl+R edits it.", "Ctrl+R ដើម្បីកែវា។");
            A("Upload photos named {StudentId}.jpg / .png", "ផ្ទុករូបថតឡើងដែលដាក់ឈ្មោះ {StudentId}.jpg / .png");
            A("not a .jpg / .png / .bmp photo", "មិនមែនជារូបថត .jpg / .png / .bmp");
            A("another file has the same StudentId", "ឯកសារផ្សេងទៀតមាន StudentId ដូចគ្នា");
            A("{0} file(s) are not named after a loaded student:\n{1}\n\nCopy them anyway?",
                "ឯកសារ {0} មិនបានដាក់ឈ្មោះតាមនិស្សិតដែលបានផ្ទុកទេ៖\n{1}\n\nនៅតែចម្លងពួកវាឬ?");
            A("no loaded student has this StudentId", "គ្មាននិស្សិតដែលបានផ្ទុកមាន StudentId នេះទេ");
            A("{0} student(s) have a photo already. Replace their photos with the new ones?\n\n" +
              "Yes: replace them (the old photos are kept in {1}).\nNo: keep the old photos and skip those files.",
                "និស្សិត {0} នាក់មានរូបថតរួចហើយ។ ជំនួសរូបថតរបស់ពួកគេដោយរូបថតថ្មីឬ?\n\n" +
                "បាទ/ចាស៖ ជំនួស (រូបថតចាស់រក្សាទុកក្នុង {1})។\nទេ៖ រក្សារូបថតចាស់ ហើយរំលងឯកសារទាំងនោះ។");
            A("has a photo already", "មានរូបថតរួចហើយ");
            A("not a photo that can be read", "មិនមែនជារូបថតដែលអាចអានបាន");
            A("{0} photo(s) uploaded to {1}.", "បានផ្ទុករូបថត {0} ឡើងទៅ {1}។");
            A("{0} old photo(s) kept in {1}.", "រូបថតចាស់ {0} រក្សាទុកក្នុង {1}។");
            A("{0} file(s) skipped:", "បានរំលងឯកសារ {0}៖");
            A("The photo folder is missing:\n{0}\n\nChoose another one now?", "រកមិនឃើញថតរូបថត៖\n{0}\n\nជ្រើសថតផ្សេងឥឡូវនេះឬ?");
            A("The picture is empty.", "រូបភាពទទេ។");
            A("The file is damaged or not a picture.", "ឯកសារខូច ឬមិនមែនជារូបភាព។");
            // ---- Photos dropped on the main window ----
            A("Only photos can be dropped here", "អាចទម្លាក់តែរូបថតនៅទីនេះប៉ុណ្ណោះ");
            A("Photos are still being uploaded", "រូបថតកំពុងផ្ទុកឡើងនៅឡើយ");
            A("Drop again when the upload has finished", "ទម្លាក់ម្ដងទៀតនៅពេលការផ្ទុកឡើងបានបញ្ចប់");
            A("Uploading photos… {0} / {1}", "កំពុងផ្ទុករូបថតឡើង… {0} / {1}");
            A(".jpg, .png or .bmp files", "ឯកសារ .jpg, .png ឬ .bmp");
            A("Drop to upload {0} photos", "ទម្លាក់ដើម្បីផ្ទុករូបថត {0} ឡើង");
            A("Each photo is saved for the student whose StudentId is its file name",
                "រូបថតនីមួយៗរក្សាទុកសម្រាប់និស្សិតដែលមាន StudentId ដូចឈ្មោះឯកសាររបស់វា");
            A("or name the photo {StudentId}.jpg", "ឬដាក់ឈ្មោះរូបថតជា {StudentId}.jpg");
            A("Drop to set the photo of {0}", "ទម្លាក់ដើម្បីដាក់រូបថតរបស់ {0}");
            A("Drop to set the original photo of {0}", "ទម្លាក់ដើម្បីដាក់រូបថតដើមរបស់ {0}");
            A("Saved as it is; the card photo is kept", "រក្សាទុកដូចដើម រូបថតលើកាតត្រូវរក្សាទុក");
            A("Saved as it is · hold Shift to upload it as the original photo instead",
                "រក្សាទុកដូចដើម · សង្កត់ Shift ដើម្បីផ្ទុកវាឡើងជារូបថតដើមជំនួសវិញ");
            A("The dropped picture could not be read", "មិនអាចអានរូបភាពដែលបានទម្លាក់បានទេ");
            // ---- Photo pasted with Ctrl+V ----
            A("Paste Photo", "បិទភ្ជាប់រូបថត");
            A("Use the copied picture (a screenshot, Copy image in a browser) or copied photo files as the selected " +
              "student's photo, saved as it is. A photo it replaces is kept in _replaced (Ctrl+V)",
                "ប្រើរូបភាពដែលបានចម្លង (រូបថតអេក្រង់ ឬ Copy image ក្នុងកម្មវិធីរុករក) ឬឯកសាររូបថតដែលបានចម្លង " +
                "ជារូបថតរបស់និស្សិតដែលបានជ្រើស រក្សាទុកដូចដើម។ រូបថតដែលត្រូវជំនួសរក្សាទុកក្នុង _replaced (Ctrl+V)");
            A("The clipboard is in use by another app; try again", "កម្មវិធីផ្សេងកំពុងប្រើក្ដារតម្បៀតខ្ទាស់ សូមព្យាយាមម្ដងទៀត");
            A("There is no photo on the clipboard.\n\nCopy a picture (or .jpg, .png, .bmp files) first.",
                "គ្មានរូបថតនៅលើក្ដារតម្បៀតខ្ទាស់ទេ។\n\nសូមចម្លងរូបភាព (ឬឯកសារ .jpg, .png, .bmp) ជាមុនសិន។");
            A("The picture on the clipboard could not be read.", "មិនអាចអានរូបភាពនៅលើក្ដារតម្បៀតខ្ទាស់បានទេ។");
            A("Original Photo for Selected Student…", "រូបថតដើមសម្រាប់និស្សិតដែលបានជ្រើស…");
            A("Replace the untouched photo in _original that Edit Photo, Remove Background, Add Clothes and Restore Original " +
              "start from. The edited card photo is kept; you can redo the edit from the new original",
                "ជំនួសរូបថតមិនទាន់កែក្នុង _original ដែល កែរូបថត លុបផ្ទៃខាងក្រោយ បន្ថែមសម្លៀកបំពាក់ និងស្ដាររូបដើម ចាប់ផ្ដើមពីវា។ " +
                "រូបថតលើកាតដែលបានកែត្រូវរក្សាទុក អ្នកអាចកែម្ដងទៀតពីរូបដើមថ្មី");
            A("Upload original photo for {0}", "ផ្ទុករូបថតដើមឡើងសម្រាប់ {0}");
            A("{0} has an original photo already. Replace it with the new one?\n\nThe old original is kept in {1}; " +
              "the photo on the card is not changed.",
                "{0} មានរូបថតដើមរួចហើយ។ ជំនួសវាដោយរូបថតថ្មីឬ?\n\nរូបដើមចាស់រក្សាទុកក្នុង {1}; " +
                "រូបថតលើកាតមិនត្រូវបានផ្លាស់ប្ដូរទេ។");
            A("Original photo uploaded for {0}: {1}", "បានផ្ទុករូបថតដើមឡើងសម្រាប់ {0}៖ {1}");
            A("The original photo of {0} is uploaded. The card still shows the old photo.\n\n" +
              "Open Edit Photo now to make the card photo from the new original?",
                "រូបថតដើមរបស់ {0} ត្រូវបានផ្ទុកឡើង។ កាតនៅតែបង្ហាញរូបថតចាស់។\n\n" +
                "បើក កែរូបថត ឥឡូវនេះ ដើម្បីបង្កើតរូបថតកាតពីរូបដើមថ្មីឬ?");
            A("Rotate, straighten, brighten, sharpen and crop the selected student's photo, and clean its background (Ctrl+R)",
                "បង្វិល តម្រង់ បង្កើនពន្លឺ ធ្វើឱ្យច្បាស់ និងកាត់រូបថតរបស់និស្សិតដែលបានជ្រើស ហើយសម្អាតផ្ទៃខាងក្រោយរបស់វា (Ctrl+R)");
            A("Photo saved: {0}  (original kept in _original)", "បានរក្សាទុករូបថត៖ {0}  (រូបដើមរក្សាទុកក្នុង _original)");
            A("Crop the selected student's photo and remove the wall / screen behind it (Ctrl+B)",
                "កាត់រូបថតនិស្សិតដែលបានជ្រើស ហើយលុបជញ្ជាំង / ផ្ទាំងនៅពីក្រោយ (Ctrl+B)");
            A("Card Template…", "គំរូកាត…");
            A("Choose the card design (Classic, Modern, Minimal, Ribbon or your Custom design) with a live preview of front and back",
                "ជ្រើសការរចនាកាត (បុរាណ ទំនើប សាមញ្ញ ខ្សែបូ ឬការរចនាផ្ទាល់ខ្លួន) ដោយមើលផ្នែកមុខ និងក្រោយផ្ទាល់");
            A("Card Designer…", "រចនាកាត…");
            A("Design your own card: place text, student fields, photo, QR codes, images and shapes on the front and back",
                "រចនាកាតផ្ទាល់ខ្លួន៖ ដាក់អត្ថបទ ព័ត៌មាននិស្សិត រូបថត កូដ QR រូបភាព និងរាងនានាលើផ្នែកមុខ និងក្រោយ");
            A("Card Text…", "អត្ថបទលើកាត…");
            A("Edit the fixed text printed on the cards and choose the director signature",
                "កែអត្ថបទថេរដែលបោះពុម្ពលើកាត និងជ្រើសហត្ថលេខានាយក");
            A("APP", "កម្មវិធី");
            A("Full Screen", "អេក្រង់ពេញ");

            // ---- Notifications (bell in the header) ----
            A("Notifications", "ការជូនដំណឹង");
            A("Notifications: warnings, errors and finished jobs (Ctrl+Shift+N)",
                "ការជូនដំណឹង៖ ការព្រមាន កំហុស និងការងារដែលបានបញ្ចប់ (Ctrl+Shift+N)");
            A("Clear all", "សម្អាតទាំងអស់");
            A("{0} new", "ថ្មី {0}");
            A("Just now", "មុននេះបន្តិច");
            A("{0} min ago", "{0} នាទីមុន");
            A("{0} h ago", "{0} ម៉ោងមុន");
            A("You're all caught up", "គ្មានការជូនដំណឹងថ្មីទេ");
            A("Warnings, errors and finished jobs appear here.", "ការព្រមាន កំហុស និងការងារដែលបានបញ្ចប់ នឹងបង្ហាញនៅទីនេះ។");
            A("Preview error", "កំហុសការមើលជាមុន");
            A("Something went wrong", "មានបញ្ហាកើតឡើង");
            A("Card files missing", "ខ្វះឯកសារកាត");
            A("Print history not saved", "មិនបានរក្សាទុកប្រវត្តិបោះពុម្ព");
            A("No students found", "រកមិនឃើញនិស្សិត");
            A("Something is missing", "មានអ្វីមួយខ្វះ");
            A("No card printer found", "រកមិនឃើញម៉ាស៊ីនបោះពុម្ពកាត");
            A("Tray slots", "រន្ធថាស");
            A("Printing stopped", "បានឈប់បោះពុម្ព");
            A("License expiring soon", "អាជ្ញាប័ណ្ណជិតផុតកំណត់");
            A("Update available", "មានកំណែថ្មី");
            A("Printing finished", "បោះពុម្ពរួចរាល់");
            A("Students loaded", "បានផ្ទុកនិស្សិត");
            A("Photos downloaded", "បានទាញយករូបថត");
            A("RFID card saved", "បានរក្សាទុកកាត RFID");
            A("Copied to the clipboard. Paste it in the sheet (Ctrl+V).", "បានចម្លងទៅក្ដារតម្បៀតខ្ទាស់។ បិទភ្ជាប់វាក្នុងសន្លឹក (Ctrl+V)។");
            A("Copy the row and paste it in the sheet.", "ចម្លងជួរនេះ ហើយបិទភ្ជាប់វាក្នុងសន្លឹក។");
            A("Could not copy: the clipboard is in use. Try again.", "មិនអាចចម្លងបានទេ៖ ក្ដារតម្បៀតខ្ទាស់កំពុងប្រើ។ សូមព្យាយាមម្ដងទៀត។");
            A("Copy Card with Message…", "ចម្លងកាតជាមួយសារ…");
            A("Copy Card with Message", "ចម្លងកាតជាមួយសារ");
            A("Copy Card + Message", "ចម្លងកាត + សារ");
            A("Copy the selected student's card as a picture together with a message (name, NPIC-ID…) that you write once (Ctrl+Alt+M)",
                "ចម្លងកាតរបស់និស្សិតដែលបានជ្រើសជារូបភាព រួមជាមួយសារ (ឈ្មោះ អត្តលេខ…) ដែលអ្នកសរសេរតែម្ដង (Ctrl+Alt+M)");
            A("Copy Image with Text makes one picture with the message under the card: it pastes in any app. Copy Card + Message keeps the message as text, for Word and Outlook.",
                "ចម្លងរូបភាពមានអក្សរ បង្កើតរូបភាពតែមួយដែលមានសារនៅក្រោមកាត៖ បិទភ្ជាប់បានក្នុងគ្រប់កម្មវិធី។ ចម្លងកាត + សារ រក្សាសារជាអក្សរ សម្រាប់ Word និង Outlook។");
            A("Copy Image with Text", "ចម្លងរូបភាពមានអក្សរ");
            A("Image with text copied: paste it with Ctrl+V.", "បានចម្លងរូបភាពមានអក្សរ៖ បិទភ្ជាប់ដោយ Ctrl+V។");
            A("Card and message copied: paste them with Ctrl+V.", "បានចម្លងកាត និងសារ៖ បិទភ្ជាប់ដោយ Ctrl+V។");
            A("Message copied: paste it with Ctrl+V.", "បានចម្លងសារ៖ បិទភ្ជាប់ដោយ Ctrl+V។");
            A("Your choices could not be saved for next time.", "មិនអាចរក្សាទុកជម្រើសរបស់អ្នកសម្រាប់លើកក្រោយបានទេ។");
            A("Select the side automatically", "ជ្រើសផ្នែកដោយស្វ័យប្រវត្តិ");
            A("The side of the card you right-clicked; from the menu or Ctrl+Alt+M, the side that prints (violet outline)",
                "ផ្នែកនៃកាតដែលអ្នកបានចុចស្ដាំ; ពីម៉ឺនុយ ឬ Ctrl+Alt+M គឺផ្នែកដែលនឹងបោះពុម្ព (ស៊ុមពណ៌ស្វាយ)");
            A("Settings imported", "បាននាំចូលការកំណត់");
            A("Card design saved", "បានរក្សាទុកការរចនាកាត");

            // ---- Menu bar ----
            A("Data", "ទិន្នន័យ");
            A("Card", "កាត");
            A("App", "កម្មវិធី");
            A("Find Student", "ស្វែងរកនិស្សិត");
            A("Language: switch between English and Khmer (Ctrl+Shift+L)", "ភាសា៖ ប្ដូររវាងអង់គ្លេស និងខ្មែរ (Ctrl+Shift+L)");
            A("Full-screen card preview (F11)", "មើលកាតជាមុនពេញអេក្រង់ (F11)");
            A("Settings & Help…", "ការកំណត់ និងជំនួយ…");
            A("{0}, Theme Color, Language (Ctrl+Shift+L), Folders (Ctrl+Shift+F), All Settings (Ctrl+,), " +
              "Epson Driver Setup (Ctrl+Shift+E), System Info (Ctrl+Shift+I), Check for Updates (Ctrl+U) and Help & About (F1) in one page",
                "{0} ពណ៌ចម្បង ភាសា (Ctrl+Shift+L) ថត (Ctrl+Shift+F) ការកំណត់ទាំងអស់ (Ctrl+,) " +
                "ការកំណត់ Driver Epson (Ctrl+Shift+E) ព័ត៌មានប្រព័ន្ធ (Ctrl+Shift+I) ពិនិត្យរកកំណែថ្មី (Ctrl+U) និងជំនួយ និងអំពី (F1) ក្នុងទំព័រតែមួយ");
            A("LANGUAGE", "ភាសា");

            // ---- Header and stat tiles ----
            A("Good morning", "អរុណសួស្តី");
            A("Good afternoon", "ទិវាសួស្តី");
            A("Good evening", "សាយណ្ហសួស្តី");
            A("Good morning, {0}", "អរុណសួស្តី {0}");
            A("Good afternoon, {0}", "ទិវាសួស្តី {0}");
            A("Good evening, {0}", "សាយណ្ហសួស្តី {0}");
            A("Find a student, check the card, then print.", "ស្វែងរកនិស្សិត ពិនិត្យកាត រួចបោះពុម្ព។");
            A("Side of the card that Print Selected sends to the printer",
                "ផ្នែកនៃកាតដែល បោះពុម្ពដែលបានជ្រើស ផ្ញើទៅម៉ាស៊ីនបោះពុម្ព");
            A("Print side", "ផ្នែកបោះពុម្ព");
            A("Print Selected", "បោះពុម្ពដែលបានជ្រើស");
            A("Print the selected students, tray load by tray load (Ctrl+P prints the front)",
                "បោះពុម្ពនិស្សិតដែលបានជ្រើស ម្ដងមួយថាសៗ (Ctrl+P បោះពុម្ពខាងមុខ)");
            A("Print Back…", "បោះពុម្ពខាងក្រោយ…");
            A("Print copies of the card back — the same for every student, no student needed (Ctrl+Shift+P)",
                "បោះពុម្ពច្បាប់ចម្លងនៃខាងក្រោយកាត — ដូចគ្នាសម្រាប់និស្សិតទាំងអស់ មិនចាំបាច់ជ្រើសនិស្សិត (Ctrl+Shift+P)");

            // ---- Print Back popup (PrintBackForm) ----
            A("Print Back", "បោះពុម្ពខាងក្រោយ");
            A("The back is the same for every student — no student needs to be selected",
                "ខាងក្រោយកាតដូចគ្នាសម្រាប់និស្សិតទាំងអស់ — មិនចាំបាច់ជ្រើសនិស្សិតទេ");
            A("Uses \"Rotate back 180°\" and the slot positions from Print setup. Blank backs are not added to the print history.",
                "ប្រើ \"បង្វិលផ្នែកក្រោយ 180°\" និងទីតាំងរន្ធពី ការរៀបចំបោះពុម្ព។ ខាងក្រោយទទេមិនត្រូវបានបញ្ចូលក្នុងប្រវត្តិបោះពុម្ពទេ។");
            A("Start printing without messages (no printer check, no tray load messages)",
                "ចាប់ផ្ដើមបោះពុម្ពដោយមិនបង្ហាញសារ (មិនពិនិត្យម៉ាស៊ីនបោះពុម្ព មិនបង្ហាញសារថាស)");
            A("Cards per tray load", "កាតក្នុងមួយថាស");
            A("Type 1 to {0}", "វាយលេខពី 1 ដល់ {0}");
            A("Print setup ({0})", "ការរៀបចំបោះពុម្ព ({0})");
            A("1 card", "1 កាត");
            A("{0} cards", "{0} កាត");
            A("{0} cards · {1} per load", "{0} កាត · {1} ក្នុងមួយថាស");
            A("1 tray load", "1 ថាស");
            A("{0} tray loads", "{0} ថាស");
            A("Print", "បោះពុម្ព");
            A("Slot 1: Back side", "រន្ធ 1៖ ផ្នែកខាងក្រោយ");
            A("Slot 2: Back side", "រន្ធ 2៖ ផ្នែកខាងក្រោយ");
            A("Slot 3: Back side", "រន្ធ 3៖ ផ្នែកខាងក្រោយ");
            A("Slot 4: Back side", "រន្ធ 4៖ ផ្នែកខាងក្រោយ");
            A("Printing cancelled after {0} card back(s).", "បានបោះបង់ការបោះពុម្ព បន្ទាប់ពីខាងក្រោយកាត {0}។");
            A("Done: {0} card back(s) printed.", "រួចរាល់៖ បានបោះពុម្ពខាងក្រោយកាត {0}។");
            A("Total students", "និស្សិតសរុប");
            A("No list loaded", "មិនទាន់ផ្ទុកបញ្ជី");
            A("Selected to print", "បានជ្រើសដើម្បីបោះពុម្ព");
            A("Search for a student", "ស្វែងរកនិស្សិតម្នាក់");
            A("Printed today", "បោះពុម្ពថ្ងៃនេះ");
            A("Open the student gallery (Ctrl+G)", "បើកវិចិត្រសាលនិស្សិត (Ctrl+G)");
            A("Open the print history (Ctrl+H)", "បើកប្រវត្តិបោះពុម្ព (Ctrl+H)");
            A("Nothing printed yet", "មិនទាន់បានបោះពុម្ពទេ");
            A("{0} card sides printed in total", "បានបោះពុម្ពសរុប {0} ផ្នែកកាត");
            A("Print history unavailable", "មិនអាចប្រើប្រវត្តិបោះពុម្ពបាន");
            A("{0} match the search", "{0} ត្រូវនឹងការស្វែងរក");
            A("{0} chosen in the Gallery", "{0} បានជ្រើសក្នុងវិចិត្រសាល");
            A("Showing {0} student chosen in the Gallery", "បង្ហាញនិស្សិត {0} នាក់ ដែលបានជ្រើសក្នុងវិចិត្រសាល");
            A("Showing {0} students chosen in the Gallery", "បង្ហាញនិស្សិត {0} នាក់ ដែលបានជ្រើសក្នុងវិចិត្រសាល");
            A("Show every student in the list again (Esc in the search box)",
                "បង្ហាញនិស្សិតទាំងអស់ក្នុងបញ្ជីម្ដងទៀត (Esc ក្នុងប្រអប់ស្វែងរក)");
            A("None of the students chosen in the Gallery are in this list.",
                "គ្មាននិស្សិតដែលបានជ្រើសក្នុងវិចិត្រសាល នៅក្នុងបញ្ជីនេះទេ។");
            A("Click  Show all  to see every student.", "ចុច  បង្ហាញទាំងអស់  ដើម្បីមើលនិស្សិតទាំងអស់។");
            A("Showing the student chosen in the Gallery. Click Show all to see every student.",
                "កំពុងបង្ហាញនិស្សិតដែលបានជ្រើសក្នុងវិចិត្រសាល។ ចុច បង្ហាញទាំងអស់ ដើម្បីមើលនិស្សិតទាំងអស់។");
            A("Showing the {0} students chosen in the Gallery, all selected. Click Show all to see every student.",
                "កំពុងបង្ហាញនិស្សិត {0} នាក់ ដែលបានជ្រើសក្នុងវិចិត្រសាល ហើយបានជ្រើសទាំងអស់។ ចុច បង្ហាញទាំងអស់ ដើម្បីមើលនិស្សិតទាំងអស់។");
            A("from {0}", "ពី {0}");
            A("in the list", "ក្នុងបញ្ជី");
            A("{0} tray load(s)  ·  {1} side", "ដាក់ថាស {0} ដង  ·  ផ្នែក{1}");
            // Summary line under the greeting (replaces the stat tiles)
            A("{0} selected  ·  {1} tray load(s)  ·  {2} side", "បានជ្រើស {0}  ·  ដាក់ថាស {1} ដង  ·  ផ្នែក{2}");
            A("Nothing selected", "មិនទាន់ជ្រើស");
            A("{0} printed today", "បោះពុម្ព {0} ថ្ងៃនេះ");

            // ---- Student search (on the card preview) and Student card ----
            A("Search a student by ID, name, faculty or RFID card…   (Ctrl+F)", "ស្វែងរកនិស្សិតតាមអត្តលេខ ឈ្មោះ មហាវិទ្យាល័យ ឬកាត RFID…   (Ctrl+F)");

            // ---- Find Student popup ( / ) ----
            A("Search a student by ID, name, faculty or RFID card…", "ស្វែងរកនិស្សិតតាមអត្តលេខ ឈ្មោះ មហាវិទ្យាល័យ ឬកាត RFID…");
            A("Type an ID, name, faculty or RFID card  ·  Enter shows the card",
                "វាយអត្តលេខ ឈ្មោះ មហាវិទ្យាល័យ ឬកាត RFID  ·  Enter ដើម្បីបង្ហាញកាត");
            A("↑ ↓  choose    ·    Enter  show the card    ·    Esc  close",
                "↑ ↓  ជ្រើសរើស    ·    Enter  បង្ហាញកាត    ·    Esc  បិទ");
            A("Previous student (Page Up in the search box)", "និស្សិតមុន (Page Up ក្នុងប្រអប់ស្វែងរក)");
            A("Next student (Page Down in the search box)", "និស្សិតបន្ទាប់ (Page Down ក្នុងប្រអប់ស្វែងរក)");
            A("No students loaded yet. Click Import… to load them (Ctrl+L).",
                "មិនទាន់មាននិស្សិតត្រូវបានផ្ទុកនៅឡើយទេ។ ចុច នាំចូល… ដើម្បីផ្ទុក (Ctrl+L)។");
            A("{0} more — type more of the ID or name to narrow the list.",
                "{0} នាក់ទៀត — វាយអត្តលេខ ឬឈ្មោះបន្ថែម ដើម្បីបង្រួមបញ្ជី។");
            A("No student selected.", "មិនទាន់ជ្រើសនិស្សិតទេ។");
            A("Search for a student above the card preview (Ctrl+F) to see their card,",
                "ស្វែងរកនិស្សិតនៅខាងលើការមើលកាតជាមុន (Ctrl+F) ដើម្បីមើលកាតរបស់គាត់");
            A("or click  View List  to choose students in the Gallery.", "ឬចុច  មើលបញ្ជី  ដើម្បីជ្រើសនិស្សិតក្នុងវិចិត្រសាល។");
            A("Load the student list from Excel, CSV, the web API or SQL Server (Ctrl+L)",
                "ផ្ទុកបញ្ជីនិស្សិតពី Excel, CSV, web API ឬ SQL Server (Ctrl+L)");
            A("View List", "មើលបញ្ជី");
            A("All Students", "និស្សិតទាំងអស់");
            A("Show every loaded student as a list in the main window: search, sort, filter and export to Excel. " +
              "Double-click a student to see their card; click again, or press Esc, to go back to the cards",
                "បង្ហាញនិស្សិតដែលបានផ្ទុកទាំងអស់ជាបញ្ជីក្នុងផ្ទាំងមេ៖ ស្វែងរក តម្រៀប តម្រង និងនាំចេញទៅ Excel។ " +
                "ចុចពីរដងលើនិស្សិតដើម្បីមើលកាតរបស់គាត់ ចុចម្តងទៀត ឬចុច Esc ដើម្បីត្រឡប់ទៅកាតវិញ");
            A("View every loaded student with photo, details and print status; choose up to 4 to print (Ctrl+G)",
                "មើលនិស្សិតដែលបានផ្ទុកទាំងអស់ ជាមួយរូបថត ព័ត៌មានលម្អិត និងស្ថានភាពបោះពុម្ព ហើយជ្រើសរហូតដល់ 4 នាក់ដើម្បីបោះពុម្ព (Ctrl+G)");
            // Selected students (at most 4: one per tray slot)
            A("{0} / {1} selected — you can pick {2} more.", "បានជ្រើស {0} / {1} — អាចជ្រើសបាន {2} នាក់ទៀត។");
            A("{0} / {0} selected — the most at once. Remove one (✕) to pick another.",
                "បានជ្រើស {0} / {0} — ច្រើនបំផុតក្នុងពេលតែមួយ។ ដកម្នាក់ចេញ (✕) ដើម្បីជ្រើសម្នាក់ទៀត។");
            A("Not added: {0}. {1} students are already selected (one per tray slot) — remove one (✕) first.",
                "មិនបានបន្ថែម៖ {0}។ បានជ្រើសនិស្សិត {1} នាក់រួចហើយ (ម្នាក់ក្នុងមួយរន្ធ) — សូមដកម្នាក់ចេញ (✕) ជាមុនសិន។");
            A("Slot {0} · click to show this student", "រន្ធ {0} · ចុចដើម្បីបង្ហាញនិស្សិតនេះ");
            A("Slot {0} · click to show this student · double-click to enlarge", "រន្ធ {0} · ចុចដើម្បីបង្ហាញនិស្សិតនេះ · ចុចពីរដងដើម្បីពង្រីក");
            A("Empty slot", "រន្ធទទេ");
            A("Remove from the selection", "ដកចេញពីការជ្រើស");
            A("Clear", "សម្អាត");
            A("Remove every student from the selection", "ដកនិស្សិតទាំងអស់ចេញពីការជ្រើស");
            A("{0} students", "និស្សិត {0} នាក់");
            A("{0} of {1} students", "និស្សិត {0} ក្នុងចំណោម {1} នាក់");
            A("{0}  ·  {1} selected", "{0}  ·  បានជ្រើស {1}");
            A("No students loaded yet.", "មិនទាន់មាននិស្សិតត្រូវបានផ្ទុកនៅឡើយទេ។");
            A("Click  Import Students…  in the sidebar (Ctrl+L) to load them from Excel, CSV, API or SQL Server.",
                "ចុច  នាំចូលនិស្សិត…  នៅរបារចំហៀង (Ctrl+L) ដើម្បីផ្ទុកពី Excel, CSV, API ឬ SQL Server។");
            A("No list yet? Save an Excel template there to fill in.", "មិនទាន់មានបញ្ជី? រក្សាទុកគំរូ Excel នៅទីនោះដើម្បីបំពេញ។");
            A("New to Card Studio? Press F1 for the user guide.", "ទើបប្រើ Card Studio ដំបូង? ចុច F1 ដើម្បីមើលការណែនាំប្រើប្រាស់។");
            A("No students match “{0}”.", "គ្មាននិស្សិតត្រូវនឹង “{0}” ទេ។");
            A("Press Esc to clear the search.", "ចុច Esc ដើម្បីសម្អាតការស្វែងរក។");
            // Student list columns
            A("ID", "អត្តលេខ");
            A("Name (KH)", "ឈ្មោះ (ខ្មែរ)");
            A("Name (EN)", "ឈ្មោះ (ឡាតាំង)");
            A("Sex", "ភេទ");
            A("Date of birth", "ថ្ងៃខែឆ្នាំកំណើត");
            A("Faculty", "មហាវិទ្យាល័យ");
            A("Level", "កម្រិត");
            A("Gen.", "ជំនាន់");
            A("Valid until", "សុពលភាពដល់");
            A("Start date", "ថ្ងៃចាប់ផ្ដើម");

            // ---- Card preview ----
            A("Card preview", "មើលកាតជាមុន");
            A("Select a student", "ជ្រើសនិស្សិតម្នាក់");
            A("Search for a student to see the card", "ស្វែងរកនិស្សិតដើម្បីមើលកាត");
            A("No students loaded yet", "មិនទាន់មាននិស្សិតត្រូវបានផ្ទុក");
            A("Back side", "ផ្នែកខាងក្រោយ");
            A("Click to print this side · double-click to enlarge", "ចុចដើម្បីបោះពុម្ពផ្នែកនេះ · ចុចពីរដងដើម្បីពង្រីក");
            A("Grid", "ក្រឡា");
            A("Grid ✓", "ក្រឡា ✓");
            A("Show / hide a millimetre grid on the front and back previews (not printed)",
                "បង្ហាញ / លាក់ក្រឡាមីលីម៉ែត្រលើការមើលជាមុនផ្នែកមុខ និងក្រោយ (មិនបោះពុម្ព)");
            A("Enlarge", "ពង្រីក");
            A("3D View", "មើល 3D");
            A("Turn the card in 3D: drag to rotate it, flip between front and back (Shift+F11)",
                "បង្វិលកាតជា 3D៖ អូសដើម្បីបង្វិល ត្រឡប់រវាងផ្នែកមុខ និងក្រោយ (Shift+F11)");

            // ---- Print setup: Printer ----
            A("Print setup", "ការកំណត់បោះពុម្ព");
            A("RFID", "RFID");
            A("Printer = driver and checks · Tray = slot positions and card orientation · " +
              "RFID = save the printed card's chip number to the RFID CSV file",
                "ម៉ាស៊ីនបោះពុម្ព = driver និងការពិនិត្យ · ថាស = ទីតាំងរន្ធ និងទិសកាត · " +
                "RFID = រក្សាទុកលេខឈីបរបស់កាតដែលបានបោះពុម្ពទៅឯកសារ RFID CSV");
            A("Show all", "បង្ហាញទាំងអស់");
            A("List every installed printer, not only card printers",
                "បង្ហាញម៉ាស៊ីនបោះពុម្ពដែលបានដំឡើងទាំងអស់ មិនមែនតែម៉ាស៊ីនបោះពុម្ពកាតទេ");
            A("Driver Setup…", "ការកំណត់ Driver…");
            A("Epson printers: paper source, paper type and quality (Ctrl+Shift+E)",
                "ម៉ាស៊ីនបោះពុម្ព Epson៖ ប្រភពក្រដាស ប្រភេទក្រដាស និងគុណភាព (Ctrl+Shift+E)");
            A("Check Printer", "ពិនិត្យម៉ាស៊ីនបោះពុម្ព");
            A("Show the page setup and any problems found", "បង្ហាញការកំណត់ទំព័រ និងបញ្ហាដែលរកឃើញ");
            A("Test Print", "បោះពុម្ពសាកល្បង");
            A("Print a calibration card to tune slot X / Y", "បោះពុម្ពកាតតម្រឹម ដើម្បីកែតម្រូវ X / Y របស់រន្ធ");
            A("Print Queue…", "ជួរបោះពុម្ព…");
            A("No card printer selected.", "មិនទាន់ជ្រើសម៉ាស៊ីនបោះពុម្ពកាត។");

            // ---- Print setup: Tray ----
            A("Slot 1", "រន្ធ 1");
            A("Slot 2", "រន្ធ 2");
            A("Slot 3", "រន្ធ 3");
            A("Slot 4", "រន្ធ 4");
            A("Position", "ទីតាំង");
            A("The tray slot whose X / Y you edit below. You can also click a slot on the map.",
                "រន្ធថាសដែលអ្នកកែ X / Y ខាងក្រោម។ អ្នកក៏អាចចុចលើរន្ធនៅលើផែនទីបានដែរ។");
            A("Per tray load", "ក្នុងមួយថាស");
            A("Auto = when 2 or more cards are printed, one card per slot that is set up (slot 1, 2, 3, 4 in order: " +
              "on the page and not on top of another slot); otherwise slot 1 only.\n" +
              "1 … 4 = always that many slots (slot 1 up to slot 4).",
                "ស្វ័យប្រវត្តិ = នៅពេលបោះពុម្ពកាត 2 ឡើងទៅ កាតមួយក្នុងរន្ធនីមួយៗដែលបានកំណត់ (រន្ធ 1, 2, 3, 4 តាមលំដាប់៖ " +
                "នៅលើទំព័រ ហើយមិនជាន់លើរន្ធផ្សេង) បើមិនដូច្នោះទេ តែរន្ធ 1។\n" +
                "1 … 4 = ប្រើរន្ធចំនួននោះជានិច្ច (ពីរន្ធ 1 ដល់រន្ធ 4)។");
            A("Card on tray", "កាតលើថាស");
            A("Horizontal", "ផ្ដេក");
            A("Vertical (turn right 90°)", "បញ្ឈរ (បង្វិលស្ដាំ 90°)");
            A("Vertical (turn left 90°)", "បញ្ឈរ (បង្វិលឆ្វេង 90°)");
            A("How the card lies in the tray pocket.\n" +
              "Vertical = the long side of the card runs in the feed direction (54 x 85.6 mm on the page).\n" +
              "If the card comes out upside down, pick the other Vertical option.",
                "របៀបដែលកាតដាក់ក្នុងរន្ធថាស។\n" +
                "បញ្ឈរ = ជ្រុងវែងរបស់កាតស្របនឹងទិសបញ្ចូល (54 x 85.6 mm លើទំព័រ)។\n" +
                "ប្រសិនបើកាតចេញមកបញ្ច្រាស សូមជ្រើសជម្រើសបញ្ឈរមួយទៀត។");
            A("Rotate 180°", "បង្វិល 180°");
            A("Rotate the front side 180° when printing", "បង្វិលផ្នែកមុខ 180° ពេលបោះពុម្ព");
            A("Rotate the back side 180° when printing", "បង្វិលផ្នែកក្រោយ 180° ពេលបោះពុម្ព");
            A("Save slot positions and print options", "រក្សាទុកទីតាំងរន្ធ និងជម្រើសបោះពុម្ព");
            A("Slot 1 X: distance from the left edge of the page (mm)", "រន្ធ 1 X៖ ចម្ងាយពីគែមឆ្វេងនៃទំព័រ (mm)");
            A("Slot 1 Y: distance from the top edge of the page (mm)", "រន្ធ 1 Y៖ ចម្ងាយពីគែមខាងលើនៃទំព័រ (mm)");
            A("Slot 2 X: distance from the left edge of the page (mm)", "រន្ធ 2 X៖ ចម្ងាយពីគែមឆ្វេងនៃទំព័រ (mm)");
            A("Slot 2 Y: distance from the top edge of the page (mm)", "រន្ធ 2 Y៖ ចម្ងាយពីគែមខាងលើនៃទំព័រ (mm)");
            A("Slot {0} X: distance from the left edge of the page (mm)", "រន្ធ {0} X៖ ចម្ងាយពីគែមឆ្វេងនៃទំព័រ (mm)");
            A("Slot {0} Y: distance from the top edge of the page (mm)", "រន្ធ {0} Y៖ ចម្ងាយពីគែមខាងលើនៃទំព័រ (mm)");
            A("Prints", "បោះពុម្ព");
            A("Not used now", "មិនប្រើពេលនេះ");
            A("Problem", "មានបញ្ហា");
            A("Page {0:0.#} × {1:0.#} mm", "ទំព័រ {0:0.#} × {1:0.#} mm");
            A("Page size unknown", "មិនស្គាល់ទំហំទំព័រ");
            A("Where each tray slot lands on the printer page. Click a slot to edit its X / Y.",
                "ទីតាំងរន្ធថាសនីមួយៗនៅលើទំព័របោះពុម្ព។ ចុចលើរន្ធមួយ ដើម្បីកែ X / Y របស់វា។");
            A("Where slot 1 and slot 2 land on the printer page. Click a slot to edit its X / Y.",
                "ទីតាំងរន្ធ 1 និងរន្ធ 2 នៅលើទំព័របោះពុម្ព។ ចុចលើរន្ធមួយ ដើម្បីកែ X / Y របស់វា។");
            A("{0} card(s) → {1} tray load(s)", "កាត {0} → ដាក់ថាស {1} ដង");
            A("{0} card(s) → {1} tray load(s), {2} per load", "កាត {0} → ដាក់ថាស {1} ដង, {2} ក្នុងមួយដង");
            A("{0} card(s) → {1} tray load(s), slot 1 only — slot 2 not usable",
                "កាត {0} → ដាក់ថាស {1} ដង, តែរន្ធ 1 — រន្ធ 2 មិនអាចប្រើបាន");

            // ---- Print setup: RFID ----
            A("Tap the card on the reader…", "ប៉ះកាតលើឧបករណ៍អាន…");
            A("Generation (gen_no) saved with the card number in the RFID file.\n" +
              "Filled from the selected student; type it when the student list has none " +
              "(it is kept for the next students without one).",
                "ជំនាន់ (gen_no) ដែលរក្សាទុកជាមួយលេខកាត ក្នុងឯកសារ RFID។\n" +
                "បំពេញពីនិស្សិតដែលបានជ្រើស៖ វាយបញ្ចូល ពេលបញ្ជីនិស្សិតគ្មានវា " +
                "(វានៅដដែល សម្រាប់និស្សិតបន្ទាប់ដែលគ្មានវា)។");
            A("Gen. {0}", "ជំនាន់ {0}");
            A("RFID card number (UID). A USB reader types it here and presses Enter, which uploads it.",
                "លេខកាត RFID (UID)។ ឧបករណ៍អាន USB វាយលេខនៅទីនេះ ហើយចុច Enter ដែលផ្ទុកវាឡើង។");
            A("Upload", "ផ្ទុកឡើង");
            A("Saving…", "កំពុងរក្សាទុក…");
            A("Save this RFID card number for the selected student in the RFID CSV file (Enter)",
                "រក្សាទុកលេខកាត RFID នេះសម្រាប់និស្សិតដែលបានជ្រើស ក្នុងឯកសារ RFID CSV (Enter)");
            A("List…", "បញ្ជី…");
            A("Every saved card number, and loaded students who have no card yet (Ctrl+Shift+R)",
                "លេខកាតដែលបានរក្សាទុកទាំងអស់ និងនិស្សិតដែលបានផ្ទុកតែមិនទាន់មានកាត (Ctrl+Shift+R)");
            A("Choose where the RFID CSV file is kept, e.g. a shared network folder used by several PCs",
                "ជ្រើសកន្លែងរក្សាទុកឯកសារ RFID CSV ឧ. ថតបណ្ដាញរួមដែលកុំព្យូទ័រច្រើនប្រើ");
            A("Select the student whose card you printed", "ជ្រើសនិស្សិតដែលអ្នកបានបោះពុម្ពកាត");
            A("Printed {0}  ·  tap the card on the reader", "បានបោះពុម្ព {0}  ·  ប៉ះកាតលើឧបករណ៍អាន");
            A("Select by phone scan", "ជ្រើសដោយស្កេនទូរស័ព្ទ");
            A("Ticked: a card scanned in the phone app (Check card or Find on PC) selects its student here and puts the " +
              "cursor in the RFID box. Tap the same card on the reader to save it, then scan the next one.",
                "បើធីក៖ កាតដែលស្កេនក្នុងកម្មវិធីទូរស័ព្ទ (ពិនិត្យកាត ឬស្វែងរកលើកុំព្យូទ័រ) ជ្រើសនិស្សិតនៅទីនេះ ហើយដាក់ទស្សន៍ទ្រនិច" +
                "ក្នុងប្រអប់ RFID។ ប៉ះកាតដដែលលើឧបករណ៍អាន ដើម្បីរក្សាទុក រួចស្កេនកាតបន្ទាប់។");
            A("Scan the card on the phone first", "ស្កេនកាតលើទូរស័ព្ទជាមុនសិន");
            A("Not saved: scan the card on the phone first, then tap it on the reader.",
                "មិនបានរក្សាទុក៖ ស្កេនកាតលើទូរស័ព្ទជាមុនសិន រួចប៉ះវាលើឧបករណ៍អាន។");
            A("Scan a card on the phone, then tap it on the RFID reader to save it.",
                "ស្កេនកាតលើទូរស័ព្ទ រួចប៉ះវាលើឧបករណ៍អាន RFID ដើម្បីរក្សាទុក។");
            A("Select by phone scan is off: scanned cards open the Student Dashboard.",
                "ការជ្រើសដោយស្កេនទូរស័ព្ទបានបិទ៖ កាតដែលស្កេនបើកផ្ទាំងគ្រប់គ្រងនិស្សិត។");
            A("{0} is selected: tap the card on the RFID reader", "បានជ្រើស {0}៖ ប៉ះកាតលើឧបករណ៍អាន RFID");
            A("Close the Mobile App page on the PC, then scan the card again.",
                "បិទផ្ទាំងកម្មវិធីទូរស័ព្ទលើកុំព្យូទ័រ រួចស្កេនកាតម្ដងទៀត។");
            A("Card Studio is saving an RFID card. Scan the card again in a moment.",
                "Card Studio កំពុងរក្សាទុកកាត RFID។ សូមស្កេនកាតម្ដងទៀតបន្តិចទៀត។");
            A("Not printed yet — print the card first", "មិនទាន់បោះពុម្ព — សូមបោះពុម្ពកាតជាមុនសិន");
            A("Saves to {0}  (app data)", "រក្សាទុកទៅ {0}  (ទិន្នន័យកម្មវិធី)");
            A("Saves to {0}  ·  {1}", "រក្សាទុកទៅ {0}  ·  {1}");
            A("RFID CSV file: {0}", "ឯកសារ RFID CSV៖ {0}");
            A("✓ {0}: replaced {1} with {2}  ({3})", "✓ {0}៖ បានជំនួស {1} ដោយ {2}  ({3})");
            A("✓ {0}: already saved: {1}  ({2})", "✓ {0}៖ បានរក្សាទុករួចហើយ៖ {1}  ({2})");
            A("✓ {0}: saved {1}  ({2})", "✓ {0}៖ បានរក្សាទុក {1}  ({2})");
            A("✓ {0}: replaced {1} with {2}  ({3})  ·  removed from the list",
                "✓ {0}៖ បានជំនួស {1} ដោយ {2}  ({3})  ·  បានដកចេញពីបញ្ជី");
            A("✓ {0}: already saved: {1}  ({2})  ·  removed from the list",
                "✓ {0}៖ បានរក្សាទុករួចហើយ៖ {1}  ({2})  ·  បានដកចេញពីបញ្ជី");
            A("✓ {0}: saved {1}  ({2})  ·  removed from the list", "✓ {0}៖ បានរក្សាទុក {1}  ({2})  ·  បានដកចេញពីបញ្ជី");
            A("Not saved — kept card {0} for {1}.", "មិនបានរក្សាទុក — រក្សាកាត {0} សម្រាប់ {1}។");
            A("Not saved — card {0} belongs to student {1}.", "មិនបានរក្សាទុក — កាត {0} ជារបស់និស្សិត {1}។");
            A("Not saved — {0}", "មិនបានរក្សាទុក — {0}");
            A("“{0}” is not an RFID card number.", "“{0}” មិនមែនជាលេខកាត RFID ទេ។");
        }

        /// <summary>Status bar, message boxes and the Import from API dialog of the main window.</summary>
        private static void MainWindowMessages()
        {
            // ---- Settings and printers ----
            A("Settings saved.", "បានរក្សាទុកការកំណត់។");
            A("Settings imported.", "បាននាំចូលការកំណត់។");
            A("No card printer found ({0}). Install the Epson L8050 driver, or tick \"Show all\".",
                "រកមិនឃើញម៉ាស៊ីនបោះពុម្ពកាត ({0})។ សូមដំឡើង driver Epson L8050 ឬធីក \"បង្ហាញទាំងអស់\"។");
            A("Epson driver settings saved for {0}.", "បានរក្សាទុកការកំណត់ driver Epson សម្រាប់ {0}។");

            // ---- Import ----
            A("Import students", "នាំចូលនិស្សិត");
            A("Import students from API", "នាំចូលនិស្សិតពី API");
            A("Optional — leave empty if the API is public", "ស្រេចចិត្ត — ទុកទទេប្រសិនបើ API ជាសាធារណៈ");
            A("Show token", "បង្ហាញ token");
            A("Remember token on this PC (encrypted for this Windows user)",
                "ចងចាំ token លើកុំព្យូទ័រនេះ (អ៊ិនគ្រីបសម្រាប់អ្នកប្រើ Windows នេះ)");
            A("The API must return a JSON list of students (or CSV) using the CSV column names: NPIC-ID, name_kh, name_en, gender, " +
              "dob, faculty, degree, gen_no, start_date, end_date.",
                "API ត្រូវផ្ដល់បញ្ជីនិស្សិតជា JSON (ឬ CSV) ដោយប្រើឈ្មោះជួរឈរ CSV៖ NPIC-ID, name_kh, name_en, gender, " +
                "dob, faculty, degree, gen_no, start_date, end_date។");
            A("The token is sent as “Authorization: Bearer …”. Type “Header-Name: value” to use another header.",
                "Token ត្រូវបានផ្ញើជា “Authorization: Bearer …”។ វាយ “Header-Name: value” ដើម្បីប្រើ header ផ្សេង។");
            A("API address", "អាសយដ្ឋាន API");
            A("Access token", "Token ចូលប្រើ");
            A("Load Students", "ផ្ទុកនិស្សិត");
            A("Downloading students…  (Cancel stops the download)", "កំពុងទាញយកនិស្សិត…  (បោះបង់ ដើម្បីបញ្ឈប់ការទាញយក)");
            A("Missing data: the API returned no students ({0})", "ខ្វះទិន្នន័យ៖ API មិនបានផ្ដល់និស្សិតទេ ({0})");
            A("Loaded {0} student(s) from {1}", "បានផ្ទុកនិស្សិត {0} នាក់ពី {1}");
            A("Loaded {0} student(s) from {1} files", "បានផ្ទុកនិស្សិត {0} នាក់ពីឯកសារ {1}");
            A("Loaded {0} student(s) from {1} files; {2} already in an earlier file left out",
                "បានផ្ទុកនិស្សិត {0} នាក់ពីឯកសារ {1}; រំលង {2} ដែលមានក្នុងឯកសារមុនរួចហើយ");
            A("Missing data: the Google Sheet has no students", "ខ្វះទិន្នន័យ៖ Google Sheet គ្មាននិស្សិតទេ");
            A("Missing data: the SQL query returned no students ({0})", "ខ្វះទិន្នន័យ៖ សំណួរ SQL មិនបានផ្ដល់និស្សិតទេ ({0})");
            A("Loaded {0} student(s) from SQL Server {1}", "បានផ្ទុកនិស្សិត {0} នាក់ពី SQL Server {1}");
            A("Save Excel template", "រក្សាទុកគំរូ Excel");
            A("Could not save the template:", "មិនអាចរក្សាទុកគំរូបានទេ៖");
            A("Excel template saved: {0}", "បានរក្សាទុកគំរូ Excel៖ {0}");
            A("Template saved.", "បានរក្សាទុកគំរូ។");
            A("Fill in the Students sheet (one student per row), save it, then click Import Students… → From Excel…",
                "បំពេញសន្លឹក Students (និស្សិតម្នាក់ក្នុងមួយជួរ) រក្សាទុក រួចចុច នាំចូលនិស្សិត… → ពី Excel…");
            A("It is not in the Excel folder, so the Excel Files page does not list it: load it there with Open Other File…, or copy it in with Add Files….",
                "វាមិននៅក្នុងថត Excel ទេ ដូច្នេះទំព័រ ឯកសារ Excel មិនបង្ហាញវាទេ៖ ផ្ទុកវានៅទីនោះដោយ បើកឯកសារផ្សេង… ឬចម្លងវាចូលដោយ បន្ថែមឯកសារ…។");
            A("Open it now?", "បើកវាឥឡូវនេះ?");

            // ---- Photos ----
            A("Folder with photos named {StudentId}.jpg / .png", "ថតដែលមានរូបថតដាក់ឈ្មោះ {StudentId}.jpg / .png");
            A("Photo folder: {0}", "ថតរូបថត៖ {0}");
            A("Downloaded {0} photo(s) from {1} to {2}", "បានទាញយករូបថត {0} ពី {1} ទៅ {2}");
            A("No photo folder is set yet (or it no longer exists).", "មិនទាន់កំណត់ថតរូបថតទេ (ឬវាលែងមានហើយ)។");
            A("Choose one now?", "ជ្រើសរើសមួយឥឡូវនេះ?");
            A("Opened photo folder: {0}", "បានបើកថតរូបថត៖ {0}");
            A("Search for a student first (Ctrl+F).", "សូមស្វែងរកនិស្សិតជាមុនសិន (Ctrl+F)។");
            A("Choose the photo folder first (Photo Folder… in the sidebar).", "សូមជ្រើសថតរូបថតជាមុនសិន (ថតរូបថត… នៅរបារចំហៀង)។");
            A("No photo found for {0}.", "រកមិនឃើញរូបថតសម្រាប់ {0} ទេ។");
            A("Expected {0}.jpg / .png in:", "ត្រូវមាន {0}.jpg / .png នៅក្នុង៖");
            A("Original photo restored: {0}", "បានស្ដាររូបថតដើម៖ {0}");
            A("Background removed: {0}  (original kept in _original)", "បានលុបផ្ទៃខាងក្រោយ៖ {0}  (រូបដើមរក្សាទុកក្នុង _original)");
            A("Missing in {0}: {1}", "ខ្វះនៅក្នុង {0}៖ {1}");

            // ---- Card design ----
            A("Card template: {0}. Preview and printing now use this design.",
                "គំរូកាត៖ {0}។ ការមើលជាមុន និងការបោះពុម្ពឥឡូវប្រើការរចនានេះ។");
            A("Card design “{0}” saved. Preview and printing use it.", "បានរក្សាទុកការរចនាកាត “{0}”។ ការមើលជាមុន និងការបោះពុម្ពប្រើវា។");
            A("Card designs saved. Printing uses “{0}”.", "បានរក្សាទុកការរចនាកាត។ ការបោះពុម្ពប្រើ “{0}”។");
            A("Card designs saved. Pick one in Card Template… to print with it.",
                "បានរក្សាទុកការរចនាកាត។ ជ្រើសមួយក្នុង គំរូកាត… ដើម្បីបោះពុម្ពជាមួយវា។");
            A("Card text saved.", "បានរក្សាទុកអត្ថបទលើកាត។");
            A("Preview error: {0}", "កំហុសមើលជាមុន៖ {0}");

            // ---- Printing ----
            A("Install the Epson L8050 driver, then choose it in the Printer list.",
                "សូមដំឡើង driver Epson L8050 រួចជ្រើសវាក្នុងបញ្ជីម៉ាស៊ីនបោះពុម្ព។");
            A("\"{0}\" is not a card printer.", "\"{0}\" មិនមែនជាម៉ាស៊ីនបោះពុម្ពកាតទេ។");
            A("Print to it anyway?", "នៅតែបោះពុម្ពទៅវាឬ?");
            A("The card may not print:", "កាតប្រហែលជាមិនបោះពុម្ពទេ៖");
            A("Print anyway?", "នៅតែបោះពុម្ពឬ?");
            A("Slots per tray load: {0} ({1})", "រន្ធក្នុងមួយថាស៖ {0} ({1})");
            A("Slots per tray load: {0}", "រន្ធក្នុងមួយថាស៖ {0}");
            A("up to {0} cards when 2+ are selected", "រហូតដល់កាត {0} នៅពេលជ្រើស 2 ឡើងទៅ");
            A("slot 1 only — {0}", "តែរន្ធ 1 — {0}");
            A("Printer: {0}", "ម៉ាស៊ីនបោះពុម្ព៖ {0}");
            A("No problems found.", "រកមិនឃើញបញ្ហាទេ។");
            A("Problems:", "បញ្ហា៖");
            A("Calibration job sent. Insert the tray when the printer light turns on.",
                "បានផ្ញើការងារតម្រឹម។ ដាក់ថាសនៅពេលភ្លើងម៉ាស៊ីនបោះពុម្ពភ្លឺ។");
            A("Red line = card edge, each black line = 1 mm.", "បន្ទាត់ក្រហម = គែមកាត បន្ទាត់ខ្មៅនីមួយៗ = 1 mm។");
            A("Lines cut off on the RIGHT → decrease X.   On the LEFT → increase X.",
                "បន្ទាត់ដាច់នៅខាងស្ដាំ → បន្ថយ X។   នៅខាងឆ្វេង → បង្កើន X។");
            A("Lines cut off at the BOTTOM → decrease Y.   At the TOP → increase Y.",
                "បន្ទាត់ដាច់នៅខាងក្រោម → បន្ថយ Y។   នៅខាងលើ → បង្កើន Y។");
            A("Search for a student first, or click View List to choose several students in the Gallery.",
                "សូមស្វែងរកនិស្សិតជាមុនសិន ឬចុច មើលបញ្ជី ដើម្បីជ្រើសនិស្សិតច្រើននាក់ក្នុងវិចិត្រសាល។");
            A("Wait until the previous card is finished and the tray is ejected.",
                "រង់ចាំរហូតដល់កាតមុនបោះពុម្ពរួច ហើយថាសត្រូវបានបញ្ចេញ។");
            A("Auto slots: printing 1 card per tray load.", "រន្ធស្វ័យប្រវត្តិ៖ បោះពុម្ពកាត 1 ក្នុងមួយថាស។");
            A("Side: {0}", "ផ្នែក៖ {0}");
            A("Slot 1: {0}", "រន្ធ 1៖ {0}");
            A("Slot 2: {0}", "រន្ធ 2៖ {0}");
            A("Slot 3: {0}", "រន្ធ 3៖ {0}");
            A("Slot 4: {0}", "រន្ធ 4៖ {0}");
            A("Click OK to send the job, then insert the tray when the printer light turns on.",
                "ចុច យល់ព្រម ដើម្បីផ្ញើការងារ រួចដាក់ថាសនៅពេលភ្លើងម៉ាស៊ីនបោះពុម្ពភ្លឺ។");
            A("Tray load {0} of {1}", "ថាសទី {0} ក្នុងចំណោម {1}");
            A("Printing cancelled.", "បានបោះបង់ការបោះពុម្ព។");
            A("Sent tray load {0} of {1} ({2}).", "បានផ្ញើថាសទី {0} ក្នុងចំណោម {1} ({2})។");
            A("Missing history: {0} card(s) printed, but the print history could not be saved ({1}).",
                "ខ្វះប្រវត្តិ៖ បានបោះពុម្ពកាត {0} ប៉ុន្តែមិនអាចរក្សាទុកប្រវត្តិបោះពុម្ពបានទេ ({1})។");
            A("Done: {0} card(s), {1} side. Tap each card on the RFID reader to save its number.",
                "រួចរាល់៖ កាត {0} ផ្នែក{1}។ ប៉ះកាតនីមួយៗលើឧបករណ៍អាន RFID ដើម្បីរក្សាទុកលេខរបស់វា។");

            // ---- Appearance, title, license, updates ----
            A("Switch to dark mode?", "ប្ដូរទៅរបៀបងងឹត?");
            A("Switch to light mode?", "ប្ដូរទៅរបៀបភ្លឺ?");
            A("  —  Update {0} available (Ctrl+U)", "  —  មានកំណែថ្មី {0} (Ctrl+U)");
            A("  —  License expires {0}", "  —  អាជ្ញាប័ណ្ណផុតកំណត់ {0}");
            A("License expires {0} ({1}): ask your administrator for a new serial, then enter it in Settings & Help → License….",
                "អាជ្ញាប័ណ្ណផុតកំណត់ {0} ({1})៖ សូមស្នើលេខសៀរៀលថ្មីពីអ្នកគ្រប់គ្រង រួចបញ្ចូលវានៅ ការកំណត់ និងជំនួយ → អាជ្ញាប័ណ្ណ…។");
            A("License: {0}.", "អាជ្ញាប័ណ្ណ៖ {0}។");
            A("Update available: Card Studio {0} — press Ctrl+U to install it.", "មានកំណែថ្មី៖ Card Studio {0} — ចុច Ctrl+U ដើម្បីដំឡើង។");

            // ---- RFID ----
            A("RFID CSV file", "ឯកសារ RFID CSV");
            A("Using the existing RFID file with {0} card(s):", "ប្រើឯកសារ RFID ដែលមានស្រាប់ ដែលមានកាត {0}៖");
            A("The {0} saved card(s) were copied to the new RFID file:", "កាត {0} ដែលបានរក្សាទុក ត្រូវបានចម្លងទៅឯកសារ RFID ថ្មី៖");
            A("The old file is kept:", "ឯកសារចាស់នៅតែរក្សាទុក៖");
            A("New RFID cards will be saved to:", "កាត RFID ថ្មីនឹងត្រូវរក្សាទុកទៅ៖");
            A("The file is created with the first card.", "ឯកសារនឹងត្រូវបង្កើតនៅពេលមានកាតដំបូង។");
            A("RFID file: {0}", "ឯកសារ RFID៖ {0}");
            A("Select the student whose card you printed, then tap the card again.",
                "ជ្រើសនិស្សិតដែលអ្នកបានបោះពុម្ពកាត រួចប៉ះកាតម្ដងទៀត។");
            A("Tap the card on the reader again, or type its number (letters A–F / digits, at least 4 characters).",
                "ប៉ះកាតលើឧបករណ៍អានម្ដងទៀត ឬវាយលេខរបស់វា (អក្សរ A–F / លេខ យ៉ាងហោចណាស់ 4 តួ)។");
            A("{0} has no printed card in the print history.", "{0} មិនមានកាតដែលបានបោះពុម្ពក្នុងប្រវត្តិបោះពុម្ពទេ។");
            A("Save RFID card {0} for this student anyway?", "នៅតែរក្សាទុកកាត RFID {0} សម្រាប់និស្សិតនេះឬ?");
            A("{0} already has RFID card {1}.", "{0} មានកាត RFID {1} រួចហើយ។");
            A("Replace it with {0}? (e.g. the card was reprinted)", "ជំនួសវាដោយ {0}? (ឧ. កាតត្រូវបានបោះពុម្ពឡើងវិញ)");
            A("Error: RFID card {0} is already saved for student {1}.", "កំហុស៖ កាត RFID {0} បានរក្សាទុករួចសម្រាប់និស្សិត {1}។");
            A("RFID card {0} is already saved for student {1}.", "កាត RFID {0} បានរក្សាទុករួចសម្រាប់និស្សិត {1}។");
            A("Nothing was changed. Check you tapped the right card for {0}.",
                "គ្មានអ្វីត្រូវបានផ្លាស់ប្ដូរទេ។ សូមពិនិត្យថាអ្នកបានប៉ះកាតត្រឹមត្រូវសម្រាប់ {0}។");
            A("RFID card {0} saved for {1}.", "បានរក្សាទុកកាត RFID {0} សម្រាប់ {1}។");
        }

        /// <summary>Settings &amp; Help page.</summary>
        private static void Hub()
        {
            A("Settings & Help", "ការកំណត់ និងជំនួយ");
            // ---- Settings view (SettingsView.cs, MainForm.Settings.cs) ----
            A("Preferences", "ចំណូលចិត្ត");
            A("General", "ទូទៅ");
            A("Files", "ឯកសារ");
            A("Connections", "ការភ្ជាប់");
            A("Help & system", "ជំនួយ និងប្រព័ន្ធ");
            A("Backup & Restore", "បម្រុងទុក និងស្ដារឡើងវិញ");
            A("Edit Details", "កែព័ត៌មានលម្អិត");
            A("Edit details", "កែព័ត៌មានលម្អិត");
            A("More", "ច្រើនទៀត");
            A("Settings last saved {0}", "ការកំណត់រក្សាទុកចុងក្រោយ {0}");
            A("Switches and check boxes are saved at once. To search every setting of the app and this PC, open",
                "ប៊ូតុងបិទបើក និងប្រអប់ធីកត្រូវបានរក្សាទុកភ្លាមៗ។ ដើម្បីស្វែងរកការកំណត់ទាំងអស់របស់កម្មវិធី និងកុំព្យូទ័រនេះ សូមបើក");
            A("WHEN CARD STUDIO STARTS", "ពេលបើក CARD STUDIO");
            A("Daily Backup", "បម្រុងទុកប្រចាំថ្ងៃ");
            A("Save the settings, history and card files to a backup once a day. Photos are not included.",
                "បម្រុងទុកការកំណត់ ប្រវត្តិ និងឯកសារកាតម្ដងក្នុងមួយថ្ងៃ។ មិនរួមបញ្ចូលរូបថតទេ។");
            A("Check for Updates on Start", "ពិនិត្យរកកំណែថ្មីពេលបើក");
            A("Look for a newer version of Card Studio at most once a day.",
                "ស្វែងរកកំណែថ្មីរបស់ Card Studio យ៉ាងច្រើនម្ដងក្នុងមួយថ្ងៃ។");
            A("WHILE YOU WORK", "ពេលកំពុងធ្វើការ");
            A("INCLUDE IN A BACKUP", "រួមបញ្ចូលក្នុងការបម្រុងទុក");
            A("Student photos", "រូបថតនិស្សិត");
            A("Student CSV and Excel files", "ឯកសារ CSV និង Excel របស់និស្សិត");
            A("PRINTING", "ការបោះពុម្ព");
            A("List every installed printer", "បង្ហាញម៉ាស៊ីនបោះពុម្ពទាំងអស់");
            A("Print backs without messages", "បោះពុម្ពខាងក្រោយដោយមិនបង្ហាញសារ");
            A("How Card Studio looks, and where it finds the student photos. Nothing changes until you click Save Changes.",
                "រូបរាងរបស់ Card Studio និងកន្លែងរករូបថតនិស្សិត។ គ្មានអ្វីផ្លាស់ប្ដូរទេ រហូតដល់អ្នកចុច រក្សាទុកការកែ។");
            A("Chosen on the Cards page: Print setup → Printer.", "ជ្រើសនៅទំព័រកាត៖ ការកំណត់បោះពុម្ព → ម៉ាស៊ីនបោះពុម្ព។");
            A("No photo folder is set yet.", "មិនទាន់កំណត់ថតរូបថតទេ។");
            A("Choose Folder", "ជ្រើសថត");
            A("No folder chosen", "មិនទាន់ជ្រើសថត");
            A("Card Studio restarts to apply a new theme, colour or language. Printed cards are not affected.",
                "Card Studio នឹងបើកឡើងវិញ ដើម្បីអនុវត្តស្បែក ពណ៌ ឬភាសាថ្មី។ កាតដែលបោះពុម្ពមិនប៉ះពាល់ទេ។");
            A("Save and restart Card Studio?", "រក្សាទុក ហើយបើក Card Studio ឡើងវិញ?");
            A("Light Mode", "របៀបភ្លឺ");
            A("Dark Mode", "របៀបងងឹត");
            A("Dim Behind Popups", "ធ្វើឲ្យស្រអាប់ពីក្រោយផ្ទាំង");
            A("Darken the screen behind a popup window while it is open. Turn it off to keep the windows behind fully " +
              "visible. Applies right away.",
                "ធ្វើឲ្យអេក្រង់ពីក្រោយផ្ទាំងលេចឡើងស្រអាប់ ពេលផ្ទាំងនោះបើក។ បិទវា ដើម្បីឲ្យបង្អួចខាងក្រោយមើលឃើញច្បាស់។ " +
                "មានប្រសិទ្ធភាពភ្លាមៗ។");
            A("Auto Load Data on Start", "ផ្ទុកទិន្នន័យដោយស្វ័យប្រវត្តិពេលបើក");
            A("Load the student list used last again when Card Studio opens: the same CSV or Excel file(s), web API, " +
              "SQL Server or Google Sheet. Turn it off to start with an empty list.",
                "ផ្ទុកបញ្ជីនិស្សិតដែលបានប្រើចុងក្រោយម្ដងទៀត ពេលបើក Card Studio៖ ឯកសារ CSV ឬ Excel ដដែល, web API, " +
                "SQL Server ឬ Google Sheet។ បិទវា ដើម្បីចាប់ផ្ដើមដោយបញ្ជីទទេ។");
            A("Global Search by Phone Scan", "ស្វែងរកទូទាំងកម្មវិធីដោយស្កេនទូរស័ព្ទ");
            A("Scan a card in the phone app (Check card or Find on PC) and Find Student opens here with that student. " +
              "Turning it on turns off “Filter by phone scan”. Applies right away.",
                "ស្កេនកាតក្នុងកម្មវិធីទូរស័ព្ទ (ពិនិត្យកាត ឬស្វែងរកលើកុំព្យូទ័រ) នោះផ្ទាំងស្វែងរកនិស្សិតនឹងបើកនៅទីនេះ ដោយបង្ហាញនិស្សិតនោះ។ " +
                "ពេលបើកវា “ត្រងដោយស្កេនទូរស័ព្ទ” នឹងត្រូវបិទ។ មានប្រសិទ្ធភាពភ្លាមៗ។");
            A("Global search by phone scan is on: scanned cards open Find Student.",
                "ការស្វែងរកដោយស្កេនទូរស័ព្ទបានបើក៖ កាតដែលស្កេនបើកផ្ទាំងស្វែងរកនិស្សិត។");
            A("Global search by phone scan is off: scanned cards open the Student Dashboard.",
                "ការស្វែងរកដោយស្កេនទូរស័ព្ទបានបិទ៖ កាតដែលស្កេនបើកផ្ទាំងគ្រប់គ្រងនិស្សិត។");
            A("Missing student file: {0} was not found, so no students were loaded",
                "បាត់ឯកសារនិស្សិត៖ រកមិនឃើញ {0} ដូច្នេះមិនបានផ្ទុកនិស្សិតទេ");
            A("Missing student files: none of the files loaded last were found",
                "បាត់ឯកសារនិស្សិត៖ រកមិនឃើញឯកសារណាមួយដែលបានផ្ទុកចុងក្រោយទេ");
            A("Missing student files: loaded {0} of the {1} files loaded last ({2} not found)",
                "បាត់ឯកសារនិស្សិត៖ បានផ្ទុក {0} ក្នុងចំណោម {1} ឯកសារដែលបានផ្ទុកចុងក្រោយ (រកមិនឃើញ {2})");
            A("Missing SQL password: the students of {0} were not loaded. Connect SQL Server… to load them, " +
              "or tick Remember password there to load them at every start",
                "បាត់ពាក្យសម្ងាត់ SQL៖ មិនបានផ្ទុកនិស្សិតពី {0} ទេ។ ចុច Connect SQL Server… ដើម្បីផ្ទុក " +
                "ឬធីក Remember password នៅទីនោះ ដើម្បីផ្ទុករាល់ពេលបើក");
            A("Could not load the students from SQL Server {0}: {1}", "មិនអាចផ្ទុកនិស្សិតពី SQL Server {0}៖ {1}");
            A("Loading the students from {0}…", "កំពុងផ្ទុកនិស្សិតពី {0}…");
            A("Could not load the students from {0}: {1}", "មិនអាចផ្ទុកនិស្សិតពី {0}៖ {1}");

            // ---- Refresh All Data (top bar button, Data menu, F5: MainForm.RefreshData.cs) ----
            A("Refresh All Data", "ផ្ទុកទិន្នន័យទាំងអស់ឡើងវិញ");
            A("Refresh All Data (F5): load the student list again from where it was loaded last (file, web API, Google Sheets " +
              "or SQL Server), and read the photos, print history and student tags again. The selected students stay selected",
                "ផ្ទុកទិន្នន័យទាំងអស់ឡើងវិញ (F5)៖ ផ្ទុកបញ្ជីនិស្សិតម្ដងទៀតពីកន្លែងដែលបានផ្ទុកចុងក្រោយ (ឯកសារ, web API, Google Sheets " +
                "ឬ SQL Server) ហើយអានរូបថត ប្រវត្តិបោះពុម្ព និងស្លាកនិស្សិតម្ដងទៀត។ និស្សិតដែលបានជ្រើសនៅតែត្រូវបានជ្រើស");
            A("Load the student list again from where it was loaded last, and read the photos, print history and student tags again (F5)",
                "ផ្ទុកបញ្ជីនិស្សិតម្ដងទៀតពីកន្លែងដែលបានផ្ទុកចុងក្រោយ ហើយអានរូបថត ប្រវត្តិបោះពុម្ព និងស្លាកនិស្សិតម្ដងទៀត (F5)");
            A("The students are still loading. Refresh All Data again when they are loaded",
                "និស្សិតកំពុងផ្ទុកនៅឡើយ។ សូមចុច ផ្ទុកទិន្នន័យទាំងអស់ឡើងវិញ ម្ដងទៀត ពេលផ្ទុករួច");
            A("Refreshed {0} student(s) from {1}, with their photos, print history and tags",
                "បានផ្ទុកនិស្សិត {0} នាក់ពី {1} ឡើងវិញ រួមទាំងរូបថត ប្រវត្តិបោះពុម្ព និងស្លាក");
            A("Refreshed the photos, print history and tags", "បានផ្ទុករូបថត ប្រវត្តិបោះពុម្ព និងស្លាកឡើងវិញ");
            A("Refreshed the photos, print history and tags. There is no student list to load again: use Import Students… (Ctrl+L)",
                "បានផ្ទុករូបថត ប្រវត្តិបោះពុម្ព និងស្លាកឡើងវិញ។ គ្មានបញ្ជីនិស្សិតដើម្បីផ្ទុកម្ដងទៀតទេ៖ សូមប្រើ នាំចូលនិស្សិត… (Ctrl+L)");
            A("System Info", "ព័ត៌មានប្រព័ន្ធ");
            A("Help & About", "ជំនួយ និងអំពី");
            A("Check for Updates", "ពិនិត្យរកកំណែថ្មី");
        }
    }
}
