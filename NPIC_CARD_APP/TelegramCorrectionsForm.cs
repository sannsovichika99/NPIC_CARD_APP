using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Telegram → Student Corrections…: the corrections students sent to the bot with /update. Pick one, check the new
    /// values (they can be changed here), tick the fields to change, then Update Student writes name_kh, name_en, gender
    /// and dob into the student's record (<see cref="CorrectionApplier"/>) and marks the request updated. Reject marks it
    /// rejected. Either way the student can be told on Telegram. New requests appear while the page is open.
    /// </summary>
    internal sealed class TelegramCorrectionsForm : ModalForm
    {
        /// <summary>
        /// Writes the values (student list column → text) into the record of the student with this NPIC-ID and updates the
        /// loaded list. Returns where it was written (shown to the user, kept with the request), or null when the user
        /// cancelled. Throws IOException / InvalidOperationException / UnauthorizedAccessException with a message for the
        /// user when it could not.
        /// </summary>
        public delegate string CorrectionApplier(string studentId, IList<KeyValuePair<string, string>> values);

        private sealed class FieldRow
        {
            public string Column, Caption;
            public CheckBox Check;
            public Label Now;
            public TextBox New;
        }

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly CorrectionApplier _apply;
        private readonly Action _openExcel;

        private readonly ListView _list;
        private readonly CheckBox _chkShowDone, _chkTell;
        private readonly Label _lblFrom, _lblStudent, _lblStatus, _lblExtra;
        private readonly TextBox _txtMessage;
        /// <summary>
        /// The student's NPIC-ID: as the student typed it in /update, or found from the names in a message of an imported chat
        /// export, which gives none. Changed here, the request is about that student (Enter, or leaving the box).
        /// </summary>
        private readonly TextBox _txtId;
        private readonly List<FieldRow> _rows = new List<FieldRow>();
        private readonly Button _btnUpdate, _btnReject;
        private bool _busy;
        private bool _reloading;                // the list is being filled: its selection events are not a choice of the user
        private StudentCorrection _shown;       // the request whose values the fields hold
        private bool _shownPending;

        public TelegramCorrectionsForm(TelegramReaderService reader, AppSettings settings, CorrectionApplier apply, Action openExcel)
        {
            _reader = reader;
            _settings = settings;
            _apply = apply;
            _openExcel = openExcel;

            Text = "Student Corrections";
            Subtitle = "Corrections students sent to the bot with /update or wrote in the group: check them, then update the student";
            Glyph = Theme.IcoEdit;
            DimOwner = false;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1040, work.Width), Math.Min(680, work.Height));
            MinimumSize = new Size(Math.Min(860, work.Width), Math.Min(540, work.Height));
            var tip = new ToolTip();

            // ---- Requests (left) ----
            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextMain, HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _list.Columns.Add("Received", 108);
            _list.Columns.Add("NPIC-ID", 110);
            _list.Columns.Add("Name", 130);
            _list.Columns.Add("Status", 80);
            _list.SelectedIndexChanged += (s, e) => { if (!_reloading) ShowSelected(); };

            _chkShowDone = new CheckBox { Text = "Show updated and rejected", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
            _chkShowDone.CheckedChanged += (s, e) => ReloadList(SelectedKey());
            FlowLayoutPanel listBar = ModalUi.Toolbar(40);
            listBar.Padding = new Padding(12, 6, 12, 0);
            listBar.Controls.Add(_chkShowDone);

            var left = new Panel { Dock = DockStyle.Left, Width = 440, BackColor = Theme.Surface };
            left.Controls.Add(_list);
            left.Controls.Add(listBar);
            var divider = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Border };

            // ---- Request (right) ----
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Theme.Surface, Padding = new Padding(20, 14, 16, 4), AutoScroll = true
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));

            _lblFrom = Value();
            _lblStudent = Value();
            _lblStudent.Font = new Font(CardFonts.UI, 9.5f, FontStyle.Bold);
            _lblStudent.Margin = new Padding(10, 8, 0, 4);
            _txtId = new TextBox { Width = 160, Margin = new Padding(0, 4, 0, 4), Font = new Font(CardFonts.UI, 10f) };
            Lang.SetCueBanner(_txtId, "NPIC-ID");
            _txtId.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;   // no beep, and the form's buttons do not take the key
                ApplyStudentId();
            };
            _txtId.Leave += (s, e) => { if (!_reloading) ApplyStudentId(); };
            var studentRow = new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0), BackColor = Theme.Surface
            };
            studentRow.Controls.Add(_txtId);
            studentRow.Controls.Add(_lblStudent);
            AddWide(layout, "From", _lblFrom);
            AddWide(layout, "Student", studentRow);
            tip.SetTip(_txtId, "The student's NPIC-ID. A message from an imported chat export gives none: type it, then press Enter");

            layout.Controls.Add(new Label { AutoSize = true });
            layout.Controls.Add(Heading("Now (in the list)"));
            layout.Controls.Add(Heading("New (from the student) — you can change it"));

            AddField(layout, StudentColumns.NameKh, "Khmer name");
            AddField(layout, StudentColumns.NameEn, "Latin name");
            AddField(layout, StudentColumns.Gender, "Gender");
            AddField(layout, StudentColumns.DateOfBirth, "Date of birth");

            _lblExtra = Value();
            _lblExtra.ForeColor = Theme.TextSoft;
            AddWide(layout, "Phone / note", _lblExtra);

            _txtMessage = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = 96, Dock = DockStyle.Fill,
                BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextSoft, BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 6, 0, 6)
            };
            AddWide(layout, "Message", _txtMessage);

            _lblStatus = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 8, 0, 0), ForeColor = Theme.TextSoft };
            AddWide(layout, "", _lblStatus);

            // ---- Buttons ----
            FlowLayoutPanel footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnUpdate = ModalUi.Button("Update Student", PillKind.Primary, (s, e) => UpdateStudent());
            _btnReject = ModalUi.Button("Reject…", PillKind.Secondary, (s, e) => Reject());
            Button btnExcel = ModalUi.Button("Open in Excel", PillKind.Secondary, (s, e) => { if (_openExcel != null) _openExcel(); });
            _chkTell = new CheckBox { Text = "Tell the student on Telegram", AutoSize = true, Checked = true, Margin = new Padding(0, 9, 14, 0) };
            // right to left: [Tell the student] Open in Excel | Reject… | Update Student | Close
            footer.Controls.Add(btnClose);
            footer.Controls.Add(_btnUpdate);
            footer.Controls.Add(_btnReject);
            footer.Controls.Add(btnExcel);
            footer.Controls.Add(_chkTell);
            tip.SetTip(_btnUpdate, "Write the ticked fields (name_kh, name_en, gender, dob) into the student's record, and mark the request updated");
            tip.SetTip(_btnReject, "Mark the request rejected: nothing is changed");
            tip.SetTip(btnExcel, "Open student-corrections.xlsx: every request, with the values now and the new ones");
            tip.SetTip(_chkTell, "Answer the student's /update message in Telegram: updated, or not accepted");

            Controls.Add(layout);
            Controls.Add(divider);
            Controls.Add(left);
            Controls.Add(footer);
            CancelButton = btnClose;

            _reader.CorrectionReceived += OnCorrectionReceived;
            ReloadList(null);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _reader.CorrectionReceived -= OnCorrectionReceived;
            base.OnFormClosed(e);
        }

        /// <summary>Shows this request when the page opens (e.g. from the alert), else the oldest one waiting.</summary>
        public string SelectKey { get; set; }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (SelectKey != null) ReloadList(SelectKey);
        }

        /// <summary>Shows this request while the page is open already (the alert of a new request was clicked).</summary>
        public void ShowRequest(string key)
        {
            if (key == null || _busy || IsDisposed) return;
            ReloadList(key);
        }

        private void OnCorrectionReceived(StudentCorrection c, string excelProblem)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!_busy) ReloadList(SelectedKey()); })); }
            catch (InvalidOperationException) { }
        }

        // ===================== List =====================

        private StudentCorrection Selected
        {
            get { return _list.SelectedItems.Count == 0 ? null : _list.SelectedItems[0].Tag as StudentCorrection; }
        }

        private string SelectedKey()
        {
            StudentCorrection c = Selected;
            return c == null ? null : c.Key;
        }

        /// <summary>Fills the list (waiting requests oldest first, then the done ones newest first) and selects <paramref name="key"/>.</summary>
        private void ReloadList(string key)
        {
            List<StudentCorrection> all = _reader.Corrections.Items;
            IEnumerable<StudentCorrection> shown = all.Where(c => c.IsPending).OrderBy(c => c.ReceivedLocal);
            if (_chkShowDone.Checked || (key != null && all.Any(c => c.Key == key && !c.IsPending)))
                shown = shown.Concat(all.Where(c => !c.IsPending).OrderByDescending(c => c.DoneLocal ?? c.ReceivedLocal));

            _reloading = true;
            try
            {
                _list.BeginUpdate();
                _list.Items.Clear();
                ListViewItem select = null;
                foreach (StudentCorrection c in shown)
                {
                    string name = !string.IsNullOrEmpty(c.NameKh) ? c.NameKh : !string.IsNullOrEmpty(c.CurrentNameKh) ? c.CurrentNameKh
                                : c.NameEn ?? c.CurrentNameEn ?? "";
                    var item = new ListViewItem(new[]
                    {
                        c.ReceivedLocal.ToString("dd-MMM HH:mm", CultureInfo.InvariantCulture), c.StudentId ?? "", name, StatusText(c)
                    }) { Tag = c };
                    if (!c.IsPending) item.ForeColor = Theme.TextMuted;
                    else if (!c.StudentFound) item.ForeColor = Theme.Danger;
                    _list.Items.Add(item);
                    if (key != null && c.Key == key) select = item;
                }
                _list.EndUpdate();
                if (select == null && _list.Items.Count > 0) select = _list.Items[0];
                if (select != null)
                {
                    select.Selected = true;
                    select.Focused = true;
                    select.EnsureVisible();
                }
            }
            finally { _reloading = false; }
            int waiting = all.Count(c => c.IsPending);
            _chkShowDone.Text = Lang.F("Show updated and rejected ({0})", all.Count - waiting);
            Subtitle = waiting == 0 ? "No correction is waiting" : Lang.F(waiting == 1 ? "{0} correction is waiting" : "{0} corrections are waiting", waiting);
            ShowSelected();
        }

        private static string StatusText(StudentCorrection c)
        {
            if (c.Status == StudentCorrection.StatusUpdated) return Lang.T("Updated");
            if (c.Status == StudentCorrection.StatusRejected) return Lang.T("Rejected");
            if (string.IsNullOrWhiteSpace(c.StudentId)) return Lang.T("No NPIC-ID");
            return Lang.T(c.StudentFound ? "Waiting" : "ID not found");
        }

        /// <summary>Who the request is about, for the questions and messages: the NPIC-ID, else the sender.</summary>
        private static string Who(StudentCorrection c)
        {
            if (!string.IsNullOrWhiteSpace(c.StudentId)) return c.StudentId;
            return string.IsNullOrEmpty(c.SenderName) ? "?" : c.SenderName;
        }

        /// <summary>
        /// Makes the request shown about the student with the NPIC-ID typed, when it is another one: their values now, and
        /// for a message of an imported chat export the new values read again for them. Saved at once. False when it
        /// could not be saved (the request is then as it was).
        /// </summary>
        private bool ApplyStudentId()
        {
            StudentCorrection c = Selected;
            if (c == null || !c.IsPending || _busy) return true;
            string id = _txtId.Text.Trim();
            if (string.Equals(id, (c.StudentId ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return true;

            Student s = Find(id);
            StudentCorrection next = c.Clone();
            next.StudentId = s != null ? s.StudentId.Trim() : id.ToUpperInvariant();
            StudentCorrectionStore.FillCurrent(next, s);
            StudentCorrectionTextReader.Resolve(next, s);
            try
            {
                _reader.Corrections.Upsert(next);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowStatus(Lang.F("Could not save a student's correction to {0}:", _reader.Corrections.FilePath) + " " + ex.Message, Theme.Danger);
                return false;
            }
            try { _reader.Corrections.WriteExcel(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }   // open in Excel: written next time
            ReloadList(next.Key);
            return true;
        }

        // ===================== One request =====================

        /// <summary>The request picked: the student's values now (read from the loaded list again) and the new ones.</summary>
        private void ShowSelected()
        {
            StudentCorrection c = Selected;
            bool any = c != null;
            // The list is filled again when a request arrives: what the user typed or ticked for this request stays.
            bool keepEdits = any && c.IsPending && _shownPending && ReferenceEquals(c, _shown);
            _shown = c;
            _shownPending = any && c.IsPending;
            foreach (FieldRow r in _rows)
            {
                r.Check.Enabled = r.New.Enabled = any && c.IsPending;
                if (!any) { r.Check.Checked = false; r.Now.Text = ""; r.New.Text = ""; }
            }
            _btnUpdate.Enabled = _btnReject.Enabled = any && c.IsPending && !_busy;
            _txtId.ReadOnly = !(any && c.IsPending);
            if (!keepEdits) _txtId.Text = any ? c.StudentId ?? "" : "";
            if (!any)
            {
                _lblFrom.Text = _lblStudent.Text = _lblExtra.Text = _txtMessage.Text = "";
                ShowStatus(_list.Items.Count == 0 ? "No correction is waiting. Students send /update to the bot." : "", Theme.TextSoft);
                return;
            }

            string who = string.IsNullOrEmpty(c.SenderName) ? "?" : c.SenderName;
            if (!string.IsNullOrEmpty(c.SenderUsername)) who += " (@" + c.SenderUsername + ")";
            _lblFrom.Text = who + "  ·  " + (string.IsNullOrEmpty(c.ChatTitle) ? Lang.T("Private chat") : c.ChatTitle) + "  ·  "
                + c.ReceivedLocal.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture);

            Student s = Find(c.StudentId);
            bool noId = string.IsNullOrWhiteSpace(c.StudentId);
            _lblStudent.Text = s != null ? (string.IsNullOrEmpty(s.NameKh) ? s.NameEn : s.NameKh)
                : noId ? Lang.T("The message gives no NPIC-ID: type it here")
                : Lang.T("not found in the loaded list");
            _lblStudent.ForeColor = s != null ? Theme.TextMain : noId ? Theme.Warning : Theme.Danger;

            SetRow(StudentColumns.NameKh, s == null ? c.CurrentNameKh : s.NameKh, c.NameKh, c, keepEdits);
            SetRow(StudentColumns.NameEn, s == null ? c.CurrentNameEn : s.NameEn, c.NameEn, c, keepEdits);
            SetRow(StudentColumns.Gender, s == null ? c.CurrentGender : s.Gender, c.Gender, c, keepEdits);
            SetRow(StudentColumns.DateOfBirth, s == null ? c.CurrentDateOfBirth : s.DateOfBirth, c.DateOfBirth, c, keepEdits);

            var extra = new List<string>();
            if (!string.IsNullOrEmpty(c.Phone)) extra.Add(c.Phone);
            if (!string.IsNullOrEmpty(c.Note)) extra.Add(c.Note);
            _lblExtra.Text = extra.Count == 0 ? "—" : string.Join("  ·  ", extra);
            _txtMessage.Text = (c.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");

            if (keepEdits) return;   // the message shown (e.g. what to fix before Update Student) stays too
            if (!c.IsPending)
                ShowStatus(Lang.F("{0} on {1}.", StatusText(c), c.DoneLocal.HasValue ? AppDate.FormatWithTime(c.DoneLocal.Value) : "?")
                    + (string.IsNullOrEmpty(c.DoneNote) ? "" : " " + c.DoneNote), Theme.TextSoft);
            else if (c.DateOfBirthUnclear)
                ShowStatus("The date of birth the student typed could not be read: type it as dd-MMM-yyyy, e.g. 15-Mar-2007.", Theme.Warning);
            else if (noId)
                ShowStatus("This message from the group gives no NPIC-ID, and no one student in the loaded list has the names in it. " +
                           "Find the student (the row number is in the note), type their NPIC-ID above and press Enter.", Theme.Warning);
            else if (s == null)
                ShowStatus("This NPIC-ID is not in the loaded student list: check it, or load the list it is in.", Theme.Danger);
            else
                ShowStatus("Tick the fields to change, then click Update Student.", Theme.TextSoft);
        }

        private void SetRow(string column, string now, string asked, StudentCorrection c, bool keepEdits)
        {
            FieldRow r = _rows.First(x => x.Column == column);
            now = now ?? "";
            r.Now.Text = now.Length == 0 ? "—" : now;
            if (keepEdits) return;

            string value = asked ?? "";
            if (column == StudentColumns.Gender) value = GenderLike(now, value);
            bool same = string.Equals(now.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase);
            if (column == StudentColumns.DateOfBirth && !c.DateOfBirthUnclear)
            {
                DateTime d, n;
                if (StudentCorrectionParser.TryParseDob(value, out d))
                {
                    value = AppDate.Format(d);
                    // 15/03/2007 in the list and 15-Mar-2007 from the student are the same date: nothing to change.
                    same = same || StudentCorrectionParser.TryParseDob(now, out n) && n.Date == d.Date;
                }
            }
            r.New.Text = value;
            r.Check.Checked = c.IsPending && value.Length > 0 && !same;
            r.New.BackColor = FieldBack(r.Check.Checked);
        }

        /// <summary>
        /// The new value's background: a light green tint when it is ticked. Mixed into the surface colour here, because a
        /// TextBox refuses a see-through colour (Color.FromArgb with alpha throws ArgumentException).
        /// </summary>
        private static Color FieldBack(bool ticked)
        {
            if (!ticked) return Theme.Surface;
            Color bg = Theme.Surface, tint = Theme.Success;
            int a = Theme.Dark ? 40 : 28;
            Func<int, int, int> mix = (b, t) => (b * (255 - a) + t * a) / 255;
            return Color.FromArgb(255, mix(bg.R, tint.R), mix(bg.G, tint.G), mix(bg.B, tint.B));
        }

        /// <summary>ប្រុស / ស្រី written the way the list writes gender now (M / F, Male / Female), so the column stays alike.</summary>
        private static string GenderLike(string now, string asked)
        {
            string n = (now ?? "").Trim().ToUpperInvariant();
            bool male = asked == "ប្រុស", female = asked == "ស្រី";
            if (!male && !female) return asked;
            if (n == "M" || n == "F") return male ? "M" : "F";
            if (n == "MALE" || n == "FEMALE") return male ? "Male" : "Female";
            return asked;
        }

        private Student Find(string id)
        {
            TelegramReaderService.StudentFinder find = _reader.FindStudent;
            if (find == null || string.IsNullOrWhiteSpace(id)) return null;
            bool loaded;
            return find(id, out loaded);
        }

        // ===================== Update / reject =====================

        private async void UpdateStudent()
        {
            StudentCorrection c = Selected;
            if (c == null || !c.IsPending || _busy) return;
            if (!string.Equals(_txtId.Text.Trim(), (c.StudentId ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
            {
                // An NPIC-ID typed and not applied yet: the values are read again for that student, so look at them first.
                if (ApplyStudentId())
                    ShowStatus("The values were read again for this student: check them, then click Update Student.", Theme.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(c.StudentId))
            {
                ShowStatus("Type the student's NPIC-ID first, then press Enter.", Theme.Danger);
                _txtId.Focus();
                return;
            }

            var values = new List<KeyValuePair<string, string>>();
            var lines = new List<string>();
            StudentCorrection applied = c.Clone();
            foreach (FieldRow r in _rows)
            {
                if (!r.Check.Checked) { SetApplied(applied, r.Column, null); continue; }
                string v = r.New.Text.Trim();
                if (v.Length == 0)
                {
                    ShowStatus(Lang.F("{0}: type the new value, or untick it.", Lang.T(r.Caption)), Theme.Danger);
                    r.New.Focus();
                    return;
                }
                if (r.Column == StudentColumns.DateOfBirth)
                {
                    DateTime d;
                    if (!StudentCorrectionParser.TryParseDob(v, out d))
                    {
                        ShowStatus("Type the date of birth as dd-MMM-yyyy, e.g. 15-Mar-2007.", Theme.Danger);
                        r.New.Focus();
                        return;
                    }
                    v = AppDate.Format(d);
                    r.New.Text = v;
                }
                if (r.Column == StudentColumns.NameEn) v = v.ToUpperInvariant();
                values.Add(new KeyValuePair<string, string>(r.Column, v));
                SetApplied(applied, r.Column, v);
                lines.Add(Lang.T(r.Caption) + ":  " + (r.Now.Text == "—" ? "" : r.Now.Text) + "  →  " + v);
            }
            if (values.Count == 0)
            {
                ShowStatus("Tick at least one field to update.", Theme.Danger);
                return;
            }
            if (AppDialog.Show(this, Lang.F("Update {0}?", c.StudentId) + "\n\n" + string.Join("\n", lines),
                    Lang.T("Student Corrections"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string note;
            Cursor = Cursors.WaitCursor;
            try
            {
                note = _apply(c.StudentId, values);
            }
            catch (Exception ex)
            {
                // Any failure (also a damaged workbook: XmlException, ArgumentException…) is shown here: escaping this
                // async void handler would end the program.
                ShowStatus(Lang.T("The student could not be updated:") + " " + ex.Message, Theme.Danger);
                return;
            }
            finally { Cursor = Cursors.Default; }
            if (note == null) return;   // cancelled

            await Finish(c, applied, StudentCorrection.StatusUpdated, note,
                Lang.F("✔  {0} was updated: {1}", c.StudentId, note));
        }

        private async void Reject()
        {
            StudentCorrection c = Selected;
            if (c == null || !c.IsPending || _busy) return;
            string ask = Lang.F("Reject the correction of {0}? Nothing is changed.", Who(c))
                + (_chkTell.Checked ? "\n\n" + Lang.T("The student is told on Telegram that it was not accepted.") : "");
            if (AppDialog.Show(this, ask, Lang.T("Student Corrections"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            await Finish(c, c, StudentCorrection.StatusRejected, "", Lang.F("The correction of {0} was rejected.", Who(c)));
        }

        /// <summary>Marks the request done, tells the student when asked to, then shows the next request waiting.</summary>
        private async System.Threading.Tasks.Task Finish(StudentCorrection c, StudentCorrection told, string status, string note, string done)
        {
            string excelProblem;
            try
            {
                excelProblem = _reader.Corrections.MarkDone(c.Key, status, note);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowStatus(Lang.F("Could not save a student's correction to {0}:", _reader.Corrections.FilePath) + " " + ex.Message, Theme.Danger);
                return;
            }

            string tell = "";
            if (_chkTell.Checked && TelegramChatExportReader.IsImportedOnlyId(c.ChatId))
                tell = "  " + Lang.T("The student was not told: the request is from a chat export of a group the bot does not read.");
            else if (_chkTell.Checked)
            {
                string token = _settings.TelegramBotToken;
                if (string.IsNullOrEmpty(token)) tell = "  ⚠ " + Lang.T("No bot token is saved, so the student was not told.");
                else
                {
                    SetBusy(true);
                    ShowStatus("Telling the student on Telegram…", Theme.TextSoft);
                    try
                    {
                        await _reader.NotifyStudentAsync(token, told, status == StudentCorrection.StatusUpdated, CancellationToken.None);
                        tell = "  " + Lang.T("The student was told on Telegram.");
                    }
                    catch (Exception ex)
                    {
                        tell = "  ⚠ " + Lang.T("The student could not be told on Telegram:") + " " + TelegramReaderService.Explain(ex);
                    }
                    if (IsDisposed) return;   // closed while the answer was sent: nothing left to show
                    SetBusy(false);
                }
            }

            int at = _list.SelectedIndices.Count > 0 ? _list.SelectedIndices[0] : 0;
            ReloadList(null);
            if (_list.Items.Count > 0)
            {
                _reloading = true;
                try
                {
                    foreach (ListViewItem i in _list.Items) i.Selected = false;
                    ListViewItem next = _list.Items[Math.Min(at, _list.Items.Count - 1)];
                    next.Selected = next.Focused = true;
                    next.EnsureVisible();
                }
                finally { _reloading = false; }
                ShowSelected();
            }
            bool warn = tell.StartsWith("  ⚠", StringComparison.Ordinal) || excelProblem != null;
            ShowStatus(done + tell + (excelProblem == null ? "" : "  ⚠ " + excelProblem), warn ? Theme.Warning : Theme.Success);
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            StudentCorrection c = Selected;
            _btnUpdate.Enabled = _btnReject.Enabled = !busy && c != null && c.IsPending;
            _list.Enabled = !busy;
            UseWaitCursor = busy;
        }

        private static void SetApplied(StudentCorrection c, string column, string value)
        {
            if (column == StudentColumns.NameKh) c.NameKh = value;
            else if (column == StudentColumns.NameEn) c.NameEn = value;
            else if (column == StudentColumns.Gender) c.Gender = value;
            else if (column == StudentColumns.DateOfBirth) c.DateOfBirth = value;
            c.Phone = c.Note = null;   // only what was written goes in the "updated" answer
        }

        private void ShowStatus(string text, Color color)
        {
            _lblStatus.Text = Lang.T(text);
            _lblStatus.ForeColor = color;
        }

        // ===================== Layout =====================

        private void AddField(TableLayoutPanel layout, string column, string caption)
        {
            var r = new FieldRow
            {
                Column = column, Caption = caption,
                Check = new CheckBox { Text = caption, AutoSize = true, Margin = new Padding(0, 9, 8, 0) },
                Now = new Label
                {
                    AutoSize = false, Dock = DockStyle.Fill, Height = 30, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                    ForeColor = Theme.TextSoft, Margin = new Padding(0, 4, 10, 4)
                },
                New = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 4), Font = new Font(CardFonts.UI, 10f) }
            };
            r.New.TextChanged += (s, e) =>
            {
                if (r.New.Focused && r.New.TextLength > 0) r.Check.Checked = true;   // typing a value means: change it
            };
            r.Check.CheckedChanged += (s, e) => r.New.BackColor = FieldBack(r.Check.Checked);
            layout.Controls.Add(r.Check);
            layout.Controls.Add(r.Now);
            layout.Controls.Add(r.New);
            _rows.Add(r);
        }

        private static void AddWide(TableLayoutPanel layout, string caption, Control value)
        {
            layout.Controls.Add(new Label { Text = caption, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 8, 8, 4) });
            layout.Controls.Add(value);
            layout.SetColumnSpan(value, 2);
        }

        private static Label Heading(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, Font = new Font(CardFonts.UI, 8.25f, FontStyle.Bold), ForeColor = Theme.TextSoft,
                Margin = new Padding(0, 12, 0, 2)
            };
        }

        private static Label Value()
        {
            return new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 8, 0, 4), ForeColor = Theme.TextMain };
        }
    }
}
