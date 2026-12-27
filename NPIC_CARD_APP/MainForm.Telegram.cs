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
        private ToolStripMenuItem _miTelegramConnect, _miStudentMessages, _miStudentPhotos;

        private TelegramReaderService Telegram
        {
            get
            {
                if (_telegram != null) return _telegram;
                _telegram = new TelegramReaderService(new JsonStorageService(JsonStorageService.DefaultPath));
                _telegram.ErrorOccurred += OnTelegramError;
                _telegram.FindStudent = FindStudentForTelegram;
                _telegram.MatchStudent = MatchStudentForTelegram;
                _telegram.LookUpStudents = LookUpStudentsForTelegram;
                _telegram.RenderCard = RenderCardForTelegram;
                _telegram.RenderVideo = RenderVideoForTelegram;
                _telegram.CorrectionReceived += OnTelegramCorrection;
                _telegram.StudentMessageReceived += OnStudentMessage;
                _telegram.StudentPhotoReceived += OnStudentPhoto;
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
            AddCommand(telegram, "Import Chat Export…", Theme.IcoUpload, ImportTelegramChatExport, null,
                "Add the messages of a group's history exported by Telegram Desktop (messages.html or result.json) to the " +
                "Group Message Reader: also those sent before the bot was in the group");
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
            telegram.DropDownItems.Add(new ToolStripSeparator());
            _miStudentMessages = AddCommand(telegram, "Student Messages…", Theme.IcoMessage, () => ShowStudentMessages(null), null,
                "Read what students wrote to you with /message in a private chat with the bot, and answer them");
            _miStudentPhotos = AddCommand(telegram, "Student Photos…", Theme.IcoPhoto, () => ShowStudentPhotos(null), null,
                "Check the photos students sent to the bot with /photo, and put them on their cards or reject them");
            telegram.DropDownOpening += (s, e) => UpdateTelegramMenu();
            return telegram;
        }

        private void UpdateTelegramMenu()
        {
            if (_miTelegramConnect == null) return;
            bool active = _telegram != null && _telegram.IsActive;
            _miTelegramConnect.Text = Lang.T(active ? "Disconnect" : "Connect");
            int unread = UnreadStudentMessages(), photos = WaitingStudentPhotos();
            SetMenuBadge(_miStudentMessages, unread == 0 ? null : unread.ToString("N0"));
            SetMenuBadge(_miStudentPhotos, photos == 0 ? null : photos.ToString("N0"));
        }

        /// <summary>Telegram → Group Message Reader (Ctrl+Shift+Y): the reader in the main window; again, back to the cards.</summary>
        private void ShowTelegramReader()
        {
            _viewTabs.SelectedIndex = (int)(TelegramShown ? MainView.Cards : MainView.Telegram);
        }

        /// <summary>Telegram → Bot Settings… (a popup; also the Telegram Bot page of the Settings view): the bot token, auto-connect and messages file.</summary>
        private void ShowTelegramBotSettings()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            using (var form = new TelegramBotSettingsForm(Telegram, _settings, () => SaveSettings(false))) form.ShowDialog(this);
            AfterTelegramBotSettings();
        }

        private void AfterTelegramBotSettings()
        {
            // The Name after phrases may have changed there: the reader finds the names of its messages again.
            if (_telegramView != null) _telegramView.ReloadMessages();
        }

        /// <summary>The reader's state for the Settings view; null when no bot token is saved yet.</summary>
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
            ShowWaitingFromStudents();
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
            _telegram.StudentMessageReceived -= OnStudentMessage;
            _telegram.StudentPhotoReceived -= OnStudentPhoto;
            _telegram.FindStudent = null;
            _telegram.MatchStudent = null;
            _telegram.LookUpStudents = null;
            _telegram.RenderCard = null;
            _telegram.RenderVideo = null;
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

        /// <summary>
        /// The student of the loaded list a correction written in a group is about (by the names in it and the sender's),
        /// or null when none or several. Runs on the reader's background thread, on a copy of the list.
        /// </summary>
        private Student MatchStudentForTelegram(StudentCorrection c)
        {
            Student[] students = _loaded.ToArray();
            if (students.Length == 0) return null;
            return StudentCorrectionTextReader.Match(c, students, TelegramNameFinder.ParseMarkers(_settings.TelegramNameMarkers));
        }

        // ===================== Student information and card (/check) =====================

        /// <summary>
        /// The students of the loaded list with this NPIC-ID, phone or name, for /check; null when no list is loaded. Runs on
        /// the reader's background thread, on a copy of the list.
        /// </summary>
        private System.Collections.Generic.IList<Student> LookUpStudentsForTelegram(string query)
        {
            Student[] students = _loaded.ToArray();
            return students.Length == 0 ? null : StudentLookup.Find(students, query);
        }

        /// <summary>The front of the student's card for /check, in the design in use. Called on the reader's background thread.</summary>
        private System.Threading.Tasks.Task<byte[]> RenderCardForTelegram(Student s, System.Threading.CancellationToken ct)
        {
            // The renderer shares cached fonts and pictures, so it is only ever used from the UI thread.
            return OnUiAsync(this, () =>
            {
                using (System.Drawing.Bitmap bmp = Rendering.CardRenderer.RenderFront(s, _settings))
                    return MobileLinkServer.ToJpeg(bmp, TelegramReaderService.CheckCardWidth);
            }, ct);
        }

        /// <summary>
        /// The video of the student's card turning (front and back) for /video, in the design in use. The two sides are drawn
        /// on the UI thread, as above; the video itself is made on a worker thread, so the window stays usable meanwhile.
        /// </summary>
        private async System.Threading.Tasks.Task<TelegramReaderService.CardVideo> RenderVideoForTelegram(Student s, System.Threading.CancellationToken ct)
        {
            const int fps = 25, seconds = 6, bitrate = 2500000;   // short: other students wait while the bot makes it
            using (Rendering.Card3DRenderer card = await OnUiAsync(this, () => new Rendering.Card3DRenderer
            {
                Front = Rendering.CardRenderer.RenderFront(s, _settings), Back = Rendering.CardRenderer.RenderBack(_settings)
            }, ct).ConfigureAwait(false))
            {
                card.UpdateGeometry();
                // HD, standing for a vertical card: large enough to read on a phone, under 2 MB.
                var size = card.HeightMm > card.WidthMm ? new System.Drawing.Size(720, 1280) : new System.Drawing.Size(1280, 720);
                string path = Path.Combine(Path.GetTempPath(), "npic-card-" + Guid.NewGuid().ToString("N") + ".mp4");
                try
                {
                    await System.Threading.Tasks.Task.Run(() => card.SaveVideo(path, size, fps, seconds, bitrate, ct), ct).ConfigureAwait(false);
                    return new TelegramReaderService.CardVideo
                    {
                        Mp4 = File.ReadAllBytes(path), Width = size.Width, Height = size.Height, Seconds = seconds
                    };
                }
                finally
                {
                    try { File.Delete(path); }   // it shows a student's card: never left behind
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        /// <summary>
        /// Runs <paramref name="work"/> on the UI thread of <paramref name="ui"/> without blocking the caller. The task is
        /// cancelled with <paramref name="ct"/> even while the UI thread is busy: closing the window waits there for the
        /// Telegram reader to stop, so the reader must never wait for the UI thread (<see cref="OnUi{T}"/> would).
        /// </summary>
        private static System.Threading.Tasks.Task<T> OnUiAsync<T>(Control ui, Func<T> work, System.Threading.CancellationToken ct)
        {
            var done = new System.Threading.Tasks.TaskCompletionSource<T>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            System.Threading.CancellationTokenRegistration stop = ct.Register(() => done.TrySetCanceled());
            done.Task.ContinueWith(t => stop.Dispose(), System.Threading.Tasks.TaskScheduler.Default);
            try
            {
                if (ui.IsDisposed || !ui.IsHandleCreated) throw new InvalidOperationException("Card Studio is closing.");
                ui.BeginInvoke((Action)(() =>
                {
                    if (done.Task.IsCompleted) return;   // stopped meanwhile
                    try { done.TrySetResult(work()); }
                    catch (Exception ex) { done.TrySetException(ex); }
                }));
            }
            catch (InvalidOperationException ex) { done.TrySetException(ex); }   // the window is closing
            return done.Task;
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
            bool noId = string.IsNullOrWhiteSpace(c.StudentId);   // written in a group, and no one student has the names in it
            string who = string.IsNullOrEmpty(c.SenderName) ? c.StudentId : c.SenderName;
            if (!string.IsNullOrEmpty(c.SenderUsername)) who += " (@" + c.SenderUsername + ")";
            var body = new System.Text.StringBuilder();
            if (noId) body.Append("⚠ ").Append(Lang.T("The message gives no NPIC-ID: type it on Student Corrections."));
            else
            {
                body.Append(StudentCorrectionParser.LabelId).Append(": ").Append(c.StudentId);
                if (c.StudentFound && !string.IsNullOrEmpty(c.CurrentNameKh)) body.Append(" · ").Append(c.CurrentNameKh);
                if (!c.StudentFound) body.Append("  ⚠ ").Append(Lang.T("not in the list"));
            }
            foreach (var change in c.Changes()) body.Append('\n').Append(change.Key).Append(": ").Append(change.Value);
            if (noId && c.Changes().Count == 0) body.Append('\n').Append(c.Text);

            string title = Lang.T("Student correction from Telegram");
            SetStatus(Lang.F("Correction request from Telegram: {0} — {1}", noId ? (c.ChatTitle ?? "") : c.StudentId, who));
            Action review = () => ShowStudentCorrections(c.Key);
            _notices.Add(c.StudentFound ? NoticeKind.Info : NoticeKind.Warning, title, who + "\n" + body, review);
            _bell.Ring();
            TelegramCorrectionToast.Show(this, title, who + "\n" + body, Lang.T("Click to check it and update the student"), review);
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

        // ===================== Messages to the staff (/message) =====================

        private TelegramMessagesForm _messagesForm;

        private void OnStudentMessage(StudentChatMessage m)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => ShowStudentMessageAlert(m))); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        /// <summary>
        /// A student wrote with /message: status line, the bell, a corner alert, and the taskbar button flashes. Only for a
        /// user who may read it, and not for a changed message or while Student Messages… is in front (it shows it).
        /// </summary>
        private void ShowStudentMessageAlert(StudentChatMessage m)
        {
            if (!Session.Can(Permission.Telegram)) return;   // private: the next user who may read it is told at start-up
            if (_messagesForm != null && !_messagesForm.IsDisposed) _messagesForm.MessageArrived();
            if (m.Edited || (_messagesForm != null && ActiveForm == _messagesForm)) return;

            string who = TelegramMessagesForm.NameOf(m);
            SetStatus(Lang.F("Message on Telegram from {0}", who));
            AlertFromStudent(Lang.T("Message from a student"), who + "\n" + m.Text, Lang.T("Click to read it and answer"),
                () => ShowStudentMessages(m.ChatId));
        }

        /// <summary>The bell, the corner alert (a click opens it) and the taskbar button, for what a student sent.</summary>
        private void AlertFromStudent(string title, string body, string hint, Action open)
        {
            _notices.Add(NoticeKind.Info, title, body, open);
            _bell.Ring();
            TelegramCorrectionToast.Show(this, title, body, hint, open);
            FlashTaskbar();
        }

        /// <summary>At start-up: the messages nobody has read and the photos nobody has checked yet, on the bell.</summary>
        private void ShowWaitingFromStudents()
        {
            if (!Session.Can(Permission.Telegram)) return;
            int unread = UnreadStudentMessages(), photos = WaitingStudentPhotos();
            if (unread > 0)
                _notices.Add(NoticeKind.Info, Lang.T("Student Messages"), Lang.F("Unread messages from students: {0}", unread.ToString("N0")),
                    () => ShowStudentMessages(null));
            if (photos > 0)
                _notices.Add(NoticeKind.Info, Lang.T("Student Photos"), Lang.F("Photos from students to check: {0}", photos.ToString("N0")),
                    () => ShowStudentPhotos(null));
        }

        private int UnreadStudentMessages()
        {
            try { return Telegram.Messages.UnreadCount; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return 0; }   // the page says why
        }

        /// <summary>Telegram → Student Messages…, the alert and its notification: read the students' messages and answer them.</summary>
        private void ShowStudentMessages(long? chatId)
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            if (_messagesForm != null && !_messagesForm.IsDisposed)
            {
                _messagesForm.ShowChat(chatId);
                _messagesForm.Activate();
                return;
            }
            using (var form = new TelegramMessagesForm(Telegram, _settings, chatId))
            {
                _messagesForm = form;
                try { form.ShowDialog(this); }
                finally { _messagesForm = null; }
            }
        }

        // ===================== Photos from students (/photo) =====================

        private TelegramPhotosForm _photosForm;

        private void OnStudentPhoto(StudentPhotoRequest p)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    if (!Session.Can(Permission.Telegram)) return;   // the next user who may check it is told at start-up
                    if (_photosForm != null && !_photosForm.IsDisposed) _photosForm.PhotoArrived();
                    SetStatus(Lang.F("New photo on Telegram for {0}", p.StudentId));
                    if (_photosForm != null && ActiveForm == _photosForm) return;   // it shows in the list there
                    AlertFromStudent(Lang.T("Photo from a student"), p.StudentId + "  " + p.StudentName + "\n" + p.SenderDisplay,
                        Lang.T("Click to check it"), () => ShowStudentPhotos(p.Key));
                }));
            }
            catch (InvalidOperationException) { }   // the window is closing
        }

        private int WaitingStudentPhotos()
        {
            try { return Telegram.Photos.PendingCount; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return 0; }   // the page says why
        }

        /// <summary>Telegram → Student Photos…, the alert and its notification: check the photos, use or reject them.</summary>
        private void ShowStudentPhotos(string key)
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            if (_photosForm != null && !_photosForm.IsDisposed)
            {
                _photosForm.ShowPhoto(key);
                _photosForm.Activate();
                return;
            }
            using (var form = new TelegramPhotosForm(Telegram, _settings, ApplyStudentPhotoAsync, key))
            {
                _photosForm = form;
                try { form.ShowDialog(this); }
                finally { _photosForm = null; }
            }
        }

        /// <summary>
        /// Use This Photo of Student Photos…: saved as Upload Photos saves one (the old photo goes to _replaced, clothes are
        /// added when that is turned on). No question before replacing: the page shows both photos.
        /// </summary>
        private async System.Threading.Tasks.Task<string> ApplyStudentPhotoAsync(string studentId, string file)
        {
            if (!Allow(Permission.EditPhotos)) return null;   // MainForm.Roles.cs
            Student s = _loaded.FirstOrDefault(x => x != null
                && string.Equals((x.StudentId ?? "").Trim(), (studentId ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (s == null)
                throw new InvalidOperationException(Lang.F("{0} is not in the loaded student list. Load the list the student is in, then try again.", studentId));
            string id, folder;
            if (!PrepareUpload(s, out id, out folder) || !BeginPhotoUpload()) return null;   // MainForm.PhotoUpload.cs
            try
            {
                bool replaced = false;
                string saved = await System.Threading.Tasks.Task.Run(() => SaveUploadedPhoto(file, folder, id, true, true, out replaced));
                UpdatePreview();
                string done = Lang.F("Photo uploaded for {0}: {1}", Describe(s), Path.GetFileName(saved))
                    + (replaced ? "  " + Lang.F("(old photo kept in {0})", MobileLinkServer.ReplacedFolderName) : "");
                SetStatus(done);
                return done;
            }
            finally { _photoUploadBusy = false; }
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

        // ===================== Import Chat Export =====================

        /// <summary>
        /// Telegram → Import Chat Export…: the messages of a chat exported by Telegram Desktop (a group's ⋮ menu → Export chat
        /// history; HTML or JSON) are added to messages.json, so the Group Message Reader shows those sent before the bot was
        /// in the group too. Messages saved already are kept as they are. The file is read and saved on a worker thread.
        /// </summary>
        private async void ImportTelegramChatExport()
        {
            if (!Allow(Permission.Telegram)) return;   // MainForm.Roles.cs
            string path;
            using (var dlg = new OpenFileDialog
            {
                Title = Lang.T("Import a Telegram chat export"), Filter = TelegramChatExportReader.FileFilter,
                InitialDirectory = _settings.LastTelegramExportFolder ?? ""
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            _settings.LastTelegramExportFolder = Path.GetDirectoryName(path);

            System.Collections.Generic.List<TelegramChatExport> chats;
            SetStatus(Lang.T("Reading the Telegram chat export…"));
            UseWaitCursor = true;
            try
            {
                chats = await System.Threading.Tasks.Task.Run(() => TelegramChatExportReader.Read(path));
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
            {
                SetStatus("");
                AppDialog.Show(this, ex.Message, Lang.T("Import Chat Export"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally
            {
                UseWaitCursor = false;
            }
            SetStatus("");

            // The groups of the saved messages (of the bot in use), newest name first: to put an HTML export with one of them.
            TelegramReaderService reader = Telegram;
            long? bot = reader.IsActive && reader.BotId.HasValue ? reader.BotId : SecureTokenProvider.BotIdOf(_settings.TelegramBotToken);
            System.Collections.Generic.List<TelegramImportForm.GroupChoice> groups;
            try
            {
                if (!reader.IsActive) reader.Store.Load();   // also when changed since (the reader keeps it loaded when active)
                groups = reader.Store.Snapshot()
                    .Where(m => !bot.HasValue || !m.BotId.HasValue || m.BotId == bot)
                    .GroupBy(m => m.GroupId)
                    .Select(g =>
                    {
                        TelegramMessage newest = g.OrderByDescending(m => m.ReceivedDateLocal).First();
                        TelegramMessage withBot = g.Where(m => m.BotId.HasValue).OrderByDescending(m => m.ReceivedDateLocal).FirstOrDefault();
                        return new TelegramImportForm.GroupChoice
                        {
                            Id = g.Key,
                            Title = string.IsNullOrEmpty(newest.GroupTitle) ? g.Key.ToString(System.Globalization.CultureInfo.InvariantCulture) : newest.GroupTitle,
                            BotId = withBot != null ? withBot.BotId : null
                        };
                    })
                    .OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch (InvalidDataException ex)
            {
                AppDialog.Show(this, ex.Message, Lang.T("Import Chat Export"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            System.Collections.Generic.List<TelegramMessage> messages;
            string target;
            bool addCorrections;
            using (var form = new TelegramImportForm(chats, groups, bot))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                messages = form.Messages;
                target = form.TargetTitle ?? string.Join(", ", chats.Select(c => c.Title));
                addCorrections = form.AddCorrections;
            }

            int added;
            UseWaitCursor = true;
            try
            {
                added = await System.Threading.Tasks.Task.Run(() => reader.Store.AddMissing(messages));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                AppDialog.Show(this, Lang.F("Could not save the messages to {0}:", reader.Store.FilePath) + "\n\n" + ex.Message,
                    Lang.T("Import Chat Export"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            finally
            {
                UseWaitCursor = false;
            }

            SaveSettings(false);
            if (_telegramView != null) _telegramView.ReloadMessages();
            if (!TelegramShown) ShowTelegramReader();
            int already = messages.Count - added;
            string status = already == 0
                ? Lang.F("{0} messages of {1} imported from the Telegram chat export.", added.ToString("N0"), target)
                : Lang.F("{0} messages of {1} imported from the Telegram chat export; {2} were saved already.",
                    added.ToString("N0"), target, already.ToString("N0"));
            if (addCorrections) status += " " + ImportCorrections(messages);
            SetStatus(status);
        }

        /// <summary>
        /// The corrections in the imported messages, added to Student Corrections (those added already are kept as they are,
        /// updated or rejected since or not). A message without an NPIC-ID is put with the student of the loaded list whose
        /// name it gives, or whose name the sender has in Telegram, when only one student has it; else the staff type it.
        /// Returns what was done, for the status line; a notice opens Student Corrections.
        /// </summary>
        private string ImportCorrections(System.Collections.Generic.List<TelegramMessage> messages)
        {
            System.Collections.Generic.List<StudentCorrection> found = StudentCorrectionTextReader.FromMessages(messages);
            if (found.Count == 0) return "";
            Student[] students = _loaded.ToArray();
            System.Collections.Generic.List<string> markers = TelegramNameFinder.ParseMarkers(_settings.TelegramNameMarkers);
            foreach (StudentCorrection c in found)
            {
                bool listLoaded;
                Student s = string.IsNullOrWhiteSpace(c.StudentId)
                    ? StudentCorrectionTextReader.Match(c, students, markers)
                    : FindStudentForTelegram(c.StudentId, out listLoaded);
                if (s != null && string.IsNullOrWhiteSpace(c.StudentId)) c.StudentId = (s.StudentId ?? "").Trim();
                StudentCorrectionStore.FillCurrent(c, s);
                StudentCorrectionTextReader.Resolve(c, s);
            }

            StudentCorrectionStore store = Telegram.Corrections;
            var saved = new System.Collections.Generic.HashSet<string>(store.Items.Select(c => c.Key), StringComparer.Ordinal);
            int needId = found.Count(c => !saved.Contains(c.Key) && string.IsNullOrWhiteSpace(c.StudentId));
            int added;
            try
            {
                added = store.AddMissing(found);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.F("Could not save a student's correction to {0}:", store.FilePath) + "\n\n" + ex.Message,
                    Lang.T("Import Chat Export"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return "";
            }
            if (added == 0) return Lang.T("Their corrections were in Student Corrections already.");

            string excelProblem = null;
            try
            {
                store.WriteExcel();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                excelProblem = ex.Message;
            }

            string done = Lang.F("{0} corrections were added to Student Corrections.", added.ToString("N0"));
            string body = done + (needId == 0 ? "" : "\n" + Lang.F("{0} of them need the student's NPIC-ID: the message does not give it.",
                needId.ToString("N0")));
            _notices.Add(needId == 0 ? NoticeKind.Info : NoticeKind.Warning, Lang.T("Student corrections from the chat export"), body,
                () => ShowStudentCorrections(null));
            if (excelProblem != null)
                _notices.Add(NoticeKind.Warning, Lang.T("Corrections workbook not updated"), excelProblem, OpenStudentCorrections);
            return done;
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
