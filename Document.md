### v1.0.2.2

Release date: not released yet

This version adds Team Photos: the PCs of a team can download the student photos of the host PC into their own photo folder. Card Studio Admin has its own setup now, and opens Card Studio and the Serial Generator from its main window.

## Feature
* Team Photos… (Card › Photo Folder…, or the Team window): a PC of the team downloads the student photos of the host PC into its own photo folder. It lists them first and downloads only the new and changed ones when you click Download
* Team Photos: a photo that is newer on this PC, or was edited here, is kept. A photo that is replaced is kept in _replaced. Photos go from the host to the other PCs only
* Team Photos: the photos are encrypted with the team code, like everything else the PCs send each other. It needs the Upload & Edit Photos permission
* The user guide (F1) explains Team Photos
* Khmer translations for all of the above

## Admin tool
* Card Studio Admin 1.1.0 has its own setup, CardStudioAdmin-Setup.exe, for the administrator's PC. It installs, updates and uninstalls separately from Card Studio. The administrator's key is not in it: open it once with Admin Key… › Open Key…
* Apps, a new strip on the main window: Card Studio and the Serial Generator, each with its state and a button to open it
* Apps › Card Studio (Ctrl+1): starts Card Studio on this PC, or brings its window to the front when it is already open. The … button opens its folder or chooses another copy
* Apps › Serial Generator (Ctrl+2): opens in its own window beside the list of PCs. It is built into Card Studio Admin, so it needs no setup of its own there. serial-private.key is not built in: choose it once with Open Key…

## Known issue
* Team Photos needs this version on the host PC too, and Card Studio open there. With an older version on the host, it asks to update it
* Team Photos are not downloaded by themselves: open Team Photos… and scan again to get new ones
* Team Photos sends .jpg and .png files up to 20 MB. Clothes are not added to the downloaded photos, even when that is turned on for new photos
* Do not attach CardStudioAdmin-Setup.exe to a Card Studio release on GitHub: Check for Updates could download it instead of the Card Studio setup
* Closing Card Studio Admin closes its Serial Generator window too

---

### v1.0.2.1

Release date: 2026-12-28

This version adds Team: PCs on the same network share their print history, student tags and RFID cards. Lost RFID cards are now blocked, and every replaced or deleted card is kept in a card history. The phone app reads RFID cards and checks whether a card is valid, and the PC shows each check in the new Card Check tab. In Telegram, students can see their card with /check or /video, write to the administrator with /message and send a new photo with /photo. Settings is now a tab of the main window.

## Feature
* App › Team…: PCs on the same network share their print history, student tags and RFID cards. One PC creates the team and is its host; the others choose it in the list (or type its address) and join with the team code. New prints, tags and cards show on the other PCs within a few seconds
* Team: before Print Selected, a warning names the students whose card (the same side) another PC of the team has already printed, with the PC and the time
* Team: every PC keeps its own files and goes on working while the host PC is off or Card Studio is closed there. What changed meanwhile is synced when the host is back. When two PCs changed the same thing, the newest change is kept
* Team: a card reported lost on one PC is blocked on every PC. When two PCs save the same RFID card for two students, it stays with the student it was saved for last, and the team's activity list and the card history say so
* Team: print history deleted on one PC stays on the others. Student lists, photos, card designs, settings and users are not shared
* Team: the window shows the PCs in the team, who works on them, which are online, and what was synced. The host can remove a PC, make a new team code, and allow the team in Windows Firewall (TCP and UDP port 8767). The status bar shows how many PCs are online
* Team: what the PCs send each other is encrypted with the team code. The team belongs to the data workspace in use
* New permission Team (Administration): create, join or leave a team. Members do not have it unless the administrator ticks it
* Replace RFID Card: saving a new card for a student who already has one asks why: Lost, Damaged, Reprinted, Correction or Other, with a note such as a receipt number. The old card number is kept in the card history
* Lost cards are blocked: a card replaced or deleted with the reason Lost cannot be saved for any student again. Only an administrator can save it anyway, when it was marked lost by mistake
* RFID Card History (History… on the RFID tab, Card History… in RFID Cards): the cards a student had before, or the changes of every student: when, the old and new card, the reason, the note, and who did it on which PC. Cards still blocked are in red. Kept in a file beside the RFID file, named after it with -history
* Lost cards for the gate (.xlsx / .csv)… in the export menu of Student List and Student Dashboard, and Export Lost Cards… in RFID Cards: the blocked card numbers with the student, the date and the new card, to import into the gate or attendance system
* Backup & Restore includes the card history, and changing the place of the RFID file copies the history with it
* Card Check, a new tab of the main window (also Report › Card Check, Ctrl+Shift+7): the cards checked with the phone app show on the PC as they are scanned, with the photo, the student and the result: Valid card, Check the RFID card, Card expired, Lost card (blocked), Old card (replaced), Not in the student list or Unknown card. Needs the Student Dashboard permission
* Card Check: totals and a list for today, the last 7 days or the last 30 days, with a filter by result and a search. Double-click a row to open the student. Every check is kept in card-checks.csv in the data folder
* Phone app › Check card reads RFID cards too: hold the card to the back of the phone (NFC). It now says when a card is reported lost, replaced or expired
* Phone app › Find on PC: scan the card's QR code, hold the RFID card to the phone or type the NPIC-ID, and the PC opens the Student Dashboard with that student found
* Phone app › Check card and Find on PC scan the next card by themselves: change the card in front of the camera, or hold another RFID card to the phone (Android), without tapping Scan next card. The card already shown is not scanned again
* Filter by phone scan (off by default; a tick in Data › SQL Data Filter… and on the filter bar above the cards): a card scanned with Find on PC shows only that student in the whole app. The next scan shows the next student, and Show all brings every student back
* Settings & Help › Global Search by Phone Scan (off by default): a card scanned in the phone app, with Check card or Find on PC, opens Find Student on the PC with that student chosen. Enter shows the card, and the next scan goes to the same popup. Turning it on turns off Filter by phone scan, and the other way round. A card reported lost or replaced does not open it
* Print setup › RFID › Select by phone scan (off by default): a card scanned in the phone app, with Check card or Find on PC, selects its student on the PC, opens the RFID tab and puts the cursor in the RFID box. Tap the same card on the USB reader and it is saved; then scan the next card. The register row is copied to the clipboard without opening a window, and no next student is selected until the next scan. Turning it on turns off Filter by phone scan and Global Search by Phone Scan, and the other way round
* Settings is now a tab of the main window, next to Card Check, and no longer a popup. App › Settings & Help… opens it too
* The tabs of the main window (Cards, Students, Dashboard, Telegram, Card Check, Settings) have an icon beside their name
* Customize Tabs, the button beside the tabs of the main window: choose which of Students, Dashboard, Telegram, Card Check and Settings show. Cards always shows. A hidden view still opens from its menu or shortcut, and Show All Tabs brings every tab back
* Settings › Preferences: switches and check boxes for start-up, phone scan, popups, backups and printing, saved at once. Edit details has the colour theme, primary colour, language and photo folder; Save Changes saves them together and restarts Card Studio only when the look or language changed
* Settings: All Settings, Folders, Backup & Restore, Telegram Bot, Epson Driver Setup, Help & About, System Info, Check for Updates and License open as pages inside the tab. Their shortcuts open the page, and Esc goes back. While a backup, restore or update download runs, the rest of the window is locked
* Default tags: every workspace now has the tags rfid, success, printed and today after your own tags, and Card Studio adds them by itself. Untick Active in Student Tags › Tag List… to stop one from being added
* Tag rfid: added when a student's RFID card is scanned and saved, and at start or Refresh All Data to every student who already has a card. Removed when the card is deleted in RFID Cards
* Tag printed: added when a side of the card is sent to the printer. Tag success: added when that print job finishes in the Windows print queue, not when it is cancelled or ends in an error. Card Studio must stay open until the job finishes
* Tag today: added to the cards printed today and removed when the day is over, also while Card Studio stays open or at the next start
* Copy Card with Message… (Card menu, right-click a card, Ctrl+Alt+M): copies the card picture with a message you write once, filled in for each student with name, NPIC-ID, phone, faculty, degree or valid until. Copy Image with Text makes one picture that pastes in any app; Copy Card + Message keeps the message as text, for Word and Outlook; Copy Message copies the text alone
* Paste Photo, under each card and in its right-click menu: uses the copied picture or photo file as that student's photo. A photo it replaces is kept in _replaced
* Telegram bot, /check: a student types their NPIC-ID, phone number or full name (Khmer or Latin) in a private chat with the bot and gets the picture of their card (front) with their information, a button to correct what is wrong (/update with the NPIC-ID filled in) and one to check again. Open it with /check, with "/check NPIC-0012", or with the 🔍 button under the /update menu. In a group, /check only answers with a button that opens the bot in a private chat
* /check finds only a whole NPIC-ID, phone or name. When several students have the same name or phone, the bot asks for the NPIC-ID. One chat can check 10 times an hour
* Telegram bot, /video: like /check, but the bot sends a 6-second video of the student's card turning, front and back, with their information. Open it with /video, with "/video NPIC-0012", or with the 🎬 button under the card picture of /check. A video counts as one of the 10 checks an hour
* Telegram bot, /message: a student writes to the administrator in a private chat with the bot. Open it with /message, with "/message text" (sent at once), or with the ✉️ button under the /update menu. Everything the student writes next is sent too, until they press ✔️ End, use /update or /check, or write nothing for 24 hours. In a group, /message only answers with a button that opens the bot in a private chat
* Telegram › Student Messages…: the messages of /message, one chat per student, with the number not read yet. Type an answer and press Send Answer (Ctrl+Enter): the bot sends it to the student, who can answer back. An alert, the bell and the Telegram menu show new messages. It needs the Telegram Bot & Corrections permission. Kept in student-messages.json next to messages.json
* Telegram bot, /photo: a student sends a new photo for their card in a private chat with the bot. Open it with /photo, with "/photo NPIC-0012" (also as the caption of the photo), or with the 📷 button under the card of /check. In a group the bot only answers with a button that opens the private chat
* Telegram › Student Photos…: the photos of /photo, each beside the photo on the card now. Use This Photo saves it in the photo folder like Upload Photos (the old one is kept in _replaced; it needs the right to edit photos), Reject deletes it. The bot tells the student the result, with your reason when you reject it
* Group Message Reader: Confirmed box on each message (a click, or Ctrl+Space): the information in the message was checked. The Confirmed switch shows only those messages, or the others. Kept in confirmed.tsv next to messages.json
* Group Message Reader: Success box on each message (a click, or Shift+Space): the student took the card. The Success switch shows those messages, or the cards not taken yet. Kept in success.tsv next to messages.json
* Group Message Reader: Copy Telegram User copies the @username of the senders of the selected messages, or their Telegram name when they have none
* Group Message Reader: Copy SQL Script copies a script that chooses the students named in the messages of the list, in the same order, to run in Data › SQL Scripts. Right-click has it for the selected messages. A name that no student has, or several have, is left out and written in a comment of the script
* SQL filters: new RFID and HasRfid columns in Data › SQL Data Filter…, SQL Scripts and the PDF Designer's SQL filter, as in the Student list with RFID filter. RFID is the card number in the RFID file: RFID IS NULL keeps the students without a card, RFID IS NOT NULL the ones with a card, RFID = '0012345678' one card
* SQL Scripts: four new sample scripts, added at the first start: RFID – No card saved, RFID – Card saved, RFID – Printed but no card saved and RFID – Chosen cards. Sample scripts deleted before do not come back
* Khmer translations for all of the above

