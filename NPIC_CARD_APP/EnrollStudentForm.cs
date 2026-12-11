using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Data › Enroll Student… (Ctrl+Shift+S): type in one new student; they are added automatically to the built-in
    /// "Other Students.xlsx" list of the Excel folder (created with the first student when it is missing), optionally with
    /// their photo, which is copied into the Photo Folder as {NPIC-ID}.jpg / .png. The page stays open after each student, keeping faculty, degree, generation, card dates and
    /// fee status for the next one, and suggests the next NPIC-ID.
    /// <para>
    /// Edit Student… picks a student of Other Students and loads them into the same fields; Save Changes writes them
    /// back into their row (an emptied field clears its cell), renaming their photo when the NPIC-ID changed.
    /// Delete Student… removes the student being edited, or one picked from the list, after asking; their photo is kept.
    /// </para>
    /// <para>
    /// Checks before saving: an NPIC-ID that can name a photo file and is not in Other Students yet (one in the loaded list
    /// asks first), a Khmer or English name, and dates that the card can read (saved as dd-MMM-yyyy).
    /// </para>
    /// </summary>
    public class EnrollStudentForm : ModalForm
    {
        private static readonly Color Surface   = Theme.Surface;
        private static readonly Color TextMain  = Theme.TextMain;
        private static readonly Color TextSoft  = Theme.TextSoft;
        private static readonly Color Success   = Theme.Success;
        private static readonly Color Danger    = Theme.Danger;
        private static readonly Color Border    = Theme.Border;

        private static readonly string[] PhotoExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };

        /// <summary>Values written to fee_status (shown translated); index 0 = not set.</summary>
        private static readonly string[] FeeValues = { "", "Paid", "Unpaid" };

        private readonly AppSettings _settings;
        private readonly List<Student> _loaded;
        private readonly string _folder;
        private readonly string _target;   // Excel folder\Other Students.xlsx: where every student goes (null = no Excel folder)

        private readonly ComboBox _cboGender, _cboFaculty, _cboDegree, _cboGeneration, _cboFee;
        private readonly TextBox _txtId, _txtNameKh, _txtNameEn, _txtDob, _txtStart, _txtEnd, _txtPhone;
        private readonly PictureBox _picPhoto;
        private readonly Label _lblFile, _lblPhoto, _lblStatus;
        private readonly Button _btnEnroll, _btnClose, _btnRemovePhoto, _btnEdit, _btnNew, _btnDelete;

        /// <summary>The students of Other Students.xlsx (empty while it does not exist yet).</summary>
        private List<Student> _fileStudents = new List<Student>();
        private string _phoneHeader = "Phone";   // the workbook's phone column, or "Phone" (added when a phone is typed)
        private string _photoPath;                // photo picked for the student being typed, or null
        private string _suggestedId = "";         // last NPIC-ID filled in by the page itself
        private string _editId;                   // NPIC-ID of the student being edited (their row); null = enrolling a new one
        private string _editSnapshot;             // the fields as loaded for editing, to see whether anything changed
        private bool _photoIsCurrent;             // the photo shown is the student's own one in the Photo Folder

        /// <summary>Workbooks a student was added to (full paths): the main window reloads the list when it is one of them.</summary>
        public List<string> ChangedFiles { get; private set; }

        /// <summary>True when a photo was copied into the Photo Folder.</summary>
        public bool PhotosChanged { get; private set; }

        public EnrollStudentForm(AppSettings settings, IEnumerable<Student> loaded)
        {
            _settings = settings;
            _loaded = (loaded ?? Enumerable.Empty<Student>()).ToList();
            _folder = StudentFilesForm.ResolveFolder(settings, StudentFileKind.Excel);
            _target = _folder == null ? null : Path.Combine(_folder, ExcelTemplateWriter.OtherStudentsFileName);
            ChangedFiles = new List<string>();

            Text = "Enroll Student";
            Subtitle = "Add a new student to the Other Students list, with their photo";
            Glyph = Theme.IcoAddPerson;
            DimOwner = false;   // no dimmed overlay over the main window while this page is open
            StartPosition = FormStartPosition.CenterParent;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(820, work.Width), Math.Min(700, work.Height));
            MinimumSize = new Size(Math.Min(680, work.Width), Math.Min(560, work.Height));
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font(CardFonts.UI, 9f);
            BackColor = Surface;
            ForeColor = TextMain;
            var tip = new ToolTip();

            // ---- Fields ----
            _lblFile = new Label
            {
                AutoSize = true, MaximumSize = new Size(470, 0), Margin = new Padding(0, 8, 0, 6),
                Font = new Font(CardFonts.UI, 9f, FontStyle.Bold), ForeColor = TextMain
            };

            _txtId = MakeText("e.g. NPIC24001");
            Button btnNextId = ModalUi.ToolButton("Next ID", (s, e) => SuggestId(true));
            tip.SetTip(btnNextId, "Fill in the NPIC-ID after the last one of this workbook");

            _txtNameKh = MakeText("Full name in Khmer");
            _txtNameEn = MakeText("Full name in Latin letters");
            _cboGender = MakeCombo(new[] { "M", "F", "ប្រុស", "ស្រី" });
            _cboGender.Width = 110;
            _cboGender.Dock = DockStyle.None;
            _txtDob = MakeText("15-Mar-2007");
            _txtDob.Width = 150;
            _txtDob.Dock = DockStyle.None;
            _cboFaculty = MakeCombo(null);
            _cboDegree = MakeCombo(null);
            _cboGeneration = MakeCombo(null);
            _cboGeneration.Width = 110;
            _cboGeneration.Dock = DockStyle.None;
            _txtStart = MakeText("01-Jan-2026");
            _txtStart.Width = 150;
            _txtStart.Dock = DockStyle.None;
            _txtEnd = MakeText("30-Dec-2028");
            _txtEnd.Width = 150;
            _txtEnd.Dock = DockStyle.None;
            _txtPhone = MakeText("012 345 678");
            _cboFee = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(0, 4, 0, 4) };
            _cboFee.Items.AddRange(new object[] { Lang.T("(not set)"), Lang.T("Paid"), Lang.T("Unpaid") });
            _cboFee.SelectedIndex = 0;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Surface, Padding = new Padding(20, 14, 12, 4), AutoScroll = true
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            AddRow(layout, "Saved to", _lblFile);
            AddRow(layout, "NPIC-ID *", Pair(_txtId, btnNextId));
            AddRow(layout, "Name (Khmer) *", _txtNameKh);
            AddRow(layout, "Name (English)", _txtNameEn);
            AddRow(layout, "Gender", Flow(_cboGender, Caption("Date of birth"), _txtDob));
            AddRow(layout, "Faculty", _cboFaculty);
            AddRow(layout, "Degree", _cboDegree);
            AddRow(layout, "Generation", _cboGeneration);
            AddRow(layout, "Card valid from", Flow(_txtStart, Caption("to"), _txtEnd));
            AddRow(layout, "Phone", _txtPhone);
            AddRow(layout, "Fee status", _cboFee);
            AddRow(layout, "", new Label
            {
                AutoSize = true, MaximumSize = new Size(470, 0), ForeColor = TextSoft, Font = new Font(CardFonts.UI, 8.25f),
                Margin = new Padding(0, 6, 0, 0),
                Text = "* A Khmer or an English name is needed. Type dates as dd-MMM-yyyy (15-Mar-2007) or dd/MM/yyyy. " +
                       "Faculty, degree, generation, card dates and fee status stay filled in for the next student."
            });
            _lblStatus = new Label { AutoSize = true, MaximumSize = new Size(470, 0), Margin = new Padding(0, 10, 0, 0), ForeColor = TextSoft };
            AddRow(layout, "", _lblStatus);

            // ---- Photo (right) ----
            _picPhoto = new PictureBox
            {
                Size = new Size(150, 190), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Tile,
                BorderStyle = BorderStyle.FixedSingle, Cursor = Cursors.Hand, AllowDrop = true, Margin = new Padding(0, 4, 0, 6)
            };
            _picPhoto.Click += (s, e) => ChoosePhoto();
            _picPhoto.DragEnter += (s, e) => e.Effect = DroppedPhoto(e) != null ? DragDropEffects.Copy : DragDropEffects.None;
            _picPhoto.DragDrop += (s, e) => { string f = DroppedPhoto(e); if (f != null) SetPhoto(f); };
            tip.SetTip(_picPhoto, "Click to choose the student's photo, or drop a .jpg / .png file here");

            _lblPhoto = new Label
            {
                AutoSize = false, Size = new Size(150, 34), ForeColor = TextSoft, Font = new Font(CardFonts.UI, 8.25f),
                TextAlign = ContentAlignment.TopCenter, Margin = new Padding(0, 0, 0, 4)
            };
            Button btnPhoto = ModalUi.ToolButton("Choose Photo…", (s, e) => ChoosePhoto());
            _btnRemovePhoto = ModalUi.ToolButton("Remove", (s, e) => SetPhoto(null));
            btnPhoto.MinimumSize = _btnRemovePhoto.MinimumSize = new Size(150, 32);
            btnPhoto.Margin = _btnRemovePhoto.Margin = new Padding(0, 0, 0, 6);

            var photoPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, Width = 190, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                Padding = new Padding(14, 18, 20, 0), BackColor = Surface
            };
            photoPanel.Controls.Add(new Label { Text = "Photo", AutoSize = true, ForeColor = TextSoft, Margin = new Padding(0, 0, 0, 2) });
            photoPanel.Controls.Add(_picPhoto);
            photoPanel.Controls.Add(_lblPhoto);
            photoPanel.Controls.Add(btnPhoto);
            photoPanel.Controls.Add(_btnRemovePhoto);
            var divider = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Border };

            // ---- Buttons ----
            FlowLayoutPanel footer = ModalUi.Footer();
            _btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnEnroll = ModalUi.Button("Enroll", PillKind.Primary, (s, e) => Enroll());
            Button btnOpen = ModalUi.Button("Open in Excel", PillKind.Secondary, (s, e) => OpenWorkbook());
            _btnEdit = ModalUi.Button("Edit Student…", PillKind.Secondary, (s, e) => EditStudent());
            _btnNew = ModalUi.Button("New Student", PillKind.Secondary, (s, e) => NewStudent());
            _btnNew.Visible = false;
            _btnDelete = ModalUi.Button("Delete Student…", PillKind.Secondary, (s, e) => DeleteStudent());
            tip.SetTip(_lblFile, "Every enrolled student is added to this built-in list of the Excel folder");
            // right to left: Open in Excel | Delete Student… | Edit Student… | New Student | Enroll | Close
            footer.Controls.Add(_btnClose);
            footer.Controls.Add(_btnEnroll);
            footer.Controls.Add(_btnNew);
            footer.Controls.Add(_btnEdit);
            footer.Controls.Add(_btnDelete);
            footer.Controls.Add(btnOpen);
            tip.SetTip(_btnDelete, "Remove a student from the Other Students list: the one being edited, or one you pick. Their photo is kept");
            tip.SetTip(_btnEdit, "Change the details or photo of a student of the Other Students list (Ctrl+E)");
            tip.SetTip(_btnNew, "Stop editing and enroll a new student");
            tip.SetTip(_btnEnroll, "Add the student to the Other Students list, then start the next one (Enter)");
            tip.SetTip(btnOpen, "Open Other Students.xlsx in Excel to check or change its students");

            Controls.Add(layout);
            Controls.Add(divider);
            Controls.Add(photoPanel);
            Controls.Add(footer);
            AcceptButton = _btnEnroll;
            CancelButton = _btnClose;

            SetPhoto(null);
            ShowTarget();
            ReadWorkbook();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            (_txtId.TextLength == 0 ? _txtId : (Control)_txtNameKh).Focus();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !ConfirmDiscard()) e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.E) && _btnEdit.Enabled) { EditStudent(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>True when nothing typed would be lost, or the user agrees to lose it.</summary>
        private bool ConfirmDiscard()
        {
            if (!HasTypedStudent()) return true;
            string question = _editId != null
                ? Lang.F("The changes to {0} are not saved yet. Close and lose them?", _editId)
                : Lang.T("The student you typed is not enrolled yet. Close and lose it?");
            return AppDialog.Show(this, question, Lang.T("Enroll Student"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _picPhoto.Image != null) _picPhoto.Image.Dispose();
            base.Dispose(disposing);
        }

        // ===================== Workbooks =====================

        /// <summary>Shows where the students go. Without an Excel folder there is nowhere to save: Enroll is off.</summary>
        private void ShowTarget()
        {
            if (_target == null)
            {
                _lblFile.Text = Lang.T("(no Excel folder)");
                _btnEnroll.Enabled = _btnEdit.Enabled = _btnDelete.Enabled = false;
                ShowStatus("No Excel folder is chosen yet. Open Data › Excel Files… and choose one first.", Danger);
                return;
            }
            _lblFile.Text = ExcelTemplateWriter.OtherStudentsFileName + (File.Exists(_target) ? "" : "  " + Lang.T("(new)"));
        }

        /// <summary>Reads Other Students.xlsx: its students (duplicate check, next NPIC-ID) and the choices of the drop-downs.</summary>
        private void ReadWorkbook()
        {
            _fileStudents = new List<Student>();
            _phoneHeader = "Phone";
            if (_target == null) return;

            if (File.Exists(_target))
            {
                try
                {
                    Cursor = Cursors.WaitCursor;
                    _fileStudents = ExcelStudentLoader.Load(_target);
                    ShowStatus(Lang.F("{0} student(s) in {1}.", _fileStudents.Count, ExcelTemplateWriter.OtherStudentsFileName), TextSoft);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || StudentFileKind.IsFormatError(ex))
                {
                    ShowStatus(Lang.T("This workbook cannot be read:") + " " + Lang.T(ex.Message), Danger);
                }
                finally { Cursor = Cursors.Default; }
            }
            else ShowStatus(Lang.F("{0} is created from the Excel template with the first student.", ExcelTemplateWriter.OtherStudentsFileName), TextSoft);

            Student first = _fileStudents.FirstOrDefault();
            if (first != null)
            {
                string phone = first.Columns.Keys.FirstOrDefault(StudentGroupsForm.IsPhoneHeader);
                if (phone != null) _phoneHeader = phone;
            }

            // Suggestions: this workbook first, then the loaded list.
            IEnumerable<Student> all = _fileStudents.Concat(_loaded);
            FillChoices(_cboFaculty, all.Select(s => s.Faculty));
            FillChoices(_cboDegree, all.Select(s => s.Level));
            FillChoices(_cboGeneration, all.Select(s => s.Generation));

            // A new student usually joins the same class as the last one: start from its details.
            Student last = _fileStudents.LastOrDefault();
            if (last != null)
            {
                FillIfEmpty(_cboDegree, last.Level);
                FillIfEmpty(_cboGeneration, last.Generation);
                FillIfEmpty(_txtStart, last.StartDate);
                FillIfEmpty(_txtEnd, last.ValidUntil);
            }
            SuggestId(false);
        }

        // ===================== NPIC-ID =====================

        /// <summary>
        /// Puts the NPIC-ID after the highest one of the workbook in the ID box ("NPIC24017" → "NPIC24018", zeros kept),
        /// skipping IDs already taken here or in the loaded list. <paramref name="force"/> false: only when the box is empty
        /// or still holds the previous suggestion.
        /// </summary>
        private void SuggestId(bool force)
        {
            string current = _txtId.Text.Trim();
            if (!force && current.Length > 0 && current != _suggestedId) return;
            string next = NextId(_fileStudents.Count > 0 ? _fileStudents : _loaded);
            if (next == null)
            {
                if (force) ShowStatus("There is no NPIC-ID ending in a number to count on from yet: type the first one.", TextSoft);
                return;
            }
            _txtId.Text = _suggestedId = next;
        }

        private string NextId(List<Student> source)
        {
            var taken = new HashSet<string>(_fileStudents.Concat(_loaded).Select(s => (s.StudentId ?? "").Trim()),
                StringComparer.OrdinalIgnoreCase);
            Student lastWithId = source.LastOrDefault(s => Regex.IsMatch(s.StudentId ?? "", @"\d$"));
            if (lastWithId == null) return null;

            Match m = Regex.Match(lastWithId.StudentId.Trim(), @"^(.*?)(\d+)$");
            string prefix = m.Groups[1].Value;
            int digits = m.Groups[2].Value.Length;
            long max = 0;
            foreach (Student s in source)
            {
                Match x = Regex.Match((s.StudentId ?? "").Trim(), @"^(.*?)(\d+)$");
                long n;
                if (x.Success && string.Equals(x.Groups[1].Value, prefix, StringComparison.OrdinalIgnoreCase) &&
                    long.TryParse(x.Groups[2].Value, out n) && n > max)
                    max = n;
            }
            for (long n = max + 1; n < max + 10000; n++)
            {
                string id = prefix + n.ToString().PadLeft(digits, '0');
                if (!taken.Contains(id)) return id;
            }
            return null;
        }

        // ===================== Enroll =====================

        /// <summary>Enroll (new student) or Save Changes (<see cref="_editId"/>): check the fields, then write the row.</summary>
        private void Enroll()
        {
            if (_target == null) return;
            string fileName = ExcelTemplateWriter.OtherStudentsFileName;
            string editId = _editId;
            bool editing = editId != null;

            // ---- Check ----
            string id = _txtId.Text.Trim();
            if (id.Length == 0) { Fail("Type the student's NPIC-ID.", _txtId); return; }
            if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                Fail("The NPIC-ID names the photo file, so it cannot hold \\ / : * ? \" < > |", _txtId);
                return;
            }
            bool sameId = editing && string.Equals(id, editId, StringComparison.OrdinalIgnoreCase);
            if (!sameId && _fileStudents.Any(s => string.Equals((s.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase)))
            {
                Fail(Lang.F("{0} is in {1} already.", id, fileName), _txtId);
                return;
            }
            string nameKh = _txtNameKh.Text.Trim(), nameEn = _txtNameEn.Text.Trim();
            if (nameKh.Length == 0 && nameEn.Length == 0) { Fail("Type the student's name in Khmer or in English.", _txtNameKh); return; }

            string dob, start, end;
            if (!ReadDate(_txtDob, "Date of birth", out dob) || !ReadDate(_txtStart, "Card valid from", out start) ||
                !ReadDate(_txtEnd, "Card valid to", out end))
                return;
            DateTime d1, d2;
            if (KhmerText.TryParseDate(start, out d1) && KhmerText.TryParseDate(end, out d2) && d2 < d1)
            {
                Fail("The card's end date is before its start date.", _txtEnd);
                return;
            }

            Student elsewhere = sameId ? null
                : _loaded.FirstOrDefault(s => string.Equals((s.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase));
            if (elsewhere != null &&
                AppDialog.Show(this, Lang.F("{0} ({1}) is in the loaded student list already. Enroll another student with this NPIC-ID?",
                        id, string.IsNullOrEmpty(elsewhere.NameKh) ? elsewhere.NameEn : elsewhere.NameKh),
                    Lang.T("Enroll Student"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            var values = new List<KeyValuePair<string, string>>
            {
                Cell(StudentColumns.StudentId, id),
                Cell(StudentColumns.NameKh, nameKh),
                Cell(StudentColumns.NameEn, nameEn),
                Cell(StudentColumns.Gender, _cboGender.Text.Trim()),
                Cell(StudentColumns.DateOfBirth, dob),
                Cell(StudentColumns.Faculty, _cboFaculty.Text.Trim()),
                Cell(StudentColumns.Degree, _cboDegree.Text.Trim()),
                Cell(StudentColumns.Generation, _cboGeneration.Text.Trim()),
                Cell(StudentColumns.StartDate, start),
                Cell(StudentColumns.EndDate, end),
                Cell(StudentColumns.FeeStatus, FeeValue()),
                Cell(_phoneHeader, _txtPhone.Text.Trim())
            };

            // ---- Save ----
            int row;
            Cursor = Cursors.WaitCursor;
            try
            {
                if (editing)
                    row = ExcelStudentWriter.UpdateRow(_target, editId, values);
                else
                {
                    if (!File.Exists(_target))   // first student, or the list was deleted: start it again from the template
                    {
                        Directory.CreateDirectory(_folder);
                        ExcelTemplateWriter.Write(_target);
                    }
                    row = ExcelStudentWriter.AppendRow(_target, values);
                }
            }
            catch (IOException ex) when (IsLocked(ex))
            {
                Fail(editing ? Lang.F("{0} is open in Excel. Close it there, then click Save Changes again.", fileName)
                             : Lang.F("{0} is open in Excel. Close it there, then click Enroll again.", fileName), null);
                return;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || StudentFileKind.IsFormatError(ex))
            {
                Fail(Lang.T("The student could not be saved:") + " " + Lang.T(ex.Message), null);
                return;
            }
            finally { Cursor = Cursors.Default; }

            if (!ChangedFiles.Any(f => SamePath(f, _target))) ChangedFiles.Add(_target);

            string photoNote = _photoPath != null && !_photoIsCurrent ? SavePhoto(id, !editing)
                             : editing && !sameId ? RenamePhoto(editId, id)
                             : "";
            string name = nameKh.Length > 0 ? nameKh : nameEn;

            // ---- Next student ----
            ShowTarget();     // no longer "(new)"
            if (editing) LeaveEdit();
            ReadWorkbook();   // the row counts for the duplicate check and the next NPIC-ID
            ClearStudent();
            string done = editing ? Lang.F("✔  The changes to {0} {1} were saved (row {2}).", id, name, row)
                                  : Lang.F("✔  {0} {1} was added to {2} (row {3}).", id, name, fileName, row);
            ShowStatus(done + photoNote, photoNote.StartsWith("  ⚠", StringComparison.Ordinal) ? Danger : Success);
            (_txtId.TextLength == 0 ? _txtId : (Control)_txtNameKh).Focus();
        }

        /// <summary>A date field: empty, or a date the card can read, given back as dd-MMM-yyyy.</summary>
        private bool ReadDate(TextBox box, string caption, out string value)
        {
            value = box.Text.Trim();
            if (value.Length == 0) return true;
            DateTime d;
            if (!KhmerText.TryParseDate(value, out d))
            {
                Fail(Lang.F("{0}: type the date as dd-MMM-yyyy, e.g. 15-Mar-2007.", Lang.T(caption)), box);
                return false;
            }
            value = AppDate.Format(d);
            box.Text = value;
            return true;
        }

        /// <summary>Clears the fields of one student; the class fields (faculty, degree, generation, dates, fee) stay.</summary>
        private void ClearStudent()
        {
            _txtId.Clear();
            _suggestedId = "";
            _txtNameKh.Clear();
            _txtNameEn.Clear();
            _cboGender.Text = "";
            _txtDob.Clear();
            _txtPhone.Clear();
            if (_cboFee.SelectedIndex >= FeeValues.Length) SetFee("");
            SetPhoto(null);
            SuggestId(false);
        }

        private bool HasTypedStudent()
        {
            if (_editId != null) return Snapshot() != _editSnapshot;
            return _txtNameKh.TextLength > 0 || _txtNameEn.TextLength > 0 || _txtDob.TextLength > 0 || _txtPhone.TextLength > 0 ||
                   _photoPath != null || (_txtId.TextLength > 0 && _txtId.Text.Trim() != _suggestedId);
        }

        // ===================== Edit =====================

        /// <summary>Edit Student…: pick a student of Other Students and load them into the fields.</summary>
        private void EditStudent()
        {
            if (_target == null || !ConfirmDiscard()) return;
            ReadWorkbook();   // the list may have been changed in Excel meanwhile
            if (_fileStudents.Count == 0)
            {
                ShowStatus("There are no students in Other Students yet: enroll one first.", TextSoft);
                return;
            }

            Student pick;
            using (var picker = new StudentPicker(_fileStudents, _editId, false, _settings))
            {
                if (picker.ShowDialog(this) != DialogResult.OK || picker.Chosen == null) return;
                pick = picker.Chosen;
            }
            LoadForEdit(pick);
        }

        private void LoadForEdit(Student s)
        {
            _editId = (s.StudentId ?? "").Trim();
            _suggestedId = "";
            _txtId.Text = _editId;
            _txtNameKh.Text = s.NameKh ?? "";
            _txtNameEn.Text = s.NameEn ?? "";
            _cboGender.Text = s.Gender ?? "";
            _txtDob.Text = s.DateOfBirth ?? "";
            _cboFaculty.Text = s.Faculty ?? "";
            _cboDegree.Text = s.Level ?? "";
            _cboGeneration.Text = s.Generation ?? "";
            _txtStart.Text = s.StartDate ?? "";
            _txtEnd.Text = s.ValidUntil ?? "";
            _txtPhone.Text = s.Column(_phoneHeader);
            SetFee(FeeStatus.Value(s));

            SetPhoto(CardRenderer.FindPhoto(PhotoFolder, _editId));
            _photoIsCurrent = _photoPath != null;
            ShowPhotoLabel();

            _editSnapshot = Snapshot();
            _btnEnroll.Text = Lang.T("Save Changes");
            _btnNew.Visible = true;
            Text = "Edit Student";
            ShowStatus(Lang.F("Editing {0}: change the details, then click Save Changes.", _editId), TextSoft);
            _txtNameKh.Focus();
            _txtNameKh.SelectionStart = _txtNameKh.TextLength;
        }

        /// <summary>
        /// Delete Student…: the student being edited, or (when enrolling) one picked from the list, is removed from Other
        /// Students after asking. Their photo stays in the Photo Folder; a student typed in for enrolling is kept.
        /// </summary>
        private void DeleteStudent()
        {
            if (_target == null || !File.Exists(_target))
            {
                ShowStatus("There are no students in Other Students yet: enroll one first.", TextSoft);
                return;
            }

            Student victim;
            string editId = _editId;
            if (editId != null)
            {
                victim = _fileStudents.FirstOrDefault(s => string.Equals((s.StudentId ?? "").Trim(), editId, StringComparison.OrdinalIgnoreCase));
                if (victim == null) { Fail(Lang.F("{0} is not in this workbook any more.", editId), null); return; }
            }
            else
            {
                ReadWorkbook();   // the list may have been changed in Excel meanwhile
                if (_fileStudents.Count == 0)
                {
                    ShowStatus("There are no students in Other Students yet: enroll one first.", TextSoft);
                    return;
                }
                using (var picker = new StudentPicker(_fileStudents, null, true, _settings))
                {
                    if (picker.ShowDialog(this) != DialogResult.OK || picker.Chosen == null) return;
                    victim = picker.Chosen;
                }
            }

            string id = (victim.StudentId ?? "").Trim();
            string name = string.IsNullOrEmpty(victim.NameKh) ? victim.NameEn ?? "" : victim.NameKh;
            string fileName = ExcelTemplateWriter.OtherStudentsFileName;
            if (AppDialog.Show(this, Lang.F("Delete {0} {1} from {2}? This cannot be undone.", id, name, fileName), Lang.T("Delete Student"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            int row;
            bool removed;
            Cursor = Cursors.WaitCursor;
            try
            {
                row = ExcelStudentWriter.DeleteRow(_target, id, out removed);
            }
            catch (IOException ex) when (IsLocked(ex))
            {
                Fail(Lang.F("{0} is open in Excel. Close it there, then delete the student again.", fileName), null);
                return;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || StudentFileKind.IsFormatError(ex))
            {
                Fail(Lang.T("The student could not be deleted:") + " " + Lang.T(ex.Message), null);
                return;
            }
            finally { Cursor = Cursors.Default; }

            if (!ChangedFiles.Any(f => SamePath(f, _target))) ChangedFiles.Add(_target);
            if (editId != null)
            {
                LeaveEdit();
                ClearStudent();
            }
            ReadWorkbook();

            string done = removed ? Lang.F("✔  {0} {1} was deleted from {2} (row {3}).", id, name, fileName, row)
                                  : Lang.F("✔  {0} {1} was deleted from {2}: row {3} is left empty, because the sheet has formulas or merged cells.",
                                           id, name, fileName, row);
            if (CardRenderer.FindPhoto(PhotoFolder, id) != null) done += "  " + Lang.T("Their photo stays in the Photo Folder.");
            ShowStatus(done, Success);
        }

        /// <summary>New Student: stop editing (asking when there are unsaved changes) and start an empty student.</summary>
        private void NewStudent()
        {
            if (!ConfirmDiscard()) return;
            LeaveEdit();
            ClearStudent();
            ShowStatus(Lang.F("{0} student(s) in {1}.", _fileStudents.Count, ExcelTemplateWriter.OtherStudentsFileName), TextSoft);
            (_txtId.TextLength == 0 ? _txtId : (Control)_txtNameKh).Focus();
        }

        private void LeaveEdit()
        {
            _editId = null;
            _editSnapshot = null;
            _btnEnroll.Text = Lang.T("Enroll");
            _btnNew.Visible = false;
            Text = "Enroll Student";
        }

        /// <summary>Every field in one string, to compare with the student as loaded.</summary>
        private string Snapshot()
        {
            return string.Join("\u0001", _txtId.Text.Trim(), _txtNameKh.Text.Trim(), _txtNameEn.Text.Trim(), _cboGender.Text.Trim(),
                _txtDob.Text.Trim(), _cboFaculty.Text.Trim(), _cboDegree.Text.Trim(), _cboGeneration.Text.Trim(), _txtStart.Text.Trim(),
                _txtEnd.Text.Trim(), _txtPhone.Text.Trim(), FeeValue(), _photoIsCurrent ? "current" : _photoPath ?? "");
        }

        /// <summary>The fee_status to write: Paid / Unpaid / "", or a value of the workbook the list does not know (kept as it is).</summary>
        private string FeeValue()
        {
            int i = Math.Max(0, _cboFee.SelectedIndex);
            return i < FeeValues.Length ? FeeValues[i] : _cboFee.Items[i].ToString();
        }

        private void SetFee(string value)
        {
            while (_cboFee.Items.Count > FeeValues.Length) _cboFee.Items.RemoveAt(FeeValues.Length);
            value = (value ?? "").Trim();
            if (value.Length == 0) { _cboFee.SelectedIndex = 0; return; }
            if (string.Equals(value, "Paid", StringComparison.OrdinalIgnoreCase)) { _cboFee.SelectedIndex = 1; return; }
            if (string.Equals(value, "Unpaid", StringComparison.OrdinalIgnoreCase)) { _cboFee.SelectedIndex = 2; return; }
            _cboFee.SelectedIndex = _cboFee.Items.Add(value);   // e.g. បានបង់: shown and written back as typed
        }

        // ===================== Photo =====================

        private void ChoosePhoto()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = Lang.T("Choose the student's photo"),
                Filter = Lang.T("Photos") + " (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) SetPhoto(dlg.FileName);
            }
        }

        private static string DroppedPhoto(DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length != 1) return null;
            return PhotoExtensions.Contains(Path.GetExtension(files[0]).ToLowerInvariant()) ? files[0] : null;
        }

        /// <summary>Shows <paramref name="path"/> as the student's photo (null = none). The file is not locked.</summary>
        private void SetPhoto(string path)
        {
            Image old = _picPhoto.Image;
            _picPhoto.Image = null;
            if (old != null) old.Dispose();
            _photoPath = null;
            _photoIsCurrent = false;

            if (path != null)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (Image img = Image.FromStream(fs))
                    {
                        CardRenderer.ApplyExifOrientation(img);
                        _picPhoto.Image = new Bitmap(img);
                    }
                    _photoPath = path;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                                           ex is OutOfMemoryException)   // GDI+ says OutOfMemory for a file that is no picture
                {
                    ShowStatus(Lang.T("This file is not a photo that can be read:") + " " + Path.GetFileName(path), Danger);
                }
            }
            ShowPhotoLabel();
        }

        private void ShowPhotoLabel()
        {
            _lblPhoto.Text = _photoPath == null ? Lang.T("No photo: it can be added later")
                           : _photoIsCurrent ? Lang.T("Current photo")
                           : Path.GetFileName(_photoPath);
            _btnRemovePhoto.Enabled = _photoPath != null && !_photoIsCurrent;   // the photo in the folder is never deleted here
        }

        private string PhotoFolder
        {
            get { return string.IsNullOrWhiteSpace(_settings.PhotoFolder) ? AppSettings.DefaultPhotoFolder : _settings.PhotoFolder; }
        }

        /// <summary>
        /// Copies the chosen photo into the Photo Folder as {NPIC-ID}.jpg / .png (with <paramref name="askReplace"/>, asking
        /// before replacing one), then adds the clothes when that is turned on. Returns a note for the status line.
        /// </summary>
        private string SavePhoto(string id, bool askReplace)
        {
            string folder = PhotoFolder;
            try
            {
                if (!Directory.Exists(folder))
                {
                    if (!AppSettings.IsDefaultPhotoFolder(folder)) return "  ⚠ " + Lang.F("Photo not copied: the Photo Folder {0} is missing.", folder);
                    Directory.CreateDirectory(folder);
                }
                if (askReplace && CardRenderer.FindPhoto(folder, id) != null &&
                    AppDialog.Show(this, Lang.F("{0} has a photo already. Replace it with the new one?", id), Lang.T("Enroll Student"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return "  " + Lang.T("The old photo was kept.");

                string ext = Path.GetExtension(_photoPath).ToLowerInvariant();
                if (ext == ".jpeg") ext = ".jpg";
                string target = Path.Combine(folder, id + ext);
                string temp = target + ".tmp";
                File.Copy(_photoPath, temp, true);
                BackgroundRemovalForm.DeleteCurrentPhotos(folder, id);   // FindPhoto prefers .jpg: no other copy may stay
                File.Move(temp, target);
                PhotosChanged = true;
                PhotoDresser.TryAutoDress(folder, id);
                return "  " + Lang.T("Photo saved.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "  ⚠ " + Lang.T("Photo not copied:") + " " + ex.Message;
            }
        }

        /// <summary>The NPIC-ID of an edited student changed: their photo follows ({old}.jpg → {new}.jpg) unless the new ID has one.</summary>
        private string RenamePhoto(string oldId, string newId)
        {
            string folder = PhotoFolder;
            string old = CardRenderer.FindPhoto(folder, oldId);
            if (old == null) return "";
            if (CardRenderer.FindPhoto(folder, newId) != null)
                return "  ⚠ " + Lang.F("{0} has a photo already, so the photo of {1} was not renamed.", newId, oldId);
            try
            {
                File.Move(old, Path.Combine(folder, newId + Path.GetExtension(old).ToLowerInvariant()));
                PhotosChanged = true;
                return "  " + Lang.F("Photo renamed to {0}.", newId);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "  ⚠ " + Lang.T("Photo not renamed:") + " " + ex.Message;
            }
        }

        // ===================== Other =====================

        private void OpenWorkbook()
        {
            if (_target == null || !File.Exists(_target))
            {
                ShowStatus("The workbook is created with the first student you enroll.", TextSoft);
                return;
            }
            try { Process.Start(_target); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException)
            {
                ShowStatus(Lang.T("Is Excel, or another program for .xlsx files, installed?"), Danger);
            }
        }

        /// <summary>Sharing violation: the workbook is open in Excel.</summary>
        private static bool IsLocked(IOException ex)
        {
            int code = ex.HResult & 0xFFFF;
            return code == 32 || code == 33;   // ERROR_SHARING_VIOLATION, ERROR_LOCK_VIOLATION
        }

        private void Fail(string message, Control focus)
        {
            ShowStatus(message, Danger);
            if (focus != null)
            {
                focus.Focus();
                var box = focus as TextBox;
                if (box != null) box.SelectAll();
            }
            System.Media.SystemSounds.Beep.Play();
        }

        private void ShowStatus(string text, Color color)
        {
            _lblStatus.Text = Lang.T(text);
            _lblStatus.ForeColor = color;
        }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }

        private static KeyValuePair<string, string> Cell(string key, string value)
        {
            return new KeyValuePair<string, string>(key, value);
        }

        private static void FillChoices(ComboBox box, IEnumerable<string> values)
        {
            string text = box.Text;
            box.BeginUpdate();
            box.Items.Clear();
            foreach (string v in values.Select(x => (x ?? "").Trim()).Where(x => x.Length > 0)
                         .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
                box.Items.Add(v);
            box.EndUpdate();
            box.Text = text;
        }

        private static void FillIfEmpty(Control box, string value)
        {
            if (box.Text.Trim().Length == 0 && !string.IsNullOrWhiteSpace(value)) box.Text = value.Trim();
        }

        // ===================== UI helpers =====================

        private static void AddRow(TableLayoutPanel layout, string caption, Control field)
        {
            int row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label
            {
                Text = caption, AutoSize = false, Width = 124, Height = 30, ForeColor = TextSoft,
                TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 4, 0), Anchor = AnchorStyles.Left | AnchorStyles.Top
            }, 0, row);
            layout.Controls.Add(field, 1, row);
        }

        private static Label Caption(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = TextSoft, Margin = new Padding(14, 8, 8, 0)
            };
        }

        private static TextBox MakeText(string cue)
        {
            var box = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4) };
            box.HandleCreated += (s, e) => SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T(cue));
            return box;
        }

        private static ComboBox MakeCombo(string[] items)
        {
            var box = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4),
                AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems
            };
            if (items != null) box.Items.AddRange(items);
            return box;
        }

        /// <summary>A field that fills the row, with a button on its right.</summary>
        private static TableLayoutPanel Pair(Control field, Control button)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = new Padding(0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            button.Margin = new Padding(8, 2, 0, 2);
            t.Controls.Add(field, 0, 0);
            t.Controls.Add(button, 1, 0);
            return t;
        }

        private static FlowLayoutPanel Flow(params Control[] controls)
        {
            var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            flow.Controls.AddRange(controls);
            return flow;
        }

        // ===================== Student picker =====================

        /// <summary>Edit Student…: the students of Other Students with a search box; double-click or Enter picks one.</summary>
        private sealed class StudentPicker : ModalForm
        {
            private readonly List<Student> _students;
            private readonly AppSettings _settings;   // which RFID file the search finds card numbers in
            private readonly TextBox _txtSearch;
            private readonly DataGridView _grid;
            private readonly Button _btnOk;

            public Student Chosen { get; private set; }

            /// <param name="forDelete">Pick the student to delete (Delete Student…) instead of the one to change.</param>
            public StudentPicker(List<Student> students, string current, bool forDelete, AppSettings settings)
            {
                _students = students;
                _settings = settings;
                Text = forDelete ? "Delete Student" : "Edit Student";
                Subtitle = forDelete ? "Choose the student to remove from Other Students" : "Choose the student of Other Students to change";
                Glyph = forDelete ? Theme.IcoDelete : Theme.IcoEdit;
                DimOwner = false;   // no dimmed overlay over the Enroll Student page
                StartPosition = FormStartPosition.CenterParent;
                Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
                Size = new Size(Math.Min(720, work.Width), Math.Min(560, work.Height));
                MinimumSize = new Size(Math.Min(520, work.Width), Math.Min(400, work.Height));
                MinimizeBox = false;
                ShowInTaskbar = false;
                Font = new Font(CardFonts.UI, 9f);
                BackColor = Surface;

                _txtSearch = MakeText("Search NPIC-ID, name or RFID…");
                _txtSearch.Dock = DockStyle.Top;
                _txtSearch.TextChanged += (s, e) => Fill(null);
                _txtSearch.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Down && _grid.Rows.Count > 0) { _grid.Focus(); e.Handled = true; }
                };
                var top = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(16, 12, 16, 4), BackColor = Surface };
                top.Controls.Add(_txtSearch);

                _grid = StudentGroupsForm.NewGrid();
                _grid.MultiSelect = false;
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Lang.T("NPIC-ID"), Width = 120 });
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Lang.T("Name (Khmer)"), Width = 170 });
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Lang.T("Name (English)"), Width = 170 });
                _grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = Lang.T("Faculty"), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 100
                });
                _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Pick(); };
                _grid.KeyDown += (s, e) =>
                {
                    if (e.KeyCode != Keys.Enter || e.Modifiers != Keys.None) return;
                    e.Handled = e.SuppressKeyPress = true;   // Enter picks instead of moving down a line
                    Pick();
                };
                _grid.SelectionChanged += (s, e) => _btnOk.Enabled = _grid.CurrentRow != null;
                var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 10), BackColor = Surface };
                body.Controls.Add(_grid);

                FlowLayoutPanel footer = ModalUi.Footer();
                Button btnCancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
                _btnOk = ModalUi.Button(forDelete ? "Delete…" : "Edit", PillKind.Primary, (s, e) => Pick());
                footer.Controls.Add(btnCancel);
                footer.Controls.Add(_btnOk);

                Controls.Add(body);
                Controls.Add(top);
                Controls.Add(footer);
                AcceptButton = _btnOk;
                CancelButton = btnCancel;
                Fill(current);
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                _txtSearch.Focus();
            }

            /// <summary>The students matching the search, newest last; <paramref name="select"/> (an NPIC-ID) is selected, else the last.</summary>
            private void Fill(string select)
            {
                string q = _txtSearch.Text.Trim();
                IReadOnlyDictionary<string, string> cards = q.Length == 0 ? null : RfidSearch.Cards(_settings);
                string card = RfidSearch.QueryKey(q);
                _grid.SuspendLayout();
                _grid.Rows.Clear();
                foreach (Student s in _students)
                {
                    if (q.Length > 0 && !Matches(s, q) && !RfidSearch.Matches(cards, s.StudentId, card)) continue;
                    int i = _grid.Rows.Add(s.StudentId, s.NameKh, s.NameEn, s.Faculty);
                    _grid.Rows[i].Tag = s;
                }
                _grid.ResumeLayout();
                if (_grid.Rows.Count == 0) { _btnOk.Enabled = false; return; }

                DataGridViewRow row = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r =>
                    select != null && string.Equals(((Student)r.Tag).StudentId, select, StringComparison.OrdinalIgnoreCase))
                    ?? (q.Length > 0 ? _grid.Rows[0] : _grid.Rows[_grid.Rows.Count - 1]);
                _grid.CurrentCell = row.Cells[0];
                _btnOk.Enabled = true;
            }

            private static bool Matches(Student s, string q)
            {
                return new[] { s.StudentId, s.NameKh, s.NameEn, s.Faculty }
                    .Any(v => (v ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
            }

            private void Pick()
            {
                if (_grid.CurrentRow == null) return;
                Chosen = (Student)_grid.CurrentRow.Tag;
                DialogResult = DialogResult.OK;
            }
        }

        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
    }
}
