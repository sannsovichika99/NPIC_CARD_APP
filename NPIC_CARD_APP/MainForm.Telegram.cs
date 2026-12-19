using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Main window ↔ Telegram group reader (Telegram menu, and the Telegram tab in the greeting row, which shows the Group
    /// Message Reader in place of the cards: <see cref="TelegramReaderView"/>). The reader runs for the whole session once
    /// connected, also while another view is shown; with "Connect when Card Studio starts" on it connects at start-up.
    /// Its events arrive on background threads and are marshalled with BeginInvoke.
    /// </summary>
    public partial class MainForm
    {
        private TelegramReaderService _telegram;
        private ToolStripMenuItem _miTelegramConnect;

        private TelegramReaderService Telegram
        {
            get
            {
                if (_telegram != null) return _telegram;
                _telegram = new TelegramReaderService(new JsonStorageService(JsonStorageService.DefaultPath));
                _telegram.ErrorOccurred += OnTelegramError;
                _telegram.FindStudent = FindStudentForTelegram;
                _telegram.CorrectionReceived += OnTelegramCorrection;
                return _telegram;
            }
        }

        /// <summary>The Telegram menu: the reader page, connect / disconnect, and the saved messages file.</summary>
        private ToolStripMenuItem BuildTelegramMenu()
        {
            ToolStripMenuItem telegram = TopMenu("Telegram");
            AddCommand(telegram, "Group Message Reader", Theme.IcoMessage, ShowTelegramReader, "Ctrl+Shift+Y",
                "Show the messages of your Telegram groups and forum topics in the main window instead of the cards: read by your bot " +
                "and saved to messages.json (Ctrl+Shift+Y)");
            _miTelegramConnect = AddCommand(telegram, "Connect", Theme.IcoSend, ToggleTelegramReader, null,
                "Start or stop reading the groups with the saved bot token");
            AddCommand(telegram, "Bot Settings…", Theme.IcoSettings, ShowTelegramBotSettings, null,
                "The bot token, connecting when Card Studio starts, and where the messages are saved");
            telegram.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(telegram, "Open Messages File", Theme.IcoOpenFolder, OpenTelegramMessagesFolder, null,
                "Show messages.json, where the group messages are saved, in Windows Explorer");
            telegram.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(telegram, "Student Corrections…", Theme.IcoEdit, () => ShowStudentCorrections(null), null,
                "Check the corrections students sent to the bot with /update, and update their name_kh, name_en, gender and " +
                "date of birth in the student list with one click");
            AddCommand(telegram, "Student Corrections (Excel)", Theme.IcoOpenFolder, OpenStudentCorrections, null,
                "Open student-corrections.xlsx: the corrections students sent to the bot with /update (Khmer name, Latin name, " +
                "gender, date of birth…), with their values now and the new ones");
            AddCommand(telegram, "Copy /update Form for Students", Theme.IcoCopy, CopyCorrectionForm, null,
                "Copy the instructions and the /update form, to post in your Telegram group: students fill in what is wrong " +
                "and send it to the bot");
            telegram.DropDownOpening += (s, e) => UpdateTelegramMenu();
            return telegram;
        }

        private void UpdateTelegramMenu()
        {
            if (_miTelegramConnect == null) return;
            bool active = _telegram != null && _telegram.IsActive;
            _miTelegramConnect.Text = Lang.T(active ? "Disconnect" : "Connect");
        }

        /// <summary>Telegram → Group Message Reader (Ctrl+Shift+Y): the reader in the main window; again, back to the cards.</summary>
        private void ShowTelegramReader()
        {
            _viewTabs.SelectedIndex = (int)(TelegramShown ? MainView.Cards : MainView.Telegram);
        }

        /// <summary>Settings &amp; Help → Telegram Bot…, Telegram → Bot Settings…: the bot token, auto-connect and messages file.</summary>
        private void ShowTelegramBotSettings()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            using (var form = new TelegramBotSettingsForm(Telegram, _settings, () => SaveSettings(false))) form.ShowDialog(this);
        }

        /// <summary>The reader's state for the Settings &amp; Help page; null when no bot token is saved yet.</summary>
        private ReaderStatus? TelegramHubStatus()
        {
            if (_telegram != null && _telegram.Status != ReaderStatus.Disconnected) return _telegram.Status;
            return string.IsNullOrEmpty(_settings.TelegramBotToken) ? (ReaderStatus?)null : ReaderStatus.Disconnected;
        }

        /// <summary>Connect / Disconnect of the menu: with no saved token, opens Bot Settings to paste one.</summary>
        private async void ToggleTelegramReader()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            if (_telegram != null && _telegram.IsActive)
            {
                _settings.TelegramReaderEnabled = false;
                SaveSettings(false);
                await _telegram.StopAsync();
                SetStatus("Telegram group reader disconnected.");
                return;
            }
            string token = _settings.TelegramBotToken;
            if (string.IsNullOrEmpty(token))
            {
                ShowTelegramBotSettings();   // no bot yet: paste its token there
                return;
            }
            SetStatus("Connecting to Telegram…");
            if (await Telegram.StartAsync(token))
            {
                _settings.TelegramReaderEnabled = true;
                SaveSettings(false);
                SetStatus(Lang.F("Telegram group reader connected as @{0}.", Telegram.BotUsername));
            }
        }

        /// <summary>Connects at start-up when it was left on; a problem only shows in the status line and the bell.</summary>
        private async void StartTelegramReaderQuietly()
        {
            if (!_settings.TelegramReaderEnabled) return;
            string token = _settings.TelegramBotToken;
            if (string.IsNullOrEmpty(token)) return;   // settings from another PC / Windows user: type the token again
            try
            {
                await Telegram.StartAsync(token);
            }
            catch (ObjectDisposedException) { }   // the window closed meanwhile
        }

        private void StopTelegramReader()
        {
            if (_telegram == null) return;
            _telegram.ErrorOccurred -= OnTelegramError;
            _telegram.CorrectionReceived -= OnTelegramCorrection;
            _telegram.FindStudent = null;
            _telegram.Dispose();
        }

        private void OnTelegramError(string message)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => SetStatus(Lang.T("Telegram group reader error:") + " " + message))); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        // ===================== Student corrections (/update) =====================

        /// <summary>
        /// The student of the loaded list (all of it, not only the SQL-filtered part) with this NPIC-ID. Runs on the reader's
        /// background thread: it reads a copy of the list, never the list itself while the UI may change it.
        /// </summary>
        private Student FindStudentForTelegram(string studentId, out bool listLoaded)
        {
            Student[] students = _loaded.ToArray();
            listLoaded = students.Length > 0;
            string id = (studentId ?? "").Trim();
            foreach (Student s in students)
                if (s != null && string.Equals((s.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }

        private void OnTelegramCorrection(StudentCorrection c, string excelProblem)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => ShowCorrectionAlert(c, excelProblem))); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        /// <summary>A student sent a correction: status line, the bell, a corner alert, and the taskbar button flashes.</summary>
        private void ShowCorrectionAlert(StudentCorrection c, string excelProblem)
        {
            string who = string.IsNullOrEmpty(c.SenderName) ? c.StudentId : c.SenderName;
            if (!string.IsNullOrEmpty(c.SenderUsername)) who += " (@" + c.SenderUsername + ")";
            var body = new System.Text.StringBuilder();
            body.Append(StudentCorrectionParser.LabelId).Append(": ").Append(c.StudentId);
            if (c.StudentFound && !string.IsNullOrEmpty(c.CurrentNameKh)) body.Append(" · ").Append(c.CurrentNameKh);
            if (!c.StudentFound) body.Append("  ⚠ ").Append(Lang.T("not in the list"));
            foreach (var change in c.Changes()) body.Append('\n').Append(change.Key).Append(": ").Append(change.Value);

            string title = Lang.T("Student correction from Telegram");
            SetStatus(Lang.F("Correction request from Telegram: {0} — {1}", c.StudentId, who));
            Action review = () => ShowStudentCorrections(c.Key);
            _notices.Add(c.StudentFound ? NoticeKind.Info : NoticeKind.Warning, title, who + "\n" + body, review);
            _bell.Ring();
            TelegramCorrectionToast.Show(this, title, who + "\n" + body, review);
            FlashTaskbar();

            if (excelProblem != null)
                _notices.Add(NoticeKind.Warning, Lang.T("Corrections workbook not updated"), excelProblem, OpenStudentCorrections);
        }

        private TelegramCorrectionsForm _correctionsForm;

        /// <summary>
        /// Telegram → Student Corrections…, the alert and its notification: the page to check the requests and update the
        /// students. When it is open already, it is brought to the front (showing <paramref name="selectKey"/>).
        /// </summary>
        private void ShowStudentCorrections(string selectKey)
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            if (_correctionsForm != null && !_correctionsForm.IsDisposed)
            {
                _correctionsForm.ShowRequest(selectKey);
                _correctionsForm.Activate();
                return;
            }
            using (var form = new TelegramCorrectionsForm(Telegram, _settings, ApplyStudentCorrection, OpenStudentCorrections))
            {
                form.SelectKey = selectKey;
                _correctionsForm = form;
                try { form.ShowDialog(this); }
                finally { _correctionsForm = null; }
            }
        }

        /// <summary>
        /// Update Student of Student Corrections…: writes the values (name_kh, name_en, gender, dob) into the student's row
        /// of the Excel workbook the list was loaded from (one file, or the one of Load All Students that has the student),
        /// then changes the loaded student too, so the card shows the new values at once. When the list came from somewhere
        /// Card Studio cannot write (CSV, web API, SQL Server, Google Sheets), it offers to change the loaded student only.
        /// </summary>
        private string ApplyStudentCorrection(string studentId, System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<string, string>> values)
        {
            string id = (studentId ?? "").Trim();
            Func<Student, bool> isStudent = s => s != null && string.Equals((s.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase);
            bool inList = _loaded.Any(isStudent);

            var files = new System.Collections.Generic.List<string>();
            string source = _settings.LastSource ?? "";
            if ((source.Length == 0 || source == AppSettings.SourceFile) && !string.IsNullOrEmpty(_settings.LastCsvPath))
                files.Add(_settings.LastCsvPath);
            else if (source == AppSettings.SourceFiles && _settings.LastFilePaths != null)
                files.AddRange(_settings.LastFilePaths);

            foreach (string path in files)
            {
                if (!File.Exists(path) || !ExcelStudentLoader.IsExcelFile(path)) continue;
                int row;
                try
                {
                    row = ExcelStudentWriter.UpdateRow(path, id, values);
                }
                catch (InvalidDataException)
                {
                    continue;   // the student is not in this workbook
                }
                catch (IOException ex) when ((ex.HResult & 0xFFFF) == 32 || (ex.HResult & 0xFFFF) == 33)
                {
                    throw new IOException(Lang.F("{0} is open in Excel. Close it there, then click Update Student again.",
                        Path.GetFileName(path)), ex);
                }
                ChangeLoadedStudent(isStudent, values);
                string where = Lang.F("saved in {0}, row {1}", Path.GetFileName(path), row);
                SetStatus(Lang.F("Student {0} updated from a Telegram correction ({1}).", id, where));
                return where;
            }

            if (!inList)
                throw new InvalidOperationException(files.Count > 0
                    ? Lang.F("{0} is not in the loaded student list, nor in the Excel file(s) it was loaded from.", id)
                    : Lang.F("{0} is not in the loaded student list. Load the list the student is in, then try again.", id));

            string from = string.IsNullOrEmpty(_source) ? Lang.T("its source") : _source;
            string ask = (files.Count > 0
                    ? Lang.F("{0} was not found in an Excel workbook Card Studio can change (the list was loaded from {1}).", id, from)
                    : Lang.F("The student list was loaded from {0}, which Card Studio cannot change.", from))
                + "\n\n" + Lang.T("Change the student in Card Studio only, until the list is loaded again? " +
                                  "Change it where the list comes from too, or the old values come back.");
            if (AppDialog.Show(this, ask, Lang.T("Student Corrections"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return null;
            ChangeLoadedStudent(isStudent, values);
            string note = Lang.T("changed in Card Studio only, not where the list comes from");
            SetStatus(Lang.F("Student {0} updated from a Telegram correction ({1}).", id, note));
            return note;
        }

        /// <summary>The new values in the loaded student (properties and list columns), then the card and counts again.</summary>
        private void ChangeLoadedStudent(Func<Student, bool> isStudent, System.Collections.Generic.IList<System.Collections.Generic.KeyValuePair<string, string>> values)
        {
            foreach (Student s in _loaded.Where(isStudent).ToList())
            {
                foreach (var v in values)
                {
                    switch (v.Key)
                    {
                        case StudentColumns.NameKh: s.NameKh = v.Value; break;
                        case StudentColumns.NameEn: s.NameEn = v.Value; break;
                        case StudentColumns.Gender: s.Gender = v.Value; break;
                        case StudentColumns.DateOfBirth: s.DateOfBirth = v.Value; break;
                    }
                    string header = s.Columns.Keys.FirstOrDefault(k => StudentColumns.Find(k) == v.Key);
                    s.Columns[header ?? v.Key] = v.Value;
                }
            }
            ApplyFilter();
            UpdateStudentInfo();
            UpdatePreview();
        }

        /// <summary>Telegram → Student Corrections (Excel): writes student-corrections.xlsx again and opens it.</summary>
        private void OpenStudentCorrections()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            StudentCorrectionStore store = Telegram.Corrections;
            if (store.Count == 0)
            {
                AppDialog.Show(this, Lang.T("No student has sent a correction yet. Students send /update to the bot, " +
                    "with the form from Telegram → Copy /update Form for Students."), Lang.T("Student Corrections"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                store.WriteExcel();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Open in Excel already: show the copy there is.
                if (!File.Exists(store.ExcelPath)) { ShowError(ex); return; }
            }
            try
            {
                Process.Start(store.ExcelPath);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException)
            {
                // No program for .xlsx: show the file in Explorer instead.
                try { Process.Start("explorer.exe", "/select,\"" + store.ExcelPath + "\""); }
                catch (System.ComponentModel.Win32Exception) { ShowError(ex); }
            }
        }

        /// <summary>Telegram → Copy /update Form for Students: the instructions and the form, for the students' group.</summary>
        private void CopyCorrectionForm()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            string bot = _telegram != null && !string.IsNullOrEmpty(_telegram.BotUsername) ? "@" + _telegram.BotUsername : "bot";
            string text = "📢 និស្សិតដែលមានព័ត៌មានខុស (ឈ្មោះខ្មែរ ឈ្មោះឡាតាំង ភេទ ថ្ងៃខែឆ្នាំកំណើត…) សូមផ្ញើសារទៅ " + bot +
                          " តាមទម្រង់ខាងក្រោម។ បំពេញតែព័ត៌មានដែលខុស។ ថ្ងៃខែឆ្នាំកំណើត សរសេរជា ថ្ងៃ-ខែ-ឆ្នាំ ឧ. 15-03-2007\n\n" +
                          StudentCorrectionParser.Template;
            try
            {
                Clipboard.SetText(text);
                SetStatus(Lang.T("The /update form was copied: paste it in your Telegram group."));
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                AppDialog.Show(this, Lang.T("The clipboard is busy. Try again."), Lang.T("Student Corrections"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool FlashWindowEx(ref FLASHWINFO info);

        /// <summary>Flashes the taskbar button until the window is brought to the front (only while it is not).</summary>
        private void FlashTaskbar()
        {
            if (ActiveForm == this && WindowState != FormWindowState.Minimized) return;
            const uint FLASHW_ALL = 3, FLASHW_TIMERNOFG = 12;
            var info = new FLASHWINFO { hwnd = Handle, dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG, uCount = uint.MaxValue };
            info.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(info);
            FlashWindowEx(ref info);
        }

        private void OpenTelegramMessagesFolder()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            string path = _telegram != null ? _telegram.Store.FilePath : JsonStorageService.DefaultPath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", File.Exists(path) ? "/select,\"" + path + "\"" : "\"" + dir + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                ShowError(ex);
            }
        }
    }
}
