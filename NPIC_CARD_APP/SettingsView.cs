using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>Pages of the <see cref="SettingsView"/>. Preferences is drawn by the view, the others are embedded forms.</summary>
    internal enum SettingsPage { Preferences, AllSettings, Folders, Backup, TelegramBot, DriverSetup, HelpAbout, SystemInfo, Updates, License }

    /// <summary>What Save Changes on the Preferences page asks the main window to save.</summary>
    internal sealed class SettingsDetails
    {
        public bool Dark, Khmer;
        /// <summary>Primary colour as "#RRGGBB".</summary>
        public string AccentHex;
        public string PhotoFolder;
    }

    /// <summary>
    /// Settings: every setting in the main window, in place of the cards (Settings in the greeting row, App → Settings &amp;
    /// Help…). One white card:
    ///   Top:    who is signed in and when the settings were last saved | edit details, backup, password, more.
    ///   Left:   the pages, grouped (General · Files · Connections · Printer · Help &amp; system).
    ///   Right:  Preferences, or the page picked: All Settings, Folders, Backup &amp; Restore… are the app's own windows shown
    ///           as pages (<see cref="ModalForm.EmbedIn"/>), made by the main window (MainForm.Settings.cs).
    /// The switches and check boxes of Preferences are saved at once; "Edit details" is saved with Save Changes, because the
    /// theme, the colour and the language restart the app. While a page is <see cref="Busy"/> the view locks its own navigation.
    /// </summary>
    internal sealed class SettingsView : UserControl
    {
        private const int NavWidth = 214, HeaderHeight = 62, MaxSheet = 960, TwoColumns = 640;

        private readonly AppSettings _settings;
        private readonly ToolTip _tip = new ToolTip();
        private readonly Panel _header, _nav, _host, _prefs, _sheet;
        private readonly Label _lblName, _lblSaved;
        private readonly Avatar _avatar;
        private readonly Dictionary<SettingsPage, NavLink> _links = new Dictionary<SettingsPage, NavLink>();
        private readonly List<OptionRow> _options = new List<OptionRow>();

        // ---- Preferences ----
        private readonly Label _title, _headStart, _headWork, _headBackup, _headPrint, _editTitle, _editText;
        private readonly Label _intro, _introLink;
        private readonly Label _lblTheme, _lblColor, _lblLanguage, _lblPrinter, _lblPrinterHint, _lblFolder, _lblFolderState, _lblSaveHint;
        private readonly SelectField _theme, _color, _language, _printer;
        private readonly FolderField _folder;
        private readonly Panel _line;
        private readonly GreenButton _save;
        private string _colorHex;       // picked, not saved yet
        private string _photoFolder;    // picked, not saved yet
        private int _laidOutWidth = -1;

        private ModalForm _form;        // the embedded page, null on Preferences
        private Action _next;           // page asked for while the open one is still stopping its work

        /// <summary>A page was picked: the main window checks the permission and shows it.</summary>
        public event Action<SettingsPage> PageRequested;
        /// <summary>Save Changes: true when everything was saved (the app may be restarting).</summary>
        public Func<SettingsDetails, bool> SaveDetails;
        public event EventHandler ChangePasswordClicked;
        public event EventHandler SignOutClicked;
        /// <summary><see cref="Busy"/> changed: the main window locks or unlocks everything around this view.</summary>
        public event EventHandler BusyChanged;

        /// <summary>The page shown.</summary>
        public SettingsPage Page { get; private set; }

        /// <summary>The open page does work nothing may disturb (backup, restore, update download).</summary>
        public bool Busy { get { return _form != null && !_form.IsDisposed && _form.Busy; } }

        /// <summary>State of the Telegram group reader, for the dot of its link; null = no bot token yet.</summary>
        public Func<ReaderStatus?> TelegramStatus;

        public SettingsView(AppSettings settings)
        {
            _settings = settings;
            DoubleBuffered = true;
            BackColor = Theme.AppBack;
            Margin = new Padding(0);
            _colorHex = CurrentColor;
            _photoFolder = settings.PhotoFolder ?? "";

            // ---- Top: signed-in user | round buttons ----
            _header = new Panel { Dock = DockStyle.Top, Height = HeaderHeight, BackColor = Theme.Surface };
            _avatar = new Avatar { Location = new Point(18, 12) };
            _lblName = Lang.Keep(TextLabel("", Theme.UiFont(9.5f, true), Theme.TextMain));   // a person's name
            _lblSaved = TextLabel("", Theme.Small, Theme.TextSoft);
            _lblName.Location = new Point(66, 13);
            _lblSaved.Location = new Point(66, 32);
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                BackColor = Theme.Surface, Padding = new Padding(0, 12, 10, 0)
            };
            actions.Controls.Add(Round(Theme.IcoEdit, "Edit Details", true, (s, e) => EditDetails()));
            actions.Controls.Add(Round(Theme.IcoBackup, "Backup & Restore", false, (s, e) => Request(SettingsPage.Backup)));
            actions.Controls.Add(Round(Theme.IcoKey, "Change Password…", false, (s, e) => Raise(ChangePasswordClicked)));
            RoundButton more = null;
            more = Round("\uE712", "More", false, (s, e) => ShowMore(more));   // More (…)
            actions.Controls.Add(more);
            _header.Controls.Add(_avatar);
            _header.Controls.Add(_lblName);
            _header.Controls.Add(_lblSaved);
            _header.Controls.Add(actions);

            // ---- Left: title and the pages ----
            _nav = new Panel { Dock = DockStyle.Left, Width = NavWidth, BackColor = Theme.Surface, AutoScroll = true };
            BuildNav();

            // ---- Right: Preferences, or an embedded page ----
            _sheet = new Panel { BackColor = Theme.Surface, Location = new Point(0, 0) };
            _prefs = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, AutoScroll = true };
            _prefs.Controls.Add(_sheet);
            _host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            _host.Controls.Add(_prefs);

            _title = TextLabel("Preferences", Theme.UiFont(12.5f, false, FontStyle.Bold), Theme.TextMain);
            _intro = TextLabel("Switches and check boxes are saved at once. To search every setting of the app and this PC, open",
                Theme.UiFont(9f), Theme.TextSoft);
            // Its own label: a LinkLabel does not colour a link inside a Khmer sentence.
            _introLink = TextLabel("All Settings", Theme.UiFont(9f), Theme.Accent);
            _introLink.Cursor = Cursors.Hand;
            _introLink.Click += (s, e) => Request(SettingsPage.AllSettings);
            _sheet.Controls.Add(_title);
            _sheet.Controls.Add(_intro);
            _sheet.Controls.Add(_introLink);

            // Switches (left column)
            _headStart = Head("WHEN CARD STUDIO STARTS");
            AddOption(_headStart, OptionStyle.Switch, "Auto Load Data on Start", Theme.IcoDatabase,
                "Load the student list used last again when Card Studio opens: the same CSV or Excel file(s), web API, " +
                "SQL Server or Google Sheet. Turn it off to start with an empty list.",
                () => _settings.AutoLoadOnStartup, v => Set(SettingsOption.AutoLoad, v));
            AddOption(_headStart, OptionStyle.Switch, "Daily Backup", Theme.IcoBackup,
                "Save the settings, history and card files to a backup once a day. Photos are not included.",
                () => _settings.AutoBackup, v => Set(SettingsOption.AutoBackup, v));
            AddOption(_headStart, OptionStyle.Switch, "Check for Updates on Start", Theme.IcoSync,
                "Look for a newer version of Card Studio at most once a day.",
                () => _settings.CheckUpdatesOnStartup, v => Set(SettingsOption.CheckUpdates, v));
            _headWork = Head("WHILE YOU WORK");
            AddOption(_headWork, OptionStyle.Switch, "Global Search by Phone Scan", Theme.IcoPhone,
                "Scan a card in the phone app (Check card or Find on PC) and Find Student opens here with that student. " +
                "Turning it on turns off “Filter by phone scan”. Applies right away.",
                () => _settings.PhoneScanGlobalSearch, v => Set(SettingsOption.PhoneScanSearch, v));
            AddOption(_headWork, OptionStyle.Switch, "Dim Behind Popups", Theme.IcoFullScreen,
                "Darken the screen behind a popup window while it is open. Turn it off to keep the windows behind fully " +
                "visible. Applies right away.",
                () => _settings.DimBehindPopups, v => Set(SettingsOption.DimPopups, v));

            // Check boxes (right column)
            _headBackup = Head("INCLUDE IN A BACKUP");
            AddOption(_headBackup, OptionStyle.Check, "Student photos", Theme.IcoPhoto, null,
                () => _settings.BackupIncludePhotos, v => Set(SettingsOption.BackupPhotos, v));
            AddOption(_headBackup, OptionStyle.Check, "Student CSV and Excel files", Theme.IcoDocument, null,
                () => _settings.BackupIncludeCsv, v => Set(SettingsOption.BackupCsv, v));
            _headPrint = Head("PRINTING");
            AddOption(_headPrint, OptionStyle.Check, "List every installed printer", Theme.IcoPrint,
                "List every installed printer, not only card printers",
                () => _settings.ShowAllPrinters, v => Set(SettingsOption.AllPrinters, v));
            AddOption(_headPrint, OptionStyle.Check, "Print backs without messages", Theme.IcoSend,
                "Start printing without messages (no printer check, no tray load messages)",
                () => _settings.PrintBackNoPrompt, v => Set(SettingsOption.PrintBackNoPrompt, v));
            AddOption(_headPrint, OptionStyle.Check, "Offer tags after printing", Theme.IcoTag, null,
                () => !_settings.NoTagsAfterPrint, v => Set(SettingsOption.OfferTags, v));

            // ---- Edit details ----
            _editTitle = TextLabel("Edit details", Theme.UiFont(12.5f, false, FontStyle.Bold), Theme.TextMain);
            _editText = TextLabel("How Card Studio looks, and where it finds the student photos. Nothing changes until you click Save Changes.",
                Theme.UiFont(9f), Theme.TextSoft);
            _sheet.Controls.Add(_editTitle);
            _sheet.Controls.Add(_editText);

            _lblTheme = FieldLabel("Colour theme");
            _theme = AddField(new SelectField(Lang.T("Colour theme"), () => new[] { Lang.T("Light"), Lang.T("Dark") }));
            _theme.DrawMark = (g, i, r) => Theme.DrawIcon(g, i == 1 ? Theme.IcoMoon : Theme.IcoSun, 15f, Theme.Accent, r);
            _theme.SelectedIndex = Theme.Dark ? 1 : 0;
            _lblColor = FieldLabel("Primary colour");
            _color = AddField(new SelectField(Lang.T("Primary colour"), ColorNames));
            _color.DrawMark = DrawColorMark;
            _color.Picking += PickColor;
            if (ColorIndex() == AccentPalette.Presets.Length) _color.TextOverride = Lang.T("Custom colour") + "  " + _colorHex;
            _color.SelectedIndex = ColorIndex();
            _lblLanguage = FieldLabel("Language");
            _language = AddField(new SelectField(Lang.T("Language"), () => new[] { "English", "ខ្មែរ" }));
            _language.DrawMark = (g, i, r) => FlagArt.Draw(g, i == 1 ? "kh" : "gb", new RectangleF(r.X, r.Y + (r.Height - 14) / 2f, 20, 14));
            _language.SelectedIndex = Lang.Khmer ? 1 : 0;
            _lblPrinter = FieldLabel("Card printer");
            _printer = AddField(new SelectField(Lang.T("Card printer"), () => new[] { Or(_settings.PrinterName, Lang.T("(not set)")) }) { Locked = true });
            _printer.SelectedIndex = 0;
            _lblPrinterHint = TextLabel("Chosen on the Cards page: Print setup → Printer.", Theme.Small, Theme.TextMuted);
            _sheet.Controls.Add(_lblPrinterHint);

            _line = new Panel { Height = 1, BackColor = Theme.Border };
            _sheet.Controls.Add(_line);
            _lblFolderState = TextLabel("", Theme.UiFont(8.5f, true), Theme.TextMain);
            _sheet.Controls.Add(_lblFolderState);
            _lblFolder = FieldLabel("Photo folder");
            _folder = AddField(new FolderField());
            _folder.Click += (s, e) => PickFolder();

            _save = AddField(new GreenButton { Text = Lang.T("Save Changes"), Enabled = false });
            _save.Click += (s, e) => Save();
            _lblSaveHint = TextLabel("Card Studio restarts to apply a new theme, colour or language. Printed cards are not affected.",
                Theme.Small, Theme.TextMuted);
            _sheet.Controls.Add(_lblSaveHint);
            foreach (SelectField f in new[] { _theme, _color, _language }) f.SelectedIndexChanged += (s, e) => UpdateDetails();

            // Docking runs in reverse add order: the fill control first, the edges last.
            var card = new ShadowCard(new Padding(4, 4, 4, 8));
            card.Controls.Add(_host);
            card.Controls.Add(_nav);
            card.Controls.Add(_header);
            Controls.Add(card);

            _prefs.ClientSizeChanged += (s, e) => LayoutSheet(false);
            _prefs.VisibleChanged += (s, e) => QueueScrollRange();
            HighlightNav();
            RefreshState();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }

        private static string Or(string text, string fallback) { return string.IsNullOrEmpty(text) ? fallback : text; }
        private static string CurrentColor { get { return AccentPalette.ToHex(Theme.Palette.Base); } }
        private void Raise(EventHandler handler) { if (handler != null) handler(this, EventArgs.Empty); }
        private void Request(SettingsPage page) { if (PageRequested != null) PageRequested(page); }

        // ===================== Building blocks =====================

        private static Label TextLabel(string text, Font font, Color color)
        {
            return new Label { Text = text, Font = font, ForeColor = color, BackColor = Theme.Surface, AutoSize = true, UseMnemonic = false };
        }

        private Label Head(string text)
        {
            Label l = TextLabel(text, Theme.SmallCaps, Theme.TextSoft);
            _sheet.Controls.Add(l);
            return l;
        }

        private Label FieldLabel(string text)
        {
            Label l = TextLabel(text, Theme.UiFont(9.5f), Theme.TextMain);
            l.AutoSize = false;
            l.TextAlign = ContentAlignment.MiddleRight;
            _sheet.Controls.Add(l);
            return l;
        }

        private T AddField<T>(T field) where T : Control
        {
            _sheet.Controls.Add(field);
            return field;
        }

        private RoundButton Round(string glyph, string name, bool primary, EventHandler onClick)
        {
            var b = new RoundButton(glyph, Lang.T(name), primary) { Margin = new Padding(4, 0, 4, 0) };
            b.Click += onClick;
            _tip.SetTip(b, name);
            return b;
        }

        private void AddOption(Label head, OptionStyle style, string title, string glyph, string description, Func<bool> read, Func<bool, bool> write)
        {
            var row = new OptionRow(style, title, glyph, style == OptionStyle.Switch ? description : null) { Read = read, Tag = head };
            if (style == OptionStyle.Check && description != null) _tip.SetTip(row, description);
            row.Click += (s, e) =>
            {
                write(!row.Checked);   // refused (no permission): the row keeps showing the saved value
                RefreshState();
            };
            row.Checked = read();
            _options.Add(AddField(row));
        }

        /// <summary>Saves one switch or check box; set by the main window. False = not allowed.</summary>
        public Func<SettingsOption, bool, bool> SetOption;

        private bool Set(SettingsOption option, bool on) { return SetOption != null && SetOption(option, on); }

        // ===================== Navigation =====================

        private void BuildNav()
        {
            Label title = TextLabel("Settings", Theme.UiFont(19f, false, FontStyle.Bold), Theme.TextMain);
            title.Location = new Point(10, 2);
            _nav.Controls.Add(title);
            int y = 58;
            Group("General", ref y, Link(SettingsPage.Preferences, "Preferences"), Link(SettingsPage.AllSettings, "All Settings", "Ctrl+,"));
            Group("Files", ref y, Link(SettingsPage.Folders, "Folders", "Ctrl+Shift+F"), Link(SettingsPage.Backup, "Backup & Restore", "Ctrl+Shift+B"));
            Group("Connections", ref y, Link(SettingsPage.TelegramBot, "Telegram Bot"));
            Group("Printer", ref y, Link(SettingsPage.DriverSetup, "Epson Driver Setup", "Ctrl+Shift+E"));
            Group("Help & system", ref y, Link(SettingsPage.HelpAbout, "Help & About", "F1"), Link(SettingsPage.SystemInfo, "System Info", "Ctrl+Shift+I"),
                Link(SettingsPage.Updates, "Check for Updates", "Ctrl+U"), Link(SettingsPage.License, "License"));
        }

        private void Group(string heading, ref int y, params NavLink[] links)
        {
            Label head = TextLabel(heading, Theme.UiFont(8.75f), Theme.TextMuted);
            head.Location = new Point(14, y);
            _nav.Controls.Add(head);
            y += 23;
            foreach (NavLink link in links)
            {
                link.SetBounds(14, y, NavWidth - 34, 27);
                _nav.Controls.Add(link);
                y += 27;
            }
            y += 14;
        }

        private NavLink Link(SettingsPage page, string text, string shortcut = null)
        {
            var link = new NavLink(text);
            link.Click += (s, e) => Request(page);
            if (shortcut != null) _tip.SetToolTip(link, shortcut);
            _links[page] = link;
            return link;
        }

        private void HighlightNav()
        {
            foreach (KeyValuePair<SettingsPage, NavLink> l in _links) l.Value.Active = l.Key == Page;
        }

        /// <summary>"…" menu of the top row.</summary>
        private void ShowMore(Control at)
        {
            ContextMenuStrip menu = ThemedMenu.Create();
            menu.Items.Add(ThemedMenu.Item(Lang.T("Open Settings Folder"), OpenSettingsFolder));
            menu.Items.Add(ThemedMenu.Item(Lang.T("Help & About") + "\tF1", () => Request(SettingsPage.HelpAbout)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(ThemedMenu.Item(Lang.T("Sign Out"), () => Raise(SignOutClicked)));
            ShowMenu(menu, at, true);
        }

        /// <summary>Drops a menu under a control and disposes it once the picked command has run.</summary>
        private static void ShowMenu(ContextMenuStrip menu, Control under, bool alignRight)
        {
            menu.Closed += (s, e) => { if (under.IsHandleCreated) under.BeginInvoke((Action)menu.Dispose); };
            if (alignRight) menu.Show(under, new Point(under.Width, under.Height + 4), ToolStripDropDownDirection.BelowLeft);
            else menu.Show(under, new Point(0, under.Height + 3));
        }

        private void OpenSettingsFolder()
        {
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", File.Exists(AppSettings.FilePath)
                    ? "/select,\"" + AppSettings.FilePath + "\"" : "\"" + Path.GetDirectoryName(AppSettings.FilePath) + "\"");
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "Could not open the folder:\n\n" + ex.Message, "Settings", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===================== Pages =====================

        /// <summary>
        /// Shows the form made by <paramref name="create"/> as <paramref name="page"/>, after closing the page open now. When
        /// that one is still stopping its work (an update check), the new page follows as soon as it has closed.
        /// </summary>
        public void ShowForm(SettingsPage page, Func<ModalForm> create)
        {
            if (Busy) return;
            if (!CloseOpenPage(() => ShowForm(page, create))) return;
            ModalForm form = create();
            if (form == null) return;

            _form = form;
            Page = page;
            HighlightNav();
            form.BusyChanged += OnFormBusyChanged;
            form.FormClosed += OnFormClosed;
            form.EmbedIn(_host);
            form.BringToFront();
            _prefs.Visible = false;   // hidden after the page shows, so the space never flashes empty
        }

        public void ShowPreferences()
        {
            if (!CloseOpenPage(ShowPreferences)) return;
            ShowPreferencesNow();
        }

        /// <summary>Closes the open page, which hands its results to the main window. False while it is still working.</summary>
        public bool ClosePage() { return CloseOpenPage(null); }

        /// <summary>
        /// Closes the open page. False when it is still stopping its work: it closes by itself in a moment, and
        /// <paramref name="next"/> runs then.
        /// </summary>
        private bool CloseOpenPage(Action next)
        {
            if (_form == null) return true;
            _next = null;
            _form.Close();   // raises FormClosed at once, unless the page has work to stop first
            if (_form == null) return true;
            _next = next;
            return false;
        }

        private void OnFormBusyChanged(object sender, EventArgs e)
        {
            _nav.Enabled = _header.Enabled = !Busy;
            Raise(BusyChanged);
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            var form = (ModalForm)sender;
            form.BusyChanged -= OnFormBusyChanged;
            form.FormClosed -= OnFormClosed;
            if (form != _form) return;
            bool focused = form.ContainsFocus;
            _form = null;
            _nav.Enabled = _header.Enabled = true;
            Raise(BusyChanged);
            ShowPreferencesNow();
            if (focused) _links[SettingsPage.Preferences].Focus();
            Action next = _next;
            _next = null;
            if (next != null && IsHandleCreated) BeginInvoke(next);
        }

        private void ShowPreferencesNow()
        {
            Page = SettingsPage.Preferences;
            _prefs.Visible = true;
            HighlightNav();
            RefreshState();
            LayoutSheet(false);
        }

        // ===================== Keyboard =====================

        /// <summary>Keys of the view itself (called by the main window first). True = done.</summary>
        public bool HandleKey(Keys keyData)
        {
            if (_form == null)
            {
                if (keyData != (Keys.Control | Keys.F)) return false;
                Request(SettingsPage.AllSettings);   // the page with the search box
                return true;
            }
            if (_form.ContainsFocus) return false;
            if (keyData == Keys.Escape) { ShowPreferences(); return true; }
            if (!IsPageKey(keyData)) return false;
            _form.SelectNextControl(null, true, true, true, false);
            return true;
        }

        /// <summary>A key the open page handles itself, that means something else in the main window (Ctrl+F, F5, Esc, Ctrl+V).</summary>
        public bool PageTakesKey(Keys keyData)
        {
            return _form != null && _form.ContainsFocus && IsPageKey(keyData);
        }

        private static bool IsPageKey(Keys keyData)
        {
            return keyData == Keys.Escape || keyData == Keys.F5 || keyData == (Keys.Control | Keys.F) || keyData == (Keys.Control | Keys.V);
        }

        // ===================== Preferences =====================

        /// <summary>Reads the saved settings again: they can change elsewhere (Print setup, the phone, Backup &amp; Restore).</summary>
        public void RefreshState()
        {
            foreach (OptionRow row in _options) row.Checked = row.Read();

            UserAccount me = Session.Current;
            _lblName.Text = me == null ? Lang.T("Card Studio") : me.Name;
            _avatar.Text = Avatar.Initials(_lblName.Text);
            DateTime? saved = LastSaved();
            _lblSaved.Text = saved == null ? "" : Lang.F("Settings last saved {0}", AppDate.FormatWithTime(saved.Value));

            NavLink telegram = _links[SettingsPage.TelegramBot];
            switch (TelegramStatus == null ? null : TelegramStatus())
            {
                case null: telegram.SetState("Not set up", Color.Empty); break;
                case ReaderStatus.Connected: telegram.SetState("Connected", Theme.Success); break;
                case ReaderStatus.Validating:
                case ReaderStatus.Connecting:
                case ReaderStatus.Reconnecting: telegram.SetState("Connecting", Theme.Warning); break;
                case ReaderStatus.Error: telegram.SetState("Stopped", Theme.Danger); break;
                default: telegram.SetState("Disconnected", Color.Empty); break;
            }
            _tip.SetToolTip(telegram, telegram.StateText);

            LicenseStatus license = LicenseService.Check();
            NavLink licenseLink = _links[SettingsPage.License];
            licenseLink.SetState(!license.IsActivated ? (license.State == LicenseState.Expired ? "Expired" : "Not activated")
                                 : license.ExpiresSoon ? "Expires soon" : "Active",
                                 !license.IsActivated ? Theme.Danger : license.ExpiresSoon ? Theme.Warning : Theme.Success);
            _tip.SetToolTip(licenseLink, licenseLink.StateText + "  ·  " + Lang.T(license.Describe()));

            bool newer = UpdateService.IsNewerThanRunning(_settings.AvailableUpdateVersion);
            _links[SettingsPage.Updates].SetState(newer ? "Update available" : null, newer ? Theme.Warning : Color.Empty);

            // A folder not picked here yet follows the saved one (it may be changed on the Folders page).
            if (_shownFolder == _photoFolder) _photoFolder = _settings.PhotoFolder ?? "";
            _shownFolder = _settings.PhotoFolder ?? "";
            UpdateFolder();
            _printer.Invalidate();
            UpdateDetails();
        }

        private string _shownFolder = "";   // the saved photo folder at the last RefreshState

        private static DateTime? LastSaved()
        {
            try { return File.Exists(AppSettings.FilePath) ? File.GetLastWriteTime(AppSettings.FilePath) : (DateTime?)null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Scrolls to "Edit details" and puts the cursor in its first field.</summary>
        private void EditDetails()
        {
            if (!CloseOpenPage(EditDetails)) return;
            ShowPreferencesNow();
            _prefs.PerformLayout();   // the scroll range must be there now, not a moment later
            _prefs.AutoScrollPosition = new Point(0, Math.Max(0, _editTitle.Top - 8));
            _theme.Focus();
        }

        private static string[] ColorNames()
        {
            return AccentPalette.Presets.Select(p => Lang.T(p.Name)).Concat(new[] { Lang.T("Custom…") }).ToArray();
        }

        private int ColorIndex()
        {
            int i = Array.FindIndex(AccentPalette.Presets, p => string.Equals(p.Hex, _colorHex, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? AccentPalette.Presets.Length : i;
        }

        private void DrawColorMark(Graphics g, int index, RectangleF r)
        {
            Color c;
            if (index < AccentPalette.Presets.Length) c = AccentPalette.Presets[index].Base;
            else if (ColorIndex() != index || !AccentPalette.TryParseHex(_colorHex, out c))
            {
                Theme.DrawIcon(g, Theme.IcoColor, 15f, Theme.TextSoft, r);
                return;
            }
            using (var b = new SolidBrush(c)) g.FillEllipse(b, r.X + 1, r.Y + (r.Height - 16) / 2f, 16, 16);
        }

        /// <summary>A colour picked in the list; Custom… opens the colour page with its live preview.</summary>
        private void PickColor(int index)
        {
            if (index < AccentPalette.Presets.Length) _colorHex = AccentPalette.Presets[index].Hex;
            else
                using (var form = new ThemeColorForm(_colorHex))
                {
                    if (form.ShowDialog(this) != DialogResult.OK) return;
                    _colorHex = form.SelectedHex;
                }
            _color.TextOverride = ColorIndex() < AccentPalette.Presets.Length ? null : Lang.T("Custom colour") + "  " + _colorHex;
            _color.SelectedIndex = ColorIndex();
            _color.Invalidate();
            UpdateDetails();
        }

        private void PickFolder()
        {
            using (var dlg = new FolderBrowserDialog
            {
                Description = Lang.T("Folder with photos named {StudentId}.jpg / .png"), SelectedPath = _photoFolder
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                _photoFolder = dlg.SelectedPath;
            }
            UpdateFolder();
            UpdateDetails();
        }

        private void UpdateFolder()
        {
            _folder.Path = _photoFolder;
            string problem = _photoFolder.Length == 0 ? "No photo folder is set yet." : !Directory.Exists(_photoFolder) ? "Folder not found." : "";
            _lblFolderState.Text = problem;
            _lblFolderState.ForeColor = _photoFolder.Length == 0 ? Theme.TextMain : Theme.Warning;
            LayoutSheet(true);
        }

        private SettingsDetails Details
        {
            get
            {
                return new SettingsDetails
                {
                    Dark = _theme.SelectedIndex == 1, Khmer = _language.SelectedIndex == 1, AccentHex = _colorHex, PhotoFolder = _photoFolder
                };
            }
        }

        /// <summary>Save Changes is on only while something differs from what is saved.</summary>
        private void UpdateDetails()
        {
            SettingsDetails d = Details;
            _save.Enabled = d.Dark != Theme.Dark || d.Khmer != Lang.Khmer || d.PhotoFolder != (_settings.PhotoFolder ?? "") ||
                            !string.Equals(d.AccentHex, CurrentColor, StringComparison.OrdinalIgnoreCase);
        }

        private void Save()
        {
            if (SaveDetails != null && SaveDetails(Details)) RefreshState();
        }

        // ===================== Layout =====================

        /// <summary>
        /// Places everything on the Preferences page: the switches and the check boxes in two columns (one under the other in
        /// a narrow window), then the details as a form.
        /// </summary>
        private void LayoutSheet(bool force)
        {
            if (_save == null || _prefs.ClientSize.Width <= 0) return;
            int width = _prefs.ClientSize.Width;
            if (!force && width == _laidOutWidth) return;
            _laidOutWidth = width;

            const int left = 16, gap = 30;
            int w = Math.Min(MaxSheet, width - left - 20);
            _sheet.SuspendLayout();
            _title.Location = new Point(left - 2, 6);
            int y = _title.Bottom + 6;
            int introTop = y;
            y = PlaceText(_intro, left, y, w);
            int sentenceW = _intro.GetPreferredSize(Size.Empty).Width;
            if (sentenceW + _introLink.PreferredWidth <= w) _introLink.Location = new Point(left + sentenceW, introTop);
            else { _introLink.Location = new Point(left, y + 2); y += 2 + _introLink.PreferredHeight; }
            y += 18;

            bool two = w >= TwoColumns;
            int leftW = two ? (w - gap) * 55 / 100 : w;
            int rightX = two ? left + leftW + gap : left, rightW = two ? w - leftW - gap : w;
            int a = PlaceGroup(_headStart, left, y, leftW);
            a = PlaceGroup(_headWork, left, a + 14, leftW);
            int b = PlaceGroup(_headBackup, rightX, two ? y : a + 14, rightW);
            b = PlaceGroup(_headPrint, rightX, b + 14, rightW);
            y = Math.Max(a, b) + 26;

            _editTitle.Location = new Point(left - 2, y);
            y = PlaceText(_editText, left, _editTitle.Bottom + 6, w) + 18;

            int labelW = Math.Min(150, w / 3), fieldX = left + labelW + 16, fieldW = Math.Min(320, w - labelW - 16);
            y = PlaceField(_lblTheme, _theme, left, labelW, fieldX, fieldW, y) + 12;
            y = PlaceField(_lblColor, _color, left, labelW, fieldX, fieldW, y) + 12;
            y = PlaceField(_lblLanguage, _language, left, labelW, fieldX, fieldW, y) + 12;
            y = PlaceField(_lblPrinter, _printer, left, labelW, fieldX, fieldW, y) + 5;
            y = PlaceText(_lblPrinterHint, fieldX, y, w - labelW - 16) + 20;

            _line.SetBounds(left, y, w, 1);
            y += 20;
            _lblFolderState.Visible = _lblFolderState.Text.Length > 0;
            if (_lblFolderState.Visible) y = PlaceText(_lblFolderState, fieldX, y, w - labelW - 16) + 8;
            y = PlaceField(_lblFolder, _folder, left, labelW, fieldX, Math.Min(460, w - labelW - 16), y) + 22;
            _save.SetBounds(fieldX, y, fieldW, 40);
            y = PlaceText(_lblSaveHint, fieldX, _save.Bottom + 8, w - labelW - 16) + 24;
            _sheet.Size = new Size(left + w, y);
            _sheet.ResumeLayout(true);
            _prefs.AutoScrollMinSize = new Size(0, y);
            QueueScrollRange();
        }

        /// <summary>A range set while the page is still being shown is not applied by Windows Forms until the next layout.</summary>
        private void QueueScrollRange()
        {
            if (!_prefs.IsHandleCreated) return;   // VisibleChanged asks again
            _prefs.BeginInvoke((Action)(() => { if (!_prefs.IsDisposed && _prefs.Visible) _prefs.PerformLayout(); }));
        }

        private static int PlaceText(Label label, int x, int y, int width)
        {
            label.MaximumSize = new Size(width, 0);
            label.AutoSize = true;
            label.Location = new Point(x, y);
            return y + label.GetPreferredSize(new Size(width, 0)).Height;
        }

        private static int PlaceField(Label label, Control field, int x, int labelW, int fieldX, int fieldW, int y)
        {
            label.SetBounds(x, y, labelW, field.Height);
            field.SetBounds(fieldX, y, fieldW, field.Height);
            return field.Bottom;
        }

        private int PlaceGroup(Label head, int x, int y, int width)
        {
            head.Location = new Point(x - 1, y);
            y += head.PreferredHeight + 9;
            foreach (OptionRow row in _options.Where(o => o.Tag == head))
            {
                // The rows keep room around their card for the hover shadow, so they start a little to the left.
                row.SetBounds(x - OptionRow.Rim, y - OptionRow.Rim, width + 2 * OptionRow.Rim, row.HeightFor(width));
                y += row.Height - 2 * OptionRow.Rim + (row.Style == OptionStyle.Switch ? 9 : 2);
            }
            return y;
        }

        // ===================== Controls =====================

        private enum OptionStyle { Switch, Check }

        private static void Round(Graphics g, RectangleF r, float radius, Color fill, Color border)
        {
            using (GraphicsPath p = Theme.RoundRect(r, radius))
            {
                if (!fill.IsEmpty) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (!border.IsEmpty) using (var pen = new Pen(border)) g.DrawPath(pen, p);
            }
        }

        /// <summary>Base of the view's own controls: paints itself, works with Space / Enter, and knows hover and pressed.</summary>
        private abstract class FlatControl : Control
        {
            protected bool Hover, Down;

            protected FlatControl()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
                         ControlStyles.UserPaint | ControlStyles.Selectable, true);
                BackColor = Theme.Surface;
                Cursor = Cursors.Hand;
                TabStop = true;
                AccessibleRole = AccessibleRole.PushButton;
            }

            protected bool FocusRing { get { return Focused && ShowFocusCues; } }

            protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { Hover = Down = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { Down = true; Focus(); Invalidate(); }
                base.OnMouseDown(e);
            }

            protected override void OnClick(EventArgs e)
            {
                var mouse = e as MouseEventArgs;
                if (mouse == null || mouse.Button == MouseButtons.Left) base.OnClick(e);
            }

            protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Enter || base.IsInputKey(keyData); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyData == Keys.Enter || e.KeyData == Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
                base.OnKeyDown(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);
                Theme.HighQuality(e.Graphics);
                Draw(e.Graphics);
            }

            protected abstract void Draw(Graphics g);

            protected static void Text1(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags extra = 0)
            {
                TextRenderer.DrawText(g, text, font, r, color, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | extra);
            }
        }

        /// <summary>
        /// One option: a bordered card with an icon, title, description and a green switch, or a flat line with a check box.
        /// The card rises (border and shadow) under the mouse.
        /// </summary>
        private sealed class OptionRow : FlatControl
        {
            public const int Rim = 5;
            private const int TextLeft = 50, SwitchW = 38;
            private static readonly Font TitleFont = Theme.UiFont(9.25f, true), PlainFont = Theme.UiFont(9.25f), DescFont = Theme.UiFont(8.25f);
            private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

            private readonly string _glyph, _description;
            private bool _checked;
            public readonly OptionStyle Style;
            public Func<bool> Read;

            public OptionRow(OptionStyle style, string title, string glyph, string description)
            {
                Style = style;
                Text = Lang.T(title);
                _glyph = glyph;
                _description = Lang.T(description ?? "");
                AccessibleName = Text;
                AccessibleDescription = _description;
                AccessibleRole = AccessibleRole.CheckButton;
            }

            public bool Checked
            {
                get { return _checked; }
                set
                {
                    if (_checked == value) return;
                    _checked = value;
                    Invalidate();
                    if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
                }
            }

            protected override AccessibleObject CreateAccessibilityInstance() { return new RowAccessible(this); }

            /// <summary>Tells screen readers whether the option is on.</summary>
            private sealed class RowAccessible : ControlAccessibleObject
            {
                private readonly OptionRow _row;
                public RowAccessible(OptionRow row) : base(row) { _row = row; }
                public override AccessibleStates State { get { return base.State | (_row.Checked ? AccessibleStates.Checked : AccessibleStates.None); } }
                public override string DefaultAction { get { return _row.Checked ? "Uncheck" : "Check"; } }
                public override void DoDefaultAction() { _row.OnClick(EventArgs.Empty); }
            }

            private int DescriptionHeight(int cardWidth)
            {
                if (_description.Length == 0) return 0;
                return TextRenderer.MeasureText(_description, DescFont, new Size(Math.Max(80, cardWidth - TextLeft - SwitchW - 28), int.MaxValue), Wrap).Height;
            }

            private static int LineHeight(Font font)
            {
                return TextRenderer.MeasureText("Ag", font, Size.Empty, TextFormatFlags.NoPadding).Height;
            }

            /// <summary>Height with the rim, for a card this wide.</summary>
            public int HeightFor(int cardWidth)
            {
                int desc = DescriptionHeight(cardWidth);
                return 2 * Rim + (Style == OptionStyle.Check ? 38 : Math.Max(46, LineHeight(TitleFont) + (desc > 0 ? 3 + desc : 0) + 20));
            }

            protected override void Draw(Graphics g)
            {
                var card = new RectangleF(Rim + 0.5f, Rim + 0.5f, Width - 2 * Rim - 1f, Height - 2 * Rim - 1f);
                bool raised = Hover || FocusRing;
                if (raised) Theme.DrawShadow(g, card, 7, Theme.Dark ? Color.Black : Theme.TextSoft, Rim - 1, 26, 1f);
                if (raised || Style == OptionStyle.Switch)
                    Round(g, card, 7, Theme.Surface, FocusRing ? Theme.Accent : raised ? AccentPalette.Mix(Theme.Border, Theme.TextMuted, 0.5) : Theme.Border);

                Theme.DrawIcon(g, _glyph, 17f, Theme.TextSoft, new RectangleF(card.X + 8, card.Y, 32, card.Height));
                int x = Rim + TextLeft, right = Width - Rim - 14;
                if (Style == OptionStyle.Check)
                {
                    DrawCheck(g, new RectangleF(right - 18, Height / 2f - 9, 18, 18));
                    Text1(g, Text, PlainFont, Theme.TextMain, new Rectangle(x, 0, right - 28 - x, Height));
                    return;
                }
                DrawSwitch(g, new RectangleF(right - SwitchW, Height / 2f - 9, SwitchW, 18));
                int textW = right - SwitchW - 14 - x, title = LineHeight(TitleFont), desc = DescriptionHeight(Width - 2 * Rim);
                int y = (Height - title - (desc > 0 ? 3 + desc : 0)) / 2;
                Text1(g, Text, TitleFont, Theme.TextMain, new Rectangle(x, y, textW, title));
                if (desc > 0)
                    TextRenderer.DrawText(g, _description, DescFont, new Rectangle(x, y + title + 3, textW, desc + 2), Theme.TextSoft, Wrap);
            }

            /// <summary>On: solid green knob on a pale green track. Off: light knob on a grey track.</summary>
            private void DrawSwitch(Graphics g, RectangleF r)
            {
                Color off = AccentPalette.Mix(Theme.Surface, Theme.TextMuted, 0.45);
                Round(g, new RectangleF(r.X, r.Y + 2, r.Width, r.Height - 4), (r.Height - 4) / 2, _checked ? AccentPalette.Mix(Theme.Surface, Theme.Success, 0.38) : off, Color.Empty);
                var knob = new RectangleF(_checked ? r.Right - 18 : r.X, r.Y, 18, 18);
                using (var b = new SolidBrush(_checked ? Theme.Success : Theme.Dark ? Theme.TextSoft : Color.White)) g.FillEllipse(b, knob);
                if (!_checked) using (var pen = new Pen(Theme.TextMuted)) g.DrawEllipse(pen, knob.X + 0.5f, knob.Y + 0.5f, 17, 17);
            }

            /// <summary>On: green box with a white tick, on a soft green halo. Off: an empty outlined box.</summary>
            private void DrawCheck(Graphics g, RectangleF r)
            {
                var box = new RectangleF(r.X + 1.5f, r.Y + 1.5f, 15, 15);
                if (!_checked)
                {
                    using (GraphicsPath p = Theme.RoundRect(box, 3))
                    using (var pen = new Pen(Hover ? Theme.Success : Theme.TextSoft, 1.6f)) g.DrawPath(pen, p);
                    return;
                }
                using (var b = new SolidBrush(Theme.SuccessSoft)) g.FillEllipse(b, RectangleF.Inflate(r, 5, 5));
                Round(g, box, 3, Theme.Success, Color.Empty);
                using (var pen = new Pen(Theme.Dark ? Theme.Surface : Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(box.X + 3.6f, box.Y + 7.8f), new PointF(box.X + 6.4f, box.Y + 10.6f), new PointF(box.X + 11.4f, box.Y + 4.8f) });
            }
        }

        /// <summary>A page in the left column: bold text, underlined in the accent colour while its page is shown.</summary>
        private sealed class NavLink : FlatControl
        {
            private static readonly Font Bold = Theme.UiFont(9.25f, true), Underlined = Theme.UiFont(9.25f, true, FontStyle.Underline);
            private bool _active;
            private Color _dot = Color.Empty;

            public NavLink(string text)
            {
                Text = Lang.T(text);
                AccessibleName = Text;
                AccessibleRole = AccessibleRole.Link;
            }

            public bool Active { get { return _active; } set { _active = value; Invalidate(); } }

            /// <summary>State in words, for the tip and screen readers.</summary>
            public string StateText { get; private set; }

            /// <summary>A dot after the text (Color.Empty = none) and what it means.</summary>
            public void SetState(string text, Color dot)
            {
                StateText = Lang.T(text ?? "");
                AccessibleDescription = StateText;
                _dot = dot;
                Invalidate();
            }

            protected override void Draw(Graphics g)
            {
                Color ink = !Enabled ? Theme.TextMuted : _active || Hover ? Theme.Accent : Theme.TextMain;
                Font font = _active ? Underlined : Bold;
                int w = TextRenderer.MeasureText(Text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                Text1(g, Text, font, ink, new Rectangle(3, 0, Width - 6, Height));
                if (!_dot.IsEmpty) using (var b = new SolidBrush(_dot)) g.FillEllipse(b, Math.Min(Width - 10, 3 + w + 9), Height / 2f - 3, 7, 7);
                if (FocusRing) Round(g, new RectangleF(0.5f, 1.5f, Width - 1.5f, Height - 3.5f), 5, Color.Empty, Theme.Accent);
            }
        }

        /// <summary>Round icon button of the top row; the first one is filled with the primary colour.</summary>
        private sealed class RoundButton : FlatControl
        {
            private readonly string _glyph;
            private readonly bool _primary;

            public RoundButton(string glyph, string name, bool primary)
            {
                _glyph = glyph;
                _primary = primary;
                AccessibleName = name;
                Size = new Size(36, 36);
            }

            protected override void Draw(Graphics g)
            {
                Color fill = !Enabled ? Theme.Tile
                           : _primary ? (Down ? Theme.ButtonPressed : Hover ? Theme.ButtonHover : Theme.ButtonA)
                           : Down ? Theme.AccentSoftDown : Hover ? Theme.AccentSoft : Theme.Tile;
                var r = new RectangleF(1.5f, 1.5f, 32, 32);
                using (var b = new SolidBrush(fill)) g.FillEllipse(b, r);
                Theme.DrawIcon(g, _glyph, 14f, !Enabled ? Theme.TextMuted : _primary ? Color.White : Theme.TextMain, r);
                if (FocusRing) using (var pen = new Pen(Theme.Accent, 1.6f)) g.DrawEllipse(pen, 0.8f, 0.8f, 33.4f, 33.4f);
            }
        }

        /// <summary>Initials of the signed-in user in a soft circle.</summary>
        private sealed class Avatar : Control
        {
            private static readonly Font InitialFont = Theme.UiFont(10.5f, true);

            public Avatar()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                Size = new Size(38, 38);
                BackColor = Theme.Surface;
                AccessibleRole = AccessibleRole.Graphic;
            }

            /// <summary>First letter of the first and the last word; whole letters, so Khmer vowels stay with their consonant.</summary>
            public static string Initials(string name)
            {
                string[] words = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0) return "";
                string first = StringInfo.GetNextTextElement(words[0]);
                return (words.Length == 1 ? first : first + StringInfo.GetNextTextElement(words[words.Length - 1])).ToUpperInvariant();
            }

            protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);
                Theme.HighQuality(e.Graphics);
                using (var b = new SolidBrush(Theme.AccentSoft)) e.Graphics.FillEllipse(b, 0.5f, 0.5f, 36, 36);
                TextRenderer.DrawText(e.Graphics, Text, InitialFont, new Rectangle(0, 0, 37, 37), Theme.Accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        /// <summary>
        /// Drop-down field: a mark (icon, colour, flag) and the choice in an outlined box; a click, Enter or Alt+↓ opens the
        /// choices, ↑ ↓ step through them. <see cref="Locked"/> = shown only, with a padlock.
        /// </summary>
        private sealed class SelectField : FlatControl
        {
            private static readonly Font ValueFont = Theme.UiFont(9.75f);
            private readonly Func<string[]> _items;
            private readonly string _name;
            private int _selected = -1;
            private string _override;
            private bool _locked;

            /// <summary>Draws the mark of a choice in the box and in the list; null = no marks.</summary>
            public Action<Graphics, int, RectangleF> DrawMark;
            /// <summary>Takes over what picking a choice does (the last one is then a command, not a value); null = select it.</summary>
            public event Action<int> Picking;
            public event EventHandler SelectedIndexChanged;

            public SelectField(string name, Func<string[]> items)
            {
                _name = name;
                _items = items;
                Height = 38;
                AccessibleRole = AccessibleRole.ComboBox;
                AccessibleName = name;
            }

            public bool Locked
            {
                get { return _locked; }
                set { _locked = value; TabStop = !value; Cursor = value ? Cursors.Default : Cursors.Hand; }
            }

            /// <summary>Shown in place of the selected choice's own text ("Custom colour  #123456"); null = its text.</summary>
            public string TextOverride { get { return _override; } set { _override = value; Invalidate(); } }

            public int SelectedIndex
            {
                get { return _selected; }
                set
                {
                    if (_selected == value) return;
                    _selected = value;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }

            private string Value
            {
                get
                {
                    if (_override != null) return _override;
                    string[] items = _items();
                    return _selected >= 0 && _selected < items.Length ? items[_selected] : "";
                }
            }

            protected override AccessibleObject CreateAccessibilityInstance() { return new FieldAccessible(this); }

            private sealed class FieldAccessible : ControlAccessibleObject
            {
                private readonly SelectField _field;
                public FieldAccessible(SelectField field) : base(field) { _field = field; }
                public override string Value { get { return _field.Value; } set { } }
            }

            private void Pick(int index)
            {
                if (Picking != null) Picking(index);
                else SelectedIndex = index;
            }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                if (_locked) return;
                string[] items = _items();
                ContextMenuStrip menu = ThemedMenu.Create();
                menu.ShowImageMargin = DrawMark != null;
                menu.MinimumSize = new Size(Width, 0);
                for (int i = 0; i < items.Length; i++)
                {
                    int index = i;
                    ToolStripMenuItem item = ThemedMenu.Item(items[i], () => Pick(index));
                    item.Padding = new Padding(0, 3, 0, 3);
                    if (index == _selected) item.Font = new Font(menu.Font, FontStyle.Bold);
                    if (DrawMark != null)
                    {
                        item.ImageScaling = ToolStripItemImageScaling.None;
                        item.Image = new Bitmap(20, 18);
                        using (Graphics g = Graphics.FromImage(item.Image))
                        {
                            Theme.HighQuality(g);
                            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;   // no ClearType on a clear bitmap
                            DrawMark(g, index, new RectangleF(0, 0, 20, 18));
                        }
                    }
                    menu.Items.Add(item);
                }
                ShowMenu(menu, this, false);
                if (_selected >= 0 && _selected < menu.Items.Count) menu.Items[_selected].Select();
            }

            protected override bool IsInputKey(Keys keyData)
            {
                return keyData == Keys.Up || keyData == Keys.Down || base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyData == (Keys.Alt | Keys.Down) || e.KeyData == Keys.F4) { OnClick(EventArgs.Empty); e.Handled = true; }
                else if (!_locked && (e.KeyData == Keys.Up || e.KeyData == Keys.Down))
                {
                    int to = _selected + (e.KeyData == Keys.Down ? 1 : -1), last = _items().Length - (Picking != null ? 2 : 1);
                    if (to >= 0 && to <= last) Pick(to);
                    e.Handled = true;
                }
                base.OnKeyDown(e);
            }

            protected override void Draw(Graphics g)
            {
                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                Round(g, r, 7, _locked ? Theme.Tile : Theme.Surface, Focused ? Theme.Accent : Hover && !_locked ? Theme.TextMuted : AccentPalette.Mix(Theme.Border, Theme.TextMuted, 0.35));
                int x = 13;
                if (DrawMark != null && _selected >= 0)
                {
                    DrawMark(g, _selected, new RectangleF(x, 0, 20, Height));
                    x += 29;
                }
                Text1(g, Value, ValueFont, _locked ? Theme.TextSoft : Theme.TextMain, new Rectangle(x, 0, Width - x - 38, Height));
                Theme.DrawIcon(g, _locked ? "\uE72E" : "\uE70D", _locked ? 15f : 11f, Theme.TextSoft, new RectangleF(Width - 36, 0, 28, Height));   // Lock / ChevronDown
            }
        }

        /// <summary>"Choose folder | path" pill: a click opens the folder dialog.</summary>
        private sealed class FolderField : FlatControl
        {
            private static readonly Font CaptionFont = Theme.UiFont(8.75f, true), PathFont = Theme.UiFont(9.25f);
            private readonly string _caption = Lang.T("Choose Folder");
            private string _path = "";

            public FolderField()
            {
                Height = 34;
                AccessibleName = _caption;
            }

            public string Path
            {
                set { _path = value ?? ""; AccessibleDescription = _path; Invalidate(); }
            }

            protected override void Draw(Graphics g)
            {
                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                int captionW = TextRenderer.MeasureText(_caption, CaptionFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 32;
                Round(g, r, r.Height / 2, Theme.Tile, Color.Empty);
                using (GraphicsPath p = Theme.RoundRect(r, r.Height / 2))
                using (var b = new SolidBrush(AccentPalette.Mix(Theme.Tile, Theme.TextMuted, Down ? 0.5 : Hover ? 0.42 : 0.3)))
                {
                    GraphicsState state = g.Save();
                    g.SetClip(new RectangleF(0, 0, captionW, Height));
                    g.FillPath(b, p);
                    g.Restore(state);
                }
                Text1(g, _caption, CaptionFont, Theme.TextMain, new Rectangle(0, 0, captionW, Height), TextFormatFlags.HorizontalCenter);
                bool none = _path.Length == 0;
                TextRenderer.DrawText(g, none ? Lang.T("No folder chosen") : _path, PathFont, new Rectangle(captionW + 10, 0, Width - captionW - 24, Height),
                    none ? Theme.TextMuted : Theme.TextSoft, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                    TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis);
                if (FocusRing) Round(g, r, r.Height / 2, Color.Empty, Theme.Accent);
            }
        }

        /// <summary>Save Changes: a full green pill, grey while there is nothing to save.</summary>
        private sealed class GreenButton : FlatControl
        {
            private static readonly Font CaptionFont = Theme.UiFont(10.5f, true);
            private static readonly Color Green = Color.FromArgb(27, 132, 82);   // white text on it: 4.7:1

            protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = Text; Invalidate(); }

            protected override void Draw(Graphics g)
            {
                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                Color fill = !Enabled ? Theme.Tile : Down ? AccentPalette.Mix(Green, Color.Black, 0.18) : Hover ? AccentPalette.Mix(Green, Color.Black, 0.08) : Green;
                Round(g, r, r.Height / 2, fill, Color.Empty);
                Text1(g, Text, CaptionFont, Enabled ? Color.White : Theme.TextMuted, ClientRectangle, TextFormatFlags.HorizontalCenter);
                if (FocusRing) Round(g, RectangleF.Inflate(r, -3, -3), r.Height / 2 - 3, Color.Empty, Color.White);
            }
        }
    }

    /// <summary>The switches and check boxes of the Preferences page, saved one by one by the main window.</summary>
    internal enum SettingsOption
    {
        AutoLoad, AutoBackup, CheckUpdates, PhoneScanSearch, DimPopups, BackupPhotos, BackupCsv, AllPrinters, PrintBackNoPrompt, OfferTags
    }
}
