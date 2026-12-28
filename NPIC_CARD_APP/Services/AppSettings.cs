using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Serialization;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>How many tray slots one print job (tray load) uses. Saved by name: keep the order (the Tray page picker).</summary>
    public enum SlotMode
    {
        /// <summary>
        /// When 2+ cards are printed: as many per load as slots 1, 2, 3 … in a row are usable (on the page, not on top of
        /// an earlier slot), otherwise slot 1 only.
        /// </summary>
        Auto,
        One,
        Two,
        Three,
        Four
    }

    /// <summary>How the card lies in the tray pocket, seen on the (portrait) page.</summary>
    public enum CardOrientation
    {
        /// <summary>Long side across the page: slot is 85.6 mm wide x 54 mm high.</summary>
        Horizontal,
        /// <summary>Long side down the page, card turned 90° clockwise (card top on the page's right).</summary>
        VerticalRight,
        /// <summary>Long side down the page, card turned 90° counter-clockwise (card top on the page's left).</summary>
        VerticalLeft
    }

    /// <summary>Saved to %AppData%\NPIC_CARD_APP\settings.xml</summary>
    public class AppSettings
    {
        public string PrinterName { get; set; }

        /// <summary>A printer whose name contains one of these words (separated by ;) is a card printer.</summary>
        public string CardPrinterKeywords { get; set; }
        public bool ShowAllPrinters { get; set; }    // false = list card printers only

        /// <summary>Dark colour theme for the app windows (never the printed cards). Read once at start-up.</summary>
        public bool DarkMode { get; set; }
        /// <summary>
        /// Primary (accent) colour of the app windows as "#RRGGBB", chosen with Theme Color…; empty = the default violet.
        /// Never affects the printed cards. Read once at start-up.
        /// </summary>
        public string AccentColor { get; set; }
        /// <summary>
        /// Darken the screen behind a popup while it is open (Settings &amp; Help → Dim Behind Popups). Applies at once, no
        /// restart. Missing in older settings files = on.
        /// </summary>
        public bool DimBehindPopups { get; set; }

        /// <summary>Tabs of the main window hidden with Customize Tabs, by view name ("Telegram;CardCheck"); "" = every tab shows.</summary>
        public string HiddenTabs { get; set; }
        /// <summary>Language of the About &amp; User Guide page: false = English, true = Khmer.</summary>
        public bool HelpKhmer { get; set; }
        /// <summary>
        /// Language of the app windows: "en" (or empty) = English, "km" = Khmer (<see cref="Lang"/>). Never affects the printed
        /// cards. Read once at start-up, like <see cref="DarkMode"/>: switching restarts the app.
        /// </summary>
        public string UiLanguage { get; set; }
        public string DevModeBase64 { get; set; }   // Epson driver settings (Paper Source / Paper Type)
        public string PhotoFolder { get; set; }
        /// <summary>
        /// Old place of the director signature (the removed Signature… button). Only read from older settings files:
        /// <see cref="MigrateSignature"/> moves it to <see cref="Services.CardText.SignaturePath"/>, where Card Text… edits it.
        /// </summary>
        public string SignaturePath { get; set; }

        public string LastCsvPath { get; set; }

        /// <summary>
        /// Load the last student list again when Card Studio starts (Settings &amp; Help → Auto Load Data on Start).
        /// Missing in older settings files = on, as before the option existed.
        /// </summary>
        public bool AutoLoadOnStartup { get; set; }

        /// <summary>
        /// Where the student list loaded last came from, for <see cref="AutoLoadOnStartup"/>: "File" (or empty, older
        /// settings) = <see cref="LastCsvPath"/>, "Files" = <see cref="LastFilePaths"/>, "Api" = <see cref="ApiUrl"/>,
        /// "Sql" = the SQL Server connection, "GoogleSheet" = <see cref="GoogleSheetUrl"/>.
        /// </summary>
        public string LastSource { get; set; }

        /// <summary>The CSV / Excel files of the last Load All Students, in order (when <see cref="LastSource"/> is "Files").</summary>
        [XmlArray("LastFilePaths"), XmlArrayItem("Path")]
        public System.Collections.Generic.List<string> LastFilePaths { get; set; }

        public const string SourceFile = "File", SourceFiles = "Files", SourceApi = "Api", SourceSql = "Sql",
            SourceGoogleSheet = "GoogleSheet";

        /// <summary>Remembers where the list loaded now came from (single file: also set <see cref="LastCsvPath"/>).</summary>
        public void SetLastSource(string source, System.Collections.Generic.IEnumerable<string> files = null)
        {
            LastSource = source;
            LastFilePaths = files == null
                ? new System.Collections.Generic.List<string>()
                : new System.Collections.Generic.List<string>(files);
            if (source != SourceFile) LastCsvPath = "";   // so the next start doesn't reload an older file over this list
        }

        /// <summary>
        /// Data › SQL Data Filter…: the SQL condition (WHERE … ORDER BY …, see <see cref="StudentSqlFilter"/>) that narrows the
        /// loaded student list for the whole app. Kept when the filter is turned off, so it can be turned on again.
        /// </summary>
        public string DataFilterSql { get; set; }

        /// <summary>The SQL data filter is in use (with a non-empty <see cref="DataFilterSql"/>); it stays on after a restart.</summary>
        public bool DataFilterOn { get; set; }

        /// <summary>
        /// "Filter by phone scan" of the SQL Data Filter: a card scanned in the phone app (Scan › Find on PC) narrows the whole
        /// app to that student. Off = the scan opens the Student Dashboard and changes no list.
        /// </summary>
        public bool DataFilterByScan { get; set; }

        /// <summary>
        /// Settings &amp; Help → Global Search by Phone Scan: a card scanned in the phone app (Scan › Check card or Find on PC)
        /// opens Find Student on the PC with that student. Never on together with <see cref="DataFilterByScan"/>.
        /// </summary>
        public bool PhoneScanGlobalSearch { get; set; }

        /// <summary>
        /// Print setup › RFID › Select by phone scan: a card scanned in the phone app (Scan › Check card or Find on PC) selects
        /// its student and puts the cursor in the RFID box. Never on together with <see cref="DataFilterByScan"/> or
        /// <see cref="PhoneScanGlobalSearch"/>.
        /// </summary>
        public bool PhoneScanRfid { get; set; }

        /// <summary>
        /// The <see cref="SqlScriptSamples.Version"/> whose sample scripts were put in the scripts folder (0 = none yet), so
        /// they are installed once and a sample the user deleted does not come back by itself.
        /// </summary>
        public int SqlSamplesVersion { get; set; }

        /// <summary>Folder listed by CSV Files…. Empty (older settings) = <see cref="DefaultCsvFolder"/>, set on load.</summary>
        public string CsvFolder { get; set; }

        /// <summary>Folder listed by Excel Files…. Empty (older settings) = <see cref="DefaultExcelFolder"/>, set on load.</summary>
        public string ExcelFolder { get; set; }

        /// <summary>Web API address for Import API… (remembered between runs).</summary>
        public string ApiUrl { get; set; }

        /// <summary>
        /// API access token, encrypted with Windows DPAPI so only this Windows user on this PC can read it.
        /// Use <see cref="ApiToken"/> to read or change it.
        /// </summary>
        public string ApiTokenProtected { get; set; }

        [XmlIgnore]
        public string ApiToken
        {
            get { return Unprotect(ApiTokenProtected, TokenEntropy); }
            set { ApiTokenProtected = Protect(value, TokenEntropy); }
        }

        private static readonly byte[] TokenEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.ApiToken");

        /// <summary>Google Sheet link for From Google Sheets… (remembered between runs).</summary>
        public string GoogleSheetUrl { get; set; }

        // ---- Google Drive Photos page ----
        /// <summary>Link of the shared Google Drive folder that holds the student photos.</summary>
        public string DriveFolderUrl { get; set; }

        /// <summary>Google API key for the Drive API, DPAPI-encrypted like the API token. Use <see cref="DriveApiKey"/>.</summary>
        public string DriveApiKeyProtected { get; set; }

        [XmlIgnore]
        public string DriveApiKey
        {
            get { return Unprotect(DriveApiKeyProtected, DriveKeyEntropy); }
            set { DriveApiKeyProtected = Protect(value, DriveKeyEntropy); }
        }

        private static readonly byte[] DriveKeyEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.DriveApiKey");

        // ---- Edit Photo: clothes put over the photo (PhotoEditorForm) ----
        /// <summary>File name (in <see cref="ClothesFolder"/>) of the clothes last used on Edit Photo; empty = none.</summary>
        public string PhotoClothes { get; set; }

        /// <summary>Width of the clothes, in % of the photo width. 0 (older settings) = 100.</summary>
        public int PhotoClothesSize { get; set; }

        /// <summary>Move of the clothes from the bottom centre, in % of the photo width / height (+ = right / down).</summary>
        public int PhotoClothesX { get; set; }
        public int PhotoClothesY { get; set; }

        /// <summary>True = keep the white of the clothes picture (it is already a cut-out); false = take the white backdrop out.</summary>
        public bool PhotoClothesKeepWhite { get; set; }

        /// <summary>How far from white a backdrop pixel of the clothes picture may be. 0 (older settings) = the default.</summary>
        public int PhotoClothesTolerance { get; set; }

        /// <summary>True = always the size and place above; false = fit the clothes to each student's head and neck.</summary>
        public bool PhotoClothesFixedPlace { get; set; }

        /// <summary>Add the clothes to every new photo from Google Drive, OneDrive and the phone app (Add Clothes to Photos).</summary>
        public bool PhotoClothesAutoNew { get; set; }

        /// <summary>Background put behind the student by Add Clothes to Photos and on new photos: Keep (empty), White or Blue.</summary>
        public string PhotoClothesBackground { get; set; }

        // ---- OneDrive Photos page ----
        /// <summary>OneDrive folder with the student photos: a share link (online) or a folder synced to this PC.</summary>
        public string OneDriveFolder { get; set; }

        /// <summary>Application (client) ID of the app registration used to sign in to Microsoft (not a secret).</summary>
        public string OneDriveClientId { get; set; }

        /// <summary>Name of the signed-in Microsoft account, for display only.</summary>
        public string OneDriveAccount { get; set; }

        /// <summary>Microsoft sign-in (refresh token), DPAPI-encrypted. Use <see cref="OneDriveRefreshToken"/>.</summary>
        public string OneDriveRefreshTokenProtected { get; set; }

        [XmlIgnore]
        public string OneDriveRefreshToken
        {
            get { return Unprotect(OneDriveRefreshTokenProtected, OneDriveTokenEntropy); }
            set { OneDriveRefreshTokenProtected = Protect(value, OneDriveTokenEntropy); }
        }

        private static readonly byte[] OneDriveTokenEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.OneDriveRefreshToken");

        // ---- SQL Server connection (Connect SQL Server… page) ----
        /// <summary>Server name, e.g. "localhost\SQLEXPRESS" or "192.168.1.10,1433".</summary>
        public string SqlServer { get; set; }
        public string SqlDatabase { get; set; }
        /// <summary>True = Windows Authentication, false = SQL Server login (<see cref="SqlUser"/> + password).</summary>
        public bool SqlWindowsAuth { get; set; }
        public string SqlUser { get; set; }
        public bool SqlEncrypt { get; set; }
        public bool SqlTrustServerCertificate { get; set; }
        /// <summary>Table name (e.g. dbo.Students) or a SELECT query that returns the students.</summary>
        public string SqlQuery { get; set; }

        /// <summary>SQL login password, encrypted with Windows DPAPI like the API token. Use <see cref="SqlPassword"/>.</summary>
        public string SqlPasswordProtected { get; set; }

        [XmlIgnore]
        public string SqlPassword
        {
            get { return Unprotect(SqlPasswordProtected, SqlPasswordEntropy); }
            set { SqlPasswordProtected = Protect(value, SqlPasswordEntropy); }
        }

        /// <summary>
        /// CSV file the RFID card UIDs are saved to after printing (created if missing).
        /// Empty = %AppData%\NPIC_CARD_APP\rfid-cards.csv (see <see cref="RfidCardWriter.FilePath"/>).
        /// </summary>
        public string RfidCsvPath { get; set; }

        // ---- Mobile App page (Card Studio mobile app on the same Wi-Fi) ----
        /// <summary>Start the mobile app link when Card Studio starts (turned on with Start on the Mobile App page).</summary>
        public bool MobileLinkEnabled { get; set; }

        /// <summary>TCP port the mobile app connects to (default 8765).</summary>
        public int MobileLinkPort { get; set; }

        /// <summary>Pairing code the phones must send, DPAPI-encrypted. Use <see cref="MobileLinkToken"/>.</summary>
        public string MobileLinkTokenProtected { get; set; }

        [XmlIgnore]
        public string MobileLinkToken
        {
            get { return Unprotect(MobileLinkTokenProtected, MobileTokenEntropy); }
            set { MobileLinkTokenProtected = Protect(value, MobileTokenEntropy); }
        }

        private static readonly byte[] MobileTokenEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.MobileLinkToken");

        // ---- Team (App › Team…): PCs of the same network that share print history, student tags and RFID cards ----
        /// <summary>"Host" = this PC keeps the team, "Member" = it joined the team of another PC, empty = in no team.</summary>
        public string TeamRole { get; set; }

        /// <summary>Id of the team (a GUID), made with the team.</summary>
        public string TeamId { get; set; }
        public string TeamName { get; set; }

        /// <summary>Id of this PC in the team (a GUID), made when it creates or joins one.</summary>
        public string TeamMemberId { get; set; }

        /// <summary>Address and computer name of the team's host PC, for a Member. The address is found again when it changes.</summary>
        public string TeamHostAddress { get; set; }
        public string TeamHostName { get; set; }

        /// <summary>TCP and UDP port of the team's host (default 8767).</summary>
        public int TeamPort { get; set; }

        /// <summary>The team code, DPAPI-encrypted. Use <see cref="TeamCode"/>.</summary>
        public string TeamCodeProtected { get; set; }

        [XmlIgnore]
        public string TeamCode
        {
            get { return Unprotect(TeamCodeProtected, TeamCodeEntropy); }
            set { TeamCodeProtected = Protect(value, TeamCodeEntropy); }
        }

        private static readonly byte[] TeamCodeEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.TeamCode");

        /// <summary>In no team any more. Also for a copy of the settings that another PC or data workspace will use.</summary>
        public void ClearTeam()
        {
            TeamRole = TeamId = TeamName = TeamMemberId = TeamHostAddress = TeamHostName = TeamCodeProtected = "";
            TeamPort = 0;
        }

        /// <summary>Stays in the team of <paramref name="other"/> (Import Settings… does not change the team of this PC).</summary>
        public void CopyTeamFrom(AppSettings other)
        {
            TeamRole = other.TeamRole;
            TeamId = other.TeamId;
            TeamName = other.TeamName;
            TeamMemberId = other.TeamMemberId;
            TeamHostAddress = other.TeamHostAddress;
            TeamHostName = other.TeamHostName;
            TeamPort = other.TeamPort;
            TeamCodeProtected = other.TeamCodeProtected;
        }

        // ---- Telegram › Group Message Reader ----
        /// <summary>Connect the Telegram group reader when Card Studio starts (turned on by Connect, off by Disconnect).</summary>
        public bool TelegramReaderEnabled { get; set; }

        /// <summary>The folder of the last chat export imported (Telegram → Import Chat Export…), where the Open dialog starts.</summary>
        public string LastTelegramExportFolder { get; set; }

        /// <summary>Telegram bot token, DPAPI-encrypted. Use <see cref="TelegramBotToken"/>.</summary>
        public string TelegramBotTokenProtected { get; set; }

        [XmlIgnore]
        public string TelegramBotToken
        {
            get { return Unprotect(TelegramBotTokenProtected, TelegramTokenEntropy); }
            set { TelegramBotTokenProtected = Protect(value, TelegramTokenEntropy); }
        }

        private static readonly byte[] TelegramTokenEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.TelegramBotToken");

        /// <summary>
        /// Phrases a student's name follows in a group message ("ខ្ញុំបាទឈ្មោះ", "នាងខ្ញុំ"…), one per line: Copy Name of the
        /// Group Message Reader copies the words after them. See <see cref="TelegramNameFinder"/>.
        /// </summary>
        public string TelegramNameMarkers { get; set; }

        /// <summary>
        /// Forum topics Create Topic… made, one per line: "bot id TAB group id TAB topic id TAB name". Telegram cannot list
        /// a group's topics, so a topic made by the bot is found here (and in the saved messages) to post in it again.
        /// </summary>
        public string TelegramCreatedTopics { get; set; }

        /// <summary>Look for a new version (at most once a day) when Card Studio starts.</summary>
        public bool CheckUpdatesOnStartup { get; set; }

        /// <summary>Last time an update check succeeded (local time; MinValue = never).</summary>
        public DateTime LastUpdateCheck { get; set; }

        /// <summary>Version the user chose to skip ("Skip This Version"): the startup check stays quiet about it.</summary>
        public string SkippedUpdateVersion { get; set; }

        /// <summary>
        /// Newest version found by the last successful check ("" = none newer). Kept so the window title can say an update
        /// is available on every start, not only on the days the startup check runs.
        /// </summary>
        public string AvailableUpdateVersion { get; set; }

        // ---- Backup & Restore page ----
        /// <summary>Back up the app data once a day when Card Studio starts (photos not included; the last 10 are kept).</summary>
        public bool AutoBackup { get; set; }

        /// <summary>Last time the daily automatic backup succeeded (local time; MinValue = never).</summary>
        public DateTime LastAutoBackup { get; set; }

        /// <summary>Back Up Now also saves the student photos of the Photo Folder.</summary>
        public bool BackupIncludePhotos { get; set; }

        /// <summary>Back Up Now (and the daily backup) also save the student CSV files of the CSV folder.</summary>
        public bool BackupIncludeCsv { get; set; }

        private static readonly byte[] SqlPasswordEntropy = Encoding.UTF8.GetBytes("NPIC_CARD_APP.SqlPassword");

        private static string Protect(string value, byte[] entropy)
        {
            return string.IsNullOrEmpty(value) ? "" : Convert.ToBase64String(
                ProtectedData.Protect(Encoding.UTF8.GetBytes(value), entropy, DataProtectionScope.CurrentUser));
        }

        private static string Unprotect(string stored, byte[] entropy)
        {
            if (string.IsNullOrEmpty(stored)) return "";
            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(stored), entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception ex) when (ex is CryptographicException || ex is FormatException)
            {
                return "";   // saved by another Windows user / PC: ask again
            }
        }

        /// <summary>Card pockets on the tray: slots 1 … 4 (one card each per tray load).</summary>
        public const int MaxSlots = 4;

        // Card position on the page, in millimetres (calibrate with Test Print).
        public float Slot1X { get; set; }
        public float Slot1Y { get; set; }
        public float Slot2X { get; set; }
        public float Slot2Y { get; set; }
        public float Slot3X { get; set; }
        public float Slot3Y { get; set; }
        public float Slot4X { get; set; }
        public float Slot4Y { get; set; }

        /// <summary>Top-left corner (mm) of slot <paramref name="index"/> (0 = slot 1 … 3 = slot 4).</summary>
        public PointF SlotPosition(int index)
        {
            switch (index)
            {
                case 0: return new PointF(Slot1X, Slot1Y);
                case 1: return new PointF(Slot2X, Slot2Y);
                case 2: return new PointF(Slot3X, Slot3Y);
                case 3: return new PointF(Slot4X, Slot4Y);
                default: throw new ArgumentOutOfRangeException("index");
            }
        }

        /// <summary>
        /// Factory top-left corner (mm) of slot <paramref name="index"/> (0 = slot 1 … 3 = slot 4): the 4-pocket PVC
        /// card tray on an EPSON L8050, A4 portrait. Slots 1 / 2 are the top row (calibrated); 3 / 4 the bottom row,
        /// 126 mm lower (measured from the tray — confirm with Test Print).
        /// </summary>
        public static PointF DefaultSlotPosition(int index)
        {
            switch (index)
            {
                case 0: return new PointF(10f, 40f);
                case 1: return new PointF(85f, 40f);
                case 2: return new PointF(10f, 166f);
                case 3: return new PointF(85f, 166f);
                default: throw new ArgumentOutOfRangeException("index");
            }
        }

        /// <summary>Sets the top-left corner (mm) of slot <paramref name="index"/> (0 = slot 1 … 3 = slot 4).</summary>
        public void SetSlotPosition(int index, float x, float y)
        {
            switch (index)
            {
                case 0: Slot1X = x; Slot1Y = y; break;
                case 1: Slot2X = x; Slot2Y = y; break;
                case 2: Slot3X = x; Slot3Y = y; break;
                case 3: Slot4X = x; Slot4Y = y; break;
                default: throw new ArgumentOutOfRangeException("index");
            }
        }

        /// <summary>Slot <paramref name="index"/> on the page in mm: its X / Y and the card size of the chosen orientation.</summary>
        public RectangleF SlotRect(int index)
        {
            PointF p = SlotPosition(index);
            return new RectangleF(p.X, p.Y, SlotWidthMm, SlotHeightMm);
        }

        /// <summary>Slots a full tray load always uses in a fixed mode (1 … 4), or 0 for Auto.</summary>
        [XmlIgnore]
        public int FixedSlots
        {
            get
            {
                switch (SlotMode)
                {
                    case SlotMode.One: return 1;
                    case SlotMode.Two: return 2;
                    case SlotMode.Three: return 3;
                    case SlotMode.Four: return 4;
                    default: return 0;
                }
            }
        }

        /// <summary>
        /// True when slot 2 is in use (Slot mode Auto or 2 … 4). Still saved so older versions of the app
        /// read the setting; the app itself uses <see cref="SlotMode"/>.
        /// </summary>
        public bool UseTwoSlots { get; set; }

        /// <summary>Saved form of <see cref="SlotMode"/>; empty in settings files from older versions.</summary>
        [XmlElement("SlotMode")]
        public string SlotModeText { get; set; }

        [XmlIgnore]
        public SlotMode SlotMode
        {
            get
            {
                SlotMode mode;
                if (!string.IsNullOrEmpty(SlotModeText) && Enum.TryParse(SlotModeText, out mode)) return mode;
                return UseTwoSlots ? SlotMode.Auto : SlotMode.One;   // settings from before Slot mode existed
            }
            set
            {
                SlotModeText = value.ToString();
                UseTwoSlots = value != SlotMode.One;
            }
        }
        public bool RotateBack180 { get; set; }
        public bool RotateFront180 { get; set; }

        /// <summary>Print Back… sends every tray load straight away: no printer check warning, no "Tray load n of m" message before each load.</summary>
        public bool PrintBackNoPrompt { get; set; }

        /// <summary>Print Back…: cards per tray load (1 … 4), or 0 = as Print setup's Slot mode (Auto: every usable slot).</summary>
        public int PrintBackPerLoad { get; set; }

        /// <summary>
        /// True = no "Tag the printed cards" offer after printing (turned off in that offer, back on in Student Tags).
        /// False (default) = offered once per student and session, right after their card is printed.
        /// </summary>
        public bool NoTagsAfterPrint { get; set; }

        /// <summary>Student Dashboard: a card scanned in Find (or an NPIC-ID typed there) gets <see cref="DashboardScanTag"/> at once.</summary>
        public bool DashboardAutoTag { get; set; }

        /// <summary>The tag the Student Dashboard adds to each student found by a scan ("" = none chosen yet).</summary>
        public string DashboardScanTag { get; set; }

        /// <summary>
        /// Export → Student list with RFID: the SQL filter used last (<c>RFID IS NOT NULL AND Female = true</c>), offered again
        /// next time. "" = none written yet.
        /// </summary>
        public string StudentExportFilter { get; set; }

        /// <summary>Card direction in the tray pocket. The PVC tray holds the card upright (vertical).</summary>
        public CardOrientation CardOrientation { get; set; }

        [XmlIgnore]
        public bool CardVertical { get { return CardOrientation != CardOrientation.Horizontal; } }

        /// <summary>Size of one slot on the page in mm (card size, swapped when the card lies vertical).</summary>
        [XmlIgnore]
        public float SlotWidthMm { get { return CardVertical ? CardRenderer.CardHeightMm : CardRenderer.CardWidthMm; } }

        [XmlIgnore]
        public float SlotHeightMm { get { return CardVertical ? CardRenderer.CardWidthMm : CardRenderer.CardHeightMm; } }

        public CardText CardText { get; set; }

        /// <summary>
        /// Saved form of <see cref="CardTemplate"/>. Kept as text so a template name from a newer version does not make the
        /// whole settings file unreadable; empty = Classic.
        /// </summary>
        [XmlElement("CardTemplate")]
        public string CardTemplateText { get; set; }

        /// <summary>
        /// Id of the Card Designer design printed when <see cref="CardTemplate"/> is Custom (a file in CardDesigns).
        /// Empty or missing = the newest saved design.
        /// </summary>
        public string CustomDesignId { get; set; }

        /// <summary>
        /// Message of Copy Card with Message…, with placeholders ([name kh], [name en], [id], [phone]…) filled for each student.
        /// </summary>
        public string CardMessage { get; set; }

        /// <summary>Copy Card with Message…: take the side right-clicked, or the print side, instead of one chosen by hand.</summary>
        public bool CardMessageAutoSide { get; set; }

        /// <summary>Name after "រៀបចំដោយលោក" on the Student list report (Preview &amp; PDF).</summary>
        public string ListPreparedBy { get; set; }

        /// <summary>Student list designs saved by the user ("My designs"; the built-in ones are in ListDesigns).</summary>
        [XmlArray("ListDesigns"), XmlArrayItem("Design")]
        public System.Collections.Generic.List<ListPageDesign> ListDesigns { get; set; }

        /// <summary>Id of the Student list design in use (ListDesigns.DefaultId = the standard NPIC list).</summary>
        public string ListDesignId { get; set; }

        /// <summary>Card sheet designs saved by the user ("My designs"; the built-in ones are in SheetDesigns).</summary>
        [XmlArray("SheetDesigns"), XmlArrayItem("Design")]
        public System.Collections.Generic.List<SheetPageDesign> SheetDesigns { get; set; }

        /// <summary>Id of the Card sheet design in use (SheetDesigns.DefaultId = the standard A4 sheet).</summary>
        public string SheetDesignId { get; set; }

        /// <summary>PDF Designer: the design opened last (file in %AppData%\NPIC_CARD_APP\PdfDesigns), "" = none.</summary>
        public string PdfDesignId { get; set; }

        /// <summary>Card design used for preview and printing (Card Template…).</summary>
        [XmlIgnore]
        public CardTemplate CardTemplate
        {
            get { return CardTemplates.Parse(CardTemplateText); }
            set { CardTemplateText = value.ToString(); }
        }

        public AppSettings()
        {
            PrinterName = "";
            UiLanguage = "";
            DimBehindPopups = true;
            HiddenTabs = "";
            CardPrinterKeywords = "L8050;L8058;L18050;Card;PVC";
            ShowAllPrinters = false;
            DevModeBase64 = "";
            PhotoFolder = DefaultPhotoFolder;
            SignaturePath = "";
            LastCsvPath = "";
            AutoLoadOnStartup = true;
            LastSource = "";
            LastFilePaths = new System.Collections.Generic.List<string>();
            DataFilterSql = "";
            DataFilterOn = false;
            DataFilterByScan = false;
            PhoneScanGlobalSearch = false;
            PhoneScanRfid = false;
            CsvFolder = DefaultCsvFolder;
            ExcelFolder = DefaultExcelFolder;
            ApiUrl = "";
            ApiTokenProtected = "";
            GoogleSheetUrl = "";
            DriveFolderUrl = "";
            DriveApiKeyProtected = "";
            OneDriveFolder = "";
            OneDriveClientId = "";
            OneDriveAccount = "";
            OneDriveRefreshTokenProtected = "";
            SqlServer = "";
            SqlDatabase = "";
            SqlWindowsAuth = true;
            SqlUser = "";
            SqlPasswordProtected = "";
            SqlEncrypt = false;
            SqlTrustServerCertificate = true;
            SqlQuery = "";
            RfidCsvPath = "";
            DashboardScanTag = "";
            StudentExportFilter = "";
            MobileLinkEnabled = false;
            MobileLinkPort = 8765;
            MobileLinkTokenProtected = "";
            ClearTeam();
            TelegramReaderEnabled = false;
            TelegramBotTokenProtected = "";
            TelegramNameMarkers = TelegramNameFinder.JoinMarkers(TelegramNameFinder.DefaultMarkers);
            TelegramCreatedTopics = "";
            CheckUpdatesOnStartup = true;
            LastUpdateCheck = DateTime.MinValue;
            SkippedUpdateVersion = "";
            AvailableUpdateVersion = "";
            AutoBackup = true;
            LastAutoBackup = DateTime.MinValue;
            BackupIncludePhotos = true;
            BackupIncludeCsv = true;
            for (int i = 0; i < MaxSlots; i++)
            {
                PointF slot = DefaultSlotPosition(i);
                SetSlotPosition(i, slot.X, slot.Y);
            }
            SlotModeText = "";
            CardOrientation = CardOrientation.VerticalRight;
            CardText = new CardText();
            CardTemplateText = "";
            CustomDesignId = "";
            CardMessage = "[name kh]\n[name en]\n[id]";
            ListPreparedBy = "";
            ListDesigns = new System.Collections.Generic.List<ListPageDesign>();
            ListDesignId = NPIC_CARD_APP.Services.ListDesigns.DefaultId;
            SheetDesigns = new System.Collections.Generic.List<SheetPageDesign>();
            SheetDesignId = NPIC_CARD_APP.Services.SheetDesigns.DefaultId;
        }

        public bool IsCardPrinter(string printerName)
        {
            if (string.IsNullOrEmpty(printerName)) return false;
            foreach (string word in (CardPrinterKeywords ?? "").Split(';'))
            {
                string w = word.Trim();
                if (w.Length > 0 && printerName.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// settings.xml of the data workspace in use (<see cref="DataWorkspace"/>): %AppData%\NPIC_CARD_APP\settings.xml for the
        /// default workspace, %AppData%\NPIC_CARD_APP\Workspaces\&lt;prefix&gt;\settings.xml for the others. Every data file of
        /// the app lives next to it.
        /// </summary>
        public static string FilePath
        {
            get { return Path.Combine(DataWorkspace.DataFolder, "settings.xml"); }
        }

        /// <summary>%AppData%\NPIC_CARD_APP\Photos — the Photo Folder until another one is chosen.</summary>
        public static string DefaultPhotoFolder
        {
            get { return Path.Combine(Path.GetDirectoryName(FilePath), "Photos"); }
        }

        /// <summary>%AppData%\NPIC_CARD_APP\CSV — the folder listed by CSV Files… until another one is chosen.</summary>
        public static string DefaultCsvFolder
        {
            get { return Path.Combine(Path.GetDirectoryName(FilePath), "CSV"); }
        }

        /// <summary>%AppData%\NPIC_CARD_APP\Excel — the folder listed by Excel Files… until another one is chosen.</summary>
        public static string DefaultExcelFolder
        {
            get { return Path.Combine(Path.GetDirectoryName(FilePath), "Excel"); }
        }

        /// <summary>%AppData%\NPIC_CARD_APP\Clothes — clothes pictures uploaded on Edit Photo, to put over student photos.</summary>
        public static string ClothesFolder
        {
            get { return Path.Combine(Path.GetDirectoryName(FilePath), "Clothes"); }
        }

        /// <summary>True when <paramref name="folder"/> is <see cref="DefaultPhotoFolder"/> (case and trailing \ ignored).</summary>
        public static bool IsDefaultPhotoFolder(string folder) { return SameFolderPath(folder, DefaultPhotoFolder); }

        /// <summary>True when <paramref name="folder"/> is <see cref="DefaultCsvFolder"/> (case and trailing \ ignored).</summary>
        public static bool IsDefaultCsvFolder(string folder) { return SameFolderPath(folder, DefaultCsvFolder); }

        /// <summary>True when <paramref name="folder"/> is <see cref="DefaultExcelFolder"/> (case and trailing \ ignored).</summary>
        public static bool IsDefaultExcelFolder(string folder) { return SameFolderPath(folder, DefaultExcelFolder); }

        /// <summary>Same folder, ignoring case, spaces around and a trailing \; false when either is empty.</summary>
        public static bool SameFolderPath(string a, string b)
        {
            return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
                string.Equals(a.Trim().TrimEnd('\\'), b.Trim().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// No Photo Folder / CSV folder / Excel folder set (first run, older settings file, imported file) = the default folder
        /// in %AppData%\NPIC_CARD_APP. A default folder is created when missing, so files can go into it straight away.
        /// </summary>
        private void ApplyFolderDefaults()
        {
            if (string.IsNullOrWhiteSpace(PhotoFolder)) PhotoFolder = DefaultPhotoFolder;
            if (string.IsNullOrWhiteSpace(CsvFolder)) CsvFolder = DefaultCsvFolder;
            if (string.IsNullOrWhiteSpace(ExcelFolder)) ExcelFolder = DefaultExcelFolder;
            if (IsDefaultPhotoFolder(PhotoFolder)) TryCreate(PhotoFolder);
            if (IsDefaultCsvFolder(CsvFolder)) TryCreate(CsvFolder);
            if (IsDefaultExcelFolder(ExcelFolder)) TryCreate(ExcelFolder);
        }

        /// <summary>Creates <paramref name="folder"/>; false (no error) when Windows refuses — the Folders page shows it as missing.</summary>
        public static bool TryCreate(string folder)
        {
            try { Directory.CreateDirectory(folder); return true; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return false; }
        }

        public static AppSettings Load()
        {
            AppSettings settings = null;
            try
            {
                if (File.Exists(FilePath))
                {
                    var serializer = new XmlSerializer(typeof(AppSettings));
                    using (FileStream fs = File.OpenRead(FilePath))
                    {
                        settings = (AppSettings)serializer.Deserialize(fs);
                        if (settings.CardText == null) settings.CardText = new CardText();
                        settings.MigrateSignature();
                        settings.CardText.MigrateIssueLines();
                    }
                }
            }
            catch
            {
                settings = null;   // Corrupt settings file: fall back to defaults.
            }
            if (settings == null) settings = new AppSettings { SlotMode = SlotMode.Auto };   // first run
            settings.ApplyFolderDefaults();
            return settings;
        }

        public void Save()
        {
            WriteTo(FilePath, this);
        }

        /// <summary>Copy of settings.xml made just before Import Settings… replaces it.</summary>
        public static string BackupFilePath
        {
            get { return Path.Combine(Path.GetDirectoryName(FilePath), "settings.backup.xml"); }
        }

        /// <summary>
        /// Writes the settings to any file (Export Settings…). The API token, Drive API key, SQL password and OneDrive sign-in are
        /// left out: they are encrypted for this Windows user only, so they would be useless on another PC and should not travel
        /// with the file.
        /// </summary>
        public void ExportTo(string path)
        {
            var copy = (AppSettings)MemberwiseClone();
            copy.ApiTokenProtected = "";
            copy.SqlPasswordProtected = "";
            copy.DriveApiKeyProtected = "";
            copy.OneDriveRefreshTokenProtected = "";
            copy.OneDriveAccount = "";
            copy.MobileLinkTokenProtected = "";   // each PC pairs its own phones
            copy.ClearTeam();                      // and joins a team itself, with the team code
            copy.TelegramBotTokenProtected = "";   // a bot token is a secret: type it again on the other PC
            copy.TelegramReaderEnabled = false;    // only one reader per bot may poll at a time
            // The default folders are under this Windows user's AppData: the PC that imports the file uses its own defaults.
            if (IsDefaultPhotoFolder(copy.PhotoFolder)) copy.PhotoFolder = "";
            if (IsDefaultCsvFolder(copy.CsvFolder)) copy.CsvFolder = "";
            if (IsDefaultExcelFolder(copy.ExcelFolder)) copy.ExcelFolder = "";
            WriteTo(path, copy);
        }

        /// <summary>Reads a settings file for Import Settings…; unlike <see cref="Load"/> it fails loudly.</summary>
        /// <exception cref="InvalidDataException">The file is not a Card Studio settings file.</exception>
        public static AppSettings ReadFile(string path)
        {
            try
            {
                var serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = File.OpenRead(path))
                {
                    var settings = (AppSettings)serializer.Deserialize(fs);
                    if (settings.CardText == null) settings.CardText = new CardText();
                    settings.MigrateSignature();
                    settings.CardText.MigrateIssueLines();
                    settings.ApplyFolderDefaults();
                    return settings;
                }
            }
            catch (InvalidOperationException ex)   // XmlSerializer: not XML, or not <AppSettings>
            {
                throw new InvalidDataException("This is not a Card Studio settings file:\n" + path, ex);
            }
        }

        /// <summary>
        /// Reads a settings file as saved, without filling in the default folders of the workspace in use (they belong to
        /// that file's own workspace). For <see cref="DataWorkspace"/>.
        /// </summary>
        /// <exception cref="InvalidDataException">The file is not a Card Studio settings file.</exception>
        public static AppSettings ReadRaw(string path)
        {
            try
            {
                var serializer = new XmlSerializer(typeof(AppSettings));
                using (FileStream fs = File.OpenRead(path))
                {
                    var settings = (AppSettings)serializer.Deserialize(fs);
                    if (settings.CardText == null) settings.CardText = new CardText();
                    return settings;
                }
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidDataException("This is not a Card Studio settings file:\n" + path, ex);
            }
        }

        /// <summary>Writes settings to any file as they are (for <see cref="DataWorkspace"/>).</summary>
        public static void WriteFile(string path, AppSettings settings)
        {
            WriteTo(path, settings);
        }

        /// <summary>
        /// Takes over every saved value of <paramref name="other"/>, keeping this object (the main window holds on to it).
        /// Copies the properties the XML file stores, so settings added later are copied too.
        /// </summary>
        public void CopyFrom(AppSettings other)
        {
            foreach (PropertyInfo p in typeof(AppSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!p.CanRead || !p.CanWrite || p.IsDefined(typeof(XmlIgnoreAttribute), false)) continue;
                p.SetValue(this, p.GetValue(other));
            }
            if (CardText == null) CardText = new CardText();
        }

        /// <summary>
        /// Settings from before the signature moved to Card Text: a signature chosen with the old Signature… button
        /// becomes <see cref="Services.CardText.SignaturePath"/> (only if Card Text still has the default), then the old value is cleared.
        /// </summary>
        private void MigrateSignature()
        {
            if (string.IsNullOrEmpty(SignaturePath)) return;
            if (CardText.SignaturePath == CardText.DefaultSignaturePath) CardText.SignaturePath = SignaturePath;
            SignaturePath = "";
        }

        private static void WriteTo(string path, AppSettings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var serializer = new XmlSerializer(typeof(AppSettings));
            using (FileStream fs = File.Create(path))
                serializer.Serialize(fs, settings);
        }
    }
}
