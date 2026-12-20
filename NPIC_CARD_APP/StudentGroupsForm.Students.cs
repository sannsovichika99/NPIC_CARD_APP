using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CheckBoxState = System.Windows.Forms.VisualStyles.CheckBoxState;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    internal sealed partial class StudentGroupsForm
    {
        /// <summary>
        /// The students of one file (or All files) in a window of their own, opened from Student Groups by File with Show (not
        /// modal, owned by the page: the main window stays usable, e.g. to save RFID cards). The Copy buttons put the Phone, the Name (English), the NPIC-ID, all three, or the Full info (every column,
        /// RFID card, photo, checks and note, see <see cref="FullInfo"/>) on the clipboard: the
        /// selected rows when more than one is selected, otherwise every student shown (narrowed by the search and filters).
        /// Contacted, Photo ready and Complete are ticked here, and a note written; they are saved by the page that opened it.
        /// </summary>
        private sealed class StudentListForm : ModalForm
        {
            /// <summary>What a Copy button copies.</summary>
            private enum CopyField { Phone, NameEn, Id, All, Info, Full }

            private readonly StudentGroupsForm _page;   // owns the data and saves the checks and notes
            private readonly Group _group;

            private readonly TextBox _txtSearch;
            private readonly ComboBox _cboShow;      // 0 = all, 1 = with photo, 2 = without photo, 3 = photo ready, 4 = photo not ready
            private readonly ComboBox _cboContact;   // 0 = everyone, 1 = not contacted, 2 = contacted
            private readonly ComboBox _cboDone;      // 0 = everyone, 1 = not complete, 2 = complete
            private readonly DataGridView _grid;
            private readonly Label _lblCount, _lblCopyScope, _lblEmpty, _lblStatus;
            private readonly List<Button> _copyButtons = new List<Button>();
            /// <summary>Phone, Name (English) and NPIC-ID: needed together for Phone · Name · ID and for Ctrl+C in the table.</summary>
            private static readonly Permission[] TableCopy = { Permission.CopyPhone, Permission.CopyName, Permission.CopyNpicId };

            /// <summary>Copies that need permissions of their own (every one listed).</summary>
            private static readonly Dictionary<CopyField, Permission[]> CopyPermissions = new Dictionary<CopyField, Permission[]>
            {
                { CopyField.Phone, new[] { Permission.CopyPhone } },
                { CopyField.NameEn, new[] { Permission.CopyName } },
                { CopyField.Id, new[] { Permission.CopyNpicId } },
                { CopyField.All, TableCopy },   // Phone · Name · ID: all three
                { CopyField.Info, new[] { Permission.CopyStudentInfo } },
                { CopyField.Full, new[] { Permission.CopyFullInfo } }
            };
            /// <summary>Copy-bar buttons and right-click items of <see cref="CopyPermissions"/>: shown only with the permission.</summary>
            private readonly Dictionary<CopyField, Button> _gatedCopyButtons = new Dictionary<CopyField, Button>();
            private readonly Dictionary<CopyField, ToolStripMenuItem> _gatedCopyItems = new Dictionary<CopyField, ToolStripMenuItem>();
            private readonly Entry _select;   // the student found by NPIC-ID / RFID card, selected when the popup opens
            private bool _filling;

            /// <param name="search">The search to start with (the Find box of the page), or null.</param>
            /// <param name="select">The student to select when the popup opens, or null.</param>
            public StudentListForm(StudentGroupsForm page, Group group, string search = null, Entry select = null)
            {
                _page = page;
                _group = group;
                _select = select;
                Text = Lang.F("Students — {0}", group.Name);
                Subtitle = group.PhoneColumn == null && !group.IsTotal
                    ? Lang.T("No phone column (Phone, Tel, Mobile…) in this file")
                    : Lang.T("Copy their phone, English name or NPIC-ID, and tick who you contacted");
                Glyph = Theme.IcoPeople;
                DimOwner = false;   // no dimmed overlay over the windows behind
                StartPosition = FormStartPosition.CenterParent;
                Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
                Size = new Size(Math.Min(1220, work.Width), Math.Min(760, work.Height));
                MinimumSize = new Size(Math.Min(860, work.Width), Math.Min(500, work.Height));
                BackColor = AppBack;
                KeyPreview = true;
                var tip = new ToolTip();

                // ---- Toolbar: search, Show, Contact ----
                _txtSearch = new TextBox
                {
                    Width = 260, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 5, 14, 0), Text = search ?? ""
                };
                _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search ID, RFID, name or phone…  (Ctrl+F)");
                _txtSearch.TextChanged += (s, e) => ShowStudents();

                _cboShow = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Margin = new Padding(3, 4, 14, 0) };
                _cboShow.Items.AddRange(new object[] { "All students", "With photo", "Without photo", "Photo ready", "Photo not ready" });
                _cboShow.SelectedIndex = 0;
                _cboShow.SelectedIndexChanged += (s, e) => ShowStudents();
                tip.SetTip(_cboShow, "Show every student, only those with / without a photo in the photo folder ({NPIC-ID}.jpg, .png…), " +
                                     "or only those whose Photo ready box is / is not ticked");

                _cboContact = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(3, 4, 14, 0) };
                _cboContact.Items.AddRange(new object[] { "Everyone", "Not contacted", "Contacted" });
                _cboContact.SelectedIndex = 0;
                _cboContact.SelectedIndexChanged += (s, e) => ShowStudents();
                tip.SetTip(_cboContact, "Show every student, or only those you have / have not contacted yet (the Contacted check)");

                _cboDone = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150, Margin = new Padding(3, 4, 14, 0) };
                _cboDone.Items.AddRange(new object[] { "Everyone", "Not complete", "Complete" });
                _cboDone.SelectedIndex = 0;
                _cboDone.SelectedIndexChanged += (s, e) => ShowStudents();
                tip.SetTip(_cboDone, "Show every student, or only those who are / are not complete yet (the Complete check)");

                var toolbar = ModalUi.Toolbar();
                toolbar.Controls.Add(_txtSearch);
                toolbar.Controls.Add(new Label { Text = "Show", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 8, 0, 0) });
                toolbar.Controls.Add(_cboShow);
                toolbar.Controls.Add(new Label { Text = "Contact", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 8, 0, 0) });
                toolbar.Controls.Add(_cboContact);
                toolbar.Controls.Add(new Label { Text = "Status", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 8, 0, 0) });
                toolbar.Controls.Add(_cboDone);

                // ---- Copy bar ----
                var copyBar = new FlowLayoutPanel
                {
                    Dock = DockStyle.Top, Height = 46, WrapContents = false, Padding = new Padding(12, 7, 12, 0), BackColor = Surface
                };
                copyBar.Controls.Add(new Label { Text = "Copy", AutoSize = true, ForeColor = TextMuted, Font = BoldFont, Margin = new Padding(0, 8, 8, 0) });
                AddCopyButton(copyBar, tip, "Phone", CopyField.Phone, "Copy the phone numbers, one per line (students without a phone are skipped)");
                AddCopyButton(copyBar, tip, "Name (English)", CopyField.NameEn, "Copy the English names, one per line");
                AddCopyButton(copyBar, tip, "NPIC-ID", CopyField.Id, "Copy the NPIC-IDs, one per line");
                AddCopyButton(copyBar, tip, "Phone · Name · ID", CopyField.All,
                    "Copy Phone, Name (English) and NPIC-ID, each on its own line, with a blank line between students");
                AddCopyButton(copyBar, tip, "Student info", CopyField.Info,
                    "Copy the student's details for Telegram: Khmer labels in bold (អត្តលេខ, ឈ្មោះ, ភេទ, ថ្ងៃខែឆ្នាំកំណើត, ទូរស័ព្ទ, " +
                    "មហាវិទ្យាល័យ, កម្រិត, ជំនាន់), the NPIC-ID in monospace (one tap copies it), the phone as +855… (a link), " +
                    "with a blank line between students");
                AddCopyButton(copyBar, tip, "Full info", CopyField.Full,
                    "Copy everything about the students (every Excel column, RFID card, photo, checks and note), " +
                    "one “Name: value” per line, with a blank line between students (Ctrl+Shift+C)");
                ApplyCopyPermissions();
                _lblCopyScope = new Label { AutoSize = true, ForeColor = TextMuted, Margin = new Padding(8, 8, 0, 0), UseMnemonic = false };
                copyBar.Controls.Add(_lblCopyScope);

                _lblCount = new Label
                {
                    Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, UseMnemonic = false,
                    Padding = new Padding(16, 0, 16, 0), BackColor = SurfaceAlt, ForeColor = TextMuted, Font = BoldFont
                };

                // ---- Students ----
                _grid = Lang.Keep(NewGrid());
                _grid.MultiSelect = true;
                _grid.RowTemplate.Height = 28;
                _grid.SelectionChanged += (s, e) => UpdateCopyScope();
                _grid.CellDoubleClick += GridDoubleClick;
                _grid.CellFormatting += FormatCell;
                _grid.CellPainting += PaintLockedComplete;
                _grid.CellClick += CompleteLockedClick;
                // Only the Contacted / Photo ready / Complete checks and the Note can be changed; a click on a check box ticks it at once.
                _grid.ReadOnly = false;
                _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
                _grid.CurrentCellDirtyStateChanged += (s, e) =>
                {
                    if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewCheckBoxCell)
                        _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                };
                _grid.CellValueChanged += GridValueChanged;
                _grid.KeyDown += GridKeyDown;
                _grid.ContextMenuStrip = BuildRowMenu();
                AddColumns();

                _lblEmpty = new Label
                {
                    Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = TextMuted, BackColor = Surface,
                    Visible = false, UseMnemonic = false
                };
                var host = new Panel { Dock = DockStyle.Fill, BackColor = Surface };
                host.Controls.Add(_grid);
                host.Controls.Add(_lblEmpty);
                _lblEmpty.BringToFront();
                host.Controls.Add(copyBar);
                host.Controls.Add(_lblCount);
                var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 10), BackColor = AppBack };
                body.Controls.Add(host);

                // ---- Status + footer ----
                _lblStatus = new Label { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
                ModalUi.StyleStatus(_lblStatus);
                var footer = ModalUi.Footer();
                footer.Controls.Add(ModalUi.Button("Close", PillKind.Primary, (s, e) => Close()));

                Controls.Add(body);
                Controls.Add(toolbar);
                Controls.Add(_lblStatus);
                Controls.Add(footer);

                ShowStudents();
                SetStatus(Lang.T("Space ticks Contacted, Ctrl+Space Photo ready, Shift+Space Complete, F2 writes a note. Right-click for more."),
                    TextMuted);
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                FitHeaders(_grid);
                _grid.Focus();
                SelectEntry(_select);
            }

            /// <summary>The file (or All files) this window lists.</summary>
            internal Group Group { get { return _group; } }

            /// <summary>The text in the search box.</summary>
            internal string SearchText { get { return _txtSearch.Text; } }

            /// <summary>
            /// The page opened this file again (Find, double-click): bring the window to the front, search for
            /// <paramref name="search"/> (null = keep the search) and select <paramref name="select"/>; the Show / Contact /
            /// Status filters go back to everyone when they hide that student.
            /// </summary>
            internal void ShowEntry(string search, Entry select)
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                if (search != null && _txtSearch.Text != search) _txtSearch.Text = search;   // shows the list again
                if (select != null && !_grid.Rows.Cast<DataGridViewRow>().Any(r => r.Tag == select))
                {
                    _cboShow.SelectedIndex = 0;
                    _cboContact.SelectedIndex = 0;
                    _cboDone.SelectedIndex = 0;
                }
                Activate();
                _grid.Focus();
                SelectEntry(select);
            }

            /// <summary>Selects and scrolls to the row of <paramref name="entry"/> (the student found from the page's Find box).</summary>
            private void SelectEntry(Entry entry)
            {
                if (entry == null) return;
                DataGridViewRow row = _grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Tag == entry);
                if (row == null) return;
                _grid.ClearSelection();
                _grid.CurrentCell = row.Cells["NameEn"];
                row.Selected = true;
                if (!row.Displayed) _grid.FirstDisplayedScrollingRowIndex = row.Index;
                SetStatus(string.IsNullOrEmpty(entry.Rfid) ? Lang.F("Found {0}.", Describe(entry))
                    : Lang.F("Found {0} (RFID card {1}).", Describe(entry), entry.Rfid), Success);
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                switch (keyData)
                {
                    case Keys.Control | Keys.F: _txtSearch.Focus(); _txtSearch.SelectAll(); return true;
                    case Keys.Control | Keys.Shift | Keys.C:
                        if (_grid.IsCurrentCellInEditMode || _txtSearch.Focused) break;
                        // The selected students; every student shown when none is selected.
                        Copy(CopyField.Full, _grid.SelectedRows.Count > 0);
                        return true;
                    case Keys.Escape:
                        if (_grid.IsCurrentCellInEditMode) break;   // Esc cancels the note being typed
                        // First Esc clears the search, the next one closes the popup.
                        if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                        else Close();
                        return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }

            // ===================== List =====================
            private void AddColumns()
            {
                var number = new DataGridViewTextBoxColumn { Name = "No", HeaderText = "#", Width = 50 };
                number.DefaultCellStyle.ForeColor = TextMuted;
                number.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                _grid.Columns.Add(number);
                _grid.Columns.Add(new DataGridViewCheckBoxColumn
                {
                    Name = "Contacted", HeaderText = Lang.T("Contacted"), Width = 86,
                    ToolTipText = Lang.T("Tick when you have contacted the student (click, or Space for the selected rows)")
                });
                _grid.Columns.Add(new DataGridViewCheckBoxColumn
                {
                    Name = "PhotoReady", HeaderText = Lang.T("Photo ready"), Width = 92,
                    ToolTipText = Lang.T("Tick when the student's photo is ready (click, or Ctrl+Space for the selected rows)")
                });
                _grid.Columns.Add(new DataGridViewCheckBoxColumn
                {
                    Name = "Complete", HeaderText = Lang.T("Complete"), Width = 86,
                    ToolTipText = Lang.T("Tick when the student is done: Contacted and Photo ready must be ticked and the RFID card " +
                                         "saved first (click, or Shift+Space for the selected rows)")
                });
                AddText(_grid, "Phone", Lang.T("Phone"), 130);
                AddText(_grid, "NameEn", Lang.T("Name (English)"), 180);
                AddText(_grid, "Id", Lang.T("NPIC-ID"), 110);
                AddText(_grid, "Note", Lang.T("Note"), 200);
                AddText(_grid, "ContactedAt", Lang.T("Contacted on"), 130);
                AddText(_grid, "NameKh", Lang.T("Name (Khmer)"), 170);
                AddText(_grid, "Gender", Lang.T("Gender"), 70);
                AddText(_grid, "Faculty", Lang.T("Faculty"), 170);
                AddText(_grid, "Degree", Lang.T("Degree"), 130);
                AddText(_grid, "Gen", Lang.T("Generation"), 80);
                AddText(_grid, "Photo", Lang.T("Photo"), 110);
                AddText(_grid, "File", Lang.T("File"), 170);
                _grid.Columns["Phone"].DefaultCellStyle.Font = BoldFont;
                _grid.Columns["Note"].ToolTipText = Lang.T("A short note about the contact: double-click, F2 or just type to write it");
                _grid.Columns["ContactedAt"].DefaultCellStyle.ForeColor = TextMuted;
                _grid.Columns["File"].Visible = _group.IsTotal;   // every row of a file is from that file
                foreach (DataGridViewColumn c in _grid.Columns)
                {
                    c.SortMode = DataGridViewColumnSortMode.Automatic;
                    c.ReadOnly = !IsCheckColumn(c.Name) && c.Name != "Note";
                }
            }

            /// <summary>The students of the file, filtered by Show, Contact and the search.</summary>
            private List<Entry> ShownEntries()
            {
                IEnumerable<Entry> list = _group.Students;
                switch (_cboShow.SelectedIndex)
                {
                    case 1: list = list.Where(e => e.HasPhoto); break;
                    case 2: list = list.Where(e => !e.HasPhoto); break;
                    case 3: list = list.Where(_page.IsPhotoReady); break;
                    case 4: list = list.Where(e => !_page.IsPhotoReady(e)); break;
                }
                if (_cboContact.SelectedIndex == 1) list = list.Where(e => !_page.IsContacted(e));
                else if (_cboContact.SelectedIndex == 2) list = list.Where(_page.IsContacted);
                if (_cboDone.SelectedIndex == 1) list = list.Where(e => !_page.IsComplete(e));
                else if (_cboDone.SelectedIndex == 2) list = list.Where(_page.IsComplete);
                string q = _txtSearch.Text.Trim();
                if (q.Length > 0) list = list.Where(e => Matches(e, q));
                return list.ToList();
            }

            private bool Matches(Entry e, string q)
            {
                Student s = e.Student;
                ContactRecord c = _page.ContactOf(e);
                foreach (string v in new[] { s.StudentId, s.NameKh, s.NameEn, e.Phone, s.Faculty, s.Level, s.Generation, e.File, c == null ? null : c.Note })
                    if (!string.IsNullOrEmpty(v) && v.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                // The RFID card number, with or without its ':' / '-' / spaces ("04:A1:B2" also finds 04A1B2)
                string card = CardKey(q);
                if (card.Length >= 4 && CardKey(e.Rfid).Contains(card)) return true;
                // "012 345 678" also finds 012345678
                string digits = new string(q.Where(char.IsDigit).ToArray());
                return digits.Length >= 3 && digits.Length == q.Count(ch => !char.IsWhiteSpace(ch) && ch != '-') &&
                       new string(e.Phone.Where(char.IsDigit).ToArray()).Contains(digits);
            }

            private void ShowStudents()
            {
                List<Entry> list = ShownEntries();
                _grid.SuspendLayout();
                _grid.Rows.Clear();
                int n = 0;
                string yes = "✔ " + Lang.T("Has photo"), no = "✖ " + Lang.T("No photo");
                _filling = true;   // filling the cells is not a change of a check or the note
                try
                {
                    foreach (Entry e in list)
                    {
                        Student s = e.Student;
                        ContactRecord c = _page.ContactOf(e);
                        int i = _grid.Rows.Add(++n, c != null && c.Contacted, _page.IsPhotoReady(e), c != null && c.Complete,
                            e.Phone, s.NameEn, s.StudentId, c == null ? "" : c.Note, ContactedText(c), s.NameKh, s.Gender,
                            s.Faculty, s.Level, s.Generation, e.HasPhoto ? yes : no, e.File);
                        DataGridViewRow row = _grid.Rows[i];
                        row.Tag = e;
                        row.Cells["PhotoReady"].ToolTipText = PhotoReadyTip(e, c);
                        UpdateCompleteCell(row, e, c);
                        // The photo is in the photo folder: ready, and the box cannot be cleared.
                        if (e.HasPhoto) row.Cells["PhotoReady"].ReadOnly = true;
                        if (e.Id.Length == 0)
                        {
                            // Checks and notes are kept by NPIC-ID: a row without one cannot be ticked.
                            row.Cells["Contacted"].ReadOnly = row.Cells["PhotoReady"].ReadOnly = row.Cells["Complete"].ReadOnly =
                                row.Cells["Note"].ReadOnly = true;
                            row.Cells["Contacted"].ToolTipText = row.Cells["PhotoReady"].ToolTipText = row.Cells["Complete"].ToolTipText =
                                Lang.T("No NPIC-ID: the contact cannot be saved");
                        }
                    }
                }
                finally { _filling = false; }
                _grid.ClearSelection();
                _grid.ResumeLayout();

                string show = _cboShow.SelectedIndex > 0 ? "  ·  " + Lang.T((string)_cboShow.SelectedItem) : "";
                string contact = _cboContact.SelectedIndex > 0 ? "  ·  " + Lang.T((string)_cboContact.SelectedItem) : "";
                string done = _cboDone.SelectedIndex > 0 ? "  ·  " + Lang.T((string)_cboDone.SelectedItem) : "";
                _lblCount.Text = Lang.F("{0} of {1} student(s)", list.Count.ToString("N0"), _group.Students.Count.ToString("N0"))
                               + show + contact + done;
                _lblEmpty.Visible = list.Count == 0;
                _lblEmpty.Text = EmptyText();
                UpdateCopyScope();
            }

            private string EmptyText()
            {
                if (_group.Students.Count == 0) return Lang.T("No students in this file yet.");
                if (_txtSearch.TextLength > 0) return Lang.T("No students match the search or the “Show” filter.");
                if (_cboDone.SelectedIndex > 0)
                {
                    if (_cboShow.SelectedIndex != 0 || _cboContact.SelectedIndex != 0)
                        return Lang.T("No students match the search or the “Show” filter.");
                    return _cboDone.SelectedIndex == 1 ? Lang.T("Every student here is complete.")
                                                       : Lang.T("No student here is marked complete yet.");
                }
                if (_cboShow.SelectedIndex == 0 && _cboContact.SelectedIndex == 1) return Lang.T("Every student here has been contacted.");
                if (_cboShow.SelectedIndex == 0 && _cboContact.SelectedIndex == 2) return Lang.T("Nobody here has been contacted yet.");
                if (_cboContact.SelectedIndex == 0 && _cboShow.SelectedIndex == 3) return Lang.T("No photo is marked ready here yet.");
                if (_cboContact.SelectedIndex == 0 && _cboShow.SelectedIndex == 4) return Lang.T("Every photo here is marked ready.");
                if (_cboContact.SelectedIndex == 0 && _cboShow.SelectedIndex == 2) return Lang.T("Every student here has a photo.");
                if (_cboContact.SelectedIndex == 0 && _cboShow.SelectedIndex == 1) return Lang.T("No student here has a photo yet.");
                return Lang.T("No students match the search or the “Show” filter.");
            }

            private void FormatCell(object sender, DataGridViewCellFormattingEventArgs e)
            {
                if (e.RowIndex < 0) return;
                var entry = _grid.Rows[e.RowIndex].Tag as Entry;
                if (entry == null) return;
                string col = _grid.Columns[e.ColumnIndex].Name;
                if (col == "Photo") e.CellStyle.ForeColor = entry.HasPhoto ? Success : Danger;
                else if (col == "NameEn" || col == "Id")
                {
                    bool complete = _page.IsComplete(entry);
                    if (complete || _page.IsContacted(entry)) e.CellStyle.ForeColor = Success;
                    if (complete) e.CellStyle.Font = BoldFont;   // a complete student stands out from one only contacted
                }
            }

            private static bool IsCheckColumn(string col) { return col == "Contacted" || col == "PhotoReady" || col == "Complete"; }

            private void SetStatus(string text, Color color)
            {
                _lblStatus.Text = text;
                _lblStatus.ForeColor = color;
            }

            private static string ContactedText(ContactRecord c)
            {
                return c != null && c.Contacted && c.ContactedAt.HasValue ? AppDate.FormatWithTime(c.ContactedAt.Value) : "";
            }

            private static string PhotoReadyTip(Entry e, ContactRecord c)
            {
                if (e.HasPhoto) return Lang.T("Ready: the photo is in the photo folder");
                return c != null && c.PhotoReady && c.PhotoReadyAt.HasValue
                    ? Lang.F("Photo ready since {0}", AppDate.FormatWithTime(c.PhotoReadyAt.Value)) : "";
            }

            /// <summary>
            /// The Complete box is locked (and drawn greyed out) until the student is Contacted and Photo ready and has an RFID card
            /// saved (the RFID tab); a ticked box always
            /// stays clickable so it can be cleared.
            /// </summary>
            private void UpdateCompleteCell(DataGridViewRow row, Entry e, ContactRecord c)
            {
                DataGridViewCell cell = row.Cells["Complete"];
                bool complete = c != null && c.Complete;
                bool locked = !complete && !_page.CanComplete(e);
                cell.ReadOnly = locked || e.Id.Length == 0;
                cell.ToolTipText = complete && c.CompleteAt.HasValue
                    ? Lang.F("Complete since {0}", AppDate.FormatWithTime(c.CompleteAt.Value)) + "\n" + CardStockForm.ReceivedText(c)
                    : locked ? Lang.F("Not yet: {0}", Missing(e)) : "";
            }

            /// <summary>Draws a locked, unticked Complete box greyed out, so it is clear it cannot be clicked yet.</summary>
            private void PaintLockedComplete(object sender, DataGridViewCellPaintingEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || _grid.Columns[e.ColumnIndex].Name != "Complete") return;
                DataGridViewCell cell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if (!cell.ReadOnly || true.Equals(e.Value)) return;
                e.PaintBackground(e.ClipBounds, true);
                Size box = CheckBoxRenderer.GetGlyphSize(e.Graphics, CheckBoxState.UncheckedDisabled);
                var at = new Point(e.CellBounds.X + (e.CellBounds.Width - box.Width) / 2, e.CellBounds.Y + (e.CellBounds.Height - box.Height) / 2);
                CheckBoxRenderer.DrawCheckBox(e.Graphics, at, CheckBoxState.UncheckedDisabled);
                e.Handled = true;
            }

            /// <summary>A click on a locked Complete box says what is still missing.</summary>
            private void CompleteLockedClick(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || _grid.Columns[e.ColumnIndex].Name != "Complete") return;
                var entry = _grid.Rows[e.RowIndex].Tag as Entry;
                if (entry == null || entry.Id.Length == 0 || _page.IsComplete(entry) || _page.CanComplete(entry)) return;
                SetStatus(MissingText(entry), Warning);
            }

            /// <summary>Why a student cannot be marked complete yet.</summary>
            private string MissingText(Entry e)
            {
                return Lang.F("{0} cannot be marked complete: {1}.", Describe(e), Missing(e));
            }

            /// <summary>What is still missing before Complete can be ticked: "not contacted yet, no RFID card saved yet".</summary>
            private string Missing(Entry e)
            {
                var parts = new List<string>();
                if (!_page.IsContacted(e)) parts.Add(Lang.T("not contacted yet"));
                if (!_page.IsPhotoReady(e)) parts.Add(Lang.T("photo not ready yet"));
                if (!HasRfid(e)) parts.Add(Lang.T("no RFID card saved yet"));
                return string.Join(", ", parts);
            }

            private static string Describe(Entry e)
            {
                string name = (e.Student.NameEn ?? "").Trim();
                if (name.Length == 0) name = (e.Student.NameKh ?? "").Trim();
                return name.Length == 0 ? e.Id : e.Id + " — " + name;
            }

            private List<Entry> SelectedEntries()
            {
                return _grid.Rows.Cast<DataGridViewRow>().Where(r => r.Selected)
                            .Select(r => r.Tag as Entry).Where(e => e != null).ToList();
            }

            // ===================== Checks and note =====================
            /// <summary>A click on a check box, or a note typed in the Note cell.</summary>
            private void GridValueChanged(object sender, DataGridViewCellEventArgs e)
            {
                if (_filling || e.RowIndex < 0) return;
                DataGridViewRow row = _grid.Rows[e.RowIndex];
                var entry = row.Tag as Entry;
                if (entry == null || entry.Id.Length == 0) return;
                string col = _grid.Columns[e.ColumnIndex].Name;
                if (IsCheckColumn(col))
                {
                    Flag flag = col == "Contacted" ? Flag.Contacted : col == "Complete" ? Flag.Complete : Flag.PhotoReady;
                    SetFlag(new List<Entry> { entry }, flag, true.Equals(row.Cells[col].Value));
                }
                else if (col == "Note")
                {
                    string note = (Convert.ToString(row.Cells["Note"].Value) ?? "").Trim();
                    if (_page.SaveNote(entry, note, this)) SetStatus(Lang.F("Note saved for {0}.", Describe(entry)), Success);
                }
            }

            /// <summary>Ticks or clears Contacted / Photo ready / Complete for the students, saves, and updates their rows.</summary>
            private void SetFlag(List<Entry> entries, Flag flag, bool on)
            {
                entries = entries.Where(e => e.Id.Length > 0).ToList();
                // A student whose photo is in the photo folder is always ready: nothing to tick or clear by hand.
                if (flag == Flag.PhotoReady && entries.Count > 0 && entries.All(e => e.HasPhoto))
                {
                    SetStatus(Lang.T("Their photo is already in the photo folder, so it is always ready."), TextMuted);
                    RefreshRows(entries);   // a click on a locked box never changes it, but keep the row right
                    return;
                }
                if (flag == Flag.PhotoReady) entries = entries.Where(e => !e.HasPhoto).ToList();
                if (entries.Count == 0) return;

                // Complete only for students who are already Contacted and Photo ready.
                int skipped = 0;
                if (flag == Flag.Complete && on)
                {
                    List<Entry> blocked = entries.Where(e => !_page.CanComplete(e)).ToList();
                    if (blocked.Count == entries.Count)
                    {
                        RefreshRows(entries);
                        SetStatus(entries.Count == 1 ? MissingText(entries[0])
                            : Lang.T("Tick Contacted and Photo ready and save the RFID card first: then the students can be marked complete."),
                            Warning);
                        return;
                    }
                    skipped = blocked.Count;
                    entries = entries.Except(blocked).ToList();
                }

                // Complete: ask what the students received (card, lanyard, holder from Card Stock); Cancel ticks nothing.
                string received = null;
                if (flag == Flag.Complete && on)
                {
                    List<Entry> newly = entries.Where(e => !_page.IsComplete(e)).ToList();
                    if (newly.Count > 0)
                    {
                        string whoNew = newly.Count == 1 ? Describe(newly[0]) : Lang.F("{0} students", newly.Count.ToString("N0"));
                        List<StockItem> items = CardReceivedPrompt.Ask(this, whoNew, newly.Count, _page._contacts.Values);
                        if (items == null)
                        {
                            RefreshRows(entries);   // the box goes back to unticked
                            SetStatus(Lang.T("Not marked complete: cancelled."), TextMuted);
                            return;
                        }
                        received = CardStock.ReceivedCode(items);
                    }
                }

                int wasComplete = entries.Count(_page.IsComplete);
                bool saved = _page.ApplyFlag(entries, flag, on, this, received);
                RefreshRows(entries);   // also puts a box back when the file could not be saved
                if (!saved) return;
                int cleared = flag == Flag.Complete ? 0 : wasComplete - entries.Count(_page.IsComplete);
                string who = entries.Count == 1 ? Describe(entries[0]) : Lang.F("{0} students", entries.Count.ToString("N0"));
                string done = flag == Flag.Contacted
                    ? (on ? Lang.F("Marked {0} as contacted.", who) : Lang.F("Marked {0} as not contacted.", who))
                    : flag == Flag.Complete
                    ? (on ? Lang.F("Marked {0} as complete.", who) : Lang.F("Marked {0} as not complete.", who))
                    : (on ? Lang.F("Marked the photo of {0} as ready.", who) : Lang.F("Marked the photo of {0} as not ready.", who));
                if (skipped > 0)
                    done += "  " + Lang.F("{0} skipped: not contacted, photo not ready or no RFID card yet.", skipped.ToString("N0"));
                if (cleared > 0)
                    done += "  " + Lang.F("Complete cleared for {0}.", cleared.ToString("N0"));
                bool low = false;
                if (flag == Flag.Complete || cleared > 0) done += StockLeft(out low);
                SetStatus(done, skipped > 0 || low ? Warning : Success);
            }

            /// <summary>
            /// "  Stock left: …" after a Complete check changed (each student takes what was chosen in the Card Received popup,
            /// see Report → Card Stock); "" when no stock was entered yet or the stock list cannot be read.
            /// </summary>
            private string StockLeft(out bool low)
            {
                low = false;
                List<StockEntry> ledger;
                try { ledger = CardStock.Load(); }
                catch (Exception ex) when (IsFileError(ex)) { return ""; }
                if (ledger.Count == 0) return "";
                StockSummary s = CardStock.Summarize(ledger, _page._contacts.Values);
                low = s.Lanyards < 0 || s.Holders < 0 || s.BackPrinted < 0;
                return "  " + Lang.F("Stock left: {0} lanyard(s), {1} holder(s), {2} back-printed card(s).",
                    s.Lanyards.ToString("N0"), s.Holders.ToString("N0"), s.BackPrinted.ToString("N0"));
            }

            /// <summary>
            /// The page read the RFID file again (a card was saved): every row's Complete box locks or unlocks by the new card
            /// numbers, and the row being looked at stays selected.
            /// </summary>
            internal void RfidsChanged()
            {
                RefreshRows(_grid.Rows.Cast<DataGridViewRow>().Select(r => r.Tag as Entry).Where(e => e != null).ToList());
                SetStatus(Lang.T("The RFID file changed: the RFID cards are read again."), TextMuted);
            }

            /// <summary>Shows the saved checks of these students. A row that no longer matches a filter stays until the list is shown again.</summary>
            private void RefreshRows(List<Entry> entries)
            {
                var set = new HashSet<Entry>(entries);
                _filling = true;
                try
                {
                    foreach (DataGridViewRow row in _grid.Rows)
                    {
                        var e = row.Tag as Entry;
                        if (e == null || !set.Contains(e)) continue;
                        ContactRecord c = _page.ContactOf(e);
                        row.Cells["Contacted"].Value = c != null && c.Contacted;
                        row.Cells["ContactedAt"].Value = ContactedText(c);
                        row.Cells["PhotoReady"].Value = _page.IsPhotoReady(e);
                        row.Cells["PhotoReady"].ToolTipText = PhotoReadyTip(e, c);
                        row.Cells["Complete"].Value = c != null && c.Complete;
                        UpdateCompleteCell(row, e, c);
                    }
                }
                finally { _filling = false; }
                _grid.Invalidate();
            }

            /// <summary>
            /// Space ticks / clears Contacted, Ctrl+Space Photo ready, Shift+Space Complete, for every selected row (cleared when all are ticked).
            /// </summary>
            private void GridKeyDown(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Space || (e.Modifiers != Keys.None && e.Modifiers != Keys.Control && e.Modifiers != Keys.Shift)) return;
                List<Entry> list = SelectedEntries().Where(x => x.Id.Length > 0).ToList();
                if (list.Count == 0) return;
                e.Handled = e.SuppressKeyPress = true;
                if (e.Modifiers == Keys.Shift) SetFlag(list, Flag.Complete, !list.All(_page.IsComplete));
                else if (e.Modifiers == Keys.Control)
                {
                    List<Entry> manual = list.Where(x => !x.HasPhoto).ToList();   // a photo in the folder is always ready
                    SetFlag(manual.Count > 0 ? manual : list, Flag.PhotoReady, !manual.All(_page.IsPhotoReady));
                }
                else SetFlag(list, Flag.Contacted, !list.All(_page.IsContacted));
            }

            /// <summary>Double-click: the Note cell is edited, a check box is left to its own click, any other cell is copied.</summary>
            private void GridDoubleClick(object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string col = _grid.Columns[e.ColumnIndex].Name;
                if (col == "Note") EditNote();
                else if (!IsCheckColumn(col)) CopyCell(e.RowIndex, e.ColumnIndex);
            }

            private void EditNote()
            {
                DataGridViewRow row = _grid.CurrentRow;
                if (row == null || row.Cells["Note"].ReadOnly) return;
                _grid.CurrentCell = row.Cells["Note"];
                _grid.BeginEdit(true);
            }

            private ContextMenuStrip BuildRowMenu()
            {
                // The app's menu font and light / dark colours, like the Card Designer's menus.
                ContextMenuStrip menu = ThemedMenu.Create();
                menu.Items.Add(_gatedCopyItems[CopyField.Phone] = ThemedMenu.Item(Lang.T("Copy Phone"), () => Copy(CopyField.Phone, true)));
                menu.Items.Add(_gatedCopyItems[CopyField.NameEn] = ThemedMenu.Item(Lang.T("Copy Name (English)"), () => Copy(CopyField.NameEn, true)));
                menu.Items.Add(_gatedCopyItems[CopyField.Id] = ThemedMenu.Item(Lang.T("Copy NPIC-ID"), () => Copy(CopyField.Id, true)));
                menu.Items.Add(_gatedCopyItems[CopyField.All] = ThemedMenu.Item(Lang.T("Copy Phone · Name · ID"), () => Copy(CopyField.All, true)));
                menu.Items.Add(_gatedCopyItems[CopyField.Info] = ThemedMenu.Item(Lang.T("Copy Student Info"), () => Copy(CopyField.Info, true)));
                menu.Items.Add(_gatedCopyItems[CopyField.Full] =
                    ThemedMenu.Item(Lang.T("Copy Full Info") + "\tCtrl+Shift+C", () => Copy(CopyField.Full, true)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Contacted") + "\tSpace", () => SetFlag(SelectedEntries(), Flag.Contacted, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Not Contacted"), () => SetFlag(SelectedEntries(), Flag.Contacted, false)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark Photo Ready") + "\tCtrl+Space", () => SetFlag(SelectedEntries(), Flag.PhotoReady, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark Photo Not Ready"), () => SetFlag(SelectedEntries(), Flag.PhotoReady, false)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Complete") + "\tShift+Space", () => SetFlag(SelectedEntries(), Flag.Complete, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Not Complete"), () => SetFlag(SelectedEntries(), Flag.Complete, false)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Edit Note") + "\tF2", EditNote));
                menu.Opening += (s, e) =>
                {
                    e.Cancel = _grid.SelectedRows.Count == 0;
                    ApplyCopyPermissions();   // the page stays open: checked each time
                };
                // Right-click on a row that is not selected selects just that row, so the menu acts on what was clicked.
                _grid.CellMouseDown += (s, e) =>
                {
                    if (e.Button != MouseButtons.Right || e.RowIndex < 0 || _grid.Rows[e.RowIndex].Selected) return;
                    _grid.ClearSelection();
                    _grid.Rows[e.RowIndex].Selected = true;
                    _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
                };
                return menu;
            }

            // ===================== Copy =====================
            private void AddCopyButton(FlowLayoutPanel bar, ToolTip tip, string text, CopyField field, string tipText)
            {
                Button b = ModalUi.ToolButton(text, (s, e) => Copy(field, false));
                tip.SetTip(b, tipText + " — " + Lang.T("the selected rows when more than one is selected, otherwise every student shown"));
                bar.Controls.Add(b);
                _copyButtons.Add(b);
                if (CopyPermissions.ContainsKey(field)) _gatedCopyButtons[field] = b;
            }

            /// <summary>
            /// Shows the copy buttons and right-click items the signed-in user may use (Copy Phone, Copy Name, Copy NPIC-ID, Copy
            /// Student Info, Copy Full Info), and lets Ctrl+C copy the table (which has the Phone, Name (English) and NPIC-ID
            /// columns) only with all three (<see cref="TableCopy"/>). The page stays open beside the main window, so this runs
            /// again when the list or the menu is shown.
            /// </summary>
            private void ApplyCopyPermissions()
            {
                if (_grid != null)
                    _grid.ClipboardCopyMode = TableCopy.All(Session.Can)
                        ? DataGridViewClipboardCopyMode.EnableWithAutoHeaderText
                        : DataGridViewClipboardCopyMode.Disable;
                foreach (KeyValuePair<CopyField, Permission[]> g in CopyPermissions)
                {
                    bool can = g.Value.All(Session.Can);
                    Button b;
                    if (_gatedCopyButtons.TryGetValue(g.Key, out b)) b.Visible = can;
                    ToolStripMenuItem item;
                    if (_gatedCopyItems.TryGetValue(g.Key, out item)) item.Available = can;
                }
            }

            /// <summary>The rows to copy: the selected ones when more than one is (or when <paramref name="selectedOnly"/>), else every row shown.</summary>
            private List<Entry> CopyRows(bool selectedOnly)
            {
                IEnumerable<DataGridViewRow> rows = _grid.Rows.Cast<DataGridViewRow>();
                if (selectedOnly || _grid.SelectedRows.Count > 1) rows = rows.Where(r => r.Selected);
                return rows.Select(r => r.Tag as Entry).Where(e => e != null).ToList();
            }

            private void UpdateCopyScope()
            {
                int rows = _grid.Rows.Count, selected = _grid.SelectedRows.Count;
                foreach (Button b in _copyButtons) b.Enabled = rows > 0;
                ApplyCopyPermissions();
                _lblCopyScope.Text = rows == 0 ? ""
                    : selected > 1 ? Lang.F("the {0} selected", selected.ToString("N0"))
                    : Lang.F("all {0} shown", rows.ToString("N0"));
            }

            private void Copy(CopyField field, bool selectedOnly)
            {
                // Student info and Full info need a permission of their own. Checked here too (Ctrl+Shift+C, and the page stays
                // open while the administrator may take the permission away).
                Permission[] needed;
                if (CopyPermissions.TryGetValue(field, out needed) && !needed.All(p => PermissionPrompt.Allow(this, p)))   // MainForm.Roles.cs
                {
                    ApplyCopyPermissions();
                    return;
                }
                List<Entry> list = CopyRows(selectedOnly);
                if (list.Count == 0) return;

                List<string> lines;
                string what;
                int skipped = 0;
                switch (field)
                {
                    case CopyField.Phone:
                        lines = list.Select(e => e.Phone).Where(p => p.Length > 0).ToList();
                        skipped = list.Count - lines.Count;
                        what = Lang.F("{0} phone number(s)", lines.Count.ToString("N0"));
                        break;
                    case CopyField.NameEn:
                        lines = list.Select(e => (e.Student.NameEn ?? "").Trim()).Where(v => v.Length > 0).ToList();
                        skipped = list.Count - lines.Count;
                        what = Lang.F("{0} English name(s)", lines.Count.ToString("N0"));
                        break;
                    case CopyField.Id:
                        lines = list.Select(e => e.Id).Where(v => v.Length > 0).ToList();
                        skipped = list.Count - lines.Count;
                        what = Lang.F("{0} NPIC-ID(s)", lines.Count.ToString("N0"));
                        break;
                    default:
                        // Phone, Name (English) and NPIC-ID each on its own line (blank values left out); a blank line between students.
                        lines = list.Select(e => string.Join(Environment.NewLine,
                                        new[] { Cell(e.Phone), Cell(e.Student.NameEn), Cell(e.Student.StudentId) }.Where(v => v.Length > 0)))
                                    .Where(block => block.Length > 0).ToList();
                        what = Lang.F("{0} student(s): Phone, Name (English), NPIC-ID", lines.Count.ToString("N0"));
                        break;
                    case CopyField.Info:
                        lines = list.Select(StudentInfo).Where(block => block.Length > 0).ToList();
                        what = Lang.F("the student info of {0} student(s)", lines.Count.ToString("N0"));
                        break;
                    case CopyField.Full:
                        lines = list.Select(FullInfo).Where(block => block.Length > 0).ToList();
                        what = Lang.F("the full information of {0} student(s)", lines.Count.ToString("N0"));
                        break;
                }
                string separator = field == CopyField.All || field == CopyField.Info || field == CopyField.Full ? Environment.NewLine + Environment.NewLine : Environment.NewLine;

                if (lines.Count == 0)
                {
                    SetStatus(field == CopyField.Phone
                        ? Lang.T("Nothing copied: none of these students has a phone number (is there a Phone column in the Excel file?)")
                        : Lang.T("Nothing copied: the column is blank for these students."), Warning);
                    return;
                }
                if (SetClipboard(string.Join(separator, lines)))
                {
                    string text = Lang.F("Copied {0} to the clipboard.", what);
                    if (skipped > 0) text += "  " + Lang.F("{0} without a value skipped.", skipped.ToString("N0"));
                    SetStatus(text, Success);
                }
            }

            /// <summary>
            /// The student's details for a Telegram message, with Khmer labels whatever the language of the window (blank values
            /// left out). Telegram turns **…** into bold and `…` into monospace when the message is sent; a monospace value is
            /// copied with one tap in Telegram, so the NPIC-ID is in it. The phone is not (monospace is never a link): it is
            /// written +855… without spaces (<see cref="TelegramPhones"/>), which Telegram makes a link to call or open the chat.
            /// The values line up in a column: each label is followed by its own number of spaces (Khmer letters are not all as
            /// wide, so the count is set per label):
            /// <code>
            /// **អត្តលេខ:**            `NPIC25734`
            /// **ឈ្មោះ (ខ្មែរ):**         សាវី ស្រីណា
            /// **ឈ្មោះ (ឡាតាំង):**   SAVI SREYNA
            /// **ភេទ:**                    ស្រី
            /// **ថ្ងៃខែឆ្នាំកំណើត:**   25-Feb-2010
            /// **ទូរស័ព្ទ:**                 +85593212442
            /// **មហាវិទ្យាល័យ:**      សំណង់ និងស្ថាបត្យកម្ម
            /// **កម្រិត:**                 បរិញ្ញាបត្របច្ចេកទេស
            /// **ជំនាន់:**                 22
            /// </code>
            /// </summary>
            private static string StudentInfo(Entry e)
            {
                Student s = e.Student;
                var lines = new List<string>();
                Action<string, int, string, bool> add = (label, spaces, value, mono) =>
                {
                    value = TelegramText(value);
                    if (value.Length == 0) return;
                    lines.Add("**" + label + ":**" + new string(' ', spaces) + (mono ? "`" + value + "`" : value));
                };
                add("អត្តលេខ", 15, s.StudentId, true);
                add("ឈ្មោះ (ខ្មែរ)", 9, s.NameKh, false);
                add("ឈ្មោះ (ឡាតាំង)", 3, s.NameEn, false);
                add("ភេទ", 21, Rendering.KhmerText.Gender(s.Gender), false);   // M / Female → ប្រុស / ស្រី
                add("ថ្ងៃខែឆ្នាំកំណើត", 6, s.DateOfBirth, false);
                add("ទូរស័ព្ទ", 17, TelegramPhones(e.Phone), false);
                add("មហាវិទ្យាល័យ", 7, s.Faculty, false);
                add("កម្រិត", 18, s.Level, false);
                add("ជំនាន់", 18, s.Generation, false);
                return string.Join(Environment.NewLine, lines);
            }

            /// <summary>
            /// A value on one line without the marks Telegram reads as formatting (` * _ ~ |), so a stray one in an Excel cell
            /// cannot turn the rest of the message bold or monospace.
            /// </summary>
            private static string TelegramText(string value)
            {
                string text = Cell(value);
                foreach (char mark in "`*_~|") text = text.Replace(mark, ' ');
                return string.Join(" ", text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            }

            /// <summary>
            /// The phone numbers (already in <see cref="FormatPhones"/> style, "093 212 442 / 012 345 678") in the international
            /// form Telegram turns into a link: "+85593212442 / +85512345678". A number that is not a Cambodian 0XX… number is
            /// kept as it is.
            /// </summary>
            private static string TelegramPhones(string phones)
            {
                string[] parts = (phones ?? "").Split(new[] { " / " }, StringSplitOptions.RemoveEmptyEntries);
                return string.Join(" / ", parts.Select(p =>
                {
                    string digits = new string(p.Where(char.IsDigit).ToArray());
                    bool local = digits.StartsWith("0", StringComparison.Ordinal) && !digits.StartsWith("00", StringComparison.Ordinal) &&
                                 (digits.Length == 9 || digits.Length == 10) && p.All(ch => char.IsDigit(ch) || ch == ' ');
                    return local ? "+855" + digits.Substring(1) : p.Trim();
                }));
            }

            /// <summary>
            /// Everything known about a student, one "Name: value" per line (blank values left out): the card columns, the phone,
            /// every other column of the Excel file, the RFID card, the photo, the Contacted / Photo ready / Complete checks, the note
            /// and the file.
            /// </summary>
            private string FullInfo(Entry e)
            {
                Student s = e.Student;
                ContactRecord c = _page.ContactOf(e);
                var lines = new List<string>();
                Action<string, string> add = (label, value) =>
                {
                    value = Cell(value);
                    if (value.Length > 0) lines.Add(Lang.T(label) + ": " + value);
                };
                add("NPIC-ID", s.StudentId);
                add("Name (Khmer)", s.NameKh);
                add("Name (English)", s.NameEn);
                add("Gender", s.Gender);
                add("Date of birth", s.DateOfBirth);
                add("Phone", e.Phone);
                add("Faculty", s.Faculty);
                add("Degree", s.Level);
                add("Generation", s.Generation);
                add("Start date", s.StartDate);
                add("Valid until", s.ValidUntil);
                add("Fee status", s.Column(StudentColumns.FeeStatus));

                // The other columns of the Excel file (Address, Parent phone…), under their own header.
                string phoneColumn = PhoneColumnOf(e);
                foreach (KeyValuePair<string, string> col in s.Columns)
                {
                    if (StudentColumns.IsStandard(col.Key)) continue;   // shown above
                    if (phoneColumn != null && string.Equals(col.Key, phoneColumn, StringComparison.OrdinalIgnoreCase)) continue;
                    string value = Cell(col.Value);
                    if (value.Length > 0) lines.Add(Cell(col.Key) + ": " + value);
                }

                add("RFID card", e.Rfid);
                lines.Add(Lang.T("Photo") + ": " + (e.HasPhoto ? Lang.T("Has photo") : Lang.T("No photo")));
                lines.Add(Lang.T("Contacted") + ": " + (c != null && c.Contacted
                    ? Lang.T("Yes") + (c.ContactedAt.HasValue ? " (" + AppDate.FormatWithTime(c.ContactedAt.Value) + ")" : "")
                    : Lang.T("No")));
                lines.Add(Lang.T("Photo ready") + ": " + (_page.IsPhotoReady(e) ? Lang.T("Yes") : Lang.T("No")));
                if (c != null && c.Complete)
                {
                    lines.Add(Lang.T("Complete") + ": " + Lang.T("Yes") +
                              (c.CompleteAt.HasValue ? " (" + AppDate.FormatWithTime(c.CompleteAt.Value) + ")" : ""));
                    lines.Add(CardStockForm.ReceivedText(c));
                }
                else lines.Add(Lang.T("Complete") + ": " + Lang.T("No"));
                add("Note", c == null ? null : c.Note);
                add("File", e.File);
                return string.Join(Environment.NewLine, lines);
            }

            /// <summary>The header of the phone column of the student's file (already copied as Phone), or null.</summary>
            private string PhoneColumnOf(Entry e)
            {
                if (!_group.IsTotal) return _group.PhoneColumn;
                Group g = _page._groups.FirstOrDefault(x => !x.IsTotal && string.Equals(x.Name, e.File, StringComparison.OrdinalIgnoreCase));
                return g == null ? null : g.PhoneColumn;
            }

            /// <summary>Double-click a cell: copies just that value.</summary>
            private void CopyCell(int rowIndex, int columnIndex)
            {
                string value = (Convert.ToString(_grid.Rows[rowIndex].Cells[columnIndex].Value) ?? "").Trim();
                if (value.Length == 0) return;
                if (SetClipboard(value)) SetStatus(Lang.F("Copied {0} to the clipboard.", "“" + value + "”"), Success);
            }

            private bool SetClipboard(string text)
            {
                try
                {
                    Clipboard.SetText(text);
                    return true;
                }
                catch (ExternalException ex)
                {
                    AppDialog.Show(this, Lang.F("Could not copy to the clipboard:\n\n{0}", ex.Message), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            /// <summary>A value on one line: tabs and line breaks inside it become spaces.</summary>
            private static string Cell(string value)
            {
                return (value ?? "").Trim().Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            }
        }
    }
}
