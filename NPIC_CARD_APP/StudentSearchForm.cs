using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Find Student" popup, opened with  /  in the main window (when no text box has the focus). It searches every loaded
    /// student the way the card-page search does (ID, name, faculty or RFID card). ↑ ↓ / Page Up / Page Down choose,
    /// Enter or a double-click shows that student's card (<see cref="Picked"/>), Esc closes.
    /// </summary>
    public class StudentSearchForm : ModalForm
    {
        private const int MaxShown = 200;   // type more to narrow the list down

        private readonly Func<string, IList<Student>> _search;
        private readonly ICollection<Student> _selected;
        private readonly int _total;
        private readonly SearchField _field;
        private readonly TextBox _box;
        private readonly ListBox _list;
        private readonly Label _lblHint;

        // CardFonts.UI (Khmer OS Siemreap when installed) has Khmer and Latin letters, like the card-page search: Segoe UI
        // (Theme.UiFont in English) has no Khmer, so Khmer names and typed Khmer came out in a mismatched fallback font.
        private static readonly Font BoxFont = new Font(CardFonts.UI, 10f);
        private static readonly Font IdFont = new Font(CardFonts.UI, 10f, FontStyle.Bold);
        private static readonly Font NameFont = new Font(CardFonts.UI, 10f);
        private static readonly Font InfoFont = new Font(CardFonts.UI, 9f);
        private static readonly Font HintFont = new Font(CardFonts.UI, 8.25f);

        // Khmer vowels and subscripts reach far above and below the Latin letters: rows are as tall as the font needs.
        private const string KhmerSample = "Ag ក្ស្ត្រ ឡើង ញ៉ុំ";
        private const int RowPad = 6;
        private static readonly int TopLine = TextRenderer.MeasureText(KhmerSample, IdFont).Height;
        private static readonly int BottomLine = TextRenderer.MeasureText(KhmerSample, InfoFont).Height;

        /// <summary>The student chosen (Enter / double-click); null when the popup was closed without one.</summary>
        public Student Picked { get; private set; }

        /// <param name="search">The matches for the text typed (all students for an empty text), in list order.</param>
        /// <param name="selected">Students already selected to print: marked with ✓.</param>
        /// <param name="total">How many students are loaded.</param>
        /// <param name="query">Text already in the search box (e.g. a name from a Telegram message); null = empty.</param>
        public StudentSearchForm(Func<string, IList<Student>> search, ICollection<Student> selected, int total, string query = null)
        {
            _search = search;
            _selected = selected ?? new Student[0];
            _total = total;

            Text = "Find Student";
            Subtitle = "Type an ID, name, faculty or RFID card  ·  Enter shows the card";
            Glyph = Theme.IcoSearch;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(680, work.Width), Math.Min(560, work.Height));
            MinimumSize = new Size(Math.Min(460, work.Width), Math.Min(340, work.Height));
            MaximizeBox = false;
            Padding = new Padding(16, 14, 16, 10);

            _field = new SearchField(BoxFont) { Dock = DockStyle.Top, Clearable = true, FocusFill = true };
            _box = _field.Box;
            _field.Height = Math.Max(40, _box.PreferredHeight + 14);   // room for Khmer typed in the box
            _box.HandleCreated += (s, e) => Lang.SetCueBanner(_box, "Search a student by ID, name, faculty or RFID card…");
            _box.TextChanged += (s, e) => Fill();
            _box.KeyDown += OnBoxKeyDown;

            var gap = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Theme.Surface };

            _list = new ListBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Math.Min(255, TopLine + BottomLine + RowPad * 2),
                BackColor = Theme.Surface, ForeColor = Theme.TextMain
            };
            _list.DrawItem += DrawItem;
            _list.DoubleClick += (s, e) => Pick();
            _list.KeyPress += OnListKeyPress;

            _lblHint = new Label
            {
                Dock = DockStyle.Bottom, Height = Math.Max(30, TextRenderer.MeasureText(KhmerSample, HintFont).Height + 10),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = HintFont, ForeColor = Theme.TextMuted, BackColor = Theme.Surface,
                Text = "↑ ↓  choose    ·    Enter  show the card    ·    Esc  close"
            };

            Controls.Add(_list);      // Fill: added first, so it takes the room the others leave
            Controls.Add(gap);
            Controls.Add(_field);
            Controls.Add(_lblHint);

            if (!string.IsNullOrEmpty(query)) _box.Text = query;   // TextChanged fills the list
            else Fill();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _box.Focus();
        }

        /// <summary>
        /// Searches for a card scanned on the phone: <paramref name="query"/> replaces the text typed and
        /// <paramref name="student"/> is chosen. Null (nobody in the list has the card) chooses none of the matches, so
        /// Enter does not show a student whose ID only looks like it.
        /// </summary>
        public void ShowScanned(string query, Student student)
        {
            _box.Text = query ?? "";
            Fill();
            if (student != null && !_list.Items.Contains(student)) _list.Items.Insert(0, student);   // past MaxShown
            _list.SelectedIndex = student == null ? -1 : _list.Items.IndexOf(student);
            _box.Focus();
            _box.SelectAll();   // typing starts a new search
        }

        /// <summary>Lists the matches of the text typed, keeping the chosen student when it still matches.</summary>
        private void Fill()
        {
            Student keep = _list.SelectedItem as Student;
            string q = (_box.Text ?? "").Trim();
            IList<Student> found = _search(q) ?? new Student[0];
            int shown = Math.Min(found.Count, MaxShown);

            _list.BeginUpdate();
            _list.Items.Clear();
            if (found.Count == 0)
                _list.Items.Add(_total == 0
                    ? Lang.T("No students loaded yet. Click Import… to load them (Ctrl+L).")
                    : Lang.F("No students match “{0}”.", q));
            for (int i = 0; i < shown; i++) _list.Items.Add(found[i]);
            if (found.Count > shown)
                _list.Items.Add(Lang.F("{0} more — type more of the ID or name to narrow the list.", (found.Count - shown).ToString("N0")));

            int at = keep == null ? -1 : _list.Items.IndexOf(keep);
            _list.SelectedIndex = shown == 0 ? -1 : at >= 0 ? at : 0;
            _list.EndUpdate();

            _field.Badge = q.Length == 0 ? null : Lang.F("{0} found", found.Count.ToString("N0"));
        }

        private int StudentCount
        {
            get { return _list.Items.Cast<object>().Count(o => o is Student); }
        }

        private void MoveBy(int delta)
        {
            int count = StudentCount;
            if (count == 0) return;
            int i = _list.SelectedIndex < 0 ? (delta > 0 ? 0 : count - 1) : _list.SelectedIndex + delta;
            _list.SelectedIndex = Math.Max(0, Math.Min(count - 1, i));
        }

        private void Pick()
        {
            var s = _list.SelectedItem as Student;
            if (s == null) return;   // a hint line ("No students match…")
            Picked = s;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void OnBoxKeyDown(object sender, KeyEventArgs e)
        {
            int page = Math.Max(1, _list.ClientSize.Height / _list.ItemHeight - 1);
            switch (e.KeyCode)
            {
                case Keys.Down: MoveBy(1); break;
                case Keys.Up: MoveBy(-1); break;
                case Keys.PageDown: MoveBy(page); break;
                case Keys.PageUp: MoveBy(-page); break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        /// <summary>Typing while the list has the focus goes on in the search box.</summary>
        private void OnListKeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar)) return;
            _box.Focus();
            _box.SelectedText = e.KeyChar.ToString();
            e.Handled = true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Enter: Pick(); return true;
                case Keys.Escape: Close(); return true;
                case Keys.Control | Keys.F: _box.Focus(); _box.SelectAll(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>One match on two lines: the ID in bold and the English name, then the Khmer name, faculty, level and generation.</summary>
        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            Graphics g = e.Graphics;
            object item = _list.Items[e.Index];
            var s = item as Student;
            bool selected = s != null && (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(selected ? Theme.AccentSoft : Theme.Surface)) g.FillRectangle(b, e.Bounds);

            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                          TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            Rectangle r = Rectangle.Inflate(e.Bounds, -12, 0);
            if (s == null)
            {
                TextRenderer.DrawText(g, item.ToString(), InfoFont, r, Theme.TextMuted, flags);
                return;
            }

            bool chosen = _selected.Contains(s);
            int right = chosen ? 30 : 0;   // room for ✓
            var top = new Rectangle(r.X, r.Y + RowPad, r.Width - right, TopLine);
            var bottom = new Rectangle(r.X, top.Bottom, r.Width - right, BottomLine);

            string id = s.StudentId ?? "";
            int idWidth = Math.Min(top.Width, TextRenderer.MeasureText(g, id, IdFont, top.Size, flags).Width);
            TextRenderer.DrawText(g, id, IdFont, new Rectangle(top.X, top.Y, idWidth, top.Height), selected ? Theme.Accent : Theme.TextMain, flags);
            TextRenderer.DrawText(g, s.NameEn ?? "", NameFont,
                new Rectangle(top.X + idWidth + 10, top.Y, Math.Max(0, top.Width - idWidth - 10), top.Height),
                selected ? Theme.Accent : Theme.TextMain, flags);

            string gen = string.IsNullOrWhiteSpace(s.Generation) ? null : Lang.F("Gen {0}", s.Generation.Trim());
            string info = string.Join("  ·  ", new[] { s.NameKh, s.Faculty, s.Level, gen }.Where(t => !string.IsNullOrWhiteSpace(t)));
            TextRenderer.DrawText(g, info, InfoFont, bottom, Theme.TextMuted, flags);

            if (chosen)
                Theme.DrawIcon(g, Theme.IcoCheck, 12f, Theme.Accent, new RectangleF(e.Bounds.Right - 34, e.Bounds.Y, 24, e.Bounds.Height));

            using (var pen = new Pen(Theme.Border))
                g.DrawLine(pen, e.Bounds.X + 12, e.Bounds.Bottom - 1, e.Bounds.Right - 12, e.Bounds.Bottom - 1);
        }
    }
}