## Change
* RFID Cards: Delete asks for the reason and keeps the card number in the card history
* Student corrections: the NPIC-ID can no longer be corrected with /update, it only says who the student is. Once it is a student of the loaded list it is locked (🔒), and Cancel starts again with another one
* Print History: Delete Selected and Clear History… delete only the entries shown in the window; a card printed meanwhile is kept
* Phone app: new look with the Kantumruy Pro font, and a bottom menu with fewer tabs. Print Back opens from Home or Print, and This PC from the PC button at the top of Home. Printed can show one day only

## Known issue
* The card history starts with this version: cards replaced or deleted before it are not in it
* Close the card history file in Excel before replacing or deleting a card: while it is open there, nothing is changed
* The QR code is the same on a student's lost and new card. Check card then says Check the RFID card: only the RFID card tells which one it is
* Phones read 13.56 MHz RFID cards only, not 125 kHz cards, and iPhones do not read MIFARE Classic. On an iPhone, tap Read RFID card for each card
* Reading RFID cards on the phone and Find on PC need the new phone app and this version on the PC
* /check does not verify who is asking: anyone who knows a student's NPIC-ID, phone or full name can see that student's card
* /video shows the same information as /check, to anyone who knows the student's NPIC-ID, phone or full name
* /video needs Windows Media Foundation (on Windows N / KN editions, the Media Feature Pack): without it the bot sends the information as text. Making a video takes some seconds, and the bot answers other students after it
* /check works while Card Studio is open and connected, for the students of the loaded list. The phone is found only when the list has a phone column (Phone, Tel, Mobile…)
* /message sends text only: the bot tells the student that a picture, voice message or file was not sent. One student can send 30 messages an hour
* /message is read while Card Studio is open and connected. Telegram keeps what students write meanwhile for at most 24 hours
* /photo: the bot cannot know who is writing, so anyone who knows a student's NPIC-ID can send a photo for them. Compare the two photos before you use one
* /photo takes .jpg and .png, at least 300 pixels on the shorter side and at most 15 MB. One chat can send 5 photos an hour, and a newer photo for the same student from the same chat replaces the one waiting
* /photo is read while Card Studio is open and connected. Telegram keeps what students send meanwhile for at most 24 hours
* Student Messages shows the Telegram name of who wrote, and the NPIC-ID of their last /update when there is one. It does not verify who the student is
* The user guide (F1) does not explain Team, the card history or the new Telegram commands yet

---

### v1.0.2.0

Release date: 2026-12-21

This version adds user accounts: everyone signs in to Card Studio as an Admin, who can do everything, or a Member, who can do only what the administrator allows. Users, roles and permissions are managed from Card Studio Admin. The Group Message Reader can now find a student named in a message, tick the students already contacted, post the printed students in a forum topic and import a group's history from Telegram Desktop. Students can send corrections to their names, gender or date of birth to the bot with /update, and staff check and apply them in Student Corrections.

## Feature
* Sign In: Card Studio opens with a Sign In window. On the first start of a PC, Create Administrator makes the account that manages Card Studio there. Remember password fills in the password next time, for this Windows user on this PC only
* Sign In: after 5 wrong passwords in a row, Sign In waits 30 seconds. A disabled account cannot sign in
* Roles: an Admin can do everything. A Member can do what Member Permissions allow, or what that one user is allowed when they have permissions of their own. Commands a user may not use are hidden or greyed out, and say which permission is needed
* Permissions, by area: Students (Student List, Student Card, Card Preview, Gallery, Upload & Edit Photos, Student Tags & RFID Cards, Import & Edit Student Data, Export Student List), Printing (Print Cards, Print Queue, Check Printer, RFID Tab, Print Setup, Test Print, Driver Setup, Design Cards), Print History (view, Export, Delete), Copy (Full Info, Student Info, Name, NPIC-ID, Phone, RFID), Reports & Dashboard (Reports, Export Reports, Student Dashboard, Export Dashboard), Telegram & Phone (Group Message Reader, Telegram Bot & Corrections, Mobile App) and Administration (Create Members, App Settings, Data Workspaces)
* A new Member gets the daily card work: printing, Print Queue, Check Printer, the RFID tab, Print History and its export, the Gallery, Student List, Student Card, card previews, photos, tags and RFID cards, reports, the Dashboard, and the copy and export commands. Setup (Print Setup, Test Print, Driver Setup, card design, importing data, settings, workspaces), deleting print history, Telegram and Create Members are left to the administrator
* Without Print Setup the Print setup card shows "View only". Without Student Card the Student card says the details are hidden; the card preview shows anyway
* The header shows who is signed in (👤 Name · Admin) where the greeting was. Click it for Change Password… and Sign Out. Both are also in the App menu
* App › Add Member… (Create Members permission): makes a Member account on this PC. The new Member gets only the permissions the person who adds them has too. Admin accounts, roles and deleting users stay in Card Studio Admin
* Changes made in Card Studio Admin apply straight away: a user made Admin or Member sees the menus of the new role, and a user who is disabled or deleted is signed out (once no window is open and no card is printing)
* Users and Member permissions are kept in users.xml in %AppData%\NPIC_CARD_APP, shared by every data workspace of this Windows user. Passwords are kept only as salted hashes
* Under each card on the main window: Copy RFID copies the student's RFID card number (its tip shows the number), or a red "No RFID card" says none is saved. Remove BG opens Remove Background for that student's photo. The card's right-click menu has Copy RFID too
* Telegram › Bot Settings… (also Settings & Help › Telegram Bot…, and Bot Settings… on the reader): the bot token, Connect / Disconnect, the bot's @username and status, where messages.json is saved, Connect when Card Studio starts, the Name after phrases, and how to add the bot to a group
* Group Message Reader: a Groups & topics sidebar with the number of messages of each: every message, one group, or one forum topic. Only the groups of the bot in use are listed
* Group Message Reader: each message that names a student shows "Find Student ›". A click, the Find Student button or Enter opens Find Student with that name. When the student's card is printed already it shows "✓ Printed date ›" in orange, with how many times and when in the tip
* Group Message Reader: Printed switch (Every message / Printed / Not printed yet) shows the messages whose student's card is printed, or not yet
* Group Message Reader: tick a message's box (or Space) to mark its student as contacted. The row turns green and its tip says when. The Contacted switch (All / Contacted / Not contacted yet) shows the contacted messages or the others. Kept in contacted.tsv next to messages.json
* Group Message Reader: Edit Message… (F2) changes the text of a message as saved in messages.json, for example to fix a misspelt name. The message in Telegram stays as it is. Put Back Original brings back the text Telegram sent, which is also in the tip of an edited message
* Group Message Reader: Delete (Del) deletes the selected messages from messages.json after asking. Clear deletes the messages shown (of the topic and search in use)
* Create Topic for Printed Students… (Create Topic… on the reader): the bot posts the students of the selected messages whose card is printed, as "Student cards printed and ready to collect", in a forum topic of the group. Type a topic name: a topic the group already has is used, else a new one is made. Tick the students to post
* Create Topic: a student is never posted twice in the same topic. Students already posted there are shown and left out, and students without a printed card or a name are named
* Sent History… (on the reader): the students posted with Create Topic…, newest first, with when, the group and the topic. Search with Ctrl+F, copy, and delete rows. Deleting a row does not remove the message from Telegram, and the student can then be posted again. Kept in posted-students.tsv next to messages.json
* Telegram › Import Chat Export…: adds the messages of a group's history exported by Telegram Desktop (messages.html or result.json), also those sent before the bot was in the group. It shows the group, messages, dates and topics; choose the group to save them under, and a From / To date and search to import only some. Messages saved already are kept as they are, so a chat can be imported again
* Import Chat Export: corrections students wrote in the group (wrong names, gender, date of birth…) can be added to Student Corrections at the same time
* Student corrections: students send /update to the bot to correct their NPIC-ID, Khmer name, Latin name, gender, date of birth, phone or note. In a private chat with the bot, /update (or any message) shows one button per field, then Send and Cancel. In a group, /update alone answers with the form to fill in and a button that opens the bot in a private chat. The bot answers in Khmer, and /update and /start are added to the bot's command menu
* Student corrections: a correction a student writes in a group in their own words (e.g. "លេខរៀងទី 14 ខុសថ្ងៃខែកំណើត…") is saved too, about the one student of the loaded list whose name it gives. The new values are read only when the message makes them clear; otherwise type them on Student Corrections
* Student corrections: an alert in the bottom-right corner of the screen says who sent a correction and what to change. Click it to check it
* Telegram › Student Corrections…: the corrections waiting, with the student's values now and the new ones. Tick the fields to change, edit the new value if needed, then Update Student writes name_kh, name_en, gender and dob into the Excel file the list was loaded from. Reject… marks it rejected and changes nothing. With Tell the student on Telegram ticked (the default), the bot answers their message with the result. Show updated and rejected lists the requests done already
* Student Corrections: a request with no NPIC-ID (from a group or a chat export) asks for it: type it, then press Enter
* Telegram › Student Corrections (Excel) opens student-corrections.xlsx, every request with the values now and the new ones. Telegram › Copy /update Form for Students copies the instructions and the form to post in your Telegram group
* Telegram messages: Khmer text is put in one Unicode order when it is saved and sent, so a name typed on a phone (e.g. ស + ី + ុ) matches the same name in the student list (ស + ៊ + ី). Accents typed as separate marks and Thai / Lao vowels are joined the same way
* Khmer translations for all of the above

## Admin tool
* Users & Permissions… (Ctrl+Shift+U, sidebar, right-click menu, or Users… in Details): who can sign in to Card Studio on the selected PCs. Add User…, Edit… (full name, role, Disabled, new password, which is also how to reset a forgotten one), Delete, Member Permissions… and a user's own permissions
* Users & Permissions: with several PCs selected, "Apply changes to all N selected PCs" (on by default) makes every change on all of them, by user name. A summary says what happened on each PC
* Every PC keeps at least one active administrator: that one cannot be demoted, disabled or deleted until another user is an Admin
* A PC at the Sign In window shows as Busy ("At the Sign In window") and Users & Permissions still works, so a locked-out user's password can be reset. On a PC with no account yet, adding an Admin makes it show Sign In instead of Create Administrator
* New Signed in column, and Signed in in Details: who is signed in to Card Studio on each PC
* The password is never sent to the PC, only its salted hash

## Change
* Ctrl+P prints the front of the selected students (the tip and the user guide now say so). Ctrl+Shift+P still prints card backs
* The language button is removed from the header. Use Settings & Help › Language or Ctrl+Shift+L
* Group Message Reader: the bot token and the Name after phrases are set in Bot Settings… instead of on the reader page
* Print History: Export CSV…, Delete Selected and Clear History… are shown only to users with Export Print History or Delete Print History. RFID Cards: Copy Card No. needs Copy RFID

## Known issue
* After updating, every PC shows Create Administrator at the first start. Create the administrator there, or add one from Card Studio Admin › Users & Permissions…
* Users are kept per PC and per Windows user: an account made on one PC cannot sign in on another until it is added there too. Use "Apply changes to all N selected PCs" in Card Studio Admin
* A forgotten password can only be reset from Card Studio Admin, while the PC is online
* Card Studio Admin is in English only. What the bot answers students is always in Khmer
* Print History still shows the Windows user who printed, not the Card Studio user
* Card Studio Admin's traffic is signed, not encrypted: someone on the network could record user names and the hash of a new password. Use passwords that are not short or common
* Update Student can change only a list loaded from Excel. For a list from CSV, the web API, Google Sheets or SQL Server it asks to change the student in Card Studio only, until the list is loaded again
* student-corrections.xlsx cannot be written while it is open in Excel. The request is kept and is in the workbook next time
* What a student entered with the /update buttons is kept for 24 hours, and only while Card Studio is open. After that they must send /update again
* A student is told on Telegram only for requests the bot read: not for those from an imported chat export
* Create Topic needs Topics turned on in the group, and the bot must be a group admin with the Manage topics right
* Import Chat Export leaves out messages without text (photos, voice messages, stickers…), as the bot does
* The user guide (F1) does not explain Sign In, users and permissions, or the new Telegram commands yet

