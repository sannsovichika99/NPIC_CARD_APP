namespace NPIC_CARD_APP
{
    // Mobile App… page (MobileLinkForm.cs), its sidebar item, and the activity lines of Services\MobileLinkServer.cs.
    internal static partial class KhmerStrings
    {
        private static void Mobile()
        {
            // ---- Sidebar ----
            A("Mobile App…", "កម្មវិធីទូរស័ព្ទ…");
            A("Connect the Card Studio phone app over Wi-Fi: browse students, take student photos, check printed cards (Ctrl+Shift+M)",
                "ភ្ជាប់កម្មវិធី Card Studio លើទូរស័ព្ទតាម Wi-Fi៖ មើលបញ្ជីនិស្សិត ថតរូបនិស្សិត ពិនិត្យកាតដែលបានបោះពុម្ព (Ctrl+Shift+M)");

            // ---- Page ----
            A("Mobile App", "កម្មវិធីទូរស័ព្ទ");
            A("Connect the Card Studio phone app over Wi-Fi: browse students, take photos, check cards",
                "ភ្ជាប់កម្មវិធី Card Studio លើទូរស័ព្ទតាម Wi-Fi៖ មើលនិស្សិត ថតរូប ពិនិត្យកាត");
            A("PC address", "អាសយដ្ឋានកុំព្យូទ័រ");
            A("Pairing code", "លេខកូដភ្ជាប់");
            A("Start when Card Studio starts", "ចាប់ផ្ដើមនៅពេល Card Studio បើក");
            A("Activity", "សកម្មភាព");
            A("Phone", "ទូរស័ព្ទ");
            A("What happened", "អ្វីដែលបានកើតឡើង");
            A("Start", "ចាប់ផ្ដើម");
            A("New Pairing Code", "លេខកូដភ្ជាប់ថ្មី");
            A("Allow in Firewall", "អនុញ្ញាតក្នុង Firewall");
            A("Copy Link", "ចម្លងតំណ");
            A("● Running — phones can connect on port {0}", "● កំពុងដំណើរការ — ទូរស័ព្ទអាចភ្ជាប់តាមច្រក {0}");
            A("● Stopped — press Start", "● បានបញ្ឈប់ — ចុច ចាប់ផ្ដើម");
            A("No network found. Connect this PC to Wi-Fi or a network cable.",
                "រកមិនឃើញបណ្ដាញទេ។ សូមភ្ជាប់កុំព្យូទ័រនេះទៅ Wi-Fi ឬខ្សែបណ្ដាញ។");
            A("Press Start to show the QR code for the phone.", "ចុច ចាប់ផ្ដើម ដើម្បីបង្ហាញកូដ QR សម្រាប់ទូរស័ព្ទ។");
            A("Open the Card Studio app on the phone and tap Scan PC QR code. The phone must be on the same Wi-Fi as this PC.",
                "បើកកម្មវិធី Card Studio លើទូរស័ព្ទ ហើយចុច Scan PC QR code។ ទូរស័ព្ទត្រូវនៅលើ Wi-Fi តែមួយជាមួយកុំព្យូទ័រនេះ។");
            A("Anyone who scans this code can see the student list and change photos. Show it only to staff.",
                "អ្នកណាដែលស្កេនកូដនេះ អាចមើលបញ្ជីនិស្សិត និងប្ដូររូបថតបាន។ បង្ហាញវាតែដល់បុគ្គលិកប៉ុណ្ណោះ។");

            // ---- Messages ----
            A("Port {0} is already used by another program. Choose another port, e.g. {1}.",
                "ច្រក {0} កំពុងប្រើដោយកម្មវិធីផ្សេង។ សូមជ្រើសច្រកផ្សេង ឧ. {1}។");
            A("The mobile app link could not start on port {0}:", "មិនអាចចាប់ផ្ដើមការភ្ជាប់កម្មវិធីទូរស័ព្ទលើច្រក {0} បានទេ៖");
            A("Make a new pairing code?", "បង្កើតលេខកូដភ្ជាប់ថ្មី?");
            A("Phones that are connected now must scan the new QR code again. Use this when a phone was lost, or the code was shared by mistake.",
                "ទូរស័ព្ទដែលកំពុងភ្ជាប់ ត្រូវស្កេនកូដ QR ថ្មីម្ដងទៀត។ ប្រើវានៅពេលបាត់ទូរស័ព្ទ ឬកូដត្រូវបានចែករំលែកដោយច្រឡំ។");
            A("Windows Firewall now lets phones on private networks reach Card Studio on port {0}.",
                "ឥឡូវ Windows Firewall អនុញ្ញាតឱ្យទូរស័ព្ទលើបណ្ដាញឯកជនភ្ជាប់មក Card Studio តាមច្រក {0}។");
            A("Windows Firewall did not accept the rule. Ask your IT administrator to allow Card Studio on this port.",
                "Windows Firewall មិនទទួលយកច្បាប់នេះទេ។ សូមស្នើអ្នកគ្រប់គ្រង IT ឱ្យអនុញ្ញាត Card Studio លើច្រកនេះ។");
            A("The pairing link is copied. Paste it in the phone app (Connect → Paste link) if the camera cannot scan the QR code.",
                "បានចម្លងតំណភ្ជាប់។ បិទភ្ជាប់វាក្នុងកម្មវិធីទូរស័ព្ទ (Connect → Paste link) ប្រសិនបើកាមេរ៉ាមិនអាចស្កេនកូដ QR បាន។");

            // ---- Card Check: the cards checked with the phone app (CardCheckView.cs, Services\CardCheck.cs) ----
            A("Card Check", "ពិនិត្យកាត");
            A("Show the cards checked with the phone app (QR code, RFID or NPIC-ID) as they are scanned: valid, expired, lost or unknown (Ctrl+Shift+7)",
                "បង្ហាញកាតដែលបានពិនិត្យដោយកម្មវិធីទូរស័ព្ទ (កូដ QR, RFID ឬអត្តលេខ) ភ្លាមៗពេលស្កេន៖ នៅមានសុពលភាព ផុតកំណត់ បាត់ ឬមិនស្គាល់ (Ctrl+Shift+7)");
            A("Cards: the card preview, the student and the print setup  ·  Students: every loaded student as a list  ·  " +
              "Dashboard: charts of the students (Ctrl+Shift+6)  ·  Telegram: the group messages read by your bot (Ctrl+Shift+Y)  ·  " +
              "Card Check: the cards checked with the phone app (Ctrl+Shift+7)  ·  " +
              "Settings: preferences, folders, backup, printer driver, updates and help (Ctrl+,)",
                "កាត៖ មើលកាតជាមុន និស្សិត និងការកំណត់បោះពុម្ព  ·  និស្សិត៖ បញ្ជីនិស្សិតដែលបានផ្ទុកទាំងអស់  ·  " +
                "ផ្ទាំងវិភាគ៖ ក្រាហ្វិកនិស្សិត (Ctrl+Shift+6)  ·  Telegram៖ សារក្រុមដែល bot របស់អ្នកបានអាន (Ctrl+Shift+Y)  ·  " +
                "ពិនិត្យកាត៖ កាតដែលបានពិនិត្យដោយកម្មវិធីទូរស័ព្ទ (Ctrl+Shift+7)  ·  " +
                "ការកំណត់៖ ចំណូលចិត្ត ថត ការបម្រុងទុក driver ម៉ាស៊ីនបោះពុម្ព កំណែថ្មី និងជំនួយ (Ctrl+,)");
            A("Cards checked", "កាតបានពិនិត្យ");
            A("Need attention", "ត្រូវពិនិត្យមើល");
            A("Expired, reported lost, replaced by another card, to check by RFID, or not in the loaded student list",
                "ផុតកំណត់ បានរាយការណ៍ថាបាត់ ត្រូវបានជំនួសដោយកាតផ្សេង ត្រូវពិនិត្យតាម RFID ឬមិនមានក្នុងបញ្ជីនិស្សិតដែលបានផ្ទុក");
            A("Unknown card", "កាតមិនស្គាល់");
            A("Valid card", "កាតមានសុពលភាព");
            A("Check the RFID card", "ត្រូវពិនិត្យកាត RFID");
            A("Card expired", "កាតផុតកំណត់");
            A("Lost card, blocked", "កាតបាត់ បានបិទ");
            A("Old card, replaced", "កាតចាស់ បានជំនួស");
            A("Not in the student list", "មិនមានក្នុងបញ្ជីនិស្សិត");
            A("Read by", "អានដោយ");
            A("Typed", "វាយបញ្ចូល");
            A("QR code", "កូដ QR");
            A("Open Student", "បើកនិស្សិត");
            A("ID, name, card number, phone…", "អត្តលេខ ឈ្មោះ លេខកាត ទូរស័ព្ទ…");
            A("Waiting for a card", "កំពុងរង់ចាំកាត");
            A("On the phone: Scan → Check card. Scan the QR code, hold the RFID card to the phone, or type the NPIC-ID.",
                "នៅលើទូរស័ព្ទ៖ ស្កេន → ពិនិត្យកាត។ ស្កេនកូដ QR ដាក់កាត RFID ជាប់ទូរស័ព្ទ ឬវាយអត្តលេខ។");
            A("○ The phone link is off. Open Mobile App… and press Start.", "○ ការភ្ជាប់ទូរស័ព្ទបានបិទ។ បើក កម្មវិធីទូរស័ព្ទ… ហើយចុច ចាប់ផ្ដើម។");
            A("○ No phone connected. Open Card Studio on the phone.", "○ គ្មានទូរស័ព្ទភ្ជាប់ទេ។ សូមបើក Card Studio លើទូរស័ព្ទ។");
            A("Connected: {0}", "បានភ្ជាប់៖ {0}");
            A("Could not read the card checks: {0}", "មិនអាចអានប្រវត្តិពិនិត្យកាតបានទេ៖ {0}");
            A("No check matches the filter.", "គ្មានការពិនិត្យណាត្រូវនឹងតម្រងទេ។");
            A("No card checked today.", "ថ្ងៃនេះមិនទាន់មានកាតពិនិត្យទេ។");
            A("No card checked in this period.", "គ្មានកាតពិនិត្យក្នុងរយៈពេលនេះទេ។");
            A("No student, RFID card or printed card matches.", "គ្មាននិស្សិត កាត RFID ឬកាតដែលបានបោះពុម្ពណាត្រូវគ្នាទេ។");
            A("Read: {0}", "បានអាន៖ {0}");
            A("RFID card {0} was reported lost on {1}. Do not accept it.", "កាត RFID {0} ត្រូវបានរាយការណ៍ថាបាត់នៅ {1}។ កុំទទួលយកកាតនេះ។");
            A("RFID card {0} was taken out of use on {1}.", "កាត RFID {0} ឈប់ប្រើតាំងពី {1}។");
            A("The student is not in the list loaded in Card Studio.", "និស្សិតនេះមិនមានក្នុងបញ្ជីដែលបានផ្ទុកក្នុង Card Studio ទេ។");
            A("Card expired on {0}", "កាតផុតកំណត់នៅ {0}");
            A("Valid until {0}", "មានសុពលភាពដល់ {0}");
            A("No end date in the student list", "គ្មានថ្ងៃផុតកំណត់ក្នុងបញ្ជីនិស្សិត");
            A("The end date in the student list cannot be read: {0}", "មិនអាចអានថ្ងៃផុតកំណត់ក្នុងបញ្ជីនិស្សិតបានទេ៖ {0}");
            A("This student has a card reported lost, with the same QR code. Hold the RFID card to the phone to see which one this is.",
                "និស្សិតនេះមានកាតមួយដែលបានរាយការណ៍ថាបាត់ ហើយមានកូដ QR ដូចគ្នា។ ដាក់កាត RFID ជាប់ទូរស័ព្ទ ដើម្បីដឹងថាជាកាតមួយណា។");
            A("Printed on {0}", "បានបោះពុម្ពនៅ {0}");
            A("No print in the history", "មិនមានក្នុងប្រវត្តិបោះពុម្ព");
            A("Card number {0}", "លេខកាត RFID {0}");
            A("No RFID card saved", "មិនទាន់រក្សាទុកកាត RFID");
            A("Card checked on {0}: {1}", "កាតបានពិនិត្យលើ {0}៖ {1}");
            A("Card check: {0} → {1}", "ពិនិត្យកាត៖ {0} → {1}");

            // ---- Activity lines ----
            A("Connected", "បានភ្ជាប់");
            A("Stopped", "បានបញ្ឈប់");
            A("Started on port {0}", "បានចាប់ផ្ដើមលើច្រក {0}");
            A("Refused: wrong or old pairing code", "បានបដិសេធ៖ លេខកូដភ្ជាប់ខុស ឬចាស់");
            A("Refused for 1 minute: too many wrong pairing codes", "បានបដិសេធ 1 នាទី៖ លេខកូដភ្ជាប់ខុសច្រើនដងពេក");
            A("New pairing code: phones must scan the QR code again", "លេខកូដភ្ជាប់ថ្មី៖ ទូរស័ព្ទត្រូវស្កេនកូដ QR ម្ដងទៀត");

            // ---- Status line / notification ----
            A("● Phone connected: {0}", "● ទូរស័ព្ទបានភ្ជាប់៖ {0}");
            A("● {0} phones connected", "● ទូរស័ព្ទ {0} គ្រឿងបានភ្ជាប់");
            A("Click to open the Mobile App page", "ចុចដើម្បីបើកទំព័រកម្មវិធីទូរស័ព្ទ");
            A("Photo from phone", "រូបថតពីទូរស័ព្ទ");
            A("Photo from phone saved for {0} ({1})", "បានរក្សាទុករូបថតពីទូរស័ព្ទសម្រាប់ {0} ({1})");
            A("Could not start the mobile app link on port {0}: {1}", "មិនអាចចាប់ផ្ដើមការភ្ជាប់កម្មវិធីទូរស័ព្ទលើច្រក {0}៖ {1}");
        }
    }
}
