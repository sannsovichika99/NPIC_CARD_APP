using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    internal enum SqlCompletionKind { Column, Keyword, Function, Tag }

    /// <summary>One suggestion of Ctrl+Space in the SQL editor (<see cref="SqlEditorBox"/>).</summary>
    internal sealed class SqlCompletionItem
    {
        public SqlCompletionKind Kind;
        public string Name;      // shown: [NPIC-ID], LEN(text), ORDER BY
        public string Match;     // what typing is matched against: NPIC-ID, LEN, ORDER BY
        public string Insert;    // put in the text in place of the word at the cursor
        public int Caret = -1;   // where the cursor goes in Insert (-1 = after it)
        public string Detail;    // grey text on the right, already translated
        public bool Reopen;      // show the list again after it is put in: HasTag(' → tags, FIELD( → columns
    }

    /// <summary>What Ctrl+Space suggests: the columns of the data, the keywords and functions the SQL filter takes, tags.</summary>
    internal static class SqlCompletion
    {
        /// <summary>Columns, then keywords, then functions (the order of the list when nothing is typed yet).</summary>
        public static List<SqlCompletionItem> Words(IEnumerable<SqlFilterColumnInfo> columns)
        {
            var items = new List<SqlCompletionItem>();
            foreach (SqlFilterColumnInfo c in columns ?? Enumerable.Empty<SqlFilterColumnInfo>())
                items.Add(new SqlCompletionItem
                {
                    Kind = SqlCompletionKind.Column, Name = c.SqlName, Match = c.Name, Insert = c.SqlName, Detail = ColumnDetail(c)
                });

            items.Add(Keyword("AND", "both conditions are true"));
            items.Add(Keyword("OR", "one of the conditions is true"));
            items.Add(Keyword("NOT", "the opposite of the condition"));
            items.Add(Keyword("IN", "one of a list: IN ('a', 'b')", "IN ()", 4));
            items.Add(Keyword("NOT IN", "none of a list", "NOT IN ()", 8));
            items.Add(Keyword("LIKE", "pattern: 'A%' starts with A", "LIKE ''", 6));
            items.Add(Keyword("NOT LIKE", "does not match the pattern", "NOT LIKE ''", 10));
            items.Add(Keyword("BETWEEN", "a range: BETWEEN 1 AND 5", "BETWEEN  AND ", 8));
            items.Add(Keyword("IS NULL", "empty"));
            items.Add(Keyword("IS NOT NULL", "not empty"));
            items.Add(Keyword("TRUE", "yes, for yes/no columns"));
            items.Add(Keyword("FALSE", "no, for yes/no columns"));
            items.Add(Keyword("NULL", "empty value"));
            SqlCompletionItem order = Keyword("ORDER BY", "sort by columns", "ORDER BY ", -1);
            order.Reopen = true;
            items.Add(order);
            items.Add(Keyword("ASC", "A → Z, small → big"));
            items.Add(Keyword("DESC", "Z → A, big → small"));
            items.Add(Keyword("LIMIT", "keep the first n records", "LIMIT ", -1));

            items.Add(Function("LEN", "LEN(text)", "number of letters"));
            items.Add(Function("UPPER", "UPPER(text)", "in capital letters"));
            items.Add(Function("LOWER", "LOWER(text)", "in small letters"));
            items.Add(Function("TRIM", "TRIM(text)", "without spaces at the ends"));
            items.Add(Function("SUBSTRING", "SUBSTRING(text, start, length)", "part of the text"));
            items.Add(Function("ISNULL", "ISNULL(value, other)", "the other value when it is empty"));
            items.Add(Function("IIF", "IIF(condition, yes, no)", "one of two values by a condition"));
            SqlCompletionItem convert = Function("CONVERT", "CONVERT(value, type)", "as another type, e.g. 'System.String'");
            convert.Insert = "CONVERT(, 'System.String')";
            items.Add(convert);
            SqlCompletionItem hasTag = Function("HasTag", "HasTag('tag')", "the student has the tag");
            hasTag.Insert = "HasTag('')";
            hasTag.Caret = 8;
            hasTag.Reopen = true;
            items.Add(hasTag);
            SqlCompletionItem field = Function("FIELD", "FIELD(column)", "sort in the order of a list");
            field.Reopen = true;
            items.Add(field);
            return items;
        }

        /// <summary>The columns only, each in [brackets]: after a [ typed in the editor.</summary>
        public static List<SqlCompletionItem> BracketColumns(IEnumerable<SqlFilterColumnInfo> columns)
        {
            var items = new List<SqlCompletionItem>();
            foreach (SqlFilterColumnInfo c in columns ?? Enumerable.Empty<SqlFilterColumnInfo>())
                items.Add(new SqlCompletionItem
                {
                    Kind = SqlCompletionKind.Column, Name = "[" + c.Name + "]", Match = c.Name, Insert = "[" + c.Name + "]",
                    Detail = ColumnDetail(c)
                });
            return items;
        }

        /// <summary>The tags of the tag list, inside HasTag('…') (the editor adds the ') when it is not there yet).</summary>
        public static List<SqlCompletionItem> Tags(IEnumerable<string> tags)
        {
            string detail = Lang.T("Tag");
            return (tags ?? Enumerable.Empty<string>()).Select(t => new SqlCompletionItem
            {
                Kind = SqlCompletionKind.Tag, Name = t, Match = t, Insert = t.Replace("'", "''"), Detail = detail
            }).ToList();
        }

        /// <summary>
        /// The items that fit what is typed: first those that start with it, then those with a word that starts with it
        /// (name_en for "en", HasTag for "tag"), then those that contain it; columns before keywords before functions.
        /// </summary>
        public static List<SqlCompletionItem> Filter(IEnumerable<SqlCompletionItem> items, string typed)
        {
            string p = typed ?? "";
            return items.Select(item => new { item, rank = Rank(item.Match ?? item.Name, p) })
                        .Where(x => x.rank >= 0)
                        .OrderBy(x => x.rank)
                        .ThenBy(x => (int)x.item.Kind)
                        .ThenBy(x => x.rank == 0 && p.Length > 0 ? (x.item.Match ?? x.item.Name).Length : 0)
                        .Select(x => x.item)
                        .ToList();
        }

        private static int Rank(string key, string typed)
        {
            if (typed.Length == 0) return 0;
            if (key.StartsWith(typed, StringComparison.OrdinalIgnoreCase)) return 0;
            int at = key.IndexOf(typed, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return -1;
            for (; at >= 0; at = key.IndexOf(typed, at + 1, StringComparison.OrdinalIgnoreCase))
            {
                char before = key[at - 1];
                if (before == '_' || before == '-' || before == ' ' || char.IsUpper(key[at]) && char.IsLower(before)) return 1;
            }
            return 2;
        }

        /// <summary>"number · e.g. 15", "yes/no · The photo is in the photo folder" (as the column list of the SQL filter).</summary>
        private static string ColumnDetail(SqlFilterColumnInfo c)
        {
            string kind = Lang.T(c.Kind);
            string more = c.Computed ? Lang.T(c.Description ?? "")
                        : c.Sample.Length > 0 ? Lang.F("e.g. {0}", c.Sample.Length > 24 ? c.Sample.Substring(0, 23) + "…" : c.Sample) : "";
            return more.Length > 0 ? kind + "  ·  " + more : kind;
        }

        private static SqlCompletionItem Keyword(string word, string detail, string insert = null, int caret = -1)
        {
            return new SqlCompletionItem
            {
                Kind = SqlCompletionKind.Keyword, Name = word, Match = word, Insert = insert ?? word, Caret = caret, Detail = Lang.T(detail)
            };
        }

        private static SqlCompletionItem Function(string name, string shown, string detail)
        {
            return new SqlCompletionItem
            {
                Kind = SqlCompletionKind.Function, Name = shown, Match = name, Insert = name + "()", Caret = name.Length + 1,
                Detail = Lang.T(detail)
            };
        }
    }

    /// <summary>
    /// The suggestion list of Ctrl+Space: a small window under the cursor that never takes the focus, so typing goes on
    /// in the editor (which moves the selection with ↑ ↓ and puts it in with Enter or Tab). A click puts a suggestion in.
    /// </summary>
    internal sealed class SqlCompletionPopup : Form
    {
        private const int MaxRows = 9;
        private const int CS_DROPSHADOW = 0x00020000;

        private readonly Font _nameFont, _detailFont, _badgeFont;
        private readonly int _row, _badge;
        private List<SqlCompletionItem> _items = new List<SqlCompletionItem>();
        private int _selected, _top, _hover = -1, _nameWidth;

        /// <summary>A suggestion was clicked.</summary>
        public event Action<SqlCompletionItem> Picked;

        public SqlCompletionPopup(Font editorFont)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            ControlBox = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Text = "";
            BackColor = Theme.Surface;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            _nameFont = new Font("Consolas", Math.Max(9f, editorFont.SizeInPoints - 1f));
            _detailFont = new Font(CardFonts.UI, 8.5f);
            _badgeFont = new Font(CardFonts.UI, 7f, FontStyle.Bold);
            _row = Math.Max(_nameFont.Height, _detailFont.Height) + 8;
            _badge = Math.Max(12, _row - 10);
        }

        /// <summary>From the left edge of the window to the name, so the name can stand right under the word.</summary>
        public int TextOffset { get { return 1 + 6 + _badge + 8; } }

        public int Count { get { return _items.Count; } }

        public int PageRows { get { return Math.Max(1, Math.Min(MaxRows, _items.Count) - 1); } }

        public SqlCompletionItem Selected
        {
            get { return _selected >= 0 && _selected < _items.Count ? _items[_selected] : null; }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)Native.MA_NOACTIVATE;   // a click picks a suggestion, the editor keeps the focus
                return;
            }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _nameFont.Dispose();
                _detailFont.Dispose();
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>New suggestions, the first one selected; the window takes the size they need.</summary>
        public void SetItems(List<SqlCompletionItem> items)
        {
            _items = items ?? new List<SqlCompletionItem>();
            _selected = 0;
            _top = 0;
            _hover = -1;

            int nameWidth = 0, detailWidth = 0;
            foreach (SqlCompletionItem item in _items.Take(300))
            {
                nameWidth = Math.Max(nameWidth, TextRenderer.MeasureText(item.Name, _nameFont).Width);
                detailWidth = Math.Max(detailWidth, TextRenderer.MeasureText(item.Detail ?? "", _detailFont).Width);
            }
            _nameWidth = Math.Min(nameWidth, 260);
            int width = TextOffset + _nameWidth + 16 + Math.Min(detailWidth, 300) + 10 + (_items.Count > MaxRows ? 6 : 0);
            Size = new Size(Math.Max(260, Math.Min(width, 620)), Math.Min(MaxRows, Math.Max(1, _items.Count)) * _row + 2);
            Invalidate();
        }

        /// <summary>↑ ↓ PgUp PgDn: moves the selection, scrolling it into view (it stops at the first and the last).</summary>
        public void MoveSelection(int delta)
        {
            if (_items.Count == 0) return;
            _selected = Math.Max(0, Math.Min(_items.Count - 1, _selected + delta));
            int rows = Math.Min(MaxRows, _items.Count);
            if (_selected < _top) _top = _selected;
            else if (_selected >= _top + rows) _top = _selected - rows + 1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            int rows = Math.Min(MaxRows, _items.Count);
            bool scroll = _items.Count > rows;
            int right = Width - 1 - (scroll ? 6 : 0);
            const TextFormatFlags Flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                          TextFormatFlags.EndEllipsis;

            for (int i = 0; i < rows; i++)
            {
                int index = _top + i;
                if (index >= _items.Count) break;
                SqlCompletionItem item = _items[index];
                var row = new Rectangle(1, 1 + i * _row, right - 1, _row);
                if (index == _selected)
                    using (var b = new SolidBrush(Theme.AccentSoft)) g.FillRectangle(b, row);
                else if (index == _hover)
                    using (var b = new SolidBrush(Theme.SurfaceHover)) g.FillRectangle(b, row);

                // The kind as a small coloured letter: C column, K keyword, F function, T tag
                Color color = KindColor(item.Kind);
                var badge = new Rectangle(row.X + 6, row.Y + (_row - _badge) / 2, _badge, _badge);
                using (var b = new SolidBrush(Color.FromArgb(Theme.Dark ? 70 : 38, color))) g.FillRectangle(b, badge);
                TextRenderer.DrawText(g, KindLetter(item.Kind), _badgeFont, badge, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

                int x = badge.Right + 8;
                TextRenderer.DrawText(g, item.Name, _nameFont, new Rectangle(x, row.Y, _nameWidth + 4, row.Height), Theme.TextMain, Flags);
                int detailX = x + _nameWidth + 16;
                if (!string.IsNullOrEmpty(item.Detail) && detailX < row.Right - 20)
                    TextRenderer.DrawText(g, item.Detail, _detailFont, new Rectangle(detailX, row.Y, row.Right - 8 - detailX, row.Height),
                        Theme.TextMuted, Flags);
            }

            if (scroll)
            {
                int track = rows * _row;
                int thumb = Math.Max(14, track * rows / _items.Count);
                int y = 1 + (track - thumb) * _top / Math.Max(1, _items.Count - rows);
                using (var b = new SolidBrush(Theme.Border)) g.FillRectangle(b, Width - 6, y, 4, thumb);
            }
            using (var pen = new Pen(Theme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private int IndexAt(Point p)
        {
            if (p.Y < 1) return -1;
            int index = _top + (p.Y - 1) / _row;
            return index < _items.Count && index < _top + MaxRows ? index : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = IndexAt(e.Location);
            if (index == _hover) return;
            _hover = index;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int index = IndexAt(e.Location);
            if (e.Button != MouseButtons.Left || index < 0) return;
            _selected = index;
            Invalidate();
            Action<SqlCompletionItem> picked = Picked;
            if (picked != null) picked(_items[index]);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int rows = Math.Min(MaxRows, _items.Count);
            _top = Math.Max(0, Math.Min(_items.Count - rows, _top - Math.Sign(e.Delta) * 3));
            Invalidate();
        }

        private static Color KindColor(SqlCompletionKind kind)
        {
            switch (kind)
            {
                case SqlCompletionKind.Column: return SqlEditorBox.ColumnColor;
                case SqlCompletionKind.Keyword: return SqlEditorBox.KeywordColor;
                case SqlCompletionKind.Function: return SqlEditorBox.FunctionColor;
                default: return SqlEditorBox.StringColor;
            }
        }

        private static string KindLetter(SqlCompletionKind kind)
        {
            switch (kind)
            {
                case SqlCompletionKind.Column: return "C";
                case SqlCompletionKind.Keyword: return "K";
                case SqlCompletionKind.Function: return "F";
                default: return "T";
            }
        }
    }
}
