using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Roles of the main window (<see cref="Session"/>): menu commands the signed-in user may not use are left out of the
    /// menus, and every guarded command checks <see cref="Allow"/> itself as well, so a shortcut, a button, a drop or the
    /// Settings &amp; Help page cannot get round it. The user chip in the header shows who is signed in, with Change
    /// Password… and Sign Out. Users, roles and Member permissions are managed in Card Studio Admin (ADMIN_CARD ›
    /// Users &amp; Permissions…), which reaches this PC through the admin agent (MainForm.Admin.cs, Services\UserAdmin.cs);
    /// a change from there is shown at once by <see cref="ReloadPermissions"/>.
    /// </summary>
    public partial class MainForm
    {
        private const string IcoSignOut = "\uF3B1";   // SignOut (Segoe MDL2 Assets / Fluent Icons)

        /// <summary>Menu commands, by their English name, that need a permission. Commands not listed are open to everyone.</summary>
        private static readonly Dictionary<string, Permission> CommandPermissions = new Dictionary<string, Permission>
        {
            // Data
            { "Import Students…", Permission.ImportData },
            { "CSV Files…", Permission.ImportData },
            { "Excel Files…", Permission.ImportData },
            { "Enroll Student…", Permission.ImportData },
            { "SQL Data Filter…", Permission.ImportData },
            { "Data Workspaces…", Permission.ManageWorkspaces },
            { "RFID Cards", Permission.TagsAndRfid },
            { "Student Tags", Permission.TagsAndRfid },
            { "Tag Today's Prints", Permission.TagsAndRfid },
            { "Print Queue", Permission.PrintQueue },
            { "Print History", Permission.PrintHistory },
            { "Gallery", Permission.Gallery },
            // Card
            { "Photo Folder…", Permission.EditPhotos },
            { "Remove Background…", Permission.EditPhotos },
            { "Edit Photo…", Permission.EditPhotos },
            { "Add Clothes to Photos…", Permission.EditPhotos },
            { "Card Template…", Permission.DesignCards },
            { "Card Designer…", Permission.DesignCards },
            { "Card Text…", Permission.DesignCards },
            { "PDF Designer…", Permission.DesignCards },
            { "Preview & PDF…", Permission.CardPreview },
            { "Copy Card Image", Permission.CardPreview },
            { "Copy Card with Message…", Permission.CardPreview },
            { "Full Screen", Permission.CardPreview },
            // Report
            { "Student Dashboard", Permission.StudentDashboard },
            { "Card Check", Permission.StudentDashboard },
            { "Photo Report — All Files…", Permission.ViewReports },
            { "Photo Report — By File…", Permission.ViewReports },
            { "Photo Report — By Faculty…", Permission.ViewReports },
            { "Student Groups by File…", Permission.ViewReports },
            { "Card Stock…", Permission.ViewReports },
            // Telegram: the reader, and the bot and corrections (the menu shows when one of its commands may be used)
            { "Group Message Reader", Permission.TelegramReader },
            { "Connect", Permission.Telegram },
            { "Bot Settings…", Permission.Telegram },
            { "Open Messages File", Permission.Telegram },
            { "Import Chat Export…", Permission.Telegram },
            { "Student Corrections…", Permission.Telegram },
            { "Student Corrections (Excel)", Permission.Telegram },
            { "Copy /update Form for Students", Permission.Telegram },
            { "Student Messages…", Permission.Telegram },
            { "Student Photos…", Permission.Telegram },
            // App
            { "Mobile App…", Permission.MobileApp },
            { "Team…", Permission.Team },
            { "Add Member…", Permission.CreateMembers },
        };

        /// <summary>
        /// True when the signed-in user may do this; otherwise tells them who can, and returns false. Put it first in every
        /// command that needs a permission.
        /// </summary>
        private bool Allow(Permission permission)
        {
            return PermissionPrompt.Allow(this, permission);
        }

        /// <summary>Every menu item that needs a permission, so <see cref="ReloadPermissions"/> can show or hide it again.</summary>
        private readonly List<KeyValuePair<ToolStripItem, Permission>> _gatedItems = new List<KeyValuePair<ToolStripItem, Permission>>();

        /// <summary>
        /// Buttons and other controls shown only with a permission (print side and print buttons, View List…), so
        /// <see cref="ReloadPermissions"/> can show or hide them again.
        /// </summary>
        private readonly List<KeyValuePair<Control, Permission>> _gatedControls = new List<KeyValuePair<Control, Permission>>();

        private PillButton _userChip;

        /// <summary>
        /// What can be changed on the Print setup card (Show all, the Tray page's boxes and Save): enabled only with
        /// <see cref="Permission.PrintSetup"/>, so without it the card still shows the setup but cannot change it.
        /// </summary>
        private readonly List<Control> _printSetupEditors = new List<Control>();
        /// <summary>"View only" in the Print setup card's header, shown without Print Setup.</summary>
        private Label _lblSetupViewOnly;
        /// <summary>Driver Setup… on the Print setup card: enabled only with <see cref="Permission.DriverSetup"/>.</summary>
        private Button _btnDriverSetup;
        /// <summary>Check Printer on the Print setup card: enabled only with <see cref="Permission.CheckPrinter"/>.</summary>
        private Button _btnCheckPrinter;
        /// <summary>Test Print on the Print setup card: enabled only with <see cref="Permission.TestPrint"/>.</summary>
        private Button _btnTestPrint;
        /// <summary>Print Queue… on the Print setup card: enabled only with <see cref="Permission.PrintQueue"/>.</summary>
        private Button _btnPrintQueue;

        /// <summary>Index of the RFID tab on the Print setup card (Printer | Tray | RFID); it needs <see cref="Permission.RfidTab"/>.</summary>
        private const int RfidSetupTab = 2;

        /// <summary>
        /// Print setup card: editable with Print Setup, read-only without (again after a permission change). An RFID tab the
        /// user may no longer use goes back to Printer.
        /// </summary>
        private void ApplyPrintSetupPermission()
        {
            bool can = Session.Can(Permission.PrintSetup);
            if (_cboPrinter != null) _cboPrinter.Enabled = can && _cboPrinter.Items.Count > 0;
            foreach (Control c in _printSetupEditors) c.Enabled = can;
            if (_lblSetupViewOnly != null) _lblSetupViewOnly.Visible = !can;
            if (_btnDriverSetup != null) _btnDriverSetup.Enabled = Session.Can(Permission.DriverSetup);
            if (_btnCheckPrinter != null) _btnCheckPrinter.Enabled = Session.Can(Permission.CheckPrinter);
            if (_btnTestPrint != null) _btnTestPrint.Enabled = Session.Can(Permission.TestPrint);
            if (_btnPrintQueue != null) _btnPrintQueue.Enabled = Session.Can(Permission.PrintQueue);
            if (_setupTabs != null && _setupTabs.SelectedIndex == RfidSetupTab && !Session.Can(Permission.RfidTab))
                _setupTabs.SelectedIndex = 0;
        }

        /// <summary>Leaves a menu item out (Available = false) when the signed-in user does not have the permission.</summary>
        private T Gate<T>(T item, Permission permission) where T : ToolStripItem
        {
            _gatedItems.Add(new KeyValuePair<ToolStripItem, Permission>(item, permission));
            if (!Session.Can(permission)) item.Available = false;
            return item;
        }

        /// <summary>Hides a control when the signed-in user does not have the permission (and shows it again on a reload).</summary>
        private T GateControl<T>(T control, Permission permission) where T : Control
        {
            _gatedControls.Add(new KeyValuePair<Control, Permission>(control, permission));
            control.Visible = Session.Can(permission);
            return control;
        }

        /// <summary>Called by AddCommand: leaves out a command listed in <see cref="CommandPermissions"/> the user may not use.</summary>
        private void GateCommand(ToolStripMenuItem item, string text)
        {
            Permission needed;
            if (CommandPermissions.TryGetValue(text, out needed)) Gate(item, needed);
        }

        /// <summary>False when <paramref name="item"/> was gated by <see cref="Gate{T}"/> and the user lacks that permission.</summary>
        private bool GateAllows(ToolStripItem item)
        {
            foreach (KeyValuePair<ToolStripItem, Permission> g in _gatedItems)
                if (ReferenceEquals(g.Key, item) && !Session.Can(g.Value)) return false;
            return true;
        }

        /// <summary>
        /// Reloads what the signed-in user may see, after Card Studio Admin changed the users or the Member permissions: every
        /// gated menu command and button, the user chip (name, role). A Students, Dashboard or Telegram view
        /// the user may no longer open goes back to Cards. No restart and no new sign-in needed.
        /// </summary>
        private void ReloadPermissions()
        {
            foreach (KeyValuePair<ToolStripItem, Permission> g in _gatedItems) g.Key.Available = Session.Can(g.Value);
            if (_menuBar != null) TidyMenus(_menuBar);

            foreach (KeyValuePair<Control, Permission> g in _gatedControls) g.Key.Visible = Session.Can(g.Value);
            if (_telegramView != null) _telegramView.CanManage = Session.Can(Permission.Telegram);
            if (_listView != null) _listView.ApplyPermissions();   // its Export button
            if (_dashView != null) _dashView.ApplyPermissions();   // and the Dashboard's
            ApplyPrintSetupPermission();
            UpdateStudentInfo();   // the Student card's details: shown or hidden
            UpdateTileRfidButtons();   // Copy RFID under the cards

            UpdateUserChip();

            if (_settingsView != null)
            {
                Permission? page = PagePermission(_settingsView.Page);
                if (page != null && !Session.Can(page.Value)) _settingsView.ClosePage();
                _settingsView.RefreshState();   // the name in its top row
            }

            Permission? needed = ViewPermission(CurrentView);
            if (needed != null && !Session.Can(needed.Value)) _viewTabs.SelectedIndex = (int)MainView.Cards;
        }

        /// <summary>
        /// After the menus are built, and again after <see cref="ReloadPermissions"/>: hides separators left at the top, at the
        /// bottom or next to each other by the commands left out, and a whole menu whose commands are all left out (e.g.
        /// Report for a Member without reports); shows a menu again once one of its commands is allowed.
        /// </summary>
        private void TidyMenus(MenuStrip bar)
        {
            foreach (ToolStripItem top in bar.Items)
            {
                var menu = top as ToolStripMenuItem;
                if (menu == null || menu.DropDownItems.Count == 0) continue;
                ToolStripItem pending = null;   // separator kept only if a command follows it
                bool any = false;
                foreach (ToolStripItem item in menu.DropDownItems)
                {
                    if (item is ToolStripSeparator)
                    {
                        item.Available = false;
                        if (any) pending = item;
                        continue;
                    }
                    if (!item.Available) continue;
                    if (pending != null) { pending.Available = true; pending = null; }
                    any = true;
                }
                menu.Available = any && GateAllows(menu);
            }
        }

        // ===================== App menu / header chip =====================

        /// <summary>The account commands at the end of the App menu.</summary>
        private void AddAccountCommands(ToolStripMenuItem app)
        {
            app.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(app, "Add Member…", Theme.IcoAddPerson, AddMember, null,
                "Create a Member account that can sign in to Card Studio on this PC");
            AddCommand(app, "Change Password…", Theme.IcoKey, ChangeMyPassword, null, "Change the password you sign in with");
            AddCommand(app, "Sign Out", IcoSignOut, SignOut, null,
                "Close Card Studio and open the Sign In window, for another user to sign in");
        }

        /// <summary>
        /// Header chip "👤 Name · Admin": who is signed in. Click: a small menu with Change Password… and Sign Out.
        /// </summary>
        private Control BuildUserChip()
        {
            var chip = _userChip = new PillButton(PillKind.Ghost)
            {
                AutoSize = true, MinimumSize = new Size(0, 36),
                Padding = new Padding(10, 0, 10, 0), Margin = new Padding(0, 0, 4, 0), Glyph = Theme.IcoPeople
            };
            Lang.Keep(chip);   // a person's name: never looked up in the Khmer table
            UpdateUserChip();
            chip.Click += (s, e) =>
            {
                ContextMenuStrip menu = ThemedMenu.Create();
                menu.Items.Add(ThemedMenu.Item(Lang.T("Change Password…"), ChangeMyPassword));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Sign Out"), SignOut));
                menu.Closed += (s2, e2) => BeginInvoke((Action)menu.Dispose);
                menu.Show(chip, new Point(0, chip.Height));
            };
            return chip;
        }

        /// <summary>Name and role of the signed-in user on the header chip (again after the administrator changes them).</summary>
        private void UpdateUserChip()
        {
            if (_userChip == null) return;
            UserAccount me = Session.Current;
            string role = me == null ? "" : Lang.T(me.IsAdmin ? "Admin" : "Member");
            _userChip.Text = me == null ? "" : me.Name + "  ·  " + role;
            _tip.SetTip(_userChip, me == null ? "" : Lang.F("Signed in as {0} ({1}) · {2}", me.Name, me.Username, role));
        }

        /// <summary>App › Change Password…: the signed-in user's own password.</summary>
        private void ChangeMyPassword()
        {
            if (Session.Current == null) return;
            using (var form = new ChangePasswordForm(Session.Users, Session.Current))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
            }
            SetStatus("Your password is changed.");
        }

        /// <summary>App › Add Member…: a new Member account on this PC (AddMemberForm.cs).</summary>
        private void AddMember()
        {
            if (!Allow(Permission.CreateMembers)) return;
            if (Session.Users == null) return;
            UserAccount added;
            using (var form = new AddMemberForm(Session.Users, Session.Current))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                added = form.Added;
            }
            SetStatus(Lang.F("Member {0} ({1}) added. They can sign in now.", added.Name, added.Username));
        }

        /// <summary>App › Sign Out: saves the settings and restarts Card Studio, which opens the Sign In window.</summary>
        private void SignOut()
        {
            string text = Lang.T("Sign out of Card Studio?") + "\n\n" +
                          Lang.T("The app closes and opens the Sign In window again. Your settings are saved.");
            if (AppDialog.Show(this, text, Lang.T("Sign Out"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Application.Restart();   // closing the main window saves the settings (OnFormClosing)
        }

        // ===================== Views =====================

        /// <summary>The view shown now (Cards when none of the others is).</summary>
        private MainView CurrentView
        {
            get
            {
                if (ListShown) return MainView.Students;
                if (DashboardShown) return MainView.Dashboard;
                if (TelegramShown) return MainView.Telegram;
                if (CheckShown) return MainView.CardCheck;
                if (SettingsShown) return MainView.Settings;
                return MainView.Cards;
            }
        }

        /// <summary>The permission a view of the main window needs; null for Cards and Settings, which everyone may see (its pages: PagePermission).</summary>
        private static Permission? ViewPermission(MainView view)
        {
            switch (view)
            {
                case MainView.Students: return Permission.StudentList;
                case MainView.Dashboard:
                case MainView.CardCheck: return Permission.StudentDashboard;
                case MainView.Telegram: return Permission.TelegramReader;
                default: return null;
            }
        }

        /// <summary>
        /// The Students, Dashboard, Telegram and Card Check tabs need a permission; false (after telling the user) when it is missing.
        /// Every way to a view (tab, All Students, menu, shortcut) goes through the tabs, so this check covers them all.
        /// </summary>
        private bool AllowView(MainView view)
        {
            Permission? needed = ViewPermission(view);
            return needed == null || Allow(needed.Value);
        }
    }

    /// <summary>
    /// The "Permission Required" check of every window and view: true when the signed-in user may do this; otherwise tells
    /// them who they are signed in as and whom to ask, and returns false.
    /// </summary>
    internal static class PermissionPrompt
    {
        public static bool Allow(IWin32Window owner, Permission permission)
        {
            if (Session.Can(permission)) return true;
            UserAccount me = Session.Current;
            string who = me == null ? "" : Lang.F("You are signed in as {0} ({1}).", me.Name, Lang.T(me.IsAdmin ? "Admin" : "Member")) + " ";
            string text = Lang.F("You do not have permission for {0}.", Lang.T(PermissionInfo.Title(permission))) + "\n\n" + who +
                          Lang.T("Ask the administrator to allow it for you in Card Studio Admin › Users & Permissions….");
            AppDialog.Show(owner, text, Lang.T("Permission Required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }
}