---

### v1.0.1.9

Release date: not released yet

This version adds Find Student, a search popup that opens with the / key anywhere in the main window, and word suggestions (Ctrl+Space) in every SQL editor. Saved SQL scripts can now be changed and saved again with Ctrl+S, and the SQL Data Filter bar shows the name of the script in use. The Telegram bot folder is removed from Folders…, and popup windows keep their violet top strip when another window is active.

## Feature
* Find Student (press / in the main window when no text box has the focus): a popup that searches every loaded student by ID, name, faculty or RFID card, as the search above the card does. Each match shows the ID, the English name, then the Khmer name, faculty, level and generation. Students already selected to print are ticked ✓
* Find Student: ↑ ↓, Page Up and Page Down choose a student, Enter or a double-click shows their card, Esc closes. Up to 200 matches are listed: type more of the ID or name to narrow the list
* Find Student: the student chosen is shown on the card page and selected to print, also when the Students or Dashboard view was open. A search or a Gallery pick that hides the student is cleared. When every tray slot is taken, the student takes the place of the one shown now
* Suggest words (Ctrl+Space, or right-click › Suggest words) in the SQL editors of SQL Data Filter…, the PDF Designer's SQL filter, the Student list with RFID filter and SQL Scripts: lists the columns of the data, the keywords (AND, OR, IN, LIKE, BETWEEN, IS NULL, ORDER BY…) and the functions (LEN, UPPER, TRIM, SUBSTRING, ISNULL, IIF…) that fit the word at the cursor, each with a short note on what it does. Inside HasTag('…') it lists the tags
* Suggest words: ↑ ↓ choose, Enter or Tab puts the word in, Esc closes the list. The list follows what is typed and closes when the cursor leaves the word
* SQL filters: ORDER BY FIELD(column, 'a', 'b', …) sorts the students in the order of the list, as in MySQL. FIELD(column) alone uses the list of column IN ( … ) in the filter, so [NPIC-ID] IN ('NPIC26177', 'NPIC26176') ORDER BY FIELD([NPIC-ID]) keeps the students in the order of the IDs. Students not in the list come after the others
* ID list… (Ctrl+Shift+I in the SQL editor): new option "Show the students in the order of this list", which adds ORDER BY FIELD([NPIC-ID])
* SQL filter window: Save (Ctrl+S) saves the changes to the script being edited, without asking for a name. "Editing: name" above the SQL shows which script that is, with "changed, not saved" after a change. New SQL shows "New script (not saved)", and Save then works as Save as…
* SQL filter window: before changes would be lost (closing the window or opening another script), Card Studio asks to save the changes to the script, or to save new SQL as a script. Yes saves, No drops the changes, Cancel stays in the window
* SQL Data Filter bar (under the search in the main window): shows the name of the saved script when the filter is the SQL of a saved script, or the SQL when it is not. The number of students shown and the full SQL are in the tip
* Telegram menu (new, between Report and App): Group Message Reader (Ctrl+Shift+Y), Connect / Disconnect and Open Messages File
* Group Message Reader: shown in the main window in place of the cards, like the Student Dashboard: click Telegram in Cards | Students | Dashboard | Telegram at the right of the greeting, or choose Telegram › Group Message Reader (Ctrl+Shift+Y; again, or Esc, goes back to the cards). New messages keep arriving while another view is shown
* Group Message Reader: reads new text messages and photo / video / document captions from the Telegram groups and supergroups the bot is in, forum topics included, and saves them to messages.json in the Telegram folder of the data folder (one folder per data prefix). The page shows the status, the bot's @username and the saved messages, newest first, with the group, topic and sender. Search with Ctrl+F; double-click or Ctrl+C copies a message
* Group Message Reader: Name column and Copy Name (Ctrl+Shift+C, right-click, or double-click the Name cell) copy the student's name from a message such as "ខ្ញុំឈ្មោះ សៀន ចន្ទ ស្នើសុំធ្វើកាត" → សៀន ចន្ទ. The name is found after the phrases of the Name after row (ខ្ញុំបាទឈ្មោះ, នាងខ្ញុំឈ្មោះ, ខ្ញុំឈ្មោះ, នាងខ្ញុំ, ខ្ញុំបាទ, ឈ្មោះ, my name is): each phrase is a button that copies the name after it in the selected message or removes the phrase; type a new one and press Add, or Reset to get the first list back
* Group Message Reader: an edited message updates its saved record instead of adding a new one. Stickers, joins and leaves, private chats and photos without a caption are not saved
* Group Message Reader: the bot token is checked with Telegram before it is kept, is saved encrypted for this Windows user, and is never written to messages.json, the status line or settings exports. Connect when Card Studio starts reconnects at start-up
* Group Message Reader: when the connection drops it retries after 2, 4, 8, 16, then every 30 seconds. It stops with a clear message when the token is wrong or revoked, or when another program or a webhook is already reading the bot. A damaged messages.json is never overwritten
* Khmer translations for all of the above

## Change
* SQL filter window: Save as… is now Ctrl+Shift+S. Ctrl+S is Save
* Folders…: the Telegram bot folder row is removed, and Use Default is now for the Photo folder only. The setting is no longer saved, and the TelegramBot folder in the app data folder is no longer created. A TelegramBot folder already there is left as it is

## Fix
* Popup windows: the violet strip at the top of the header no longer turns into a pale gray band when another window is active. Windows repainted its own title bar over it

## Known issue
* / opens Find Student only when no text box, editable list or grid cell has the focus. In those, / is typed as usual
* The user guide (F1) does not explain Find Student, Suggest words, ORDER BY FIELD or Save in the SQL filter window yet
* Group Message Reader: only messages sent after the bot joined (with privacy mode off in @BotFather, or as a group admin) can be read; Telegram gives bots no older chat history. One reader per bot token at a time
* The user guide (F1) does not explain the Telegram menu yet

---

### v1.0.1.8

Release date: not released yet

This version adds the card start date and end date to the Student list with RFID export, and StartDate and EndDate to every SQL filter, so students can be chosen by when their card is valid. An empty end date is worked out from the start date and the degree. The export file is now always in English. Scan & Send Photo is removed: its place in the top bar is now Refresh All Data, which loads the student list and photos again.

## Feature
* Student list with RFID (.xlsx)… (Student List and Student Dashboard, Ctrl+Shift+H): two new columns, StartDate and EndDate, after DOB. Dates are shown as 01-Oct-2025. A value that is not a date is copied as it is in the list
* End date from the degree: when a student's end_date is empty or not a date, the end date is the start date + 4 years for បរិញ្ញាបត្របច្ចេកទេស and + 2 years for សញ្ញាបត្រជាន់ខ្ពស់បច្ចេកទេស. For example, start date 01-Oct-2025 gives 01-Oct-2029 (bachelor) or 01-Oct-2027 (higher diploma). An end_date already in the list is kept
* SQL filters: new StartDate and EndDate columns in Data › SQL Data Filter…, in the Student list with RFID filter and in the PDF Designer's SQL filter. They are always dates, so EndDate < '2026-12-31' compares dates even when some values in the list are not dates. EndDate uses the end date from the degree when end_date is empty. IS NULL finds students with no date
* SQL filters: new examples with the date of the day: cards valid today (StartDate <= today AND EndDate >= today), expired cards (EndDate < today) and students with a missing or wrong date (StartDate IS NULL OR EndDate IS NULL)
* Refresh All Data (button in the top bar, Data menu, F5): loads the student list again from where it was loaded last (CSV / Excel file(s), web API, Google Sheets or SQL Server), then reads the photos, print history and student tags again. The selected students and a Gallery pick stay when the students are still in the list
* Khmer translations for all of the above

## Change
* Scan & Send Photo is removed, with its QR code window and phone web page. The Mobile App link no longer answers /upload or upload-only QR codes. Use the Card Studio phone app (Mobile App…), Upload Photos or drag and drop to add photos
* Student list with RFID: the header is always in English, whatever the language of Card Studio: RFID, NPIC-ID, Name(Khmer), Name(English), Gender, DOB, StartDate, EndDate
* Student list with RFID: the sheet is always named Students, and Gender is always Male or Female. A gender that is neither is copied as it is in the list

## Known issue
* Refresh All Data shows a load error from the web API, Google Sheets or SQL Server in the status bar only. A CSV / Excel file that cannot be read shows a message box
* In the Students and Dashboard views, F5 refreshes that view only. Use the Refresh All Data button to load all data again
* The end date from the degree is used only in the Student list with RFID export and the StartDate / EndDate filter columns. The card's expiry line, the student list files and the Dashboard still use end_date as it is in the list
* In the SQL filters, the list's own end_date column is still the value in the list. Use EndDate to get the end date from the degree
* Any degree that contains បរិញ្ញាបត្រ counts as 4 years (also បរិញ្ញាបត្របច្ចេកវិទ្យា), and any that contains ជាន់ខ្ពស់ as 2 years (also ជាន់ខ្ពស់បច្ចេកទេស). Other degrees get no end date when end_date is empty
* The user guide (F1) does not explain the Student list with RFID export or the StartDate and EndDate filter columns yet

---

### v1.0.1.7

Release date: not released yet

This version adds Scan & Send Photo, so a student can send their photo from any phone camera with no app, photo upload from the PC (menu or drag and drop), a Student List view of every loaded student, and Student Tags to label students after their card is printed. It also loads the last student list again at start from any source, and lets RFID Cards find and save a card by tapping it on the reader.

