using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// PDF Designer › Data ▾ › SQL filter…: write a SQL condition (WHERE … ORDER BY …) that chooses and sorts the records
    /// the fields are filled from (<see cref="StudentSqlFilter"/>). The column list and the examples come from the data;
    /// double-click one to put it in the text. The number of matching records is checked while typing.
    /// </summary>
    internal sealed class PdfSqlFilterForm : ModalForm
    {
        private readonly IList<Student> _source;
        private readonly IList<SqlFilterColumn> _computed;
        private readonly SqlEditorBox _txtSql;   // colours keywords, columns, values… while typing
        private readonly ListBox _lstColumns, _lstExamples, _lstScripts;
        private readonly Button _btnSave, _btnRename, _btnDelete;
        private List<SqlScript> _scripts = new List<SqlScript>();   // the scripts _lstScripts shows, in its order
        private string _scriptName;                                  // the script being edited (last used or saved): Save updates it
        private string _savedSql;                                    // that script's SQL as saved, to see whether the editor changed it
        private readonly string _openedSql;                          // the SQL the window opened with (not "new" SQL to save)
        private readonly Label _lblEditing;                          // "Editing: <script>" above the SQL
        private readonly ToolTip _tip = new ToolTip();
        private readonly Label _lblResult;
        private readonly CheckBox _chkByScan;                        // "Filter by phone scan" (main window's filter only, else null)
        private readonly List<SqlFilterColumnInfo> _columns;
        private readonly List<string> _examples;
        private readonly Timer _checkTimer = new Timer { Interval = 350 };

        /// <summary>What the filter is for: the PDF Designer's data, the main window's SQL Data Filter, or an export.</summary>
        private enum Mode { Pdf, Global, Export }

        private PdfSqlFilterForm(string initial, IList<Student> source, IList<SqlFilterColumn> computed, Mode mode)
        {
            bool global = mode == Mode.Global, export = mode == Mode.Export;
            _source = source;
            _computed = computed;
            _openedSql = initial ?? "";
            _columns = StudentSqlFilter.DescribeColumns(source, computed);
            _examples = Examples(_columns, export);

            Text = global ? "SQL Data Filter" : export ? "Filter the export" : "SQL filter";
            Subtitle = global ? "Choose and sort the students the whole app works with: WHERE … ORDER BY …"
                     : export ? "Choose and sort the students to export with SQL: WHERE … ORDER BY …"
                              : "Choose and sort the records with SQL: WHERE … ORDER BY …";
            Glyph = Theme.IcoDatabase;
            DimOwner = mode != Mode.Pdf;  // the designer behind already dims the main window
            Size = new Size(920, 600);
            MinimumSize = new Size(700, 460);
            Font = new Font(CardFonts.UI, 9.75f);

            // ---- Left: the SQL, a hint and the result ----
            var lblSql = new Label
            {
                AutoSize = true, Text = "Condition (the part after WHERE), then ORDER BY to sort", ForeColor = Theme.TextSoft,
                Margin = new Padding(0, 0, 0, 4)
            };
            _txtSql = new SqlEditorBox
            {
                Dock = DockStyle.Fill, Font = new Font("Consolas", 11f), BorderStyle = BorderStyle.FixedSingle, Text = initial ?? "",
                Margin = new Padding(0, 0, 0, 6), Columns = _columns   // Ctrl+Space suggests them
            };
            // Columns of this data (and their other names: StudentId finds NPIC-ID) are coloured as columns
            var known = new HashSet<string>(_columns.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
            _txtSql.IsColumn = name =>
            {
                if (known.Contains(name)) return true;
                string column = StudentColumns.Find(name);
                return column != null && known.Contains(column);
            };
            _txtSql.TextChanged += (s, e) =>
            {
                _checkTimer.Stop();
                _checkTimer.Start();
                UpdateEditing();
            };
            _lblEditing = Lang.Keep(new Label   // the script's name is the user's own text: translated in UpdateEditing
            {
                AutoSize = true, MaximumSize = new Size(540, 0), UseMnemonic = false, Font = new Font(CardFonts.UI, 9.75f, FontStyle.Bold),
                ForeColor = Theme.Accent, Margin = new Padding(0, 0, 0, 6)
            });
            _txtSql.KeyDown += OnSqlKeyDown;
            var hint = new Label
            {
                AutoSize = true, MaximumSize = new Size(540, 0), ForeColor = Theme.TextMuted, Font = new Font(CardFonts.UI, 8.5f),
                Margin = new Padding(0, 0, 0, 6),
                Text = global
                    ? "Text in 'quotes', dates as '2005-01-31', names with - or spaces in [brackets]. " +
                      "Use = <> < > <= >= AND OR NOT, IN ('a', 'b'), BETWEEN 1 AND 5, IS NULL (empty), " +
                      "LIKE 'A%' (starts with A), '%A' (ends with A), '%A%' (contains A). " +
                      "A whole SELECT * FROM students WHERE … ORDER BY … works too (TOP n or LIMIT n keeps the first n). " +
                      "It runs on the loaded student list: nothing is sent to a database. Search, Gallery, previews, PDF, " +
                      "RFID and the phone app then see only these students, also for the next list loaded, until it is turned off. " +
                      "Ctrl+Enter applies."
                    : export
                    ? "Text in 'quotes', dates as '2005-01-31', names with - or spaces in [brackets]. " +
                      "Use = <> < > <= >= AND OR NOT, IN ('a', 'b'), BETWEEN 1 AND 5, IS NULL (empty), " +
                      "LIKE 'A%' (starts with A), '%A' (ends with A), '%A%' (contains A). " +
                      "RFID IS NOT NULL keeps the students with a card number in the RFID file, RFID IS NULL the ones without. " +
                      "It runs on the students shown: nothing is sent to a database. Leave it empty, or click Export All, " +
                      "to export every student shown. Ctrl+Enter exports."
                    : "Text in 'quotes', dates as '2005-01-31', names with - or spaces in [brackets]. " +
                      "Use = <> < > <= >= AND OR NOT, IN ('a', 'b'), BETWEEN 1 AND 5, IS NULL (empty), " +
                      "LIKE 'A%' (starts with A), '%A' (ends with A), '%A%' (contains A). " +
                      "A whole SELECT * FROM students WHERE … ORDER BY … works too (TOP n or LIMIT n keeps the first n). " +
                      "It runs on the data of this window: nothing is sent to a database. Ctrl+Enter applies."
            };
            _lblResult = new Label { AutoSize = true, MaximumSize = new Size(540, 0), Margin = new Padding(0, 0, 0, 0), ForeColor = Theme.TextMuted };

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(0, 0, 16, 0) };
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(_lblEditing, 0, 0);
            left.Controls.Add(lblSql, 0, 1);
            left.Controls.Add(_txtSql, 0, 2);
            left.Controls.Add(hint, 0, 3);
            left.Controls.Add(_lblResult, 0, 4);
            if (global)
            {
                _chkByScan = new CheckBox
                {
                    Text = "Filter by phone scan (NPIC-ID)", AutoSize = true, ForeColor = Theme.TextMain, Margin = new Padding(0, 8, 0, 0)
                };
                _tip.SetTip(_chkByScan, "Ticked: a card scanned in the phone app (Scan › Find on PC) shows only that student in the whole app. " +
                                        "Not ticked: the scan opens the Student Dashboard and changes no list.");
                left.RowCount = 6;
                left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                left.Controls.Add(_chkByScan, 0, 5);
            }

            // ---- Right: columns and examples ----
            _lstColumns = MakeList();
            foreach (SqlFilterColumnInfo c in _columns) _lstColumns.Items.Add(ColumnText(c));
            _lstColumns.DoubleClick += (s, e) => InsertColumn();
            _lstColumns.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { InsertColumn(); e.SuppressKeyPress = true; } };
            _lstExamples = MakeList();
            foreach (string example in _examples) _lstExamples.Items.Add(example);
            _lstExamples.DoubleClick += (s, e) => UseExample();
            _lstExamples.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { UseExample(); e.SuppressKeyPress = true; } };

            // ---- Right, below: the user's own saved scripts (SqlScriptStore) ----
            _lstScripts = Lang.Keep(MakeList());   // script names and SQL are the user's own text
            _lstScripts.DoubleClick += (s, e) => UseScript();
            _lstScripts.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { UseScript(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Delete) { DeleteScript(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.F2) { RenameScript(); e.SuppressKeyPress = true; }
            };
            _lstScripts.SelectedIndexChanged += (s, e) => UpdateScriptButtons();
            var scriptButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            _btnSave = ScriptButton("Save", () => UpdateScript(), "Save the changes to the script being edited (Ctrl+S)");
            Button saveAs = ScriptButton("Save as…", () => SaveScript(),
                "Save the SQL above as a script of your own, to use again later (Ctrl+Shift+S)");
            _btnRename = ScriptButton("Rename…", RenameScript, "Give the chosen script another name (F2)");
            _btnDelete = ScriptButton("Delete", DeleteScript, "Delete the chosen script (Delete)");
            Button folder = ScriptButton("Folder", OpenScriptFolder,
                "Open the folder of the scripts: one .sql file each, which can also be written in Notepad, copied or shared");
            scriptButtons.Controls.AddRange(new Control[] { _btnSave, saveAs, _btnRename, _btnDelete, folder });
            FillScripts(null);
            OpenMatchingScript(initial);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Margin = new Padding(0) };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 27));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(Heading("COLUMNS — double-click to insert"), 0, 0);
            right.Controls.Add(_lstColumns, 0, 1);
            right.Controls.Add(Heading("EXAMPLES — double-click to use"), 0, 2);
            right.Controls.Add(_lstExamples, 0, 3);
            right.Controls.Add(Heading("MY SCRIPTS — double-click to use"), 0, 4);
            right.Controls.Add(_lstScripts, 0, 5);
            right.Controls.Add(scriptButtons, 0, 6);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(20, 14, 20, 10), BackColor = Theme.Surface
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(left, 0, 0);
            body.Controls.Add(right, 1, 0);

            // ---- Footer ----
            var footer = ModalUi.Footer();
            Button apply = ModalUi.Button(export ? "Export…" : "Apply filter", PillKind.Primary, (s, e) => ApplyAndClose());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            Button clear = ModalUi.Button(export ? "Export All…" : "Clear filter", PillKind.Secondary, (s, e) =>
            {
                Result = "";
                DialogResult = DialogResult.OK;
            });
            footer.Controls.Add(apply);
            footer.Controls.Add(cancel);
            footer.Controls.Add(clear);

            Controls.Add(body);
            Controls.Add(footer);
            CancelButton = cancel;   // no AcceptButton: Enter makes a new line in the SQL (Ctrl+Enter applies)

            _checkTimer.Tick += (s, e) =>
            {
                _checkTimer.Stop();
                Check();
            };
        }

        /// <summary>The SQL to use ("" = no SQL filter); set when the form closes with OK.</summary>
        private string Result { get; set; }

        /// <summary>
        /// Shows the editor. Returns the SQL filter to use, "" to turn it off (Clear filter), or null when cancelled.
        /// </summary>
        public static string Ask(IWin32Window owner, string initial, IList<Student> source, IList<SqlFilterColumn> computed)
        {
            using (var form = new PdfSqlFilterForm(initial, source, computed, Mode.Pdf))
                return form.ShowDialog(owner) == DialogResult.OK ? form.Result : null;
        }

        /// <summary>
        /// The same editor before an export (Export → Student list with RFID): chooses the students of
        /// <paramref name="source"/> to export. Returns the SQL to use, "" to export them all, or null when cancelled.
        /// </summary>
        public static string AskExport(IWin32Window owner, string initial, IList<Student> source, IList<SqlFilterColumn> computed)
        {
            using (var form = new PdfSqlFilterForm(initial, source, computed, Mode.Export))
                return form.ShowDialog(owner) == DialogResult.OK ? form.Result : null;
        }

        /// <summary>
        /// The same editor for the main window's SQL Data Filter (<see cref="GlobalDataFilter"/>), run on every loaded
        /// student. Returns the SQL to use, "" to turn the filter off, or null when cancelled.
        /// <paramref name="byScan"/>: the "Filter by phone scan" tick, unchanged when cancelled.
        /// </summary>
        public static string AskGlobal(IWin32Window owner, string initial, IList<Student> loaded, IList<SqlFilterColumn> computed,
            ref bool byScan)
        {
            using (var form = new PdfSqlFilterForm(initial, loaded, computed, Mode.Global))
            {
                form._chkByScan.Checked = byScan;
                if (form.ShowDialog(owner) != DialogResult.OK) return null;
                byScan = form._chkByScan.Checked;
                return form.Result;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Check();
            _txtSql.Focus();
            _txtSql.SelectionStart = _txtSql.TextLength;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _checkTimer.Dispose();
                _tip.Dispose();
            }
            base.Dispose(disposing);
        }

        // ===================== Actions =====================

        private void OnSqlKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ApplyAndClose();
            }
            else if (e.Control && e.KeyCode == Keys.A)
            {
                e.SuppressKeyPress = true;
                _txtSql.SelectAll();
            }
            else if (e.Control && e.KeyCode == Keys.S)
            {
                e.SuppressKeyPress = true;
                if (e.Shift) SaveScript();
                else UpdateScript();   // Save as… when no script is being edited yet
            }
        }

        // ===================== My scripts =====================

        private Button ScriptButton(string text, Action action, string tooltip)
        {
            PillButton b = ModalUi.ToolButton(text, (s, e) => action());
            b.Margin = new Padding(0, 6, 6, 0);
            _tip.SetTip(b, tooltip);
            return b;
        }

        /// <summary>Reads the scripts folder again; <paramref name="select"/> is chosen in the list (null = none).</summary>
        private void FillScripts(string select)
        {
            _scripts = SqlScriptStore.List();
            _lstScripts.BeginUpdate();
            _lstScripts.Items.Clear();
            foreach (SqlScript script in _scripts)
            {
                string about = script.Description.Length > 0 ? script.Description : script.OneLine(60);
                _lstScripts.Items.Add((script.Pinned ? "★ " : "") + script.Name + (about.Length > 0 ? "  —  " + about : ""));
            }
            if (_scripts.Count == 0) _lstScripts.Items.Add(Lang.T("No scripts yet: write the SQL, then Save as…"));
            int at = select == null ? -1 : _scripts.FindIndex(s => string.Equals(s.Name, select, StringComparison.OrdinalIgnoreCase));
            _lstScripts.SelectedIndex = at;
            _lstScripts.EndUpdate();
            _lstScripts.ForeColor = _scripts.Count == 0 ? Theme.TextMuted : Theme.TextMain;
            UpdateScriptButtons();
        }

        private SqlScript SelectedScript()
        {
            int i = _lstScripts.SelectedIndex;
            return i >= 0 && i < _scripts.Count ? _scripts[i] : null;
        }

        private void UpdateScriptButtons()
        {
            bool chosen = SelectedScript() != null;
            _btnRename.Enabled = chosen;
            _btnDelete.Enabled = chosen;
            SqlScript s = SelectedScript();
            _tip.SetToolTip(_lstScripts, s == null ? "" : s.Sql);
        }

        /// <summary>Double-click / Enter: the script's SQL goes into the editor (Apply filter then uses it).</summary>
        private void UseScript()
        {
            SqlScript script = SelectedScript();
            if (script == null) return;
            if (!ConfirmUnsaved()) return;   // the changes to the script being edited would be replaced
            SqlScript fresh = SqlScriptStore.Find(script.Name) ?? script;   // it may have been edited in Notepad meanwhile
            _scriptName = fresh.Name;
            _savedSql = fresh.Sql;
            _txtSql.Text = fresh.Sql;
            UpdateEditing();
            _txtSql.Focus();
            _txtSql.SelectionStart = _txtSql.TextLength;
        }

        /// <summary>
        /// Save as… (Ctrl+S): the SQL of the editor as a script with a name. A script of that name is replaced after asking.
        /// SQL that does not fit this data can still be saved (it may be meant for another list), after a warning.
        /// </summary>
        private bool SaveScript()
        {
            string sql = _txtSql.Text.Trim();
            if (sql.Length == 0)
            {
                AppDialog.Show(this, "Write the SQL first, then save it as a script.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (Check() < 0 &&
                AppDialog.Show(this, Lang.T("This SQL does not work on the data here:") + "\n\n" + _lblResult.Text.TrimStart('✖', ' ') +
                               "\n\n" + Lang.T("Save it anyway?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;

            SqlScript chosen = SelectedScript();
            string name = DesignNamePrompt.Ask(this, "Save script", "A name for this SQL, to find it again in My scripts",
                _scriptName ?? (chosen != null ? chosen.Name : ""));
            if (name == null) return false;
            string clean = SqlScriptStore.CleanName(name);
            if (clean == null)
            {
                AppDialog.Show(this, "Type a name for the script.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (SqlScriptStore.Exists(clean) &&
                AppDialog.Show(this, Lang.F("A script called \"{0}\" already exists. Replace it?", clean), Text,
                               MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return false;
            try
            {
                SqlScriptStore.Save(clean, _txtSql.Text);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                AppDialog.Show(this, Lang.T("Could not save the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            _scriptName = clean;
            _savedSql = _txtSql.Text;
            FillScripts(clean);
            UpdateEditing();
            return true;
        }

        /// <summary>
        /// Save (Ctrl+S): writes the editor's SQL over the script being edited, without asking for a name. With no script
        /// being edited yet it is Save as…. False when nothing was saved.
        /// </summary>
        private bool UpdateScript()
        {
            if (_scriptName == null || !SqlScriptStore.Exists(_scriptName))
            {
                _scriptName = null;
                return SaveScript();
            }
            if (_txtSql.Text.Trim().Length == 0)
            {
                AppDialog.Show(this, "Write the SQL first, then save it as a script.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (Check() < 0 &&
                AppDialog.Show(this, Lang.T("This SQL does not work on the data here:") + "\n\n" + _lblResult.Text.TrimStart('✖', ' ') +
                               "\n\n" + Lang.T("Save it anyway?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
            try
            {
                SqlScriptStore.Save(_scriptName, _txtSql.Text);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                AppDialog.Show(this, Lang.T("Could not save the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            _savedSql = _txtSql.Text;
            FillScripts(_scriptName);
            UpdateEditing();
            return true;
        }

        /// <summary>
        /// The script being edited has changes that are not in its file yet, or the editor holds new SQL that is no saved
        /// script. SQL the window opened with is not "new": closing again without touching it does not ask.
        /// </summary>
        private bool HasUnsavedChanges
        {
            get
            {
                if (_scriptName != null) return !SameText(_txtSql.Text, _savedSql);
                return _txtSql.Text.Trim().Length > 0 && !SameText(_txtSql.Text, _openedSql);
            }
        }

        /// <summary>
        /// Before the SQL would be lost (closing the window, opening another script): a changed script → "Save the changes?",
        /// new SQL → "Save it as a script?" (Save as… asks the name). Yes saves, No drops it, Cancel stays. False = stay.
        /// </summary>
        private bool ConfirmUnsaved()
        {
            if (!HasUnsavedChanges) return true;
            bool isNew = _scriptName == null;
            string message = isNew
                ? Lang.T("This SQL is not saved as a script yet.") + "\n\n" + Lang.T("Save it as a script, to use it again later?")
                : Lang.F("The script \"{0}\" was changed but not saved.", _scriptName) + "\n\n" + Lang.T("Save the changes to the script?");
            DialogResult r = AppDialog.Show(this, message, Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button1);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.No) return true;
            return isNew ? SaveScript() : UpdateScript();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            // Apply filter, Clear filter, Cancel, Esc or ✕: the script's changes are not lost without asking
            // (not when Windows shuts down or the app quits)
            bool byUser = e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None;
            if (!e.Cancel && byUser && !ConfirmUnsaved())
            {
                e.Cancel = true;
                DialogResult = DialogResult.None;   // stays open
            }
        }

        /// <summary>When the form opens on the SQL of a saved script, that script is the one being edited.</summary>
        private void OpenMatchingScript(string sql)
        {
            string text = SqlScript.Normalize(sql);
            SqlScript match = text.Length == 0 ? null
                : _scripts.FirstOrDefault(s => SameText(s.Sql, sql)) ?? _scripts.FirstOrDefault(s => SqlScript.Normalize(s.Sql) == text);
            _scriptName = match != null ? match.Name : null;
            _savedSql = match != null ? match.Sql : null;
            UpdateEditing();
        }

        /// <summary>The same text, line ends and spaces at the start and end aside.</summary>
        private static bool SameText(string a, string b)
        {
            return string.Equals((a ?? "").Replace("\r\n", "\n").Trim(), (b ?? "").Replace("\r\n", "\n").Trim(), StringComparison.Ordinal);
        }

        /// <summary>
        /// "Editing: Batch - Rows 1 to 50" above the SQL, with "(changed, not saved)" once the editor differs from the file;
        /// "New script (not saved)" when the SQL is no saved script. Save is on only when there are changes to save.
        /// </summary>
        private void UpdateEditing()
        {
            if (_lblEditing == null || _btnSave == null) return;
            bool changed = _scriptName != null && !SameText(_txtSql.Text, _savedSql);
            if (_scriptName == null)
            {
                bool empty = _txtSql.Text.Trim().Length == 0;
                _lblEditing.Text = empty ? Lang.T("New script") : Lang.T("New script (not saved)");
                _lblEditing.ForeColor = Theme.TextMuted;
            }
            else
            {
                _lblEditing.Text = Lang.F("Editing: {0}", _scriptName) + (changed ? "   •  " + Lang.T("changed, not saved") : "");
                _lblEditing.ForeColor = changed ? Theme.Warning : Theme.Accent;
            }
            _btnSave.Enabled = _scriptName == null ? _txtSql.Text.Trim().Length > 0 : changed;
            _tip.SetTip(_btnSave, _scriptName == null
                ? Lang.T("Save the SQL above as a new script (Ctrl+S)")
                : Lang.F("Save the changes to the script \"{0}\" (Ctrl+S)", _scriptName));
        }

        private void RenameScript()
        {
            SqlScript script = SelectedScript();
            if (script == null) return;
            string name = DesignNamePrompt.Ask(this, "Rename script", "A new name for this script", script.Name);
            string clean = SqlScriptStore.CleanName(name);
            if (clean == null) return;
            try
            {
                if (!SqlScriptStore.Rename(script.Name, clean))
                {
                    AppDialog.Show(this, Lang.F("A script called \"{0}\" already exists. Choose another name.", clean), Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not rename the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.Equals(_scriptName, script.Name, StringComparison.OrdinalIgnoreCase)) _scriptName = clean;
            FillScripts(clean);
            UpdateEditing();
        }

        private void DeleteScript()
        {
            SqlScript script = SelectedScript();
            if (script == null) return;
            if (AppDialog.Show(this, Lang.F("Delete the script \"{0}\"?", script.Name) + "\n\n" + script.OneLine(200), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                SqlScriptStore.Delete(script.Name);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not delete the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.Equals(_scriptName, script.Name, StringComparison.OrdinalIgnoreCase))
            {
                _scriptName = null;
                _savedSql = null;
            }
            FillScripts(null);
            UpdateEditing();
        }

        /// <summary>Folder: the scripts in Explorer (created first, so it can be opened before the first script is saved).</summary>
        private void OpenScriptFolder()
        {
            try
            {
                Directory.CreateDirectory(SqlScriptStore.Folder);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + SqlScriptStore.Folder + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // Back from Explorer / Notepad: scripts may have been added or changed there
            if (_lstScripts != null && IsHandleCreated)
            {
                SqlScript chosen = SelectedScript();
                FillScripts(chosen != null ? chosen.Name : null);
                if (_scriptName != null)   // the script being edited may have been changed, renamed or deleted there
                {
                    SqlScript editing = _scripts.FirstOrDefault(s => string.Equals(s.Name, _scriptName, StringComparison.OrdinalIgnoreCase));
                    _scriptName = editing != null ? editing.Name : null;
                    _savedSql = editing != null ? editing.Sql : null;
                }
                UpdateEditing();
            }
        }

        /// <summary>Runs the SQL once more; closes with it when it works, else shows why and stays open.</summary>
        private void ApplyAndClose()
        {
            _checkTimer.Stop();
            string sql = _txtSql.Text.Trim();
            if (sql.Length > 0 && Check() < 0) return;
            Result = sql;
            DialogResult = DialogResult.OK;
        }

        /// <summary>Shows how many records the SQL keeps (or why it fails). Returns that number, or -1 for an error.</summary>
        private int Check()
        {
            string sql = _txtSql.Text.Trim();
            if (sql.Length == 0)
            {
                ShowResult(Lang.F("Empty: all {0} records are used.", _source.Count), Theme.TextMuted);
                return _source.Count;
            }
            try
            {
                UseWaitCursor = true;
                List<Student> kept = StudentSqlFilter.Apply(sql, _source, _computed);
                ShowResult("✔  " + Lang.F("{0} of {1} records match.", kept.Count, _source.Count), kept.Count > 0 ? Theme.Success : Theme.Warning);
                return kept.Count;
            }
            catch (SqlFilterException ex)
            {
                ShowResult("✖  " + ex.Message, Theme.Danger);
                return -1;
            }
            finally
            {
                UseWaitCursor = false;
            }
        }

        private void ShowResult(string text, Color color)
        {
            _lblResult.Text = text;
            _lblResult.ForeColor = color;
        }

        /// <summary>The chosen column at the cursor, with a space before it when it follows a word.</summary>
        private void InsertColumn()
        {
            int i = _lstColumns.SelectedIndex;
            if (i < 0 || i >= _columns.Count) return;
            Insert(_columns[i].SqlName);
        }

        private void UseExample()
        {
            int i = _lstExamples.SelectedIndex;
            if (i < 0 || i >= _examples.Count) return;
            _txtSql.Text = _examples[i];
            _txtSql.Focus();
            _txtSql.SelectionStart = _txtSql.TextLength;
        }

        private void Insert(string token)
        {
            int at = _txtSql.SelectionStart;
            string before = _txtSql.Text.Substring(0, at);
            if (before.Length > 0 && !char.IsWhiteSpace(before[before.Length - 1]) && before[before.Length - 1] != '(') token = " " + token;
            _txtSql.SelectedText = token + " ";
            _txtSql.Focus();
        }

        // ===================== Content =====================

        private static ListBox MakeList()
        {
            return new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, HorizontalScrollbar = true,
                Font = new Font("Consolas", 9.5f), BackColor = Theme.Surface, ForeColor = Theme.TextMain, Margin = new Padding(0, 0, 0, 8)
            };
        }

        private static Label Heading(string text)
        {
            return new Label
            {
                AutoSize = true, Text = text, ForeColor = Theme.TextSoft, Font = new Font(CardFonts.UI, 8.25f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 4)
            };
        }

        /// <summary>"gen_no   number   e.g. 15", "HasPhoto   yes/no   The photo is in the photo folder".</summary>
        private static string ColumnText(SqlFilterColumnInfo c)
        {
            string kind = Lang.T(c.Kind);
            string more = c.Computed ? Lang.T(c.Description ?? "")
                        : c.Sample.Length > 0 ? Lang.F("e.g. {0}", c.Sample.Length > 24 ? c.Sample.Substring(0, 23) + "…" : c.Sample) : "";
            return c.SqlName.PadRight(16) + " " + kind.PadRight(7) + "  " + more;
        }

        /// <summary>Examples made from the columns and values of this data, so each one runs as it is.</summary>
        private static List<string> Examples(List<SqlFilterColumnInfo> columns, bool export)
        {
            var list = new List<string>();
            Func<string, SqlFilterColumnInfo> col = name =>
                columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && (c.Computed || c.Sample.Length > 0));
            SqlFilterColumnInfo id = col(StudentColumns.StudentId), nameEn = col(StudentColumns.NameEn), faculty = col(StudentColumns.Faculty),
                                gen = col(StudentColumns.Generation), dob = col(StudentColumns.DateOfBirth), fee = col(StudentColumns.FeeStatus),
                                degree = col(StudentColumns.Degree);
            string sortBy = nameEn != null ? nameEn.SqlName : id != null ? id.SqlName : StudentSqlFilter.RowNo;

            // RFID / HasRfid (GlobalDataFilter.RfidColumns): first in Export → Student list with RFID, further down elsewhere.
            bool rfid = col("RFID") != null, rfidFirst = rfid && export;
            if (rfidFirst)
            {
                list.Add("RFID IS NOT NULL ORDER BY " + sortBy);
                list.Add("RFID IS NULL");
                list.Add("RFID IS NOT NULL AND Female = true");
                if (gen != null)
                    list.Add("RFID IS NOT NULL AND " + gen.SqlName + " = " +
                             (gen.Kind == "number" ? gen.Sample : StudentSqlFilter.Literal(gen.Sample)));
                if (dob != null && dob.Kind == "date") list.Add("RFID IS NOT NULL AND " + dob.SqlName + " >= '2005-01-01' ORDER BY " + dob.SqlName);
                list.Add("HasRfid = true AND HasPhoto = false");
            }

            // StartDate / EndDate (GlobalDataFilter): start_date / end_date as dates.
            if (col("StartDate") != null && col("EndDate") != null)
            {
                string today = DateTime.Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                list.Add((rfidFirst ? "RFID IS NOT NULL AND " : "") +
                         "StartDate <= '" + today + "' AND EndDate >= '" + today + "' ORDER BY EndDate");
                list.Add("EndDate < '" + today + "' ORDER BY EndDate");
                list.Add("StartDate IS NULL OR EndDate IS NULL");
            }

            if (fee != null) list.Add("Paid = true AND HasPhoto = true ORDER BY " + sortBy);
            list.Add("HasPhoto = true AND Printed = false");
            list.Add("HasPhoto = false ORDER BY " + sortBy);
            list.Add("Female = true AND HasPhoto = true");
            if (rfid && !export)
            {
                list.Add("RFID IS NULL ORDER BY " + sortBy);
                list.Add("RFID IS NOT NULL ORDER BY " + sortBy);
                list.Add("Printed = true AND HasRfid = false");
            }

            // Student tags (StudentTags): HasTag('…') with the first tag of the tag list
            string tag = FirstTag();
            if (tag != null)
            {
                string has = "HasTag(" + StudentSqlFilter.Literal(tag) + ")";
                list.Add(has + " ORDER BY " + sortBy);
                list.Add("NOT " + has + " AND HasPhoto = true");
                list.Add(StudentSqlFilter.TagsColumn + " IS NULL ORDER BY " + sortBy);
            }
            if (faculty != null) list.Add(faculty.SqlName + " = " + StudentSqlFilter.Literal(faculty.Sample) + " ORDER BY " + sortBy);
            if (degree != null && faculty != null)
                list.Add(faculty.SqlName + " = " + StudentSqlFilter.Literal(faculty.Sample) + " AND " + degree.SqlName + " = " +
                         StudentSqlFilter.Literal(degree.Sample));
            if (gen != null)
                list.Add(gen.Kind == "number" ? gen.SqlName + " >= " + gen.Sample + " ORDER BY " + gen.SqlName + " DESC, " + sortBy
                                              : gen.SqlName + " = " + StudentSqlFilter.Literal(gen.Sample));
            if (nameEn != null && nameEn.Sample.Length > 0)
                list.Add(nameEn.SqlName + " LIKE " + StudentSqlFilter.Literal(nameEn.Sample.Substring(0, 1) + "%") + " ORDER BY " + nameEn.SqlName);
            if (dob != null && dob.Kind == "date") list.Add(dob.SqlName + " BETWEEN '2004-01-01' AND '2006-12-31' ORDER BY " + dob.SqlName);
            if (id != null) list.Add(id.SqlName + " IN (" + StudentSqlFilter.Literal(id.Sample) + ")");
            if (fee != null) list.Add(fee.SqlName + " IS NULL OR " + fee.SqlName + " <> 'Paid'");
            list.Add("SELECT TOP 20 * FROM students WHERE HasPhoto = true ORDER BY " + StudentSqlFilter.RowNo + " DESC");
            list.Add(StudentSqlFilter.RowNo + " BETWEEN 1 AND 50");
            return list;
        }

        /// <summary>The first tag of the tag list, for the examples; null when there is none or it cannot be read.</summary>
        private static string FirstTag()
        {
            try
            {
                return StudentTags.LoadTagList().FirstOrDefault();
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
