namespace NPIC_CARD_APP
{
    // Import Students, Google Sheets, SQL Server and CSV Files pages.
    internal static partial class KhmerStrings
    {
        private static void Import()
        {
            // ---- Import Students ----
            A("Import Students", "នាំចូលនិស្សិត");
            A("Choose where the student list comes from", "ជ្រើសប្រភពនៃបញ្ជីនិស្សិត");
            A("No students loaded yet. Pick a source below to begin.", "មិនទាន់មាននិស្សិតទេ។ ជ្រើសប្រភពខាងក្រោមដើម្បីចាប់ផ្ដើម។");
            A("Current list: {0} student(s). Importing replaces it.", "បញ្ជីបច្ចុប្បន្ន៖ និស្សិត {0} នាក់។ ការនាំចូលនឹងជំនួសវា។");
            A("Current list: {0} student(s) from {1}. Importing replaces it.",
                "បញ្ជីបច្ចុប្បន្ន៖ និស្សិត {0} នាក់ពី {1}។ ការនាំចូលនឹងជំនួសវា។");
            A("From Excel…", "ពី Excel…");
            A("Pick a workbook (.xlsx, .xlsm) on the Excel Files page: each one is checked and previewed before it is loaded.",
                "ជ្រើសឯកសារ Excel (.xlsx, .xlsm) នៅទំព័រ ឯកសារ Excel៖ ឯកសារនីមួយៗត្រូវបានពិនិត្យ និងមើលជាមុន មុនពេលផ្ទុក។");
            A("From CSV…", "ពី CSV…");
            A("Load students from a UTF-8 CSV file with the columns NPIC-ID, name_kh, name_en, gender, dob…",
                "ផ្ទុកនិស្សិតពីឯកសារ CSV UTF-8 ដែលមានជួរឈរ NPIC-ID, name_kh, name_en, gender, dob…");
            A("From API…", "ពី API…");
            A("Download the students from the school's web API (JSON or CSV), with an optional access token.",
                "ទាញយកនិស្សិតពី web API របស់សាលា (JSON ឬ CSV) ជាមួយ token ចូលប្រើ (ស្រេចចិត្ត)។");
            A("SQL Server…", "SQL Server…");
            A("Read the students straight from a SQL Server table or query. The app only reads the database.",
                "អាននិស្សិតដោយផ្ទាល់ពីតារាង ឬសំណួរ SQL Server។ កម្មវិធីគ្រាន់តែអានមូលដ្ឋានទិន្នន័យប៉ុណ្ណោះ។");
            A("From Google Sheets…", "ពី Google Sheets…");
            A("Paste the link of a Google Sheet shared as “Anyone with the link”. Row 1 holds the same columns as the Excel template.",
                "បិទភ្ជាប់តំណ Google Sheet ដែលចែករំលែកជា “Anyone with the link”។ ជួរទី 1 មានជួរឈរដូចគំរូ Excel។");
            A("Save Excel Template…", "រក្សាទុកគំរូ Excel…");
            A("No list yet? Save an empty Excel file with the right columns, fill it in, then use From Excel…",
                "មិនទាន់មានបញ្ជី? រក្សាទុកឯកសារ Excel ទទេដែលមានជួរឈរត្រឹមត្រូវ បំពេញវា រួចប្រើ ពី Excel…");

            // ---- Google Sheets ----
            A("Google Sheets", "Google Sheets");
            A("Read the student list from a shared Google Sheet", "អានបញ្ជីនិស្សិតពី Google Sheet ដែលបានចែករំលែក");
            A("Connect a Google Sheet", "ភ្ជាប់ Google Sheet");
            A("1.  In Google Sheets click Share → General access → “Anyone with the link” (Viewer).",
                "1.  ក្នុង Google Sheets ចុច Share → General access → “Anyone with the link” (Viewer)។");
            A("2.  Open the tab with the students and copy the browser's address bar.",
                "2.  បើកផ្ទាំងដែលមាននិស្សិត ហើយចម្លងរបារអាសយដ្ឋានរបស់កម្មវិធីរុករក។");
            A("3.  Paste it above and click Connect.", "3.  បិទភ្ជាប់វានៅខាងលើ ហើយចុច ភ្ជាប់។");
            A("Row 1 holds the column names: NPIC-ID, name_kh, name_en, gender, dob, faculty,",
                "ជួរទី 1 មានឈ្មោះជួរឈរ៖ NPIC-ID, name_kh, name_en, gender, dob, faculty,");
            A("degree, gen_no, start_date, end_date — the same as the Excel template. The app only reads the sheet.",
                "degree, gen_no, start_date, end_date — ដូចគំរូ Excel។ កម្មវិធីគ្រាន់តែអានសន្លឹកប៉ុណ្ណោះ។");
            A("Paste the sheet link: https://docs.google.com/spreadsheets/d/…/edit#gid=0",
                "បិទភ្ជាប់តំណសន្លឹក៖ https://docs.google.com/spreadsheets/d/…/edit#gid=0");
            A("Connect (F5)", "ភ្ជាប់ (F5)");
            A("Open in Browser", "បើកក្នុងកម្មវិធីរុករក");
            A("Sheet link", "តំណសន្លឹក");
            A("Download the sheet and preview its students here. Nothing changes until you click Import.",
                "ទាញយកសន្លឹក ហើយមើលនិស្សិតរបស់វាជាមុននៅទីនេះ។ គ្មានអ្វីផ្លាស់ប្ដូររហូតដល់អ្នកចុច នាំចូល។");
            A("Open the sheet in the browser, e.g. to fix its sharing or edit the students",
                "បើកសន្លឹកក្នុងកម្មវិធីរុករក ឧ. ដើម្បីកែការចែករំលែក ឬកែនិស្សិត");
            A("Replace the student list of the main window with the students shown here",
                "ជំនួសបញ្ជីនិស្សិតនៃផ្ទាំងមេ ដោយនិស្សិតដែលបង្ហាញនៅទីនេះ");
            A("Not connected.", "មិនទាន់ភ្ជាប់។");
            A("Cancelled.", "បានបោះបង់។");
            A("The sheet has an NPIC-ID column but no students yet.", "សន្លឹកមានជួរឈរ NPIC-ID ប៉ុន្តែមិនទាន់មាននិស្សិតទេ។");
            A("Add them in Google Sheets, then click Connect again.", "បន្ថែមពួកគេក្នុង Google Sheets រួចចុច ភ្ជាប់ ម្ដងទៀត។");
            A("{0} without StudentId (red)", "{0} គ្មាន StudentId (ក្រហម)");
            A("{0} duplicate StudentId", "{0} StudentId ស្ទួន");
            A("✔  Connected {0:HH:mm} — {1} student(s){2}", "✔  បានភ្ជាប់ {0:HH:mm} — និស្សិត {1} នាក់{2}");
            A("The link was changed after the preview was read.", "តំណត្រូវបានផ្លាស់ប្ដូរ បន្ទាប់ពីបានអានការមើលជាមុន។");
            A("Import the students shown (from the previous link)? Choose No, then Connect, to read the new link.",
                "នាំចូលនិស្សិតដែលបង្ហាញ (ពីតំណមុន)? ជ្រើស ទេ រួច ភ្ជាប់ ដើម្បីអានតំណថ្មី។");
            A("(missing)", "(ខ្វះ)");
            A("Could not open the browser: {0}", "មិនអាចបើកកម្មវិធីរុករកបានទេ៖ {0}");
            A("Stop", "បញ្ឈប់");
            A("Downloading the sheet…  (Stop cancels)", "កំពុងទាញយកសន្លឹក…  (បញ្ឈប់ ដើម្បីបោះបង់)");
            A("Import {0} Student(s)", "នាំចូលនិស្សិត {0} នាក់");

            // ---- SQL Server ----
            A("Connect SQL Server", "ភ្ជាប់ SQL Server");
            A("Load the student list straight from the school's SQL Server database",
                "ផ្ទុកបញ្ជីនិស្សិតដោយផ្ទាល់ពីមូលដ្ឋានទិន្នន័យ SQL Server របស់សាលា");
            A("localhost\\SQLEXPRESS  or  192.168.1.10,1433", "localhost\\SQLEXPRESS  ឬ  192.168.1.10,1433");
            A("Database name, e.g. NPIC", "ឈ្មោះមូលដ្ឋានទិន្នន័យ ឧ. NPIC");
            A("Windows Authentication", "Windows Authentication");
            A("SQL Server Authentication", "SQL Server Authentication");
            A("Login name, e.g. sa", "ឈ្មោះចូល ឧ. sa");
            A("Remember password (encrypted for this Windows user)", "ចងចាំពាក្យសម្ងាត់ (អ៊ិនគ្រីបសម្រាប់អ្នកប្រើ Windows នេះ)");
            A("Encrypt connection", "អ៊ិនគ្រីបការតភ្ជាប់");
            A("Trust server certificate", "ទុកចិត្តវិញ្ញាបនបត្រម៉ាស៊ីនមេ");
            A("Type a table name (dbo.Students) or one SELECT query. Columns use the CSV names: [NPIC-ID], name_kh, name_en, " +
              "gender, dob, faculty, degree, gen_no, start_date, end_date — rename others with AS. " +
              "The app only reads; it never changes the database.",
                "វាយឈ្មោះតារាង (dbo.Students) ឬសំណួរ SELECT មួយ។ ជួរឈរប្រើឈ្មោះ CSV៖ [NPIC-ID], name_kh, name_en, " +
                "gender, dob, faculty, degree, gen_no, start_date, end_date — ប្ដូរឈ្មោះផ្សេងទៀតដោយ AS។ " +
                "កម្មវិធីគ្រាន់តែអាន វាមិនដែលផ្លាស់ប្ដូរមូលដ្ឋានទិន្នន័យទេ។");
            A("Server", "ម៉ាស៊ីនមេ");
            A("Database", "មូលដ្ឋានទិន្នន័យ");
            A("Authentication", "ការផ្ទៀងផ្ទាត់");
            A("User name", "ឈ្មោះអ្នកប្រើ");
            A("Password", "ពាក្យសម្ងាត់");
            A("Security", "សុវត្ថិភាព");
            A("Table or query", "តារាង ឬសំណួរ");
            A("Test Connection", "សាកល្បងការតភ្ជាប់");
            A("Loading students…  (Close stops the query)", "កំពុងផ្ទុកនិស្សិត…  (បិទ ដើម្បីបញ្ឈប់សំណួរ)");
            A("Connecting…", "កំពុងតភ្ជាប់…");
            A("✔  {0} student(s) read.", "✔  បានអាននិស្សិត {0} នាក់។");
            A("✔  Connected — {0}", "✔  បានភ្ជាប់ — {0}");
            A("SQL Server {0}  ·  database {1}", "SQL Server {0}  ·  មូលដ្ឋានទិន្នន័យ {1}");

            // ---- CSV Files ----
            A("CSV Files", "ឯកសារ CSV");
            A("Student lists in one folder — check, preview, create, rename, delete or load them",
                "បញ្ជីនិស្សិតក្នុងថតតែមួយ — ពិនិត្យ មើលជាមុន បង្កើត ប្ដូរឈ្មោះ លុប ឬផ្ទុកវា");
            A("Show in Explorer", "បង្ហាញក្នុង Explorer");
            A("Change Folder…", "ប្ដូរថត…");
            A("Search files… (Ctrl+F)", "ស្វែងរកឯកសារ… (Ctrl+F)");
            A("New…", "ថ្មី…");
            A("Add Files…", "បន្ថែមឯកសារ…");
            A("Edit", "កែ");
            A("Duplicate", "ចម្លងមួយទៀត");
            A("Create an empty student CSV with the standard columns (Ctrl+N)", "បង្កើត CSV និស្សិតទទេ ដែលមានជួរឈរស្តង់ដារ (Ctrl+N)");
            A("Copy CSV files from elsewhere into this folder (you can also drop them on the list)",
                "ចម្លងឯកសារ CSV ពីកន្លែងផ្សេងចូលថតនេះ (អ្នកក៏អាចទម្លាក់វាលើបញ្ជីបានដែរ)");
            A("Open the file in Excel, or the program Windows uses for .csv, to edit it (Ctrl+E)",
                "បើកឯកសារក្នុង Excel ឬកម្មវិធីដែល Windows ប្រើសម្រាប់ .csv ដើម្បីកែវា (Ctrl+E)");
            A("Rename the selected file (F2)", "ប្ដូរឈ្មោះឯកសារដែលបានជ្រើស (F2)");
            A("Make a copy of the selected file in this folder", "ចម្លងឯកសារដែលបានជ្រើសមួយទៀតក្នុងថតនេះ");
            A("Move the selected file to the Recycle Bin (Del)", "ផ្លាស់ឯកសារដែលបានជ្រើសទៅធុងសំរាម (Del)");
            A("Choose the folder this page lists", "ជ្រើសថតដែលទំព័រនេះបង្ហាញ");
            A("Open the folder in Windows Explorer with the selected file highlighted",
                "បើកថតក្នុង Windows Explorer ដោយរំលេចឯកសារដែលបានជ្រើស");
            A("loaded", "បានផ្ទុក");
            A("The student list in the main window was loaded from this file.", "បញ្ជីនិស្សិតក្នុងផ្ទាំងមេ ត្រូវបានផ្ទុកពីឯកសារនេះ។");
            A("No CSV folder is chosen yet.", "មិនទាន់ជ្រើសថត CSV ទេ។");
            A("Click Change Folder… and pick the folder with your student CSV files.", "ចុច ប្ដូរថត… ហើយជ្រើសថតដែលមានឯកសារ CSV និស្សិតរបស់អ្នក។");
            A("This folder was not found:", "រកមិនឃើញថតនេះទេ៖");
            A("Click Change Folder… to pick it again.", "ចុច ប្ដូរថត… ដើម្បីជ្រើសវាម្ដងទៀត។");
            A("There are no CSV files in this folder yet.", "មិនទាន់មានឯកសារ CSV ក្នុងថតនេះទេ។");
            A("Click New… to create one, Add Files… to copy some in, or drop .csv files here.",
                "ចុច ថ្មី… ដើម្បីបង្កើតមួយ បន្ថែមឯកសារ… ដើម្បីចម្លងចូល ឬទម្លាក់ឯកសារ .csv នៅទីនេះ។");
            A("No file matches \"{0}\".", "គ្មានឯកសារត្រូវនឹង \"{0}\" ទេ។");
            A("Folder: not chosen", "ថត៖ មិនទាន់ជ្រើស");
            A("Folder: {0}", "ថត៖ {0}");
            A("{0} CSV file", "ឯកសារ CSV {0}");
            A("{0} CSV files", "ឯកសារ CSV {0}");
            A(", {0} ready to load", ", {0} រួចរាល់សម្រាប់ផ្ទុក");
            A("(not found)", "(រកមិនឃើញ)");
            A("folder of the last student file", "ថតនៃឯកសារនិស្សិតចុងក្រោយ");
            A("No folder", "គ្មានថត");
            A("  ·  {0} cannot be loaded (red)", "  ·  {0} មិនអាចផ្ទុកបាន (ក្រហម)");
            A("Select a file to preview it. Header row: {0}", "ជ្រើសឯកសារដើម្បីមើលវាជាមុន។ ជួរក្បាល៖ {0}");
            A("  ·  modified {0}", "  ·  កែប្រែ {0}");
            A("{0} column", "ជួរឈរ {0}");
            A("{0} columns", "ជួរឈរ {0}");
            A("{0} student", "និស្សិត {0} នាក់");
            A("{0} row", "{0} ជួរ");
            A("{0} rows", "{0} ជួរ");
            A("{0} StudentId", "StudentId {0}");
            A("{0} StudentIds", "StudentId {0}");
            A("Preview", "មើលជាមុន");
            A("Preview — cannot read {0}: {1}", "មើលជាមុន — មិនអាចអាន {0}៖ {1}");
            A("Preview — {0} is empty", "មើលជាមុន — {0} ទទេ");
            A("Preview — {0}", "មើលជាមុន — {0}");
            A("first {0} of {1} rows", "{0} ជួរដំបូង ក្នុងចំណោម {1}");
            A("all {0} rows", "ទាំងអស់ {0} ជួរ");
            A("Show All Students", "បង្ហាញនិស្សិតទាំងអស់");
            A("All Files", "ឯកសារទាំងអស់");
            A("All Files ✓", "ឯកសារទាំងអស់ ✓");
            A("Show the students of every file in the list together, with the file each one is in (files that cannot be loaded are left out)",
                "បង្ហាញនិស្សិតនៃឯកសារទាំងអស់ក្នុងបញ្ជីរួមគ្នា ជាមួយឯកសារដែលនិស្សិតម្នាក់ៗស្ថិតនៅ (ឯកសារដែលមិនអាចផ្ទុកបានត្រូវបានរំលង)");
            A("Preview — all {0}", "មើលជាមុន — ទាំងអស់ {0}");
            A("Preview — no file in the list has students to show", "មើលជាមុន — គ្មានឯកសារណាក្នុងបញ្ជីមាននិស្សិតសម្រាប់បង្ហាញទេ");
            A("  ·  {0} left out (cannot be loaded)", "  ·  រំលង {0} (មិនអាចផ្ទុកបាន)");
            A("{0}, row {1}", "{0}, ជួរ {1}");
            A("Load All Students", "ផ្ទុកនិស្សិតទាំងអស់");
            A("Load the students of every file in the list into the main window as one list (files that cannot be loaded are left out)",
                "ផ្ទុកនិស្សិតនៃឯកសារទាំងអស់ក្នុងបញ្ជីចូលបង្អួចមេជាបញ្ជីតែមួយ (ឯកសារដែលមិនអាចផ្ទុកបានត្រូវបានរំលង)");
            A("No file in the list can be loaded.", "គ្មានឯកសារណាក្នុងបញ្ជីអាចផ្ទុកបានទេ។");
            A("Load {0} from {1} into the main window as one list?", "ផ្ទុក{0} ពី{1} ចូលបង្អួចមេជាបញ្ជីតែមួយ?");
            A("Left out (cannot be loaded): {0}", "រំលង (មិនអាចផ្ទុកបាន)៖ {0}");
            A("A student whose NPIC-ID is already in an earlier file of the list is loaded once.",
                "និស្សិតដែលមាន NPIC-ID នៅក្នុងឯកសារមុនរួចហើយ ត្រូវបានផ្ទុកតែម្ដងប៉ុណ្ណោះ។");
            A("Show First {0}", "បង្ហាញ {0} ដំបូង");
            A("Show every student of the selected file in the preview, not only the first 200",
                "បង្ហាញនិស្សិតទាំងអស់នៃឯកសារដែលបានជ្រើសក្នុងការមើលជាមុន មិនត្រឹមតែ 200 ដំបូងទេ");
            A("  ·  no NPIC-ID column", "  ·  គ្មានជួរឈរ NPIC-ID");
            A("(no name)", "(គ្មានឈ្មោះ)");
            A("No StudentId: this card has no photo or ID", "គ្មាន StudentId៖ កាតនេះគ្មានរូបថត ឬអត្តលេខទេ");
            A("This StudentId appears more than once", "StudentId នេះលេចឡើងច្រើនជាងម្ដង");
            A("{0} cannot be loaded.", "{0} មិនអាចផ្ទុកបានទេ។");
            A("New CSV File", "ឯកសារ CSV ថ្មី");
            A("An empty student list with the standard columns", "បញ្ជីនិស្សិតទទេ ដែលមានជួរឈរស្តង់ដារ");
            A("Could not create the file:", "មិនអាចបង្កើតឯកសារបានទេ៖");
            A("{0} was created.", "{0} ត្រូវបានបង្កើត។");
            A("Open it now to fill in the students (one per row), then save it as CSV UTF-8?",
                "បើកវាឥឡូវនេះដើម្បីបំពេញនិស្សិត (ម្នាក់ក្នុងមួយជួរ) រួចរក្សាទុកជា CSV UTF-8?");
            A("Add CSV files to {0}", "បន្ថែមឯកសារ CSV ទៅ {0}");
            A("{0} already exists in this folder.", "{0} មានរួចហើយក្នុងថតនេះ។");
            A("Yes = replace it     No = keep both (the new one gets another name)     Cancel = skip it",
                "បាទ/ចាស = ជំនួសវា     ទេ = រក្សាទុកទាំងពីរ (ឯកសារថ្មីទទួលឈ្មោះផ្សេង)     បោះបង់ = រំលងវា");
            A("Add Files", "បន្ថែមឯកសារ");
            A("Could not copy {0}.", "មិនអាចចម្លង {0} បានទេ។");
            A("Rename", "ប្ដូរឈ្មោះ");
            A("Could not rename {0}.", "មិនអាចប្ដូរឈ្មោះ {0} បានទេ។");
            A("Is it open in Excel? Close it there and try again.", "តើវាកំពុងបើកក្នុង Excel ឬ? សូមបិទវានៅទីនោះ រួចព្យាយាមម្ដងទៀត។");
            A("Move {0} to the Recycle Bin?", "ផ្លាស់ {0} ទៅធុងសំរាម?");
            A("It holds {0}.", "វាមាន {0}។");
            A("The student list in the main window was loaded from this file. It stays loaded until you import another list.",
                "បញ្ជីនិស្សិតក្នុងផ្ទាំងមេ ត្រូវបានផ្ទុកពីឯកសារនេះ។ វានៅតែផ្ទុក រហូតដល់អ្នកនាំចូលបញ្ជីផ្សេង។");
            A("Could not delete {0}.", "មិនអាចលុប {0} បានទេ។");
            A("Folder with the student CSV files", "ថតដែលមានឯកសារ CSV និស្សិត");
            A("Could not open the folder.", "មិនអាចបើកថតបានទេ។");
            A("Copied to the clipboard:", "បានចម្លងទៅក្ដារតម្បៀតខ្ទាស់៖");
            A("Could not copy to the clipboard.", "មិនអាចចម្លងទៅក្ដារតម្បៀតខ្ទាស់បានទេ។");
            A("Choose the CSV folder first (Change Folder…).", "សូមជ្រើសថត CSV ជាមុនសិន (ប្ដូរថត…)។");
            A("Choose it again with Change Folder….", "ជ្រើសវាម្ដងទៀតដោយ ប្ដូរថត…។");
            A("Could not open {0}.", "មិនអាចបើក {0} បានទេ។");
            A("Is a program such as Excel installed for .csv files?", "តើមានកម្មវិធីដូចជា Excel ដំឡើងសម្រាប់ឯកសារ .csv ទេ?");
            A("A file named {0} already exists in this folder. Choose another name.",
                "ឯកសារឈ្មោះ {0} មានរួចហើយក្នុងថតនេះ។ សូមជ្រើសឈ្មោះផ្សេង។");
            A("In use by another program, or unreadable ({0})", "កំពុងប្រើដោយកម្មវិធីផ្សេង ឬមិនអាចអានបាន ({0})");
            A("✖ Cannot read", "✖ មិនអាចអាន");
            A("Empty file", "ឯកសារទទេ");
            A("✖ No NPIC-ID column", "✖ គ្មានជួរឈរ NPIC-ID");
            A("No students yet", "មិនទាន់មាននិស្សិត");
            A("{0} without ID", "{0} គ្មានអត្តលេខ");
            A("{0} duplicate ID", "{0} អត្តលេខស្ទួន");
            A("{0} duplicate IDs", "{0} អត្តលេខស្ទួន");
            A("✔ Ready", "✔ រួចរាល់");
            A("Cannot read the file: {0}", "មិនអាចអានឯកសារបានទេ៖ {0}");
            A("The file is empty. Click Edit to add the header row: {0}", "ឯកសារទទេ។ ចុច កែ ដើម្បីបន្ថែមជួរក្បាល៖ {0}");
            A("The first row has no 'NPIC-ID' column, so the students cannot be loaded. Click Edit to fix the header.",
                "ជួរទីមួយគ្មានជួរឈរ 'NPIC-ID' ដូច្នេះមិនអាចផ្ទុកនិស្សិតបានទេ។ ចុច កែ ដើម្បីកែជួរក្បាល។");
            A("Only the header row is there. Click Edit to add students (one per row).",
                "មានតែជួរក្បាលប៉ុណ្ណោះ។ ចុច កែ ដើម្បីបន្ថែមនិស្សិត (ម្នាក់ក្នុងមួយជួរ)។");
            A("{0} without a StudentId (highlighted in the preview)", "{0} គ្មាន StudentId (បានរំលេចក្នុងការមើលជាមុន)");
            A("{0} used more than once", "{0} ត្រូវបានប្រើច្រើនជាងម្ដង");
            A("missing columns: {0}", "ខ្វះជួរឈរ៖ {0}");
            A(" and {0} more", " និង {0} ទៀត");
            A("Ready to load — press Enter or double-click.", "រួចរាល់សម្រាប់ផ្ទុក — ចុច Enter ឬចុចពីរដង។");
            A("Can be loaded, but: {0}.", "អាចផ្ទុកបាន ប៉ុន្តែ៖ {0}។");
            A("Type a name for the file.", "សូមវាយឈ្មោះសម្រាប់ឯកសារ។");
            A("A file name cannot contain any of these characters:  \\ / : * ? \" < > |",
                "ឈ្មោះឯកសារមិនអាចមានតួអក្សរទាំងនេះទេ៖  \\ / : * ? \" < > |");
            A("File name  ({0} is added)", "ឈ្មោះឯកសារ  ({0} នឹងត្រូវបន្ថែម)");
            A("Use Default", "ប្រើលំនាំដើម");
            A("default folder", "ថតលំនាំដើម");
            A("List the default CSV folder in the app data folder:", "បង្ហាញថត CSV លំនាំដើម ក្នុងថតទិន្នន័យកម្មវិធី៖");

            // ---- Excel Files (same page as CSV Files, for workbooks) ----
            A("Excel Files", "ឯកសារ Excel");
            A("Sheet", "សន្លឹក");
            A("{0} Excel file", "ឯកសារ Excel {0}");
            A("{0} Excel files", "ឯកសារ Excel {0}");
            A("Create a student workbook from the Excel template, with the standard columns (Ctrl+N)",
                "បង្កើតឯកសារ Excel និស្សិតពីគំរូ Excel ដែលមានជួរឈរស្តង់ដារ (Ctrl+N)");
            A("Copy Excel workbooks from elsewhere into this folder (you can also drop them on the list)",
                "ចម្លងឯកសារ Excel ពីកន្លែងផ្សេងចូលថតនេះ (អ្នកក៏អាចទម្លាក់វាលើបញ្ជីបានដែរ)");
            A("Open the workbook in Excel to edit it (Ctrl+E)", "បើកឯកសារក្នុង Excel ដើម្បីកែវា (Ctrl+E)");
            A("List the default Excel folder in the app data folder:", "បង្ហាញថត Excel លំនាំដើម ក្នុងថតទិន្នន័យកម្មវិធី៖");
            A("No Excel folder is chosen yet.", "មិនទាន់ជ្រើសថត Excel ទេ។");
            A("Click Change Folder… and pick the folder with your student Excel files.",
                "ចុច ប្ដូរថត… ហើយជ្រើសថតដែលមានឯកសារ Excel និស្សិតរបស់អ្នក។");
            A("There are no Excel files in this folder yet.", "មិនទាន់មានឯកសារ Excel ក្នុងថតនេះទេ។");
            A("Click New… to create one from the template, Add Files… to copy some in, or drop .xlsx files here.",
                "ចុច ថ្មី… ដើម្បីបង្កើតមួយពីគំរូ បន្ថែមឯកសារ… ដើម្បីចម្លងចូល ឬទម្លាក់ឯកសារ .xlsx នៅទីនេះ។");
            A("Folder with the student Excel files", "ថតដែលមានឯកសារ Excel និស្សិត");
            A("Choose the Excel folder first (Change Folder…).", "សូមជ្រើសថត Excel ជាមុនសិន (ប្ដូរថត…)។");
            A("New Excel File", "ឯកសារ Excel ថ្មី");
            A("A workbook made from the Excel template: Students and Instructions sheets",
                "ឯកសារដែលបង្កើតពីគំរូ Excel៖ សន្លឹក Students និង Instructions");
            A("Open it now in Excel to fill in the Students sheet (one student per row)?",
                "បើកវាក្នុង Excel ឥឡូវនេះ ដើម្បីបំពេញសន្លឹក Students (និស្សិតម្នាក់ក្នុងមួយជួរ)?");
            A("Add Excel files to {0}", "បន្ថែមឯកសារ Excel ទៅ {0}");

            // ---- Open Other File… (CSV Files and Excel Files pages) ----
            A("Open Other File…", "បើកឯកសារផ្សេង…");
            A("Load students from a CSV file in another folder", "ផ្ទុកនិស្សិតពីឯកសារ CSV ក្នុងថតផ្សេង");
            A("Load students from an Excel file in another folder", "ផ្ទុកនិស្សិតពីឯកសារ Excel ក្នុងថតផ្សេង");
            A("Load a CSV file from another folder (a USB drive, Downloads…) without copying it here (Ctrl+O)",
                "ផ្ទុកឯកសារ CSV ពីថតផ្សេង (USB, Downloads…) ដោយមិនចម្លងវាមកទីនេះ (Ctrl+O)");
            A("Load an Excel file from another folder (a USB drive, Downloads…) without copying it here (Ctrl+O)",
                "ផ្ទុកឯកសារ Excel ពីថតផ្សេង (USB, Downloads…) ដោយមិនចម្លងវាមកទីនេះ (Ctrl+O)");
            A("Only {0} files can be loaded here.", "នៅទីនេះ អាចផ្ទុកបានតែឯកសារ {0} ប៉ុណ្ណោះ។");
            // A file picked with Open Other File… that cannot be loaded: the reason without "Click Edit…", then an offer to open it.
            A("The file is empty.", "ឯកសារទទេ។");
            A("Only the header row is there.", "មានតែជួរក្បាលប៉ុណ្ណោះ។");
            A("The first row has no 'NPIC-ID' column, so the students cannot be loaded.",
                "ជួរទីមួយគ្មានជួរឈរ 'NPIC-ID' ដូច្នេះមិនអាចផ្ទុកនិស្សិតបានទេ។");
            A("No sheet has an 'NPIC-ID' column in its first row, so the students cannot be loaded.",
                "គ្មានសន្លឹកណាមានជួរឈរ 'NPIC-ID' នៅជួរទីមួយទេ ដូច្នេះមិនអាចផ្ទុកនិស្សិតបានទេ។");
            A("Open it now to fix it?", "បើកវាឥឡូវនេះ ដើម្បីកែវា?");
            A("Is Excel, or another program for .xlsx files, installed?", "តើមាន Excel ឬកម្មវិធីផ្សេងសម្រាប់ឯកសារ .xlsx ដំឡើងទេ?");
            A("  ·  sheet {0}", "  ·  សន្លឹក {0}");
            A("first {0} of {1} columns", "{0} ជួរឈរដំបូង ក្នុងចំណោម {1}");
            A("Sheets in this workbook: {0}", "សន្លឹកក្នុងឯកសារនេះ៖ {0}");
            A("Load Students reads the first sheet whose first row has an NPIC-ID column.",
                "ផ្ទុកនិស្សិត អានសន្លឹកទីមួយ ដែលជួរទីមួយរបស់វាមានជួរឈរ NPIC-ID។");
            A("✖ Old .xls format", "✖ ទម្រង់ .xls ចាស់");
            A("Old Excel 97-2003 (.xls) file. Open it in Excel and save it as \"Excel Workbook (*.xlsx)\" to load it.",
                "ឯកសារ Excel 97-2003 (.xls) ចាស់។ បើកវាក្នុង Excel ហើយរក្សាទុកជា \"Excel Workbook (*.xlsx)\" ដើម្បីផ្ទុកវា។");
            A("No sheet has an 'NPIC-ID' column in its first row, so the students cannot be loaded. Click Edit to fix the header.",
                "គ្មានសន្លឹកណាមានជួរឈរ 'NPIC-ID' នៅជួរទីមួយទេ ដូច្នេះមិនអាចផ្ទុកនិស្សិតបានទេ។ ចុច កែ ដើម្បីកែជួរក្បាល។");

            // ---- Data Workspaces (data prefixes) ----
            A("Data Workspaces…", "កន្លែងទិន្នន័យ…");
            A("Add a data prefix (e.g. 2026) with its own students, photos, designs and print history, or switch between them. " +
              "The app restarts in the chosen prefix; a new one starts empty so you import the data again (Ctrl+Shift+W)",
                "បន្ថែមបុព្វបទទិន្នន័យ (ឧ. 2026) ដែលមាននិស្សិត រូបថត ការរចនា និងប្រវត្តិបោះពុម្ពផ្ទាល់ខ្លួន ឬប្ដូររវាងពួកវា។ " +
                "កម្មវិធីនឹងបើកឡើងវិញក្នុងបុព្វបទដែលបានជ្រើស។ បុព្វបទថ្មីចាប់ផ្ដើមទទេ ដូច្នេះអ្នកត្រូវនាំចូលទិន្នន័យម្ដងទៀត (Ctrl+Shift+W)");
            A("Data Workspaces", "កន្លែងទិន្នន័យ");
            A("Each prefix keeps its own students, photos, designs, print history and backups",
                "បុព្វបទនីមួយៗរក្សាទុកនិស្សិត រូបថត ការរចនា ប្រវត្តិបោះពុម្ព និងការបម្រុងទុកផ្ទាល់ខ្លួន");
            A("In use: {0}", "កំពុងប្រើ៖ {0}");
            A("Switch", "ប្ដូរ");
            A("New Prefix…", "បុព្វបទថ្មី…");
            A("Empty: import data after switching to it", "ទទេ៖ នាំចូលទិន្នន័យបន្ទាប់ពីប្ដូរទៅវា");
            A("No student list", "គ្មានបញ្ជីនិស្សិត");
            A("List: {0}", "បញ្ជី៖ {0}");
            A("{0} photo(s)", "រូបថត {0}");
            A("Switch to the data workspace \"{0}\"?", "ប្ដូរទៅកន្លែងទិន្នន័យ \"{0}\"?");
            A("Card Studio restarts and opens that workspace's students, photos and designs. Your work here is saved and " +
              "comes back when you switch back.",
                "Card Studio នឹងបើកឡើងវិញ ហើយបើកនិស្សិត រូបថត និងការរចនានៃកន្លែងនោះ។ ការងាររបស់អ្នកនៅទីនេះត្រូវបានរក្សាទុក " +
                "ហើយនឹងត្រឡប់មកវិញនៅពេលអ្នកប្ដូរមកវិញ។");
            A("Delete the data workspace \"{0}\" and all its data?", "លុបកន្លែងទិន្នន័យ \"{0}\" និងទិន្នន័យទាំងអស់របស់វា?");
            A("Its settings, student list, photos, card designs, print history and backups in this folder are deleted " +
              "for good. Photo, CSV or Excel folders chosen outside it are not touched.",
                "ការកំណត់ បញ្ជីនិស្សិត រូបថត ការរចនាកាត ប្រវត្តិបោះពុម្ព និងការបម្រុងទុកក្នុងថតនេះ នឹងត្រូវលុបជាអចិន្ត្រៃយ៍។ " +
                "ថតរូបថត CSV ឬ Excel ដែលបានជ្រើសនៅខាងក្រៅវា មិនត្រូវបានប៉ះពាល់ទេ។");
            A("New Data Prefix", "បុព្វបទទិន្នន័យថ្មី");
            A("Start a new, empty set of student data", "ចាប់ផ្ដើមសំណុំទិន្នន័យនិស្សិតថ្មីដែលទទេ");
            A("Prefix name (e.g. 2026, Batch-A)", "ឈ្មោះបុព្វបទ (ឧ. 2026, Batch-A)");
            A("Copy printer and card setup from \"{0}\"", "ចម្លងការកំណត់ម៉ាស៊ីនបោះពុម្ព និងកាតពី \"{0}\"");
            A("Card designs, card text, theme and SQL scripts come along. Students, photos, print history and RFID cards " +
              "do not: Card Studio restarts in the new prefix and opens Import Students so you can load the data again.",
                "ការរចនាកាត អត្ថបទកាត រចនាប័ទ្ម និងស្គ្រីប SQL នឹងត្រូវចម្លង។ និស្សិត រូបថត ប្រវត្តិបោះពុម្ព និងកាត RFID មិនត្រូវចម្លងទេ៖ " +
                "Card Studio នឹងបើកឡើងវិញក្នុងបុព្វបទថ្មី ហើយបើក នាំចូលនិស្សិត ដើម្បីឱ្យអ្នកផ្ទុកទិន្នន័យម្ដងទៀត។");
            A("Create & Restart", "បង្កើត និងបើកឡើងវិញ");
            A("Type a prefix name.", "សូមវាយឈ្មោះបុព្វបទ។");
            A("A prefix cannot start or end with a space.", "បុព្វបទមិនអាចចាប់ផ្ដើម ឬបញ្ចប់ដោយដកឃ្លាបានទេ។");
            A("A prefix can be at most {0} characters long.", "បុព្វបទអាចវែងបានយ៉ាងច្រើន {0} តួអក្សរ។");
            A("Use letters, digits, spaces, - _ . ( ) only, starting with a letter or digit.",
                "ប្រើតែអក្សរ លេខ ដកឃ្លា - _ . ( ) ហើយចាប់ផ្ដើមដោយអក្សរ ឬលេខ។");
            A("Windows reserves this name. Choose another prefix.", "Windows បានបម្រុងឈ្មោះនេះ។ សូមជ្រើសបុព្វបទផ្សេង។");
            A("\"Default\" is the name of the default workspace. Choose another prefix.",
                "\"Default\" ជាឈ្មោះកន្លែងលំនាំដើម។ សូមជ្រើសបុព្វបទផ្សេង។");
            A("The prefix \"{0}\" exists already.", "បុព្វបទ \"{0}\" មានរួចហើយ។");
            A("The default workspace cannot be deleted.", "មិនអាចលុបកន្លែងលំនាំដើមបានទេ។");
            A("Switch to another workspace before deleting this one.", "សូមប្ដូរទៅកន្លែងផ្សេង មុនពេលលុបកន្លែងនេះ។");
            A("Not a workspace.", "មិនមែនជាកន្លែងទិន្នន័យទេ។");
            A("New data prefix \"{0}\" is ready. Import the students to begin.",
                "បុព្វបទទិន្នន័យថ្មី \"{0}\" រួចរាល់ហើយ។ សូមនាំចូលនិស្សិតដើម្បីចាប់ផ្ដើម។");

            // ---- Enroll Student ----
            A("Enroll Student…", "ចុះឈ្មោះនិស្សិត…");
            A("Enroll Student", "ចុះឈ្មោះនិស្សិត");
            A("Type in a new student, with their photo: they are added to the Other Students list (Other Students.xlsx " +
              "in the Excel folder) automatically (Ctrl+Shift+S)",
                "បញ្ចូលនិស្សិតថ្មី ជាមួយរូបថតរបស់គេ៖ គេនឹងត្រូវបន្ថែមទៅបញ្ជី និស្សិតផ្សេងៗ (Other Students.xlsx " +
                "ក្នុងថត Excel) ដោយស្វ័យប្រវត្តិ (Ctrl+Shift+S)");
            A("Add a new student to the Other Students list, with their photo",
                "បន្ថែមនិស្សិតថ្មីទៅបញ្ជី និស្សិតផ្សេងៗ ជាមួយរូបថតរបស់គេ");
            A("Saved to", "រក្សាទុកក្នុង");
            A("(no Excel folder)", "(គ្មានថត Excel)");
            A("Every enrolled student is added to this built-in list of the Excel folder",
                "និស្សិតដែលបានចុះឈ្មោះទាំងអស់ ត្រូវបានបន្ថែមទៅបញ្ជីភ្ជាប់មកជាមួយនេះ នៃថត Excel");
            A("NPIC-ID *", "អត្តលេខ *");
            A("Name (Khmer) *", "ឈ្មោះ (ខ្មែរ) *");
            A("Card valid from", "កាតមានសុពលភាពពី");
            A("Card valid to", "កាតមានសុពលភាពដល់");
            A("to", "ដល់");
            A("Paid", "បានបង់");
            A("Unpaid", "មិនទាន់បង់");
            A("(new)", "(ថ្មី)");
            A("Next ID", "អត្តលេខបន្ទាប់");
            A("Fill in the NPIC-ID after the last one of this workbook", "បំពេញអត្តលេខបន្ទាប់ពីអត្តលេខចុងក្រោយនៃឯកសារនេះ");
            A("e.g. NPIC24001", "ឧ. NPIC24001");
            A("Full name in Khmer", "ឈ្មោះពេញជាអក្សរខ្មែរ");
            A("Full name in Latin letters", "ឈ្មោះពេញជាអក្សរឡាតាំង");
            A("* A Khmer or an English name is needed. Type dates as dd-MMM-yyyy (15-Mar-2007) or dd/MM/yyyy. " +
              "Faculty, degree, generation, card dates and fee status stay filled in for the next student.",
                "* ត្រូវការឈ្មោះខ្មែរ ឬឈ្មោះឡាតាំង។ វាយកាលបរិច្ឆេទជា dd-MMM-yyyy (15-Mar-2007) ឬ dd/MM/yyyy។ " +
                "មហាវិទ្យាល័យ កម្រិត ជំនាន់ កាលបរិច្ឆេទកាត និងស្ថានភាពបង់ថ្លៃ នៅដដែលសម្រាប់និស្សិតបន្ទាប់។");
            A("Click to choose the student's photo, or drop a .jpg / .png file here",
                "ចុចដើម្បីជ្រើសរូបថតនិស្សិត ឬទម្លាក់ឯកសារ .jpg / .png នៅទីនេះ");
            A("Choose Photo…", "ជ្រើសរូបថត…");
            A("Enroll", "ចុះឈ្មោះ");
            A("Add the student to the Other Students list, then start the next one (Enter)",
                "បន្ថែមនិស្សិតទៅបញ្ជី និស្សិតផ្សេងៗ រួចចាប់ផ្ដើមនិស្សិតបន្ទាប់ (Enter)");
            A("Open Other Students.xlsx in Excel to check or change its students",
                "បើក Other Students.xlsx ក្នុង Excel ដើម្បីពិនិត្យ ឬកែនិស្សិតរបស់វា");
            A("The student you typed is not enrolled yet. Close and lose it?",
                "និស្សិតដែលអ្នកបានវាយ មិនទាន់ចុះឈ្មោះនៅឡើយទេ។ បិទ ហើយបោះបង់វាឬ?");
            A("No Excel folder is chosen yet. Open Data › Excel Files… and choose one first.",
                "មិនទាន់បានជ្រើសថត Excel នៅឡើយទេ។ សូមបើក ទិន្នន័យ › ឯកសារ Excel… ហើយជ្រើសថតមួយជាមុនសិន។");
            A("{0} student(s) in {1}.", "និស្សិត {0} នាក់ក្នុង {1}។");
            A("This workbook cannot be read:", "មិនអាចអានឯកសារនេះបានទេ៖");
            A("{0} is created from the Excel template with the first student.",
                "{0} នឹងត្រូវបង្កើតពីគំរូ Excel ជាមួយនិស្សិតដំបូង។");
            A("There is no NPIC-ID ending in a number to count on from yet: type the first one.",
                "មិនទាន់មានអត្តលេខដែលបញ្ចប់ដោយលេខ សម្រាប់រាប់បន្តនៅឡើយទេ៖ សូមវាយអត្តលេខដំបូង។");
            A("Type the student's NPIC-ID.", "សូមវាយអត្តលេខរបស់និស្សិត។");
            A("The NPIC-ID names the photo file, so it cannot hold \\ / : * ? \" < > |",
                "អត្តលេខជាឈ្មោះឯកសាររូបថត ដូច្នេះមិនអាចមាន \\ / : * ? \" < > | បានទេ");
            A("{0} is in {1} already.", "{0} មានក្នុង {1} រួចហើយ។");
            A("Type the student's name in Khmer or in English.", "សូមវាយឈ្មោះនិស្សិតជាអក្សរខ្មែរ ឬឡាតាំង។");
            A("The card's end date is before its start date.", "ថ្ងៃផុតកំណត់របស់កាត នៅមុនថ្ងៃចាប់ផ្ដើម។");
            A("{0} ({1}) is in the loaded student list already. Enroll another student with this NPIC-ID?",
                "{0} ({1}) មានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុករួចហើយ។ ចុះឈ្មោះនិស្សិតម្នាក់ទៀតដោយអត្តលេខនេះឬ?");
            A("{0} is open in Excel. Close it there, then click Enroll again.",
                "{0} កំពុងបើកក្នុង Excel។ សូមបិទវានៅទីនោះ រួចចុច ចុះឈ្មោះ ម្ដងទៀត។");
            A("The student could not be saved:", "មិនអាចរក្សាទុកនិស្សិតបានទេ៖");
            A("✔  {0} {1} was added to {2} (row {3}).", "✔  {0} {1} ត្រូវបានបន្ថែមទៅ {2} (ជួរ {3})។");
            A("{0}: type the date as dd-MMM-yyyy, e.g. 15-Mar-2007.", "{0}៖ សូមវាយកាលបរិច្ឆេទជា dd-MMM-yyyy ឧ. 15-Mar-2007។");
            A("Choose the student's photo", "ជ្រើសរូបថតនិស្សិត");
            A("This file is not a photo that can be read:", "ឯកសារនេះមិនមែនជារូបថតដែលអាចអានបានទេ៖");
            A("No photo: it can be added later", "គ្មានរូបថត៖ អាចបន្ថែមពេលក្រោយ");
            A("Photo not copied: the Photo Folder {0} is missing.", "មិនបានចម្លងរូបថតទេ៖ រកមិនឃើញថតរូបថត {0}។");
            A("{0} has a photo already. Replace it with the new one?", "{0} មានរូបថតរួចហើយ។ ជំនួសដោយរូបថតថ្មីឬ?");
            A("The old photo was kept.", "បានរក្សារូបថតចាស់។");
            A("Photo saved.", "បានរក្សាទុករូបថត។");
            A("Photo not copied:", "មិនបានចម្លងរូបថតទេ៖");
            A("The workbook is created with the first student you enroll.", "ឯកសារនឹងត្រូវបង្កើតនៅពេលអ្នកចុះឈ្មោះនិស្សិតដំបូង។");
            A("Old Excel 97-2003 (.xls) files cannot be changed. Save it as .xlsx in Excel first.",
                "មិនអាចកែឯកសារ Excel 97-2003 (.xls) ចាស់បានទេ។ សូមរក្សាទុកវាជា .xlsx ក្នុង Excel ជាមុនសិន។");
            A("No sheet of this workbook has an 'NPIC-ID' column in its first row.",
                "គ្មានសន្លឹកណាមួយនៃឯកសារនេះ មានជួរឈរ 'NPIC-ID' នៅជួរទីមួយទេ។");
            A("Edit Student…", "កែព័ត៌មាននិស្សិត…");
            A("Edit Student", "កែព័ត៌មាននិស្សិត");
            A("New Student", "និស្សិតថ្មី");
            A("Save Changes", "រក្សាទុកការកែ");
            A("Change the details or photo of a student of the Other Students list (Ctrl+E)",
                "កែព័ត៌មាន ឬរូបថតរបស់និស្សិតក្នុងបញ្ជី និស្សិតផ្សេងៗ (Ctrl+E)");
            A("Stop editing and enroll a new student", "ឈប់កែ ហើយចុះឈ្មោះនិស្សិតថ្មី");
            A("Choose the student of Other Students to change", "ជ្រើសនិស្សិតក្នុងបញ្ជី និស្សិតផ្សេងៗ ដែលត្រូវកែ");
            A("Search NPIC-ID, name or RFID…", "ស្វែងរកអត្តលេខ ឈ្មោះ ឬ RFID…");
            A("There are no students in Other Students yet: enroll one first.",
                "មិនទាន់មាននិស្សិតក្នុងបញ្ជី និស្សិតផ្សេងៗ នៅឡើយទេ៖ សូមចុះឈ្មោះម្នាក់ជាមុនសិន។");
            A("Editing {0}: change the details, then click Save Changes.", "កំពុងកែ {0}៖ សូមកែព័ត៌មាន រួចចុច រក្សាទុកការកែ។");
            A("The changes to {0} are not saved yet. Close and lose them?", "ការកែលើ {0} មិនទាន់រក្សាទុកទេ។ បិទ ហើយបោះបង់វាឬ?");
            A("{0} is open in Excel. Close it there, then click Save Changes again.",
                "{0} កំពុងបើកក្នុង Excel។ សូមបិទវានៅទីនោះ រួចចុច រក្សាទុកការកែ ម្ដងទៀត។");
            A("✔  The changes to {0} {1} were saved (row {2}).", "✔  បានរក្សាទុកការកែលើ {0} {1} (ជួរ {2})។");
            A("Current photo", "រូបថតបច្ចុប្បន្ន");
            A("{0} has a photo already, so the photo of {1} was not renamed.",
                "{0} មានរូបថតរួចហើយ ដូច្នេះរូបថតរបស់ {1} មិនត្រូវបានប្ដូរឈ្មោះទេ។");
            A("Photo renamed to {0}.", "បានប្ដូរឈ្មោះរូបថតទៅ {0}។");
            A("Photo not renamed:", "មិនបានប្ដូរឈ្មោះរូបថតទេ៖");
            A("{0} is not in this workbook any more.", "{0} លែងមានក្នុងឯកសារនេះទៀតហើយ។");
            A("The student sheet changed while it was being saved.", "សន្លឹកនិស្សិតបានប្ដូរ ខណៈពេលកំពុងរក្សាទុក។");
            A("No NPIC-ID given.", "មិនបានផ្ដល់អត្តលេខទេ។");
            A("Delete Student…", "លុបនិស្សិត…");
            A("Delete Student", "លុបនិស្សិត");
            A("Delete…", "លុប…");
            A("Remove a student from the Other Students list: the one being edited, or one you pick. Their photo is kept",
                "ដកនិស្សិតចេញពីបញ្ជី និស្សិតផ្សេងៗ៖ និស្សិតដែលកំពុងកែ ឬនិស្សិតដែលអ្នកជ្រើស។ រូបថតរបស់គេនៅដដែល");
            A("Choose the student to remove from Other Students", "ជ្រើសនិស្សិតដែលត្រូវដកចេញពីបញ្ជី និស្សិតផ្សេងៗ");
            A("Delete {0} {1} from {2}? This cannot be undone.", "លុប {0} {1} ចេញពី {2}ឬ? មិនអាចត្រឡប់វិញបានទេ។");
            A("{0} is open in Excel. Close it there, then delete the student again.",
                "{0} កំពុងបើកក្នុង Excel។ សូមបិទវានៅទីនោះ រួចលុបនិស្សិតម្ដងទៀត។");
            A("The student could not be deleted:", "មិនអាចលុបនិស្សិតបានទេ៖");
            A("✔  {0} {1} was deleted from {2} (row {3}).", "✔  បានលុប {0} {1} ចេញពី {2} (ជួរ {3})។");
            A("✔  {0} {1} was deleted from {2}: row {3} is left empty, because the sheet has formulas or merged cells.",
                "✔  បានលុប {0} {1} ចេញពី {2}៖ ជួរ {3} ត្រូវបានទុកទទេ ព្រោះសន្លឹកមានរូបមន្ត ឬក្រឡាបញ្ចូលគ្នា។");
            A("Their photo stays in the Photo Folder.", "រូបថតរបស់គេនៅតែក្នុងថតរូបថត។");
            A("The student sheet has no cells.", "សន្លឹកនិស្សិតគ្មានក្រឡាទេ។");
            A("The student sheet has no header row.", "សន្លឹកនិស្សិតគ្មានជួរក្បាលទេ។");
            A("There is nothing to write.", "គ្មានអ្វីត្រូវសរសេរទេ។");
            A("A part of the workbook is missing.", "ផ្នែកមួយនៃឯកសារបាត់។");
            A("This file is not a valid .xlsx workbook.\n\nIf it is password-protected, remove the password in Excel first.",
                "ឯកសារនេះមិនមែនជាឯកសារ .xlsx ត្រឹមត្រូវទេ។\n\nបើវាមានពាក្យសម្ងាត់ សូមដកពាក្យសម្ងាត់ក្នុង Excel ជាមុនសិន។");
        }
    }
}