## Feature
* Scan & Send Photo (button in the top bar): a QR code for the student selected in the main window. The student scans it with the normal phone camera, takes or chooses a photo and taps Send to PC. No phone app is needed
* Scan & Send Photo: the window stays open beside the main window, and the QR code changes to the student selected there. Photos that arrive are shown straight away, with how many came in
* Scan & Send Photo: each QR code can only send a photo for its own student, and stops working when the window is closed. Copy the link to send it in a chat if the camera cannot scan the code
* Scan & Send Photo: a photo taken from too far away is zoomed in so the head is the size of an ID photo. The photo as it was sent, and the photo it replaces, are kept in _replaced
* Scan & Send Photo: Clothes… chooses the clothes to put on each photo that arrives, or turns them off
* Upload Photos (Card menu): Photo for Selected Student… (Ctrl+Shift+U) saves a picture file as the selected student's photo, and the card shows it straight away
* Upload Photos: Many Photos… copies many photos named {StudentId}.jpg / .png into the photo folder. Card Studio asks before it copies files not named after a loaded student, and before it replaces photos that are already there
* Upload Photos: Original Photo for Selected Student… replaces the untouched photo in _original that Edit Photo, Remove Background, Add Clothes and Restore Original start from. The card photo is kept, and Card Studio offers to open Edit Photo
* Drag photos from Explorer onto the main window: one photo becomes the photo of the selected student (or of the student it is named after), several photos are saved for the students they are named after. Hold Shift to upload one as the original photo instead
* A photo that is replaced by an upload is kept in _replaced in the photo folder. Files that are not .jpg / .png / .bmp photos, or cannot be read, are skipped and named
* Student List (All Students button in the top bar, or the new Students choice in the Cards | Students | Dashboard switch): every loaded student as a list in the main window, with NPIC-ID, names, sex, date of birth, faculty, degree, generation, fee status, photo, printed and tags
* Student List: search by ID, name, faculty, degree, generation or tag (Ctrl+F), filter by faculty, generation and tag, and sort by any column. Counts show the students, those with a photo, with a printed card and with a tag
* Student List: double-click a student, or press Enter, to see their card. Esc goes back to the cards. F5 reads the photo folder, print history and tags again
* Student List: Export saves the students shown as an Excel workbook (Ctrl+S) with a filter on every column, as a CSV file, or copies them to paste in Excel, Google Sheets or Word
* Student Tags (Data menu, Ctrl+Shift+J): status labels for students after their card is printed. It starts with no tag: type a tag and click Add Tag to make one
* Student Tags: show the printed students (newest first), the loaded students or the tagged students. Select students, then click a tag, or press 1–9, to add it. Click again to remove it. Clear Tags (Del) removes every tag
* Student Tags: right-click a tag to choose its colour or remove it from the list. Double-click a student to select them in the main window. Export saves the tags as a file
* Tag the printed cards: right after printing, Card Studio offers to tag the students whose cards were printed, once per student and session. Untick "Ask after every print" to stop it, or turn it on again in Student Tags
* The Student card in the main window shows the student's tags. Click them to open Student Tags on that student
* Student Gallery: search also finds tags, Show → With a tag / Without a tag, and the student details show the tags
* The tags are kept in student-tags.csv in the workspace data folder, with the date and who changed them, so every PC that shares the workspace sees the same tags. They are in its backups
* Tag List (Student Tags › Tag List…): every tag with its ID, name, description, colour, order and whether it is offered, with how many students carry it and who created and changed it. Type a description, tick or untick Active, choose a colour, or move a tag up or down. Right-click a tag in Student Tags › Edit description… also sets it, and the description shows when the mouse is over the tag
* The tag list is kept in student-tag-list.csv in the workspace data folder (tag_id, tag_name, tag_description, tag_color, sort_order, is_active, created_at, created_by, updated_at, updated_by). It is made from the tag list and colours of earlier versions the first time a tag is changed
* Auto Load Data on Start (Settings & Help, on by default): the student list loaded last is loaded again when Card Studio opens, from the same place: a CSV or Excel file, the files of Load All Students, the web API, SQL Server or a Google Sheet. Turn it off to start with an empty list
* Auto Load: a list from the web API, SQL Server or a Google Sheet is loaded after the window opens, and a problem is shown only in the status bar. Files that are missing are named there
* RFID Cards: a Scan box. Tap a card on the reader to show its row and the student it belongs to
* RFID Cards: to save a new card, choose "Loaded students without a card", select the student and tap the card. Card Studio asks first, and the register row is copied to paste in the sheet
* RFID Cards: Copy Register Row (Ctrl+Shift+C) copies the register row of the selected cards, one line per card. Students not in the loaded list get only their ID, names and gen_no
* Print Back…: "Start printing without messages" sends every tray load straight away, with no printer check and no "Tray load n of m" message. The choice is remembered
* Print Back…: "Cards per tray load" chooses how many slots each tray load uses (1 up to what the tray can take, or as Print setup), and the "50 cards · 2 per load" button sets 50 copies on 2 slots at once (25 tray loads). The choice is remembered
* Print Back…: Copies is now a dropdown. Pick 50 or another common count (1 to 500), or type any number from 1 to 500
* Student Dashboard: Export to Excel… is now an Export menu: Chart numbers (.xlsx)… (Ctrl+S), as before, and Student list with RFID (.xlsx)… (Ctrl+Shift+H)
* Student List and Student Dashboard: Export → Student list with RFID (.xlsx)… (Ctrl+Shift+H) saves the students shown (after the search and filters) as an Excel workbook with RFID, NPIC-ID, Name (Khmer), Name (English), Gender and DOB, with a filter on every column
* Student list with RFID: before saving, a SQL filter chooses which students to export, e.g. RFID IS NOT NULL, RFID IS NULL or RFID IS NOT NULL AND Female = true ORDER BY name_en. The columns of the list, RFID, HasRfid, HasPhoto, Paid, Printed, Male and Female can be used, the number of matching students is shown while typing, and the filter is remembered for next time. Export All… exports every student shown
* Each Student list with RFID export is written to student-export-history.csv in the workspace data folder, with the date, file, number of students and of RFID cards, where it was made, the filters, search and SQL filter, user and PC
* Khmer translations for all of the above

## Change
* The RFID and gen_no boxes switch the keyboard to English while they are in use, so a USB reader types the card number correctly when a Khmer keyboard is active. The keyboard goes back when you leave the box
* Before, only a single CSV or Excel file was loaded again at start. Now the files of Load All Students, the web API, SQL Server and Google Sheets are too
* The main window switch is now Cards | Students | Dashboard (it was Cards | Dashboard)
* Card Studio Admin: the logo and name at the top of the sidebar are redrawn, and only the logo is shown when the sidebar shows icons only

## Known issue
* Scan & Send Photo uses plain HTTP (not encrypted), and the phone must be on the same Wi-Fi as the PC. Anyone who scans the QR code can change that student's photo until the window is closed
* If the phone cannot open the page, press Allow in Firewall on the Mobile App page. If port 8765 is used by another program, choose another port there
* Scan & Send Photo zooms in only when it finds the head. Otherwise the photo is kept as it was sent
* A photo dropped on the main window is saved as it is, without the clothes added to new photos
* A SQL Server list is loaded at start only when Remember password was ticked in Connect SQL Server…
* Student Tags cannot change student-tags.csv while it is open in Excel. Close it in Excel first, then press F5 in Student Tags
* With "Start printing without messages", every tray load is sent to the printer at once and cannot be cancelled from Print Back. Insert each tray when the printer light turns on, and use Print Queue to stop the rest
* The user guide (F1) does not explain Scan & Send Photo, Upload Photos, the Student List, Student Tags, Auto Load Data on Start or the RFID Cards Scan box yet

---

### v1.0.1.6

Release date: not released yet

This version adds Enroll Student, to type in a new student with their photo, a Student Dashboard with charts of the students, and Card Stock, to count the lanyards, holders and cards. It also adds vertical cards to the Card Designer, the generation (gen_no) to the RFID file, and finding a student in Student Groups by File by tapping their RFID card.

## Feature
* Enroll Student… (Data menu, Ctrl+Shift+S): type in a new student with their photo. They are added to the Other Students list (Other Students.xlsx in the Excel folder)
* Enroll Student: Next ID fills in the NPIC-ID after the last one of the workbook. A Khmer or an English name is needed. Dates can be typed as 15-Mar-2007 or 15/03/2007
* Enroll Student: click the photo box or drop a .jpg / .png file on it. The photo is copied into the Photo Folder as {NPIC-ID}, and Card Studio asks before it replaces a photo that is already there
* Enroll Student: faculty, degree, generation, card dates and fee status stay filled in for the next student. Enroll (Enter) saves the student and starts the next one
* Enroll Student: Edit Student… (Ctrl+E) changes the details or photo of a student of Other Students, and Delete… removes one. The photo of a deleted student is kept
* When Other Students.xlsx is the list loaded in the main window, it is read again after enrolling, so the new students can be printed straight away
* Each workspace gets an empty Other Students.xlsx in its Excel folder the first time Card Studio starts there
* Student Dashboard (Report menu, Ctrl+Shift+6, or the new Cards | Dashboard switch beside the greeting): charts of the students in the main window instead of the cards. Esc goes back to the cards
* Dashboard charts: students by faculty and gender, card progress (paid with photo, ready, printed), fee status, degree, generation, age, card validity, student follow-up and students by Excel file
* Dashboard: show the loaded list (after the SQL Data Filter) or All Excel files, and choose a faculty and a generation. Click a bar to show only those students
* Dashboard: Export (Ctrl+S) saves the numbers of every chart as an Excel workbook, one sheet per chart. The charts follow new RFID cards and the ticks of Student Groups by File as they change
* Card Stock… (Report menu, Ctrl+Shift+5): the card lanyards, card holders, blank cards, back-printed cards and finished cards in stock, every change, and the cards the students received
* Card Stock: Add Stock… (Ctrl+N), Print Backs… (Ctrl+B, blank cards become back-printed cards), Stock Count… (Ctrl+K, set an item to the number counted by hand), Lost Stock… (Ctrl+L, damaged or lost) and Delete Change (Del)
* Card Received: ticking Complete in Student Groups by File asks what the student received. A back-printed card and the chosen lanyard and holder are taken out of the stock. Clearing Complete puts them back
* The stock is kept in card-stock.csv in the workspace data folder, and is in its backups
* Card Designer: a design can be Horizontal (84.6 × 54 mm) or Vertical (54 × 84.6 mm). The front and back turn together, and the elements are moved onto the turned card (Ctrl+Z undoes it)
* A vertical design is shown standing in Card Template, Preview & PDF and the PDF Designer, and prints upright whichever way the card lies in the tray
* RFID tab: a gen_no box beside the card number. It is filled from the selected student; type it when the student list has none, and it is kept for the next students without one. gen_no is saved with the card in the RFID file
* RFID tab: after a card is saved, the student's row for the card register sheet is put on the clipboard and shown to copy again. Paste it in Excel or Google Sheets (Ctrl+V), one value per cell
* RFID Cards: show one generation, or only the cards saved in a period (Today, Yesterday, Last 7 days, Last 30 days, This month, Last month, or two days picked on a calendar)
* RFID Cards: group the rows by saved date or by generation. Click a group heading, or press Space on it, to collapse or expand it. Each generation shows how many of its students have no card yet
* Student Groups by File: Find (Ctrl+F) takes an NPIC-ID, or the number of an RFID card tapped on the reader, and opens the student's list with the student selected
* Student Groups by File is now a window of its own, so the main window can come in front of it, for example to save RFID cards while it stays open
* Student Groups: the search also finds RFID card numbers, with or without ":" or "-"
* Student Groups: Copy Student Info copies the details for Telegram, with the Khmer labels in bold, the NPIC-ID in monospace and the phone as a +855 link. Copy Full Info (Ctrl+Shift+C) copies every Excel column, the RFID card, photo, ticks and note
* Student Groups: phone numbers are shown as 012 345 678 or 096 123 4567, and a 0 dropped by Excel is put back
* PDF Designer: {FilterMale} and {FilterFemale} count the male and female students after Data ▾ › Filter and the SQL filter
* PDF Designer: a new ribbon toolbar, with large buttons for Design, Text, Table, Picture, Card and the other tools
* Settings & Help: Dim Behind Popups (on by default). Turn it off to keep the windows behind a popup fully visible. It applies right away
* Khmer translations for all of the above

## Change
* Student Groups: a student can be marked Complete only once Contacted and Photo ready are ticked and the RFID card is saved. The greyed-out box says what is still missing
* The RFID file has a new gen_no column. A Generation or Gen column made in Excel is used instead, and a gen_no typed in Excel is kept when none is given
* Popup windows keep a thin border at the top, like on the other three sides

## Known issue
* Enroll Student cannot change an old .xls workbook, nor one that is open in Excel. Save it as .xlsx, or close it in Excel, first
* When a student is deleted from a sheet with formulas or merged cells, their row is left empty instead of removed
* Other Students.xlsx is made once per workspace: if it is deleted or renamed, it does not come back
* The register row copied on the RFID tab always has "Done" three times, the fee "20,000 R" and "Student Paid". Correct them in the sheet when they differ
* The built-in designs (Classic, Modern, Minimal and Ribbon) are always horizontal. Only Card Designer designs can be vertical
* Students marked Complete before this version are counted as having received a card, a lanyard and a holder
* The user guide (F1) does not explain Enroll Student, the Student Dashboard, Card Stock, vertical cards or the RFID Cards filters yet

---

### v1.0.1.5

Release date: not released yet

This version prints the issue date on each card from the student's start_date, in the Khmer lunar and solar calendars, instead of one fixed date for every card.

