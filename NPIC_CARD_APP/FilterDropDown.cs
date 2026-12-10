using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Filter drop-down in the app's style, used in place of a ComboBox for toolbar filters ("All faculties", "IT", …):
    /// a rounded field with an icon, the chosen value and a chevron; a click (or Enter / Space / ↓ / Alt+↓) opens the
    /// app's themed menu below it, the current choice ticked. The first item means "no filter"; any other choice is a
    /// filter in use: the field turns violet and shows ✕, which goes back to the first item.
    /// Members named as on <see cref="ComboBox"/> (Items, SelectedIndex, SelectedItem, SelectedIndexChanged,
    /// BeginUpdate / EndUpdate), so code written for a ComboBox works unchanged.
    /// </summary>
    internal sealed class FilterDropDown : Control
    {
        private const int Radius = 10, IconBox = 34, RightBox = 30;
        private const string IcoClose = "";   // Cancel (Segoe Fluent Icons / MDL2 Assets)
        private static readonly Font ValueFont = Theme.UiFont(9f), ActiveFont = Theme.UiFont(9f, true);

        private readonly List<object> _items = new List<object>();
        private int _selected = -1;
        private bool _hover, _hoverClear, _open;
        private ContextMenuStrip _menu;
        private DateTime _closedAt = DateTime.MinValue;

        public FilterDropDown(string glyph)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                     ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Glyph = glyph;
            Size = new Size(160, 38);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.ComboBox;
        }

        /// <summary>Line icon on the left (Theme.Ico…).</summary>
        public string Glyph { get; set; }

        /// <summary>The choices; the first one means "no filter".</summary>
        public List<object> Items { get { return _items; } }

        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = value < -1 || value >= _items.Count ? -1 : value;
                if (v == _selected) return;
                _selected = v;
                AccessibleDescription = Display;
                Invalidate();
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public object SelectedItem { get { return _selected >= 0 && _selected < _items.Count ? _items[_selected] : null; } }

        /// <summary>A filter is in use: anything but the first choice.</summary>
        public bool Active { get { return _selected > 0; } }

        private string Display { get { return Convert.ToString(SelectedItem) ?? ""; } }

        public void BeginUpdate() { }
        public void EndUpdate() { Invalidate(); }

        // ===================== Mouse & keys =====================
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = _hoverClear = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool overClear = Active && e.X >= Width - RightBox;
            if (overClear != _hoverClear) { _hoverClear = overClear; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            if (Active && e.X >= Width - RightBox) { SelectedIndex = 0; return; }   // ✕: no filter
            // The mouse-down that closed the menu also reaches the field: let that one just close it.
            if ((DateTime.Now - _closedAt).TotalMilliseconds < 250) return;
            ShowMenu(false);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Down || keyData == Keys.Up || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Enter:
                case Keys.Space:
                case Keys.F4:
                    e.Handled = true;
                    ShowMenu(true);
                    break;
                case Keys.Down:
                    e.Handled = true;
                    if (e.Alt) ShowMenu(true);
                    else if (_selected < _items.Count - 1) SelectedIndex = _selected + 1;   // like a closed ComboBox
                    break;
                case Keys.Up:
                    e.Handled = true;
                    if (_selected > 0) SelectedIndex = _selected - 1;
                    break;
                case Keys.Delete:
                case Keys.Back:
                    e.Handled = true;
                    if (Active) SelectedIndex = 0;
                    break;
            }
            base.OnKeyDown(e);
        }

        // ===================== Menu =====================
        private void ShowMenu(bool keyboard)
        {
            if (_items.Count == 0) return;
            if (_menu != null) _menu.Dispose();
            _menu = ThemedMenu.Create();
            _menu.Renderer = ThemedMenu.BarRenderer();
            _menu.Padding = new Padding(2, 6, 2, 6);
            _menu.MaximumSize = new Size(Math.Max(Width, 420), Screen.FromControl(this).WorkingArea.Height / 2);
            var bold = new Font(_menu.Font, FontStyle.Bold);
            _menu.Disposed += (s, e) => bold.Dispose();

            for (int i = 0; i < _items.Count; i++)
            {
                int index = i;
                ToolStripMenuItem item = ThemedMenu.Item(Convert.ToString(_items[i]) ?? "", () => SelectedIndex = index);
                item.Padding = new Padding(0, 3, 0, 3);
                if (i == _selected)
                {
                    item.Font = bold;
                    item.ForeColor = Theme.Accent;
                    item.ShortcutKeyDisplayString = "✓";
                }
                _menu.Items.Add(item);
                if (i == 0 && _items.Count > 1) _menu.Items.Add(new ToolStripSeparator());   // "All …" apart from the values
            }
            _menu.Closed += (s, e) =>
            {
                _open = false;
                Invalidate();
                if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked) _closedAt = DateTime.Now;
            };

            _open = true;
            Invalidate();
            _menu.Show(this, new Point(0, Height + 4));
            // As wide as the field at least, so the menu reads as this field's list.
            if (_menu.Width < Width) _menu.Width = Width;
            if (keyboard)
            {
                ToolStripItem current = _menu.Items[_selected <= 0 ? 0 : _selected + 1];   // +1: the separator
                current.Select();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _menu != null) _menu.Dispose();
            base.Dispose(disposing);
        }

        // ===================== Painting =====================
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Theme.HighQuality(g);
            bool active = Active, focus = Focused && ShowFocusCues;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Theme.RoundRect(r, Radius))
            {
                Color fill = active ? Theme.AccentSoft
                           : _open ? Theme.Surface
                           : _hover ? Blend(Theme.SurfaceAlt, Theme.AccentSoft, 0.45f)
                           : Theme.SurfaceAlt;
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                Color edge = _open || focus ? Theme.AccentLight
                           : active ? Color.FromArgb(Theme.Dark ? 140 : 90, Theme.Accent)
                           : Theme.Border;
                using (var pen = new Pen(edge, _open || focus ? 1.5f : 1f)) g.DrawPath(pen, p);
            }

            Color ink = active || _open ? Theme.Accent : Theme.TextMain;
            if (!string.IsNullOrEmpty(Glyph))
                Theme.DrawIcon(g, Glyph, 13f, active || _open ? Theme.Accent : Theme.TextMuted, new RectangleF(4, 0, IconBox - 4, Height));

            var textBox = new Rectangle(IconBox, 0, Math.Max(0, Width - IconBox - RightBox), Height);
            TextRenderer.DrawText(g, Display, active ? ActiveFont : ValueFont, textBox, ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            var right = new RectangleF(Width - RightBox, 0, RightBox - 6, Height);
            if (active)
            {
                // ✕ in a small disc that darkens under the mouse.
                const float d = 20f;
                var disc = new RectangleF(right.X + (right.Width - d) / 2f, (Height - d) / 2f, d, d);
                if (_hoverClear)
                    using (var b = new SolidBrush(Color.FromArgb(Theme.Dark ? 70 : 40, Theme.Accent))) g.FillEllipse(b, disc);
                Theme.DrawIcon(g, IcoClose, 10f, Theme.Accent, disc);
            }
            else
            {
                float cw = 8f, cx = right.X + (right.Width - cw) / 2f, cy = Height / 2f, rise = _open ? -2f : 2f;
                using (var pen = new Pen(_open ? Theme.Accent : Theme.TextMuted, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, new[] { new PointF(cx, cy - rise), new PointF(cx + cw / 2, cy + rise), new PointF(cx + cw, cy - rise) });
            }
        }

        private static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }
}
