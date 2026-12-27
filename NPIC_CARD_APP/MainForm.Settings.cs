using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// The Settings view of the main window (<see cref="SettingsView"/>): Settings in the greeting row, App → Settings &amp;
    /// Help…, and the shortcuts of its pages (Ctrl+, Ctrl+Shift+F, Ctrl+Shift+B, Ctrl+Shift+E, Ctrl+Shift+I, Ctrl+U). This part
    /// makes the page forms, takes over their results when they close, and saves what is changed on Preferences.
    /// Driver Setup… on the Print setup card and Bot Settings… of the Telegram menu still open as popups over the work at hand.
    /// </summary>
    public partial class MainForm
    {
        private SettingsView _settingsView;
        private bool SettingsShown { get { return _settingsView != null && _settingsView.Visible; } }

        /// <summary>A backup, a restore or an update download is running on a Settings page: everything else waits for it.</summary>
        private bool SettingsBusy { get { return _settingsView != null && _settingsView.Busy; } }

        private SettingsView BuildSettingsView()
        {
            var view = new SettingsView(_settings)
            {
                Dock = DockStyle.Fill, Visible = false,
                SetOption = SetSettingsOption, SaveDetails = SaveSettingsDetails, TelegramStatus = TelegramHubStatus
            };
            view.PageRequested += ShowSettings;
            view.ChangePasswordClicked += (s, e) => ChangeMyPassword();
            view.SignOutClicked += (s, e) => SignOut();
            view.BusyChanged += (s, e) =>
            {
                // Everything around the view is locked, as it was behind a popup.
                bool free = !view.Busy;
                _topBar.Enabled = free;
                foreach (Control c in _dashboard.Controls)
                    if (c != _bodyHost) c.Enabled = free;
            };
            return view;
        }

        /// <summary>The permission a page needs; null = open to everyone.</summary>
        private static Permission? PagePermission(SettingsPage page)
        {
            switch (page)
            {
                case SettingsPage.AllSettings:
                case SettingsPage.Folders:
                case SettingsPage.Backup:
                case SettingsPage.License: return Permission.ManageSettings;
                case SettingsPage.TelegramBot: return Permission.Telegram;
                case SettingsPage.DriverSetup: return Permission.DriverSetup;
                default: return null;
            }
        }

        /// <summary>Opens a page of the Settings view, from any view.</summary>
        private void ShowSettings(SettingsPage page)
        {
            if (SettingsBusy) return;
            Permission? needed = PagePermission(page);
            if (needed != null && !Allow(needed.Value)) return;   // MainForm.Roles.cs

            if (!SettingsShown) _viewTabs.SelectedIndex = (int)MainView.Settings;
            if (!SettingsShown) return;
            if (page == SettingsPage.Preferences) _settingsView.ShowPreferences();
            else if (_settingsView.Page != page) _settingsView.ShowForm(page, () => CreateSettingsPage(page));
        }

        /// <summary>The form of a page. Its FormClosed handler here applies what was changed on it.</summary>
        private ModalForm CreateSettingsPage(SettingsPage page)
        {
            switch (page)
            {
                case SettingsPage.AllSettings: return AllSettingsPage();
                case SettingsPage.Folders: return FoldersPage();
                case SettingsPage.Backup: return BackupPage();
                case SettingsPage.TelegramBot:
                {
                    var form = new TelegramBotSettingsForm(Telegram, _settings, () => SaveSettings(false));
                    form.FormClosed += (s, e) => AfterTelegramBotSettings();
                    return form;
                }
                case SettingsPage.DriverSetup:
                {
                    ReadUiToSettings();   // the page saves _settings, so it must hold the current tray values
                    var form = new EpsonDriverForm(_settings);
                    form.FormClosed += (s, e) => AfterDriverSetup(form);
                    return form;
                }
                case SettingsPage.HelpAbout: return HelpPage(HelpForm.Page.Overview);
                case SettingsPage.SystemInfo: return HelpPage(HelpForm.Page.SystemInfo);
                case SettingsPage.Updates:
                {
                    var form = new UpdateForm(_settings);
                    form.FormClosed += (s, e) => AfterUpdates(form);
                    return form;
                }
                case SettingsPage.License:
                {
                    ActivationForm form = ActivationForm.CreateRenew();
                    form.FormClosed += (s, e) => { if (form.DialogResult == DialogResult.OK) AfterLicenseRenewed(); };
                    return form;
                }
                default: return null;
            }
        }

        /// <summary>
        /// Every setting (app + this PC), including tray values not saved yet. Students loaded with SQL Server… there are shown
        /// on the cards.
        /// </summary>
        private ModalForm AllSettingsPage()
        {
            ReadUiToSettings();
            var form = new SettingsOverviewForm(_settings);
            // Applied at once: until the controls follow, any save would write their old values over the imported ones.
            form.Imported += (s, e) => ApplyImportedSettings();
            form.FormClosed += (s, e) =>
            {
                UpdateRfidPanel();   // an imported settings file may use another RFID file
                List<Student> students = form.SqlStudents;
                string source = form.SqlSource;
                if (students == null) return;
                BeginInvoke((Action)(() =>   // after the page has closed
                {
                    _viewTabs.SelectedIndex = (int)MainView.Cards;
                    ShowSqlStudents(students, source);
                }));
            };
            return form;
        }

        /// <summary>Import… replaced _settings: refresh every control, or closing the app would save the old tray values back.</summary>
        private void ApplyImportedSettings()
        {
            LoadPrinters();          // falls back to an installed card printer if the imported one is not on this PC
            ApplySettingsToUi();
            ApplyHiddenTabs();       // MainForm.ViewTabs.cs
            SaveSettings(false);
            ModalBackdrop.Enabled = _settings.DimBehindPopups;
            UpdatePageInfo();
            UpdatePreview();
            UpdateSlotHint();
            SetStatus("Settings imported.");
        }

        /// <summary>Folders: every folder the app uses. A new Photo Folder chosen there is saved and shown here.</summary>
        private ModalForm FoldersPage()
        {
            var form = new FolderManagerForm(_settings);
            form.FormClosed += (s, e) =>
            {
                if (form.SettingsChanged) SaveSettings(false);
                if (!form.PhotoFolderChanged) return;
                UpdatePreview();
                SetStatus("Photo folder: " + _settings.PhotoFolder);
            };
            return form;
        }

        /// <summary>
        /// Backup &amp; Restore. After a restore the app restarts without saving: the restored settings, history and card files
        /// on disk must not be overwritten by the ones this window still holds.
        /// </summary>
        private ModalForm BackupPage()
        {
            ReadUiToSettings();   // a backup saves the settings as they are now, tray values included
            var form = new BackupForm(_settings);
            form.FormClosed += (s, e) =>
            {
                if (form.Restored)
                {
                    _settingsReplaced = true;
                    BeginInvoke((Action)Application.Restart);   // after the page has closed
                }
                else if (form.SettingsChanged) SaveSettings(false);
            };
            return form;
        }

        private ModalForm HelpPage(HelpForm.Page topic)
        {
            ReadUiToSettings();   // System info shows the current printer and folders
            bool khmer = _settings.HelpKhmer;
            var form = new HelpForm(_settings, topic, _students.Count, _source);
            form.FormClosed += (s, e) => { if (_settings.HelpKhmer != khmer) SaveSettings(false); };   // the guide's language is remembered
            return form;
        }

        /// <summary>A new serial number was saved on the License page.</summary>
        private void AfterLicenseRenewed()
        {
            UpdateTitle();
            string state = LicenseService.Check().Describe();
            SetStatus("License: " + state + ".");
            BeginInvoke((Action)(() =>
                AppDialog.Show(this, "The new serial number is saved.\n\n" + state + ".", "License", MessageBoxButtons.OK, MessageBoxIcon.Information)));
        }

        // ===================== Preferences =====================

        /// <summary>
        /// A switch or check box of Preferences: applied and saved at once. False when the signed-in user may not change it
        /// (the same permission as where it can also be changed).
        /// </summary>
        private bool SetSettingsOption(SettingsOption option, bool on)
        {
            switch (option)
            {
                case SettingsOption.AutoLoad: SetAutoLoadOnStartup(on); return true;
                case SettingsOption.PhoneScanSearch: SetPhoneScanGlobalSearch(on); return true;
                case SettingsOption.DimPopups: SetDimBehindPopups(on); return true;
                case SettingsOption.CheckUpdates: _settings.CheckUpdatesOnStartup = on; break;
                case SettingsOption.AutoBackup:
                    if (!Allow(Permission.ManageSettings)) return false;
                    _settings.AutoBackup = on;
                    break;
                case SettingsOption.BackupPhotos:
                    if (!Allow(Permission.ManageSettings)) return false;
                    _settings.BackupIncludePhotos = on;
                    break;
                case SettingsOption.BackupCsv:
                    if (!Allow(Permission.ManageSettings)) return false;
                    _settings.BackupIncludeCsv = on;
                    break;
                case SettingsOption.AllPrinters:
                    if (!Allow(Permission.PrintSetup)) return false;
                    _chkAllPrinters.Checked = on;   // lists the printers again and saves
                    return true;
                case SettingsOption.PrintBackNoPrompt:
                    if (!Allow(Permission.PrintCards)) return false;
                    _settings.PrintBackNoPrompt = on;
                    break;
                case SettingsOption.OfferTags:
                    if (!Allow(Permission.TagsAndRfid)) return false;
                    _settings.NoTagsAfterPrint = !on;
                    break;
            }
            SaveSettings(false);
            return true;
        }

        /// <summary>
        /// Save Changes on Preferences. The photo folder applies at once; a new theme, colour or language restarts the app
        /// (every window reads them once at start-up), so that is asked first. False = nothing was saved.
        /// </summary>
        private bool SaveSettingsDetails(SettingsDetails d)
        {
            bool folder = d.PhotoFolder != (_settings.PhotoFolder ?? "");
            bool color = !string.Equals(d.AccentHex, AccentPalette.ToHex(Theme.Palette.Base), StringComparison.OrdinalIgnoreCase);
            bool language = d.Khmer != Lang.Khmer;
            bool restart = d.Dark != Theme.Dark || color || language;
            // The folder can be changed on the Folders page (Manage Settings) and in Photo Folder… (Edit Photos).
            if (folder && !Session.Can(Permission.ManageSettings) && !Allow(Permission.EditPhotos)) return false;

            if (restart)
            {
                // A new language is asked in both: the reader may know only the one switched to.
                string question = !language ? "Save and restart Card Studio?"
                    : d.Khmer ? "Switch Card Studio to Khmer?\nប្តូរ Card Studio ទៅជាភាសាខ្មែរ?"
                    : "ប្តូរ Card Studio ទៅជាភាសាអង់គ្លេស?\nSwitch Card Studio to English?";
                string text = question +
                    "\n\nThe app restarts to apply it. Your settings are saved and a student list opened from a file " +
                    "comes back by itself; students imported from the API or SQL Server must be loaded again.\n\n" +
                    "Printed cards are not affected.";
                if (AppDialog.Show(this, text, "Settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            }

            string oldFolder = _settings.PhotoFolder, oldColor = _settings.AccentColor, oldLanguage = _settings.UiLanguage;
            bool oldDark = _settings.DarkMode, oldHelp = _settings.HelpKhmer;
            ReadUiToSettings();
            _settings.PhotoFolder = d.PhotoFolder;
            _settings.DarkMode = d.Dark;
            // The default violet is saved as "not set", so it follows the app's default if that ever changes.
            if (color)
                _settings.AccentColor = string.Equals(d.AccentHex, AccentPalette.ToHex(AccentPalette.DefaultBase), StringComparison.OrdinalIgnoreCase)
                    ? null : d.AccentHex;
            if (language)
            {
                _settings.UiLanguage = d.Khmer ? Lang.KhmerCode : Lang.EnglishCode;
                _settings.HelpKhmer = d.Khmer;   // the user guide opens in the same language
            }
            try
            {
                _settings.Save();
            }
            catch (Exception ex)
            {
                _settings.PhotoFolder = oldFolder;
                _settings.AccentColor = oldColor;
                _settings.UiLanguage = oldLanguage;
                _settings.DarkMode = oldDark;
                _settings.HelpKhmer = oldHelp;
                ShowError(ex);
                return false;
            }
            if (restart)
            {
                Application.Restart();
                return true;
            }
            UpdatePreview();
            SetStatus("Photo folder: " + d.PhotoFolder);
            return true;
        }
    }
}