## Feature
* Card Text: Issue line 1 and Issue line 2 can use {lunar_date} and {start_date}, filled from each student's start_date
* {lunar_date} is the Khmer lunar date, for example ថ្ងៃចន្ទ ១រោច ខែមិគសិរ ឆ្នាំរោង ឆស័ក ព.ស ២៥៦៨, with the day of the week, the waxing or waning day, the month (including the leap months បឋមាសាឍ and ទុតិយាសាឍ), the animal year, the ស័ក and the Buddhist Era year
* {start_date} is the solar date, for example ថ្ងៃទី៣០ ខែធ្នូ ឆ្នាំ២០២៥
* New defaults: Issue line 1 is "ថ្ងៃចេញប័ណ្ណ {lunar_date}" and Issue line 2 is "រាជធានីភ្នំពេញ {start_date}"
* The words around the tokens can still be changed in Card Text…, and a token can be used on either line
* Works on every card design: Classic, Modern, Minimal, Ribbon and the Issue line fields of Card Designer designs
* Khmer translations for all of the above

## Change
* Issue lines saved as fixed text ("ថ្ងៃចេញប័ណ្ណ …" and "រាជធានីភ្នំពេញ …") are changed to the new defaults the first time Card Studio starts. Lines that already use a token are kept
* A student with no start_date, or one that cannot be read, gets the day the card is printed

## Known issue
* The animal year changes on 14 April and the ស័ក on 16 April every year. A start_date between about 13 and 17 April can show the previous year's names when Khmer New Year falls on other days
* The lunar date is worked out for dates from 1 January 1900
* The user guide (F1) does not explain {lunar_date} and {start_date} yet

---

### v1.0.1.4

Release date: not released yet

This version adds Edit Photo: one page to rotate, straighten, brighten, sharpen and crop a student photo, clean its background and dress it in uploaded clothes such as a suit — fitted automatically, on many photos at once, or on every new photo as it arrives. It also adds Student Groups by File, to contact the students of each Excel file and track them, and PDF Designer cards that repeat for every record.

## Feature
* Edit Photo… (Card menu, Ctrl+R): rotate, straighten, adjust and crop the selected student's photo, and clean its background
* The photo with its crop frame is on the left, the finished result in the middle and the tools on the right. The result follows every change straight away
* Rotate left / right (Ctrl+L / Ctrl+R on the page), flip ↔ and ↕, and Straighten up to 15° either way. The photo zooms in just enough that no empty corner shows
* Adjust: Brightness, Contrast, Saturation, Warmth and Sharpen. Auto Fix makes a dull, dark or washed-out photo clear in one click. Double-click a slider's name to set it back to 0
* Crop: the same frame as Remove Background, kept to the card's photo shape by default. Arrow keys nudge it
* Background: Keep, White, Blue or Transparent, with the Tolerance slider
* Clothes: Upload… a picture of clothes (for example a suit on a white background) to put it over the photo. Remove white background takes the white around it out, with its own Tolerance; untick it for a cut-out PNG
* Drag the clothes on the result to place them, or use Size, Move ↔ and Move ↕
* Uploaded clothes are kept in the Clothes folder of the workspace (%AppData%\NPIC_CARD_APP\Clothes for the default one) and in its backups, so they stay in the list. The clothes last used, with their size and place, are ready for the next student
* Fit to the student automatically: Edit Photo finds the head and neck and sizes and places the clothes to match, again after every change. Moving the clothes by hand turns it off
* Add Clothes to Photos… (Card menu, Ctrl+Shift+A): put the chosen clothes on many photos at once, each fitted to the student, with a preview of the selected student. Background: Keep, White or Blue
* Add Clothes to Photos: tick the students (Tick All / Tick None). Photos edited before are skipped unless "Skip photos that were edited before" is unticked. Each photo keeps its original in _original
* Add the clothes to new photos automatically: every new photo from Google Drive, OneDrive or the phone app gets the clothes, place and background as soon as it arrives
* Save Photo (Ctrl+S) writes {StudentId}.png at full size and keeps the untouched photo in _original, the folder Remove Background uses. Editing again always starts from the original, and Restore Original puts it back
* Reset All undoes every change on the page before it is saved
* Student Gallery: new "Edit Photo… (Ctrl+R)" button for the selected student. Its photo and thumbnail refresh after saving
* User guide (F1): Photos explains Edit Photo and Add Clothes to Photos, Shortcuts lists Ctrl+R, Ctrl+Shift+A and the keys of the Edit Photo page, and Troubleshooting has "A photo is sideways, tilted, too dark or blurry"
* Student Groups by File… (Report menu, Ctrl+Shift+4): every workbook of the Excel folder with its students. Double-click a file, or press Enter, to see its students
* Student Groups: search by ID, name or phone (Ctrl+F), and copy the phone numbers, English names or NPIC-IDs one per line, or all three for each student. The selected rows are copied, or every student shown
* Student Groups: tick Contacted (Space), Photo ready (Ctrl+Space) and Complete (Shift+Space), and write a short note (F2). Right-click for the same commands
* A student can be marked Complete only once Contacted and Photo ready are ticked. A student whose photo is in the photo folder is always Photo ready
* Student Groups: show everyone, or only those contacted / not contacted, with / without a photo, photo ready / not ready, complete / not complete. Counts show how many are contacted, ready and complete
* The ticks and notes are kept in student-contacts.csv in the workspace data folder, with the date and who ticked them, and are in its backups
* PDF Designer: a card with "Repeat for each record" is designed once. Preview (F5) and Export repeat it for every record of Data ▾, to the right and down as many as fit inside the margins, then on new pages
* PDF Designer: "Space between cards (mm)" sets the gap between the repeated cards. "Show back card" prints no back, the back beside each card, or the backs on the next page, mirrored so each lands behind its front when printed on both sides
* PDF Designer: a title, subtitle or other object can be grouped with a repeated card (select them with the card, then Ctrl+G, or "Repeat with the card"). It moves with the card and is printed with every card, its fields showing that card's student. "Add a title above the card" adds one already grouped
* Khmer translations for all of the above

## Change
* The Remove Background window is now titled "Remove Background" (it was "Edit Photo")
* The title bar shows "— Workspace: 2026" (it was "— Prefix: 2026"), in English in both languages

## Known issue
* Edit Photo starts from the original photo, so a background removed earlier with Remove Background must be chosen again there
* Sharpen is applied to the full-size photo, so on large phone photos the saved photo looks a little softer than the preview
* Clothes on a white backdrop with a very light collar may lose part of the collar at a high Tolerance. Keep it low (about 24) for such pictures
* Auto fit finds the head by the plain wall behind the student. On a busy background no head is found and the size and place of Edit Photo are used
* Add Clothes to Photos and new photos cut each photo to the card's photo shape, the same part the card shows
* A new workspace starts with no clothes, even when the card designs come along. Upload them again after switching to it
* The user guide (F1) does not explain Student Groups by File or the repeated cards of the PDF Designer yet

---

### v1.0.1.3

Release date: 2026-12-03

This version replaces the sidebar with a menu bar, prints up to 4 cards per tray load, and adds Data Workspaces, a SQL Data Filter for the whole app, Excel Files, a Student Photo Report, card sheets in Preview & PDF and the PDF Designer, and a fee_status column. The student ID column is now called NPIC-ID, and dates are shown as 29-Nov-2026.

## Feature
* Menu bar: every command is in four menus at the top, Data, Card, Report and App, each with its icon and shortcut
* Data: Find Student, Import Students…, CSV Files…, Excel Files…, SQL Data Filter…, SQL Scripts, Data Workspaces…, Gallery, Print History, RFID Cards, Print Queue
* Card: Photo Folder…, Remove Background…, Card Template…, Card Designer…, Card Text…, Preview & PDF…, PDF Designer…
* Report: Photo Report — All Files… (Ctrl+Shift+1), By File… (Ctrl+Shift+2), By Faculty… (Ctrl+Shift+3)
* App: Mobile App…, Full Screen, Settings & Help…
* Up to 4 cards per tray load: tray slots 3 and 4 are added, with their own X / Y. Print Selected, Print Back and the phone app can use all 4
* Tray page: pick the slot to edit under Position, or click it on the map. Cards per tray load: 1, 2, 3, 4 or Auto (one card per slot that is set up)
* Main window: up to 4 students can be selected, shown as chips ①–④. Empty slots are shown, and Clear removes every student
* Summary line under the greeting, instead of the tiles: students loaded (click: Gallery), "2 selected · 1 tray load(s) · front side", and cards printed today (click: Print History)
* Data Workspaces… (Ctrl+Shift+W): keep separate sets of data on one PC, for example 2025 and 2026. Each prefix has its own settings, student list, photos, CSV and Excel folders, card designs, print history, RFID cards and backups
* New Prefix… starts an empty workspace. Card designs, card text, theme and SQL scripts can come along; students, photos, print history and RFID cards never do
* Switching to a workspace restarts Card Studio in it. The title shows "— Prefix: 2026". The default workspace cannot be deleted, nor the one in use
* Workspaces are kept in %AppData%\NPIC_CARD_APP\Workspaces. The license is shared by all of them
* SQL Data Filter… (Ctrl+Shift+Q): one SQL condition chooses and sorts the students the whole app works with, for example  faculty = 'IT' AND HasPhoto = true ORDER BY name_en
* While it is on, search, Gallery, previews, PDF, RFID and the phone app show only those students. A bar above the card preview shows "SQL data filter: 120 of 850 students", with Edit…, Refresh and Turn off
* The filter is remembered, and is used again for the next student list loaded
* The SQL editor colours the keywords, lists the columns and examples (double-click to insert), and checks the condition while you type
* Extra columns for SQL: HasPhoto, Printed, FrontPrinted, Paid, Male, Female and RowNo (position in the list)
* SQL Scripts: save a condition with Save as… (Ctrl+S), then rename (F2) or delete it. Data › SQL Scripts lists them; a click uses one as the filter
* Each script is a .sql file in the SqlScripts folder, so it can be edited in Notepad, copied or shared
* 19 sample scripts can be added: ready to print, backs to print, missing photo, not fully paid, one faculty, generations 15–17, rows 1 to 50, born in 2004–2006 and more
* SQL script cards (Ctrl+Shift+K): every script as a card with how many students it keeps. Search, pin (☆) to the top, drag to change the order, filter by topic
* Excel Files… (Ctrl+Shift+X): the CSV Files page for Excel workbooks. Check, preview, create from the template (Ctrl+N), add, rename, delete, open in Excel (Ctrl+E) or load
* Excel Files shows the sheets of a workbook and loads the first sheet whose first row has an NPIC-ID column. Old .xls files are marked "Old .xls format"
* CSV Files and Excel Files: Open Other File… (Ctrl+O) loads a file from another folder (USB drive, Downloads…) without copying it
* CSV Files and Excel Files: Show All Students previews every file of the list together, with the file each student is in. Load All Students loads them as one list
* A student whose NPIC-ID is already in an earlier file is loaded once. Files that cannot be loaded are left out and named
* The preview can show every student of a file, not only the first 200
* New column fee_status (Paid / Unpaid, or បានបង់ / មិនទាន់បង់). It is never printed: it is used by the filters and reports. The Excel template has a drop-down list for it
* Student Gallery: Show → Fee paid, Fee not paid, No fee status, and the student details show the fee status
* Student Photo Report (Report menu): fully paid students with and without a photo, read from the workbooks of the Excel folder. All Files, By File (one line per workbook) or By Faculty
* The report shows the photo coverage of each line, the students without a photo, and notes for files that cannot be read, students not fully paid and students in more than one file
* Export to Excel… (Ctrl+S) saves the report as a workbook with a Summary sheet and the students with and without a photo
* Preview & PDF → Sheet Design… (Ctrl+D): design the card sheet. Paper, margins, front and back side by side, back under the front, or double-sided (backs on the next page, mirrored for long- or short-edge flip)
* Sheet Design: cards across (0 = as many as fit), gaps, centring, cut mark length and distance, and a title, subtitle, footer and caption above each card
* Sheet Design texts can use [design] [total] [size] [date] [page] [pages], and captions [id] [name] [name kh] [name en] [no]
* Built-in sheets: Standard (A4), Back under front (A4), Double-sided printing (A4), Most cards per A4 (no text), Standard (Letter). Copy one to change it
* PDF Designer: + Card adds a student ID card at real size. Double-click it to turn it over. It can be rotated (0, 90, 180, 270°), with rounded corners, black and white and a cut line
* A PDF Designer card uses the card design of Card Template…, or always Classic, Modern, Minimal, Ribbon or Custom, and shows the record shown or a chosen student
* PDF Designer: + Card sheet fills the page with cards (2 × 4 on A4), each with its number and name above it and the page number at the bottom. Every record gets a place, page after page
* PDF Designer: Data ▾ › Filter chooses the records by fee, photo, card printed and gender, for example "Fully paid, has a photo, card not printed yet"
* PDF Designer: Data ▾ › SQL filter (WHERE … ORDER BY) chooses and sorts the records of any table with SQL, and can use the saved scripts
* PDF Designer: student counts {CountAll} {CountPaid} {CountNotPaid} {CountPhoto} {CountNoPhoto} {CountReady} {CountPaidNoPhoto} {CountPrinted} {CountNotPrinted} {Gender:Male} {Gender:Female}, and "Add a student count summary"
* Page Design (student list): Students to show, all students or the first N of the choice
* Folders…: Excel folder and Telegram bot folder, each with Change… and Use Default. Defaults: %AppData%\NPIC_CARD_APP\Excel and \TelegramBot
* Khmer translations for all of the above

