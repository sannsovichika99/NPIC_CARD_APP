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
    /// Edit script (the ✎ on a script card, F2, or right-click › Edit script…): the script's name, its description (the
    /// first -- comment line, shown on the card) and its SQL, checked on the data while typing. Save writes it back to
    /// its own .sql file (renaming the file when the name changed, keeping its place and pin); Save and use also makes
    /// it the filter.
    /// </summary>
    internal sealed class ScriptEditForm : ModalForm
    {
        private readonly IList<Student> _source;
        private readonly IList<SqlFilterColumn> _computed;
        private readonly TextBox _txtName, _txtAbout;
        private readonly SqlEditorBox _txtSql;
        private readonly Label _lblResult;
        private readonly Timer _checkTimer = new Timer { Interval = 350 };
        private string _name;           // the script's file name now (changes once a rename has been done)
        private SqlScript _saved;
        private bool _use;

        private ScriptEditForm(SqlScript script, IList<Student> source, IList<SqlFilterColumn> computed, Func<string, bool> isColumn)
        {
            _source = source ?? new List<Student>();
            _computed = computed;
            _name = script.Name;

            Text = "Edit script";
            Subtitle = "Change the name, the description or the SQL: Save writes it back to the script's file";
            Glyph = Theme.IcoEdit;
            DimOwner = false;   // the script cards behind already dim the window under them
            Size = new Size(760, 600);
            MinimumSize = new Size(560, 460);
            Font = new Font(CardFonts.UI, 9.75f);

            string about, body;
            SplitDescription(script.Sql, out about, out body);

            _txtName = Lang.Keep(new TextBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Text = script.Name, MaxLength = 80,
                Margin = new Padding(0, 0, 0, 2)
            });
            _txtAbout = Lang.Keep(new TextBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Text = about, MaxLength = 300,
                Margin = new Padding(0, 0, 0, 12)
            });
            _txtSql = Lang.Keep(new SqlEditorBox
            {
                Dock = DockStyle.Fill, Font = new Font("Consolas", 11f), BorderStyle = BorderStyle.FixedSingle, Text = body,
                Margin = new Padding(0, 0, 0, 6), IsColumn = isColumn,
                Columns = StudentSqlFilter.DescribeColumns(_source, computed)   // Ctrl+Space suggests them
            });
            _txtSql.TextChanged += (s, e) =>
            {
                _checkTimer.Stop();
                _checkTimer.Start();
            };
            _checkTimer.Tick += (s, e) =>
            {
                _checkTimer.Stop();
                ShowCheck();
            };
            _lblResult = new Label { AutoSize = true, Margin = new Padding(0, 2, 0, 0), UseMnemonic = false };

            var body2 = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, Padding = new Padding(22, 16, 22, 10), BackColor = Theme.Surface
            };
            body2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 8; i++) body2.RowStyles.Add(new RowStyle(i == 6 ? SizeType.Percent : SizeType.AutoSize, 100));
            body2.Controls.Add(Caption("Name"), 0, 0);
            body2.Controls.Add(_txtName, 0, 1);
            body2.Controls.Add(Hint("Write it as Topic – Name to put the card under a topic, e.g. Print – Ready to print"), 0, 2);
            body2.Controls.Add(Caption("Description (shown on the card)"), 0, 3);
            body2.Controls.Add(_txtAbout, 0, 4);
            body2.Controls.Add(Caption("SQL: the condition (the part after WHERE), then ORDER BY to sort"), 0, 5);
            body2.Controls.Add(_txtSql, 0, 6);
            body2.Controls.Add(_lblResult, 0, 7);

            var footer = ModalUi.Footer();
            Button saveUse = ModalUi.Button("Save and use", PillKind.Primary, (s, e) => Finish(true));
            Button save = ModalUi.Button("Save", PillKind.Secondary, (s, e) => Finish(false));
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(saveUse);
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            CancelButton = cancel;

            Controls.Add(body2);
            Controls.Add(footer);
            ShowCheck();
        }

        /// <summary>
        /// Opens the editor on <paramref name="script"/>. Returns the script as saved, or null when nothing was saved;
        /// <paramref name="use"/> is true for Save and use.
        /// </summary>
        public static SqlScript Ask(IWin32Window owner, SqlScript script, IList<Student> source, IList<SqlFilterColumn> computed,
                                    Func<string, bool> isColumn, out bool use)
        {
            using (var form = new ScriptEditForm(script, source, computed, isColumn))
            {
                form.ShowDialog(owner);
                use = form._use;
                return form._saved;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txtSql.Focus();
            _txtSql.SelectionStart = _txtSql.TextLength;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _checkTimer.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Ctrl+S saves, Ctrl+Enter saves and uses.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S)) { Finish(false); return true; }
            if (keyData == (Keys.Control | Keys.Enter)) { Finish(true); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static Label Caption(string text)
        {
            return new Label
            {
                AutoSize = true, Text = text, ForeColor = Theme.TextSoft, Font = Theme.UiFont(9f, true), Margin = new Padding(0, 0, 0, 4)
            };
        }

        private static Label Hint(string text)
        {
            return new Label
            {
                AutoSize = true, Text = text, ForeColor = Theme.TextMuted, Font = Theme.UiFont(8.5f), Margin = new Padding(0, 2, 0, 12)
            };
        }

        // ===================== Description =====================

        /// <summary>The first -- comment line (the description on the card) apart from the rest of the script.</summary>
        internal static void SplitDescription(string sql, out string about, out string body)
        {
            List<string> lines = (sql ?? "").Replace("\r\n", "\n").Split('\n').ToList();
            int first = lines.FindIndex(l => l.Trim().Length > 0);
            about = "";
            if (first >= 0 && lines[first].TrimStart().StartsWith("--", StringComparison.Ordinal))
            {
                about = lines[first].Trim().Substring(2).Trim();
                lines.RemoveAt(first);
            }
            body = string.Join("\n", lines).Trim('\n').Replace("\n", "\r\n");
        }

        /// <summary>
        /// The description as the first -- line, then the SQL. Without a description but with a comment first in the SQL,
        /// an empty "--" line keeps that comment from becoming the description.
        /// </summary>
        internal static string JoinDescription(string about, string body)
        {
            string a = (about ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            while (a.StartsWith("--", StringComparison.Ordinal)) a = a.Substring(2).Trim();
            string b = (body ?? "").Replace("\r\n", "\n").Trim('\n');
            if (a.Length > 0) return "-- " + a + "\n" + b;
            return b.TrimStart().StartsWith("--", StringComparison.Ordinal) ? "--\n" + b : b;
        }

        // ===================== Check and save =====================

        /// <summary>Runs the SQL on the data: the number of students it keeps, or why it does not fit (null = fits / not checked).</summary>
        private string Check(string sql, out int count)
        {
            count = -1;
            if (_source.Count == 0 || SqlScript.Normalize(sql).Length == 0) return null;
            try
            {
                count = StudentSqlFilter.Apply(sql, _source, _computed).Count;
                return null;
            }
            catch (SqlFilterException ex)
            {
                return ex.Message;
            }
        }

        private void ShowCheck()
        {
            string sql = _txtSql.Text;
            int count;
            string error = Check(sql, out count);
            if (SqlScript.Normalize(sql).Length == 0)
            {
                _lblResult.ForeColor = Theme.TextMuted;
                _lblResult.Text = Lang.T("Write the SQL of the script.");
            }
            else if (_source.Count == 0)
            {
                _lblResult.ForeColor = Theme.TextMuted;
                _lblResult.Text = Lang.T("No student list loaded: the SQL is checked once a list is loaded.");
            }
            else if (error != null)
            {
                _lblResult.ForeColor = Theme.Danger;
                _lblResult.Text = "✖ " + error;
            }
            else
            {
                _lblResult.ForeColor = count == 0 ? Theme.Warning : Theme.Success;
                _lblResult.Text = count == 0 ? Lang.T("No student matches")
                    : "● " + Lang.F(count == 1 ? "{0} student" : "{0} students", count.ToString("N0"));
            }
            _lblResult.MaximumSize = new Size(Math.Max(200, _txtSql.Width), 0);
        }

        /// <summary>Save (and use): checks the name and the SQL, renames the file when the name changed, writes it.</summary>
        private void Finish(bool use)
        {
            string name = SqlScriptStore.CleanName(_txtName.Text);
            if (name == null)
            {
                AppDialog.Show(this, Lang.T("The script needs a name."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtName.Focus();
                return;
            }
            string body = _txtSql.Text;
            if (SqlScript.Normalize(body).Length == 0)
            {
                AppDialog.Show(this, Lang.T("Write the SQL of the script."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                _txtSql.Focus();
                return;
            }
            int count;
            string error = Check(body, out count);
            if (error != null)
            {
                if (use)
                {
                    AppDialog.Show(this, Lang.T("This SQL does not fit the data, so it cannot be used:") + "\n\n" + error, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtSql.Focus();
                    return;
                }
                if (AppDialog.Show(this, Lang.T("This SQL does not fit the data:") + "\n\n" + error + "\n\n" + Lang.T("Save it anyway?"),
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    _txtSql.Focus();
                    return;
                }
            }

            try
            {
                if (!string.Equals(name, _name, StringComparison.Ordinal))
                {
                    if (SqlScriptStore.Exists(_name))
                    {
                        if (!SqlScriptStore.Rename(_name, name))
                        {
                            AppDialog.Show(this, Lang.F("A script called \"{0}\" already exists. Choose another name.", name), Text,
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            _txtName.Focus();
                            return;
                        }
                    }
                    else if (SqlScriptStore.Exists(name))   // its file went away meanwhile: do not write over another script
                    {
                        AppDialog.Show(this, Lang.F("A script called \"{0}\" already exists. Choose another name.", name), Text,
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        _txtName.Focus();
                        return;
                    }
                    _name = name;   // renamed: a second try saves under the new name
                }
                _saved = SqlScriptStore.Save(name, JoinDescription(_txtAbout.Text, body));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, Lang.T("Could not save the script:") + "\n\n" + ex.Message, Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
            _use = use;
            DialogResult = DialogResult.OK;
        }
    }
}
