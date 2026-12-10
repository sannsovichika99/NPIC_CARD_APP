using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Light KPI card for a row of figures over a table: a white card with the app's soft shadow and a faint halo of the
    /// card's colour in the top-right corner around a round gradient icon; the title at the top, the big value under it, and
    /// at the bottom a slim progress bar (<see cref="SetBar"/>, in the card's colour or split in several colours) with the
    /// caption ("67%", "12 male · 9 female") at the right of it.
    /// Calmer than the gradient <see cref="StatCard"/>, so the table below stays the main thing on the page.
    /// </summary>
    internal sealed class MetricCard : Control
    {
        private const int Radius = 14, Pad = 16, IconSize = 36, BarHeight = 6;
        private static readonly Font TitleFont = Theme.UiFont(9f);
        private static readonly Font CaptionFont = Theme.UiFont(8.25f, true);
        private static readonly Font ValueFont = new Font("Segoe UI Semibold", 20f);   // digits only

        private string _title = "", _value = "", _caption = "";
        private float[] _parts = new float[0];
        private Color[] _partColors = new Color[0];

        public MetricCard(string title, string glyph, Color color)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Color.Transparent;
            Margin = new Padding(0);
            Title = title;
            Glyph = glyph;
            Color = color;
        }

        public string Title { get { return _title; } set { _title = Lang.T(value ?? ""); AccessibleName = _title; Invalidate(); } }
        public string Glyph { get; set; }
        public Color Color { get; set; }

        /// <summary>The big figure ("1,234").</summary>
        public string Value
        {
            get { return _value; }
            set { if (_value == value) return; _value = value ?? ""; AccessibleDescription = _value + " " + _caption; Invalidate(); }
        }

        /// <summary>Short note at the right of the bar ("67%", "12 male · 9 female").</summary>
        public string Caption
        {
            get { return _caption; }
            set { if (_caption == value) return; _caption = value ?? ""; AccessibleDescription = _value + " " + _caption; Invalidate(); }
        }

        /// <summary>
        /// The bar: each part a share of the whole (0…1) in its colour, drawn one after the other; no parts = no bar.
        /// </summary>
        public void SetBar(float[] parts, Color[] colors)
        {
            _parts = parts ?? new float[0];
            _partColors = colors ?? new Color[0];
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int s = Theme.ShadowPad;
            if (Width <= 2 * s + 60 || Height <= 2 * s + 40) return;
            Graphics g = e.Graphics;
            Theme.HighQuality(g);

            var card = new RectangleF(s, s, Width - 2 * s - 1, Height - 2 * s - 1);
            Theme.DrawShadow(g, card, Radius, Theme.Accent, s - 2, 7, 3f);
            var icon = new RectangleF(card.Right - Pad - IconSize, card.Y + 14, IconSize, IconSize);
            using (GraphicsPath p = Theme.RoundRect(card, Radius))
            {
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);

                // A soft halo of the card's colour around the icon, cut off by the card's corner.
                GraphicsState state = g.Save();
                g.SetClip(p);
                PointF c = new PointF(icon.X + icon.Width / 2f, icon.Y + icon.Height / 2f);
                float[] rings = { 58f, 40f };
                int[] alpha = Theme.Dark ? new[] { 16, 22 } : new[] { 9, 14 };
                for (int i = 0; i < rings.Length; i++)
                    using (var b = new SolidBrush(Color.FromArgb(alpha[i], Color)))
                        g.FillEllipse(b, c.X - rings[i], c.Y - rings[i], 2 * rings[i], 2 * rings[i]);
                g.Restore(state);

                if (Theme.Dark)   // a shadow barely shows on a dark background: outline the card instead
                    using (var pen = new Pen(Theme.GridLine)) g.DrawPath(pen, p);
            }

            // The icon: a disc shading from a lighter tone of the colour to the colour, with a white glyph and a glow below.
            Theme.DrawShadow(g, icon, IconSize / 2f, Color, 4, 20, 2f);
            using (var b = new LinearGradientBrush(icon, Mix(Color, Color.White, 0.28f), Color, 45f))
                g.FillEllipse(b, icon);
            Theme.DrawIcon(g, Glyph, 16f, Color.White, icon);

            float x = card.X + Pad, right = card.Right - Pad;
            float textRight = icon.X - 10;

            // Title, then the value under it.
            TextRenderer.DrawText(g, _title, TitleFont, Rectangle.Round(new RectangleF(x, card.Y + 14, Math.Max(10, textRight - x), 18)),
                Theme.TextSoft, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _value, ValueFont, Rectangle.Round(new RectangleF(x - 1, card.Y + 32, Math.Max(10, textRight - x), 34)),
                Theme.TextMain, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            // The bottom row: the bar, and the caption at the right of it.
            float rowY = card.Bottom - 14 - 16;
            int captionW = string.IsNullOrEmpty(_caption) ? 0
                         : Math.Min((int)((right - x) * 0.6f),
                                    TextRenderer.MeasureText(g, _caption, CaptionFont, Size.Empty,
                                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + 1);
            if (captionW > 0)
                TextRenderer.DrawText(g, _caption, CaptionFont, Rectangle.Round(new RectangleF(right - captionW, rowY, captionW, 16)),
                    _parts.Length == 1 ? Theme.ReadableInk(Color) : Theme.TextSoft,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            if (_parts.Length > 0)
            {
                float barRight = captionW > 0 ? right - captionW - 10 : right;
                if (barRight - x < 20) return;
                var track = new RectangleF(x, rowY + (16 - BarHeight) / 2f, barRight - x, BarHeight);
                using (GraphicsPath p = Theme.RoundRect(track, BarHeight / 2f))
                {
                    using (var b = new SolidBrush(Theme.Dark ? Theme.Border : Theme.GridLine)) g.FillPath(b, p);
                    GraphicsState state = g.Save();
                    g.SetClip(p);
                    float bx = track.X;
                    for (int i = 0; i < _parts.Length; i++)
                    {
                        float pw = track.Width * Math.Max(0, Math.Min(1, _parts[i]));
                        if (pw <= 0) continue;
                        Color pc = i < _partColors.Length ? _partColors[i] : Color;
                        // Parts after the first start with a thin gap, so a split bar reads as two pieces.
                        float gap = bx > track.X ? 2 : 0;
                        using (var b = new SolidBrush(pc)) g.FillRectangle(b, bx + gap, track.Y, pw - gap, track.Height);
                        bx += pw;
                    }
                    g.Restore(state);
                }
            }
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
        }
    }
}