## Change
* The sidebar is removed. Its commands are in the menu bar
* The student ID column is now NPIC-ID (was student_id). Lists with student_id, StudentId, NPIC_ID or npicId still load
* In SQL Server queries, write the column as [NPIC-ID], e.g.  SELECT code AS [NPIC-ID], …
* The sample CSV and the Excel template have the columns NPIC-ID, name_kh, name_en, gender, dob, faculty, degree, gen_no, start_date, end_date, fee_status
* Import Students… → Excel now opens the Excel Files page, where each workbook is checked and previewed before it is loaded
* Dates are shown as 29-Nov-2026 (and 29-Nov-2026 14:05) on every screen and printed page, whatever the Windows region. Files and logs keep their own format
* The Serial Generator and Card Studio Admin show dates the same way
* Backups belong to a workspace. A backup of the default workspace does not include the other workspaces
* Preview & PDF: the A4 sheet is now made from the chosen Sheet Design

## Known issue
* Card Studio Admin only sees PCs that run v1.0.1.2 or later, and only while Card Studio is open there
* A PC that got Card Studio without the setup has no "Card Studio Admin" firewall rule. Add it by hand (see ADMIN_CARD\README.md)
* If two Windows users run Card Studio on the same PC at the same time, only the first one can be seen by Card Studio Admin
* The ADMIN_CARD Versions page shows the release notes it was built with. Rebuild ADMIN_CARD after each change to this file
* A new workspace starts with no students: import the data again after switching to it
* The fee filters and the Photo Report need a fee_status column. Without it, nobody counts as paid
* The Photo Report reads only the Excel folder, not CSV files or other sources
* Print Selected sends at most 4 students at a time. For a large batch, pick the next ones after each tray load
* Print Back does not add anything to the print history, because the cards belong to no student yet
* The Mobile App link uses plain HTTP (not encrypted). Use it only on a trusted private Wi-Fi, and show the QR code only to staff
* After an RFID card is saved, that student is gone from the list until the next start. To reprint a card first, reload the list with Import Students… (Ctrl+L). Print both sides before saving RFID numbers
* Cards printed in Classic before and after v1.0.0.8 look slightly different
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1 → Overview) lists three menus and leaves out Report. It does not explain Data Workspaces, the SQL Data Filter, SQL Scripts, Excel Files, Sheet Design or the Photo Report yet
* The user guide (F1) does not explain Card Template…, Card Designer…, Backup & Restore…, Preview & PDF…, PDF Designer…, Mobile App… or the administrator's commands yet, and notifications only appear in the shortcut list
* The user guide (F1 → Printing) still says to select students in the list with Ctrl+click or Shift+click, which no longer works
* The user guide (F1) does not mention that a student leaves the list after the RFID card is saved

---

### v1.0.1.2

Release date: 2026-11-04

This version lets the administrator see and manage every Card Studio PC on the network with Card Studio Admin, and gives the student list new column names: student_id, name_kh, name_en, gender, dob, faculty, degree, gen_no, start_date, end_date.

## Feature
* Card Studio Admin link: while Card Studio is open, the administrator's tool (ADMIN_CARD) can find this PC on the local network and show its status
* The status holds the computer name, user, Windows version, Card Studio version, license, Machine ID, students loaded, printer, connected phones, cards printed today and in total, the last print and the PC's clock
* The status never holds the pairing code, the serial or any student data, only counts
* Busy: when a window is open on the PC or a card is printing, the administrator sees the PC as Busy, with the reason
* Message from the administrator: shown in a box and kept under the bell. If a window is open on the PC, it goes only to the bell
* Check for Updates from the administrator: opens Check for Updates on the PC. If the PC is busy, the status bar asks the user to press Ctrl+U
* Install Serial from the administrator: a new serial (license) is saved on the PC, and the title and status bar show the new expiry at once ("License renewed")
* Disconnect Phones from the administrator: makes a new mobile pairing code, so every phone must scan the QR code again. Refused while the Mobile App page is open on the PC
* Each of these shows a notice under the bell. Clicking it opens Check for Updates, License… or the Mobile App page
* Only commands signed with the administrator's key are answered. Anything else gets no reply, so nobody else on the network can see that Card Studio runs there
* A command is refused if its time is more than 10 minutes away from the PC's clock, and each command runs only once
* The setup adds the Windows Firewall rule "Card Studio Admin" (UDP 8766, private and domain networks only), and uninstall removes it
* Student list: new column start_date (the first day the card is valid). It is in the Excel template, the sample CSV, the Student Gallery details, the phone app and the PDF Designer ({start_date})
* Khmer translations for all of the above

## Change
* Student list columns are renamed: StudentId → student_id, NameKh → name_kh, NameEn → name_en, Gender → gender, DateOfBirth → dob, Faculty → faculty, Level → degree, Generation → gen_no, ValidUntil → end_date
* Lists with the old names still load, from Excel, CSV, Google Sheets, web API and SQL Server. Case, "_", "-" and spaces are ignored, so "Student ID" and "studentId" both mean student_id
* Save Excel Template…, New CSV, the CSV Files checks, the import pages, the SQL example query and the user guide (F1) use the new names
* PDF Designer data fields use the new names ({student_id}, {name_kh}, {dob}, {end_date}…). Designs made with {StudentId}, {NameKh}, … {ValidUntil} keep working
* The QrData column is removed. The student QR code now always comes from the QR text in Card Text
* The phone app no longer finds a student by their QrData text. A scan of the student ID, or of a link that contains it, still works
* Machine IDs are worked out by shared code, so Card Studio Admin shows the same Machine ID for a PC it installs Card Studio on

## Admin tool
* New Card Studio Admin (ADMIN_CARD): the administrator's tool for every PC that runs Card Studio. It is for the administrator only and is not part of the setup
* It finds the PCs by itself and lists them as Online, Busy or Offline, with version, license, phones and cards printed today. Offline PCs stay listed
* Tiles show PCs online, phones connected, cards printed today and PCs that need attention. The bell lists new PCs, PCs gone offline, licenses that need attention and the result of each command
* Commands on the selected PCs: Message…, Check for Updates, Install Serial… (checked against that PC's Machine ID first) and Disconnect Phones
* Versions… (Ctrl+Shift+V): every release from this file, how many PCs run each one, and Update All Older PCs
* Network Devices… (Ctrl+Shift+D): scans the network for Windows PCs, and Install Card Studio… installs the setup on them silently, reads their Machine IDs and saves their serials
* Save Preparation Script… makes a script that prepares PCs without a domain for remote install (private and domain networks only)
* PCs behind a router can be added with Addresses… (an address, a range, a network or a computer name). Export CSV… saves the list for Excel
* Commands are signed with Installer\admin-private.key (not in Git). Keep a backup: without it, a new key and a new Card Studio build are needed

## Known issue
* Card Studio Admin only sees PCs that run v1.0.1.2 or later, and only while Card Studio is open there
* A PC that got Card Studio without the setup has no "Card Studio Admin" firewall rule. Add it by hand (see ADMIN_CARD\README.md)
* If two Windows users run Card Studio on the same PC at the same time, only the first one can be seen by Card Studio Admin
* A student list with a QrData column still loads, but that column no longer sets the QR code. It is kept as an extra column, like Phone
* The ADMIN_CARD Versions page shows the release notes it was built with. Rebuild ADMIN_CARD after each change to this file
* Print Selected sends only 1 or 2 students at a time. For a large batch, pick the next two after each tray load
* Print Back does not add anything to the print history, because the cards belong to no student yet
* The Mobile App link uses plain HTTP (not encrypted). Use it only on a trusted private Wi-Fi, and show the QR code only to staff
* After an RFID card is saved, that student is gone from the list until the next start. To reprint a card first, reload the list with Import Students… (Ctrl+L). Print both sides before saving RFID numbers
* PCs that never chose a CSV folder now see the new, empty default CSV folder in CSV Files…, not the folder of their student file. Click Change Folder… to pick it again
* Cards printed in Classic before and after v1.0.0.8 look slightly different
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1) does not explain Card Template…, Card Designer…, Backup & Restore…, Preview & PDF…, PDF Designer…, Mobile App… or the administrator's commands yet, and notifications only appear in the shortcut list
* The user guide (F1 → Printing) still says to select students in the list with Ctrl+click or Shift+click, which no longer works
* The user guide (F1) does not mention that a student leaves the list after the RFID card is saved
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.1.1

Release date: 2026-10-29

This version adds the Mobile App link (a phone connects to Card Studio over Wi-Fi), PDF export and a PDF Designer, Print Back, and a new way to pick students: a search box and the Student Gallery instead of the student table.

