using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP
{
    /// <summary>How a <see cref="DashboardChart"/> draws its items.</summary>
    internal enum ChartKind
    {
        Bars = 0,      // one horizontal bar per item, stacked by series (long category names)
        Columns = 1,   // one vertical column per item, in item order (ordered categories: generation, age)
        Donut = 2      // one slice per item, coloured by ChartItem.Color (part of a whole, few parts)
    }

    /// <summary>One stacked part of every bar / column (Male, Female…), with its colour and legend name.</summary>
    internal sealed class ChartSeries
    {
        public string Name;
        public Color Color;
        public ChartSeries(string name, Color color) { Name = name; Color = color; }
    }

    /// <summary>One bar, column or slice: its label (data, shown as it is) and one value per series.</summary>
    internal sealed class ChartItem
    {
        public string Label;
        public string Key;            // value a click hands to ItemClicked (a filter); null = not clickable
        public double[] Values;       // one per series (Bars / Columns), or just [0] (Donut, single series)
        public Color? Color;          // slice colour (Donut) / bar colour of a single-series chart
        public string Note;           // extra line in the tooltip
        public double Total { get { return Values == null ? 0 : Values.Sum(); } }
    }

    /// <summary>
    /// A chart tile of the Student Dashboard, drawn with GDI+ in the app's card look (rounded surface with a soft shadow).
    /// Marks follow one spec: bars and columns at most 24 px thick with a 4 px rounded data end and a square baseline,
    /// 2 px surface gaps between stacked parts and donut slices, a hairline baseline, the value at each bar's tip.
    /// Two or more series always get a legend. Hovering a mark shows its numbers; a clickable chart hands the item to
    /// <see cref="ItemClicked"/> (used as a filter). Text keeps the text colours: a colour swatch beside it carries identity.
    /// </summary>
    internal sealed class DashboardChart : Control
    {
        private const int Pad = 18, BarRow = 30, BarThick = 18, ColMax = 24, MarkRadius = 4, Gap = 2;

        private static readonly Font TitleFont = Theme.CardTitle;
        private static readonly Font SubFont = Theme.Small;
        private static readonly Font LabelFont = new Font(CardFonts.UI, 8.75f);              // data: Khmer faculty names…
        private static readonly Font ValueFont = Theme.UiFont(8.25f, true);
        private static readonly Font TipFont = new Font(CardFonts.UI, 8.75f);
        private static readonly Font TipBold = new Font(CardFonts.UI, 8.75f, FontStyle.Bold);
        private static readonly Font CenterFont = new Font("Segoe UI Semibold", 18f);

        private string _title = "", _subtitle = "", _empty = "No data";
        private List<ChartSeries> _series = new List<ChartSeries>();
        private List<ChartItem> _items = new List<ChartItem>();

        // Hit areas of the last paint (bigger than the marks: the whole row / slot / legend line).
        private readonly List<KeyValuePair<RectangleF, int>> _hits = new List<KeyValuePair<RectangleF, int>>();
        private PointF _donutCenter;
        private float _donutOuter, _donutInner;
        private float[] _sliceStart = new float[0], _sliceSweep = new float[0];
        private int _hover = -1;
        private Point _mouse;

        public event Action<ChartItem> ItemClicked;

        public DashboardChart(ChartKind kind, string title)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Color.Transparent;
            Kind = kind;
            Title = title;
        }

        public ChartKind Kind { get; private set; }

        /// <summary>Heading of the tile (English: translated here).</summary>
        public string Title { get { return _title; } set { _title = Lang.T(value ?? ""); AccessibleName = _title; Invalidate(); } }

        /// <summary>Muted line under the heading (English: translated here).</summary>
        public string Subtitle { get { return _subtitle; } set { _subtitle = Lang.T(value ?? ""); Invalidate(); } }

        /// <summary>Text shown instead of the chart when there is nothing to draw (English: translated here).</summary>
        public string EmptyText { get { return _empty; } set { _empty = Lang.T(value ?? ""); Invalidate(); } }

        /// <summary>Word under the donut's total ("students").</summary>
        public string CenterCaption { get; set; }

        /// <summary>The key of the item the dashboard filters by: its bar or column is drawn as chosen.</summary>
        public string SelectedKey { get; set; }

        public IList<ChartSeries> Series { get { return _series; } }
        public IList<ChartItem> Items { get { return _items; } }

        public void SetData(IEnumerable<ChartSeries> series, IEnumerable<ChartItem> items)
        {
            _series = (series ?? Enumerable.Empty<ChartSeries>()).ToList();
            _items = (items ?? Enumerable.Empty<ChartItem>()).ToList();
            _hover = -1;
            Invalidate();
        }

        private bool HasData { get { return _items.Count > 0 && _items.Any(i => i.Total > 0); } }
        private bool ShowLegend { get { return Kind != ChartKind.Donut && _series.Count >= 2 && HasData; } }

        /// <summary>Height the tile needs at its width: bar charts grow with their rows, the others are fixed.</summary>
        public int PreferredHeight
        {
            get
            {
                int s = Theme.ShadowPad;
                if (Kind == ChartKind.Bars && HasData)
                    return Math.Max(280, 2 * s + Header + (ShowLegend ? 26 : 0) + _items.Count * BarRow + Pad + 8);
                return Kind == ChartKind.Donut ? 290 : 300;
            }
        }

        private int Header { get { return string.IsNullOrEmpty(_subtitle) ? 48 : 64; } }

        // ===================== Paint =====================
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int s = Theme.ShadowPad;
            if (Width <= 2 * s + 40 || Height <= 2 * s + 40) return;
            Graphics g = e.Graphics;
            Theme.HighQuality(g);
            _hits.Clear();

            var card = new RectangleF(s, s, Width - 2 * s - 1, Height - 2 * s - 1);
            Theme.DrawShadow(g, card, ShadowCard.Radius, Theme.Accent, s - 2, 7, 3f);
            using (GraphicsPath p = Theme.RoundRect(card, ShadowCard.Radius))
            {
                using (var b = new SolidBrush(Theme.Surface)) g.FillPath(b, p);
                if (Theme.Dark) using (var pen = new Pen(Theme.GridLine)) g.DrawPath(pen, p);
            }

            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Theme.DrawText(g, _title, TitleFont, Theme.TextMain, new RectangleF(card.X + Pad, card.Y + 14, card.Width - 2 * Pad, 24));
            if (!string.IsNullOrEmpty(_subtitle))
                Theme.DrawText(g, _subtitle, SubFont, Theme.TextSoft, new RectangleF(card.X + Pad, card.Y + 38, card.Width - 2 * Pad, 18));

            float top = card.Y + Header;
            if (ShowLegend) { DrawLegend(g, new RectangleF(card.X + Pad, top, card.Width - 2 * Pad, 20)); top += 26; }
            var plot = RectangleF.FromLTRB(card.X + Pad, top, card.Right - Pad, card.Bottom - Pad);
            if (plot.Width < 40 || plot.Height < 30) return;

            if (!HasData)
            {
                Theme.DrawText(g, _empty, SubFont, Theme.TextMuted, plot, StringAlignment.Center, StringAlignment.Center);
                return;
            }

            switch (Kind)
            {
                case ChartKind.Bars: DrawBars(g, plot); break;
                case ChartKind.Columns: DrawColumns(g, plot); break;
                default: DrawDonut(g, plot); break;
            }
            if (_hover >= 0 && _hover < _items.Count) DrawTooltip(g, card);
        }

        private Color ColorOf(ChartItem item, int series)
        {
            if (_series.Count <= 1 && item.Color.HasValue) return item.Color.Value;
            if (series < _series.Count) return _series[series].Color;
            return DashboardColors.Series1;
        }

        private void DrawLegend(Graphics g, RectangleF r)
        {
            float x = r.X;
            foreach (ChartSeries series in _series)
            {
                SizeF size = g.MeasureString(series.Name, SubFont);
                if (x + 16 + size.Width > r.Right) break;
                using (GraphicsPath sw = Theme.RoundRect(new RectangleF(x, r.Y + r.Height / 2 - 5, 10, 10), 3))
                using (var b = new SolidBrush(series.Color)) g.FillPath(b, sw);
                Theme.DrawText(g, series.Name, SubFont, Theme.TextSoft, new RectangleF(x + 15, r.Y, size.Width + 4, r.Height));
                x += 15 + size.Width + 18;
            }
        }

        // ---- Horizontal bars ----
        private void DrawBars(Graphics g, RectangleF plot)
        {
            float labelW = 0, valueW = 0;
            foreach (ChartItem item in _items)
            {
                labelW = Math.Max(labelW, g.MeasureString(item.Label ?? "", LabelFont).Width);
                valueW = Math.Max(valueW, g.MeasureString(Count(item.Total), ValueFont).Width);
            }
            labelW = Math.Min(labelW + 10, plot.Width * 0.4f);
            valueW += 8;
            float x0 = plot.X + labelW, span = Math.Max(10, plot.Right - valueW - x0);
            double max = _items.Max(i => i.Total);

            for (int i = 0; i < _items.Count; i++)
            {
                ChartItem item = _items[i];
                var row = new RectangleF(plot.X - 6, plot.Y + i * BarRow, plot.Width + 12, BarRow);
                if (row.Bottom > plot.Bottom + 8) break;
                _hits.Add(new KeyValuePair<RectangleF, int>(row, i));
                bool chosen = item.Key != null && string.Equals(item.Key, SelectedKey, StringComparison.OrdinalIgnoreCase);
                if (i == _hover || chosen)
                    using (GraphicsPath band = Theme.RoundRect(row, 6))
                    using (var b = new SolidBrush(chosen ? Theme.AccentSoft : Theme.SurfaceHover)) g.FillPath(b, band);

                Theme.DrawText(g, item.Label, LabelFont, Theme.TextMain, new RectangleF(plot.X, row.Y, labelW - 8, BarRow));
                float w = max <= 0 ? 0 : (float)(item.Total / max * span);
                var bar = new RectangleF(x0, row.Y + (BarRow - BarThick) / 2f, Math.Max(w, item.Total > 0 ? 2 : 0), BarThick);
                FillStacked(g, item, bar, true);
                Theme.DrawText(g, Count(item.Total), ValueFont, Theme.TextSoft,
                    new RectangleF(bar.Right + 6, row.Y, valueW + 4, BarRow));
            }
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, x0, plot.Y + 2, x0, plot.Y + Math.Min(plot.Height, _items.Count * BarRow) - 2);
        }

        // ---- Vertical columns ----
        private void DrawColumns(Graphics g, RectangleF plot)
        {
            const float LabelH = 22, ValueH = 18;
            float baseY = plot.Bottom - LabelH, height = baseY - plot.Y - ValueH;
            float slot = plot.Width / _items.Count;
            float colW = Math.Max(4, Math.Min(ColMax, slot * 0.6f));
            double max = _items.Max(i => i.Total);

            // Labels under the columns: every one when they fit, else every k-th (the tooltip has the rest).
            float widest = _items.Max(i => g.MeasureString(i.Label ?? "", LabelFont).Width) + 6;
            int labelStep = Math.Max(1, (int)Math.Ceiling(widest / slot));
            float widestValue = _items.Max(i => g.MeasureString(Count(i.Total), ValueFont).Width) + 4;
            bool everyValue = widestValue <= slot;
            int maxIndex = _items.FindIndex(i => i.Total == max);

            for (int i = 0; i < _items.Count; i++)
            {
                ChartItem item = _items[i];
                float cx = plot.X + slot * i + slot / 2;
                var hit = new RectangleF(plot.X + slot * i, plot.Y, slot, plot.Height);
                _hits.Add(new KeyValuePair<RectangleF, int>(hit, i));
                bool chosen = item.Key != null && string.Equals(item.Key, SelectedKey, StringComparison.OrdinalIgnoreCase);
                if (i == _hover || chosen)
                    using (GraphicsPath band = Theme.RoundRect(new RectangleF(hit.X + 1, hit.Y, hit.Width - 2, hit.Height), 6))
                    using (var b = new SolidBrush(chosen ? Theme.AccentSoft : Theme.SurfaceHover)) g.FillPath(b, band);

                float h = max <= 0 ? 0 : (float)(item.Total / max * height);
                if (item.Total > 0) h = Math.Max(h, 2);
                var col = new RectangleF(cx - colW / 2, baseY - h, colW, h);
                FillStacked(g, item, col, false);
                if (everyValue || i == maxIndex || i == _hover)
                    Theme.DrawText(g, Count(item.Total), ValueFont, Theme.TextSoft,
                        new RectangleF(cx - slot / 2 - 20, col.Y - ValueH, slot + 40, ValueH), StringAlignment.Center, StringAlignment.Far);
                if (i % labelStep == 0)
                    Theme.DrawText(g, item.Label, LabelFont, Theme.TextSoft,
                        new RectangleF(cx - slot * labelStep / 2f, baseY + 2, slot * labelStep, LabelH), StringAlignment.Center, StringAlignment.Center);
            }
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, plot.X, baseY, plot.Right, baseY);
        }

        /// <summary>
        /// One bar / column: series parts from the baseline out, a 4 px rounded data end, a square baseline, and a 2 px
        /// surface gap between the parts.
        /// </summary>
        private void FillStacked(Graphics g, ChartItem item, RectangleF mark, bool horizontal)
        {
            if (mark.Width <= 0 || mark.Height <= 0) return;
            double total = item.Total;
            if (total <= 0) return;
            using (GraphicsPath shape = DataEnd(mark, horizontal))
            {
                Region old = g.Clip;
                g.SetClip(shape, CombineMode.Intersect);
                int parts = Math.Max(1, item.Values.Length);
                float pos = horizontal ? mark.X : mark.Bottom;
                var cuts = new List<float>();
                for (int k = 0; k < parts; k++)
                {
                    double v = k < item.Values.Length ? item.Values[k] : 0;
                    if (v <= 0) continue;
                    float len = (float)(v / total * (horizontal ? mark.Width : mark.Height));
                    RectangleF part = horizontal ? new RectangleF(pos, mark.Y, len + 0.5f, mark.Height)
                                                 : new RectangleF(mark.X, pos - len - 0.5f, mark.Width, len + 0.5f);
                    using (var b = new SolidBrush(ColorOf(item, k))) g.FillRectangle(b, part);
                    pos = horizontal ? pos + len : pos - len;
                    cuts.Add(pos);
                }
                if (cuts.Count > 1)
                    using (var gap = new Pen(Theme.Surface, Gap))
                        for (int c = 0; c < cuts.Count - 1; c++)
                        {
                            if (horizontal) g.DrawLine(gap, cuts[c], mark.Y - 1, cuts[c], mark.Bottom + 1);
                            else g.DrawLine(gap, mark.X - 1, cuts[c], mark.Right + 1, cuts[c]);
                        }
                g.Clip = old;
            }
        }

        /// <summary>The mark's outline: rounded at the data end (right / top), square at the baseline.</summary>
        private static GraphicsPath DataEnd(RectangleF r, bool horizontal)
        {
            var p = new GraphicsPath();
            float d = Math.Min(MarkRadius * 2, Math.Min(r.Width, r.Height));
            if (d < 1) { p.AddRectangle(r); return p; }
            if (horizontal)
            {
                p.AddLine(r.X, r.Y, r.Right - d / 2, r.Y);
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                p.AddLine(r.Right - d / 2, r.Bottom, r.X, r.Bottom);
            }
            else
            {
                p.AddLine(r.X, r.Bottom, r.X, r.Y + d / 2);
                p.AddArc(r.X, r.Y, d, d, 180, 90);
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddLine(r.Right, r.Y + d / 2, r.Right, r.Bottom);
            }
            p.CloseFigure();
            return p;
        }

        // ---- Donut + legend table ----
        private void DrawDonut(Graphics g, RectangleF plot)
        {
            float d = Math.Min(plot.Height - 4, plot.Width * 0.46f);
            d = Math.Max(60, d);
            var ring = new RectangleF(plot.X + 4, plot.Y + (plot.Height - d) / 2, d, d);
            float thick = d * 0.2f;
            _donutCenter = new PointF(ring.X + d / 2, ring.Y + d / 2);
            _donutOuter = d / 2;
            _donutInner = d / 2 - thick;
            float mid = d / 2 - thick / 2;
            var arcBox = new RectangleF(_donutCenter.X - mid, _donutCenter.Y - mid, mid * 2, mid * 2);

            double total = _items.Sum(i => i.Total);
            _sliceStart = new float[_items.Count];
            _sliceSweep = new float[_items.Count];
            int shown = _items.Count(i => i.Total > 0);
            float gapDeg = shown > 1 ? (float)(Gap / mid * 180 / Math.PI) : 0;
            float angle = -90;
            for (int i = 0; i < _items.Count; i++)
            {
                float sweep = total <= 0 ? 0 : (float)(_items[i].Total / total * 360);
                _sliceStart[i] = angle;
                _sliceSweep[i] = sweep;
                if (sweep > 0)
                {
                    float drawn = Math.Max(0.6f, sweep - gapDeg);
                    using (var pen = new Pen(ColorOf(_items[i], 0), i == _hover ? thick + 4 : thick) { StartCap = LineCap.Flat, EndCap = LineCap.Flat })
                    {
                        if (drawn >= 359.9f) g.DrawEllipse(pen, arcBox);
                        else g.DrawArc(pen, arcBox, angle + gapDeg / 2, drawn);
                    }
                }
                angle += sweep;
            }

            float innerW = _donutInner * 2;
            Theme.DrawText(g, Count(total), CenterFont, Theme.TextMain,
                new RectangleF(_donutCenter.X - _donutInner, _donutCenter.Y - 22, innerW, 30), StringAlignment.Center, StringAlignment.Center);
            if (!string.IsNullOrEmpty(CenterCaption))
                Theme.DrawText(g, Lang.T(CenterCaption), SubFont, Theme.TextSoft,
                    new RectangleF(_donutCenter.X - _donutInner, _donutCenter.Y + 8, innerW, 18), StringAlignment.Center, StringAlignment.Center);

            // Legend table on the right: swatch, name, count, share. Every slice is named here (never colour alone).
            float lx = ring.Right + 24, lw = plot.Right - lx;
            if (lw < 80) return;
            float rowH = 28, ly = plot.Y + Math.Max(0, (plot.Height - rowH * _items.Count) / 2);
            float pctW = 58, countW = 64;
            for (int i = 0; i < _items.Count; i++)
            {
                ChartItem item = _items[i];
                var row = new RectangleF(lx - 6, ly + i * rowH, lw + 6, rowH);
                if (row.Bottom > plot.Bottom + 4) break;
                _hits.Add(new KeyValuePair<RectangleF, int>(row, i));
                if (i == _hover)
                    using (GraphicsPath band = Theme.RoundRect(row, 6))
                    using (var b = new SolidBrush(Theme.SurfaceHover)) g.FillPath(b, band);
                using (GraphicsPath sw = Theme.RoundRect(new RectangleF(lx, row.Y + rowH / 2 - 5, 10, 10), 3))
                using (var b = new SolidBrush(ColorOf(item, 0))) g.FillPath(b, sw);
                float nameW = Math.Max(20, lw - 16 - countW - pctW);
                Theme.DrawText(g, item.Label, LabelFont, Theme.TextMain, new RectangleF(lx + 16, row.Y, nameW, rowH));
                Theme.DrawText(g, Count(item.Total), ValueFont, Theme.TextMain,
                    new RectangleF(lx + 16 + nameW, row.Y, countW, rowH), StringAlignment.Far);
                Theme.DrawText(g, Percent(item.Total, total), SubFont, Theme.TextSoft,
                    new RectangleF(lx + 16 + nameW + countW, row.Y, pctW, rowH), StringAlignment.Far);
            }
        }

        // ---- Tooltip ----
        private void DrawTooltip(Graphics g, RectangleF card)
        {
            ChartItem item = _items[_hover];
            double chartTotal = _items.Sum(i => i.Total);
            var lines = new List<KeyValuePair<string, Color?>>();
            if (_series.Count >= 2)
            {
                for (int k = 0; k < _series.Count; k++)
                {
                    double v = k < item.Values.Length ? item.Values[k] : 0;
                    lines.Add(new KeyValuePair<string, Color?>(_series[k].Name + ":  " + Count(v) + "  (" + Percent(v, item.Total) + ")", _series[k].Color));
                }
                lines.Add(new KeyValuePair<string, Color?>(Lang.T("Total") + ":  " + Count(item.Total), null));
            }
            else
            {
                lines.Add(new KeyValuePair<string, Color?>(Count(item.Total) + "  ·  " + Lang.F("{0} of all", Percent(item.Total, chartTotal)),
                    ColorOf(item, 0)));
            }
            if (!string.IsNullOrEmpty(item.Note)) lines.Add(new KeyValuePair<string, Color?>(item.Note, null));
            if (item.Key != null && ItemClicked != null) lines.Add(new KeyValuePair<string, Color?>(Lang.T("Click to show only these students"), null));

            const float lineH = 20, padX = 12, padY = 8;
            float w = g.MeasureString(item.Label ?? "", TipBold).Width;
            foreach (var l in lines) w = Math.Max(w, g.MeasureString(l.Key, TipFont).Width + (l.Value.HasValue ? 16 : 0));
            w = Math.Min(w + 2 * padX + 4, card.Width - 16);
            float h = (lines.Count + 1) * lineH + 2 * padY;
            float x = _mouse.X + 16, y = _mouse.Y + 18;
            if (x + w > card.Right - 6) x = _mouse.X - w - 12;
            if (y + h > card.Bottom - 6) y = _mouse.Y - h - 10;
            x = Math.Max(card.X + 6, x); y = Math.Max(card.Y + 6, y);
            var box = new RectangleF(x, y, w, h);

            Theme.DrawShadow(g, box, 8, Color.Black, 6, Theme.Dark ? 30 : 14, 2f);
            using (GraphicsPath p = Theme.RoundRect(box, 8))
            {
                using (var b = new SolidBrush(Theme.Dark ? Theme.SurfaceHover : Theme.Surface)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            float ty = y + padY;
            Theme.DrawText(g, item.Label, TipBold, Theme.TextMain, new RectangleF(x + padX, ty, w - 2 * padX, lineH));
            foreach (var l in lines)
            {
                ty += lineH;
                float tx = x + padX;
                if (l.Value.HasValue)
                {
                    using (GraphicsPath sw = Theme.RoundRect(new RectangleF(tx, ty + lineH / 2 - 5, 10, 10), 3))
                    using (var b = new SolidBrush(l.Value.Value)) g.FillPath(b, sw);
                    tx += 16;
                }
                Theme.DrawText(g, l.Key, TipFont, l.Value.HasValue ? Theme.TextMain : Theme.TextSoft, new RectangleF(tx, ty, x + w - padX - tx, lineH));
            }
        }

        // ===================== Mouse =====================
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouse = e.Location;
            int hit = HitTest(e.Location);
            Cursor = hit >= 0 && _items[hit].Key != null && ItemClicked != null ? Cursors.Hand : Cursors.Default;
            if (hit != _hover || hit >= 0) { _hover = hit; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int hit = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && hit >= 0 && _items[hit].Key != null && ItemClicked != null) ItemClicked(_items[hit]);
        }

        private int HitTest(Point pt)
        {
            if (!HasData) return -1;
            foreach (KeyValuePair<RectangleF, int> h in _hits)
                if (h.Key.Contains(pt) && h.Value < _items.Count) return h.Value;
            if (Kind != ChartKind.Donut || _sliceStart.Length != _items.Count) return -1;

            float dx = pt.X - _donutCenter.X, dy = pt.Y - _donutCenter.Y;
            double r = Math.Sqrt(dx * dx + dy * dy);
            if (r < _donutInner - 4 || r > _donutOuter + 6) return -1;
            double a = Math.Atan2(dy, dx) * 180 / Math.PI;   // -180…180, 0 = right, clockwise on screen
            for (int i = 0; i < _items.Count; i++)
            {
                if (_sliceSweep[i] <= 0) continue;
                double rel = ((a - _sliceStart[i]) % 360 + 360) % 360;
                if (rel <= _sliceSweep[i]) return i;
            }
            return -1;
        }

        // ===================== Numbers =====================
        internal static string Count(double n)
        {
            return n.ToString("N0", CultureInfo.InvariantCulture);
        }

        internal static string Percent(double part, double whole)
        {
            return whole <= 0 ? "0%" : (part / whole).ToString("0.0%", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Colours of the dashboard charts, validated for colour-blind separation and contrast on the app's light (#FFFFFF)
    /// and dark (#1C1D2A) surfaces. Categorical: blue, orange, aqua in that fixed order. Status (card validity) colours
    /// are kept for status only and always come with their label. "Not given" is a neutral gray.
    /// </summary>
    internal static class DashboardColors
    {
        private static Color Pick(string light, string dark) { return ColorTranslator.FromHtml(Theme.Dark ? dark : light); }

        public static readonly Color Series1 = Pick("#257de0", "#338ced");   // blue
        public static readonly Color Series2 = Pick("#f47230", "#e76624");   // orange
        public static readonly Color Series3 = Pick("#00b894", "#00a888");   // aqua
        public static readonly Color Neutral = Pick("#b4b7c8", "#5c5f78");   // not given / unknown

        public static readonly Color Good = ColorTranslator.FromHtml("#0aac23");
        public static readonly Color Warn = ColorTranslator.FromHtml("#fbb315");
        public static readonly Color Critical = ColorTranslator.FromHtml("#dc3c3d");
    }
}
