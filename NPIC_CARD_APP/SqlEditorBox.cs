using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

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
            "LEN", "LENGTH", "CHAR_LENGTH", "UPPER", "LOWER", "UCASE", "LCASE", "ISNULL", "IIF", "SUBSTRING", "TRIM", "CONVERT"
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
}
