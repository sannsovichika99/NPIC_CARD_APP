using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// RFID Card History: the card changes of one student, or of every student, from the card history file
    /// (<see cref="RfidCardWriter.LoadHistory"/>), newest first: when, the student, replaced / deleted / saved again, the old and
    /// new card, the reason, the note and who did it. Cards still blocked as lost are shown in red. Opened from the RFID tab
    /// (History…, the selected student) and from RFID Cards (Card History…, the selected row, or every student).
    /// Read-only: the history is changed only by replacing or deleting cards.
    /// </summary>
    internal sealed class RfidHistoryForm : ModalForm
    {
        private const int EM_SETCUEBANNER = 0x1501;
        private const string DateTimeFormat = "dd-MMM-yyyy HH:mm";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly string _path, _historyPath;
        private readonly TextBox _txtSearch;
        private readonly Button _btnAll;
        private readonly DataGridView _grid;
        private readonly Label _lblEmpty, _lblSummary;
        private readonly Font _bold;
        private string _studentId, _studentName;
        private List<RfidHistoryRecord> _all = new List<RfidHistoryRecord>();
        private Dictionary<string, string> _cardNow = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _loadError;

        /// <param name="studentId">The student whose history is shown; null = every student.</param>
        /// <param name="studentName">Shown under the title with the ID; may be null.</param>
        public RfidHistoryForm(AppSettings settings, string studentId = null, string studentName = null)
        {
            _path = RfidCardWriter.FilePath(settings);
            _historyPath = RfidCardWriter.HistoryPath(_path);
            _studentId = string.IsNullOrWhiteSpace(studentId) ? null : studentId.Trim();
            _studentName = studentName;

            Text = "RFID Card History";
            Glyph = Theme.IcoHistory;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1240, work.Width), Math.Min(580, work.Height));
            MinimumSize = new Size(Math.Min(720, work.Width), Math.Min(360, work.Height));
            Font = new Font(CardFonts.UI, 9f);
            _bold = new Font(CardFonts.UI, 9f, FontStyle.Bold);
            KeyPreview = true;

            // ---- Search + commands ----
            _txtSearch = new TextBox { Width = 280, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(3, 7, 12, 3) };
            _txtSearch.HandleCreated += (s, e) =>
                SendMessage(_txtSearch.Handle, EM_SETCUEBANNER, (IntPtr)1, Lang.T("Search ID, name, card number, reason… (Ctrl+F)"));
            _txtSearch.TextChanged += (s, e) => ShowRows();

            _btnAll = ModalUi.ToolButton("Show All Students", (s, e) => ShowStudent(null, null));
            var toolbar = ModalUi.Toolbar();
            toolbar.WrapContents = true;
            toolbar.AutoSize = true;
            toolbar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            toolbar.MinimumSize = new Size(0, 52);
            toolbar.Padding = new Padding(16, 10, 16, 8);
            toolbar.Controls.Add(_txtSearch);
            toolbar.Controls.Add(_btnAll);
            toolbar.Controls.Add(ModalUi.ToolButton("Reload (F5)", (s, e) => LoadRows()));
            toolbar.Controls.Add(ModalUi.ToolButton("Open in Excel", (s, e) => OpenFile()));

            // ---- List ----
            _grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true,
                BackgroundColor = Theme.Surface, BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Theme.GridLine,
                RowHeadersVisible = false, EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 32, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            _grid.RowTemplate.Height = 30;
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.SurfaceAlt;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextSoft;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.SurfaceAlt;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font(CardFonts.UI, 9f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            _grid.DefaultCellStyle.BackColor = Theme.Surface;
            _grid.DefaultCellStyle.ForeColor = Theme.TextMain;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Accent;
            _grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.SurfaceAlt;

            var mono = new Font("Consolas", 9.75f);
            AddColumn("When", 125);
            AddColumn("NPIC-ID", 90);
            AddColumn("Name", 170);
            AddColumn("Change", 115);
            AddColumn("Old card", 95, mono);
            AddColumn("New card", 95, mono);
            AddColumn("Reason", 135);
            DataGridViewColumn note = AddColumn("Note", 200);
            note.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            note.MinimumWidth = 180;   // the rest of the width; the list scrolls sideways before it gets narrower
            AddColumn("By", 150);
            // In the all-students view, double-click a row to see only that student's history.
            _grid.CellDoubleClick += (s, e) =>
            {
                var r = e.RowIndex >= 0 ? _grid.Rows[e.RowIndex].Tag as RfidHistoryRecord : null;
                if (r != null && _studentId == null && r.StudentId.Length > 0) ShowStudent(r.StudentId, r.NameEn);
            };

            _lblEmpty = new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.TextSoft,
                BackColor = Theme.Surface, Visible = false, UseMnemonic = false, Padding = new Padding(40, 0, 40, 0)
            };
            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            gridHost.Controls.Add(_grid);
            gridHost.Controls.Add(_lblEmpty);
            _lblEmpty.BringToFront();

            _lblSummary = new Label { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(10, 6, 10, 4), UseMnemonic = false };
            ModalUi.StyleStatus(_lblSummary);

            // Docking runs in reverse add order: the fill control first, the edges last.
            Controls.Add(gridHost);
            Controls.Add(toolbar);
            Controls.Add(_lblSummary);

            var tip = new ToolTip();
            tip.SetTip(_btnAll, "Show the card changes of every student (double-click a row to see one student again)");
            UpdateSubtitle();
        }

        private DataGridViewColumn AddColumn(string header, int width, Font font = null)
        {
            var c = new DataGridViewTextBoxColumn { HeaderText = header, Width = width, SortMode = DataGridViewColumnSortMode.NotSortable };
            if (font != null) c.DefaultCellStyle.Font = font;
            _grid.Columns.Add(c);
            return c;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LoadRows();
            _txtSearch.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                else Close();
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.F5) { LoadRows(); e.Handled = true; }
            else if (e.KeyData == (Keys.Control | Keys.F)) { _txtSearch.Focus(); _txtSearch.SelectAll(); e.Handled = true; }
        }

        private void ShowStudent(string id, string name)
        {
            _studentId = id;
            _studentName = name;
            UpdateSubtitle();
            ShowRows();
        }

        private void UpdateSubtitle()
        {
            _btnAll.Visible = _studentId != null;
            Subtitle = _studentId == null
                ? Lang.T("Every student") + "  ·  " + _historyPath
                : _studentId + (string.IsNullOrWhiteSpace(_studentName) ? "" : "  ·  " + _studentName.Trim());
        }

        // ===================== Data =====================

        private void LoadRows()
        {
            _loadError = null;
            try
            {
                _all = RfidCardWriter.LoadHistory(_path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _all = new List<RfidHistoryRecord>();
                _loadError = ex.Message;
            }
            // The card each student has now, for the summary. A RFID file that cannot be read only leaves that out.
            _cardNow = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (RfidRecord r in RfidCardWriter.Load(_path))
                    if (!string.IsNullOrWhiteSpace(r.StudentId) && !string.IsNullOrWhiteSpace(r.RfidUid)) _cardNow[r.StudentId.Trim()] = r.RfidUid;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) { }
            ShowRows();
        }

        private void ShowRows()
        {
            string q = _txtSearch.Text.Trim();
            IEnumerable<RfidHistoryRecord> rows = _all;
            if (_studentId != null) rows = rows.Where(r => string.Equals(r.StudentId, _studentId, StringComparison.OrdinalIgnoreCase));
            if (q.Length > 0) rows = rows.Where(r => Matches(r, q));
            // Newest first; rows of the same second keep the file order, newest last written first.
            List<RfidHistoryRecord> shown = rows.Reverse().ToList();

            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (RfidHistoryRecord r in shown)
            {
                int i = _grid.Rows.Add(
                    r.ChangedAt.HasValue ? r.ChangedAt.Value.ToString(DateTimeFormat) : r.ChangedAtText,
                    r.StudentId,
                    StudentName(r),
                    Lang.T(ChangeText(r)),
                    r.OldUid,
                    r.NewUid,
                    ReasonText(r),
                    r.Note,
                    r.ChangedBy + (string.IsNullOrEmpty(r.Computer) ? "" : " @ " + r.Computer));
                DataGridViewRow row = _grid.Rows[i];
                row.Tag = r;
                if (r.Blocked)
                {
                    // Still blocked as lost: the card number and the reason in red.
                    row.Cells[4].Style.ForeColor = Theme.Danger;
                    row.Cells[6].Style.ForeColor = Theme.Danger;
                    row.Cells[6].Style.Font = _bold;
                }
            }
            _grid.ResumeLayout();

            _lblEmpty.Visible = shown.Count == 0;
            _lblEmpty.ForeColor = _loadError != null ? Theme.Danger : Theme.TextSoft;
            _lblEmpty.Text = _loadError != null ? Lang.T("Could not read the RFID card history file:") + "\n" + _historyPath + "\n\n" + _loadError
                : q.Length > 0 ? Lang.F("No card change matches “{0}”.", q)
                : _studentId != null ? Lang.F("No card change has been recorded for {0}.", _studentId) + "\n\n" +
                                       Lang.T("Changes are recorded when a card is replaced or deleted.")
                : Lang.T("No card change has been recorded yet.") + "\n\n" + Lang.T("Changes are recorded when a card is replaced or deleted.");

            UpdateSummary(shown);
        }

        private void UpdateSummary(List<RfidHistoryRecord> shown)
        {
            int blocked = shown.Count(r => r.Blocked);
            if (_studentId != null)
            {
                string now;
                _cardNow.TryGetValue(_studentId, out now);
                int lost = shown.Count(r => r.Reason == RfidReplacement.Lost);
                _lblSummary.Text = Lang.F("Card now: {0}", string.IsNullOrEmpty(now) ? Lang.T("none") : now) + "   ·   " +
                                   Lang.F("{0} change(s)", shown.Count) + "   ·   " +
                                   Lang.F("{0} card(s) lost, {1} still blocked", lost, blocked);
            }
            else
            {
                _lblSummary.Text = Lang.F("{0} change(s)", shown.Count) + "   ·   " +
                                   Lang.F("{0} card(s) blocked as lost", blocked) + "   ·   " +
                                   Lang.T("Double-click a row to see that student only.");
            }
        }

        private static string StudentName(RfidHistoryRecord r)
        {
            string en = (r.NameEn ?? "").Trim(), kh = (r.NameKh ?? "").Trim();
            return en.Length > 0 && kh.Length > 0 ? en + "  ·  " + kh : en + kh;
        }

        /// <summary>Replaced (old and new card), Deleted (no new card) or Saved again (an Unblocked row: no old card).</summary>
        private static string ChangeText(RfidHistoryRecord r)
        {
            if (string.IsNullOrEmpty(r.OldUid)) return "Saved again";
            if (string.IsNullOrEmpty(r.NewUid)) return "Deleted";
            return "Replaced";
        }

        /// <summary>The reason as the app shows it (in its language); a card still blocked says so.</summary>
        private static string ReasonText(RfidHistoryRecord r)
        {
            string text;
            switch (r.Reason ?? "")
            {
                case RfidReplacement.Lost: text = r.Blocked ? "Lost · blocked" : "Lost"; break;
                case RfidReplacement.Damaged: text = "Damaged"; break;
                case RfidReplacement.Reprint: text = "Reprinted"; break;
                case RfidReplacement.Correction: text = "Correction"; break;
                case RfidReplacement.Left: text = "Left or graduated"; break;
                case RfidReplacement.Other: text = "Other"; break;
                case RfidReplacement.Unblocked: text = "Unblocked by an administrator"; break;
                case "": return "—";
                default: return r.Reason;   // typed in Excel
            }
            return Lang.T(text);
        }

        private static bool Matches(RfidHistoryRecord r, string q)
        {
            string card = Card(q);
            return Has(r.StudentId, q) || Has(r.NameEn, q) || Has(r.NameKh, q) || Has(r.Note, q) || Has(r.ChangedBy, q) ||
                   Has(r.Reason, q) || Has(ReasonText(r), q) ||
                   (card.Length > 0 && (Has(Card(r.OldUid), card) || Has(Card(r.NewUid), card)));
        }

        /// <summary>A card number without ":" "-" or spaces, so 04:A1:B2 finds 04A1B2.</summary>
        private static string Card(string text)
        {
            return new string((text ?? "").Where(ch => ch != ':' && ch != '-' && !char.IsWhiteSpace(ch)).ToArray());
        }

        private static bool Has(string value, string q)
        {
            return value != null && value.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OpenFile()
        {
            if (!File.Exists(_historyPath))
            {
                AppDialog.Show(this, Lang.T("No card change has been recorded yet, so the history file does not exist:") + "\n" + _historyPath,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(_historyPath) { UseShellExecute = true });
                AppDialog.Show(this, Lang.T("Close the history file in Excel before replacing or deleting a card: Excel locks it, " +
                                            "so cards cannot be replaced or deleted while it is open."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is IOException)
            {
                AppDialog.Show(this, Lang.T("Could not open the file:") + " " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
