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
            { "Print Queue", Permission.PrintCards },
            // Card
            { "Photo Folder…", Permission.EditPhotos },
            { "Remove Background…", Permission.EditPhotos },
            { "Edit Photo…", Permission.EditPhotos },
            { "Add Clothes to Photos…", Permission.EditPhotos },
            { "Card Template…", Permission.DesignCards },
            { "Card Designer…", Permission.DesignCards },
            { "Card Text…", Permission.DesignCards },
            { "PDF Designer…", Permission.DesignCards },
            // Report
            { "Student Dashboard", Permission.ViewReports },
            { "Photo Report — All Files…", Permission.ViewReports },
            { "Photo Report — By File…", Permission.ViewReports },
            { "Photo Report — By Faculty…", Permission.ViewReports },
            { "Student Groups by File…", Permission.ViewReports },
            { "Card Stock…", Permission.ViewReports },
            // App
            { "Mobile App…", Permission.MobileApp },
        };

        /// <summary>
        /// True when the signed-in user may do this; otherwise tells them who can, and returns false. Put it first in every
        /// command that needs a permission.
        /// </summary>
        private bool Allow(Permission permission)
        {
            if (Session.Can(permission)) return true;
            UserAccount me = Session.Current;
            string who = me == null ? "" : Lang.F("You are signed in as {0} ({1}).", me.Name, Lang.T(me.IsAdmin ? "Admin" : "Member")) + " ";
            string text = Lang.F("You do not have permission for {0}.", Lang.T(PermissionInfo.Title(permission))) + "\n\n" + who +
                          Lang.T("Ask the administrator to allow it for Members in Card Studio Admin › Users & Permissions….");
            AppDialog.Show(this, text, Lang.T("Permission Required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        /// <summary>Every menu item that needs a permission, so <see cref="ReloadPermissions"/> can show or hide it again.</summary>
        private readonly List<KeyValuePair<ToolStripItem, Permission>> _gatedItems = new List<KeyValuePair<ToolStripItem, Permission>>();

        /// <summary>Print side and the print buttons of the top bar: shown only with <see cref="Permission.PrintCards"/>.</summary>
        private readonly List<Control> _printControls = new List<Control>();

        private PillButton _userChip;
        private Label _lblGreeting;

        /// <summary>Leaves a menu item out (Available = false) when the signed-in user does not have the permission.</summary>
        private T Gate<T>(T item, Permission permission) where T : ToolStripItem
        {
            _gatedItems.Add(new KeyValuePair<ToolStripItem, Permission>(item, permission));
            if (!Session.Can(permission)) item.Available = false;
            return item;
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
        /// gated menu command, the print buttons, the user chip (name, role) and the greeting. A Dashboard or Telegram view the
        /// user may no longer open goes back to Cards. No restart and no new sign-in needed.
        /// </summary>
        private void ReloadPermissions()
        {
            foreach (KeyValuePair<ToolStripItem, Permission> g in _gatedItems) g.Key.Available = Session.Can(g.Value);
            if (_menuBar != null) TidyMenus(_menuBar);

            bool print = Session.Can(Permission.PrintCards);
            foreach (Control c in _printControls) c.Visible = print;

            UpdateUserChip();
            if (_lblGreeting != null) _lblGreeting.Text = Greeting();

            MainView view = CurrentView;
            if ((view == MainView.Dashboard && !Session.Can(Permission.ViewReports)) ||
                (view == MainView.Telegram && !Session.Can(Permission.Telegram)))
                _viewTabs.SelectedIndex = (int)MainView.Cards;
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
                return MainView.Cards;
            }
        }

        /// <summary>The Dashboard and Telegram tabs need a permission; false (after telling the user) when it is missing.</summary>
        private bool AllowView(MainView view)
        {
            if (view == MainView.Dashboard) return Allow(Permission.ViewReports);
            if (view == MainView.Telegram) return Allow(Permission.Telegram);
            return true;
        }
    }
}