## Feature
* Mobile App… (sidebar, or Ctrl+Shift+M): connects the Card Studio phone app (the mobile folder) to this PC over the local Wi-Fi
* Mobile App page: Start / Stop, a pairing QR code, the PC address, Copy Link (paste it in the phone app if the camera cannot scan), and a list of what the phones did
* The phone scans the QR code once to pair. Every request needs the pairing code. New Pairing Code makes the old one stop working (use it if a phone is lost)
* The pairing code is stored encrypted for the Windows user, and is not included when settings are exported
* After 10 wrong codes from one address, that address is refused for a minute
* Allow in Firewall adds a Windows Firewall rule for private and domain networks only, never public Wi-Fi. Windows asks for administrator approval
* The link can start by itself when Card Studio starts. The port is 8765, and can be changed if another program uses it
* The phone can search and browse students, filter by no photo / not printed / no RFID card, and see every column of a student
* The phone can take or replace a student's photo, which is saved into the Photo Folder
* The phone can show a student's card (front or back), find a student by scanning a card QR code or ID, and see the latest printed cards
* The phone can ask Card Studio to print a card side, or the students selected on the PC. The person at the PC still confirms each tray load and inserts the tray
* A phone print is refused if the PC selection changed since the phone showed it, if another window is open on the PC, or if a card is printing
* The status bar shows "● Phone connected: name" while a phone is in touch (checked every 30 seconds). Click it to open the Mobile App page
* Preview & PDF… (sidebar, or Ctrl+Shift+V): shows the card design on paper at real size and exports it as a PDF, with no extra software
* Preview & PDF: students are the current one, the selected ones or every student in the list (a sample student when none is loaded)
* Preview & PDF: "A4 sheet" puts front and back side by side at real size with cut marks. "Card size" gives one card side per page, with the page the size of the card, for print shops
* Preview & PDF: ◀ ▶, Page Up / Page Down or the mouse wheel turn the pages, and Ctrl+S exports
* Preview & PDF → Student list: a table report of the students as a PDF. The standard NPIC list is A4 portrait with 0.5" margins, Times New Roman and Khmer OS Siemreap, the national motto and a title
* Student list → Page Design… (Ctrl+D): paper size (A4, Letter…) and orientation, margins, Latin and Khmer fonts and sizes, the text above and below the table, a heading on every page
* Page Design columns: choose what each shows, its header text, width and alignment, and the header shading. Widths are relative, so one design fits every paper size
* Page Design text can use [total], [total male], [total female], [name] and [date]. A built-in design cannot be changed; copy it into My designs first
* PDF Designer… (sidebar, or Ctrl+Shift+T): design your own PDF page. Write text anywhere (double-click the page), add tables and pictures, and export a PDF
* PDF Designer: drag to move (it snaps to the page centre and to other objects), arrow keys nudge (Shift = 5 mm), Ctrl+D or Alt+drag clones, plus align, distribute, undo / redo and zoom (Ctrl+wheel)
* PDF Designer: tables are edited in a cell grid (paste from Excel works), and column lines are dragged on the page. Long tables continue on the next page
* PDF Designer: A4, A5, Letter or Legal, portrait or landscape, with several pages. Pictures can come from a file or the clipboard
* PDF Designer data fields, filled from the student list: {StudentId} {NameKh} {NameEn} {Gender} {DateOfBirth} {Faculty} {Level} {Generation} {ValidUntil}, any column of the list such as {Phone}, and {No} {Count} {Date} {Page} {Pages}
* PDF Designer formats: {DateOfBirth:KhmerDate}, {StudentId:KhmerDigits}, {NameEn:Upper} and {Gender:KhmerGender}
* PDF Designer: "Repeat for each record" lists every student in a table. Exporting once per record makes one page per student, for certificates and letters
* PDF Designer: the data can come from the main list, the selected students, or any other Excel or CSV table. That table does not need a StudentId column
* PDF Designer: a preview with page navigation shows the design filled with real data. Designs are saved to %AppData%\NPIC_CARD_APP\PdfDesigns
* Print Back… (header, or Ctrl+Shift+P): prints any number of card backs (1 to 500) with no student chosen, tray load by tray load, using both slots when available
* Student Gallery: choose several students with Ctrl / Shift + click, or Ctrl+A for every tile shown. The button reads "Select 2 in List"
* Student Gallery opens with the students already selected in the main window
* Tray page: a mini map of the printer page shows where slot 1 and slot 2 land. Click a slot to edit its X / Y. A slot is amber when it is outside the page or slot 2 sits on slot 1
* Tray page: picture buttons for how the card lies in the tray (Horizontal, turn right 90°, turn left 90°), and a compact choice for cards per tray load
* Khmer translations for all of the above

## Change
* Main window: the student table is gone. Search a student by ID, name or faculty. Typing lists the matches, and a click (or ↓ ↑ and Enter) shows that student's front and back
* Main window: ◀ ▶ (Page Up / Page Down in the search box) step through the students
* Main window: at most 2 students can be selected to print: one card per tray slot, so one tray load. A third is refused until one is removed
* Main window: the selected students appear as chips under the search ("① NPIC25161 · name ✕"). Click a chip to show that student, ✕ removes it, Clear removes both
* Main window: "Select in List" in the Gallery narrows the main window to the chosen students, with a strip "Showing 2 students chosen in the Gallery" and a Show all button (or Esc in the search box)
* Main window: the Student card shows the details of the picked student, for example the date of birth

## Known issue
* Print Selected sends only 1 or 2 students at a time. For a large batch, pick the next two after each tray load
* Print Back does not add anything to the print history, because the cards belong to no student yet
* The Mobile App link uses plain HTTP (not encrypted). Use it only on a trusted private Wi-Fi, and show the QR code only to staff
* After an RFID card is saved, that student is gone from the list until the next start. To reprint a card first, reload the list with Import Students… (Ctrl+L). Print both sides before saving RFID numbers
* PCs that never chose a CSV folder now see the new, empty default CSV folder in CSV Files…, not the folder of their student file. Click Change Folder… to pick it again
* Cards printed in Classic before and after v1.0.0.8 look slightly different
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1) does not explain Card Template…, Card Designer…, Backup & Restore…, Preview & PDF…, PDF Designer… or Mobile App… yet, and notifications only appear in the shortcut list
* The user guide (F1 → Printing) still says to select students in the list with Ctrl+click or Shift+click, which no longer works
* The user guide (F1) does not mention that a student leaves the list after the RFID card is saved
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.1.0

Release date: 2026-10-19

This version adds picture export to 3D View, and removes a student from the list once their RFID card is saved. Card Studio shows this version as 1.0.1 (in Settings > Apps and in Check for Updates).

## Feature
* 3D View: Export image (I) saves a picture of the card as it is shown, with the same angle, zoom and framing
* The picture is made larger than the screen, so the card keeps the detail of the card images
* Three file types: PNG with a transparent background, PNG with a dark background, or JPEG with a dark background. The type used last is remembered
* A transparent PNG is cropped to the card and its shadow, so it can be placed straight into a poster or document
* Export all images (Shift+I): saves the same picture for every student in the list, one file per student (e.g. NPIC24001-3D.png), into one folder
* The batch shows each card as it goes and a progress bar. Esc stops it, and the pictures already saved are kept
* If files with the same names are already in the folder, Card Studio asks before replacing them
* When the batch ends, it says how many pictures were saved, lists any that failed, and offers to open the folder
* After you save one picture, Card Studio offers to open it
* Video and image exports share one progress bar, and the toolbar drops the shortcut keys from the button names when the window is too narrow
* RFID: when a card is saved, the student is removed from the loaded list and the next student is selected, so the next card can be tapped straight away
* The status line says "removed from the list" after each saved card. This also applies when the card was already saved, or replaced
* Khmer translations for all of the above

## Change
* The student is removed only from the list on screen, not from the Excel, CSV, Google Sheet, API or SQL source. A list opened from a file comes back in full the next time Card Studio starts
* After cards are saved, the Total students tile and the Student Gallery show fewer students

## Known issue
* After an RFID card is saved, that student is gone from the list until the next start. To reprint a card first, reload the list with Import Students… (Ctrl+L). Print both sides before saving RFID numbers
* PCs that never chose a CSV folder now see the new, empty default CSV folder in CSV Files…, not the folder of their student file. Click Change Folder… to pick it again
* Cards printed in Classic before and after v1.0.0.8 look slightly different
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1) does not explain Card Template…, Card Designer… or Backup & Restore… yet, and notifications only appear in the shortcut list
* The user guide (F1) does not mention that a student leaves the list after the RFID card is saved
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.9

Release date: 2026-10-19

This version adds Backup & Restore: all Card Studio data can be saved to one file and put back on the same or another PC.

## Feature
* Backup & Restore… (Settings & Help, or Ctrl+Shift+B): saves everything to one .zip file
* A backup holds settings, print history, RFID cards, logos, signatures, card designs, and optionally the student photos (with their _original copies) and the student CSV files
* The RFID file is included even when it is kept outside the app data folder, for example on a network share
* The license is never backed up: each PC keeps its own serial
* Back Up Now (Ctrl+S), Restore (Enter or double-click), Restore From File…, Copy To… (e.g. a USB drive), Show in Explorer, Delete (Del, to the Recycle Bin), Refresh (F5)
* Daily automatic backup when Card Studio starts (on by default). It runs in the background, has no photos, and keeps the last 10
* If the daily backup fails, the status bar says so and it tries again at the next start
* Before a restore, the current data is saved as a "before-restore" backup (the last 5 are kept). Nothing is restored if that safety backup fails
* A restore keeps files added since the backup, then restarts Card Studio
* Backups are kept in %AppData%\NPIC_CARD_APP\Backups
* Default folders: the Photo Folder is %AppData%\NPIC_CARD_APP\Photos and the CSV folder is %AppData%\NPIC_CARD_APP\CSV until you choose others. They are created when missing
* Folders… and CSV Files…: new "Use Default" button to go back to the default folder (files are not moved)
* Folders… lists the Backups folder, and marks the Photo and CSV folders when they are the defaults

## Known issue
* PCs that never chose a CSV folder now see the new, empty default CSV folder in CSV Files…, not the folder of their student file. Click Change Folder… to pick it again
* Cards printed in Classic before and after v1.0.0.8 look slightly different
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1) does not explain Card Template…, Card Designer… or Backup & Restore… yet, and notifications only appear in the shortcut list
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.8

Release date: 2026-10-19

This version redesigns Settings & Help and All Settings, moves the language switch to the top bar, and adjusts the Classic card layout.

## Feature
* Language menu in the top bar: a flag button (🇬🇧 EN ▾ / 🇰🇭 KH ▾) opens a menu with English and Khmer, the language in use ticked. Ctrl+Shift+L still works
* Settings & Help is now a grouped list: Appearance · Settings & files · Printer · Help & system. Use ↑ ↓ to move between rows
* Each Settings & Help row shows its current state on the right: dark mode switch, theme colour swatch, language flag, installed version, and license status (Active / Expires soon / Expired / Not activated)
* New Language row in Settings & Help
* All Settings: a left column with All Settings, Needs attention, and one item per section. Sections with problems show how many in orange
* All Settings: "Needs attention" shows only the settings that have a problem ("Nothing needs attention." when all is fine)
* All Settings: one card per section. Rows that need attention are tinted orange, and rows with a file or folder get an open button
* All Settings: right-click a row to Copy value, Copy setting and value, or Open in Explorer. Ctrl+C copies "Setting: value"
* All Settings: ↑ ↓ Home End move between rows, and Enter or double-click opens a file or folder
* Card Designer: new "Space left (mm)" and "Space right (mm)" for text and fields, to keep empty space around the value
* Card Designer: new "Map" picture (a map pin) in the Image menu

## Change
* Classic card, front: the label column is wider, so the colons line up and the values start 0.6 mm after them
* Classic card, front: "ជំនាន់ទី" (generation) has its own aligned colon
* Classic card, front: the director stamp, signature and name moved a little to the left
* Classic card, back: a map pin is added after the Facebook, Telegram, YouTube and TikTok icons, which are now 3 mm apart
* A Classic design copied into My designs matches these changes, and the social icons and map pin are grouped so they move together
* The sidebar header (logo and app name) stays at the top while the commands below it scroll
* The Language item was removed from the sidebar

## Known issue
* Cards printed in Classic before and after this update look slightly different. Finish a batch before updating
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1) does not explain Card Template… or Card Designer… yet, and notifications only appear in the shortcut list
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.7

Release date: 2026-10-19

This version adds a 3D card preview with video export, a notification bell, a collapsible sidebar, and much stronger Card Designer tools.

