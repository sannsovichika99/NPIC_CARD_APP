using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Themed date-range drop-down: a rounded box with a calendar icon showing the chosen period ("Today", or
    /// "07-Nov-2026 – 07-Dec-2026"). Clicking it (or Enter, Space, F4, Alt+↓) drops down a <see cref="RangeCalendar"/>:
    /// quick choices (<see cref="AddPreset"/>) on the left, two months on the right. A quick choice applies at once; on
    /// the calendar, click the first day, then the last day. <see cref="RangeChanged"/> fires when the period changes.
    /// </summary>
    internal sealed class DateRangeField : Control
    {
        private const string IcoCalendar = "", IcoChevronDown = "";
        private const int H = 26;

        private sealed class Preset
        {
            public string Text;
            public Func<DateTime> Start, End;   // both null = no date limit ("All dates")
        }

        private readonly List<Preset> _presets = new List<Preset>();
        private int _preset = -1;           // -1 = the custom range below
        private DateTime _start = DateTime.Today, _end = DateTime.Today;
        private bool _hover, _open;
        private DateTime _closedAt;

        public event EventHandler RangeChanged;

        /// <summary>Last day that can be picked (later days are greyed out), or null for no limit.</summary>
        public DateTime? MaxDate { get; set; }

        public DateRangeField()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                     ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            Font = Theme.Small;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.DropList;
            Relayout();
        }

        /// <summary>Adds a quick choice (English, translated here). Leave both days out for "no date limit".</summary>
        public void AddPreset(string text, Func<DateTime> start = null, Func<DateTime> end = null)
        {
            _presets.Add(new Preset { Text = Lang.T(text), Start = start, End = end ?? start });
            Relayout();
        }

        /// <summary>Index of the chosen quick choice, or -1 for a range picked on the calendar.</summary>
        public int SelectedPreset
        {
            get { return _preset; }
            set
            {
                if (value < -1 || value >= _presets.Count || value == _preset) return;
                _preset = value;
                Changed();
            }
        }

        /// <summary>True when the chosen quick choice has no date limit.</summary>
        public bool IsAll { get { return _preset >= 0 && _presets[_preset].Start == null; } }

        /// <summary>First day of the period (meaningless when <see cref="IsAll"/>).</summary>
        public DateTime Start { get { return _preset >= 0 && !IsAll ? _presets[_preset].Start().Date : _start; } }

        /// <summary>Last day of the period, included (meaningless when <see cref="IsAll"/>).</summary>
        public DateTime End { get { return _preset >= 0 && !IsAll ? _presets[_preset].End().Date : _end; } }

        /// <summary>What the box shows: the quick choice's name, or the custom range.</summary>
        public string DisplayText { get { return _preset >= 0 ? _presets[_preset].Text : FormatRange(_start, _end); } }

        internal static string FormatRange(DateTime a, DateTime b)
        {
            return a == b ? AppDate.Format(a) : AppDate.Format(a) + "  –  " + AppDate.Format(b);
        }

        /// <summary>Chooses a custom range (no quick choice).</summary>
        public void SetRange(DateTime a, DateTime b)
        {
            a = a.Date;
            b = b.Date;
            if (b < a) { DateTime t = a; a = b; b = t; }
            if (_preset == -1 && a == _start && b == _end) return;
            _preset = -1;
            _start = a;
            _end = b;
            Changed();
        }

        private void Changed()
        {
            AccessibleDescription = DisplayText;
            Invalidate();
            if (RangeChanged != null) RangeChanged(this, EventArgs.Empty);
        }

        private void Relayout()
        {
            // Wide enough for the longest text, so the box does not jump when the choice changes.
            int text = TextRenderer.MeasureText(FormatRange(new DateTime(2026, 9, 28), new DateTime(2026, 12, 30)), Font).Width;
            foreach (Preset p in _presets) text = Math.Max(text, TextRenderer.MeasureText(p.Text, Font).Width);
            Size = new Size(30 + text + 26, H);
        }

        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Relayout(); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            ShowCalendar();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Enter || keyData == Keys.Down || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.F4 ||
                e.KeyData == (Keys.Alt | Keys.Down) || e.KeyCode == Keys.Down)
            {
                ShowCalendar();
                e.Handled = e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        /// <summary>Drops the quick choices and the calendar down under the field.</summary>
        public void ShowCalendar()
        {
            if (_open || !Enabled || !Visible) return;
            if ((DateTime.Now - _closedAt).TotalMilliseconds < 250) return;   // this click just closed it

            var calendar = new RangeCalendar(IsAll ? (DateTime?)null : Start, IsAll ? (DateTime?)null : End, MaxDate,
                _presets.Select(p => p.Text).ToArray(), _preset);
            var host = new ToolStripControlHost(calendar)
            {
                AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty, Size = calendar.Size
            };
            var drop = new ToolStripDropDown
            {
                Padding = Padding.Empty, AutoClose = true, DropShadowEnabled = true, BackColor = Theme.Surface
            };
            drop.Items.Add(host);

            calendar.Committed += (a, b) =>
            {
                drop.Close(ToolStripDropDownCloseReason.ItemClicked);
                SetRange(a, b);
            };
            calendar.PresetPicked += i =>
            {
                drop.Close(ToolStripDropDownCloseReason.ItemClicked);
                SelectedPreset = i;
            };
            calendar.Cancelled += (s, e) => drop.Close(ToolStripDropDownCloseReason.Keyboard);
            drop.Opened += (s, e) => Native.SetCorners(drop.Handle, true);
            drop.Closed += (s, e) =>
            {
                _closedAt = DateTime.Now;
                _open = false;
                Invalidate();
                if (!IsDisposed) Focus();
                drop.BeginInvoke(new Action(drop.Dispose));
            };

            _open = true;
            Invalidate();
            drop.Show(this, new Point(0, Height + 4));
            calendar.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            bool active = _open || (Focused && ShowFocusCues);
            var box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Theme.RoundRect(box, 8))
            {
                using (var b = new SolidBrush(_open ? Theme.AccentSoft : _hover && Enabled ? Theme.SurfaceHover : Theme.Tile))
                    g.FillPath(b, p);
                Color edge = active ? Color.FromArgb(170, Theme.Accent) : _hover && Enabled ? Theme.AccentOutline : Theme.Border;
                using (var pen = new Pen(edge)) g.DrawPath(pen, p);
            }

            Color ink = !Enabled ? Theme.TextMuted : _open ? Theme.Accent : Theme.TextMain;
            Color iconInk = !Enabled ? Theme.TextMuted : Theme.Accent;
            Theme.DrawIcon(g, IcoCalendar, 13f, iconInk, new RectangleF(6, 0, 20, Height));
            Theme.DrawText(g, DisplayText, Font, ink, new RectangleF(28, 0, Width - 28 - 22, Height));
            Theme.DrawIcon(g, IcoChevronDown, 9f, !Enabled ? Theme.TextMuted : Theme.TextSoft,
                new RectangleF(Width - 22, 1, 16, Height));
        }
    }

    /// <summary>
    /// Quick choices on the left (<see cref="PresetPicked"/>), two months side by side on the right. On the calendar the
    /// first click sets one end of the range, the second click the other end and commits (<see cref="Committed"/>);
    /// between the clicks the range follows the mouse. ‹ › buttons, the mouse wheel or PageUp / PageDown slide to other
    /// months. Keyboard: arrows move, Enter picks, Home = today, Esc = undo / close.
    /// </summary>
    internal sealed class RangeCalendar : Control
    {
        private const string IcoPrev = "", IcoNext = "", IcoCheck = "";
        private const int Pad = 14, Cell = 32, HeaderH = 34, WeekH = 24, Rows = 6, FooterH = 44, Gap = 22;
        private const int MonthW = Cell * 7, PresetRowH = 32, PresetColumnW = 156;
        private const int AnimMs = 190;

        private static readonly Font DayFont = Theme.UiFont(9f);
        private static readonly Font DayBold = Theme.UiFont(9f, false, FontStyle.Bold);
        private static readonly Font TitleFont = Theme.UiFont(9.75f, false, FontStyle.Bold);
        private static readonly Font WeekFont = Theme.Small;
        private static readonly Font FooterFont = Theme.Small;
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        private readonly DateTime? _start, _end;   // null = no range chosen ("All dates")
        private readonly DateTime? _max;
        private readonly string[] _presets;
        private readonly int _selectedPreset;
        private readonly int _left;                // where the calendar part starts (after the quick choices)
        private readonly DayOfWeek _firstDow = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

        private DateTime _first;            // first day of the left month
        private DateTime? _anchor;          // first click, while the second is awaited
        private DateTime? _hoverDay;
        private DateTime _cursor;           // keyboard position
        private bool _keyboard;             // the cursor ring shows only after a key is used
        private int _hoverButton = -1;      // 0 = ‹, 1 = ›, 2 = Today
        private int _hoverPreset = -1;

        // Month slide
        private readonly Timer _timer = new Timer { Interval = 12 };
        private readonly Stopwatch _clock = new Stopwatch();
        private Bitmap _from, _to;
        private int _dir;

        public event Action<DateTime, DateTime> Committed;
        public event Action<int> PresetPicked;
        public event EventHandler Cancelled;

        public RangeCalendar(DateTime? start, DateTime? end, DateTime? max, string[] presets, int selectedPreset)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.Selectable, true);
            _start = start.HasValue && end.HasValue ? start.Value.Date : (DateTime?)null;
            _end = start.HasValue && end.HasValue ? end.Value.Date : (DateTime?)null;
            _max = max.HasValue ? max.Value.Date : (DateTime?)null;
            _presets = presets ?? new string[0];
            _selectedPreset = selectedPreset;
            _left = _presets.Length > 0 ? PresetColumnW : 0;

            _cursor = _end ?? DateTime.Today;
            if (_max.HasValue && _cursor > _max.Value) _cursor = _max.Value;
            BackColor = Theme.Surface;
            TabStop = true;
            int calendarH = Pad + HeaderH + WeekH + Rows * Cell + FooterH;
            Size = new Size(_left + Pad * 2 + MonthW * 2 + Gap, Math.Max(calendarH, Pad * 2 + _presets.Length * PresetRowH));

            // The end month on the right, so the range is usually all in view.
            _first = new DateTime(_cursor.Year, _cursor.Month, 1).AddMonths(-1);

            _timer.Tick += (s, e) =>
            {
                if (_clock.ElapsedMilliseconds >= AnimMs) StopSlide();
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                StopSlide();
            }
            base.Dispose(disposing);
        }

        // ===================== Layout =====================

        private Rectangle SlideArea { get { return new Rectangle(_left + Pad, Pad, MonthW * 2 + Gap, HeaderH + WeekH + Rows * Cell); } }
        private Rectangle PrevButton { get { return new Rectangle(_left + Pad - 2, Pad + 2, 30, 30); } }
        private Rectangle NextButton { get { return new Rectangle(Width - Pad - 28, Pad + 2, 30, 30); } }
        private int FooterTop { get { return Pad + HeaderH + WeekH + Rows * Cell; } }

        private Rectangle TodayButton
        {
            get
            {
                int w = TextRenderer.MeasureText(Lang.T("Go to today"), FooterFont).Width + 22;
                return new Rectangle(Width - Pad - w, FooterTop + 10, w, 26);
            }
        }

        private Rectangle PresetRect(int i)
        {
            return new Rectangle(8, Pad + i * PresetRowH, _left - 16, PresetRowH - 2);
        }

        private int PresetAt(Point p)
        {
            for (int i = 0; i < _presets.Length; i++)
                if (PresetRect(i).Contains(p)) return i;
            return -1;
        }

        private DateTime Month(int i) { return _first.AddMonths(i); }
        private int MonthLeft(int i) { return _left + Pad + i * (MonthW + Gap); }
        private int GridTop { get { return Pad + HeaderH + WeekH; } }

        private int Column(DateTime d) { return ((int)d.DayOfWeek - (int)_firstDow + 7) % 7; }

        private Rectangle CellRect(DateTime d, int monthIndex)
        {
            DateTime m = Month(monthIndex);
            int index = Column(m) + d.Day - 1;
            return new Rectangle(MonthLeft(monthIndex) + index % 7 * Cell, GridTop + index / 7 * Cell, Cell, Cell);
        }

        private DateTime? DayAt(Point p)
        {
            if (_from != null) return null;
            for (int i = 0; i < 2; i++)
            {
                var grid = new Rectangle(MonthLeft(i), GridTop, MonthW, Rows * Cell);
                if (!grid.Contains(p)) continue;
                int index = (p.Y - GridTop) / Cell * 7 + (p.X - grid.Left) / Cell;
                DateTime m = Month(i);
                int day = index - Column(m) + 1;
                if (day < 1 || day > DateTime.DaysInMonth(m.Year, m.Month)) return null;
                return new DateTime(m.Year, m.Month, day);
            }
            return null;
        }

        private bool Allowed(DateTime d) { return !_max.HasValue || d <= _max.Value; }

        private bool CanGoNext
        {
            get { return !_max.HasValue || Month(1) < new DateTime(_max.Value.Year, _max.Value.Month, 1); }
        }

        private bool CanGoPrev { get { return _first.Year > 1900; } }

        /// <summary>The range drawn now: the one being picked (anchor to mouse / cursor), or the current one if any.</summary>
        private bool Shown(out DateTime lo, out DateTime hi)
        {
            if (_anchor.HasValue)
            {
                DateTime other = _keyboard ? _cursor : _hoverDay ?? _anchor.Value;
                lo = _anchor.Value < other ? _anchor.Value : other;
                hi = _anchor.Value < other ? other : _anchor.Value;
                return true;
            }
            lo = _start ?? DateTime.MinValue;
            hi = _end ?? DateTime.MinValue;
            return _start.HasValue;
        }

        // ===================== Navigation =====================

        private void Slide(int months)
        {
            if (months == 0) return;
            if (months > 0 && !CanGoNext) return;
            if (months < 0 && !CanGoPrev) return;
            StopSlide();

            _from = RenderSlide();
            _first = _first.AddMonths(months);
            _to = RenderSlide();
            _dir = Math.Sign(months);
            _hoverDay = null;
            _clock.Restart();
            _timer.Start();
            Invalidate();
        }

        private void StopSlide()
        {
            _timer.Stop();
            if (_from != null) { _from.Dispose(); _from = null; }
            if (_to != null) { _to.Dispose(); _to = null; }
        }

        private void GoTo(DateTime day)
        {
            DateTime month = new DateTime(day.Year, day.Month, 1);
            if (month == _first || month == Month(1)) return;
            DateTime target = month.AddMonths(-1);   // that month on the right
            Slide((target.Year - _first.Year) * 12 + target.Month - _first.Month);
        }

        private void Pick(DateTime d)
        {
            if (!Allowed(d)) return;
            _cursor = d;
            if (!_anchor.HasValue)
            {
                _anchor = d;
                Invalidate();
                return;
            }
            DateTime a = _anchor.Value;
            _anchor = null;
            if (Committed != null) Committed(a < d ? a : d, a < d ? d : a);
        }

        private void MoveCursor(DateTime to)
        {
            if (_max.HasValue && to > _max.Value) to = _max.Value;
            _cursor = to;
            _keyboard = true;
            if (to < _first) Slide(-1);
            else if (to >= Month(2)) Slide(1);
            else Invalidate();
        }

        // ===================== Input =====================

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            DateTime? day = DayAt(e.Location);
            if (day.HasValue && !Allowed(day.Value)) day = null;
            int preset = PresetAt(e.Location);
            int button = PrevButton.Contains(e.Location) && CanGoPrev ? 0
                : NextButton.Contains(e.Location) && CanGoNext ? 1
                : TodayButton.Contains(e.Location) ? 2 : -1;
            bool changed = day != _hoverDay || button != _hoverButton || preset != _hoverPreset || _keyboard;
            _hoverDay = day;
            _hoverButton = button;
            _hoverPreset = preset;
            _keyboard = false;
            Cursor = day.HasValue || button >= 0 || preset >= 0 ? Cursors.Hand : Cursors.Default;
            if (changed) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverDay = null;
            _hoverButton = -1;
            _hoverPreset = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            int preset = PresetAt(e.Location);
            if (preset >= 0) { if (PresetPicked != null) PresetPicked(preset); return; }
            if (PrevButton.Contains(e.Location)) { Slide(-1); return; }
            if (NextButton.Contains(e.Location)) { Slide(1); return; }
            if (TodayButton.Contains(e.Location)) { GoTo(DateTime.Today); return; }
            DateTime? day = DayAt(e.Location);
            if (day.HasValue) Pick(day.Value);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.X >= _left) Slide(e.Delta > 0 ? -1 : 1);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                case Keys.Enter: case Keys.Escape: case Keys.PageUp: case Keys.PageDown: case Keys.Home:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            e.Handled = true;
            switch (e.KeyCode)
            {
                case Keys.Left: MoveCursor(_cursor.AddDays(-1)); break;
                case Keys.Right: MoveCursor(_cursor.AddDays(1)); break;
                case Keys.Up: MoveCursor(_cursor.AddDays(-7)); break;
                case Keys.Down: MoveCursor(_cursor.AddDays(7)); break;
                case Keys.PageUp: MoveCursor(_cursor.AddMonths(-1)); break;
                case Keys.PageDown: MoveCursor(_cursor.AddMonths(1)); break;
                case Keys.Home: GoTo(DateTime.Today); MoveCursor(DateTime.Today); break;
                case Keys.Enter: case Keys.Space: _keyboard = true; Pick(_cursor); break;
                case Keys.Escape:
                    if (_anchor.HasValue) { _anchor = null; Invalidate(); }
                    else if (Cancelled != null) Cancelled(this, EventArgs.Empty);
                    break;
                default: e.Handled = false; break;
            }
        }

        // ===================== Painting =====================

        private Bitmap RenderSlide()
        {
            Rectangle area = SlideArea;
            var bmp = new Bitmap(area.Width, area.Height);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Theme.Surface);
                g.TranslateTransform(-area.X, -area.Y);
                DrawMonths(g);
            }
            return bmp;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);

            if (_from != null)
            {
                Rectangle area = SlideArea;
                double t = Math.Min(1.0, _clock.ElapsedMilliseconds / (double)AnimMs);
                double ease = 1 - Math.Pow(1 - t, 3);
                int shift = (int)Math.Round(ease * (area.Width + Gap));
                g.SetClip(area);
                g.DrawImageUnscaled(_from, area.X - _dir * shift, area.Y);
                g.DrawImageUnscaled(_to, area.X + _dir * (area.Width + Gap - shift), area.Y);
                g.ResetClip();
            }
            else
            {
                DrawMonths(g);
            }

            Theme.HighQuality(g);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            DrawPresets(g);
            DrawNavButton(g, PrevButton, IcoPrev, CanGoPrev, _hoverButton == 0);
            DrawNavButton(g, NextButton, IcoNext, CanGoNext, _hoverButton == 1);
            DrawFooter(g);

            using (var pen = new Pen(Theme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private void DrawPresets(Graphics g)
        {
            if (_presets.Length == 0) return;
            using (var b = new SolidBrush(Theme.SurfaceAlt)) g.FillRectangle(b, 0, 0, _left, Height);
            using (var pen = new Pen(Theme.GridLine)) g.DrawLine(pen, _left, 0, _left, Height);

            for (int i = 0; i < _presets.Length; i++)
            {
                Rectangle r = PresetRect(i);
                bool sel = i == _selectedPreset;
                bool hover = i == _hoverPreset;
                if (sel || hover)
                    using (GraphicsPath p = Theme.RoundRect(r, 8))
                    using (var b = new SolidBrush(sel ? Theme.AccentSoft : Theme.SurfaceHover))
                        g.FillPath(b, p);
                Theme.DrawText(g, _presets[i], sel ? DayBold : DayFont, sel || hover ? Theme.Accent : Theme.TextMain,
                    new RectangleF(r.Left + 12, r.Top, r.Width - 36, r.Height));
                if (sel) Theme.DrawIcon(g, IcoCheck, 10f, Theme.Accent, new RectangleF(r.Right - 26, r.Top, 20, r.Height));
            }
        }

        private void DrawNavButton(Graphics g, Rectangle r, string glyph, bool enabled, bool hover)
        {
            if (hover && enabled)
                using (GraphicsPath p = Theme.RoundRect(r, r.Height / 2f))
                using (var b = new SolidBrush(Theme.AccentSoft))
                    g.FillPath(b, p);
            Theme.DrawIcon(g, glyph, 11f, !enabled ? Color.FromArgb(90, Theme.TextMuted) : hover ? Theme.Accent : Theme.TextSoft, r);
        }

        private void DrawMonths(Graphics g)
        {
            Theme.HighQuality(g);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            DateTime lo, hi;
            bool range = Shown(out lo, out hi);
            string[] names = En.DateTimeFormat.AbbreviatedDayNames;

            for (int i = 0; i < 2; i++)
            {
                DateTime m = Month(i);
                int left = MonthLeft(i);
                Theme.DrawText(g, m.ToString("MMMM yyyy", En), TitleFont, Theme.TextMain,
                    new RectangleF(left, Pad, MonthW, HeaderH), StringAlignment.Center);

                for (int c = 0; c < 7; c++)
                {
                    string name = names[((int)_firstDow + c) % 7].Substring(0, 2);
                    Theme.DrawText(g, name, WeekFont, Theme.TextMuted,
                        new RectangleF(left + c * Cell, Pad + HeaderH, Cell, WeekH), StringAlignment.Center);
                }

                int days = DateTime.DaysInMonth(m.Year, m.Month);
                for (int day = 1; day <= days; day++)
                {
                    var d = new DateTime(m.Year, m.Month, day);
                    DrawDay(g, d, CellRect(d, i), range, lo, hi, days);
                }
            }
        }

        private void DrawDay(Graphics g, DateTime d, Rectangle r, bool range, DateTime lo, DateTime hi, int daysInMonth)
        {
            bool allowed = Allowed(d);
            bool inRange = range && d >= lo && d <= hi;
            bool isEnd = range && (d == lo || d == hi);
            bool today = d == DateTime.Today;
            bool hover = _hoverDay == d && allowed;
            bool cursor = _keyboard && Focused && d == _cursor;
            int col = Column(d);

            // Band joining the two ends; rounded where it wraps to the next week or month.
            if (inRange && lo != hi)
            {
                float cx = r.Left + r.Width / 2f;
                var band = new RectangleF(d == lo ? cx : r.Left, r.Top + 3, 0, r.Height - 6);
                band.Width = (d == hi ? cx : r.Right) - band.Left;
                bool roundLeft = d != lo && (col == 0 || d.Day == 1);
                bool roundRight = d != hi && (col == 6 || d.Day == daysInMonth);
                using (var b = new SolidBrush(_anchor.HasValue ? Color.FromArgb(190, Theme.AccentSoft) : Theme.AccentSoft))
                {
                    if (roundLeft || roundRight)
                    {
                        RectangleF rounded = band;
                        if (roundLeft) rounded.X += 2;
                        rounded.Width -= (roundLeft ? 2 : 0) + (roundRight ? 2 : 0);
                        using (GraphicsPath p = Theme.RoundRect(rounded, rounded.Height / 2)) g.FillPath(b, p);
                        if (!roundLeft) g.FillRectangle(b, band.Left, band.Top, band.Width / 2, band.Height);
                        if (!roundRight) g.FillRectangle(b, band.Left + band.Width / 2, band.Top, band.Width / 2, band.Height);
                    }
                    else g.FillRectangle(b, band);
                }
            }

            var dot = new RectangleF(r.Left + 2.5f, r.Top + 2.5f, r.Width - 5, r.Height - 5);
            if (isEnd)
            {
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, dot);
            }
            else if (hover)
            {
                using (var b = new SolidBrush(inRange ? Theme.AccentSoftDown : Theme.SurfaceHover)) g.FillEllipse(b, dot);
                using (var pen = new Pen(Theme.AccentOutline)) g.DrawEllipse(pen, dot);
            }
            if (today && !isEnd)
                using (var pen = new Pen(Theme.Accent, 1.4f)) g.DrawEllipse(pen, dot);
            if (cursor)
                using (var pen = new Pen(isEnd ? Theme.Surface : Theme.Accent, 1.4f) { DashStyle = DashStyle.Dot })
                {
                    RectangleF ring = dot;
                    ring.Inflate(-2, -2);
                    g.DrawEllipse(pen, ring);
                }

            Color ink = isEnd ? Color.White
                : !allowed ? Color.FromArgb(110, Theme.TextMuted)
                : today || inRange ? Theme.Accent
                : Theme.TextMain;
            Theme.DrawText(g, d.Day.ToString(En), isEnd || today ? DayBold : DayFont, ink, r, StringAlignment.Center);
        }

        private void DrawFooter(Graphics g)
        {
            int top = FooterTop;
            using (var pen = new Pen(Theme.GridLine)) g.DrawLine(pen, _left + Pad, top + 1, Width - Pad, top + 1);

            Rectangle today = TodayButton;
            using (GraphicsPath p = Theme.RoundRect(today, today.Height / 2f))
            {
                using (var b = new SolidBrush(_hoverButton == 2 ? Theme.AccentSoft : Theme.Tile)) g.FillPath(b, p);
                using (var pen = new Pen(_hoverButton == 2 ? Theme.AccentOutline : Theme.Border)) g.DrawPath(pen, p);
            }
            Theme.DrawText(g, Lang.T("Go to today"), FooterFont, _hoverButton == 2 ? Theme.Accent : Theme.TextSoft,
                today, StringAlignment.Center);

            // Line 1: the range and its length; line 2: what to do next.
            DateTime lo, hi;
            bool range = Shown(out lo, out hi);
            float x = _left + Pad, width = today.Left - x - 10;
            string line1 = range
                ? DateRangeField.FormatRange(lo, hi) + "   ·   " + Lang.F("{0} day(s)", (int)(hi - lo).TotalDays + 1)
                : _selectedPreset >= 0 ? _presets[_selectedPreset] : "";
            Theme.DrawText(g, line1, DayBold, _anchor.HasValue ? Theme.Accent : Theme.TextMain,
                new RectangleF(x, top + 5, width, 20));
            Theme.DrawText(g, _anchor.HasValue ? Lang.T("Now click the last day  (Esc = start again)")
                    : Lang.T("Click the first day, then the last day"),
                FooterFont, Theme.TextSoft, new RectangleF(x, top + 23, width, 18));
        }
    }
}
