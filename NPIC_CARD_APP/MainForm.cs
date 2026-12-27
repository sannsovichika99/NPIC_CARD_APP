using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Printing;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    public partial class MainForm : Form
    {
        // ===================== Theme =====================
        // Lavender dashboard palette — tokens live in UiKit.Theme; these aliases keep the dialogs below short.
        private static readonly Color Accent     = Theme.Accent;
        private static readonly Color AccentSoft = Theme.AccentSoft;
        private static readonly Color AppBack    = Theme.AppBack;
        private static readonly Color Surface    = Theme.Surface;
        private static readonly Color SurfaceAlt = Theme.SurfaceAlt;
        private static readonly Color Border     = Theme.Border;
        private static readonly Color GridLine   = Theme.GridLine;
        private static readonly Color TextMain   = Theme.TextMain;
        private static readonly Color TextMuted  = Theme.TextMuted;
        private static readonly Color Warning    = Theme.Warning;
        private static readonly Color Danger     = Theme.Danger;
        private static readonly Color Success    = Theme.Success;

        private static readonly Font UiFont      = new Font(CardFonts.UI, 9f);
        private static readonly Font SemiFont    = new Font(CardFonts.UI, 9f, FontStyle.Bold);
        private static readonly Font CaptionFont = new Font(CardFonts.UI, 8.25f);
        private static readonly Font SetupFont   = new Font(Theme.Family, 9f);

        private const int FieldLabelWidth = 96;

        private const int MaxSuggestions = 200;   // matches listed under the search box (type more to narrow them down)

        /// <summary>Most students selected at once: one card per tray slot (slots 1 … 4 = one full tray load).</summary>
        private const int MaxSelected = AppSettings.MaxSlots;

        // ===================== State =====================
        private readonly AppSettings _settings;

        /// <summary>Every student of the list loaded last (Excel, CSV, API, Google Sheets, SQL Server).</summary>
        private List<Student> _loaded = new List<Student>();
            
        /// <summary>
        /// The students the whole app works with: <see cref="_loaded"/> narrowed and sorted by the SQL data filter
        /// (<see cref="_dataFilter"/>), or the same list as <see cref="_loaded"/> while that filter is off.
        /// </summary>
        private List<Student> _students = new List<Student>();
        private List<Student> _view = new List<Student>();   // _students filtered by the search box (and the Gallery pick)

        /// <summary>Data › SQL Data Filter…: one SQL condition over the loaded list for every page of the app (saved in the settings).</summary>
        private readonly GlobalDataFilter _dataFilter;
        private Control _dataBar;                              // strip under the search while the SQL data filter (or by phone scan) is on
        private Label _lblDataFilter;
        private Button _btnFilterScripts, _btnFilterEdit, _btnFilterRefresh, _btnFilterOff, _btnScanAll;
        private CheckBox _chkByScan;                           // "Filter by phone scan" on that strip (MainForm.PhoneScan.cs)
        private string _filterNameSql, _filterName;            // saved script whose SQL is the filter (looked up once per SQL)
        private ToolStripMenuItem _miDataFilter;

        /// <summary>Student whose card is previewed; null until one is picked (the preview stays empty until then).</summary>
        private Student _current;

        /// <summary>Students Print Selected sends, in list order: the picked student, or every student chosen in the Gallery.</summary>
        private List<Student> _selection = new List<Student>();

        /// <summary>Students chosen in the Gallery: while set, the list shows only them (null = every student).</summary>
        private HashSet<string> _picked;
        private List<Student> _pickedFrom;   // student list the pick was made in: loading another list ends the pick
        private Control _pickBar;
        private Label _lblPicked;
        private bool _loading;
        private string _source = "";                          // where the list came from: file name, API host or SQL server

        private SearchField _search;
        private TextBox _txtSearch;
        private ListBox _suggest;                            // matching students under the search box
        private Button _btnPrev, _btnNext;
        private Label _lblCount, _lblNoStudent;
        private FlowLayoutPanel _chosenBar;                   // chips of the selected students (at most MaxSelected)
        private Label _lblChosenHint;
        private readonly Label[] _capTitles = new Label[MaxSelected], _capSubs = new Label[MaxSelected];   // under the preview tiles
        private readonly Control[] _capRows = new Control[MaxSelected];                                    // caption row of each tile
        private readonly PillButton[] _capRfid = new PillButton[MaxSelected];   // "Copy RFID": only when the tile's student has a card
        private readonly Label[] _capNoRfid = new Label[MaxSelected];           // red "No RFID card": the tile's student has none
        private readonly PillButton[] _capRemoveBg = new PillButton[MaxSelected];   // "Remove BG": the tile's student's photo
        private readonly PillButton[] _capPaste = new PillButton[MaxSelected];      // "Paste Photo": the copied picture as that photo
        private TableLayoutPanel _studentFacts;
        private readonly Dictionary<string, Label> _factValues = new Dictionary<string, Label>();
        // One student: tile 0 | 1 = front | back. Two or more: one tile per slot (slots 3 | 4 in a second row).
        private readonly PreviewTile[] _tiles = new PreviewTile[MaxSelected];
        private TableLayoutPanel _tileGrid;
        private PillButton _btnGrid;
        private bool _showGrid;                               // mm grid over the front / back previews (screen only)
        private ComboBox _cboPrinter;
        private CheckBox _chkAllPrinters;
        private NumericUpDown _numSlotX, _numSlotY;           // X / Y of the slot picked in _segEditSlot
        private SegmentPicker _segSlots, _segOrientation, _segEditSlot;
        private int _editSlot;                                // slot the X / Y boxes show (0 = slot 1)
        private TrayMap _trayMap;
        private CheckBox _chkRotateBack, _chkRotateFront;
        private Label _lblSlotHint;
        private readonly ToolTip _tip = new ToolTip();
        private PillTabs _sideTabs;
        private Label _lblPage, _lblStatus, _lblStatusDot;
        private Label _lblPhone;                              // "● Phone connected: …" at the right of the status bar
        private Label _sumStudents, _sumSelected, _sumPrinted;   // summary line under the greeting
        private TableLayoutPanel _dashboard;

        // Cards | Students | Dashboard | Telegram | Card Check in the greeting row: the card preview with the student and print
        // setup, the student list, the Student Dashboard, the Telegram Group Message Reader or the cards checked on the phone
        // in the same place (all but the cards are made the first time they are shown).
        private enum MainView { Cards = 0, Students = 1, Dashboard = 2, Telegram = 3, CardCheck = 4 }
        private PillTabs _viewTabs;
        private Panel _bodyHost;
        private Control _cardsBody;
        private StudentListView _listView;
        private StudentDashboardView _dashView;
        private TelegramReaderView _telegramView;
        private CardCheckView _checkView;
        private bool ListShown { get { return _listView != null && _listView.Visible; } }
        private bool DashboardShown { get { return _dashView != null && _dashView.Visible; } }
        private bool TelegramShown { get { return _telegramView != null && _telegramView.Visible; } }
        private bool CheckShown { get { return _checkView != null && _checkView.Visible; } }
        private bool _refreshOnActivate;   // photo folder opened in Explorer: re-read photos when the user comes back

        /// <summary>
        /// A backup was restored: the files on disk are newer than <see cref="_settings"/>, so nothing may save them
        /// again before the restart (closing the window normally saves the settings).
        /// </summary>
        private bool _settingsReplaced;
        // Menu bar across the top of the window (Data | Card | App). Gallery and Print History show a count next to
        // their shortcut: the number of students loaded and the card sides printed today.
        private MenuStrip _menuBar;
        private ToolStripMenuItem _miGallery, _miHistory;
        private readonly List<Image> _menuIcons = new List<Image>();

        // Bell in the header: warnings, errors and finished jobs of this session (fed by SetStatus).
        private readonly NotificationCenter _notices = new NotificationCenter();
        private NotificationBell _bell;
        private ToolStripDropDown _noticePopup;

        // RFID tab of the Print setup card: save the printed card's chip UID to the RFID CSV file
        private PillTabs _setupTabs;
        private TextBox _txtRfid, _txtRfidGen;
        private Button _btnRfidUpload;
        private Label _lblRfidStudent, _lblRfidPrinted, _lblRfidResult, _lblRfidTarget;
        private bool _rfidBusy;
        private CheckBox _chkRfidScan;                       // "Select by phone scan" on that tab (MainForm.PhoneScan.cs)
        private Dictionary<string, DateTime> _lastPrinted =                  // StudentId → last time a side was printed
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        /// <summary>True when Print Selected sends the front side.</summary>
        private bool PrintFront { get { return _sideTabs.SelectedIndex == 0; } }

        public MainForm()
        {
            _settings = AppSettings.Load();
            ModalBackdrop.Enabled = _settings.DimBehindPopups;
            PhotoDresser.CurrentSettings = () => _settings;   // new photos get the clothes when that is turned on
            _dataFilter = new GlobalDataFilter(_settings);
            SqlScriptSamples.InstallOnce(_settings);   // ready-made scripts in Data › SQL Scripts (saved with the settings)
            // First start of this workspace (new install or new data prefix): a built-in "Other Students.xlsx" in the Excel folder.
            ExcelTemplateWriter.EnsureOtherStudents(_settings.ExcelFolder, DataWorkspace.DataFolder);

            UpdateTitle();
            if (Branding.Icon != null) Icon = Branding.Icon;
            StartPosition = FormStartPosition.CenterScreen;
            // Never open larger than the screen (laptops at 125 % scaling only have ~1536 x 824 to work with).
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1380, work.Width), Math.Min(860, work.Height));
            MinimumSize = new Size(Math.Min(1120, work.Width), Math.Min(700, work.Height));
            Font = UiFont;
            BackColor = AppBack;
            ForeColor = TextMain;

            BuildUi();
            Lang.Apply(this);           // Khmer only: labels, buttons, columns and status text, also when they change later
            DarkControls.Apply(this);   // dark mode only; before the handles exist, so restyling recreates nothing
            SlimScroll.Apply(this);     // slim scroll bars on every grid, list and scrolling panel
            EnablePhotoDrop();          // photos dragged from Explorer onto the window (MainForm.PhotoDrop.cs)
            LoadPrinters();
            ApplySettingsToUi();

            AutoLoadFiles();   // last CSV / Excel file(s), when Auto Load Data on Start is on (MainForm.AutoLoad.cs)
            UpdatePageInfo();
            UpdateStudentInfo();
            UpdateStepButtons();
            UpdateCount();
            UpdatePrintedStat();

            string[] missing = AssetStore.MissingFiles();
            if (missing.Length > 0)
                SetStatus("Missing in " + AssetStore.Folder + ": " + string.Join(", ", missing));
            UpdatePreview();
            UpdateSideHighlight();
        }

        /// <summary>Short windows (laptops at 125 % scaling) get a lower header.</summary>
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_dashboard == null || WindowState == FormWindowState.Minimized) return;
            float header = ClientSize.Height < 760 ? 58f : 66f;
            if (_dashboard.RowStyles[0].Height != header) _dashboard.RowStyles[0].Height = header;
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (_refreshOnActivate) UpdatePreview();   // photos may have been added / renamed in Explorer
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            CardFonts.WarnIfMissing(this);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            WarnIfLicenseExpiresSoon();
            CheckForUpdatesQuietly();
            AutoBackupQuietly();
            StartMobileLinkQuietly();
            StartTelegramReaderQuietly();
            StartAdminAgent();
            StartSystemTags();         // rfid / printed / success / today (MainForm.SystemTags.cs)
            AutoLoadOnlineQuietly();   // last list from the web API, SQL Server or Google Sheets
            // First start of a new data prefix: no students yet, so go straight to importing them.
            if (DataWorkspace.ConsumeNewFlag())
            {
                SetStatus(Lang.F("New data prefix \"{0}\" is ready. Import the students to begin.", DataWorkspace.Active));
                BeginInvoke(new Action(ShowImportPage));
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            CancelAutoLoad();
            StopAdminAgent();
            StopSystemTags();
            StopMobileLink();
            StopTelegramReader();
            SaveSettings(false);
            foreach (PreviewTile tile in _tiles) ReplaceImage(tile, null);
            base.OnFormClosing(e);
        }

        // ===================== UI =====================
        //  ┌──────────────────────────────────────────────────────────────────────┐
        //  │ [logo] Card Studio │ Data Card App   bell [EN▾] │ [Front|Back] │ Print │
        //  ├──────────────────────────────────────────────────────────────────────┤
        //  │ Good afternoon, …                                                    │
        //  │ 120 students · 2 selected · 1 tray load · 5 printed today            │
        //  │ ┌ Card preview ──────────────────┐  ┌ Student ───────────────────┐   │
        //  │ │ search + matches  ◀ ▶          │  │ details of the pick        │   │
        //  │ │ front | back                   │  ├ Print setup [Printer|…]────┤   │
        //  │ └────────────────────────────────┘  └────────────────────────────┘   │
        //  │ ● status                                                             │
        //  └──────────────────────────────────────────────────────────────────────┘
        private void BuildUi()
        {
            SuspendLayout();

            var content = new DecorPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 8, 16, 4) };
            content.Controls.Add(BuildDashboard());

            var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = GridLine };

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(content);
            Controls.Add(divider);
            Controls.Add(BuildTopBar());

            ResumeLayout(true);
        }

        /// <summary>
        /// Top bar of the window: logo, name and the three menus on the left; bell, language, print side and the print
        /// buttons on the right, all on one white strip.
        /// </summary>
        private Control BuildTopBar()
        {
            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1,
                BackColor = Surface, Padding = new Padding(10, 8, 16, 8), Margin = new Padding(0)
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.Controls.Add(BuildMenuBar(), 0, 0);
            top.Controls.Add(BuildBarActions(), 1, 0);
            return top;
        }

        /// <summary>
        /// Menu bar: the app logo and name, then every command grouped in three menus. The shortcuts shown next to the
        /// commands are handled by <see cref="ProcessCmdKey"/>, so they work while the menus are closed too.
        /// </summary>
        private MenuStrip BuildMenuBar()
        {
            var bar = _menuBar = new MenuStrip
            {
                Dock = DockStyle.None, AutoSize = true, Stretch = false, Anchor = AnchorStyles.Left,
                BackColor = Surface, ForeColor = TextMain, Font = Theme.Nav, Margin = new Padding(0),
                GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(0, 2, 0, 2),
                Renderer = ThemedMenu.BarRenderer(), ShowItemToolTips = true
            };
            MainMenuStrip = bar;
            bar.Disposed += (s, e) => { foreach (Image icon in _menuIcons) icon.Dispose(); };

            var brand = new ToolStripLabel("Card Studio")
            {
                Font = Theme.Brand, ForeColor = TextMain, Margin = new Padding(0, 0, 14, 0),
                ToolTipText = Lang.T("Card Studio") + " · " + Lang.T("ID Card Printer")
            };
            Image logo = BrandIcon(Branding.Logo);   // null (unreadable resource): the name alone
            if (logo != null)
            {
                brand.Image = logo;
                brand.ImageScaling = ToolStripItemImageScaling.None;
                brand.TextImageRelation = TextImageRelation.ImageBeforeText;
            }
            bar.Items.Add(brand);
            bar.Items.Add(new ToolStripSeparator { Margin = new Padding(0, 0, 8, 0) });

            ToolStripMenuItem data = TopMenu("Data");
            AddCommand(data, "Find Student", Theme.IcoSearch, () => { _txtSearch.Focus(); _txtSearch.SelectAll(); },
                "Ctrl+F", "Find a student, check the card preview and print (Ctrl+F searches)");
            AddCommand(data, "Import Students…", Theme.IcoDownload, ShowImportPage, "Ctrl+L",
                "Load the student list from Excel, CSV, Google Sheets, the web API or SQL Server, or save an Excel template (Ctrl+L)");
            AddCommand(data, "Refresh All Data", Theme.IcoRefresh, RefreshAllData, "F5",
                "Load the student list again from where it was loaded last, and read the photos, print history and student tags again (F5)");
            AddCommand(data, "CSV Files…", Theme.IcoDocument, () => ShowStudentFiles(StudentFileKind.Csv), "Ctrl+Shift+C",
                "Student CSV files in one folder: check, preview, create, rename, delete or load them (Ctrl+Shift+C)");
            AddCommand(data, "Excel Files…", StudentFileKind.Excel.Glyph, () => ShowStudentFiles(StudentFileKind.Excel), "Ctrl+Shift+X",
                "Student Excel workbooks in one folder: check, preview, create from the template, rename, delete or load them (Ctrl+Shift+X)");
            AddCommand(data, "Enroll Student…", Theme.IcoAddPerson, ShowEnrollStudent, "Ctrl+Shift+S",
                "Type in a new student, with their photo: they are added to the Other Students list (Other Students.xlsx " +
                "in the Excel folder) automatically (Ctrl+Shift+S)");
            _miDataFilter = AddCommand(data, "SQL Data Filter…", Theme.IcoDatabase, EditDataFilter, "Ctrl+Shift+Q",
                "Choose the students the whole app works with by a SQL condition, e.g.  faculty = 'IT' AND HasPhoto = true ORDER BY name_en. " +
                "Search, Gallery, previews, PDF, RFID and the phone app then show only them, until it is turned off (Ctrl+Shift+Q)");
            data.DropDownItems.Add(Gate(BuildScriptsMenu(), Permission.ImportData));
            AddCommand(data, "Data Workspaces…", Theme.IcoGroup, ShowWorkspaces, "Ctrl+Shift+W",
                "Add a data prefix (e.g. 2026) with its own students, photos, designs and print history, or switch between them. " +
                "The app restarts in the chosen prefix; a new one starts empty so you import the data again (Ctrl+Shift+W)");
            data.DropDownItems.Add(new ToolStripSeparator());
            _miGallery = AddCommand(data, "Gallery", Theme.IcoPhoto, ShowGallery, "Ctrl+G",
                "Photos and details of every student; shows missing photos and print status (Ctrl+G)");
            _miHistory = AddCommand(data, "Print History", Theme.IcoHistory, ShowPrintHistory, "Ctrl+H",
                "Cards already printed: who, which side, when (Ctrl+H)");
            AddCommand(data, "RFID Cards", Theme.IcoList, ShowRfidList, "Ctrl+Shift+R",
                "Card numbers saved for printed cards, and loaded data who have no card yet (Ctrl+Shift+R)");
            AddCommand(data, "Student Tags", Theme.IcoTag, () => ShowStudentTags(), "Ctrl+Shift+J",
                "Status labels for students after their card is printed (Ctrl+Shift+J)");
            AddCommand(data, "Tag Today's Prints", Theme.IcoTag, () => ShowStudentTags(null, true), null,
                "Student Tags with the students printed today all selected: click a tag, or type a new one");
            AddCommand(data, "Print Queue", Theme.IcoPrint, ShowPrintQueue, null, "See or cancel jobs waiting in Windows");

            ToolStripMenuItem card = TopMenu("Card");
            AddCommand(card, "Photo Folder…", Theme.IcoFolder, ShowPhotoFolderPage, null,
                "Choose or open the folder with photos named {StudentId}.jpg / .png, " +
                "or download photos into it from Google Drive (Ctrl+Shift+D) or OneDrive (Ctrl+Shift+O)");
            card.DropDownItems.Add(Gate(BuildUploadPhotosMenu(), Permission.EditPhotos));
            AddCommand(card, "Remove Background…", Theme.IcoBrush, () => RemovePhotoBackground(), "Ctrl+B",
                "Crop the selected student's photo and remove the wall / screen behind it (Ctrl+B)");
            AddCommand(card, "Edit Photo…", Theme.IcoEdit, EditPhoto, "Ctrl+R",
                "Rotate, straighten, brighten, sharpen and crop the selected student's photo, and clean its background (Ctrl+R)");
            AddCommand(card, "Add Clothes to Photos…", Theme.IcoPeople, ShowClothesBatch, "Ctrl+Shift+A",
                "Put a suit or uniform on many student photos at once, fitted to each student, and on new photos automatically (Ctrl+Shift+A)");
            card.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(card, "Card Template…", Theme.IcoTemplate, ChooseCardTemplate, null,
                "Choose the card design (Classic, Modern, Minimal, Ribbon or your Custom design) with a live preview of front and back");
            AddCommand(card, "Card Designer…", Theme.IcoEdit, ShowCardDesigner, null,
                "Design your own card: place text, student fields, photo, QR codes, images and shapes on the front and back");
            AddCommand(card, "Card Text…", Theme.IcoFont, EditCardText, null,
                "Edit the fixed text printed on the cards and choose the director signature");
            card.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(card, "Preview & PDF…", Theme.IcoDocument, ShowDesignPreview, "Ctrl+Shift+V",
                "Preview the card design on paper at real size and export it as a PDF (Ctrl+Shift+V)");
            AddCommand(card, "Copy Card Image", Theme.IcoCopy, () => CopyCardImage(PreviewSide.Both), "Ctrl+Alt+C",
                "Copy the selected student's card, front and back side by side, as a picture to paste into Telegram, Word… " +
                "(Ctrl+Alt+C). Right-click a preview to copy one side.");
            AddCommand(card, "Copy Card with Message…", Theme.IcoCopy, () => ShowCardMessage(), "Ctrl+Alt+M",
                "Copy the selected student's card as a picture together with a message (name, NPIC-ID…) that you write once (Ctrl+Alt+M)");
            AddCommand(card, "PDF Designer…", Theme.IcoEdit, ShowPdfDesigner, "Ctrl+Shift+T",
                "Design your own PDF page: write text anywhere, add tables and pictures, move and clone them (Ctrl+Shift+T)");

            // Report: fully paid students with / without a photo, read from the workbooks of the Excel Files folder.
            ToolStripMenuItem report = TopMenu("Report");
            AddCommand(report, "Student Dashboard", Theme.IcoChart, ShowStudentDashboard, "Ctrl+Shift+6",
                "Show charts of the students in the main window instead of the cards: by faculty, gender, degree, generation and age, fee status, photos, printed cards and card validity (Ctrl+Shift+6)");
            AddCommand(report, "Card Check", Theme.IcoPhone, ShowCardCheck, "Ctrl+Shift+7",
                "Show the cards checked with the phone app (QR code, RFID or NPIC-ID) as they are scanned: valid, expired, lost or unknown (Ctrl+Shift+7)");
            report.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(report, "Photo Report — All Files…", Theme.IcoReport, () => ShowStudentReport(StudentReportMode.AllFiles),
                "Ctrl+Shift+1", "Fully paid students with and without a photo, over every Excel file together (Ctrl+Shift+1)");
            AddCommand(report, "Photo Report — By File…", StudentFileKind.Excel.Glyph, () => ShowStudentReport(StudentReportMode.ByFile),
                "Ctrl+Shift+2", "Fully paid students with and without a photo, one line per Excel file (Ctrl+Shift+2)");
            AddCommand(report, "Photo Report — By Faculty…", Theme.IcoGroup, () => ShowStudentReport(StudentReportMode.ByFaculty),
                "Ctrl+Shift+3", "Fully paid students with and without a photo, one line per faculty (Ctrl+Shift+3)");
            report.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(report, "Student Groups by File…", Theme.IcoGroup, ShowStudentGroups, "Ctrl+Shift+4",
                "The students of each Excel file, with buttons to copy their phone, English name or NPIC-ID (Ctrl+Shift+4)");
            AddCommand(report, "Card Stock…", Theme.IcoList, ShowCardStock, "Ctrl+Shift+5",
                "Card lanyards, card holders, blank and back-printed cards in stock, and the cards the students received (Ctrl+Shift+5)");

            ToolStripMenuItem app = TopMenu("App");
            AddCommand(app, "Mobile App…", Theme.IcoPhone, ShowMobileLink, "Ctrl+Shift+M",
                "Connect the Card Studio phone app over Wi-Fi: browse data, take student photos, check printed cards (Ctrl+Shift+M)");
            AddCommand(app, "Full Screen", Theme.IcoFullScreen, () => ShowFullScreen(PreviewSide.Both), "F11",
                "Full-screen card preview (F11)");
            app.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(app, "Settings & Help…", Theme.IcoSettings, ShowSettingsHub, null,
                Lang.F("{0}, Theme Color, Language (Ctrl+Shift+L), Folders (Ctrl+Shift+F), All Settings (Ctrl+,), " +
                "Epson Driver Setup (Ctrl+Shift+E), System Info (Ctrl+Shift+I), Check for Updates (Ctrl+U) and Help & About (F1) " +
                "in one page", Lang.T(Theme.Dark ? "Light Mode" : "Dark Mode")));
            AddAccountCommands(app);   // Change Password…, Sign Out (MainForm.Roles.cs)

            bar.Items.Add(data);
            bar.Items.Add(card);
            bar.Items.Add(report);
            bar.Items.Add(BuildTelegramMenu());   // its commands are gated one by one: reader, or bot & corrections
            bar.Items.Add(app);
            TidyMenus(bar);   // separators and menus left empty by the commands this user may not use
            return bar;
        }

        /// <summary>Top-level menu of the menu bar, its drop-down in the app's colours with room for the icons.</summary>
        private static ToolStripMenuItem TopMenu(string text)
        {
            ToolStripMenuItem menu = ThemedMenu.SubMenu(text);
            menu.Padding = new Padding(12, 6, 12, 6);
            menu.Margin = new Padding(0, 0, 2, 0);
            var drop = (ToolStripDropDownMenu)menu.DropDown;
            drop.ShowImageMargin = true;
            drop.ShowItemToolTips = true;
            drop.Renderer = ThemedMenu.BarRenderer();
            drop.Padding = new Padding(2, 6, 2, 6);
            return menu;
        }

        /// <summary>
        /// One command of a menu: icon, name, its shortcut on the right (display only, <see cref="ProcessCmdKey"/> runs it)
        /// and the longer description as tooltip.
        /// </summary>
        private ToolStripMenuItem AddCommand(ToolStripMenuItem menu, string text, string glyph, Action action, string shortcut,
                                             string tooltip)
        {
            ToolStripMenuItem item = ThemedMenu.Item(text, action);
            GateCommand(item, text);   // left out when the signed-in user may not use it (MainForm.Roles.cs)
            item.Tag = shortcut;
            item.ShortcutKeyDisplayString = shortcut;
            item.ToolTipText = tooltip;
            item.Padding = new Padding(0, 3, 0, 3);
            Image icon = MenuIcon(glyph);
            if (icon != null)
            {
                item.Image = icon;
                item.ImageScaling = ToolStripItemImageScaling.None;
            }
            menu.DropDownItems.Add(item);
            return item;
        }

        /// <summary>Count shown before the shortcut of a menu command ("120   Ctrl+G"); null = the shortcut alone.</summary>
        private static void SetMenuBadge(ToolStripMenuItem item, string badge)
        {
            var shortcut = item.Tag as string;
            item.ShortcutKeyDisplayString = string.IsNullOrEmpty(badge) ? shortcut
                : string.IsNullOrEmpty(shortcut) ? badge : badge + "    " + shortcut;
        }

        /// <summary>Line icon of the menus, drawn once at the screen's scale; null when Windows has no icon font.</summary>
        private Image MenuIcon(string glyph)
        {
            if (Theme.IconFamily == null || string.IsNullOrEmpty(glyph)) return null;
            int size = (int)Math.Round(16 * DeviceDpi / 96f);
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
                Theme.DrawIcon(g, glyph, size * 0.9f, Theme.TextSoft, new RectangleF(0, 0, size, size));
            _menuIcons.Add(bmp);
            return bmp;
        }

        /// <summary>The app logo as a small rounded white tile for the menu bar (its navy line art needs a light tile).</summary>
        private Image BrandIcon(Image logo)
        {
            if (logo == null) return null;
            int size = (int)Math.Round(24 * DeviceDpi / 96f);
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Theme.HighQuality(g);
                var tile = new RectangleF(0.5f, 0.5f, size - 1f, size - 1f);
                using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(tile, size / 4f))
                {
                    using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(Theme.Dark ? 0 : 60, Theme.BrandBlue))) g.DrawPath(pen, p);
                }
                RectangleF inner = tile;
                inner.Inflate(-2, -2);
                float scale = Math.Min(inner.Width / logo.Width, inner.Height / logo.Height);
                float w = logo.Width * scale, h = logo.Height * scale;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, inner.X + (inner.Width - w) / 2, inner.Y + (inner.Height - h) / 2, w, h);
            }
            _menuIcons.Add(bmp);
            return bmp;
        }

        /// <summary>
        /// Content area: greeting row (with the one-line summary), preview | student + print setup cards, status line.
        /// The cards get all the height between the header and the status line.
        /// </summary>
        private Control BuildDashboard()
        {
            var grid = _dashboard = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent, Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 66f));    // greeting + summary | print actions
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));    // preview | student + printer
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26f));    // status line
            grid.Controls.Add(BuildHeader(), 0, 0);
            _bodyHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
            _cardsBody = BuildBody();
            _bodyHost.Controls.Add(_cardsBody);
            grid.Controls.Add(_bodyHost, 0, 1);
            grid.Controls.Add(BuildStatusBar(), 0, 2);
            return grid;
        }

        /// <summary>The signed-in user chip and the summary line (the print side and print buttons are in the menu bar).</summary>
        private Control BuildHeader()
        {
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, BackColor = Color.Transparent,
                Padding = new Padding(Theme.ShadowPad, 0, Theme.ShadowPad, 0), Margin = new Padding(0)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var titles = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false,
                Anchor = AnchorStyles.Left, BackColor = Color.Transparent, Margin = new Padding(0)
            };
            // Who is signed in ("👤 Name · Admin"; click: Change Password…, Sign Out), where the greeting was.
            Control chip = BuildUserChip();
            chip.Margin = new Padding(0);
            chip.Font = Theme.Greeting;   // as big as the greeting was
            ((PillButton)chip).GlyphSize = 24f;
            ((PillButton)chip).InkColor = TextMain;   // name and icon dark, like the greeting
            titles.Controls.Add(chip);
            titles.Controls.Add(BuildSummary());

            header.Controls.Add(titles, 0, 0);

            // Cards | Students | Dashboard | Telegram | Card Check: what the space under the header shows.
            header.ColumnCount = 2;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _viewTabs = new PillTabs("Cards", "Students", "Dashboard", "Telegram", "Card Check") { Margin = new Padding(0) };
            _tip.SetTip(_viewTabs, "Cards: the card preview, the student and the print setup  ·  Students: every loaded student as a list  ·  " +
                                   "Dashboard: charts of the students (Ctrl+Shift+6)  ·  Telegram: the group messages read by your bot (Ctrl+Shift+Y)  ·  " +
                                   "Card Check: the cards checked with the phone app (Ctrl+Shift+7)");
            _viewTabs.SelectedIndexChanged += (s, e) =>
            {
                var view = (MainView)Math.Max(0, _viewTabs.SelectedIndex);
                // Dashboard / Telegram without the permission: back to the tab of the view still shown.
                if (!AllowView(view)) { _viewTabs.SelectedIndex = (int)CurrentView; return; }
                ShowView(view);
            };
            var track = new RoundTrack { Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            track.Controls.Add(_viewTabs);
            header.Controls.Add(track, 1, 0);
            return header;
        }

        /// <summary>
        /// Right side of the menu bar: notifications bell, the print side (Front | Back on a soft track),
        /// then Print Back… and Print Selected, all centred vertically in the bar.
        /// </summary>
        private Control BuildBarActions()
        {
            var actions = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                Anchor = AnchorStyles.Right, BackColor = Color.Transparent, Margin = new Padding(0)
            };

            var all = (PillButton)MakeButton("All Students", PillKind.Secondary, (s, e) => ShowStudentList(),
                "Show every loaded student as a list in the main window: search, sort, filter and export to Excel. " +
                "Double-click a student to see their card; click again, or press Esc, to go back to the cards");
            all.Glyph = Theme.IcoPeople;
            all.ShowText = false;   // icon only, like Refresh All Data: the caption stays its accessible name
            all.Padding = new Padding(7, 0, 7, 0);
            all.MinimumSize = new Size(36, 36);
            all.Margin = new Padding(0, 0, 4, 0);
            actions.Controls.Add(GateControl(all, Permission.StudentList));   // MainForm.Roles.cs

            _btnRefreshAll = (PillButton)MakeButton("Refresh All Data", PillKind.Secondary, (s, e) => RefreshAllData(),
                "Refresh All Data (F5): load the student list again from where it was loaded last (file, web API, Google Sheets " +
                "or SQL Server), and read the photos, print history and student tags again. The selected students stay selected");
            _btnRefreshAll.Glyph = Theme.IcoRefresh;
            _btnRefreshAll.ShowText = false;   // icon only: the caption stays its accessible name, and shows without an icon font
            _btnRefreshAll.Padding = new Padding(7, 0, 7, 0);
            _btnRefreshAll.MinimumSize = new Size(36, 36);
            actions.Controls.Add(_btnRefreshAll);
            actions.Controls.Add(BarDivider());

            _bell = new NotificationBell { Margin = new Padding(0, 0, 2, 0) };
            _bell.Click += (s, e) => ShowNotifications();
            _tip.SetTip(_bell, "Notifications: warnings, errors and finished jobs (Ctrl+Shift+N)");
            _notices.Changed += (s, e) =>
            {
                _bell.UnreadCount = _notices.UnreadCount;
                _bell.Alert = _notices.HasUnreadAlert;
            };
            _notices.Added += n => { if (n.Kind >= NoticeKind.Warning) _bell.Ring(); };
            actions.Controls.Add(_bell);

            int printGroup = actions.Controls.Count;   // divider, print side and the print buttons: hidden without Print Cards
            actions.Controls.Add(BarDivider());

            actions.Controls.Add(new Label
            {
                Text = "Print side", Font = Theme.Small, ForeColor = TextMuted, AutoSize = true,
                BackColor = Color.Transparent, Margin = new Padding(0, 12, 6, 0)
            });
            _sideTabs = new PillTabs("Front", "Back") { Margin = new Padding(0) };
            _tip.SetTip(_sideTabs, "Side of the card that Print Selected sends to the printer");
            _sideTabs.SelectedIndexChanged += (s, e) => UpdateSideHighlight();
            var track = new RoundTrack { Margin = new Padding(0, 1, 0, 1) };
            track.Controls.Add(_sideTabs);
            actions.Controls.Add(track);
            actions.Controls.Add(BarDivider());

            Button back = MakeButton("Print Back…", PillKind.Secondary, (s, e) => PrintBacks(),
                "Print copies of the card back — the same for every student, no student needed (Ctrl+Shift+P)");
            back.MinimumSize = new Size(0, 36);
            back.Margin = new Padding(0, 2, 0, 2);
            actions.Controls.Add(back);
            Button print = MakeButton("Print Selected", PillKind.Primary, (s, e) => PrintSelected(),
                "Print the selected students, tray load by tray load (Ctrl+P prints the front)");
            print.MinimumSize = new Size(132, 36);
            print.Margin = new Padding(8, 2, 0, 2);
            actions.Controls.Add(print);
            // Shown again or hidden by ReloadPermissions (MainForm.Roles.cs) when the administrator changes the permissions.
            for (int i = printGroup; i < actions.Controls.Count; i++) GateControl(actions.Controls[i], Permission.PrintCards);

            // Centre every control vertically in the row (Anchor None), whatever the display scaling makes their heights.
            foreach (Control c in actions.Controls)
            {
                c.Anchor = AnchorStyles.None;
                c.Margin = new Padding(c.Margin.Left, 0, c.Margin.Right, 0);
            }
            return actions;
        }

        /// <summary>Short vertical hairline between groups of the menu bar.</summary>
        private static Control BarDivider()
        {
            return new Panel { Width = 1, Height = 22, BackColor = Border, Margin = new Padding(12, 9, 12, 9) };
        }

        /// <summary>
        /// One line under the greeting instead of stat tiles: "120 students  ·  2 selected · 1 tray load · front side  ·
        /// 5 printed today". The students part opens the gallery, the printed part the print history.
        /// </summary>
        private Control BuildSummary()
        {
            var row = new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(3, 1, 0, 0)
            };
            _sumStudents = SummaryPart(row, "No list loaded", (s, e) => ShowGallery());
            SummaryDot(row);
            _sumSelected = SummaryPart(row, "Nothing selected", null);
            SummaryDot(row);
            _sumPrinted = SummaryPart(row, "Nothing printed yet", (s, e) => ShowPrintHistory());
            _tip.SetTip(_sumStudents, "Open the student gallery (Ctrl+G)");
            _tip.SetTip(_sumPrinted, "Open the print history (Ctrl+H)");
            return row;
        }

        /// <summary>A part of the summary line; with <paramref name="click"/> it turns violet under the mouse, like a link.</summary>
        private static Label SummaryPart(FlowLayoutPanel row, string text, EventHandler click)
        {
            var part = new Label
            {
                Text = text, AutoSize = true, Font = Theme.Small, ForeColor = TextMuted, BackColor = Color.Transparent,
                UseMnemonic = false, Margin = new Padding(0)
            };
            if (click != null)
            {
                part.Cursor = Cursors.Hand;
                part.Click += click;
                part.MouseEnter += (s, e) => part.ForeColor = Accent;
                part.MouseLeave += (s, e) => part.ForeColor = TextMuted;
            }
            row.Controls.Add(part);
            return part;
        }

        private static void SummaryDot(FlowLayoutPanel row)
        {
            row.Controls.Add(Lang.Keep(new Label
            {
                Text = "·", AutoSize = true, Font = Theme.Small, ForeColor = TextMuted, BackColor = Color.Transparent,
                Margin = new Padding(6, 0, 6, 0)
            }));
        }

        private Control BuildBody()
        {
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var side = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0)
            };
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            side.RowStyles.Add(new RowStyle(SizeType.Absolute, 262f));
            side.Controls.Add(BuildStudentCard(), 0, 0);
            side.Controls.Add(BuildSetupCard(), 0, 1);

            body.Controls.Add(BuildPreviewCard(), 0, 0);
            body.Controls.Add(side, 1, 0);
            return body;
        }

        /// <summary>
        /// Details of the student whose card is previewed (nothing until one is picked); "View List" in the header opens
        /// the student gallery, where several students can be chosen for printing.
        /// </summary>
        private Control BuildStudentCard()
        {
            _lblCount = new Label { AutoSize = true, ForeColor = TextMuted, Font = Theme.Small, BackColor = Surface, Margin = new Padding(0, 13, 2, 0) };

            const int rowH = 26;
            _studentFacts = new TableLayoutPanel
            {
                Dock = DockStyle.Top, ColumnCount = 4, Margin = new Padding(0), BackColor = Surface, Visible = false
            };
            _studentFacts.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _studentFacts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _studentFacts.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _studentFacts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));

            int row = 0;
            AddFact(row, 0, "ID", "StudentId", false);
            AddFact(row++, 2, "Sex", "Gender", false);
            AddFact(row++, 0, "Name (KH)", "NameKh", true);
            AddFact(row++, 0, "Name (EN)", "NameEn", true);
            AddFact(row, 0, "Date of birth", "DateOfBirth", false);
            AddFact(row++, 2, "Valid until", "ValidUntil", false);
            AddFact(row++, 0, "Faculty", "Faculty", true);
            AddFact(row, 0, "Level", "Level", false);
            AddFact(row++, 2, "Gen.", "Generation", false);
            AddFact(row++, 0, "Printed", "Printed", true);
            AddFact(row++, 0, "Tags", "Tags", true);
            _studentFacts.RowCount = row;
            for (int i = 0; i < row; i++) _studentFacts.RowStyles.Add(new RowStyle(SizeType.Absolute, rowH));
            _studentFacts.Height = row * rowH;
            _factValues["NameEn"].Font = SemiFont;
            // Tags: a click opens the Student Tags page on this student.
            Label tags = _factValues["Tags"];
            tags.Cursor = Cursors.Hand;
            tags.Click += (s, e) => { if (_current != null) ShowStudentTags(_current.StudentId); };

            _lblNoStudent = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextMuted, BackColor = Surface
            };

            var host = new Panel { Dock = DockStyle.Fill, BackColor = Surface, AutoScroll = true, Margin = new Padding(0) };
            host.Controls.Add(_lblNoStudent);
            host.Controls.Add(_studentFacts);

            return MakeCard("Student", host, _lblCount,
                MakeButton("Import…", PillKind.Ghost, (s, e) => ShowImportPage(),
                    "Load the student list from Excel, CSV, the web API or SQL Server (Ctrl+L)"),
                GateControl(MakeButton("View List", PillKind.Ghost, (s, e) => ShowGallery(),
                    "View every loaded student with photo, details and print status; choose up to 4 to print (Ctrl+G)"),
                    Permission.Gallery));
        }

        /// <summary>One "name  value" pair of the Student card; wide = the value spans the rest of the row.</summary>
        private void AddFact(int row, int column, string title, string key, bool wide)
        {
            var name = new Label
            {
                Text = title, AutoSize = true, ForeColor = TextMuted, Font = Theme.Small, BackColor = Surface,
                Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 10, 0)
            };
            // Student data: never translated
            Label value = Lang.Keep(new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, ForeColor = TextMain, BackColor = Surface,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 12, 0)
            });
            _studentFacts.Controls.Add(name, column, row);
            _studentFacts.Controls.Add(value, column + 1, row);
            if (wide) _studentFacts.SetColumnSpan(value, 3);
            _factValues[key] = value;
        }

        /// <summary>
        /// Soft accent strip under the student search while it (and ◀ ▶) covers only the students chosen in the Gallery:
        /// "Showing 3 students chosen in the Gallery" + Show all.
        /// </summary>
        private Control BuildPickBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Fill, Height = 38, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(36, 3, 10, 3),
                BackColor = Surface, Visible = false
            };
            // Label + button sit on the accent fill, inside the rounded edge (the button paints its parent's colour)
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = AccentSoft, Margin = new Padding(0) };
            bar.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                Theme.HighQuality(g);
                var r = new RectangleF(0.5f, 0.5f, bar.Width - 1.5f, bar.Height - 1.5f);
                using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(r, 10))
                {
                    using (var b = new SolidBrush(AccentSoft)) g.FillPath(b, p);
                    using (var pen = new Pen(Theme.AccentOutline)) g.DrawPath(pen, p);
                }
                Theme.DrawIcon(g, Theme.IcoPhoto, 15f, Accent, new RectangleF(8, 0, 24, bar.Height));
            };

            _lblPicked = new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = Accent, Font = Theme.UiFont(9f, true),
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft
            };
            Button showAll = MakeButton("Show all", PillKind.Ghost, (s, e) => ClearGalleryPick(),
                "Show every student in the list again (Esc in the search box)");
            showAll.Dock = DockStyle.Right;
            showAll.Margin = new Padding(0);

            inner.Controls.Add(_lblPicked);   // fill first, docked edge last (docking runs in reverse add order)
            inner.Controls.Add(showAll);
            bar.Controls.Add(inner);
            _pickBar = bar;
            return bar;
        }

        /// <summary>
        /// Strip under the student search while the SQL data filter is on: "SQL data filter: 120 of 900 students · faculty = 'IT'"
        /// (or why it fails, in red) + Edit… / Refresh / Turn off. Every page of the app works with those students only.
        /// </summary>
        private Control BuildDataFilterBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Fill, Height = 38, Margin = new Padding(0, 0, 0, 8), Padding = new Padding(36, 3, 10, 3),
                BackColor = Surface, Visible = false
            };
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = AccentSoft, Margin = new Padding(0) };
            bar.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                Theme.HighQuality(g);
                bool error = _dataFilter.Error != null;
                var r = new RectangleF(0.5f, 0.5f, bar.Width - 1.5f, bar.Height - 1.5f);
                using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(r, 10))
                {
                    using (var b = new SolidBrush(AccentSoft)) g.FillPath(b, p);
                    using (var pen = new Pen(error ? Danger : Theme.AccentOutline)) g.DrawPath(pen, p);
                }
                Theme.DrawIcon(g, Theme.IcoDatabase, 15f, error ? Danger : Accent, new RectangleF(8, 0, 24, bar.Height));
            };

            _lblDataFilter = Lang.Keep(new Label   // the SQL is the user's own text: the parts around it are translated in code
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, ForeColor = Accent, Font = Theme.UiFont(9f, true),
                BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand
            });
            _lblDataFilter.Click += (s, e) => EditDataFilter();
            Button edit = MakeButton("Edit…", PillKind.Ghost, (s, e) => EditDataFilter(),
                "Change the SQL data filter (Ctrl+Shift+Q)");
            Button scripts = MakeButton("Scripts", PillKind.Ghost, (s, e) => ShowScriptCards(),
                "Your saved scripts as cards: click one to use it instead (Ctrl+Shift+K)");
            Button refresh = MakeButton("Refresh", PillKind.Ghost, (s, e) => ReapplyDataFilter(true),
                "Run the filter again: photos added and cards printed since then count for HasPhoto and Printed");
            Button off = MakeButton("Turn off", PillKind.Ghost, (s, e) => TurnOffDataFilter(),
                "Use every loaded student again (the SQL is kept for next time)");
            Button all = MakeButton("Show all", PillKind.Ghost, (s, e) => ClearPhoneScan(),
                "Show every student again, until the next card is scanned on the phone");
            foreach (Button b in new[] { scripts, edit, refresh, off, all })
            {
                b.Dock = DockStyle.Right;
                b.Margin = new Padding(0);
            }
            _btnFilterScripts = scripts;
            _btnFilterEdit = edit;
            _btnFilterRefresh = refresh;
            _btnFilterOff = off;
            _btnScanAll = all;
            _chkByScan = new CheckBox
            {
                Text = "Filter by phone scan", AutoSize = true, Dock = DockStyle.Right, ForeColor = Theme.TextSoft, BackColor = AccentSoft,
                Margin = new Padding(0), Padding = new Padding(6, 0, 6, 0)
            };
            _tip.SetTip(_chkByScan, "Ticked: a card scanned in the phone app (Scan › Find on PC) shows only that student in the whole app. " +
                                    "Not ticked: the scan opens the Student Dashboard and changes no list.");
            _chkByScan.Click += (s, e) => SetFilterByScan(_chkByScan.Checked);   // Click: not when UpdateDataFilterBar sets it

            inner.Controls.Add(_lblDataFilter);   // fill first, docked edges last (docking runs in reverse add order)
            inner.Controls.Add(scripts);
            inner.Controls.Add(edit);
            inner.Controls.Add(refresh);
            inner.Controls.Add(off);
            inner.Controls.Add(all);
            inner.Controls.Add(_chkByScan);
            bar.Controls.Add(inner);
            _dataBar = bar;
            return bar;
        }

        /// <summary>
        /// Card preview with the student search on top. Typing lists the matching students under the box; picking one
        /// (click, or ↓ ↑ and Enter) shows that student's front and back. ◀ ▶ (Page Up / Page Down) step through the students.
        /// Front and back sit side by side; the side that will print gets a violet outline.
        /// </summary>
        private Control BuildPreviewCard()
        {
            _search = new SearchField(UiFont) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
            _txtSearch = _search.Box;
            _txtSearch.HandleCreated += (s, e) => SetCueBanner(_txtSearch, "Search a student by ID, name, faculty or RFID card…   (Ctrl+F)");
            _txtSearch.TextChanged += (s, e) =>
            {
                ApplyFilter();
                ShowSuggestions(_txtSearch.TextLength > 0);
            };
            _txtSearch.KeyDown += OnSearchKeyDown;

            _btnPrev = MakeButton("◀", PillKind.Ghost, (s, e) => StepStudent(-1), "Previous student (Page Up in the search box)");
            _btnNext = MakeButton("▶", PillKind.Ghost, (s, e) => StepStudent(1), "Next student (Page Down in the search box)");
            foreach (Button b in new[] { _btnPrev, _btnNext })
            {
                b.Anchor = AnchorStyles.Left;
                b.Margin = new Padding(6, 0, 0, 10);
            }

            var searchRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            searchRow.Controls.Add(_search, 0, 0);
            searchRow.Controls.Add(_btnPrev, 1, 0);
            searchRow.Controls.Add(_btnNext, 2, 0);

            // One student: front | back. Two or more: slot 1 | slot 2 (slot 3 | slot 4 below), each on the side that will print.
            for (int i = 0; i < MaxSelected; i++)
            {
                int tile = i;
                _tiles[i] = new PreviewTile { Margin = i % 2 == 0 ? new Padding(0, 0, 6, 0) : new Padding(6, 0, 0, 0) };
                _tiles[i].DoubleClick += (s, e) => OnTileDoubleClick(tile);
                _tiles[i].Click += (s, e) =>
                {
                    if (e is MouseEventArgs me && me.Button != MouseButtons.Left) return;   // right-click = copy menu
                    OnTileClick(tile);
                };
                _tiles[i].MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) ShowTileCopyMenu(tile, e.Location); };
            }
            _tiles[1].EmptyText = "Back side";

            var tiles = _tileGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Margin = new Padding(0) };
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));    // front | back, or slot 1 | slot 2
            tiles.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            tiles.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));     // slot 3 | slot 4: only with 3+ students (ShowSlotRow2)
            tiles.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
            for (int i = 0; i < MaxSelected; i++)
            {
                tiles.Controls.Add(_tiles[i], i % 2, i / 2 * 2);
                int tile = i;
                _capRfid[i] = MakeCaptionButton("Copy RFID", Theme.IcoCopy, () => CopyTileRfid(tile));
                _capRemoveBg[i] = MakeCaptionButton("Remove BG", Theme.IcoBrush, () =>
                {
                    Student s = TileStudent(tile);
                    if (s != null) RemovePhotoBackground(s);
                });
                _capPaste[i] = MakeCaptionButton("Paste Photo", IcoPaste, () => PastePhotoForStudent(TileStudent(tile)));   // MainForm.PhotoPaste.cs
                _capNoRfid[i] = Lang.Keep(new Label
                {
                    AutoSize = true, Visible = false, Font = Theme.Small, ForeColor = Danger, Anchor = AnchorStyles.Right,
                    Margin = new Padding(4, 0, 4, 0)
                });
                tiles.Controls.Add(_capRows[i] = TileCaption(out _capTitles[i], out _capSubs[i], _capPaste[i], _capRemoveBg[i], _capRfid[i], _capNoRfid[i]),
                    i % 2, i / 2 * 2 + 1);
            }
            ShowSlotRow2(false);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50f));      // search + ◀ ▶
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));           // SQL data filter bar (hidden = no height)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));           // selected students (hidden = no height)
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));           // Gallery pick bar (hidden = no height)
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));      // front | back, or slot 1 | slot 2 (| 3 | 4)
            layout.Controls.Add(searchRow, 0, 0);
            layout.Controls.Add(BuildDataFilterBar(), 0, 1);
            layout.Controls.Add(BuildChosenBar(), 0, 2);
            layout.Controls.Add(BuildPickBar(), 0, 3);
            layout.Controls.Add(tiles, 0, 4);

            // Matching students drop down over the preview, under the search box
            _suggest = Lang.Keep(new ListBox
            {
                Visible = false, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle, TabStop = false,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 32, Font = UiFont, BackColor = Surface, ForeColor = TextMain
            });
            _suggest.DrawItem += DrawSuggestion;
            _suggest.MouseMove += (s, e) =>
            {
                int i = _suggest.IndexFromPoint(e.Location);
                if (i >= 0 && i != _suggest.SelectedIndex && _suggest.Items[i] is Student) _suggest.SelectedIndex = i;
            };
            _suggest.MouseClick += (s, e) =>
            {
                int i = _suggest.IndexFromPoint(e.Location);
                if (i >= 0) PickSuggestion(i);
            };
            EventHandler hideLater = (s, e) =>
            {
                if (!IsHandleCreated || IsDisposed || Disposing) return;
                // After the focus has moved: clicking a match moves it from the search box to the list
                BeginInvoke((Action)(() => { if (!_txtSearch.Focused && !_suggest.Focused) _suggest.Visible = false; }));
            };
            _txtSearch.LostFocus += hideLater;
            _suggest.LostFocus += hideLater;

            var host = new Panel { Dock = DockStyle.Fill, BackColor = Surface, Margin = new Padding(0) };
            host.Controls.Add(layout);
            host.Controls.Add(_suggest);
            _suggest.BringToFront();
            host.Resize += (s, e) => { if (_suggest.Visible) PlaceSuggestions(); };

            _btnGrid = (PillButton)MakeButton("Grid", PillKind.Ghost, (s, e) => SetPreviewGrid(!_showGrid),
                "Show / hide a millimetre grid on the front and back previews (not printed)");

            // The preview tools need Card Preview (MainForm.Roles.cs); the cards themselves show anyway.
            return MakeCard("Card preview", host, _btnGrid,
                GateControl(MakeButton("Preview & PDF", PillKind.Ghost, (s, e) => ShowDesignPreview(),
                    "Preview the card design on paper at real size and export it as a PDF (Ctrl+Shift+V)"), Permission.CardPreview),
                GateControl(MakeButton("3D View", PillKind.Ghost, (s, e) => Show3DPreview(),
                    "Turn the card in 3D: drag to rotate it, flip between front and back (Shift+F11)"), Permission.CardPreview),
                GateControl(MakeButton("Enlarge", PillKind.Ghost, (s, e) => ShowFullScreen(PreviewSide.Both),
                    "Full-screen card preview (F11)"), Permission.CardPreview));
        }

        /// <summary>Turns the mm grid on or off for both preview tiles (and the full-screen preview).</summary>
        private void SetPreviewGrid(bool show)
        {
            _showGrid = show;
            foreach (PreviewTile tile in _tiles) tile.ShowGrid = show;
            _btnGrid.Checked = show;
            _btnGrid.Text = show ? "Grid ✓" : "Grid";
        }

        /// <summary>Second row of preview tiles (slot 3 | slot 4): shown only while 3 or more students are selected.</summary>
        private void ShowSlotRow2(bool show)
        {
            _tileGrid.SuspendLayout();
            _tileGrid.RowStyles[2].SizeType = show ? SizeType.Percent : SizeType.Absolute;
            _tileGrid.RowStyles[2].Height = show ? 100f : 0f;
            _tileGrid.RowStyles[3].Height = show ? 28f : 0f;
            for (int i = 2; i < MaxSelected; i++)
            {
                _tiles[i].Visible = show;
                _capRows[i].Visible = show;
            }
            _tileGrid.ResumeLayout(true);
        }

        /// <summary>Caption under a preview tile: "Front  ព័ត៌មាននិស្សិត", or "Slot 1  NPIC25161 · name" (set in UpdatePreview).</summary>
        /// <remarks><paramref name="actions"/> sit at the right end of the row (Remove BG, Copy RFID or the red "No RFID card").</remarks>
        private static Control TileCaption(out Label title, out Label sub, params Control[] actions)
        {
            var text = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0) };
            // Kept: UpdatePreview translates the fixed words itself and the student's name must stay as it is
            title = Lang.Keep(new Label { AutoSize = true, Font = Theme.NavBold, ForeColor = TextMain, Margin = new Padding(0, 6, 4, 0) });
            sub = Lang.Keep(KhmerCaption(""));
            sub.UseMnemonic = false;
            text.Controls.Add(title);
            text.Controls.Add(sub);

            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1 + actions.Length, RowCount = 1, Margin = new Padding(2, 0, 0, 0), Padding = new Padding(0)
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.Controls.Add(text, 0, 0);
            for (int i = 0; i < actions.Length; i++)
            {
                row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                row.Controls.Add(actions[i], i + 1, 0);
            }
            return row;
        }

        /// <summary>Small pill for a tile caption (Copy RFID, Remove BG); hidden until <see cref="UpdateTileRfidButtons"/> shows it.</summary>
        private static PillButton MakeCaptionButton(string text, string glyph, Action onClick)
        {
            var b = new PillButton(PillKind.Ghost)
            {
                Text = text, Glyph = glyph, Font = Theme.Small, AutoSize = true, Visible = false,
                MinimumSize = new Size(0, 24), MaximumSize = new Size(0, 26), Padding = new Padding(6, 0, 6, 0),
                Margin = new Padding(4, 1, 0, 1), Anchor = AnchorStyles.Right, TabStop = false
            };
            b.Click += (s, e) => onClick();
            return b;
        }

        /// <summary>
        /// Chips of the selected students under the search ("① NPIC25161 · name ✕"), at most <see cref="MaxSelected"/>:
        /// one card per tray slot. Clicking a chip shows that student; ✕ removes it; Clear removes them all.
        /// </summary>
        private Control BuildChosenBar()
        {
            _chosenBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 6),
                BackColor = Surface, Visible = false
            };
            _lblChosenHint = Lang.Keep(new Label   // UpdateChosenBar translates it
            {
                AutoSize = true, ForeColor = TextMuted, Font = Theme.Small, BackColor = Surface, Margin = new Padding(6, 11, 0, 0)
            });
            return _chosenBar;
        }

        /// <summary>Rebuilds the chips of the selected students and the "1 / 4" hint.</summary>
        private void UpdateChosenBar(bool full = false)
        {
            if (_chosenBar == null) return;
            _chosenBar.SuspendLayout();
            foreach (Control c in _chosenBar.Controls.Cast<Control>().ToList())
            {
                _chosenBar.Controls.Remove(c);
                if (c != _lblChosenHint) c.Dispose();
            }

            for (int i = 0; i < _selection.Count; i++)
            {
                Student s = _selection[i];
                // ID only, so the chips + Clear fit on few rows; the name is in the tooltip and under the tile
                var chip = (PillButton)MakeButton("①②③④".Substring(i, 1) + "  " + s.StudentId, PillKind.Ghost, (o, e) => MoveTo(s));
                chip.Checked = s == _current;
                chip.UseMnemonic = false;
                chip.Margin = new Padding(0, 4, 0, 2);
                _tip.SetToolTip(chip, Describe(s) + Environment.NewLine +
                    Lang.F("Slot {0} · click to show this student", i + 1));
                var remove = MakeButton("✕", PillKind.Ghost, (o, e) => RemoveFromSelection(s), "Remove from the selection");
                remove.Margin = new Padding(0, 4, 10, 2);
                _chosenBar.Controls.Add(Lang.Keep(chip));
                _chosenBar.Controls.Add(remove);
            }
            if (_selection.Count > 0)
                _chosenBar.Controls.Add(MakeButton("Clear", PillKind.Ghost, (o, e) => SelectStudent(null), "Remove every student from the selection"));

            _lblChosenHint.Text = _selection.Count >= MaxSelected
                ? Lang.F("{0} / {0} selected — the most at once. Remove one (✕) to pick another.", MaxSelected)
                : Lang.F("{0} / {1} selected — you can pick {2} more.", _selection.Count, MaxSelected, MaxSelected - _selection.Count);
            _lblChosenHint.ForeColor = full ? Warning : TextMuted;
            _chosenBar.Controls.Add(_lblChosenHint);

            _chosenBar.Visible = _selection.Count > 0;
            _chosenBar.ResumeLayout(true);
        }

        /// <summary>Printer and tray settings share one card; pills switch between the two pages.</summary>
        private Control BuildSetupCard()
        {
            Control printerPage = BuildPrinterPage();
            Control trayPage = BuildTrayPage();
            Control rfidPage = BuildRfidPage();
            printerPage.Dock = DockStyle.Fill;
            trayPage.Dock = DockStyle.Fill;
            rfidPage.Dock = DockStyle.Fill;
            trayPage.Visible = false;
            rfidPage.Visible = false;

            var pages = new Panel { Dock = DockStyle.Fill, BackColor = Surface, Margin = new Padding(0) };
            pages.Controls.Add(printerPage);
            pages.Controls.Add(trayPage);
            pages.Controls.Add(rfidPage);

            var tabs = _setupTabs = new PillTabs("Printer", "Tray", "RFID") { Margin = new Padding(0, 4, 0, 0) };
            int shown = 0;   // the page shown now: back to it when the RFID tab is not allowed
            tabs.SelectedIndexChanged += (s, e) =>
            {
                if (tabs.SelectedIndex == RfidSetupTab && !Allow(Permission.RfidTab))   // MainForm.Roles.cs
                {
                    tabs.SelectedIndex = shown;
                    return;
                }
                shown = tabs.SelectedIndex;
                printerPage.Visible = tabs.SelectedIndex == 0;
                trayPage.Visible = tabs.SelectedIndex == 1;
                rfidPage.Visible = tabs.SelectedIndex == 2;
                if (rfidPage.Visible) { UpdateRfidPanel(); _txtRfid.Focus(); }
            };
            _tip.SetTip(tabs, "Printer = driver and checks · Tray = slot positions and card orientation · " +
                                  "RFID = save the printed card's chip number to the RFID CSV file");

            // Without Print Setup the card shows the setup read-only (MainForm.Roles.cs › ApplyPrintSetupPermission)
            _lblSetupViewOnly = new Label
            {
                Text = "View only", AutoSize = true, Font = Theme.Small, ForeColor = TextMuted, BackColor = Surface,
                Margin = new Padding(0, 10, 8, 0), Visible = false
            };
            _tip.SetTip(_lblSetupViewOnly, "You can see the printer and tray setup but not change it. " +
                                           "Ask the administrator for the Print Setup permission.");
            ApplyPrintSetupPermission();

            return MakeCard("Print setup", pages, _lblSetupViewOnly, tabs);
        }

        private Control BuildPrinterPage()
        {
            _cboPrinter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 4) };
            _cboPrinter.SelectedIndexChanged += (s, e) => OnPrinterChanged();

            _chkAllPrinters = new CheckBox { Text = "Show all", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 6, 0, 0) };
            _tip.SetTip(_chkAllPrinters, "List every installed printer, not only card printers");
            _chkAllPrinters.CheckedChanged += (s, e) =>
            {
                if (_loading) return;
                _settings.ShowAllPrinters = _chkAllPrinters.Checked;
                LoadPrinters();
                SaveSettings(false);
                UpdatePageInfo();
            };

            var printerRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            printerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            printerRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            printerRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            printerRow.Controls.Add(_cboPrinter, 0, 0);
            printerRow.Controls.Add(_chkAllPrinters, 1, 0);

            _lblPage = new Label
            {
                Dock = DockStyle.Fill, ForeColor = TextMuted, Font = CaptionFont, AutoEllipsis = true,
                Margin = new Padding(1, 4, 0, 4)
            };

            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            _btnDriverSetup = MakeButton("Driver Setup…", PillKind.Secondary, (s, e) => DriverSetup(), "Epson printers: paper source, paper type and quality (Ctrl+Shift+E)");
            buttons.Controls.Add(FillButton(_btnDriverSetup), 0, 0);   // enabled with Driver Setup: ApplyPrintSetupPermission
            _btnCheckPrinter = MakeButton("Check Printer", PillKind.Secondary, (s, e) => CheckPrinter(), "Show the page setup and any problems found");
            buttons.Controls.Add(FillButton(_btnCheckPrinter), 1, 0);   // enabled with Check Printer: ApplyPrintSetupPermission
            _btnTestPrint = MakeButton("Test Print", PillKind.Secondary, (s, e) => TestPrint(), "Print a calibration card to tune slot X / Y");
            buttons.Controls.Add(FillButton(_btnTestPrint), 0, 1);   // enabled with Test Print: ApplyPrintSetupPermission
            _printSetupEditors.Add(_chkAllPrinters);   // the printer box itself: ApplyPrintSetupPermission
            _btnPrintQueue = MakeButton("Print Queue…", PillKind.Secondary, (s, e) => ShowPrintQueue(), "See or cancel jobs waiting in Windows");
            buttons.Controls.Add(FillButton(_btnPrintQueue), 1, 1);   // enabled with Print Queue: ApplyPrintSetupPermission

            var body = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Margin = new Padding(0), BackColor = Surface, Font = SetupFont };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 78f));
            body.Controls.Add(printerRow, 0, 0);
            body.Controls.Add(_lblPage, 0, 1);
            body.Controls.Add(buttons, 0, 2);
            return body;
        }

        //  Tray page (fits the 174 px card body, no scrolling; the hint + Save strip is docked under the grid):
        //  ┌──────────────────────────────────────────┬───────────┐
        //  │ Slot          [ 1 | 2 | 3 | 4 ]          │ ┌───────┐ │
        //  │               X (mm)     Y (mm)          │ │ 1  3  │ │  mini map of the page:
        //  │ Position      [  0.0 ]   [ 60.0 ]        │ │ 2  4  │ │  where each slot lands,
        //  │ Per tray load [Auto| 1 | 2 | 3 | 4 ]     │ │       │ │  live as the values change
        //  │ Card on tray  [ ▭ | ▯ | ▯ ]              │ │       │ │
        //  │ Rotate 180°   ☐ Front  ☐ Back            │ └───────┘ │
        //  ├──────────────────────────────────────────┴───────────┤
        //  │ 5 card(s) → 2 tray load(s), 4 per load        [Save] │
        //  └──────────────────────────────────────────────────────┘
        // The X / Y boxes edit one slot at a time (four pairs would not fit): pick it with Slot or click it on the map.
        private Control BuildTrayPage()
        {
            const float rowH = 26f;
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 6, Margin = new Padding(0), Padding = new Padding(0), BackColor = Surface,
                Font = SetupFont   // Latin-only page: Segoe UI keeps the spin boxes compact
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));          // field names
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));          // X / Front
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));          // Y / Back
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));     // mini map
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowH));          // slot being edited
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 14f));           // X / Y column heads
            for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowH));

            _segEditSlot = new SegmentPicker(new[] { "1", "2", "3", "4" }) { Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            _segEditSlot.SelectedIndex = 0;
            _segEditSlot.SelectedIndexChanged += (s, e) => { if (_segEditSlot.SelectedIndex >= 0) ShowSlotPosition(_segEditSlot.SelectedIndex); };
            _tip.SetTip(_segEditSlot, "The tray slot whose X / Y you edit below. You can also click a slot on the map.");
            grid.Controls.Add(TrayLabel("Slot"), 0, 0);
            grid.Controls.Add(_segEditSlot, 1, 0);
            grid.SetColumnSpan(_segEditSlot, 2);

            grid.Controls.Add(ColumnHead("X (mm)"), 1, 1);
            grid.Controls.Add(ColumnHead("Y (mm)"), 2, 1);
            _numSlotX = TrayNumber();
            _numSlotY = TrayNumber();
            _numSlotX.ValueChanged += (s, e) => UpdateSlotHint();   // UpdateSlotHint stores the boxes in the edited slot
            _numSlotY.ValueChanged += (s, e) => UpdateSlotHint();
            _tip.SetTip(_numSlotX, "Slot 1 X: distance from the left edge of the page (mm)");   // ShowSlotPosition updates them
            _tip.SetTip(_numSlotY, "Slot 1 Y: distance from the top edge of the page (mm)");
            grid.Controls.Add(TrayLabel("Position"), 0, 2);
            grid.Controls.Add(_numSlotX, 1, 2);
            grid.Controls.Add(_numSlotY, 2, 2);

            // Order must match the SlotMode enum: Auto, One, Two, Three, Four
            _segSlots = new SegmentPicker(new[] { "Auto", "1", "2", "3", "4" }) { Anchor = AnchorStyles.Left, Margin = new Padding(0) };
            _segSlots.SelectedIndexChanged += (s, e) => UpdateSlotHint();
            _tip.SetTip(_segSlots,
                "Auto = when 2 or more cards are printed, one card per slot that is set up (slot 1, 2, 3, 4 in order: " +
                "on the page and not on top of another slot); otherwise slot 1 only.\n" +
                "1 … 4 = always that many slots (slot 1 up to slot 4).");
            grid.Controls.Add(TrayLabel("Per tray load"), 0, 3);
            grid.Controls.Add(_segSlots, 1, 3);
            grid.SetColumnSpan(_segSlots, 2);

            // Order must match the CardOrientation enum: Horizontal, VerticalRight, VerticalLeft
            _segOrientation = new SegmentPicker(
                new[] { "Horizontal", "Vertical (turn right 90°)", "Vertical (turn left 90°)" }, 38)
            {
                Anchor = AnchorStyles.Left, Margin = new Padding(0), DrawGlyph = DrawOrientationGlyph
            };
            _segOrientation.SelectedIndexChanged += (s, e) =>
            {
                if (_segOrientation.SelectedIndex < 0) return;
                _settings.CardOrientation = (CardOrientation)_segOrientation.SelectedIndex;
                // Tip = the chosen option's name, then how to choose (both already in the app's language)
                _tip.SetToolTip(_segOrientation, _segOrientation.SelectedText + "\n\n" + Lang.T(
                    "How the card lies in the tray pocket.\n" +
                    "Vertical = the long side of the card runs in the feed direction (54 x 85.6 mm on the page).\n" +
                    "If the card comes out upside down, pick the other Vertical option."));
                UpdateSlotHint();
            };
            grid.Controls.Add(TrayLabel("Card on tray"), 0, 4);
            grid.Controls.Add(_segOrientation, 1, 4);
            grid.SetColumnSpan(_segOrientation, 2);

            _chkRotateFront = new CheckBox { Text = "Front", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(1, 0, 6, 0) };
            _chkRotateFront.CheckedChanged += (s, e) => { _settings.RotateFront180 = _chkRotateFront.Checked; };
            _chkRotateBack = new CheckBox { Text = "Back", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(1, 0, 6, 0) };
            _chkRotateBack.CheckedChanged += (s, e) => { _settings.RotateBack180 = _chkRotateBack.Checked; };
            _tip.SetTip(_chkRotateFront, "Rotate the front side 180° when printing");
            _tip.SetTip(_chkRotateBack, "Rotate the back side 180° when printing");
            grid.Controls.Add(TrayLabel("Rotate 180°"), 0, 5);
            grid.Controls.Add(_chkRotateFront, 1, 5);
            grid.Controls.Add(_chkRotateBack, 2, 5);

            _trayMap = new TrayMap { Dock = DockStyle.Fill, Margin = new Padding(12, 2, 0, 2), SelectedSlot = 0 };
            _trayMap.SlotClicked += slot =>
            {
                _segEditSlot.SelectedIndex = slot - 1;   // loads that slot's X / Y
                _numSlotX.Focus();
                _numSlotX.Select(0, _numSlotX.Text.Length);
            };
            _tip.SetTip(_trayMap, "Where each tray slot lands on the printer page. Click a slot to edit its X / Y.");
            grid.Controls.Add(_trayMap, 3, 0);
            grid.SetRowSpan(_trayMap, 6);

            _lblSlotHint = new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = TextMuted, Font = Theme.Small,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(1, 0, 0, 0)
            };
            Button save = MakeButton("Save", PillKind.Ghost, (s, e) => SaveSettings(true), "Save slot positions and print options");
            save.Anchor = AnchorStyles.Right;
            save.Margin = new Padding(6, 0, 0, 0);
            // Docked under the grid, not a grid row: a row spanning the auto-size columns would widen them and
            // squeeze the map.
            var footer = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 30, ColumnCount = 2, RowCount = 1, Margin = new Padding(0), BackColor = Surface };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            footer.Controls.Add(_lblSlotHint, 0, 0);
            footer.Controls.Add(save, 1, 0);
            // Read-only without Print Setup; Slot and the map still pick which slot's X / Y is shown.
            _printSetupEditors.AddRange(new Control[]
                { _numSlotX, _numSlotY, _segSlots, _segOrientation, _chkRotateFront, _chkRotateBack, save });

            var page = new Panel { Margin = new Padding(0), BackColor = Surface, Font = SetupFont };
            page.Controls.Add(grid);     // fill first, docked edge last (docking runs in reverse add order)
            page.Controls.Add(footer);
            return page;
        }

        /// <summary>
        /// Shows slot <paramref name="slot"/> (0 = slot 1) in the X / Y boxes and outlines it on the map. A number still
        /// being typed is first stored in the slot it was typed for.
        /// </summary>
        private void ShowSlotPosition(int slot)
        {
            if (!_loading) ReadUiToSettings();   // reading Value commits typed text, into the slot shown until now
            _editSlot = slot;
            bool wasLoading = _loading;
            _loading = true;   // loading the boxes must not count as an edit
            PointF p = _settings.SlotPosition(slot);
            _numSlotX.Value = Clamp(_numSlotX, p.X);
            _numSlotY.Value = Clamp(_numSlotY, p.Y);
            _loading = wasLoading;
            if (_segEditSlot.SelectedIndex != slot) _segEditSlot.SelectedIndex = slot;
            _tip.SetTip(_numSlotX, "Slot " + (slot + 1) + " X: distance from the left edge of the page (mm)");
            _tip.SetTip(_numSlotY, "Slot " + (slot + 1) + " Y: distance from the top edge of the page (mm)");
            _trayMap.SelectedSlot = slot;
            UpdateSlotHint();
        }

        private static Label TrayLabel(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = TextMuted, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 12, 0)
            };
        }

        /// <summary>Unit heading over a column of spin boxes ("X (mm)"): the same in both languages.</summary>
        private static Label ColumnHead(string text)
        {
            return Lang.Keep(new Label
            {
                Text = text, AutoSize = true, ForeColor = TextMuted, Font = Theme.Small,
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Margin = new Padding(1, 0, 0, 0)
            });
        }

        private static NumericUpDown TrayNumber()
        {
            NumericUpDown n = MakeNumber();
            n.Width = 68;
            n.Anchor = AnchorStyles.Left;
            n.Margin = new Padding(0, 0, 8, 0);
            return n;
        }

        /// <summary>
        /// Card-on-tray pictograms: a card with a header stripe along the card's top edge, turned the way the option turns
        /// the printed image (Horizontal = stripe on top; turn right 90° = stripe on the right; turn left 90° = on the left).
        /// </summary>
        private static void DrawOrientationGlyph(Graphics g, int index, RectangleF bounds, Color ink)
        {
            bool vertical = index != 0;
            float w = vertical ? 11f : 17f, h = vertical ? 17f : 11f;
            var card = new RectangleF(bounds.X + (bounds.Width - w) / 2f, bounds.Y + (bounds.Height - h) / 2f, w, h);
            RectangleF stripe =
                index == 1 ? new RectangleF(card.Right - 4f, card.Top, 4f, card.Height) :
                index == 2 ? new RectangleF(card.Left, card.Top, 4f, card.Height) :
                             new RectangleF(card.Left, card.Top, card.Width, 4f);
            using (System.Drawing.Drawing2D.GraphicsPath p = Theme.RoundRect(card, 2f))
            {
                System.Drawing.Drawing2D.GraphicsState st = g.Save();
                g.SetClip(p);
                using (var b = new SolidBrush(ink)) g.FillRectangle(b, stripe);
                g.Restore(st);
                using (var pen = new Pen(ink, 1.3f)) g.DrawPath(pen, p);
            }
        }

        /// <summary>
        /// RFID tab: after a card is printed, tap it on the USB reader (or type its number) and Upload saves
        /// the chip UID for the selected student in the RFID CSV file (<see cref="RfidCardWriter.FilePath"/>).
        /// </summary>
        private Control BuildRfidPage()
        {
            _lblRfidStudent = new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, Font = SemiFont, ForeColor = TextMain,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0)
            };
            _chkRfidScan = new CheckBox
            {
                Text = "Select by phone scan", AutoSize = true, ForeColor = TextMuted, Anchor = AnchorStyles.Right, Margin = new Padding(8, 0, 0, 0)
            };
            _tip.SetTip(_chkRfidScan, "Ticked: a card scanned in the phone app (Check card or Find on PC) selects its student here and puts the " +
                                      "cursor in the RFID box. Tap the same card on the reader to save it, then scan the next one.");
            _chkRfidScan.Click += (s, e) => SetPhoneScanRfid(_chkRfidScan.Checked);   // Click: not when UpdateRfidScanTick sets it
            var studentRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            studentRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            studentRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            studentRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            studentRow.Controls.Add(_lblRfidStudent, 0, 0);
            studentRow.Controls.Add(_chkRfidScan, 1, 0);

            _lblRfidPrinted = new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, Font = CaptionFont, ForeColor = TextMuted,
                TextAlign = ContentAlignment.TopLeft, Margin = new Padding(1, 0, 0, 0)
            };

            _txtRfid = new TextBox
            {
                Dock = DockStyle.Fill, Font = new Font("Consolas", 12f), CharacterCasing = CharacterCasing.Upper,
                MaxLength = 80, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 8, 4)
            };
            _txtRfid.HandleCreated += (s, e) => SetCueBanner(_txtRfid, "Tap the card on the reader…");
            _txtRfid.TextChanged += (s, e) => UpdateRfidButton();
            _txtRfid.KeyDown += (s, e) =>
            {
                // USB RFID readers type the card number followed by Enter.
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; UploadRfid(); }
                else if (e.KeyCode == Keys.Escape) { _txtRfid.Clear(); e.SuppressKeyPress = true; }
            };
            // The reader types like a keyboard: with a Khmer layout active the card number comes out as Khmer letters.
            _txtRfid.Enter += (s, e) => SwitchToEnglishInput();
            _txtRfid.Leave += (s, e) => RestoreInputLanguage();
            _tip.SetTip(_txtRfid, "RFID card number (UID). A USB reader types it here and presses Enter, which uploads it.");

            // gen_no saved with the card: the selected student's, and can be typed when the student list has none.
            _txtRfidGen = new TextBox
            {
                Dock = DockStyle.Fill, Font = new Font("Consolas", 12f), MaxLength = 20,
                BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 8, 4)
            };
            _txtRfidGen.HandleCreated += (s, e) => SetCueBanner(_txtRfidGen, "gen_no");
            _txtRfidGen.TextChanged += (s, e) => { if (!_rfidGenFilling) _rfidGenTyped = _txtRfidGen.Text.Trim(); };
            _txtRfidGen.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _txtRfid.Focus(); }
            };
            _txtRfidGen.Enter += (s, e) => SwitchToEnglishInput();
            _txtRfidGen.Leave += (s, e) => RestoreInputLanguage();
            _tip.SetTip(_txtRfidGen, "Generation (gen_no) saved with the card number in the RFID file.\n" +
                                     "Filled from the selected student; type it when the student list has none " +
                                     "(it is kept for the next students without one).");

            _btnRfidUpload = MakeButton("Upload", PillKind.Primary, (s, e) => UploadRfid(),
                "Save this RFID card number for the selected student in the RFID CSV file (Enter)");
            _btnRfidUpload.MinimumSize = new Size(110, 36);
            _btnRfidUpload.Margin = new Padding(0, 2, 0, 2);
            _btnRfidUpload.Anchor = AnchorStyles.Right;

            var inputRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90f));   // gen_no
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            inputRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            inputRow.Controls.Add(_txtRfidGen, 0, 0);
            inputRow.Controls.Add(_txtRfid, 1, 0);
            inputRow.Controls.Add(_btnRfidUpload, 2, 0);

            _lblRfidResult = new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = TextMuted, Font = Theme.Small,
                TextAlign = ContentAlignment.TopLeft, Margin = new Padding(1, 4, 0, 0)
            };

            _lblRfidTarget = new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = TextMuted, Font = CaptionFont,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(1, 0, 0, 0)
            };
            var targetRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
            targetRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            targetRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            targetRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            targetRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            targetRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            targetRow.Controls.Add(_lblRfidTarget, 0, 0);
            targetRow.Controls.Add(MakeButton("List…", PillKind.Ghost, (s, e) => ShowRfidList(),
                "Every saved card number, and loaded students who have no card yet (Ctrl+Shift+R)"), 1, 0);
            targetRow.Controls.Add(MakeButton("History…", PillKind.Ghost, (s, e) => ShowRfidHistory(),
                "The cards the selected student had before: replaced, deleted, lost (no student selected: every student)"), 2, 0);
            targetRow.Controls.Add(MakeButton("Change…", PillKind.Ghost, (s, e) => ChangeRfidFile(),
                "Choose where the RFID CSV file is kept, e.g. a shared network folder used by several PCs"), 3, 0);

            var body = new TableLayoutPanel { ColumnCount = 1, RowCount = 5, Margin = new Padding(0), BackColor = Surface, Font = SetupFont };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));    // selected student
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 20f));    // printed? / saved card
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));    // textbox + Upload
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));    // last result
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));    // RFID file + Open / Change…
            body.Controls.Add(studentRow, 0, 0);
            body.Controls.Add(_lblRfidPrinted, 0, 1);
            body.Controls.Add(inputRow, 0, 2);
            body.Controls.Add(_lblRfidResult, 0, 3);
            body.Controls.Add(targetRow, 0, 4);
            return body;
        }

        private Control BuildStatusBar()
        {
            var bar = new Panel
            {
                Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0),
                Padding = new Padding(Theme.ShadowPad + 2, 0, Theme.ShadowPad, 0)
            };
            _lblStatus = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = TextMuted, Text = "Ready.",
                AutoEllipsis = true, BackColor = Color.Transparent, Font = Theme.Small
            };
            _lblStatusDot = new Label
            {
                Dock = DockStyle.Left, Width = 16, Text = "●", ForeColor = Success, TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.Small, BackColor = Color.Transparent
            };
            _lblPhone = new Label
            {
                Dock = DockStyle.Right, AutoSize = true, Visible = false, TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Success, Font = Theme.Small, BackColor = Color.Transparent, Cursor = Cursors.Hand,
                Padding = new Padding(12, 0, 0, 0)
            };
            _lblPhone.Click += (s, e) => ShowMobileLink();
            bar.Controls.Add(_lblStatus);       // Fill: added first so it takes the space the docked labels leave
            bar.Controls.Add(_lblStatusDot);
            bar.Controls.Add(_lblPhone);
            return bar;
        }

        // ---------- Building blocks ----------
        /// <summary>Rounded white card with soft shadow, ring-bullet title and optional header extras on the right.</summary>
        private static Control MakeCard(string title, Control body, params Control[] headerExtras)
        {
            var card = new ShadowCard(new Padding(20, 6, 20, 14));
            var head = new CardHeader(title, headerExtras);

            var bodyHost = new Panel { Dock = DockStyle.Fill, BackColor = Surface, Padding = new Padding(0, 4, 0, 0) };
            body.Dock = DockStyle.Fill;
            bodyHost.Controls.Add(body);

            card.Controls.Add(bodyHost);
            card.Controls.Add(head);
            return card;
        }

        private Button MakeButton(string text, PillKind kind, EventHandler onClick, string tooltip)
        {
            Button b = MakeButton(text, kind, onClick);
            _tip.SetTip(b, tooltip);
            return b;
        }

        private static Button MakeButton(string text, PillKind kind, EventHandler onClick)
        {
            var b = new PillButton(kind)
            {
                Text = text, AutoSize = true, MinimumSize = new Size(0, 36), Padding = new Padding(12, 0, 12, 0),
                Margin = new Padding(6, 3, 0, 3)
            };
            switch (kind)
            {
                case PillKind.Primary:
                    b.MinimumSize = new Size(136, 38);
                    b.Margin = new Padding(8, 2, 0, 2);
                    break;
                case PillKind.Ghost:
                    b.MinimumSize = new Size(0, 30);
                    b.Padding = new Padding(8, 0, 8, 0);
                    b.Margin = new Padding(2, 4, 0, 2);
                    break;
            }
            if (onClick != null) b.Click += onClick;
            return b;
        }

        private static Button FillButton(Button b)
        {
            b.AutoSize = false;
            b.MinimumSize = Size.Empty;
            b.Dock = DockStyle.Fill;
            b.Margin = new Padding(0, 3, 8, 3);
            return b;
        }

        private static Label FieldLabel(string text)
        {
            return new Label
            {
                Text = text, AutoSize = false, Width = FieldLabelWidth, Height = 30, ForeColor = TextMuted,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 4, 0)
            };
        }

        private static Label Unit(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = TextMuted, Font = CaptionFont, Margin = new Padding(0, 8, 4, 0) };
        }

        private static Label KhmerCaption(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = TextMuted, Font = new Font(CardFonts.UI, 8.25f),
                Margin = new Padding(0, 6, 8, 0)
            };
        }

        private static NumericUpDown MakeNumber()
        {
            return new NumericUpDown
            {
                DecimalPlaces = 1, Increment = 0.1M, Minimum = -50M, Maximum = 300M, Width = 72,
                TextAlign = HorizontalAlignment.Right, Margin = new Padding(0, 4, 10, 3), BorderStyle = BorderStyle.FixedSingle
            };
        }

        private static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 2) };
            row.Controls.AddRange(controls);
            return row;
        }

        // ---------- Dashboard figures ----------
        /// <summary>Print side changed: outline the side that prints, or re-render both slots on it.</summary>
        private void UpdateSideHighlight()
        {
            if (_selection.Count > 1) UpdatePreview();   // two or more students: the tiles show the side that prints
            else UpdateTileHighlight();
            UpdateSlotHint();
        }

        /// <summary>"Printed today" tile + Print History badge, read from the print log.</summary>
        private void UpdatePrintedStat()
        {
            try
            {
                List<PrintRecord> all = PrintHistory.Load();
                int today = all.Count(r => r.PrintedAt.Date == DateTime.Today);
                _sumPrinted.Text = all.Count == 0 ? "Nothing printed yet" : string.Format("{0} printed today", today.ToString("N0"));
                _tip.SetTip(_sumPrinted, (all.Count == 0 ? "" : string.Format("{0} card sides printed in total", all.Count.ToString("N0")) + "\n") +
                                         "Open the print history (Ctrl+H)");
                SetMenuBadge(_miHistory, today > 0 ? today.ToString("N0") : null);

                _lastPrinted = all.Where(r => !string.IsNullOrEmpty(r.StudentId))
                    .GroupBy(r => r.StudentId.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.Max(r => r.PrintedAt), StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                _sumPrinted.Text = "Print history unavailable";
            }
            LoadStudentTags();
            UpdateRfidPanel();
            UpdateStudentInfo();   // "Printed" and "Tags" of the previewed student
        }

        /// <summary>StudentId → tags (Student Tags page), for the Student card. Read with the print history and after the page closes.</summary>
        private Dictionary<string, StudentTagEntry> _studentTags =
            new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, Color> _studentTagColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);

        private void LoadStudentTags()
        {
            try
            {
                _studentTags = StudentTags.Load();
            }
            catch (Exception)
            {
                _studentTags = new Dictionary<string, StudentTagEntry>(StringComparer.OrdinalIgnoreCase);   // shown as no tag
            }
            try
            {
                _studentTagColors = StudentTags.LoadColors();
            }
            catch (Exception)
            {
                _studentTagColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);   // default colours
            }
            if (ListShown) _listView.Reload();   // its Tags (and Printed) columns follow
        }

        // ---------- Search / list helpers ----------
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T(text));
        }

        /// <summary>
        /// Narrows <see cref="_view"/> to the students that match the search box (and the Gallery pick, while there is one).
        /// The picked student stays in the preview while searching; only students no longer loaded are dropped.
        /// </summary>
        private void ApplyFilter()
        {
            if (_picked != null && !ReferenceEquals(_pickedFrom, _students)) _picked = null;   // another list was loaded
            if (_pickBar != null) _pickBar.Visible = _picked != null;

            string q = (_txtSearch.Text ?? "").Trim();
            IEnumerable<Student> view = _students;
            if (_picked != null) view = view.Where(s => _picked.Contains(s.StudentId ?? ""));
            if (q.Length > 0)
            {
                IReadOnlyDictionary<string, string> cards = RfidSearch.Cards(_settings);
                string card = RfidSearch.QueryKey(q);
                view = view.Where(s => Matches(s, q) || RfidSearch.Matches(cards, s.StudentId, card));
            }
            _view = _picked == null && q.Length == 0 ? _students : view.ToList();
            if (_picked != null)
            {
                int chosen = _students.Count(s => _picked.Contains(s.StudentId ?? ""));
                _lblPicked.Text = Lang.F(chosen == 1 ? "Showing {0} student chosen in the Gallery" : "Showing {0} students chosen in the Gallery",
                    chosen);
            }

            var loaded = new HashSet<Student>(_students);
            int before = _selection.Count;
            Student current = _current;
            _selection = _selection.Where(loaded.Contains).ToList();
            if (_current != null && !loaded.Contains(_current)) _current = _selection.FirstOrDefault();

            if (_current != current || _selection.Count != before || _current == null) OnSelectionChanged();
            else
            {
                UpdateCount();
                UpdateStepButtons();
            }
            if (_suggest != null && _suggest.Visible) ShowSuggestions(true);
        }

        // ---------- Picking a student ----------
        private Student CurrentStudent()
        {
            return _current;
        }

        /// <summary>The students Print Selected sends, in slot order (a copy).</summary>
        private List<Student> SelectedStudents()
        {
            return _selection.ToList();
        }

        /// <summary>Picks one student (null = none): preview, Student card, tray hint and RFID tab follow.</summary>
        private void SelectStudent(Student s)
        {
            SetSelection(s, s == null ? new Student[0] : new[] { s });
        }

        /// <summary>
        /// <paramref name="current"/> is previewed; <paramref name="students"/> (in slot order, plus the current one) are
        /// selected to print — at most <see cref="MaxSelected"/>, the current one always among them.
        /// </summary>
        private void SetSelection(Student current, IEnumerable<Student> students)
        {
            var loaded = new HashSet<Student>(_students);
            var seen = new HashSet<Student>();
            _selection = students.Where(x => x != null && loaded.Contains(x) && seen.Add(x)).Take(MaxSelected).ToList();
            if (current != null && loaded.Contains(current) && !_selection.Contains(current))
            {
                if (_selection.Count < MaxSelected) _selection.Add(current);
                else _selection[_selection.Count - 1] = current;
            }
            _current = current != null && _selection.Contains(current) ? current : null;
            if (_current == null) _selection.Clear();
            OnSelectionChanged();
        }

        /// <summary>
        /// Picking a match in the search: adds the student to the selection and shows their card. At most
        /// <see cref="MaxSelected"/> students: one more is refused until one is removed (✕).
        /// </summary>
        private bool AddStudent(Student s)
        {
            if (s == null) return false;
            if (!_selection.Contains(s))
            {
                if (_selection.Count >= MaxSelected)
                {
                    UpdateChosenBar(true);   // the "4 / 4 selected" hint turns orange
                    SetStatus(string.Format("Not added: {0}. {1} students are already selected (one per tray slot) — remove one (✕) first.",
                        Describe(s), MaxSelected));
                    System.Media.SystemSounds.Beep.Play();
                    return false;
                }
                _selection.Add(s);
            }
            _current = s;
            OnSelectionChanged();
            return true;
        }

        /// <summary>✕ on a chip: the student leaves the selection; the first one left (if any) is shown.</summary>
        private void RemoveFromSelection(Student s)
        {
            if (!_selection.Remove(s)) return;
            if (_current == s) _current = _selection.FirstOrDefault();
            OnSelectionChanged();
        }

        /// <summary>
        /// Shows <paramref name="s"/> (◀ ▶, the full-screen preview, the next student after an RFID upload). A selected
        /// student just comes to the front; any other one takes the slot of the student shown now, so the other slots stay.
        /// </summary>
        private void MoveTo(Student s)
        {
            if (s == null) return;
            if (!_selection.Contains(s))
            {
                int slot = _current == null ? -1 : _selection.IndexOf(_current);
                if (slot >= 0) _selection[slot] = s;
                else if (_selection.Count < MaxSelected) _selection.Add(s);
                else _selection[_selection.Count - 1] = s;
            }
            _current = s;
            OnSelectionChanged();
        }

        /// <summary>Click on a preview tile: one student = print that side; two or more = show that slot's student.</summary>
        private void OnTileClick(int tile)
        {
            if (_selection.Count > 1) { if (tile < _selection.Count) MoveTo(_selection[tile]); }
            else if (tile < 2) _sideTabs.SelectedIndex = tile;
        }

        private void OnTileDoubleClick(int tile)
        {
            bool enlarge = Session.Can(Permission.CardPreview);   // without it a double-click only picks the student, quietly
            if (_selection.Count > 1)
            {
                if (tile >= _selection.Count) return;   // empty slot
                MoveTo(_selection[tile]);
                if (enlarge) ShowFullScreen(PrintFront ? PreviewSide.Front : PreviewSide.Back);
            }
            else if (tile < 2 && enlarge) ShowFullScreen(tile == 0 ? PreviewSide.Front : PreviewSide.Back);
        }

        private void OnSelectionChanged()
        {
            UpdatePreview();
            UpdateChosenBar();
            UpdateStudentInfo();
            UpdateSlotHint();
            UpdateCount();
            UpdateRfidPanel();
            UpdateStepButtons();
        }

        /// <summary>
        /// Students ◀ ▶ and the full-screen / 3D previews step through: the search (or Gallery) matches when they include
        /// the previewed student, else every loaded student.
        /// </summary>
        private List<Student> BrowseList()
        {
            return _current == null || _view.Contains(_current) ? _view : _students;
        }

        private void StepStudent(int delta)
        {
            List<Student> list = BrowseList();
            if (list.Count == 0) return;
            int i = _current == null ? (delta > 0 ? 0 : list.Count - 1) : list.IndexOf(_current) + delta;
            if (i < 0 || i >= list.Count) return;
            MoveTo(list[i]);
        }

        private void UpdateStepButtons()
        {
            if (_btnPrev == null) return;
            List<Student> list = BrowseList();
            int i = _current == null ? -1 : list.IndexOf(_current);
            _btnPrev.Enabled = list.Count > 0 && i != 0;
            _btnNext.Enabled = list.Count > 0 && i < list.Count - 1;
        }

        // ---------- Search matches under the box ----------
        /// <summary>Lists the matching students under the search box (or hides the list).</summary>
        private void ShowSuggestions(bool show)
        {
            if (_suggest == null) return;
            if (!show || !_txtSearch.Focused)
            {
                _suggest.Visible = false;
                return;
            }

            int shown = Math.Min(_view.Count, MaxSuggestions);
            _suggest.BeginUpdate();
            _suggest.Items.Clear();
            if (_view.Count == 0)
                _suggest.Items.Add(_students.Count == 0
                    ? Lang.T("No students loaded yet. Click Import… to load them (Ctrl+L).")
                    : Lang.F("No students match “{0}”.", _txtSearch.Text.Trim()));
            for (int i = 0; i < shown; i++) _suggest.Items.Add(_view[i]);
            if (_view.Count > shown)
                _suggest.Items.Add(Lang.F("{0} more — type more of the ID or name to narrow the list.", (_view.Count - shown).ToString("N0")));

            int at = _current == null ? -1 : _view.IndexOf(_current);
            _suggest.SelectedIndex = shown == 0 ? -1 : at >= 0 && at < shown ? at : 0;
            _suggest.EndUpdate();

            PlaceSuggestions();
            _suggest.Visible = true;
            _suggest.BringToFront();
        }

        /// <summary>Puts the match list right under the search box, as tall as its items (within the preview card).</summary>
        private void PlaceSuggestions()
        {
            Control host = _suggest.Parent;
            if (host == null) return;
            Point at = host.PointToClient(_search.Parent.PointToScreen(new Point(_search.Left, _search.Bottom + 2)));
            int room = Math.Max(_suggest.ItemHeight + 2, host.ClientSize.Height - at.Y - 6);
            int height = Math.Min(room, Math.Max(1, _suggest.Items.Count) * _suggest.ItemHeight + 2);
            _suggest.SetBounds(at.X, at.Y, _search.Width, height);
        }

        private void MoveSuggestion(int delta)
        {
            int students = Math.Min(_view.Count, MaxSuggestions);
            if (students == 0) return;
            int i = _suggest.SelectedIndex < 0 ? (delta > 0 ? 0 : students - 1) : _suggest.SelectedIndex + delta;
            _suggest.SelectedIndex = Math.Max(0, Math.Min(students - 1, i));
        }

        private void PickSuggestion(int index)
        {
            var s = index >= 0 && index < _suggest.Items.Count ? _suggest.Items[index] as Student : null;
            if (s == null) return;   // a hint line ("No students match…")
            if (!AddStudent(s)) return;   // already 2 selected: the list stays open, the hint says why
            _suggest.Visible = false;
            _txtSearch.Focus();
            _txtSearch.SelectAll();   // typing again starts a new search
        }

        private void OnSearchKeyDown(object sender, KeyEventArgs e)
        {
            bool open = _suggest.Visible;
            switch (e.KeyCode)
            {
                case Keys.Down:
                    if (open) MoveSuggestion(1);
                    else ShowSuggestions(true);
                    break;
                case Keys.Up:
                    if (open) MoveSuggestion(-1);
                    break;
                case Keys.PageDown:
                case Keys.PageUp:
                    int dir = e.KeyCode == Keys.PageDown ? 1 : -1;
                    if (open) MoveSuggestion(dir * Math.Max(1, _suggest.ClientSize.Height / _suggest.ItemHeight - 1));
                    else StepStudent(dir);
                    break;
                case Keys.Enter:
                    if (open) PickSuggestion(_suggest.SelectedIndex);
                    else ShowSuggestions(true);
                    break;
                case Keys.Escape:
                    // Closes the matches, then clears the search, then ends a Gallery pick
                    if (open) _suggest.Visible = false;
                    else if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                    else ClearGalleryPick();
                    break;
                default:
                    return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        /// <summary>One match: the ID in bold, then name (EN), name (KH) and faculty; hint lines in muted text.</summary>
        private void DrawSuggestion(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _suggest.Items.Count) return;
            Graphics g = e.Graphics;
            object item = _suggest.Items[e.Index];
            var s = item as Student;
            bool selected = s != null && (e.State & DrawItemState.Selected) != 0;
            bool chosen = s != null && _selection.Contains(s);
            bool blocked = s != null && !chosen && _selection.Count >= MaxSelected;   // can't be added: the selection is full
            using (var b = new SolidBrush(selected ? AccentSoft : Surface)) g.FillRectangle(b, e.Bounds);

            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                          TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            Rectangle r = Rectangle.Inflate(e.Bounds, -12, 0);
            if (s == null)
            {
                TextRenderer.DrawText(g, item.ToString(), CaptionFont, r, TextMuted, flags);
                return;
            }

            string id = s.StudentId ?? "";
            int idWidth = Math.Min(r.Width, TextRenderer.MeasureText(g, id, SemiFont, r.Size, flags).Width);
            TextRenderer.DrawText(g, id, SemiFont, new Rectangle(r.X, r.Y, idWidth, r.Height),
                blocked ? TextMuted : selected ? Accent : TextMain, flags);

            string rest = string.Join("  ·  ", new[] { s.NameEn, s.NameKh, s.Faculty }.Where(t => !string.IsNullOrWhiteSpace(t)));
            var restBox = new Rectangle(r.X + idWidth + 10, r.Y, Math.Max(0, r.Width - idWidth - 10 - 24), r.Height);   // 24 = ✓
            TextRenderer.DrawText(g, rest, UiFont, restBox, selected && !blocked ? Accent : TextMuted, flags);
            if (chosen)
                Theme.DrawIcon(g, Theme.IcoCheck, 12f, Accent, new RectangleF(e.Bounds.Right - 30, e.Bounds.Y, 24, e.Bounds.Height));
        }

        private static bool Matches(Student s, string q)
        {
            return Has(s.StudentId, q) || Has(s.NameKh, q) || Has(s.NameEn, q) || Has(s.Faculty, q);
        }

        private static bool Has(string value, string q)
        {
            return value != null && value.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Student card: the previewed student's details, or how to pick one. Without the Student Card permission the details
        /// stay hidden (again after a permission change: MainForm.Roles.cs › ReloadPermissions).
        /// </summary>
        private void UpdateStudentInfo()
        {
            if (_studentFacts == null) return;
            Student s = _current;
            bool allowed = Session.Can(Permission.StudentCard);
            _studentFacts.Visible = s != null && allowed;
            _lblNoStudent.Visible = !_studentFacts.Visible;
            if (s != null && !allowed)
            {
                _lblNoStudent.Text = "The student's details are hidden.\n\n" +
                                     "Ask the administrator for the Student Card permission to see them.";
                return;
            }
            if (s == null)
            {
                _lblNoStudent.Text = _students.Count == 0 && _loaded.Count > 0
                    ? "The SQL data filter keeps none of the loaded students.\n\n" +
                      "Change it or turn it off with the bar above the card preview, or Data › SQL Data Filter… (Ctrl+Shift+Q)."
                    : _students.Count == 0
                    ? "No students loaded yet.\n\nClick  Import Students…  in the sidebar (Ctrl+L) to load them from Excel, CSV, API or SQL Server.\n" +
                      "No list yet? Save an Excel template there to fill in.\n\nNew to Card Studio? Press F1 for the user guide."
                    : "No student selected.\n\nSearch for a student above the card preview (Ctrl+F) to see their card,\n" +
                      "or click  View List  to choose students in the Gallery.";
                return;
            }

            SetFact("StudentId", s.StudentId);
            SetFact("Gender", s.Gender);
            SetFact("NameKh", s.NameKh);
            SetFact("NameEn", s.NameEn);
            SetFact("DateOfBirth", s.DateOfBirth);
            SetFact("ValidUntil", s.ValidUntil);
            SetFact("Faculty", s.Faculty);
            SetFact("Level", s.Level);
            SetFact("Generation", s.Generation);

            DateTime printed;
            bool done = _lastPrinted.TryGetValue((s.StudentId ?? "").Trim(), out printed);
            SetFact("Printed", done ? AppDate.FormatWithTime(printed) : Lang.T("Not printed yet"));
            _factValues["Printed"].ForeColor = done ? Success : Warning;

            StudentTagEntry entry;
            bool tagged = _studentTags.TryGetValue((s.StudentId ?? "").Trim(), out entry) && entry.Tags.Count > 0;
            Label tags = _factValues["Tags"];
            tags.Text = tagged ? string.Join("  ·  ", entry.Tags) : Lang.T("No tag  ·  click to add");
            tags.ForeColor = tagged ? TagColors.Ink(TagColors.Of(_studentTagColors, entry.Tags[0])) : TextMuted;   // first tag's colour
            _tip.SetToolTip(tags, (tagged ? tags.Text + "\n" : "") + Lang.T("Click to add or remove tags (Student Tags, Ctrl+Shift+J)"));
        }

        private void SetFact(string key, string value)
        {
            Label label = _factValues[key];
            label.Text = string.IsNullOrWhiteSpace(value) ? "–" : value.Trim();
            _tip.SetToolTip(label, label.Text);   // the whole value when it is cut off
        }

        private void UpdateCount()
        {
            if (_lblCount == null) return;
            // Short, so the Student card title keeps its room (matches and the selection show elsewhere)
            _lblCount.Text = string.Format("{0} students", _students.Count);

            bool narrowed = _dataFilter.Narrows && _loaded.Count > 0;
            _sumStudents.Text = _loaded.Count == 0 ? "No list loaded"
                : narrowed ? string.Format("{0} of {1} students", _students.Count.ToString("N0"), _loaded.Count.ToString("N0"))
                : string.Format("{0} students", _students.Count.ToString("N0"));
            string detail = _students.Count == 0 ? ""
                : _picked != null ? _view.Count.ToString("N0") + " chosen in the Gallery"
                : _view.Count != _students.Count ? _view.Count.ToString("N0") + " match the search"
                : _source.Length > 0 ? "from " + _source : "";
            if (narrowed && _dataFilter.On) detail = string.Format("SQL data filter: {0}", _dataFilter.Short()) + (detail.Length > 0 ? "\n" + detail : "");
            if (_dataFilter.ScanId != null) detail = Lang.F("Phone scan: {0}", _dataFilter.ScanId) + (detail.Length > 0 ? "\n" + detail : "");
            _tip.SetTip(_sumStudents, (detail.Length > 0 ? detail + "\n" : "") + "Open the student gallery (Ctrl+G)");
            SetMenuBadge(_miGallery, _students.Count > 0 ? _students.Count.ToString("N0") : null);
            UpdateDataFilterBar();
        }

        // ===================== SQL data filter =====================

        /// <summary>
        /// A newly loaded list: every student is kept in <see cref="_loaded"/>, and the app works with the ones the SQL data
        /// filter keeps (all of them while it is off). The caller runs <see cref="ApplyFilter"/> next.
        /// </summary>
        private void SetLoaded(List<Student> loaded)
        {
            _loaded = loaded ?? new List<Student>();
            _students = _dataFilter.Apply(_loaded);
            RefreshDashboard();
            if (_dataFilter.Error != null)   // the loader's own status message follows: keep the error in the bell (and the bar)
                _notices.Add(NoticeKind.Warning, Lang.T("SQL data filter error"),
                    Lang.T(string.Format("SQL data filter error: {0}", _dataFilter.Error.Replace("\n", "  "))), EditDataFilter);
        }

        /// <summary>Data › SQL Data Filter… (Ctrl+Shift+Q): write, change or turn off the SQL that narrows the whole app's list.</summary>
        private void EditDataFilter()
        {
            EditDataFilter(null);
        }

        /// <param name="initial">The SQL the editor opens with ("" = empty, for a new script); null = the filter's own SQL.</param>
        private void EditDataFilter(string initial)
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            if (_loaded.Count == 0)
            {
                AppDialog.Show(this, "Load a student list first (Import Students…, Ctrl+L): the SQL data filter chooses from its students.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _dataFilter.Refresh();   // HasPhoto / Printed as they are now, also in the editor's count
            bool byScan = _dataFilter.ByScan;
            string sql = PdfSqlFilterForm.AskGlobal(this, initial ?? _dataFilter.Sql, _loaded, _dataFilter.Columns(_loaded), ref byScan);
            if (sql == null) return;   // cancelled
            bool scanChanged = byScan != _dataFilter.ByScan;
            _dataFilter.Set(sql);      // "" (Clear filter) turns it off
            _dataFilter.ByScan = byScan;
            SaveSettings(false);
            ReapplyDataFilter(false);
            if (scanChanged && _dataFilter.Error == null) ShowFilterByScanStatus();
        }

        /// <summary>
        /// Data › SQL Scripts ▸: the user's saved scripts (written and saved in the SQL Data Filter editor, or as .sql files
        /// in the scripts folder). Clicking one makes it the SQL data filter; the one in use is ticked. Read each time it opens.
        /// </summary>
        private ToolStripMenuItem BuildScriptsMenu()
        {
            ToolStripMenuItem menu = ThemedMenu.SubMenu("SQL Scripts");
            menu.Padding = new Padding(0, 3, 0, 3);
            menu.ToolTipText = "Your saved SQL scripts: click one to use it as the SQL data filter";
            Image icon = MenuIcon(Theme.IcoDocument);
            if (icon != null)
            {
                menu.Image = icon;
                menu.ImageScaling = ToolStripItemImageScaling.None;
            }
            var drop = (ToolStripDropDownMenu)menu.DropDown;
            drop.ShowCheckMargin = true;
            drop.ShowItemToolTips = true;
            menu.DropDownItems.Add(new ToolStripMenuItem("…"));   // a sub-menu needs an item to open; filled on opening
            menu.DropDownOpening += (s, e) => FillScriptsMenu(menu.DropDownItems);
            return menu;
        }

        private void FillScriptsMenu(ToolStripItemCollection items)
        {
            items.Clear();
            items.Add(ThemedMenu.Item(Lang.T("Show as cards…") + "\tCtrl+Shift+K", ShowScriptCards));
            items.Add(new ToolStripSeparator());
            List<SqlScript> scripts = SqlScriptStore.List();
            string inUse = _dataFilter.On ? SqlScript.Normalize(_dataFilter.Sql) : null;
            for (int i = 0; i < scripts.Count; i++)
            {
                SqlScript script = scripts[i];
                if (i > 0 && scripts[i - 1].Pinned && !script.Pinned) items.Add(new ToolStripSeparator());   // after the pinned ones
                SqlScript chosen = script;
                ToolStripMenuItem item = ThemedMenu.Item((script.Pinned ? "★  " : "") + script.Name, () => UseScript(chosen));
                item.Checked = inUse != null && SqlScript.Normalize(script.Sql) == inUse;
                item.ToolTipText = script.Sql;
                items.Add(item);
            }
            if (scripts.Count == 0)
                items.Add(ThemedMenu.Item(Lang.T("No scripts yet: write one in SQL Data Filter…, then Save as…"), () => { }, false));
            items.Add(new ToolStripSeparator());
            items.Add(ThemedMenu.Item(Lang.T("Write or manage scripts…") + "\tCtrl+Shift+Q", EditDataFilter));
            items.Add(ThemedMenu.Item(Lang.T("Open the scripts folder"), OpenScriptsFolder));
            items.Add(ThemedMenu.Item(Lang.T("Add the sample scripts"), AddSampleScripts));
            if (_dataFilter.On) items.Add(ThemedMenu.Item(Lang.T("Turn off the SQL data filter"), TurnOffDataFilter));
        }

        /// <summary>
        /// Data › SQL Scripts › Show as cards (Ctrl+Shift+K): every saved script as a card with the number of students it
        /// keeps; clicking a card makes it the SQL data filter.
        /// </summary>
        private void ShowScriptCards()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            _dataFilter.Refresh();   // HasPhoto / Printed as they are now, also in the cards' counts
            string sql;
            ScriptChoice choice = ScriptGalleryForm.Ask(this, true, _loaded, _dataFilter.Columns(_loaded),
                _dataFilter.On ? _dataFilter.Sql : null, out sql);
            switch (choice)
            {
                case ScriptChoice.Use:
                    _dataFilter.Set(sql);
                    SaveSettings(false);
                    ReapplyDataFilter(false);
                    break;
                case ScriptChoice.Edit:
                    EditDataFilter(sql);
                    break;
                case ScriptChoice.TurnOff:
                    TurnOffDataFilter();
                    break;
            }
        }

        /// <summary>A saved script becomes the SQL data filter (read again from its file, in case it was edited meanwhile).</summary>
        private void UseScript(SqlScript script)
        {
            SqlScript fresh = SqlScriptStore.Find(script.Name) ?? script;
            if (string.IsNullOrWhiteSpace(SqlScript.Normalize(fresh.Sql)))
            {
                SetStatus("SQL data filter error: the script \"" + fresh.Name + "\" has no SQL");
                return;
            }
            _dataFilter.Set(fresh.Sql);
            SaveSettings(false);
            ReapplyDataFilter(true);
        }

        /// <summary>SQL Scripts › Add the sample scripts: puts back the samples that are missing; changed ones are kept.</summary>
        private void AddSampleScripts()
        {
            int written;
            try
            {
                written = SqlScriptSamples.InstallMissing();
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }
            SetStatus(written == 0
                ? string.Format("All {0} sample scripts are already in Data › SQL Scripts.", SqlScriptSamples.Count)
                : string.Format("Added {0} sample script(s) to Data › SQL Scripts.", written));
        }

        private void OpenScriptsFolder()
        {
            try
            {
                Directory.CreateDirectory(SqlScriptStore.Folder);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + SqlScriptStore.Folder + "\"");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        /// <summary>Bar › Turn off: every loaded student again; the SQL is kept for next time.</summary>
        private void TurnOffDataFilter()
        {
            if (!_dataFilter.On) return;
            _dataFilter.TurnOff();
            SaveSettings(false);
            ReapplyDataFilter(false);
        }

        /// <summary>
        /// Runs the SQL data filter on the loaded list again (after it changed, or Refresh for new photos / printed cards).
        /// The search, a Gallery pick and the selection then follow the new list.
        /// </summary>
        private void ReapplyDataFilter(bool refresh)
        {
            _filterNameSql = null;   // the SQL (or a script's name) may have changed: look the name up again
            if (refresh) _dataFilter.Refresh();
            _students = _dataFilter.Apply(_loaded);
            RefreshDashboard();
            ApplyFilter();
            UpdateStudentInfo();
            UpdatePreview();
            if (_dataFilter.Error != null) SetStatus(string.Format("SQL data filter error: {0}", _dataFilter.Error.Replace("\n", "  ")));
            else if (_dataFilter.On && _loaded.Count == 0)
                SetStatus(string.Format("SQL data filter on: it is used for the next student list loaded · {0}", _dataFilter.Short()));
            else if (_dataFilter.On) SetStatus(string.Format("SQL data filter on: {0} of {1} students are used · {2}",
                _students.Count, _loaded.Count, _dataFilter.Short()));
            else SetStatus(string.Format("SQL data filter off: all {0} students are used.", _loaded.Count));
        }

        /// <summary>
        /// Name of the saved script whose SQL is the data filter, for the bar's label; null when the SQL is not a saved
        /// script (the label then shows the SQL). Kept until the SQL changes, so typing in the search reads no files.
        /// </summary>
        private string DataFilterName()
        {
            string sql = SqlScript.Normalize(_dataFilter.Sql);
            if (_filterNameSql == sql) return _filterName;
            _filterNameSql = sql;
            _filterName = null;
            try
            {
                SqlScript match = SqlScriptStore.List().FirstOrDefault(x => SqlScript.Normalize(x.Sql) == sql);
                if (match != null) _filterName = match.Name;
            }
            catch (Exception)
            {
                // scripts folder unreadable: show the SQL instead
            }
            return _filterName;
        }

        /// <summary>
        /// Shows / hides the bar under the search and ticks the Data menu command. While a phone scan narrows the list, the bar
        /// names the student and offers Show all in place of the SQL buttons.
        /// </summary>
        private void UpdateDataFilterBar()
        {
            UpdateRfidScanTick();   // ticking the filter unticks it
            if (_dataBar == null) return;
            bool sqlOn = _dataFilter.On, scanned = _dataFilter.ScanId != null;
            bool show = (sqlOn || _dataFilter.ByScan) && _loaded.Count > 0;
            if (show)
            {
                bool error = _dataFilter.Error != null;
                string sqlText = sqlOn ? DataFilterName() ?? _dataFilter.Short() : null;
                _lblDataFilter.Text = error
                    ? Lang.F("SQL data filter error: {0}", _dataFilter.Error.Replace("\n", "  "))
                    : scanned ? Lang.F("Phone scan: {0}", _dataFilter.ScanId) + (sqlOn ? "  ·  " + sqlText : "")
                    : sqlText ?? ScanWaitingText();
                _lblDataFilter.ForeColor = error ? Danger : Accent;
                _tip.SetTip(_lblDataFilter, Lang.F("{0} of {1} students", _students.Count.ToString("N0"), _loaded.Count.ToString("N0"))
                    + (sqlOn ? "\n\n" + _dataFilter.Sql : "") + (_dataFilter.ByScan && !scanned ? "\n\n" + ScanWaitingText() : "")
                    + "\n\n" + Lang.T("Click to change the SQL data filter (Ctrl+Shift+Q)"));
                _btnFilterScripts.Visible = _btnFilterEdit.Visible = !scanned;
                _btnFilterRefresh.Visible = _btnFilterOff.Visible = sqlOn && !scanned;
                _btnScanAll.Visible = scanned;
                _chkByScan.Checked = _dataFilter.ByScan;
                _dataBar.Invalidate();
            }
            if (_dataBar.Visible != show) _dataBar.Visible = show;
            if (_miDataFilter != null)
            {
                _miDataFilter.Checked = _dataFilter.On || _dataFilter.ByScan;
                SetMenuBadge(_miDataFilter, _dataFilter.Narrows && _loaded.Count > 0 ? _students.Count.ToString("N0") : null);
            }
        }

        // ===================== Settings =====================
        /// <summary>Fills the printer list with card printers only (or every printer when "Show all" is ticked).</summary>
        private void LoadPrinters()
        {
            _loading = true;
            _chkAllPrinters.Checked = _settings.ShowAllPrinters;
            _cboPrinter.Items.Clear();
            foreach (string name in PrinterSettings.InstalledPrinters)
            {
                if (_settings.ShowAllPrinters || _settings.IsCardPrinter(name))
                    _cboPrinter.Items.Add(name);
            }

            string target = _settings.PrinterName;
            if (string.IsNullOrEmpty(target) || !_cboPrinter.Items.Contains(target))
            {
                List<string> names = _cboPrinter.Items.Cast<string>().ToList();
                target = names.FirstOrDefault(_settings.IsCardPrinter) ?? names.FirstOrDefault();
            }
            if (target != null) _cboPrinter.SelectedItem = target;
            ApplyPrintSetupPermission();   // the printer box: something to choose, and the Print Setup permission
            _loading = false;

            if ((_settings.PrinterName ?? "") != (target ?? ""))
            {
                _settings.PrinterName = target ?? "";
                _settings.DevModeBase64 = ""; // driver settings belonged to another printer
            }

            if (target == null)
                SetStatus("No card printer found (" + _settings.CardPrinterKeywords +
                          "). Install the Epson L8050 driver, or tick \"Show all\".");
        }

        private void OnPrinterChanged()
        {
            if (_loading || !Session.Can(Permission.PrintSetup)) return;   // the box is disabled without it anyway
            string name = _cboPrinter.SelectedItem as string;
            if (name == null || name == _settings.PrinterName) return;

            _settings.PrinterName = name;
            _settings.DevModeBase64 = "";
            SaveSettings(false);
            UpdatePageInfo();
        }

        private void ApplySettingsToUi()
        {
            _loading = true;   // the controls below must not write back into _settings half-way
            PointF slot = _settings.SlotPosition(_editSlot);
            _numSlotX.Value = Clamp(_numSlotX, slot.X);
            _numSlotY.Value = Clamp(_numSlotY, slot.Y);
            _segSlots.SelectedIndex = (int)_settings.SlotMode;
            _chkRotateBack.Checked = _settings.RotateBack180;
            _chkRotateFront.Checked = _settings.RotateFront180;
            _segOrientation.SelectedIndex = (int)_settings.CardOrientation;
            _loading = false;
        }

        private static decimal Clamp(NumericUpDown box, float value)
        {
            decimal v = (decimal)value;
            if (v < box.Minimum) return box.Minimum;
            if (v > box.Maximum) return box.Maximum;
            return v;
        }

        private void ReadUiToSettings()
        {
            _settings.SetSlotPosition(_editSlot, (float)_numSlotX.Value, (float)_numSlotY.Value);
            if (_segSlots.SelectedIndex >= 0) _settings.SlotMode = (SlotMode)_segSlots.SelectedIndex;
            _settings.RotateBack180 = _chkRotateBack.Checked;
            _settings.RotateFront180 = _chkRotateFront.Checked;
            if (_segOrientation.SelectedIndex >= 0) _settings.CardOrientation = (CardOrientation)_segOrientation.SelectedIndex;
        }

        private void SaveSettings(bool notify)
        {
            if (_settingsReplaced) return;   // a restored backup is on disk: keep it
            ReadUiToSettings();
            try
            {
                _settings.Save();
                if (notify) SetStatus("Settings saved.");
            }
            catch (Exception ex)
            {
                if (notify) ShowError(ex);
            }
        }

        private void UpdatePageInfo()
        {
            if (string.IsNullOrEmpty(_settings.PrinterName))
            {
                _lblPage.Text = "No card printer selected.";
                _trayMap.PageMm = null;
                UpdateSlotHint();
                return;
            }
            var printer = new CardPrinter(_settings);
            try { _lblPage.Text = printer.DescribePage().Replace("  |  ", Environment.NewLine); }
            catch (Exception ex) { _lblPage.Text = ex.Message; }
            _trayMap.PageMm = printer.TryGetPageSizeMm();
            UpdateSlotHint();   // the page size decides whether slots 2 … 4 fit
        }

        /// <summary>Shows next to the Slots box how the selected cards will be split into tray loads.</summary>
        private void UpdateSlotHint()
        {
            if (_loading || _lblSlotHint == null || _segSlots.SelectedIndex < 0) return;
            ReadUiToSettings();

            int count = SelectedStudents().Count;
            var printer = new CardPrinter(_settings);
            string reason;
            int perLoad = printer.CardsPerLoad(count, out reason);
            int loads = (count + perLoad - 1) / perLoad;

            string text = count == 0 ? "" : string.Format("{0} card(s) → {1} tray load(s)", count, loads);
            if (_settings.SlotMode == SlotMode.Auto && count >= 2)
                text += perLoad >= 2 ? string.Format(", {0} per load", perLoad) : ", slot 1 only — slot 2 not usable";
            _lblSlotHint.Text = text;
            _lblSlotHint.ForeColor = reason != null ? Warning : TextMuted;

            // Map: fixed mode = its slots print, the rest are off. Auto = the slots the selection fills print, the other
            // usable ones are idle; slot 2 always shows (amber when it cannot be used), slots 3 / 4 only once set up.
            string why;
            bool auto = _settings.FixedSlots == 0;
            int usable = auto ? printer.UsableSlots(_trayMap.PageMm, out why) : _settings.FixedSlots;
            int printing = auto ? (count >= 2 ? perLoad : 1) : _settings.FixedSlots;
            var rects = new RectangleF[AppSettings.MaxSlots];
            var use = new TraySlotUse[AppSettings.MaxSlots];
            for (int i = 0; i < rects.Length; i++)
            {
                rects[i] = _settings.SlotRect(i);
                use[i] = i < printing ? TraySlotUse.InUse
                    : auto && (i < usable || i == 1) ? TraySlotUse.Idle
                    : TraySlotUse.Off;
            }
            _trayMap.SetSlots(rects, use);
            _sumSelected.Text = count == 0
                ? "Nothing selected"
                : string.Format("{0} selected  ·  {1} tray load(s)  ·  {2} side", count, loads, PrintFront ? "front" : "back");
            _tip.SetTip(_lblSlotHint, reason ?? "");
        }

        // ===================== Data =====================
        /// <summary>Opens the Import Students page; the source picked there is imported with the usual dialog.</summary>
        private void ShowImportPage()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            ImportSource choice;
            using (var form = new ImportStudentsForm(_students.Count, _source))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                choice = form.Choice;
            }

            switch (choice)
            {
                case ImportSource.Excel: ShowStudentFiles(StudentFileKind.Excel); break;
                case ImportSource.Csv: ImportCsv(); break;
                case ImportSource.Api: ImportApi(); break;
                case ImportSource.SqlServer: ConnectSqlServer(); break;
                case ImportSource.GoogleSheet: ImportGoogleSheet(); break;
                case ImportSource.ExcelTemplate: SaveExcelTemplate(); break;
            }
        }

        private void ImportCsv()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            using (var dlg = new OpenFileDialog { Filter = "CSV UTF-8 (*.csv)|*.csv", Title = Lang.T("Import students") })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) LoadStudents(dlg.FileName);
            }
        }

        /// <summary>Asks for the API address and token, downloads the students and shows them in the list.</summary>
        private void ImportApi()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            List<Student> loaded = null;
            string url = null;

            using (var dlg = new Form
            {
                Text = Lang.T("Import students from API"),
                ClientSize = new Size(560, 300),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                BackColor = Surface,
                Font = UiFont,
                Padding = new Padding(16)
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, BackColor = Surface };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (int i = 0; i < 5; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                var txtUrl = new TextBox { Dock = DockStyle.Fill, Text = _settings.ApiUrl ?? "", Margin = new Padding(0, 4, 0, 4) };
                txtUrl.HandleCreated += (s, e) => SetCueBanner(txtUrl, "https://example.edu.kh/api/students");

                string savedToken = _settings.ApiToken;
                var txtToken = new TextBox { Dock = DockStyle.Fill, Text = savedToken, UseSystemPasswordChar = true, Margin = new Padding(0, 4, 0, 4) };
                txtToken.HandleCreated += (s, e) => SetCueBanner(txtToken, "Optional — leave empty if the API is public");

                var chkShow = new CheckBox { Text = "Show token", AutoSize = true, Margin = new Padding(0, 2, 16, 0) };
                chkShow.CheckedChanged += (s, e) => txtToken.UseSystemPasswordChar = !chkShow.Checked;
                var chkRemember = new CheckBox
                {
                    Text = "Remember token on this PC (encrypted for this Windows user)",
                    AutoSize = true, Checked = savedToken.Length > 0, Margin = new Padding(0, 2, 0, 0)
                };
                var options = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                options.Controls.Add(chkShow);
                options.Controls.Add(chkRemember);

                var hint = new Label
                {
                    AutoSize = true, MaximumSize = new Size(410, 0), ForeColor = TextMuted, Font = CaptionFont,
                    Margin = new Padding(0, 8, 0, 0),
                    Text = "The API must return a JSON list of students (or CSV) using the CSV column names: NPIC-ID, " +
                           "name_kh, name_en, gender, dob, faculty, degree, gen_no, start_date, end_date.\n" +
                           "The token is sent as “Authorization: Bearer …”. Type “Header-Name: value” to use another header."
                };
                var lblBusy = new Label { AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 10, 0, 0) };

                layout.Controls.Add(FieldLabel("API address"), 0, 0);
                layout.Controls.Add(txtUrl, 1, 0);
                layout.Controls.Add(FieldLabel("Access token"), 0, 1);
                layout.Controls.Add(txtToken, 1, 1);
                layout.Controls.Add(options, 1, 2);
                layout.Controls.Add(hint, 1, 3);
                layout.Controls.Add(lblBusy, 1, 4);

                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, BackColor = Surface
                };
                Button btnCancel = MakeButton("Cancel", PillKind.Secondary, null);
                Button btnLoad = MakeButton("Load Students", PillKind.Primary, null);
                buttons.Controls.Add(btnCancel);
                buttons.Controls.Add(btnLoad);

                dlg.Controls.Add(layout);
                dlg.Controls.Add(buttons);
                Lang.Apply(dlg);
                dlg.AcceptButton = btnLoad;
                dlg.CancelButton = btnCancel;

                CancellationTokenSource cts = null;
                bool closeWhenDone = false;
                Action<bool> setBusy = busy =>
                {
                    txtUrl.Enabled = txtToken.Enabled = options.Enabled = btnLoad.Enabled = !busy;
                    dlg.UseWaitCursor = busy;
                    lblBusy.Text = busy ? "Downloading students…  (Cancel stops the download)" : "";
                };

                btnLoad.Click += async (s, e) =>
                {
                    if (cts != null) return;
                    cts = new CancellationTokenSource();
                    setBusy(true);
                    try
                    {
                        loaded = await ApiStudentLoader.LoadAsync(txtUrl.Text, txtToken.Text, cts.Token);
                        url = txtUrl.Text.Trim();
                        _settings.ApiUrl = url;
                        _settings.ApiToken = chkRemember.Checked ? txtToken.Text.Trim() : "";
                    }
                    catch (OperationCanceledException)
                    {
                        // Cancel pressed or dialog closed: nothing to report.
                    }
                    catch (Exception ex)
                    {
                        if (!closeWhenDone) ShowError(ex, dlg);
                    }
                    finally
                    {
                        cts.Dispose();
                        cts = null;
                        setBusy(false);
                    }

                    if (loaded != null) dlg.DialogResult = DialogResult.OK;
                    else if (closeWhenDone) dlg.DialogResult = DialogResult.Cancel;
                    else txtUrl.Focus();
                };

                btnCancel.Click += (s, e) =>
                {
                    if (cts != null) cts.Cancel();               // stop the download, keep the dialog open
                    else dlg.DialogResult = DialogResult.Cancel;
                };

                dlg.FormClosing += (s, e) =>
                {
                    if (cts == null) return;
                    // Closed (X / Alt+F4) while downloading: cancel first; the Load handler then closes the dialog.
                    e.Cancel = true;
                    closeWhenDone = true;
                    cts.Cancel();
                };

                if (dlg.ShowDialog(this) != DialogResult.OK || loaded == null) return;
            }

            ShowApiStudents(loaded, ApiSourceName(url));
        }

        /// <summary>Host of an API address for the status line ("example.edu.kh"), or the address itself.</summary>
        private static string ApiSourceName(string url)
        {
            Uri uri;
            return (Uri.TryCreate(url, UriKind.Absolute, out uri) ? uri.Host : url) ?? "";
        }

        /// <summary>Replaces the student list with the students downloaded from the web API.</summary>
        private void ShowApiStudents(List<Student> loaded, string source)
        {
            _source = source ?? "";
            SetLoaded(loaded);
            ApplyFilter();
            _settings.SetLastSource(AppSettings.SourceApi);
            SaveSettings(false);

            SetStatus(_loaded.Count == 0
                ? "Missing data: the API returned no students (" + source + ")"
                : string.Format("Loaded {0} student(s) from {1}", _loaded.Count, source));
        }

        /// <summary>Opens the Google Sheets page; on Import the list is replaced by the sheet's students.</summary>
        private void ImportGoogleSheet()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            List<Student> loaded;
            using (var form = new GoogleSheetForm(_settings))
            {
                loaded = form.ShowDialog(this) == DialogResult.OK ? form.Students : null;
            }
            if (loaded == null)
            {
                SaveSettings(false);   // keep the sheet link even when the page was closed without importing
                return;
            }
            ShowGoogleSheetStudents(loaded);
        }

        /// <summary>Replaces the student list with the students of the Google Sheet.</summary>
        private void ShowGoogleSheetStudents(List<Student> loaded)
        {
            _source = "Google Sheets";
            SetLoaded(loaded);
            ApplyFilter();
            _settings.SetLastSource(AppSettings.SourceGoogleSheet);
            SaveSettings(false);
            SetStatus(_loaded.Count == 0
                ? "Missing data: the Google Sheet has no students"
                : string.Format("Loaded {0} student(s) from Google Sheets", _loaded.Count));
        }

        /// <summary>Opens the SQL Server connection page; on Load Students the list is replaced by the database's students.</summary>
        private void ConnectSqlServer()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            List<Student> loaded;
            string source;
            using (var form = new SqlServerForm(_settings))
            {
                bool ok = form.ShowDialog(this) == DialogResult.OK;
                loaded = ok ? form.Students : null;
                source = form.SourceName;
            }
            SaveSettings(false);   // keep the connection details even when only Test Connection was used
            if (loaded != null) ShowSqlStudents(loaded, source);
        }

        /// <summary>Replaces the student list with the students read from SQL Server.</summary>
        private void ShowSqlStudents(List<Student> loaded, string source)
        {
            _source = string.IsNullOrEmpty(source) ? "SQL Server" : source;
            SetLoaded(loaded);
            ApplyFilter();
            _settings.SetLastSource(AppSettings.SourceSql);
            SaveSettings(false);
            SetStatus(_loaded.Count == 0
                ? "Missing data: the SQL query returned no students (" + source + ")"
                : string.Format("Loaded {0} student(s) from SQL Server {1}", _loaded.Count, source));
        }

        private void SaveExcelTemplate()
        {
            string path;
            using (var dlg = new SaveFileDialog
            {
                Filter = "Excel workbook (*.xlsx)|*.xlsx",
                Title = Lang.T("Save Excel template"),
                FileName = "students-template.xlsx",
                OverwritePrompt = true,
                // From Excel… lists the Excel folder: a template saved there shows up on that page.
                InitialDirectory = Directory.Exists(_settings.ExcelFolder) ? _settings.ExcelFolder : ""
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }

            try
            {
                ExcelTemplateWriter.Write(path);
            }
            catch (IOException ex)
            {
                AppDialog.Show(this, "Could not save the template:\n\n" + ex.Message +
                    "\n\nIf the file is open in Excel, close it and try again.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }

            SetStatus("Excel template saved: " + path);
            bool inExcelFolder = AppSettings.SameFolderPath(Path.GetDirectoryName(path), _settings.ExcelFolder);
            if (AppDialog.Show(this,
                    "Template saved.\n\nFill in the Students sheet (one student per row), save it, then click " +
                    "Import Students… → From Excel…" +
                    (inExcelFolder ? "" : "\n\nIt is not in the Excel folder, so the Excel Files page does not list it: " +
                                          "load it there with Open Other File…, or copy it in with Add Files….") +
                    "\n\nOpen it now?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { System.Diagnostics.Process.Start(path); }
                catch (Exception ex) { ShowError(ex); }   // e.g. no program associated with .xlsx
            }
        }

        /// <summary>Loads a student list from .xlsx or .csv (chosen by extension) and remembers it for next start.</summary>
        /// <summary>
        /// Load All Students on the CSV / Excel Files page: the files as one list, in order. A student whose NPIC-ID is in an
        /// earlier file is left out (selection, gallery picks and RFID go by ID); rows without an ID are all kept.
        /// Nothing changes when a file cannot be read. The next start does not reload them (only a single file is remembered).
        /// </summary>
        private void LoadStudents(IList<string> paths)
        {
            var loaded = new List<Student>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int duplicates = 0;
            foreach (string path in paths)
            {
                List<Student> part;
                try
                {
                    part = ExcelStudentLoader.IsExcelFile(path) ? ExcelStudentLoader.Load(path) : CsvStudentLoader.Load(path);
                }
                catch (Exception ex)
                {
                    ShowError(new IOException(Path.GetFileName(path) + ": " + ex.Message, ex));
                    return;
                }
                foreach (Student st in part)
                {
                    string id = (st.StudentId ?? "").Trim();
                    if (id.Length > 0 && !ids.Add(id)) { duplicates++; continue; }
                    loaded.Add(st);
                }
            }

            _source = string.Format("{0} files", paths.Count);
            SetLoaded(loaded);
            ApplyFilter();
            _settings.SetLastSource(AppSettings.SourceFiles, paths);   // the next start reloads all of them, not one
            SaveSettings(false);
            SetStatus(duplicates == 0
                ? string.Format("Loaded {0} student(s) from {1} files", _loaded.Count, paths.Count)
                : string.Format("Loaded {0} student(s) from {1} files; {2} already in an earlier file left out",
                    _loaded.Count, paths.Count, duplicates));
        }

        private void LoadStudents(string path)
        {
            try
            {
                _source = Path.GetFileName(path);
                SetLoaded(ExcelStudentLoader.IsExcelFile(path)
                    ? ExcelStudentLoader.Load(path)
                    : CsvStudentLoader.Load(path));
                ApplyFilter();
                _settings.SetLastSource(AppSettings.SourceFile);
                _settings.LastCsvPath = path;
                SaveSettings(false);
                SetStatus(string.Format("Loaded {0} student(s) from {1}", _loaded.Count, Path.GetFileName(path)));
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        /// <summary>Photo Folder page: shows the current folder and lets the user choose another one or open it.</summary>
        private void ShowPhotoFolderPage()
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            PhotoFolderAction choice;
            using (var form = new PhotoFolderForm(_settings.PhotoFolder, _students))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                choice = form.Choice;
            }

            switch (choice)
            {
                case PhotoFolderAction.Choose: ChoosePhotoFolder(); break;
                case PhotoFolderAction.Open: OpenPhotoFolder(); break;
                case PhotoFolderAction.GoogleDrive: ShowGoogleDrivePhotos(); break;
                case PhotoFolderAction.OneDrive: ShowOneDrivePhotos(); break;
            }
        }

        private void ChoosePhotoFolder()
        {
            using (var dlg = new FolderBrowserDialog
            {
                Description = Lang.T("Folder with photos named {StudentId}.jpg / .png"),
                SelectedPath = _settings.PhotoFolder
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _settings.PhotoFolder = dlg.SelectedPath;
                SaveSettings(false);
                UpdatePreview();
                SetStatus("Photo folder: " + dlg.SelectedPath);
            }
        }

        /// <summary>Opens the Google Drive Photos page; downloaded photos show on the cards straight away.</summary>
        private void ShowGoogleDrivePhotos()
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            ShowPhotoSync(new GoogleDrivePhotoSource(_settings));
        }

        /// <summary>Opens the OneDrive Photos page (a OneDrive folder synced to this PC).</summary>
        private void ShowOneDrivePhotos()
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            ShowPhotoSync(new OneDrivePhotoSource(_settings));
        }

        private void ShowPhotoSync(PhotoSource source)
        {
            int downloaded;
            using (var form = new PhotoSyncForm(_settings, _students, source))
            {
                form.ShowDialog(this);
                downloaded = form.Downloaded;
            }
            SaveSettings(false);   // the source's folder / key and a newly chosen photo folder
            if (downloaded == 0) return;
            UpdatePreview();
            SetStatus(string.Format("Downloaded {0} photo(s) from {1} to {2}", downloaded, source.Name, _settings.PhotoFolder));
        }

        /// <summary>
        /// Opens the photo folder in Windows Explorer to add, rename or delete images there.
        /// The selected student's photo is highlighted; with no folder set yet, asks for one first.
        /// </summary>
        private void OpenPhotoFolder()
        {
            if (string.IsNullOrEmpty(_settings.PhotoFolder) || !Directory.Exists(_settings.PhotoFolder))
            {
                if (AppDialog.Show(this, "No photo folder is set yet (or it no longer exists).\n\nChoose one now?",
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
                ChoosePhotoFolder();
                if (string.IsNullOrEmpty(_settings.PhotoFolder) || !Directory.Exists(_settings.PhotoFolder)) return;
            }

            Student s = CurrentStudent();
            string photo = s == null ? null : CardRenderer.FindPhoto(_settings.PhotoFolder, s.StudentId);
            try
            {
                if (photo != null && File.Exists(photo))
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + photo + "\"");
                else
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + _settings.PhotoFolder + "\"");
                _refreshOnActivate = true;
                SetStatus("Opened photo folder: " + _settings.PhotoFolder);
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        /// <summary>Opens the background-removal dialog for <paramref name="student"/>'s photo (null = the current student).</summary>
        private void RemovePhotoBackground(Student student = null)
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            Student s = student ?? CurrentStudent();
            if (s == null)
            {
                AppDialog.Show(this, "Search for a student first (Ctrl+F).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrEmpty(_settings.PhotoFolder) || !Directory.Exists(_settings.PhotoFolder))
            {
                AppDialog.Show(this, "Choose the photo folder first (Photo Folder… in the sidebar).", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (CardRenderer.FindPhoto(_settings.PhotoFolder, s.StudentId) == null &&
                BackgroundRemovalForm.FindOriginal(_settings.PhotoFolder, s.StudentId) == null)
            {
                AppDialog.Show(this, "No photo found for " + Describe(s) + ".\n\nExpected " + s.StudentId +
                    ".jpg / .png in:\n" + _settings.PhotoFolder, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            BackgroundRemovalForm dlg;
            Cursor = Cursors.WaitCursor;
            try { dlg = new BackgroundRemovalForm(_settings.PhotoFolder, s.StudentId); }
            catch (Exception ex) { ShowError(ex); return; }
            finally { Cursor = Cursors.Default; }

            using (dlg)
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                UpdatePreview();
                SetStatus(dlg.Restored
                    ? "Original photo restored: " + Path.GetFileName(dlg.SavedPath)
                    : "Background removed: " + Path.GetFileName(dlg.SavedPath) + "  (original kept in _original)");
            }
        }

        /// <summary>Opens the Edit Photo page (rotate, adjust, crop, background) for the current student's photo.</summary>
        private void EditPhoto()
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            Student s = CurrentStudent();
            if (s == null)
            {
                AppDialog.Show(this, "Search for a student first (Ctrl+F).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrEmpty(_settings.PhotoFolder) || !Directory.Exists(_settings.PhotoFolder))
            {
                AppDialog.Show(this, "Choose the photo folder first (Photo Folder… in the sidebar).", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (CardRenderer.FindPhoto(_settings.PhotoFolder, s.StudentId) == null &&
                BackgroundRemovalForm.FindOriginal(_settings.PhotoFolder, s.StudentId) == null)
            {
                AppDialog.Show(this, "No photo found for " + Describe(s) + ".\n\nExpected " + s.StudentId +
                    ".jpg / .png in:\n" + _settings.PhotoFolder, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            PhotoEditorForm dlg;
            Cursor = Cursors.WaitCursor;
            try { dlg = new PhotoEditorForm(_settings.PhotoFolder, s.StudentId, _settings); }
            catch (Exception ex) { ShowError(ex); return; }
            finally { Cursor = Cursors.Default; }

            using (dlg)
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                SaveSettings(false);   // the clothes used are remembered for the next student
                UpdatePreview();
                SetStatus(dlg.Restored
                    ? "Original photo restored: " + Path.GetFileName(dlg.SavedPath)
                    : "Photo saved: " + Path.GetFileName(dlg.SavedPath) + "  (original kept in _original)");
            }
        }

        /// <summary>Add Clothes to Photos: the chosen clothes on many photos at once, and on new photos automatically.</summary>
        private void ShowClothesBatch()
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            if (string.IsNullOrEmpty(_settings.PhotoFolder) || !Directory.Exists(_settings.PhotoFolder))
            {
                AppDialog.Show(this, "Choose the photo folder first (Photo Folder… in the sidebar).", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int dressed;
            using (var form = new ClothesBatchForm(BrowseList(), _settings))
            {
                form.ShowDialog(this);
                dressed = form.DressedCount;
            }
            SaveSettings(false);   // the clothes, place, background and "new photos" choice
            if (dressed == 0) return;
            UpdatePreview();
            SetStatus(Lang.F("Clothes added to {0} photos", dressed) + "  (" + Lang.T("originals kept in _original") + ")");
        }

        /// <summary>Card Template…: picks the card design; preview, full screen and printing use it from now on.</summary>
        private void ChooseCardTemplate()
        {
            if (!Allow(Permission.DesignCards)) return;   // MainForm.Roles.cs
            CardTemplate chosen;
            string designId;
            bool libraryChanged;
            using (var dlg = new CardTemplateForm(CurrentStudent(), _settings))
            {
                DialogResult result = dlg.ShowDialog(this);
                libraryChanged = dlg.DesignsChanged;
                if (result != DialogResult.OK)   // Cancel / Esc / ✕: the template stays
                {
                    if (libraryChanged) AfterDesignLibraryChanged();
                    if (dlg.OpenDesigner) ShowCardDesigner(dlg.DesignerDesignId, dlg.DesignerCreateNew, true);
                    return;
                }
                chosen = dlg.SelectedTemplate;
                designId = dlg.SelectedDesignId ?? "";
            }

            bool same = chosen == _settings.CardTemplate &&
                        (chosen != CardTemplate.Custom || string.Equals(designId, _settings.CustomDesignId, StringComparison.OrdinalIgnoreCase));
            if (same)
            {
                if (libraryChanged) AfterDesignLibraryChanged();
                return;
            }
            _settings.CardTemplate = chosen;
            if (chosen == CardTemplate.Custom) _settings.CustomDesignId = designId;
            SaveSettings(false);
            UpdatePreview();
            SetStatus("Card template: " + CurrentDesignName() + ". Preview and printing now use this design.");
        }

        /// <summary>
        /// Card Designer…: create or edit custom designs. Save &amp; Use prints with the open design.
        /// fromPicker = opened from Card Template…, which comes back afterwards so the updated list is shown.
        /// </summary>
        private void ShowCardDesigner() { ShowCardDesigner(null, false, false); }

        private void ShowCardDesigner(string designId, bool createNew, bool fromPicker)
        {
            if (!Allow(Permission.DesignCards)) return;   // MainForm.Roles.cs
            bool changed, use;
            string openId;
            using (var dlg = new CardDesignerForm(CurrentStudent(), _settings, designId, createNew))
            {
                dlg.ShowDialog(this);
                changed = dlg.Changed;
                use = dlg.UseDesign;
                openId = dlg.DesignId;
            }

            if (use)
            {
                _settings.CardTemplate = CardTemplate.Custom;
                _settings.CustomDesignId = openId;
                SaveSettings(false);
                UpdatePreview();
                SetStatus("Card design “" + CurrentDesignName() + "” saved. Preview and printing use it.");
                return;
            }
            if (changed)
            {
                AfterDesignLibraryChanged();
                SetStatus(_settings.CardTemplate == CardTemplate.Custom
                    ? "Card designs saved. Printing uses “" + CurrentDesignName() + "”."
                    : "Card designs saved. Pick one in Card Template… to print with it.");
            }
            if (fromPicker) ChooseCardTemplate();
        }

        /// <summary>After designs were saved or deleted: keep the printed design valid, then redraw the preview.</summary>
        private void AfterDesignLibraryChanged()
        {
            if (_settings.CardTemplate == CardTemplate.Custom && CustomCardStore.Find(_settings.CustomDesignId) == null)
            {
                // The design in use was deleted: print the newest one left, or go back to Classic.
                IList<CustomCardDesign> left = CustomCardStore.All();
                if (left.Count > 0) _settings.CustomDesignId = left[0].Id;
                else
                {
                    _settings.CardTemplate = CardTemplates.Default;
                    _settings.CustomDesignId = "";
                }
                SaveSettings(false);
            }
            UpdatePreview();
        }

        /// <summary>"Modern", or the name of the custom design in use.</summary>
        private string CurrentDesignName()
        {
            return _settings.CardTemplate == CardTemplate.Custom
                ? CustomCardStore.ForSettings(_settings).Name
                : CardTemplates.Find(_settings.CardTemplate).Name;
        }

        private void EditCardText()
        {
            if (!Allow(Permission.DesignCards)) return;   // MainForm.Roles.cs
            using (var dlg = new CardTextForm(_settings.CardText))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;   // Cancel / Esc / ✕: nothing changes
                _settings.CardText = dlg.Result;
            }
            SaveSettings(false);
            UpdatePreview();
            SetStatus("Card text saved.");
        }

        // ===================== Preview =====================
        /// <summary>Front and back of the picked student; empty tiles (with a hint) until a student is picked.</summary>
        /// <remarks>
        /// One student selected: their front | back, the side that prints outlined. Two or more: one tile per slot (slot 1 |
        /// slot 2, and slot 3 | slot 4 below with 3+), all on the side that prints (what one full tray load will look
        /// like), the student shown in the Student card outlined.
        /// </remarks>
        private void UpdatePreview()
        {
            Student s = CurrentStudent();
            int count = _selection.Count;
            bool slots = count > 1;
            ShowSlotRow2(count > 2);
            if (s == null)
            {
                _tiles[0].EmptyText = _students.Count == 0 && _loaded.Count > 0 ? "No student matches the SQL data filter"
                                    : _students.Count == 0 ? "No students loaded yet" : "Search for a student to see the card";
                _tiles[1].EmptyText = "Back side";
            }

            if (slots)
            {
                string side = Lang.T(PrintFront ? "Front" : "Back");
                for (int i = 0; i < MaxSelected; i++)
                {
                    string title = Lang.T("Slot " + (i + 1));
                    if (i < count)
                    {
                        SetCaption(i, title, side + " · " + Describe(_selection[i]));
                        _tip.SetTip(_tiles[i], "Slot " + (i + 1) + " · click to show this student · double-click to enlarge");
                    }
                    else
                    {
                        SetCaption(i, title, Lang.T("Empty slot"));
                        _tiles[i].EmptyText = "Empty slot";
                        _tip.SetTip(_tiles[i], "");
                    }
                }
            }
            else
            {
                SetCaption(0, Lang.T("Front"), "ព័ត៌មាននិស្សិត");
                SetCaption(1, Lang.T("Back"), "ព័ត៌មានវិទ្យាស្ថាន");
                _tip.SetTip(_tiles[0], "Click to print this side · double-click to enlarge");
                _tip.SetTip(_tiles[1], "Click to print this side · double-click to enlarge");
            }

            try
            {
                if (slots)
                {
                    for (int i = 0; i < MaxSelected; i++)
                        ReplaceImage(_tiles[i], i >= count ? null
                            : PrintFront ? CardRenderer.RenderFront(_selection[i], _settings) : CardRenderer.RenderBack(_settings));
                }
                else
                {
                    ReplaceImage(_tiles[0], s == null ? null : CardRenderer.RenderFront(s, _settings));
                    ReplaceImage(_tiles[1], s == null ? null : CardRenderer.RenderBack(_settings));
                    for (int i = 2; i < MaxSelected; i++) ReplaceImage(_tiles[i], null);
                }
            }
            catch (Exception ex)
            {
                SetStatus("Preview error: " + ex.Message);
            }
            UpdateTileHighlight();
            UpdateTileRfidButtons();
        }

        /// <summary>
        /// Student whose card <paramref name="tile"/> shows, for Copy RFID: one student = the front tile only (the back has
        /// no student on it); two or more = each slot's student. Null = none.
        /// </summary>
        private Student TileStudent(int tile)
        {
            if (_selection.Count > 1) return tile < _selection.Count ? _selection[tile] : null;
            return tile == 0 ? CurrentStudent() : null;
        }

        /// <summary>
        /// Under each tile with a student: Remove BG, and Copy RFID when the RFID file has a card for them (its tooltip
        /// names the card) and the user has the Copy RFID permission, else "No RFID card" in red. Nothing under a tile without
        /// a student. Again after a permission change (MainForm.Roles.cs › ReloadPermissions).
        /// </summary>
        private void UpdateTileRfidButtons()
        {
            for (int i = 0; i < MaxSelected; i++)
            {
                PillButton b = _capRfid[i];
                Label none = _capNoRfid[i];
                if (b == null || none == null) continue;
                Student s = TileStudent(i);
                string uid = s == null ? null : RfidSearch.CardNumber(_settings, s.StudentId);
                b.Visible = uid != null && Session.Can(Permission.CopyRfid);
                _tip.SetTip(b, uid == null ? "" : string.Format("Copy RFID card number {0} of {1} to the clipboard", uid, s.StudentId));
                PillButton bg = _capRemoveBg[i];
                if (bg != null)
                {
                    bg.Visible = s != null;
                    _tip.SetTip(bg, s == null ? "" : string.Format("Remove the background of {0}'s photo… (Ctrl+B)", s.StudentId));
                }
                PillButton paste = _capPaste[i];
                if (paste != null)
                {
                    paste.Visible = s != null && Session.Can(Permission.EditPhotos);
                    _tip.SetTip(paste, s == null ? "" : string.Format(
                        "Use the copied picture (a screenshot, Copy image in a browser) or a copied photo file as {0}'s photo. " +
                        "A photo it replaces is kept in _replaced", s.StudentId));
                }
                none.Text = Lang.T("No RFID card");
                none.Visible = s != null && uid == null;
                _tip.SetTip(none, none.Visible
                    ? string.Format("No RFID card is saved for {0}. Save one on Print setup → RFID.", s.StudentId) : "");
            }
        }

        /// <summary>Copy RFID under a tile: the card number saved for that tile's student, on the clipboard.</summary>
        private void CopyTileRfid(int tile)
        {
            if (!Allow(Permission.CopyRfid)) { UpdateTileRfidButtons(); return; }   // MainForm.Roles.cs
            Student s = TileStudent(tile);
            if (s == null) return;
            string uid = RfidSearch.CardNumber(_settings, s.StudentId);
            if (uid == null)
            {
                SetStatus(string.Format("No RFID card is saved for {0}.", s.StudentId));
                UpdateTileRfidButtons();   // the card was removed since the button was shown
                return;
            }
            CopyStudentText(s, "RFID", uid);
        }

        private void SetCaption(int tile, string titleText, string subText)
        {
            if (_capTitles[tile] == null) return;
            _capTitles[tile].Text = titleText;
            _capSubs[tile].Text = subText;
        }

        /// <summary>Violet outline: the side that prints (one student), or the student shown in the Student card (two or more).</summary>
        private void UpdateTileHighlight()
        {
            for (int i = 0; i < MaxSelected; i++)
            {
                _tiles[i].Highlight = _selection.Count > 1
                    ? i < _selection.Count && _current == _selection[i]
                    : i < 2 && (i == 0) == PrintFront;
            }
        }

        private static void ReplaceImage(PreviewTile box, Image image)
        {
            Image old = box.Image;
            box.Image = image;
            if (old != null) old.Dispose();
        }

        private Bitmap RenderSide(Student s, bool front)
        {
            // Turned to match the tray pocket (180° flip and/or 90° for a vertical card)
            return front
                ? CardPrinter.TrayImage(CardRenderer.RenderFront(s, _settings), _settings, _settings.RotateFront180)
                : CardPrinter.TrayImage(CardRenderer.RenderBack(_settings), _settings, _settings.RotateBack180);
        }

        // ===================== Copy card image to the clipboard =====================

        /// <summary>
        /// Copy Card Image: the current student's card — front, back, or both side by side — to the clipboard at print
        /// resolution, upright as on screen (not turned for the tray), ready to paste into Telegram, Word, Paint…
        /// The back needs no student. <paramref name="student"/> null = the current student.
        /// </summary>
        private void CopyCardImage(PreviewSide side, Student student = null)
        {
            if (!Allow(Permission.CardPreview)) return;   // MainForm.Roles.cs
            Student s = student ?? CurrentStudent();
            if (s == null && side != PreviewSide.Back)
            {
                SetStatus("Select a student first to copy the card image.");
                return;
            }

            try
            {
                using (Bitmap image = RenderCardImage(s, side))
                    CopyImageToClipboard(image);

                string what = side == PreviewSide.Front ? "Card front" : side == PreviewSide.Back ? "Card back" : "Card front and back";
                SetStatus(s == null
                    ? what + " copied to the clipboard."
                    : string.Format("{0} of {1} ({2}) copied to the clipboard.", what, s.NameEn, s.StudentId));
            }
            catch (ExternalException)
            {
                SetStatus("Could not copy the card image: the clipboard is in use by another app. Try again.");
            }
            catch (Exception ex)
            {
                SetStatus("Could not copy the card image: " + ex.Message);
            }
        }

        /// <summary>
        /// Right-click on a preview tile: copy the side it shows, or front + back. One student: tile 0 = front, 1 = back;
        /// two or more: each tile is a slot's student on the side that will print.
        /// </summary>
        private void ShowTileCopyMenu(int tile, Point at)
        {
            Student s;
            PreviewSide shown;
            if (_selection.Count > 1)
            {
                if (tile >= _selection.Count) return;   // empty slot
                s = _selection[tile];
                shown = PrintFront ? PreviewSide.Front : PreviewSide.Back;
            }
            else
            {
                if (tile > 1) return;
                s = CurrentStudent();
                shown = tile == 0 ? PreviewSide.Front : PreviewSide.Back;
            }
            if (s == null && shown == PreviewSide.Front) return;   // nothing shown
            bool images = Session.Can(Permission.CardPreview);     // Copy Card Image is a preview tool (MainForm.Roles.cs)
            if (s == null && !images) return;                       // the back alone: nothing else to copy

            ContextMenuStrip menu = ThemedMenu.Create();
            if (images)
            {
                menu.Items.Add(ThemedMenu.Item(Lang.T(shown == PreviewSide.Front ? "Copy front image" : "Copy back image"),
                    () => CopyCardImage(shown, s)));
                if (s != null)
                    menu.Items.Add(ThemedMenu.Item(Lang.T("Copy front + back image") + "\tCtrl+Alt+C", () => CopyCardImage(PreviewSide.Both, s)));
                if (s != null)
                    menu.Items.Add(ThemedMenu.Item(Lang.T("Copy Card with Message…") + "\tCtrl+Alt+M", () => ShowCardMessage(s, shown)));   // MainForm.CardMessage.cs
            }
            if (s != null && Session.Can(Permission.EditPhotos))
            {
                if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Paste Photo"), () => PastePhotoForStudent(s)));   // MainForm.PhotoPaste.cs
            }
            if (s != null)
            {
                string id = (s.StudentId ?? "").Trim();
                string name = (s.NameEn ?? "").Trim();
                string phone = StudentGroupsForm.PhoneOf(s);
                if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
                if (Session.Can(Permission.CopyNpicId))   // Copy NPIC-ID permission (MainForm.Roles.cs)
                    menu.Items.Add(id.Length > 0
                        ? ThemedMenu.Item(Lang.T("Copy NPIC-ID") + "\t" + id, () => CopyStudentText(s, "NPIC-ID", id))
                        : ThemedMenu.Item(Lang.T("Copy NPIC-ID") + "\t—", () => { }, false));   // greyed out: blank ID
                string rfid = RfidSearch.CardNumber(_settings, id);
                if (Session.Can(Permission.CopyRfid))   // Copy RFID permission (MainForm.Roles.cs)
                    menu.Items.Add(rfid != null
                        ? ThemedMenu.Item(Lang.T("Copy RFID") + "\t" + rfid, () => CopyStudentText(s, "RFID", rfid))
                        : ThemedMenu.Item(Lang.T("Copy RFID") + "\t—", () => { }, false));   // greyed out: no card saved
                // Copy Name / Copy Phone permissions: left out without them, like Copy NPIC-ID.
                if (Session.Can(Permission.CopyName))
                    menu.Items.Add(name.Length > 0
                        ? ThemedMenu.Item(Lang.T("Copy Name (English)") + "\t" + name, () => CopyStudentText(s, "Name", name))
                        : ThemedMenu.Item(Lang.T("Copy Name (English)") + "\t—", () => { }, false));   // greyed out: blank name
                if (Session.Can(Permission.CopyPhone))
                    menu.Items.Add(phone.Length > 0
                        ? ThemedMenu.Item(Lang.T("Copy Phone") + "\t" + phone, () => CopyStudentText(s, "Phone", phone))
                        : ThemedMenu.Item(StudentGroupsForm.HasPhoneColumn(s)   // greyed out: says why there is nothing to copy
                                ? Lang.T("Copy Phone") + "\t—"
                                : Lang.T("No phone column (Phone, Tel, Mobile…) in this list"),
                            () => { }, false));
            }
            menu.Closed += (o, e) => BeginInvoke((Action)menu.Dispose);   // after the clicked item has run
            menu.Show(_tiles[tile], at);
        }

        /// <summary>Puts one value of the student (English name, phone…) on the clipboard as text; <paramref name="what"/> names it in the status bar.</summary>
        private void CopyStudentText(Student s, string what, string text)
        {
            try
            {
                Clipboard.SetDataObject(text, true, 5, 100);   // retries while another app holds the clipboard
                string who = what == "NPIC-ID" ? s.NameEn : s.StudentId;   // the other way to tell which student it was
                SetStatus(string.Format("{0} \"{1}\" of {2} copied to the clipboard.", what, text, who));
            }
            catch (ExternalException)
            {
                string named = what == "RFID" || what == "NPIC-ID" ? what : what.ToLowerInvariant();
                SetStatus("Could not copy the " + named + ": the clipboard is in use by another app. Try again.");
            }
        }

        /// <summary>One side of the card, or front | back side by side on white with a gap between them. Caller disposes.</summary>
        private Bitmap RenderCardImage(Student s, PreviewSide side)
        {
            if (side == PreviewSide.Front) return CardRenderer.RenderFront(s, _settings);
            if (side == PreviewSide.Back) return CardRenderer.RenderBack(_settings);

            using (Bitmap front = CardRenderer.RenderFront(s, _settings))
            using (Bitmap back = CardRenderer.RenderBack(_settings))
            {
                int gap = Math.Max(front.Width, back.Width) / 20;   // ~5 % of a card
                var both = new Bitmap(front.Width + gap + back.Width, Math.Max(front.Height, back.Height));
                both.SetResolution(front.HorizontalResolution, front.VerticalResolution);
                using (Graphics g = Graphics.FromImage(both))
                {
                    g.Clear(Color.White);
                    g.DrawImage(front, new Rectangle(0, (both.Height - front.Height) / 2, front.Width, front.Height));
                    g.DrawImage(back, new Rectangle(front.Width + gap, (both.Height - back.Height) / 2, back.Width, back.Height));
                }
                return both;
            }
        }

        /// <summary>
        /// Puts an image on the clipboard twice: as PNG (keeps transparent corners; Word, Telegram, browsers read it) and as a
        /// plain bitmap flattened on white (Paint and older apps, which would show transparency as black).
        /// With a <paramref name="message"/>, also as text, and as RTF with the picture and the message (MainForm.CardMessage.cs).
        /// Retries a few times while another app holds the clipboard; throws <see cref="ExternalException"/> if it stays busy.
        /// </summary>
        private static void CopyImageToClipboard(Image image, string message = null)
        {
            var data = new DataObject();

            var png = new MemoryStream();   // the clipboard keeps the stream: not disposed here
            image.Save(png, System.Drawing.Imaging.ImageFormat.Png);
            png.Position = 0;
            data.SetData("PNG", false, png);
            if (!string.IsNullOrEmpty(message))
            {
                data.SetData(DataFormats.Rtf, false, CardMessageRtf(png.ToArray(), image.Size, image.HorizontalResolution, message));
                data.SetData(DataFormats.UnicodeText, true, message);
            }

            var flat = new Bitmap(image.Width, image.Height);
            flat.SetResolution(image.HorizontalResolution, image.VerticalResolution);
            using (Graphics g = Graphics.FromImage(flat))
            {
                g.Clear(Color.White);
                g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
            }
            data.SetData(DataFormats.Bitmap, true, flat);

            try
            {
                Clipboard.SetDataObject(data, true, 5, 100);   // copy = data stays after the app closes
            }
            finally
            {
                flat.Dispose();   // with copy = true the clipboard has its own copy by now
                png.Dispose();
            }
        }

        // ===================== Full-screen preview =====================
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (DashboardShown)
            {
                if (_dashView.HandleKey(keyData)) return true;
                if (keyData == Keys.Escape) { _viewTabs.SelectedIndex = (int)MainView.Cards; return true; }
            }
            if (ListShown)
            {
                if (_listView.HandleKey(keyData)) return true;
                if (keyData == Keys.Escape) { _viewTabs.SelectedIndex = (int)MainView.Cards; return true; }
            }
            if (TelegramShown)
            {
                if (_telegramView.HandleKey(keyData)) return true;
                if (keyData == Keys.Escape) { _viewTabs.SelectedIndex = (int)MainView.Cards; return true; }
            }
            if (CheckShown)
            {
                if (_checkView.HandleKey(keyData)) return true;
                if (keyData == Keys.Escape) { _viewTabs.SelectedIndex = (int)MainView.Cards; return true; }
            }
            switch (keyData)
            {
                case Keys.F1: ShowHelp(_students.Count == 0 ? HelpForm.Page.QuickStart : HelpForm.Page.Overview); return true;
                case Keys.F5: RefreshAllData(); return true;
                case Keys.F11: ShowFullScreen(PreviewSide.Both); return true;
                case Keys.Shift | Keys.F11: Show3DPreview(); return true;
                case Keys.Control | Keys.Shift | Keys.V: ShowDesignPreview(); return true;
                case Keys.Control | Keys.Alt | Keys.C: CopyCardImage(PreviewSide.Both); return true;
                case Keys.Control | Keys.Alt | Keys.M: ShowCardMessage(); return true;   // MainForm.CardMessage.cs
                case Keys.Control | Keys.Shift | Keys.T: ShowPdfDesigner(); return true;
                case Keys.Control | Keys.F: _txtSearch.Focus(); _txtSearch.SelectAll(); return true;
                case Keys.OemQuestion:   // "/" (MainForm.QuickSearch.cs); typed as usual in a text box
                case Keys.Divide:
                    if (IsTypingInText()) break;
                    BeginInvoke((Action)(() => ShowQuickSearch()));   // after this key press is done, so no "/" lands in the popup
                    return true;
                case Keys.Control | Keys.L: ShowImportPage(); return true;
                case Keys.Control | Keys.O: ImportCsv(); return true;
                case Keys.Control | Keys.E: ShowStudentFiles(StudentFileKind.Excel); return true;   // From Excel… = the Excel Files page
                case Keys.Control | Keys.I: ImportApi(); return true;
                case Keys.Control | Keys.D: ConnectSqlServer(); return true;
                case Keys.Control | Keys.Shift | Keys.D: ShowGoogleDrivePhotos(); return true;
                case Keys.Control | Keys.Shift | Keys.O: ShowOneDrivePhotos(); return true;
                case Keys.Control | Keys.Shift | Keys.G: ImportGoogleSheet(); return true;
                case Keys.Control | Keys.P: _sideTabs.SelectedIndex = 0; PrintSelected(); return true;   // always the front side
                case Keys.Control | Keys.Shift | Keys.P: PrintBacks(); return true;
                case Keys.Control | Keys.B: RemovePhotoBackground(); return true;
                case Keys.Control | Keys.R: EditPhoto(); return true;
                case Keys.Control | Keys.Shift | Keys.U: UploadStudentPhoto(); return true;
                case Keys.Control | Keys.V: if (PastePhotoFromClipboard(false)) return true; break;   // a copied photo (MainForm.PhotoPaste.cs)
                case Keys.Control | Keys.Shift | Keys.A: ShowClothesBatch(); return true;
                case Keys.Control | Keys.H: ShowPrintHistory(); return true;
                case Keys.Control | Keys.G: ShowGallery(); return true;
                case Keys.Control | Keys.Oemcomma: ShowAllSettings(); return true;
                case Keys.Control | Keys.Shift | Keys.F: ShowFolders(); return true;
                case Keys.Control | Keys.Shift | Keys.B: ShowBackup(); return true;
                case Keys.Control | Keys.Shift | Keys.C: ShowStudentFiles(StudentFileKind.Csv); return true;
                case Keys.Control | Keys.Shift | Keys.X: ShowStudentFiles(StudentFileKind.Excel); return true;
                case Keys.Control | Keys.Shift | Keys.S: ShowEnrollStudent(); return true;
                case Keys.Control | Keys.Shift | Keys.E: DriverSetup(); return true;
                case Keys.Control | Keys.Shift | Keys.R: ShowRfidList(); return true;
                case Keys.Control | Keys.Shift | Keys.J: ShowStudentTags(); return true;
                case Keys.Control | Keys.Shift | Keys.Q: EditDataFilter(); return true;
                case Keys.Control | Keys.Shift | Keys.W: ShowWorkspaces(); return true;
                case Keys.Control | Keys.Shift | Keys.K: ShowScriptCards(); return true;
                case Keys.Control | Keys.Shift | Keys.D1: ShowStudentReport(StudentReportMode.AllFiles); return true;
                case Keys.Control | Keys.Shift | Keys.D2: ShowStudentReport(StudentReportMode.ByFile); return true;
                case Keys.Control | Keys.Shift | Keys.D3: ShowStudentReport(StudentReportMode.ByFaculty); return true;
                case Keys.Control | Keys.Shift | Keys.D4: ShowStudentGroups(); return true;
                case Keys.Control | Keys.Shift | Keys.D5: ShowCardStock(); return true;
                case Keys.Control | Keys.Shift | Keys.D6: ShowStudentDashboard(); return true;
                case Keys.Control | Keys.Shift | Keys.D7: ShowCardCheck(); return true;
                case Keys.Control | Keys.Shift | Keys.M: ShowMobileLink(); return true;
                case Keys.Control | Keys.Shift | Keys.Y: ShowTelegramReader(); return true;
                case Keys.Control | Keys.Shift | Keys.I: ShowHelp(HelpForm.Page.SystemInfo); return true;
                case Keys.Control | Keys.U: ShowUpdates(); return true;
                case Keys.Control | Keys.Shift | Keys.L: SwitchLanguage(!Lang.Khmer); return true;
                case Keys.Control | Keys.Shift | Keys.N: ShowNotifications(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ShowFullScreen(PreviewSide side)
        {
            if (!Allow(Permission.CardPreview)) return;   // MainForm.Roles.cs
            List<Student> list = BrowseList();
            int index = Math.Max(0, list.IndexOf(_current));
            using (var form = new CardPreviewForm(list, index, _settings, side, _showGrid))
            {
                form.ShowDialog(this);
                SetPreviewGrid(form.ShowGrid);   // keep whatever was chosen in full screen
                AfterBrowsing(list, index, form.CurrentIndex);
            }
        }

        /// <summary>3D View: the current student's card as a real card that can be turned, flipped and zoomed.</summary>
        private void Show3DPreview()
        {
            if (!Allow(Permission.CardPreview)) return;   // MainForm.Roles.cs
            List<Student> list = BrowseList();
            int index = Math.Max(0, list.IndexOf(_current));
            using (var form = new CardPreview3DForm(list, index, _settings))
            {
                form.ShowDialog(this);
                AfterBrowsing(list, index, form.CurrentIndex);
            }
        }

        /// <summary>
        /// Preview &amp; PDF: the card design laid out on paper (A4 sheet with cut marks, or one card per page) for the
        /// current, selected or listed students, and Export PDF. Works with no students loaded (sample student).
        /// </summary>
        private void ShowDesignPreview()
        {
            if (!Allow(Permission.CardPreview)) return;   // MainForm.Roles.cs
            try
            {
                using (var form = new PdfExportForm(_settings, CurrentDesignName(), CurrentStudent(), SelectedStudents(), BrowseList()))
                {
                    form.ShowDialog(this);
                    if (form.ExportedPath != null) SetStatus("PDF exported: " + form.ExportedPath);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        /// <summary>PDF Designer: a free page of text, tables and pictures, exported as a PDF (Ctrl+Shift+T).</summary>
        private void ShowPdfDesigner()
        {
            if (!Allow(Permission.DesignCards)) return;   // MainForm.Roles.cs
            try
            {
                using (var form = new PdfDesignerForm(_settings, BrowseList(), SelectedStudents()))
                {
                    form.ShowDialog(this);
                    if (form.ExportedPath != null) SetStatus("PDF exported: " + form.ExportedPath);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        /// <summary>The student shown last in the full-screen / 3D preview becomes the previewed one here.</summary>
        private void AfterBrowsing(List<Student> list, int openedAt, int closedAt)
        {
            if (closedAt == openedAt || closedAt < 0 || closedAt >= list.Count) return;
            if (_students.Contains(list[closedAt])) MoveTo(list[closedAt]);
        }

        // ===================== Printing =====================
        /// <summary>True when the selected printer is a card printer (or the user confirms another one).</summary>
        private bool EnsureCardPrinter()
        {
            if (string.IsNullOrEmpty(_settings.PrinterName))
            {
                AppDialog.Show(this, "No card printer selected.\n\nInstall the Epson L8050 driver, then choose it in the Printer list.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (_settings.IsCardPrinter(_settings.PrinterName)) return true;

            return AppDialog.Show(this,
                "\"" + _settings.PrinterName + "\" is not a card printer.\n\nPrint to it anyway?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // MainForm
            // 
            this.ClientSize = new System.Drawing.Size(282, 253);
            this.Name = "MainForm";
            this.ResumeLayout(false);

        }

        /// <summary>Epson Driver Setup page: pick an Epson printer and save its paper source / type / quality.</summary>
        private void DriverSetup()
        {
            if (!Allow(Permission.DriverSetup)) return;   // MainForm.Roles.cs
            ReadUiToSettings();   // the page saves _settings, so it must hold the current tray values
            bool changed;
            using (var form = new EpsonDriverForm(_settings))
            {
                form.ShowDialog(this);
                changed = form.SettingsChanged;
            }
            if (!changed) return;

            LoadPrinters();       // the page may have switched the card printer
            SaveSettings(false);
            UpdatePageInfo();
            SetStatus("Epson driver settings saved for " + _settings.PrinterName + ".");
        }

        /// <summary>Checks tray, driver setup, offline/error state and stuck jobs before sending a job.</summary>
        private bool ConfirmPrinterReady(CardPrinter printer)
        {
            Cursor = Cursors.WaitCursor;
            List<string> problems;
            try { problems = printer.FindProblems(); }
            finally { Cursor = Cursors.Default; }

            if (problems.Count == 0) return true;

            return AppDialog.Show(this,
                "The card may not print:\n\n• " + string.Join("\n\n• ", problems) + "\n\nPrint anyway?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        /// <summary>Toolbar "Check Printer": shows the page setup and every problem found.</summary>
        private void CheckPrinter()
        {
            if (!Allow(Permission.CheckPrinter)) return;   // MainForm.Roles.cs
            if (string.IsNullOrEmpty(_settings.PrinterName))
            {
                AppDialog.Show(this, "No card printer selected.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var printer = new CardPrinter(_settings);
            Cursor = Cursors.WaitCursor;
            string page;
            List<string> problems;
            try
            {
                try { page = printer.DescribePage(); }
                catch (Exception ex) { page = ex.Message; }
                problems = printer.FindProblems();
            }
            finally { Cursor = Cursors.Default; }

            string slotReason;
            int perLoad = printer.CardsPerLoad(AppSettings.MaxSlots, out slotReason);
            string slots = "Slots per tray load: " + _segSlots.SelectedText +
                (_settings.SlotMode == SlotMode.Auto
                    ? " (" + (perLoad >= 2 ? string.Format("up to {0} cards when 2+ are selected", perLoad) : "slot 1 only — " + slotReason) + ")"
                    : "");

            string report = "Printer: " + _settings.PrinterName + "\n" + page.Replace("  |  ", "\n") + "\n" + slots + "\n\n" +
                (problems.Count == 0 ? "No problems found." : "Problems:\n• " + string.Join("\n\n• ", problems));
            AppDialog.Show(this, report, "Check Printer", MessageBoxButtons.OK,
                problems.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void TestPrint()
        {
            if (!Allow(Permission.TestPrint)) return;   // MainForm.Roles.cs
            if (!EnsureCardPrinter()) return;
            SaveSettings(false);
            var printer = new CardPrinter(_settings);
            if (!ConfirmPrinterReady(printer)) return;

            // Every slot a full tray load uses; in Auto also slot 2 when it is not usable yet, so it can be found
            int slots = Math.Max(_settings.SlotMode == SlotMode.One ? 1 : 2, printer.SlotsInUse());
            var cards = new List<Bitmap>();
            try
            {
                for (int i = 0; i < slots; i++)
                {
                    PointF p = _settings.SlotPosition(i);
                    cards.Add(CardPrinter.TrayImage(CardRenderer.RenderCalibration(i + 1, p.X, p.Y), _settings, false));
                }
                printer.Print(cards, "Card Studio Calibration");

                AppDialog.Show(this,
                    "Calibration job sent. Insert the tray when the printer light turns on.\n\n" +
                    "Red line = card edge, each black line = 1 mm.\n" +
                    "Lines cut off on the RIGHT → decrease X.   On the LEFT → increase X.\n" +
                    "Lines cut off at the BOTTOM → decrease Y.   At the TOP → increase Y.",
                    "Test Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
            finally
            {
                foreach (Bitmap card in cards) card.Dispose();
            }
        }

        /// <param name="requestedBy">Phone name when the Print button of the mobile app started it, shown in the first question.</param>
        private void PrintSelected(string requestedBy = null)
        {
            if (!Session.Can(Permission.PrintCards))
            {
                if (requestedBy == null) Allow(Permission.PrintCards);   // says why (MainForm.Roles.cs)
                else SetStatus(Lang.F("A print asked for by {0} was not sent: {1} does not have permission to print cards.",
                                      requestedBy, Session.Current != null ? Session.Current.Name : "?"));
                return;
            }
            List<Student> list = SelectedStudents();
            if (list.Count == 0)
            {
                AppDialog.Show(this, "Search for a student first, or click View List to choose several students in the Gallery.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!EnsureCardPrinter()) return;

            SaveSettings(false);
            var printer = new CardPrinter(_settings);
            if (!ConfirmPrinterReady(printer)) return;

            bool front = PrintFront;
            string side = front ? "FRONT" : "BACK";
            string slotReason;
            int perLoad = printer.CardsPerLoad(list.Count, out slotReason);
            int totalLoads = (list.Count + perLoad - 1) / perLoad;
            string historyError = null, tagError = null;

            for (int i = 0, load = 1; i < list.Count; i += perLoad, load++)
            {
                List<Student> batch = list.Skip(i).Take(perLoad).ToList();   // batch[k] goes on slot k + 1

                string message =
                    (load == 1 && requestedBy != null ? "Print asked from the mobile app (" + requestedBy + ").\n\n" : "") +
                    (load > 1 ? "Wait until the previous card is finished and the tray is ejected.\n\n" : "") +
                    (load == 1 && slotReason != null ? "Auto slots: printing 1 card per tray load.\n" + slotReason + "\n\n" : "") +
                    "Side: " + side + "\n\n" +
                    string.Concat(batch.Select((x, k) => "Slot " + (k + 1) + ": " + Describe(x) + "\n")) +
                    "\nClick OK to send the job, then insert the tray when the printer light turns on.";

                DialogResult answer = AppDialog.Show(this, message,
                    string.Format("Tray load {0} of {1}", load, totalLoads),
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
                if (answer != DialogResult.OK) { SetStatus("Printing cancelled."); return; }

                try
                {
                    string document = "Card Studio " + batch[0].StudentId + " " + side;
                    var images = new List<Bitmap>();
                    DateTime sentAt;
                    try
                    {
                        foreach (Student x in batch) images.Add(RenderSide(x, front));
                        sentAt = DateTime.Now;
                        printer.Print(images, document);
                    }
                    finally
                    {
                        foreach (Bitmap image in images) image.Dispose();
                    }
                    SetStatus(string.Format("Sent tray load {0} of {1} ({2}).", load, totalLoads, side));
                    historyError = RecordPrinted(side, document, batch) ?? historyError;
                    tagError = TagPrinted(batch, document, sentAt) ?? tagError;   // after the history: "today" is checked against it
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                    return;
                }
            }
            bool rfid = Session.Can(Permission.RfidTab);   // the RFID tab is the next step only for those who may use it
            SetStatus(historyError != null
                ? string.Format("Missing history: {0} card(s) printed, but the print history could not be saved ({1}).", list.Count, historyError)
                : rfid ? string.Format("Done: {0} card(s), {1} side. Tap each card on the RFID reader to save its number.", list.Count, side)
                       : string.Format("Done: {0} card(s), {1} side.", list.Count, side));
            if (historyError == null && tagError != null)
                SetStatus(Lang.F("The tag “{0}” could not be saved: {1}", SystemTags.Printed, tagError));
            UpdatePrintedStat();
            OfferTagsAfterPrint(list);
            if (!rfid) return;

            // Next step: register the printed card's RFID chip. The selection is kept (the back side may be printed next);
            // the RFID tab saves the card for the current row.
            _setupTabs.SelectedIndex = RfidSetupTab;
            UpdateRfidPanel();
            _txtRfid.Focus();
        }

        /// <summary>Keyboard language that was active before the RFID box switched to English; null when nothing to restore.</summary>
        private InputLanguage _inputBeforeRfid;

        /// <summary>
        /// RFID or gen_no box got focus: switches the keyboard to English (en-US first, else any English layout), so a USB reader
        /// types the card number as A–F / 0–9 and not as Khmer letters. Does nothing when no English layout is installed.
        /// </summary>
        private void SwitchToEnglishInput()
        {
            try
            {
                InputLanguage current = InputLanguage.CurrentInputLanguage;
                if (current != null && current.Culture.TwoLetterISOLanguageName == "en") return;

                InputLanguage english = null;
                foreach (InputLanguage lang in InputLanguage.InstalledInputLanguages)
                {
                    if (lang.Culture.TwoLetterISOLanguageName != "en") continue;
                    if (english == null || lang.Culture.Name == "en-US") english = lang;
                }
                if (english == null) return;

                _inputBeforeRfid = current;
                InputLanguage.CurrentInputLanguage = english;
            }
            catch (Exception)
            {
                // Changing the keyboard is only a convenience: never let it break the RFID box.
                _inputBeforeRfid = null;
            }
        }

        /// <summary>
        /// RFID or gen_no box lost focus: puts back the keyboard language the user had before (e.g. Khmer). Runs after
        /// the focus has moved, and keeps English when it moved to the other of the two boxes.
        /// </summary>
        private void RestoreInputLanguage()
        {
            if (!IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (_txtRfid.Focused || _txtRfidGen.Focused) return;
                InputLanguage previous = _inputBeforeRfid;
                _inputBeforeRfid = null;
                if (previous == null) return;
                try { InputLanguage.CurrentInputLanguage = previous; }
                catch (Exception) { }
            }));
        }

        /// <summary>
        /// Header "Print Back…": prints any number of card backs without picking students (the back is the same for
        /// everyone), tray load by tray load, every usable slot filled. Not added to the print history — the
        /// cards belong to no student yet. Printing the back for specific students is still Print side = Back + Print Selected.
        /// </summary>
        private void PrintBacks()
        {
            if (!Allow(Permission.PrintCards)) return;   // MainForm.Roles.cs
            if (!EnsureCardPrinter()) return;
            SaveSettings(false);
            var printer = new CardPrinter(_settings);

            string slotReason;
            int perLoadMany = printer.CardsPerLoad(AppSettings.MaxSlots, out slotReason);
            int copies, chosenPerLoad;
            bool noPrompt;
            using (var dlg = new PrintBackForm(_settings, Math.Max(1, SelectedStudents().Count), perLoadMany))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                copies = dlg.Copies;
                noPrompt = dlg.NoPrompt;
                chosenPerLoad = dlg.PerLoad;
            }
            if (_settings.PrintBackNoPrompt != noPrompt || _settings.PrintBackPerLoad != chosenPerLoad)
            {
                _settings.PrintBackNoPrompt = noPrompt;           // both remembered for the next Print Back…
                _settings.PrintBackPerLoad = chosenPerLoad;
                SaveSettings(false);
            }
            if (!noPrompt && !ConfirmPrinterReady(printer)) return;   // "Start printing without messages" skips the printer check too

            int perLoad;
            if (chosenPerLoad > 0)
            {
                perLoad = chosenPerLoad;   // "Cards per tray load" in the popup: slots 1 … n only, the others stay empty
                slotReason = null;
            }
            else perLoad = printer.CardsPerLoad(copies, out slotReason);
            int totalLoads = (copies + perLoad - 1) / perLoad;
            const string side = "BACK";

            Bitmap back;
            try { back = RenderSide(null, false); }   // turned for the tray once, reused for every slot
            catch (Exception ex) { ShowError(ex); return; }

            using (back)
            {
                int sent = 0;
                for (int load = 1; sent < copies; load++)
                {
                    int n = Math.Min(perLoad, copies - sent);   // cards in this load: slot 1 … n
                    if (!noPrompt)   // "Start printing without tray load messages" skips this message
                    {
                        string message =
                            (load > 1 ? "Wait until the previous card is finished and the tray is ejected.\n\n" : "") +
                            (load == 1 && slotReason != null ? "Auto slots: printing 1 card per tray load.\n" + slotReason + "\n\n" : "") +
                            "Side: " + side + "\n\n" +
                            string.Concat(Enumerable.Range(1, n).Select(k => "Slot " + k + ": Back side\n")) +
                            "\nClick OK to send the job, then insert the tray when the printer light turns on.";

                        DialogResult answer = AppDialog.Show(this, message,
                            string.Format("Tray load {0} of {1}", load, totalLoads),
                            MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
                        if (answer != DialogResult.OK)
                        {
                            SetStatus(sent == 0 ? "Printing cancelled." : string.Format("Printing cancelled after {0} card back(s).", sent));
                            return;
                        }
                    }

                    try
                    {
                        printer.Print(Enumerable.Repeat(back, n).ToList(), string.Format("Card Studio BACK {0} of {1}", load, totalLoads));
                    }
                    catch (Exception ex)
                    {
                        ShowError(ex);
                        return;
                    }
                    sent += n;
                    SetStatus(string.Format("Sent tray load {0} of {1} ({2}).", load, totalLoads, side));
                }
                SetStatus(string.Format("Done: {0} card back(s) printed.", copies));
            }
        }

        /// <summary>Students already offered tags after printing in this session: printing their other side does not ask again.</summary>
        private readonly HashSet<string> _tagsOffered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Right after printing: "Tag the printed cards" for the students not offered yet in this session (unless turned off,
        /// <see cref="AppSettings.NoTagsAfterPrint"/>). The chosen tags are saved for every printed student.
        /// </summary>
        private void OfferTagsAfterPrint(IList<Student> printed)
        {
            if (_settings.NoTagsAfterPrint) return;
            List<Student> fresh = printed
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.StudentId) && _tagsOffered.Add(s.StudentId.Trim()))
                .ToList();
            if (fresh.Count == 0) return;

            LoadStudentTags();
            List<string> tagList;
            Dictionary<string, string> descriptions;
            try
            {
                List<TagDefinition> definitions = StudentTags.LoadDefinitions();
                tagList = StudentTags.ActiveNames(definitions);
                descriptions = StudentTags.DescriptionsOf(definitions);
            }
            catch (Exception)
            {
                tagList = new List<string>();
                descriptions = null;
            }

            using (var dlg = new PrintedTagsPrompt(fresh, _studentTags, tagList, _studentTagColors, descriptions))
            {
                DialogResult answer = dlg.ShowDialog(this);
                if (!dlg.KeepAsking)
                {
                    _settings.NoTagsAfterPrint = true;
                    SaveSettings(false);
                }
                if (answer != DialogResult.OK || (dlg.Add.Count == 0 && dlg.Remove.Count == 0)) return;

                try
                {
                    if (dlg.NewTags.Count > 0) StudentTags.SaveTagList(tagList.Concat(dlg.NewTags));
                    StudentTags.Apply(fresh.Select(s => new StudentTagTarget { StudentId = s.StudentId, NameKh = s.NameKh, NameEn = s.NameEn }),
                        dlg.Add, dlg.Remove);
                }
                catch (Exception ex)
                {
                    ShowError(ex);
                }
            }
            LoadStudentTags();
            UpdateStudentInfo();   // the Student card's Tags
        }

        /// <summary>
        /// Adds one tray load to the print history. Never throws — a full disk must not stop the cards printing.
        /// Returns the error message, or null when saved.
        /// </summary>
        /// <param name="slots">The students of the load: slots[k] printed on slot k + 1.</param>
        private string RecordPrinted(string side, string document, IList<Student> slots)
        {
            List<PrintRecord> records = slots
                .Select((s, k) => PrintRecord.For(s, side, k + 1, _settings.PrinterName, document)).ToList();
            try
            {
                PrintHistory.Add(records);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Shows every card printed so far; double-clicking a row selects that student here. Needs Print History: the menu, Ctrl+H,
        /// the "printed today" link and the notifications all come here.
        /// </summary>
        private void ShowPrintHistory()
        {
            if (!Allow(Permission.PrintHistory)) return;   // MainForm.Roles.cs
            using (var form = new PrintHistoryForm(SelectStudentById, _settings))
            {
                form.ShowDialog(this);
            }
            UpdatePrintedStat();   // records may have been deleted there
        }

        /// <summary>Read-only list of every setting (app + this PC), including tray values not saved yet.</summary>
        /// <summary>
        /// Saves the other colour theme and restarts the app: every window reads the theme colours once at start-up.
        /// </summary>
        private void ToggleDarkMode()
        {
            bool dark = !Theme.Dark;
            string text = (dark ? "Switch to dark mode?" : "Switch to light mode?") +
                "\n\nThe app restarts to apply it. Your settings are saved and a student list opened from a file " +
                "comes back by itself; students imported from the API or SQL Server must be loaded again.\n\n" +
                "Printed cards are not affected.";
            if (AppDialog.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            ReadUiToSettings();
            _settings.DarkMode = dark;
            try
            {
                _settings.Save();
            }
            catch (Exception ex)
            {
                _settings.DarkMode = !dark;
                ShowError(ex);
                return;
            }
            Application.Restart();
        }

        /// <summary>
        /// Language menu (top bar), Settings &amp; Help → Language or Ctrl+Shift+L: saves the other language and restarts the app,
        /// like Dark Mode (every window reads the language once at start-up). The user guide follows the new language.
        /// True when the app is restarting.
        /// </summary>
        private bool SwitchLanguage(bool khmer)
        {
            if (khmer == Lang.Khmer) return true;

            // Asked in both languages: the reader may know only the one switched to.
            string text = khmer
                ? "Switch Card Studio to Khmer?\nប្តូរ Card Studio ទៅជាភាសាខ្មែរ?\n\n" +
                  "The app restarts to apply it. Your settings are saved and a student list opened from a file comes back by " +
                  "itself; students imported from the API or SQL Server must be loaded again.\n\nPrinted cards are not affected."
                : "ប្តូរ Card Studio ទៅជាភាសាអង់គ្លេស?\nSwitch Card Studio to English?\n\n" +
                  "កម្មវិធីនឹងបើកឡើងវិញដើម្បីប្រើភាសាថ្មី។ ការកំណត់របស់អ្នកត្រូវបានរក្សាទុក ហើយបញ្ជីនិស្សិតដែលបានបើកពីឯកសារ " +
                  "នឹងត្រឡប់មកវិញដោយខ្លួនឯង។ និស្សិតដែលបាននាំចូលពី API ឬ SQL Server ត្រូវផ្ទុកម្ដងទៀត។\n\n" +
                  "កាតដែលបានបោះពុម្ពមិនមានការប៉ះពាល់ទេ។";
            if (AppDialog.Show(this, text, "Language · ភាសា", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return false;

            ReadUiToSettings();
            string oldLanguage = _settings.UiLanguage;
            bool oldHelp = _settings.HelpKhmer;
            _settings.UiLanguage = khmer ? Lang.KhmerCode : Lang.EnglishCode;
            _settings.HelpKhmer = khmer;   // the user guide opens in the same language
            try
            {
                _settings.Save();
            }
            catch (Exception ex)
            {
                _settings.UiLanguage = oldLanguage;
                _settings.HelpKhmer = oldHelp;
                ShowError(ex);
                return false;
            }
            Application.Restart();
            return true;
        }

        /// <summary>
        /// Theme Color…: picks the primary colour, saves it and restarts the app (every window reads the theme colours
        /// once at start-up, like Dark Mode).
        /// </summary>
        private void ChangeThemeColor()
        {
            string chosen;
            using (var form = new ThemeColorForm(_settings.AccentColor))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                chosen = form.SelectedHex;
            }
            if (string.Equals(chosen, AccentPalette.ToHex(Theme.Palette.Base), StringComparison.OrdinalIgnoreCase)) return;

            string old = _settings.AccentColor;
            ReadUiToSettings();
            // The default violet is saved as "not set", so it follows the app's default if that ever changes.
            _settings.AccentColor = string.Equals(chosen, AccentPalette.ToHex(AccentPalette.DefaultBase), StringComparison.OrdinalIgnoreCase)
                ? null : chosen;
            try
            {
                _settings.Save();
            }
            catch (Exception ex)
            {
                _settings.AccentColor = old;
                ShowError(ex);
                return;
            }
            Application.Restart();
        }

        /// <summary>
        /// Data › Data Workspaces… (Ctrl+Shift+W): create a data prefix or switch to another one. Either way the settings of
        /// this workspace are saved, the next start is pointed at the chosen prefix and the app restarts, so every window
        /// reads that workspace's data (a new prefix starts empty and opens Import Students).
        /// </summary>
        private void ShowWorkspaces()
        {
            if (!Allow(Permission.ManageWorkspaces)) return;   // MainForm.Roles.cs
            string next;
            using (var form = new WorkspaceForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                next = form.NextWorkspace;
            }
            if (next == null || string.Equals(next, DataWorkspace.Active, StringComparison.OrdinalIgnoreCase)) return;

            SaveSettings(false);   // this workspace keeps its list, folders and print setup for when it is opened again
            try
            {
                DataWorkspace.SetNext(next);
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }
            Application.Restart();
        }

        /// <summary>
        /// Settings &amp; Help page: Dark / Light Mode, Theme Color, Folders, All Settings, Epson Driver Setup, System Info,
        /// Updates, License, Help &amp; About.
        /// Runs the command picked there.
        /// </summary>
        private void ShowSettingsHub()
        {
            SettingsHubChoice choice;
            using (var form = new SettingsHubForm(_settings.AccentColor, _settings.DimBehindPopups, SetDimBehindPopups,
                       _settings.AutoLoadOnStartup, SetAutoLoadOnStartup, _settings.PhoneScanGlobalSearch, SetPhoneScanGlobalSearch,
                       TelegramHubStatus()))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                choice = form.Choice;
            }

            switch (choice)
            {
                case SettingsHubChoice.DarkMode: ToggleDarkMode(); break;
                case SettingsHubChoice.Language: SwitchLanguage(!Lang.Khmer); break;
                case SettingsHubChoice.ThemeColor: ChangeThemeColor(); break;
                case SettingsHubChoice.Folders: ShowFolders(); break;
                case SettingsHubChoice.Backup: ShowBackup(); break;
                case SettingsHubChoice.AllSettings: ShowAllSettings(); break;
                case SettingsHubChoice.DriverSetup: DriverSetup(); break;
                case SettingsHubChoice.SystemInfo: ShowHelp(HelpForm.Page.SystemInfo); break;
                case SettingsHubChoice.Updates: ShowUpdates(); break;
                case SettingsHubChoice.HelpAbout: ShowHelp(HelpForm.Page.Overview); break;
                case SettingsHubChoice.License: ShowLicense(); break;
                case SettingsHubChoice.TelegramBot: ShowTelegramBotSettings(); break;
            }
        }

        /// <summary>Settings &amp; Help → Dim Behind Popups switch: applies at once (also to the open popups) and saves.</summary>
        private void SetDimBehindPopups(bool on)
        {
            _settings.DimBehindPopups = on;
            ModalBackdrop.Enabled = on;
            SaveSettings(false);
        }

        // ===================== Updates =====================

        /// <summary>Check for Updates page (Ctrl+U). Closes the app when the user starts the update's setup.</summary>
        private void ShowUpdates(UpdateInfo found = null)
        {
            bool setupStarted;
            using (var form = new UpdateForm(_settings, found))
            {
                form.ShowDialog(this);
                setupStarted = form.SetupStarted;
            }
            SaveSettings(false);   // update address, startup option, last check, skipped version
            UpdateTitle();         // a check on the page may have found (or ruled out) a new version

            if (setupStarted) Close();   // the setup waits for this window to close, then updates and can restart the app
        }

        /// <summary>
        /// Window title: product name and running version, plus the newer version when the last check found one
        /// ("Card Studio 1.0.2  —  Update 1.0.3 available (Ctrl+U)"). Shown on every start until that update is installed,
        /// also when it was skipped (skipping only silences the start-up popup).
        /// </summary>
        private void UpdateTitle()
        {
            string title = "Card Studio " + UpdateService.CurrentVersionText;
            if (!DataWorkspace.IsDefault(DataWorkspace.Active))
                title += "  —  Workspace: " + DataWorkspace.Active;   // English in every language
            string available = _settings.AvailableUpdateVersion;
            if (UpdateService.IsNewerThanRunning(available))
                title += Lang.F("  —  Update {0} available (Ctrl+U)", available.Trim());
            LicenseStatus license = LicenseService.Check();
            if (license.ExpiresSoon)
                title += Lang.F("  —  License expires {0}", Lang.T(license.DaysLeftText));
            Text = title;
        }

        /// <summary>
        /// From <see cref="LicenseService.WarnDays"/> days before the serial's expiry date: say so in the status bar
        /// (the window title says it too, see <see cref="UpdateTitle"/>).
        /// </summary>
        private void WarnIfLicenseExpiresSoon()
        {
            LicenseStatus license = LicenseService.Check();
            if (!license.ExpiresSoon) return;
            SetStatus("License expires " + license.DaysLeftText + " (" + LicenseService.FormatDate(license.Expires.Value) +
                      "): ask your administrator for a new serial, then enter it in Settings & Help → License….");
        }

        /// <summary>License page (Settings &amp; Help → License…): expiry date, and a new serial to renew it.</summary>
        private void ShowLicense()
        {
            if (!Allow(Permission.ManageSettings)) return;   // MainForm.Roles.cs
            if (!ActivationForm.ShowRenew(this)) return;
            UpdateTitle();
            SetStatus("License: " + LicenseService.Check().Describe() + ".");
        }

        /// <summary>
        /// Startup check (at most once a day, when switched on and an update address is known). Silent unless a new version
        /// that was not skipped is found; then the Check for Updates page opens if the main window is free, otherwise only
        /// the status bar says so. Network errors are ignored here: Check for Updates shows them.
        /// </summary>
        private async void CheckForUpdatesQuietly()
        {
            if (!UpdateService.IsStartupCheckDue(_settings)) return;

            UpdateInfo info;
            try
            {
                info = await UpdateService.CheckAsync(UpdateService.Source, CancellationToken.None);
            }
            catch (Exception)
            {
                return;   // offline, share not reachable…: try again at the next start
            }
            if (IsDisposed) return;

            UpdateService.RememberLatest(_settings, info);
            SaveSettings(false);
            UpdateTitle();
            if (!info.IsNewerThanRunning ||
                string.Equals(_settings.SkippedUpdateVersion, info.VersionText, StringComparison.Ordinal))
                return;

            SetStatus("Update available: Card Studio " + info.VersionText + " — press Ctrl+U to install it.");
            if (ActiveForm == this && OwnedForms.Length == 0) ShowUpdates(info);
        }

        private void ShowAllSettings()
        {
            if (!Allow(Permission.ManageSettings)) return;   // MainForm.Roles.cs
            ReadUiToSettings();
            bool imported;
            List<Student> sqlStudents;
            string sqlSource;
            using (var form = new SettingsOverviewForm(_settings))
            {
                form.ShowDialog(this);
                imported = form.SettingsImported;
                sqlStudents = form.SqlStudents;
                sqlSource = form.SqlSource;
            }

            if (imported)
            {
                // Import… replaced _settings: refresh every control, or closing the app would save the old tray values back.
                LoadPrinters();          // falls back to an installed card printer if the imported one is not on this PC
                ApplySettingsToUi();
                SaveSettings(false);
                ModalBackdrop.Enabled = _settings.DimBehindPopups;
                UpdatePageInfo();
                UpdatePreview();
                UpdateSlotHint();
                SetStatus("Settings imported.");
            }

            if (sqlStudents != null) ShowSqlStudents(sqlStudents, sqlSource);   // loaded with SQL Server… in the overview
            UpdateRfidPanel();   // an imported settings file may use another RFID file
        }

        /// <summary>About &amp; User Guide page: what the system does, how to use it, shortcuts, troubleshooting, system info.</summary>
        private void ShowHelp(HelpForm.Page topic)
        {
            ReadUiToSettings();   // System info shows the current printer and folders
            bool khmer = _settings.HelpKhmer;
            using (var form = new HelpForm(_settings, topic, _students.Count, _source))
            {
                form.ShowDialog(this);
            }
            if (_settings.HelpKhmer != khmer) SaveSettings(false);   // remember the guide's language (English / Khmer)
        }

        /// <summary>Folders page: every folder the app uses. A new Photo Folder chosen there is saved and shown here.</summary>
        private void ShowFolders()
        {
            if (!Allow(Permission.ManageSettings)) return;   // MainForm.Roles.cs
            bool photoFolderChanged, settingsChanged;
            using (var form = new FolderManagerForm(_settings))
            {
                form.ShowDialog(this);
                photoFolderChanged = form.PhotoFolderChanged;
                settingsChanged = form.SettingsChanged;
            }
            if (settingsChanged) SaveSettings(false);
            if (!photoFolderChanged) return;
            UpdatePreview();
            SetStatus("Photo folder: " + _settings.PhotoFolder);
        }

        /// <summary>
        /// Backup &amp; Restore page (Ctrl+Shift+B). After a restore the app restarts without saving: the restored settings,
        /// history and card files on disk must not be overwritten by the ones this window still holds.
        /// </summary>
        private void ShowBackup()
        {
            if (!Allow(Permission.ManageSettings)) return;   // MainForm.Roles.cs
            ReadUiToSettings();   // a backup saves the settings as they are now, tray values included
            bool restored, changed;
            using (var form = new BackupForm(_settings))
            {
                form.ShowDialog(this);
                restored = form.Restored;
                changed = form.SettingsChanged;
            }
            if (restored)
            {
                _settingsReplaced = true;
                Application.Restart();
                return;
            }
            if (changed) SaveSettings(false);
        }

        /// <summary>
        /// Daily automatic backup at start-up (settings, history, RFID, logos, signatures, designs and CSV files; no photos),
        /// in the background. Quiet when it works; a failure is shown in the status bar and tried again at the next start.
        /// </summary>
        private async void AutoBackupQuietly()
        {
            if (!BackupService.IsAutoBackupDue(_settings)) return;
            SaveSettings(false);   // the backup reads settings.xml from disk
            if (_settingsReplaced) return;
            BackupSources src = BackupSources.From(_settings, false, _settings.BackupIncludeCsv);
            try
            {
                await System.Threading.Tasks.Task.Run(() => BackupService.Create(src, BackupKind.Auto, null, CancellationToken.None));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                if (!IsDisposed) SetStatus("Daily backup failed: " + ex.Message);
                return;
            }
            if (IsDisposed || _settingsReplaced) return;
            _settings.LastAutoBackup = DateTime.Now;
            SaveSettings(false);
        }

        /// <summary>CSV Files / Excel Files page: the student files of one folder. The file picked with Load Students is loaded here.</summary>
        private void ShowStudentFiles(StudentFileKind kind)
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            string load = null;
            List<string> loadAll = null;
            bool settingsChanged;
            using (var form = new StudentFilesForm(_settings, kind))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    load = form.FileToLoad;
                    loadAll = form.FilesToLoad;
                }
                settingsChanged = form.SettingsChanged;
            }
            if (loadAll != null) LoadStudents(loadAll);      // also saves the settings
            else if (load != null) LoadStudents(load);
            else if (settingsChanged) SaveSettings(false);   // new folder, or the loaded file was renamed
        }

        /// <summary>
        /// Data › Enroll Student…: new students go to the Other Students list (Other Students.xlsx in the Excel folder).
        /// When the list loaded here is that workbook it is read again, so the new students can be printed straight away.
        /// </summary>
        private void ShowEnrollStudent()
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            List<string> changed;
            bool photos;
            using (var form = new EnrollStudentForm(_settings, _loaded))
            {
                form.ShowDialog(this);
                changed = form.ChangedFiles;
                photos = form.PhotosChanged;
            }
            string loaded = _settings.LastCsvPath;
            if (!string.IsNullOrEmpty(loaded) && changed.Any(f => AppSettings.SameFolderPath(f, loaded)))
                LoadStudents(loaded);
            else if (photos) UpdatePreview();
        }

        /// <summary>
        /// Report menu: fully paid students with and without a photo, from every workbook of the Excel Files folder
        /// (not the list loaded here), as one list, by file or by faculty.
        /// </summary>
        private void ShowStudentReport(StudentReportMode mode)
        {
            if (!Allow(Permission.ViewReports)) return;   // MainForm.Roles.cs
            using (var form = new StudentReportForm(_settings, mode))
                form.ShowDialog(this);
        }

        /// <summary>
        /// Report → Student Dashboard: charts of the students the app works with (the loaded list after the SQL data filter),
        /// or of every workbook of the Excel Files folder.
        /// </summary>
        private void ShowStudentDashboard()
        {
            // the command switches back to the cards when it is shown
            _viewTabs.SelectedIndex = (int)(DashboardShown ? MainView.Cards : MainView.Dashboard);
        }

        /// <summary>Report → Card Check: the cards checked with the phone app, live; again = back to the cards.</summary>
        private void ShowCardCheck()
        {
            _viewTabs.SelectedIndex = (int)(CheckShown ? MainView.Cards : MainView.CardCheck);
        }

        /// <summary>
        /// Top bar → All Students: every loaded student as a table in the main window (search, sort, export); clicking it
        /// again goes back to the cards.
        /// </summary>
        private void ShowStudentList()
        {
            _viewTabs.SelectedIndex = (int)(ListShown ? MainView.Cards : MainView.Students);
        }

        /// <summary>
        /// Shows the card preview with the student and print setup, the student list, the Student Dashboard or the Telegram
        /// Group Message Reader under the greeting. The list and the dashboard read the students, photos and print history
        /// again each time they are shown; the reader shows its messages live.
        /// </summary>
        private void ShowView(MainView view)
        {
            if (view == MainView.Dashboard && _dashView == null)
            {
                _dashView = new StudentDashboardView(_settings) { Dock = DockStyle.Fill, Visible = false };
                _dashView.SettingsChanged += (s, e) => SaveSettings(false);   // the auto-tag choice
                _dashView.TagsChanged += (s, e) => { LoadStudentTags(); UpdateStudentInfo(); };   // a scanned student was tagged
                _bodyHost.Controls.Add(_dashView);
            }
            if (view == MainView.Students && _listView == null)
            {
                _listView = new StudentListView(_settings) { Dock = DockStyle.Fill, Visible = false };
                _listView.StudentOpened += OpenFromList;
                _listView.TagsOpened += s => ShowStudentTags(s.StudentId);
                _bodyHost.Controls.Add(_listView);
            }
            if (view == MainView.Telegram && _telegramView == null)
            {
                _telegramView = new TelegramReaderView(Telegram, _settings, () => SaveSettings(false), FindStudentByName, StudentsNamed)
                {
                    Dock = DockStyle.Fill, Visible = false,
                    CanManage = Session.Can(Permission.Telegram)   // Connect, Bot Settings, Create Topic, Clear: bot managers only
                };
                _bodyHost.Controls.Add(_telegramView);
            }
            if (view == MainView.CardCheck && _checkView == null)
            {
                _checkView = new CardCheckView(_settings) { Dock = DockStyle.Fill, Visible = false };
                _checkView.StudentOpened += OpenFromCheck;
                _checkView.MobileAppClicked += (s, e) => ShowMobileLink();
                _bodyHost.Controls.Add(_checkView);
            }
            _bodyHost.SuspendLayout();
            // The new view first, then the others hidden, so the space under the greeting never flashes empty.
            if (view == MainView.Cards) _cardsBody.Visible = true;
            if (view == MainView.Students) _listView.Visible = true;
            if (view == MainView.Dashboard) _dashView.Visible = true;
            if (view == MainView.Telegram) _telegramView.Visible = true;
            if (view == MainView.CardCheck) _checkView.Visible = true;
            if (view != MainView.Cards) _cardsBody.Visible = false;
            if (view != MainView.Students && _listView != null) _listView.Visible = false;
            if (view != MainView.Dashboard && _dashView != null) _dashView.Visible = false;
            if (view != MainView.Telegram && _telegramView != null) _telegramView.Visible = false;
            if (view != MainView.CardCheck && _checkView != null) _checkView.Visible = false;
            if (view == MainView.Students) _listView.ShowStudents(_students);
            if (view == MainView.Dashboard) _dashView.ShowStudents(_students);
            if (view == MainView.CardCheck) { _checkView.Reload(); UpdatePhoneLabel(); }
            _bodyHost.ResumeLayout(true);
            if (_viewTabs.SelectedIndex != (int)view) _viewTabs.SelectedIndex = (int)view;
        }

        /// <summary>A student double-clicked in the list: back to the cards with their card in the preview.</summary>
        private void OpenFromList(Student student)
        {
            ShowView(MainView.Cards);
            if (!SelectStudentById(student.StudentId)) SetStatus("This student is no longer in the loaded list.");
        }

        /// <summary>
        /// Open Student on the Card Check view: their card in the preview. A student who is not in the list keeps the view open.
        /// </summary>
        private void OpenFromCheck(string studentId)
        {
            LeavePhoneScanFor(studentId);
            Student student = _students.FirstOrDefault(s => string.Equals((s.StudentId ?? "").Trim(), studentId, StringComparison.OrdinalIgnoreCase));
            if (student == null) SetStatus("This student is no longer in the loaded list.");
            else OpenFromList(student);
        }

        /// <summary>The list the app works with changed (loaded, or the SQL data filter): an open list or dashboard follows it.</summary>
        private void RefreshDashboard()
        {
            if (DashboardShown) _dashView.ShowStudents(_students);
            if (ListShown) _listView.ShowStudents(_students);
        }

        /// <summary>Student Groups by File while it is open (a separate window), or null.</summary>
        private StudentGroupsForm _studentGroups;

        /// <summary>
        /// Report menu: the students of each workbook of the Excel Files folder, to copy their phone, English name or NPIC-ID.
        /// A separate window, not modal, so cards can be saved on the RFID tab while it is open; one at a time (opening it
        /// again brings it to the front). It closes with the main window.
        /// </summary>
        private void ShowStudentGroups()
        {
            if (!Allow(Permission.ViewReports)) return;   // MainForm.Roles.cs
            if (_studentGroups != null && !_studentGroups.IsDisposed)
            {
                if (_studentGroups.WindowState == FormWindowState.Minimized) _studentGroups.WindowState = FormWindowState.Normal;
                _studentGroups.Activate();
                return;
            }

            var form = new StudentGroupsForm(_settings);
            StudentGroupsForm.PlaceOver(form, this);
            FormClosedEventHandler closeWithMain = (s, e) => { if (!form.IsDisposed) form.Close(); };
            FormClosed += closeWithMain;
            form.FormClosed += (s, e) =>
            {
                FormClosed -= closeWithMain;
                if (_studentGroups == form) _studentGroups = null;
            };
            _studentGroups = form;
            form.Show();   // not owned: the main window can come in front of it
        }

        /// <summary>Report → Card Stock: lanyards, holders and cards in stock, and the cards the students received.</summary>
        private void ShowCardStock()
        {
            if (!Allow(Permission.ViewReports)) return;   // MainForm.Roles.cs
            using (var form = new CardStockForm())
                form.ShowDialog(this);
        }

        /// <summary>
        /// Photo + details gallery of the loaded students; the student chosen there is selected here. Needs Gallery: the menu,
        /// Ctrl+G, View List, the students link under the greeting and the notifications all come here.
        /// </summary>
        private void ShowGallery()
        {
            if (!Allow(Permission.Gallery)) return;   // MainForm.Roles.cs
            Student current = CurrentStudent();
            // The rows selected here open already chosen in the Gallery, so a pick can be adjusted there and sent back
            List<string> selected = SelectedStudents().Select(s => s.StudentId ?? "").ToList();
            using (var form = new StudentGalleryForm(_students, _settings, current == null ? null : current.StudentId, selected)
                   { MaxChosen = MaxSelected })
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                ShowGalleryPick(form.SelectedStudentIds, form.SelectedStudentId);
            }
        }

        /// <summary>
        /// The search and ◀ ▶ cover only the students chosen in the Gallery, all of them selected (ready for Print Selected),
        /// with <paramref name="focusId"/> in the card preview. The search box is cleared so none is hidden.
        /// </summary>
        private void ShowGalleryPick(IEnumerable<string> ids, string focusId)
        {
            var pick = new HashSet<string>(ids ?? new string[0], StringComparer.OrdinalIgnoreCase);
            if (pick.Count == 0) return;
            _picked = pick;
            _pickedFrom = _students;
            if (_txtSearch.TextLength > 0) _txtSearch.Clear();   // re-filters (ApplyFilter)
            else ApplyFilter();

            Student focus = _view.FirstOrDefault(s => string.Equals(s.StudentId, focusId, StringComparison.OrdinalIgnoreCase))
                            ?? _view.FirstOrDefault();
            SetSelection(focus, _view);
            SetStatus(_view.Count == 1
                ? "Showing the student chosen in the Gallery. Click Show all to see every student."
                : string.Format("Showing the {0} students chosen in the Gallery, all selected. Click Show all to see every student.", _view.Count));
        }

        /// <summary>Ends a Gallery pick: every student shows again, and the current student stays selected.</summary>
        private void ClearGalleryPick()
        {
            if (_picked == null) return;
            _picked = null;
            ApplyFilter();   // the selected students stay selected
        }

        /// <summary>Previews the student (clearing the search or Gallery pick if it hides them). False when not loaded.</summary>
        private bool SelectStudentById(string studentId)
        {
            Student found = _students.FirstOrDefault(s => string.Equals(s.StudentId, studentId, StringComparison.OrdinalIgnoreCase));
            if (found == null) return false;
            if (!_view.Contains(found))
            {
                _picked = null;
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();   // re-filters to every student
                else ApplyFilter();
            }
            SelectStudent(found);
            return true;
        }

        /// <summary>Shows the Windows print queue of the selected printer (cancel stuck jobs).</summary>
        private void ShowPrintQueue()
        {
            if (!Allow(Permission.PrintQueue)) return;   // MainForm.Roles.cs
            if (string.IsNullOrEmpty(_settings.PrinterName))
            {
                AppDialog.Show(this, "No card printer selected.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var form = new PrintQueueForm(_settings.PrinterName))
            {
                form.ShowDialog(this);
            }
        }

        private static string Describe(Student s)
        {
            return s.StudentId + " — " + (string.IsNullOrEmpty(s.NameEn) ? s.NameKh : s.NameEn);
        }

        // ===================== RFID upload =====================
        private string _rfidStudentId;   // student the RFID textbox currently belongs to
        private string _rfidGenTyped = "";   // last gen_no typed on the RFID tab: used for students without one
        private bool _rfidGenFilling;        // the gen_no box is being filled by code, not typed

        /// <summary>Refreshes the RFID tab: selected student, printed or not, and the database it saves to.</summary>
        private void UpdateRfidPanel()
        {
            if (_txtRfid == null || _lblRfidStudent == null) return;
            UpdateRfidScanTick();   // MainForm.PhoneScan.cs

            Student s = CurrentStudent();
            string id = s == null ? null : s.StudentId;
            if (!_rfidBusy && !string.Equals(id, _rfidStudentId, StringComparison.OrdinalIgnoreCase))
            {
                // A number read for the previous student must never be saved for this one.
                _rfidStudentId = id;
                _rfidScanId = null;   // selected by hand now; a phone scan sets it again
                _txtRfid.Clear();
                // The student's own gen_no; for a student without one, the last gen_no typed here.
                string gen = s == null ? "" : (s.Generation ?? "").Trim();
                _rfidGenFilling = true;
                _txtRfidGen.Text = gen.Length > 0 ? gen : _rfidGenTyped;
                _rfidGenFilling = false;
                _lblRfidResult.Text = "";
            }

            if (s == null)
            {
                _lblRfidStudent.Text = _settings.PhoneScanRfid ? "Scan the card on the phone first" : "Select the student whose card you printed";
                _lblRfidPrinted.Text = "";
            }
            else
            {
                _lblRfidStudent.Text = Describe(s);
                DateTime printed;
                bool done = _lastPrinted.TryGetValue((s.StudentId ?? "").Trim(), out printed);
                _lblRfidPrinted.Text = done
                    ? "Printed " + AppDate.FormatWithTime(printed) + "  ·  tap the card on the reader"
                    : "Not printed yet — print the card first";
                _lblRfidPrinted.ForeColor = done ? Success : Warning;
            }

            string path = RfidCardWriter.FilePath(_settings);
            bool isDefault = string.IsNullOrWhiteSpace(_settings.RfidCsvPath);
            _lblRfidTarget.Text = "Saves to " + Path.GetFileName(path) + (isDefault ? "  (app data)" : "  ·  " + Path.GetDirectoryName(path));
            _lblRfidTarget.ForeColor = TextMuted;
            _tip.SetTip(_lblRfidTarget, "RFID CSV file: " + path);

            UpdateRfidButton();
            UpdateTileRfidButtons();   // a card saved / removed, or another RFID file
        }

        private void UpdateRfidButton()
        {
            if (_btnRfidUpload == null) return;
            _btnRfidUpload.Enabled = !_rfidBusy && CurrentStudent() != null && _txtRfid.Text.Trim().Length > 0;
        }

        private void SetRfidBusy(bool busy)
        {
            _rfidBusy = busy;
            _txtRfid.ReadOnly = busy;   // a second card tapped during the upload must not be appended
            _txtRfidGen.ReadOnly = busy;
            _btnRfidUpload.Text = busy ? "Saving…" : "Upload";
            UseWaitCursor = busy;
            UpdateRfidButton();
        }

        private void ShowRfidResult(string text, Color tone)
        {
            _lblRfidResult.Text = text;
            _lblRfidResult.ForeColor = tone;
        }

        /// <summary>RFID Cards page: saved card numbers and loaded students without a card; the student chosen there is selected here.</summary>
        private void ShowRfidList()
        {
            if (!Allow(Permission.TagsAndRfid)) return;   // MainForm.Roles.cs
            Func<string, DateTime?> printedAt = id =>
            {
                DateTime when;
                return _lastPrinted.TryGetValue((id ?? "").Trim(), out when) ? when : (DateTime?)null;
            };
            using (var form = new RfidListForm(_settings, _students, SelectStudentById, printedAt))
            {
                form.ShowDialog(this);
            }
            UpdateRfidPanel();
            ShowChangedTags();   // "rfid" of the cards saved or deleted there
        }

        /// <summary>
        /// Student Tags page: status labels for printed students; the student chosen there is selected here.
        /// <paramref name="studentId"/> = the student to select there (from the Student card's Tags), or null.
        /// <paramref name="printedToday"/> = open on the students printed today, all selected (Data › Tag Today's Prints).
        /// </summary>
        private void ShowStudentTags(string studentId = null, bool printedToday = false)
        {
            if (!Allow(Permission.TagsAndRfid)) return;   // MainForm.Roles.cs
            bool offer = _settings.NoTagsAfterPrint;
            using (var form = new StudentTagsForm(_students, SelectStudentById, studentId, _settings, printedToday))
            {
                form.ShowDialog(this);
            }
            if (offer != _settings.NoTagsAfterPrint) SaveSettings(false);   // "Offer tags after printing" changed there
            LoadStudentTags();
            UpdateStudentInfo();   // the Student card's Tags
        }

        /// <summary>RFID tab › History…: the card changes (replaced, deleted, lost) of the selected student, or of every student.</summary>
        private void ShowRfidHistory()
        {
            if (!Allow(Permission.RfidTab)) return;   // MainForm.Roles.cs
            Student s = CurrentStudent();
            using (var form = new RfidHistoryForm(_settings, s == null ? null : s.StudentId, s == null ? null : s.NameEn))
                form.ShowDialog(this);
        }

        /// <summary>Chooses where the RFID CSV file is kept. An existing RFID file is used as it is; otherwise the current one is copied there.</summary>
        private void ChangeRfidFile()
        {
            if (!Allow(Permission.RfidTab)) return;   // MainForm.Roles.cs
            string current = RfidCardWriter.FilePath(_settings);
            string chosen;
            using (var dlg = new SaveFileDialog
            {
                Title = Lang.T("RFID CSV file"),
                Filter = "CSV file (*.csv)|*.csv",
                FileName = Path.GetFileName(current),
                InitialDirectory = Path.GetDirectoryName(current),
                OverwritePrompt = false,   // picking an existing RFID file means "use it", not "replace it"
                AddExtension = true,
                DefaultExt = "csv"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                chosen = dlg.FileName;
            }
            if (string.Equals(Path.GetFullPath(chosen), Path.GetFullPath(current), StringComparison.OrdinalIgnoreCase)) return;

            string message;
            try
            {
                if (File.Exists(chosen))
                {
                    int cards = RfidCardWriter.CheckFile(chosen);   // throws when it is not an RFID file
                    message = "Using the existing RFID file with " + cards + " card(s):\n" + chosen;
                }
                else if (File.Exists(current))
                {
                    int cards = RfidCardWriter.CheckFile(current);
                    Directory.CreateDirectory(Path.GetDirectoryName(chosen));
                    File.Copy(current, chosen);
                    // The card history (old numbers of replaced cards) goes with it, unless the new place has its own.
                    string history = RfidCardWriter.HistoryPath(current), newHistory = RfidCardWriter.HistoryPath(chosen);
                    if (File.Exists(history) && !File.Exists(newHistory)) File.Copy(history, newHistory);
                    message = "The " + cards + " saved card(s) were copied to the new RFID file:\n" + chosen +
                              "\n\nThe old file is kept:\n" + current;
                }
                else
                {
                    message = "New RFID cards will be saved to:\n" + chosen + "\n\nThe file is created with the first card.";
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return;
            }

            // The default location is stored as "" so it follows the Windows user's AppData.
            _settings.RfidCsvPath = string.Equals(Path.GetFullPath(chosen), Path.GetFullPath(RfidCardWriter.DefaultPath),
                StringComparison.OrdinalIgnoreCase) ? "" : chosen;
            SaveSettings(false);
            UpdateRfidPanel();
            SetStatus("RFID file: " + chosen);
            AppDialog.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Saves the RFID number in the textbox for the selected (printed) student to the RFID CSV file.</summary>
        private async void UploadRfid()
        {
            if (_rfidBusy) return;
            if (!Allow(Permission.RfidTab)) return;   // MainForm.Roles.cs (the tab cannot be opened without it either)

            Student s = CurrentStudent();
            if (s == null)
            {
                if (_settings.PhoneScanRfid)
                {
                    // No window: it would keep the next phone scan out.
                    System.Media.SystemSounds.Beep.Play();
                    _txtRfid.Clear();
                    ShowRfidResult(Lang.T("Not saved: scan the card on the phone first, then tap it on the reader."), Warning);
                    return;
                }
                AppDialog.Show(this, "Select the student whose card you printed, then tap the card again.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string typed = _txtRfid.Text.Trim();
            if (typed.Length == 0) { _txtRfid.Focus(); return; }
            string uid = RfidCardWriter.NormalizeUid(typed);
            if (uid == null)
            {
                ShowRfidResult("“" + typed + "” is not an RFID card number.", Danger);
                AppDialog.Show(this, "“" + typed + "” is not an RFID card number.\n\n" +
                    "Tap the card on the reader again, or type its number (letters A–F / digits, at least 4 characters).",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtRfid.Focus();
                _txtRfid.SelectAll();
                return;
            }

            DateTime printedAt;
            bool printed = _lastPrinted.TryGetValue((s.StudentId ?? "").Trim(), out printedAt);
            bool scanned = IsRfidScan(s);   // the card was scanned on the phone, so it exists (maybe printed on another PC): no question
            if (!printed && !scanned && AppDialog.Show(this,
                    Describe(s) + " has no printed card in the print history.\n\nSave RFID card " + uid + " for this student anyway?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            SetRfidBusy(true);
            try
            {
                DateTime? when = printed ? printedAt : (DateTime?)null;
                string gen = _txtRfidGen.Text.Trim();
                RfidSaveResult result = await RfidCardWriter.SaveAsync(_settings, s, uid, when, false, CancellationToken.None, gen);

                // A card reported lost is not used again; an administrator may save it when it was marked lost by mistake.
                bool allowLost = false;
                if (result.Status == RfidSaveStatus.Lost)
                {
                    if (!RfidLostCard.AllowAnyway(this, Text, uid, result))
                    {
                        ShowRfidResult(Lang.T("Not saved:") + " " + RfidLostCard.Describe(uid, result), Danger);
                        _txtRfid.SelectAll();
                        return;
                    }
                    allowLost = true;
                    result = await RfidCardWriter.SaveAsync(_settings, s, uid, when, false, CancellationToken.None, gen, null, true);
                }

                if (result.Status == RfidSaveStatus.NeedsReplace)
                {
                    // Lost, damaged, reprinted…: the reason goes to the card history with the old card number.
                    RfidReplacement replacement = RfidReplaceDialog.Ask(this, Describe(s), result.PreviousUid, uid);
                    if (replacement == null)
                    {
                        ShowRfidResult("Not saved — kept card " + result.PreviousUid + " for " + s.StudentId + ".", Warning);
                        return;
                    }
                    result = await RfidCardWriter.SaveAsync(_settings, s, uid, when, true, CancellationToken.None, gen, replacement, allowLost);
                }

                if (result.Status == RfidSaveStatus.Lost)
                {
                    // Reported lost from another PC while the questions were open.
                    ShowRfidResult(Lang.T("Not saved:") + " " + RfidLostCard.Describe(uid, result), Danger);
                    return;
                }

                if (result.Status == RfidSaveStatus.InUse)
                {
                    ShowRfidResult("Not saved — card " + uid + " belongs to student " + result.OtherStudentId + ".", Danger);
                    SetStatus("Error: RFID card " + uid + " is already saved for student " + result.OtherStudentId + ".");
                    AppDialog.Show(this, "RFID card " + uid + " is already saved for student " + result.OtherStudentId + ".\n\n" +
                        "Nothing was changed. Check you tapped the right card for " + Describe(s) + ".",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtRfid.SelectAll();
                    return;
                }

                string what = result.Status == RfidSaveStatus.Updated ? "replaced " + result.PreviousUid + " with"
                            : result.Status == RfidSaveStatus.Unchanged ? "already saved:"
                            : "saved";
                SetStatus("RFID card " + uid + " saved for " + Describe(s) + ".");
                _txtRfid.Clear();
                string copyRow = RfidCopyRow(s, uid, gen, when);   // before the student leaves the list
                LoadStudentTags();   // the student has the tag "rfid" now

                // The card is done: take the student off the list and go on to the next one (the next phone scan chooses it).
                bool removed = RemoveFromList(s, !scanned);
                ShowRfidResult("✓ " + s.StudentId + (gen.Length > 0 ? " (" + Lang.F("Gen. {0}", gen) + ")" : "") + ": " + what + " " + uid +
                               "  (" + DateTime.Now.ToString("HH:mm:ss") + ")" +
                               (removed ? "  ·  removed from the list" : ""), Success);

                // The student's row for the card register sheet: on the clipboard and shown to copy again. After a phone scan it
                // is only copied: an open window would refuse the next scan.
                if (!scanned || !TrySetClipboard(copyRow)) ShowRfidCopyRow(s, copyRow);
            }
            catch (Exception ex)
            {
                ShowRfidResult("Not saved — " + ex.Message.Split('\n')[0], Danger);
                ShowError(ex);
            }
            finally
            {
                SetRfidBusy(false);
                UpdateTileRfidButtons();   // the student shown may now have a card to copy
                _txtRfid.Focus();
            }
        }

        /// <summary>
        /// Removes a student whose RFID card was saved from the loaded list (not from the Excel / CSV / database it came from)
        /// and previews the next student, so the next card can be tapped straight away. False when not in the list.
        /// </summary>
        /// <param name="pickNext">False = select nobody: the next student is the next card scanned on the phone.</param>
        private bool RemoveFromList(Student s, bool pickNext = true)
        {
            int at = _students.IndexOf(s);
            if (at < 0) return false;

            // Next: the other selected student (the second card of the same tray load), else the student after it in the
            // list being stepped through (or before it, at the end).
            Student partner = _selection.FirstOrDefault(x => x != s);
            List<Student> list = BrowseList();
            int row = list.IndexOf(s);
            Student next = partner
                         ?? (row >= 0 && row + 1 < list.Count ? list[row + 1]
                         : row > 0 ? list[row - 1]
                         : null);

            _students.RemoveAt(at);
            if (!ReferenceEquals(_loaded, _students)) _loaded.Remove(s);   // SQL data filter on: two lists
            if (_dataFilter.ScanId != null)   // the card scanned on the phone is done: every other student again
            {
                _dataFilter.BeforeScan.Remove(s);   // a third list when the SQL is on too
                _students = _dataFilter.Scan(null);
                RefreshDashboard();
            }
            ApplyFilter();   // drops it from the selection and updates the counts
            if (next != null && pickNext) MoveTo(next);

            // The RFID box now belongs to the newly selected student (the change happened while the upload was busy).
            Student current = CurrentStudent();
            _rfidStudentId = current == null ? null : current.StudentId;
            _rfidScanId = null;
            UpdateRfidPanel();
            return true;
        }

        // ===================== Misc =====================
        private void SetStatus(string text)
        {
            _lblStatus.Text = text;
            string title;
            Action action;
            NoticeKind kind = ClassifyStatus(text, out title, out action);
            Color tone = kind == NoticeKind.Error ? Danger : kind == NoticeKind.Warning ? Warning : Success;
            _lblStatusDot.ForeColor = tone;
            _lblStatus.ForeColor = tone == Success ? TextMuted : tone;

            if (title != null) _notices.Add(kind, Lang.T(title), Lang.T(text), action);
        }

        /// <summary>
        /// Kind of a status message, and — for the ones worth keeping in the notification list (every warning and error,
        /// and finished jobs) — its notification title and what clicking the notification opens. Other messages get no title.
        /// </summary>
        private NoticeKind ClassifyStatus(string text, out string title, out Action action)
        {
            title = null;
            action = null;

            // ---- errors ----
            if (text.StartsWith("Preview error")) { title = "Preview error"; return NoticeKind.Error; }
            if (text.StartsWith("Error")) { title = "Something went wrong"; return NoticeKind.Error; }
            if (text.StartsWith("SQL data filter error")) { title = "SQL data filter error"; action = EditDataFilter; return NoticeKind.Warning; }

            // ---- warnings ----
            if (text.StartsWith("Missing in ")) { title = "Card files missing"; action = ShowFolders; return NoticeKind.Warning; }
            if (text.StartsWith("Missing history")) { title = "Print history not saved"; action = ShowPrintHistory; return NoticeKind.Warning; }
            if (text.StartsWith("Missing data")) { title = "No students found"; action = ShowImportPage; return NoticeKind.Warning; }
            if (text.StartsWith("Missing")) { title = "Something is missing"; return NoticeKind.Warning; }
            if (text.StartsWith("No card printer")) { title = "No card printer found"; action = CheckPrinter; return NoticeKind.Warning; }
            if (text.StartsWith("Auto slots")) { title = "Tray slots"; return NoticeKind.Warning; }
            if (text.StartsWith("Printing cancelled")) { title = "Printing stopped"; return NoticeKind.Warning; }
            if (text.StartsWith("License expires")) { title = "License expiring soon"; action = ShowLicense; return NoticeKind.Warning; }
            if (text.StartsWith("Could not")) { title = "Something went wrong"; return NoticeKind.Warning; }
            if (text.StartsWith("Not added")) return NoticeKind.Warning;   // a 3rd student picked: orange dot, no notification

            // ---- finished jobs and news ----
            if (text.StartsWith("Update available")) { title = "Update available"; action = () => ShowUpdates(); return NoticeKind.Info; }
            if (text.StartsWith("Message from the administrator")) { title = "Message from the administrator"; return NoticeKind.Info; }
            if (text.StartsWith("Update requested by the administrator")) { title = "Update requested"; action = () => ShowUpdates(); return NoticeKind.Info; }
            if (text.StartsWith("License renewed")) { title = "License renewed"; action = ShowLicense; return NoticeKind.Success; }
            if (text.StartsWith("Phones disconnected by the administrator")) { title = "Phones must pair again"; action = ShowMobileLink; return NoticeKind.Warning; }
            if (text.StartsWith("Done: ")) { title = "Printing finished"; action = ShowPrintHistory; return NoticeKind.Success; }
            if (text.StartsWith("Loaded ")) { title = "Students loaded"; action = ShowGallery; return NoticeKind.Success; }
            if (text.StartsWith("Downloaded ")) { title = "Photos downloaded"; action = ShowPhotoFolderPage; return NoticeKind.Success; }
            if (text.StartsWith("RFID card ")) { title = "RFID card saved"; action = ShowRfidList; return NoticeKind.Success; }
            if (text.StartsWith("Photo from phone")) { title = "Photo from phone"; action = ShowGallery; return NoticeKind.Success; }
            if (text.StartsWith("Settings imported")) { title = "Settings imported"; return NoticeKind.Success; }
            if (text.StartsWith("Card design “")) { title = "Card design saved"; action = ShowCardDesigner; return NoticeKind.Success; }
            return NoticeKind.Success;
        }

        /// <summary>Opens (or closes) the notification list under the bell. Clicking a notification opens its page.</summary>
        private void ShowNotifications()
        {
            if (_noticePopup != null && !_noticePopup.IsDisposed && _noticePopup.Visible)
            {
                _noticePopup.Close();
                return;
            }
            if (NotificationPopup.JustClosed) return;   // this click on the bell is what closed it
            _noticePopup = NotificationPopup.Show(_bell, _notices, notice => notice.Action());
        }

        /// <summary>Shows the whole error chain (Ctrl+C in the message box copies it).</summary>
        private void ShowError(Exception ex, IWin32Window owner = null)
        {
            var text = new System.Text.StringBuilder(ex.Message);
            for (Exception inner = ex.InnerException; inner != null; inner = inner.InnerException)
                text.Append("\n\n→ ").Append(inner.GetType().Name).Append(": ").Append(inner.Message);
            text.Append("\n\n(Press Ctrl+C to copy this message.)");

            SetStatus("Error: " + ex.Message.Split('\n')[0]);
            AppDialog.Show(owner ?? this, text.ToString(), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
