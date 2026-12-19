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
    /// Users &amp; Permissions…), which reaches this PC through the admin agent (MainForm.Admin.cs, Services\UserAdmin.cs).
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

        /// <summary>Leaves a menu item out (Available = false) when the signed-in user does not have the permission.</summary>
        private static T Gate<T>(T item, Permission permission) where T : ToolStripItem
        {
            if (!Session.Can(permission)) item.Available = false;
            return item;
        }

        /// <summary>Called by AddCommand: leaves out a command listed in <see cref="CommandPermissions"/> the user may not use.</summary>
        private static void GateCommand(ToolStripMenuItem item, string text)
        {
            Permission needed;
            if (CommandPermissions.TryGetValue(text, out needed)) Gate(item, needed);
        }

        /// <summary>
        /// After the menus are built: hides separators left at the top, at the bottom or next to each other by the commands
        /// left out, and a whole menu whose commands are all left out (e.g. Report for a Member without reports).
        /// </summary>
        private static void TidyMenus(MenuStrip bar)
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
                if (!any) menu.Available = false;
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
            UserAccount me = Session.Current;
            string role = me == null ? "" : Lang.T(me.IsAdmin ? "Admin" : "Member");
            var chip = new PillButton(PillKind.Ghost)
            {
                Text = me == null ? "" : me.Name + "  ·  " + role, AutoSize = true, MinimumSize = new Size(0, 36),
                Padding = new Padding(10, 0, 10, 0), Margin = new Padding(0, 0, 4, 0), Glyph = Theme.IcoPeople
            };
            Lang.Keep(chip);   // a person's name: never looked up in the Khmer table
            if (me != null) _tip.SetTip(chip, Lang.F("Signed in as {0} ({1}) · {2}", me.Name, me.Username, role));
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
