using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    internal sealed partial class StudentGroupsForm
    {
        /// <summary>
        /// The students of one file (or All files) in a popup of their own, opened from Student Groups by File, without the dimmed
        /// overlay. The Copy buttons put the Phone, the Name (English), the NPIC-ID, or all three on the clipboard: the
        /// selected rows when more than one is selected, otherwise every student shown (narrowed by the search and filters).
        /// Contacted and Photo ready are ticked here, and a note written; they are saved by the page that opened it.
        /// </summary>
        private sealed class StudentListForm : ModalForm
        {
            /// <summary>What a Copy button copies.</summary>
            private enum CopyField { Phone, NameEn, Id, All }

            private readonly StudentGroupsForm _page;   // owns the data and saves the checks and notes
            private readonly Group _group;

            private readonly TextBox _txtSearch;
            private readonly ComboBox _cboShow;      // 0 = all, 1 = with photo, 2 = without photo, 3 = photo ready, 4 = photo not ready
            private readonly ComboBox _cboContact;   // 0 = everyone, 1 = not contacted, 2 = contacted
            private readonly DataGridView _grid;
            private readonly Label _lblCount, _lblCopyScope, _lblEmpty, _lblStatus;
            private readonly List<Button> _copyButtons = new List<Button>();
            private bool _filling;

            public StudentListForm(StudentGroupsForm page, Group group)
            {
                _page = page;
                _group = group;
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
                _txtSearch = new TextBox { Width = 260, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 5, 14, 0) };
                _txtSearch.HandleCreated += (s, e) => Lang.SetCueBanner(_txtSearch, "Search ID, name or phone…  (Ctrl+F)");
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

                var toolbar = ModalUi.Toolbar();
                toolbar.Controls.Add(_txtSearch);
                toolbar.Controls.Add(new Label { Text = "Show", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 8, 0, 0) });
                toolbar.Controls.Add(_cboShow);
                toolbar.Controls.Add(new Label { Text = "Contact", AutoSize = true, ForeColor = TextMuted, Margin = new Padding(0, 8, 0, 0) });
                toolbar.Controls.Add(_cboContact);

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
                // Only the Contacted / Photo ready checks and the Note can be changed; a click on a check box ticks it at once.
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
                SetStatus(Lang.T("Space ticks Contacted, Ctrl+Space Photo ready, F2 writes a note. Right-click for more."), TextMuted);
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                FitHeaders(_grid);
                _grid.Focus();
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                switch (keyData)
                {
                    case Keys.Control | Keys.F: _txtSearch.Focus(); _txtSearch.SelectAll(); return true;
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
                    c.ReadOnly = c.Name != "Contacted" && c.Name != "PhotoReady" && c.Name != "Note";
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
                        int i = _grid.Rows.Add(++n, c != null && c.Contacted, _page.IsPhotoReady(e), e.Phone, s.NameEn, s.StudentId,
                            c == null ? "" : c.Note, ContactedText(c), s.NameKh, s.Gender, s.Faculty, s.Level, s.Generation,
                            e.HasPhoto ? yes : no, e.File);
                        DataGridViewRow row = _grid.Rows[i];
                        row.Tag = e;
                        row.Cells["PhotoReady"].ToolTipText = PhotoReadyTip(e, c);
                        // The photo is in the photo folder: ready, and the box cannot be cleared.
                        if (e.HasPhoto) row.Cells["PhotoReady"].ReadOnly = true;
                        if (e.Id.Length == 0)
                        {
                            // Checks and notes are kept by NPIC-ID: a row without one cannot be ticked.
                            row.Cells["Contacted"].ReadOnly = row.Cells["PhotoReady"].ReadOnly = row.Cells["Note"].ReadOnly = true;
                            row.Cells["Contacted"].ToolTipText = row.Cells["PhotoReady"].ToolTipText =
                                Lang.T("No NPIC-ID: the contact cannot be saved");
                        }
                    }
                }
                finally { _filling = false; }
                _grid.ClearSelection();
                _grid.ResumeLayout();

                string show = _cboShow.SelectedIndex > 0 ? "  ·  " + Lang.T((string)_cboShow.SelectedItem) : "";
                string contact = _cboContact.SelectedIndex > 0 ? "  ·  " + Lang.T((string)_cboContact.SelectedItem) : "";
                _lblCount.Text = Lang.F("{0} of {1} student(s)", list.Count.ToString("N0"), _group.Students.Count.ToString("N0")) + show + contact;
                _lblEmpty.Visible = list.Count == 0;
                _lblEmpty.Text = EmptyText();
                UpdateCopyScope();
            }

            private string EmptyText()
            {
                if (_group.Students.Count == 0) return Lang.T("No students in this file yet.");
                if (_txtSearch.TextLength > 0) return Lang.T("No students match the search or the “Show” filter.");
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
                else if ((col == "NameEn" || col == "Id") && _page.IsContacted(entry)) e.CellStyle.ForeColor = Success;
            }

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
                if (col == "Contacted" || col == "PhotoReady")
                {
                    SetFlag(new List<Entry> { entry }, col == "Contacted" ? Flag.Contacted : Flag.PhotoReady, true.Equals(row.Cells[col].Value));
                }
                else if (col == "Note")
                {
                    string note = (Convert.ToString(row.Cells["Note"].Value) ?? "").Trim();
                    if (_page.SaveNote(entry, note, this)) SetStatus(Lang.F("Note saved for {0}.", Describe(entry)), Success);
                }
            }

            /// <summary>Ticks or clears Contacted / Photo ready for the students, saves, and updates their rows.</summary>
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

                bool saved = _page.ApplyFlag(entries, flag, on, this);
                RefreshRows(entries);   // also puts a box back when the file could not be saved
                if (!saved) return;
                string who = entries.Count == 1 ? Describe(entries[0]) : Lang.F("{0} students", entries.Count.ToString("N0"));
                string done = flag == Flag.Contacted
                    ? (on ? Lang.F("Marked {0} as contacted.", who) : Lang.F("Marked {0} as not contacted.", who))
                    : (on ? Lang.F("Marked the photo of {0} as ready.", who) : Lang.F("Marked the photo of {0} as not ready.", who));
                SetStatus(done, Success);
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
                    }
                }
                finally { _filling = false; }
                _grid.Invalidate();
            }

            /// <summary>Space ticks / clears Contacted, Ctrl+Space Photo ready, for every selected row (cleared when all are ticked).</summary>
            private void GridKeyDown(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Space || (e.Modifiers != Keys.None && e.Modifiers != Keys.Control)) return;
                List<Entry> list = SelectedEntries().Where(x => x.Id.Length > 0).ToList();
                if (list.Count == 0) return;
                e.Handled = e.SuppressKeyPress = true;
                if (e.Modifiers == Keys.Control)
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
                else if (col != "Contacted" && col != "PhotoReady") CopyCell(e.RowIndex, e.ColumnIndex);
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
                menu.Items.Add(ThemedMenu.Item(Lang.T("Copy Phone"), () => Copy(CopyField.Phone, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Copy Name (English)"), () => Copy(CopyField.NameEn, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Copy NPIC-ID"), () => Copy(CopyField.Id, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Copy Phone · Name · ID"), () => Copy(CopyField.All, true)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Contacted") + "\tSpace", () => SetFlag(SelectedEntries(), Flag.Contacted, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark as Not Contacted"), () => SetFlag(SelectedEntries(), Flag.Contacted, false)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark Photo Ready") + "\tCtrl+Space", () => SetFlag(SelectedEntries(), Flag.PhotoReady, true)));
                menu.Items.Add(ThemedMenu.Item(Lang.T("Mark Photo Not Ready"), () => SetFlag(SelectedEntries(), Flag.PhotoReady, false)));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(ThemedMenu.Item(Lang.T("Edit Note") + "\tF2", EditNote));
                menu.Opening += (s, e) => e.Cancel = _grid.SelectedRows.Count == 0;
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
                _lblCopyScope.Text = rows == 0 ? ""
                    : selected > 1 ? Lang.F("the {0} selected", selected.ToString("N0"))
                    : Lang.F("all {0} shown", rows.ToString("N0"));
            }

            private void Copy(CopyField field, bool selectedOnly)
            {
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
                }
                string separator = field == CopyField.All ? Environment.NewLine + Environment.NewLine : Environment.NewLine;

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
