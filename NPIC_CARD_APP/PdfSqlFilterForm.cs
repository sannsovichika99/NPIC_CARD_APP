using System;
using System.Collections.Generic;
using System.Drawing;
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
        private readonly ListBox _lstColumns, _lstExamples;
        private readonly Label _lblResult;
        private readonly List<SqlFilterColumnInfo> _columns;
        private readonly List<string> _examples;
        private readonly Timer _checkTimer = new Timer { Interval = 350 };

        /// <param name="global">The main window's SQL Data Filter (the whole app's student list), not the PDF Designer's data.</param>
        private PdfSqlFilterForm(string initial, IList<Student> source, IList<SqlFilterColumn> computed, bool global)
        {
            _source = source;
            _computed = computed;
            _columns = StudentSqlFilter.DescribeColumns(source, computed);
            _examples = Examples(_columns);

            Text = global ? "SQL Data Filter" : "SQL filter";
            Subtitle = global ? "Choose and sort the students the whole app works with: WHERE … ORDER BY …"
                              : "Choose and sort the records with SQL: WHERE … ORDER BY …";
            Glyph = Theme.IcoDatabase;
            DimOwner = global;  // the designer behind already dims the main window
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
                Margin = new Padding(0, 0, 0, 6)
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
            };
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
                    : "Text in 'quotes', dates as '2005-01-31', names with - or spaces in [brackets]. " +
                      "Use = <> < > <= >= AND OR NOT, IN ('a', 'b'), BETWEEN 1 AND 5, IS NULL (empty), " +
                      "LIKE 'A%' (starts with A), '%A' (ends with A), '%A%' (contains A). " +
                      "A whole SELECT * FROM students WHERE … ORDER BY … works too (TOP n or LIMIT n keeps the first n). " +
                      "It runs on the data of this window: nothing is sent to a database. Ctrl+Enter applies."
            };
            _lblResult = new Label { AutoSize = true, MaximumSize = new Size(540, 0), Margin = new Padding(0, 0, 0, 0), ForeColor = Theme.TextMuted };

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(0, 0, 16, 0) };
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(lblSql, 0, 0);
            left.Controls.Add(_txtSql, 0, 1);
            left.Controls.Add(hint, 0, 2);
            left.Controls.Add(_lblResult, 0, 3);

            // ---- Right: columns and examples ----
            _lstColumns = MakeList();
            foreach (SqlFilterColumnInfo c in _columns) _lstColumns.Items.Add(ColumnText(c));
            _lstColumns.DoubleClick += (s, e) => InsertColumn();
            _lstColumns.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { InsertColumn(); e.SuppressKeyPress = true; } };
            _lstExamples = MakeList();
            foreach (string example in _examples) _lstExamples.Items.Add(example);
            _lstExamples.DoubleClick += (s, e) => UseExample();
            _lstExamples.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { UseExample(); e.SuppressKeyPress = true; } };

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(0) };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            right.Controls.Add(Heading("COLUMNS — double-click to insert"), 0, 0);
            right.Controls.Add(_lstColumns, 0, 1);
            right.Controls.Add(Heading("EXAMPLES — double-click to use"), 0, 2);
            right.Controls.Add(_lstExamples, 0, 3);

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
            Button apply = ModalUi.Button("Apply filter", PillKind.Primary, (s, e) => ApplyAndClose());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            Button clear = ModalUi.Button("Clear filter", PillKind.Secondary, (s, e) =>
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
            using (var form = new PdfSqlFilterForm(initial, source, computed, false))
                return form.ShowDialog(owner) == DialogResult.OK ? form.Result : null;
        }

        /// <summary>
        /// The same editor for the main window's SQL Data Filter (<see cref="GlobalDataFilter"/>), run on every loaded
        /// student. Returns the SQL to use, "" to turn the filter off, or null when cancelled.
        /// </summary>
        public static string AskGlobal(IWin32Window owner, string initial, IList<Student> loaded, IList<SqlFilterColumn> computed)
        {
            using (var form = new PdfSqlFilterForm(initial, loaded, computed, true))
                return form.ShowDialog(owner) == DialogResult.OK ? form.Result : null;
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
            if (disposing) _checkTimer.Dispose();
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
        private static List<string> Examples(List<SqlFilterColumnInfo> columns)
        {
            var list = new List<string>();
            Func<string, SqlFilterColumnInfo> col = name =>
                columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && (c.Computed || c.Sample.Length > 0));
            SqlFilterColumnInfo id = col(StudentColumns.StudentId), nameEn = col(StudentColumns.NameEn), faculty = col(StudentColumns.Faculty),
                                gen = col(StudentColumns.Generation), dob = col(StudentColumns.DateOfBirth), fee = col(StudentColumns.FeeStatus),
                                degree = col(StudentColumns.Degree);
            string sortBy = nameEn != null ? nameEn.SqlName : id != null ? id.SqlName : StudentSqlFilter.RowNo;

            if (fee != null) list.Add("Paid = true AND HasPhoto = true ORDER BY " + sortBy);
            list.Add("HasPhoto = true AND Printed = false");
            list.Add("HasPhoto = false ORDER BY " + sortBy);
            list.Add("Female = true AND HasPhoto = true");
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
    }
}
