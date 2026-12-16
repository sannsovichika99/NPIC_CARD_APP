using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>A coloured part of a SQL text (<see cref="SqlEditorBox.Spans"/>).</summary>
    internal struct SqlSpan
    {
        public SqlSpan(int start, int length, Color color, bool bold = false, bool italic = false)
        {
            Start = start;
            Length = length;
            Color = color;
            Bold = bold;
            Italic = italic;
        }

        public readonly int Start, Length;
        public readonly Color Color;
        public readonly bool Bold, Italic;
    }

    /// <summary>
    /// Text box for a SQL filter that colours the SQL while it is typed: keywords (WHERE, AND, ORDER BY…) in bold blue,
    /// functions (LEN, UPPER…) violet, columns of the data teal, 'text' and #dates# red-brown, numbers green, operators
    /// soft grey, -- comments green italic, and commands a filter cannot run (DELETE, JOIN…) red. Colours suit the light
    /// and the dark theme.
    /// <para>Only colour, bold and italic are set, never the font face, so Khmer keeps the font Windows picks for it.
    /// RichEdit's own undo would also undo the colouring, so the box keeps its own Undo / Redo (Ctrl+Z, Ctrl+Y) of the text;
    /// Paste inserts plain text, and the RichEdit formatting shortcuts (Ctrl+B, Ctrl+E…) are switched off.</para>
    /// <para>ID list… (Ctrl+Shift+I, right-click) edits a <c>[NPIC-ID] IN ('…', '…')</c> list in a popup, one ID per line
    /// (<see cref="IdListForm"/>).</para>
    /// <para>Tag (Ctrl+Shift+T, right-click) filters by student tag: it lists the tags of the tag list and puts
    /// <c>HasTag('Paid')</c>, <c>NOT HasTag('Paid')</c>, <c>Tags IS NOT NULL</c> (any tag) or <c>Tags IS NULL</c> (no tag) at
    /// the cursor, joined with AND; with the cursor in such a condition, it is replaced (<see cref="StudentSqlFilter"/>).</para>
    /// </summary>
    internal sealed class SqlEditorBox : ModernRichTextBox
    {
        // ---- Colours (light, dark) ----
        public static readonly Color KeywordColor  = Pick(0, 84, 196,     110, 168, 255);
        public static readonly Color FunctionColor = Pick(150, 40, 180,   206, 145, 236);
        public static readonly Color ColumnColor   = Pick(0, 122, 138,    94, 210, 222);
        public static readonly Color StringColor   = Pick(176, 52, 30,    236, 150, 110);
        public static readonly Color NumberColor   = Pick(16, 128, 70,    150, 214, 140);
        public static readonly Color CommentColor  = Pick(96, 140, 90,    120, 160, 110);
        public static readonly Color BlockedColor  = Theme.Danger;

        private static Color Pick(int lr, int lg, int lb, int dr, int dg, int db)
        {
            return Theme.Dark ? Color.FromArgb(dr, dg, db) : Color.FromArgb(lr, lg, lb);
        }

        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SELECT", "DISTINCT", "TOP", "FROM", "WHERE", "ORDER", "BY", "ASC", "DESC", "LIMIT",
            "AND", "OR", "NOT", "LIKE", "IN", "IS", "NULL", "BETWEEN", "TRUE", "FALSE"
        };

        private static readonly HashSet<string> Functions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "LEN", "LENGTH", "CHAR_LENGTH", "UPPER", "LOWER", "UCASE", "LCASE", "ISNULL", "IIF", "SUBSTRING", "TRIM", "CONVERT",
            "HASTAG", "HAS_TAG"
        };

        /// <summary>Words StudentSqlFilter refuses: shown in red so the problem is seen where it is.</summary>
        private static readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "GROUP", "HAVING", "JOIN", "UNION", "INSERT", "UPDATE", "DELETE", "DROP", "ALTER", "CREATE", "TRUNCATE", "EXEC", "EXECUTE"
        };

        private static readonly Regex Token = new Regex(
            @"(?<comment>--[^\n]*|/\*.*?(?:\*/|$))" +
            @"|(?<string>'(?:[^']|'')*'?)" +
            @"|(?<column>\[[^\]\n]*\]?)" +
            @"|(?<date>#[^#\n]*#)" +
            @"|(?<number>(?<![\p{L}\p{M}\p{N}_])\d+(?:\.\d+)?)" +
            @"|(?<word>[\p{L}_][\p{L}\p{M}\p{N}_]*(?:-[\p{L}\p{N}_][\p{L}\p{M}\p{N}_]*)*)" +
            @"|(?<op><>|!=|<=|>=|==|[=<>*%+\-/(),;])",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);

        /// <summary>A list condition: <c>column [NOT] IN ( … )</c>; 'text' in the list may hold brackets and commas.</summary>
        private static readonly Regex InList = new Regex(
            @"(?<column>\[[^\]\n]*\]|[\p{L}_][\p{L}\p{M}\p{N}_]*(?:-[\p{L}\p{N}_][\p{L}\p{M}\p{N}_]*)*)" +
            @"\s+(?<not>NOT\s+)?IN\s*\((?<list>(?:'(?:[^']|'')*'|[^()'])*)\)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex OrderBy = new Regex(@"\bORDER\s+BY\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>A tag condition the Tag menu puts in the text: [NOT] HasTag('…'), Tags IS [NOT] NULL.</summary>
        private static readonly Regex TagCondition = new Regex(
            @"(?:\bNOT\s+)?(?<![\p{L}\p{M}\p{N}_])HAS_?TAG\s*\(\s*'(?:[^']|'')*'\s*\)" +
            @"|(?<![\p{L}\p{M}\p{N}_\[])Tags\s+IS\s+(?:NOT\s+)?NULL\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private const int WM_SETREDRAW = 0x000B;
        private const int EM_SETCHARFORMAT = 0x0444, EM_SETEVENTMASK = 0x0445, EM_SETUNDOLIMIT = 0x0452;
        private const int EM_GETSCROLLPOS = 0x04DD, EM_SETSCROLLPOS = 0x04DE;
        private const int SCF_SELECTION = 0x0001, SCF_ALL = 0x0004;
        private const uint CFM_BOLD = 0x1, CFM_ITALIC = 0x2, CFM_UNDERLINE = 0x4, CFM_COLOR = 0x40000000;
        private const uint CFE_BOLD = 0x1, CFE_ITALIC = 0x2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CHARFORMAT
        {
            public int cbSize;
            public uint dwMask;
            public uint dwEffects;
            public int yHeight;
            public int yOffset;
            public int crTextColor;
            public byte bCharSet;
            public byte bPitchAndFamily;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szFaceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref CHARFORMAT lParam);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);

        private sealed class State
        {
            public string Text;
            public int Start, Length;
        }

        private readonly List<State> _history = new List<State>();
        private int _at = -1;                       // the entry of _history the text is at now
        private DateTime _lastEdit = DateTime.MinValue;
        private bool _coloring, _restoring;
        private Func<string, bool> _isColumn = name => false;
        private readonly ContextMenuStrip _tagMenu;   // Ctrl+Shift+T: the Tag menu at the cursor

        public SqlEditorBox()
        {
            Multiline = true;
            DetectUrls = false;
            AcceptsTab = false;
            WordWrap = true;
            HideSelection = false;
            ScrollBars = RichTextBoxScrollBars.Vertical;
            ContextMenuStrip = ThemedMenu.Create();
            ContextMenuStrip.Opening += (s, e) => FillContextMenu();
            _tagMenu = ThemedMenu.Create();
            _tagMenu.Opening += (s, e) => FillTagItems(_tagMenu.Items);
        }

        /// <summary>True for a name that is a column of the data (without [brackets]): it is coloured as a column.</summary>
        public Func<string, bool> IsColumn
        {
            get { return _isColumn; }
            set
            {
                _isColumn = value ?? (name => false);
                Highlight();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && ContextMenuStrip != null) ContextMenuStrip.Dispose();
            if (disposing) _tagMenu.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SendMessage(Handle, EM_SETUNDOLIMIT, IntPtr.Zero, IntPtr.Zero);   // our own undo (see Record)
            _history.Clear();
            _at = -1;
            Record(false);
            Highlight();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (_coloring) return;   // only formatting changed
            if (!_restoring) Record(true);
            Highlight();
            base.OnTextChanged(e);
        }

        // ===================== Keys and menu =====================

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.Z: Undo(); return true;
                case Keys.Control | Keys.Y:
                case Keys.Control | Keys.Shift | Keys.Z: Redo(); return true;
                case Keys.Control | Keys.V:
                case Keys.Shift | Keys.Insert: PastePlain(); return true;
                case Keys.Control | Keys.Shift | Keys.I: EditIdList(); return true;
                case Keys.Control | Keys.Shift | Keys.T: ShowTagMenu(); return true;
                // RichEdit formatting shortcuts (bold, alignment, line spacing…): nothing to format in SQL
                case Keys.Control | Keys.B:
                case Keys.Control | Keys.I:
                case Keys.Control | Keys.U:
                case Keys.Control | Keys.L:
                case Keys.Control | Keys.E:
                case Keys.Control | Keys.R:
                case Keys.Control | Keys.J:
                case Keys.Control | Keys.D1:
                case Keys.Control | Keys.D2:
                case Keys.Control | Keys.D5:
                case Keys.Control | Keys.Shift | Keys.A:
                case Keys.Control | Keys.Shift | Keys.L:
                case Keys.Control | Keys.Shift | Keys.Oemcomma:
                case Keys.Control | Keys.Shift | Keys.OemPeriod:
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void FillContextMenu()
        {
            ToolStripItemCollection items = ContextMenuStrip.Items;
            items.Clear();
            bool selected = SelectionLength > 0;
            items.Add(ThemedMenu.Item(Lang.T("Undo") + "\tCtrl+Z", Undo, _at > 0));
            items.Add(ThemedMenu.Item(Lang.T("Redo") + "\tCtrl+Y", Redo, _at < _history.Count - 1));
            items.Add(new ToolStripSeparator());
            items.Add(ThemedMenu.Item(Lang.T("Cut") + "\tCtrl+X", Cut, selected && !ReadOnly));
            items.Add(ThemedMenu.Item(Lang.T("Copy") + "\tCtrl+C", Copy, selected));
            items.Add(ThemedMenu.Item(Lang.T("Paste") + "\tCtrl+V", PastePlain, !ReadOnly && Clipboard.ContainsText()));
            items.Add(new ToolStripSeparator());
            items.Add(ThemedMenu.Item(Lang.T("Select all") + "\tCtrl+A", SelectAll, TextLength > 0));
            items.Add(new ToolStripSeparator());
            items.Add(ThemedMenu.Item(Lang.T("ID list…") + "\tCtrl+Shift+I", EditIdList, !ReadOnly));

            // Filled when it opens, after the menu is translated: tag names are the user's own text
            ToolStripMenuItem tags = ThemedMenu.SubMenu(Lang.T("Tag"), !ReadOnly);
            tags.ShortcutKeyDisplayString = "Ctrl+Shift+T";
            tags.DropDownItems.Add(new ToolStripMenuItem("…") { Enabled = false });
            tags.DropDownOpening += (s, e) => FillTagItems(tags.DropDownItems);
            items.Add(tags);
        }

        // ===================== Tags =====================

        /// <summary>Ctrl+Shift+T: the Tag menu just below the cursor.</summary>
        private void ShowTagMenu()
        {
            if (ReadOnly || !IsHandleCreated) return;
            Point at = GetPositionFromCharIndex(SelectionStart);   // RichEdit also gives the end of the text
            at.Y += Font.Height + 2;
            Rectangle client = ClientRectangle;
            at = new Point(Math.Max(0, Math.Min(at.X, client.Width - 8)), Math.Max(0, Math.Min(at.Y, client.Height - 4)));
            _tagMenu.Show(this, at);
        }

        /// <summary>
        /// The Tag menu: each tag of the tag list (HasTag('…')), Without the tag ▸ (NOT HasTag('…')), Any tag, No tag.
        /// Tag names are shown as they are, never translated.
        /// </summary>
        private void FillTagItems(ToolStripItemCollection items)
        {
            items.Clear();
            bool can = !ReadOnly;
            List<string> tags = null;
            try
            {
                tags = StudentTags.LoadTagList();
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is System.IO.InvalidDataException || ex is UnauthorizedAccessException)
            {
                items.Add(ThemedMenu.Item(Lang.T("The tag list could not be read"), () => { }, false));
            }

            if (tags != null && tags.Count == 0)
                items.Add(ThemedMenu.Item(Lang.T("No tags in the tag list yet"), () => { }, false));
            else if (tags != null)
            {
                items.Add(ThemedMenu.Header(Lang.T("HAS THE TAG")));
                foreach (string tag in tags)
                {
                    string t = tag;
                    items.Add(ThemedMenu.Item(t.Replace("&", "&&"), () => UseTagCondition(HasTag(t, false)), can));
                }
                ToolStripMenuItem without = ThemedMenu.SubMenu(Lang.T("Without the tag"), can);
                foreach (string tag in tags)
                {
                    string t = tag;
                    without.DropDownItems.Add(ThemedMenu.Item(t.Replace("&", "&&"), () => UseTagCondition(HasTag(t, true)), can));
                }
                items.Add(new ToolStripSeparator());
                items.Add(without);
            }
            items.Add(new ToolStripSeparator());
            items.Add(ThemedMenu.Item(Lang.T("Any tag") + "\tTags IS NOT NULL",
                () => UseTagCondition(StudentSqlFilter.TagsColumn + " IS NOT NULL"), can));
            items.Add(ThemedMenu.Item(Lang.T("No tag") + "\tTags IS NULL",
                () => UseTagCondition(StudentSqlFilter.TagsColumn + " IS NULL"), can));
        }

        /// <summary>HasTag('Paid'), or NOT HasTag('Paid').</summary>
        private static string HasTag(string tag, bool without)
        {
            return (without ? "NOT " : "") + "HasTag(" + StudentSqlFilter.Literal(tag) + ")";
        }

        /// <summary>
        /// Puts a tag condition in the text: in place of the tag condition the cursor is in (HasTag('Paid') → HasTag('Card
        /// given')), else like a new ID list (in place of the selection, else at the cursor before ORDER BY, joined with AND).
        /// </summary>
        private void UseTagCondition(string clause)
        {
            if (ReadOnly || !IsHandleCreated) return;
            int start = SelectionStart, length = SelectionLength;
            foreach (Match m in TagCondition.Matches(Text))
            {
                if (start >= m.Index && start + length <= m.Index + m.Length)
                {
                    ReplaceRange(m.Index, m.Length, clause);
                    return;
                }
            }
            InsertCondition(clause, start, length);
        }

        // ===================== ID list =====================

        /// <summary>
        /// ID list… (Ctrl+Shift+I): opens the <c>column IN ( … )</c> list at the cursor in a popup, one value per line, and
        /// writes it back when the popup closes with OK. With no list at the cursor, selected text (IDs pasted from Excel…)
        /// becomes the list of a new <c>[NPIC-ID] IN ( … )</c>, put in place of the selection, else at the cursor (before
        /// ORDER BY, joined with AND to the condition before it).
        /// </summary>
        public void EditIdList()
        {
            if (ReadOnly || !IsHandleCreated) return;
            string text = Text;
            int start = SelectionStart, length = SelectionLength;
            Match list = null;
            foreach (Match m in InList.Matches(text))
            {
                // the cursor in the condition, or the selection inside it or around it
                bool inside = start >= m.Index && start + length <= m.Index + m.Length;
                bool around = length > 0 && start <= m.Index && start + length >= m.Index + m.Length;
                if (inside || around) { list = m; break; }
            }

            string column, values;
            bool exclude;
            if (list != null)
            {
                column = list.Groups["column"].Value;
                exclude = list.Groups["not"].Success;
                values = IdListForm.ToLines(list.Groups["list"].Value);
            }
            else
            {
                column = StudentSqlFilter.QuoteIfNeeded(StudentColumns.StudentId);
                exclude = false;
                values = length > 0 ? SelectedText : "";
            }

            string clause = IdListForm.Ask(FindForm(), column, exclude, values, list != null);
            if (clause == null) return;

            if (list != null) ReplaceRange(list.Index, list.Length, clause);
            else InsertCondition(clause, start, length);
        }

        /// <summary>
        /// A new condition in place of the selection, else at the cursor (before ORDER BY when the cursor is after it), joined
        /// with AND to the condition before it and the one after it.
        /// </summary>
        private void InsertCondition(string clause, int start, int length)
        {
            string text = Text;
            if (length == 0)
            {
                // At the end of "gen_no = 15 ORDER BY name_en" the condition belongs before ORDER BY
                Match order = OrderBy.Match(text);
                if (order.Success && order.Index < start)
                {
                    start = order.Index;
                    while (start > 0 && char.IsWhiteSpace(text[start - 1])) start--;
                }
            }
            string before = text.Substring(0, start).TrimEnd();
            string after = text.Substring(start + length).TrimStart();
            Match last = Regex.Match(before, @"[\p{L}_]+$");
            bool joined = before.Length == 0 || before.EndsWith("(") ||
                          Regex.IsMatch(last.Value, "^(AND|OR|NOT|WHERE)$", RegexOptions.IgnoreCase);
            if (!joined) clause = "AND " + clause;
            if (before.Length > 0 && start > 0 && !char.IsWhiteSpace(text[start - 1])) clause = " " + clause;
            if (after.Length > 0)
            {
                bool next = Regex.IsMatch(after, @"^(AND|OR|ORDER|\))", RegexOptions.IgnoreCase);
                clause += next ? " " : " AND ";
            }
            ReplaceRange(start, length, clause);
        }

        /// <summary>Puts <paramref name="text"/> in place of the range, as an undo step of its own.</summary>
        private void ReplaceRange(int start, int length, string text)
        {
            _lastEdit = DateTime.MinValue;
            Select(start, length);
            SelectedText = text;
            _lastEdit = DateTime.MinValue;
            Focus();
        }

        /// <summary>Pastes the clipboard as plain text (no fonts or colours from Word, a web page…).</summary>
        private void PastePlain()
        {
            if (ReadOnly || !Clipboard.ContainsText()) return;
            string text = Clipboard.GetText(TextDataFormat.UnicodeText).Replace("\r\n", "\n").Replace('\r', '\n');
            _lastEdit = DateTime.MinValue;   // a paste is an undo step of its own
            SelectedText = text;
            _lastEdit = DateTime.MinValue;
        }

        // ===================== Undo / Redo =====================

        /// <summary>
        /// Remembers the text as it is now. Typing within a second of the last change joins that undo step, so Ctrl+Z
        /// takes back a word or a phrase rather than one letter.
        /// </summary>
        private void Record(bool join)
        {
            if (!IsHandleCreated) return;
            var state = new State { Text = Text, Start = SelectionStart, Length = SelectionLength };
            if (_at >= 0 && _history[_at].Text == state.Text) return;
            if (_at < _history.Count - 1) _history.RemoveRange(_at + 1, _history.Count - _at - 1);   // no redo after a change
            DateTime now = DateTime.UtcNow;
            // Typing is one character more or less; an example, a column inserted or a paste is a step of its own
            bool typed = _at >= 0 && Math.Abs(state.Text.Length - _history[_at].Text.Length) <= 1;
            if (join && typed && _at > 0 && (now - _lastEdit).TotalMilliseconds < 1000) _history[_at] = state;
            else
            {
                _history.Add(state);
                _at = _history.Count - 1;
                if (_history.Count > 200)
                {
                    _history.RemoveAt(0);
                    _at--;
                }
            }
            _lastEdit = typed ? now : DateTime.MinValue;   // the typing after a bigger change starts a new step
        }

        public new void Undo()
        {
            if (_at <= 0) return;
            Restore(_history[--_at]);
        }

        public new void Redo()
        {
            if (_at >= _history.Count - 1) return;
            Restore(_history[++_at]);
        }

        private void Restore(State state)
        {
            _restoring = true;
            try
            {
                Text = state.Text;
                Select(Math.Min(state.Start, TextLength), state.Length);
            }
            finally
            {
                _restoring = false;
            }
            _lastEdit = DateTime.MinValue;   // the next typing starts a new step
        }

        // ===================== Colours =====================

        /// <summary>Colours the whole text again; the selection and the scroll position stay as they are.</summary>
        public void Highlight()
        {
            if (!IsHandleCreated || _coloring) return;
            _coloring = true;
            int start = SelectionStart, length = SelectionLength;
            var scroll = new POINT();
            SendMessage(Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref scroll);
            IntPtr events = SendMessage(Handle, EM_SETEVENTMASK, IntPtr.Zero, IntPtr.Zero);
            SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                Format(SCF_ALL, ForeColor, false, false);
                foreach (SqlSpan span in Spans(Text, _isColumn))
                {
                    Select(span.Start, span.Length);
                    Format(SCF_SELECTION, span.Color, span.Bold, span.Italic);
                }
                Select(start, length);
            }
            finally
            {
                SendMessage(Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref scroll);
                SendMessage(Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                SendMessage(Handle, EM_SETEVENTMASK, IntPtr.Zero, events);
                _coloring = false;
                Invalidate();
            }
        }

        // ===================== Tokens (also drawn by the script cards) =====================

        /// <summary>
        /// The coloured parts of <paramref name="text"/>, in order; text between them keeps the normal colour.
        /// <paramref name="isColumn"/> says which names are columns of the data (null = none known).
        /// </summary>
        public static List<SqlSpan> Spans(string text, Func<string, bool> isColumn)
        {
            var spans = new List<SqlSpan>();
            text = text ?? "";
            Func<string, bool> column = isColumn ?? (name => false);
            foreach (Match m in Token.Matches(text))
            {
                if (m.Groups["comment"].Success) spans.Add(new SqlSpan(m.Index, m.Length, CommentColor, false, true));
                else if (m.Groups["string"].Success || m.Groups["date"].Success) spans.Add(new SqlSpan(m.Index, m.Length, StringColor));
                else if (m.Groups["column"].Success) spans.Add(new SqlSpan(m.Index, m.Length, ColumnColor));
                else if (m.Groups["number"].Success) spans.Add(new SqlSpan(m.Index, m.Length, NumberColor));
                else if (m.Groups["op"].Success) spans.Add(new SqlSpan(m.Index, m.Length, Theme.TextSoft));
                else Word(spans, text, m.Index, m.Value, column);
            }
            return spans;
        }

        /// <summary>A name: keyword, function (before "("), refused command or column; NPIC-ID is one word when it is a column.</summary>
        private static void Word(List<SqlSpan> spans, string text, int index, string word, Func<string, bool> isColumn)
        {
            if (word.IndexOf('-') > 0 && !isColumn(word))
            {
                // gen_no-1 or name_en-x: the parts on their own
                int at = 0;
                foreach (string part in word.Split('-'))
                {
                    if (part.Length > 0)
                    {
                        long n;
                        if (long.TryParse(part, out n)) spans.Add(new SqlSpan(index + at, part.Length, NumberColor));
                        else Word(spans, text, index + at, part, isColumn);
                    }
                    if (at + part.Length < word.Length) spans.Add(new SqlSpan(index + at + part.Length, 1, Theme.TextSoft));
                    at += part.Length + 1;
                }
                return;
            }

            int next = index + word.Length;
            while (next < text.Length && (text[next] == ' ' || text[next] == '\t')) next++;
            bool call = next < text.Length && text[next] == '(';

            if (call && Functions.Contains(word)) spans.Add(new SqlSpan(index, word.Length, FunctionColor, true, false));
            else if (Keywords.Contains(word)) spans.Add(new SqlSpan(index, word.Length, KeywordColor, true, false));
            else if (Blocked.Contains(word)) spans.Add(new SqlSpan(index, word.Length, BlockedColor, true, false));
            else if (isColumn(word)) spans.Add(new SqlSpan(index, word.Length, ColumnColor));
        }

        /// <summary>Colour, bold and italic only: the font face stays as RichEdit chose it (Khmer keeps its font).</summary>
        private void Format(int scope, Color color, bool bold, bool italic)
        {
            var cf = new CHARFORMAT
            {
                cbSize = Marshal.SizeOf(typeof(CHARFORMAT)),
                dwMask = CFM_COLOR | CFM_BOLD | CFM_ITALIC | CFM_UNDERLINE,
                dwEffects = (bold ? CFE_BOLD : 0) | (italic ? CFE_ITALIC : 0),
                crTextColor = ColorTranslator.ToWin32(color),
                szFaceName = ""
            };
            SendMessage(Handle, EM_SETCHARFORMAT, (IntPtr)scope, ref cf);
        }
    }

    /// <summary>
    /// ID list… of the SQL editor: the values of a <c>column IN ( … )</c> condition one per line, so a column of IDs can be
    /// pasted from Excel as it is. Commas, semicolons, spaces and tabs separate values too; 'quotes' are optional (needed only
    /// for a value with a space or a comma). Repeated values are dropped. OK gives <c>[NPIC-ID] IN ('NPIC26176','NPIC26177')</c>.
    /// </summary>
    internal sealed class IdListForm : ModalForm
    {
        /// <summary>One value: 'quoted' (quotes doubled inside), "quoted", or a run without separators.</summary>
        private static readonly Regex Item = new Regex(@"'(?:[^']|'')*'?|""[^""]*""?|[^\s,;'""]+", RegexOptions.CultureInvariant);
        private static readonly Regex Bare = new Regex(@"^[^\s,;'""]+$", RegexOptions.CultureInvariant);

        private readonly TextBox _txtColumn, _txtIds;
        private readonly CheckBox _chkExclude;
        private readonly Label _lblCount;
        private readonly Button _btnOk;

        private IdListForm(string column, bool exclude, string values, bool editing)
        {
            Text = "ID list";
            Subtitle = "Paste or type the IDs: one per line, or separated by commas or spaces";
            Glyph = Theme.IcoList;
            DimOwner = false;   // the SQL editor behind already dims the main window
            Size = new Size(560, 540);
            MinimumSize = new Size(440, 380);
            Font = new Font(CardFonts.UI, 9.75f);

            var lblColumn = new Label
            {
                AutoSize = true, Text = "Column", ForeColor = Theme.TextSoft, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0)
            };
            _txtColumn = Lang.Keep(new TextBox
            {
                Width = 180, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 10.5f), Text = column ?? "",
                BackColor = Theme.Surface, ForeColor = Theme.TextMain, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 16, 0)
            });
            _chkExclude = new CheckBox
            {
                AutoSize = true, Text = "Leave these out (NOT IN)", Checked = exclude, ForeColor = Theme.TextMain,
                Anchor = AnchorStyles.Left, Margin = new Padding(0)
            };
            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                Margin = new Padding(0, 0, 0, 10), Padding = new Padding(0)
            };
            top.Controls.AddRange(new Control[] { lblColumn, _txtColumn, _chkExclude });
            _txtColumn.TextChanged += (s, e) => { if (_btnOk != null) Count(); };   // NPIC-ID quotes numbers, other columns not

            var lblIds = new Label
            {
                AutoSize = true, Text = "IDs — one per line (a column copied from Excel works as it is)", ForeColor = Theme.TextSoft,
                Margin = new Padding(0, 0, 0, 4)
            };
            _txtIds = Lang.Keep(new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, WordWrap = false,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 11f), Text = ToLines(values),
                BackColor = Theme.Surface, ForeColor = Theme.TextMain, Margin = new Padding(0, 0, 0, 6)
            });
            _txtIds.TextChanged += (s, e) => Count();
            _txtIds.KeyDown += OnIdsKeyDown;
            _lblCount = new Label { AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(0) };

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(20, 14, 20, 10), BackColor = Theme.Surface
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.Controls.Add(top, 0, 0);
            body.Controls.Add(lblIds, 0, 1);
            body.Controls.Add(_txtIds, 0, 2);
            body.Controls.Add(_lblCount, 0, 3);

            var footer = ModalUi.Footer();
            _btnOk = ModalUi.Button(editing ? "Update list" : "Insert", PillKind.Primary, (s, e) => Accept());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(_btnOk);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            CancelButton = cancel;   // no AcceptButton: Enter makes a new line (Ctrl+Enter is OK)
            Count();
        }

        /// <summary>The condition to put in the SQL, set when the popup closes with OK.</summary>
        private string Result { get; set; }

        /// <summary>
        /// Shows the popup. <paramref name="values"/> = the IDs to start with, as text. Returns the condition
        /// (<c>column [NOT] IN ('…','…')</c>), or null when cancelled.
        /// </summary>
        public static string Ask(IWin32Window owner, string column, bool exclude, string values, bool editing)
        {
            using (var form = new IdListForm(column, exclude, values, editing))
                return form.ShowDialog(owner) == DialogResult.OK ? form.Result : null;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txtIds.Focus();
            _txtIds.SelectionStart = _txtIds.TextLength;
            _txtIds.ScrollToCaret();
        }

        private void OnIdsKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Accept();
            }
            else if (e.Control && e.KeyCode == Keys.A)
            {
                e.SuppressKeyPress = true;
                _txtIds.SelectAll();
            }
        }

        private void Accept()
        {
            int repeated;
            List<string> items = Literals(_txtIds.Text, QuoteAll(), out repeated);
            if (items.Count == 0) return;
            string column = _txtColumn.Text.Trim();
            if (column.Length == 0) column = StudentSqlFilter.QuoteIfNeeded(StudentColumns.StudentId);
            Result = column + (_chkExclude.Checked ? " NOT IN (" : " IN (") + string.Join(",", items) + ")";
            DialogResult = DialogResult.OK;
        }

        /// <summary>"6 IDs", "6 IDs · 2 repeated ones dropped", "No IDs yet".</summary>
        private void Count()
        {
            int repeated;
            int n = Literals(_txtIds.Text, QuoteAll(), out repeated).Count;
            string text = n == 0 ? Lang.T("No IDs yet") : n == 1 ? Lang.T("1 ID") : Lang.F("{0} IDs", n);
            if (repeated > 0) text += "  ·  " + (repeated == 1 ? Lang.T("1 repeated one dropped") : Lang.F("{0} repeated ones dropped", repeated));
            _lblCount.Text = text;
            _lblCount.ForeColor = n == 0 ? Theme.TextMuted : repeated > 0 ? Theme.Warning : Theme.Success;
            _btnOk.Enabled = n > 0;
        }

        /// <summary>The NPIC-ID column is text: 26176 there is '26176'. Other columns keep a bare number a number (gen_no IN (15, 16)).</summary>
        private bool QuoteAll()
        {
            string name = _txtColumn.Text.Trim();
            if (name.StartsWith("[") && name.EndsWith("]") && name.Length >= 2) name = name.Substring(1, name.Length - 2);
            return name.Length == 0 || string.Equals(StudentColumns.Find(name) ?? name, StudentColumns.StudentId, StringComparison.OrdinalIgnoreCase);
        }

        // ===================== Text ↔ list =====================

        /// <summary>
        /// The values of an IN ( … ) list, or of pasted text (one per line, commas, spaces…), one per line: quotes only where
        /// a value needs them.
        /// </summary>
        public static string ToLines(string list)
        {
            var lines = new List<string>();
            foreach (Match m in Item.Matches(list ?? ""))
            {
                string v = m.Value;
                if (v[0] == '\'')
                {
                    string inner = Unquote(v);
                    if (inner.Length == 0) continue;
                    // '15' stays quoted: unquoted it would become a number
                    lines.Add(Bare.IsMatch(inner) && !IsNumber(inner) ? inner : v);
                }
                else lines.Add(v);
            }
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// The values of <paramref name="text"/> as SQL literals, in order, each once (<paramref name="repeated"/> = how many
        /// were dropped). A bare number stays a number unless <paramref name="quoteAll"/>.
        /// </summary>
        private static List<string> Literals(string text, bool quoteAll, out int repeated)
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            repeated = 0;
            foreach (Match m in Item.Matches(text ?? ""))
            {
                string v = m.Value, sql;
                if (v[0] == '\'' || v[0] == '"')
                {
                    string inner = v[0] == '\'' ? Unquote(v) : v.Trim('"');
                    if (inner.Trim().Length == 0) continue;
                    sql = StudentSqlFilter.Literal(inner);
                }
                else sql = !quoteAll && IsNumber(v) ? v : StudentSqlFilter.Literal(v);
                if (seen.Add(sql)) list.Add(sql);
                else repeated++;
            }
            return list;
        }

        /// <summary>'O''Neil' → O'Neil (an unclosed 'text works too).</summary>
        private static string Unquote(string quoted)
        {
            string inner = quoted.Substring(1);
            if (inner.EndsWith("'") && (inner.Length - inner.TrimEnd('\'').Length) % 2 == 1) inner = inner.Substring(0, inner.Length - 1);
            return inner.Replace("''", "'");
        }

        private static bool IsNumber(string text)
        {
            decimal d;
            return decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d);
        }
    }
}