## Feature
* 3D View (sidebar, or Shift+F11): the card is shown as a real card (CR80, 0.76 mm thick, rounded corners) that you can turn, flip and zoom
* 3D View controls: drag to turn, double-click or Space to flip, F / B to face front / back, A auto-spin, R reset, mouse wheel or + − to zoom
* In 3D View, ← → (or PageUp / PageDown) move to the previous / next student, Home / End to the first / last. Esc closes
* Export video (V): records the card turning as a 1920 × 1080, 30 fps, 8-second .mp4 file. Esc cancels, and an unfinished file is deleted
* Notification bell: warnings, errors and finished jobs are kept in a list under the bell (Ctrl+Shift+N)
* The bell shows an unread badge, red when there is an unread warning or error
* Click a notification to open the page it is about. The × removes one, and Clear all empties the list
* Sidebar: show icons only or icons with names (Ctrl+\). The choice is remembered. In icon-only mode a tooltip shows each name
* Card Template…: right-click a built-in design (or click "Copy as new design") to copy it into My designs, then edit it in Card Designer or use it as it is
* Card Designer: new shapes, Triangle and Curve, which point Up / Down / Left / Right
* Card Designer: rotate shapes with the rotate knob (Shift = 15° steps, snaps to 0 / 90 / 180 / 270°) or Rotate 90° left / right. Resizing follows the turned shape
* Card Designer: select several elements (Ctrl / Shift + click, drag a box, Ctrl+A) and edit their shared properties at once
* Card Designer: Group (Ctrl+G) and Ungroup (Ctrl+Shift+G). Double-click a grouped element to edit it alone
* Card Designer: Align left / centre / right and top / middle / bottom, distribute with equal gaps, and same width / height as the key element
* Card Designer: "Line up with the card" aligns to the card instead of to each other
* Card Designer: layers move together, and copies are added just above the top selected layer
* System Info: Windows edition and build (Windows 11 is detected correctly), processor, memory and free disk space
* System Info: the card design in use and the number of saved designs, and the web API, Google Sheet and SQL Server sources. Passwords, tokens and keys are never shown
* Khmer translations for all of the above

## Change
* Popups now dim every monitor, not just the one they are on. The dim follows when a monitor is plugged in or removed
* The language switch moved from the sidebar to the top bar: a flag button (EN ▾ / KH ▾) opens a menu with English and Khmer, the language in use ticked
* The sidebar header (logo and app name) stays at the top while the commands below it scroll
* Copy System Info includes the new PC, card design and source details

## Known issue
* Export video needs Windows Media Foundation. Windows N / KN editions need the Media Feature Pack first
* Notifications are kept only until Card Studio is closed
* The user guide (F1) does not explain Card Template… or Card Designer… yet, and notifications only appear in the shortcut list
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.6

Release date: 2026-10-18

This version shows Card Studio in Khmer: every window can be switched between English and Khmer.

## Feature
* Language switch: EN / KH at the bottom of the sidebar, Settings & Help… → Language, or Ctrl+Shift+L
* Switching asks first, saves the choice and restarts the app. Settings are kept, and a student list opened from a file comes back
* Khmer covers every window: main window, import, photos, printing, RFID, history, gallery, settings, activation, Card Template and Card Designer
* Buttons, labels, tabs, list columns, menus, tool tips, search hints and messages are translated
* Card Text and Card Designer property lists show Khmer names and descriptions
* Long Khmer text wraps between words instead of inside a word (uses the Khmer dictionary built into Windows 10 1903 and later)
* Text without a translation stays in English, so nothing breaks
* The user guide (F1) explains the language switch and lists Ctrl+Shift+L

## Change
* The language only changes the app windows. Printed cards are not affected: their text still comes from Card Text and the card design
* The user guide keeps its own English | ខ្មែរ switch

## Known issue
* The user guide (F1) does not explain Card Template… or Card Designer… yet
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.5

Release date: 2026-10-18

This version adds new card designs and a Card Designer to make your own cards.

## Feature
* Card Template… (sidebar): choose the card design used for preview and printing
* 4 built-in designs: Classic (the original NPIC card), Modern (navy header band), Minimal (clean white card, large name) and Ribbon (navy ribbon down the left edge)
* Every design is previewed live with the selected student and the current Card Text, so what you see is what prints
* The photo box is the same size in every design, so photos cropped with Remove Background… fit all of them
* Card Designer… (sidebar): build your own front and back
* Add text, student fields, the photo, QR codes, images and shapes (rectangle, ellipse, line)
* Move and resize elements on a live preview, and edit every detail in the properties panel
* Fonts: Khmer OS Siemreap, Khmer OS Muol, Khmer OS Muol Light, Siemreap, Tacteing (ornament)
* Field formats: as it is, CAPITAL LETTERS, Khmer digits (2025 → ២០២៥) or Khmer date (24/01/2008 → ២៤ មករា ២០០៨)
* Fields can have a label in front, e.g. "អត្តលេខ: NPIC24001"
* Images: Upload image…, drag and drop, or paste a picture with Ctrl+V. Change picture… keeps the element's box
* Layers: bring forward / send backward, bring to front / send to back, lock, snap
* Undo / redo (Ctrl+Z / Ctrl+Y), copy / paste (Ctrl+C / Ctrl+V), duplicate (Ctrl+D), delete (Del)
* Arrow keys move the selected element 0.1 mm (Shift + arrow = 1 mm)
* My designs: create, rename, duplicate, delete, import and export designs
* Save (Ctrl+S) keeps the design. Save & Use also prints with it
* Unsaved changes are never lost: Close or Esc asks first
* Designs are saved to %AppData%\NPIC_CARD_APP\CardDesigns
* Custom fields: every column of the student list is kept (e.g. Phone, BloodType), for all import sources, and can be printed with a Card Designer field
* Slim scroll bars now also on property lists and formatted text (release notes, user guide)

## Change
* Pictures chosen in Card Text and Card Designer are copied to the app data folder, so cards still print if the original file is moved

## Known issue
* The user guide (F1) does not explain Card Template… or Card Designer… yet
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.4

Release date: 2026-10-18

This version makes the sidebar shorter and adds background removal to the Student Gallery.

## Feature
* Student Gallery: new "Remove Background… (Ctrl+B)" button for the selected student
* After removing the background, the gallery refreshes that student's photo and thumbnail straight away
* The button also works when only the kept original photo is left, so it can be restored from the gallery
* Settings & Help: new "Epson Driver Setup…" tile (Ctrl+Shift+E)

## Change
* Sidebar: "Google Sheets" removed. Use Import Students… (Ctrl+L) → Google Sheets, or Ctrl+Shift+G
* Sidebar: "Epson Driver Setup…" removed. Use Settings & Help… → Epson Driver Setup…, the "Driver Setup…" button in Print setup → Printer, or Ctrl+Shift+E
* Settings & Help page is taller, with tiles in 5 rows instead of 4

## Known issue
* The user guide (F1 → Overview) still lists driver setup as a sidebar command
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.3

Release date: 2026-10-18

This version adds license activation (each PC needs a serial number) and installs the card fonts automatically.

## Feature
* License activation: Card Studio asks for a serial number before it opens
* Each PC shows its Machine ID (XXXX-XXXX-XXXX-XXXX). Send it to the administrator, who sends back a serial for that PC
* A serial works only on the PC it was made for, and cannot be edited or forged
* Serials have an expiry date (default 1 year) or never expire
* 30 days before expiry, the window title and status bar say "License expires in N days"
* Settings & Help → License… shows the expiry date and takes a new serial to renew it
* After the expiry date, the activation window opens again until a new serial is entered
* Clock check: if the PC's date is turned back, Card Studio asks for the correct date and time
* System Info shows the license status, expiry date, Machine ID and license file
* The license is saved for all Windows users of the PC (%ProgramData%\NPIC_CARD_APP\license.txt)
* Card fonts are included: Khmer OS Muol, Khmer OS Muol Light, Khmer OS Siemreap, Siemreap, Tacteing
* The setup installs missing card fonts for all users
* If a font is still missing, Card Studio installs it for the current user at start-up (no administrator needed) and restarts once

## Admin tool
* New Serial Generator (Tools\SerialGenerator): paste a Machine ID, pick the expiry date, copy the serial
* Expiry options: a date, 6 months, 1 year, 2 years or never expires
* Every serial made is logged to serials.csv (date, Machine ID, name, expiry, serial)
* Also available as a script: Installer\serial.ps1
* The Serial Generator is for the administrator only and is not part of the setup

## Known issue
* After updating to v1.0.0.3, every PC must be activated before Card Studio opens. Collect the Machine IDs and send the serials before updating
* Reinstalling Windows changes the Machine ID: that PC then needs a new serial
* Keep a backup of Installer\serial-private.key (not in Git). Without it, no new serials can be made
* PCs with a 1.0.2 build will not be offered 1.0.0.3, because 1.0.0.3 is a lower number
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.2

Release date: 2026-10-18

This version makes Check for Updates work with no setup: Card Studio now gets new versions from its GitHub releases.

## Feature
* Check for Updates (Ctrl+U) reads the latest release from GitHub: https://github.com/sannsovichika99/NPIC_CARD_APP/releases
* No update address to enter: the "Update address" box is removed from the Check for Updates page
* The download is verified with the SHA-256 that GitHub publishes for CardStudio-Setup.exe
* Release notes are shown formatted (headings, bold, lists, tables), including Khmer text
* "Check Now" renamed to "Check Again (F5)"
* When the check fails, the page shows what to do: check the internet connection, or download the setup from the releases page
* System Info shows "Updates from" (the releases page) and any new version that is available
* The user guide (F1) explains that updates come from GitHub and need the internet

## Fix
* Four-part versions are shown correctly: update.json, Settings > Apps and the GitHub tag now all show 1.0.0.2 (was 1.0.0)
* build.ps1 accepts 1.2.0 or 1.2.0.1 with -Version
* Removed the unused update address setting (UpdateUrl)

## Known issue
* PCs on v1.0.0.1 with no update address set will not find this version: install v1.0.0.2 by hand once, then later updates arrive by themselves
* PCs with a 1.0.2 build will not be offered 1.0.0.2, because 1.0.0.2 is a lower number
* Help still lists .xls files, but import only accepts .xlsx / .xlsm

---

### v1.0.0.1

Release date: 2026-10-17

Card Studio prints student ID cards for NPIC (National Polytechnic Institute of Cambodia) on an Epson card
printer, and saves the RFID chip number of every card it prints.

## Feature
* Import students from Excel (.xlsx / .xlsm), CSV, Google Sheets, web API or SQL Server
* Save an empty Excel template with the correct columns
* CSV Files manager: check, preview, create, rename, delete or load student CSV files
* Search students by ID, name or faculty
* Find each student's photo by student ID (NPIC24001.jpg)
* Download photos from Google Drive or OneDrive
* Crop photos and remove the background (original photo kept and can be restored)
* Card preview, front and back, at real size (85.6 × 54 mm) in Khmer and English
* QR code, director signature, stamp and logos on the card
* Card Text editor for fixed text, issue date and signature
* Full-screen preview and millimetre grid for checking positions
* 3D card preview: turn, flip and zoom the card (Shift+F11)
* Print front and back, 1 or 2 cards per tray load
* Tray calibration: slot X / Y, test print, card orientation, rotate 180°
* Check Printer and Print Queue before printing
* Epson Driver Setup: paper source, paper type and quality
* Save RFID card numbers from a USB reader (duplicate cards refused)
* RFID Cards list: saved cards and students without a card
* Print History: who, which side, which printer, when
* Student Gallery with photo and print status
* All Settings page with Export / Import
* Folders manager and System Info
* Dark / Light mode and Theme Color
* User guide in English and Khmer (F1)
* Single-file installer with shortcuts and uninstaller
* Check for Updates (Ctrl+U) with SHA-256 check

## Known issue
* Version lowered from 1.0.2.0 to 1.0.0.1: PCs with 1.0.2 will not be offered this update
* update.json and Settings > Apps show 1.0.0 instead of 1.0.0.1
* Help lists .xls files, but import only accepts .xlsx / .xlsm
