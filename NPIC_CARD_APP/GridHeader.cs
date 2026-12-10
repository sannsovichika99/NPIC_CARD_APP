using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// The table header of the Student List, for any <see cref="DataGridView"/>: one soft band with rounded ends under every
    /// column, the column names in small semibold muted text, the sorted column in the accent colour with ↑ / ↓, and the column
    /// under the mouse a little darker (with a faint ↑ and a hand cursor when a click sorts by it).
    /// Call <see cref="Attach"/> once the grid is made; a centred column (HeaderCell alignment MiddleCenter) has a centred name.
    /// </summary>
    internal sealed class GridHeader
    {
        public const int Height = 44, Pad = 12, Radius = 10;
        private const string IcoArrowUp = "", IcoArrowDown = "";   // Up / Down (Segoe Fluent Icons / MDL2 Assets)
        private static readonly Font HeaderFont = Theme.UiFont(Lang.Khmer ? 8.5f : 8.25f, true);

        private readonly DataGridView _grid;
        private readonly Func<int> _sortedColumn;
        private readonly Func<bool> _descending;
        private int _hover = -1;

        private GridHeader(DataGridView grid, Func<int> sortedColumn, Func<bool> descending)
        {
            _grid = grid;
            _sortedColumn = sortedColumn ?? (() => grid.SortedColumn != null && grid.SortOrder != SortOrder.None ? grid.SortedColumn.Index : -1);
            _descending = descending ?? (() => grid.SortOrder == SortOrder.Descending);
        }

        /// <summary>
        /// Draws the grid's header this way from now on. The sorted column is the grid's own (<see cref="DataGridView.SortedColumn"/>)
        /// unless <paramref name="sortedColumn"/> / <paramref name="descending"/> say it (a grid that sorts its rows itself).
        /// Cell text should start <see cref="Pad"/> − 2 px in (DefaultCellStyle.Padding.Left) to line up with the names.
        /// </summary>
        public static GridHeader Attach(DataGridView grid, Func<int> sortedColumn = null, Func<bool> descending = null)
        {
            var header = new GridHeader(grid, sortedColumn, descending);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = Height;
            // The header area right of the last column matches the band's background.
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Surface;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Surface;
            grid.CellPainting += header.OnCellPainting;
            grid.CellMouseEnter += (s, e) => header.SetHover(e.RowIndex == -1 ? e.ColumnIndex : -1);
            grid.CellMouseLeave += (s, e) => { if (e.RowIndex == -1) header.SetHover(-1); };
            grid.MouseLeave += (s, e) => header.SetHover(-1);
            return header;
        }

        private void OnCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex != -1 || e.ColumnIndex < 0) return;
            Graphics g = e.Graphics;
            Rectangle cell = e.CellBounds;
            DataGridViewColumn column = _grid.Columns[e.ColumnIndex];
            bool first = column == _grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            bool last = column == _grid.Columns.GetLastColumn(DataGridViewElementStates.Visible, DataGridViewElementStates.None);
            bool sorted = e.ColumnIndex == _sortedColumn(), hover = e.ColumnIndex == _hover;
            bool sortable = column.SortMode != DataGridViewColumnSortMode.NotSortable;

            GraphicsState state = g.Save();
            try
            {
                using (var back = new SolidBrush(Theme.Surface)) g.FillRectangle(back, cell);
                g.SetClip(cell);
                Theme.HighQuality(g);
                // Straight sides run 1 px past the cell, so the pieces of the band meet without an anti-aliased seam.
                var band = new RectangleF(first ? cell.X + 0.5f : cell.X - 1, cell.Y + 4,
                                          cell.Width + (first ? -0.5f : 1) + (last ? -1.5f : 1), cell.Height - 10);
                using (GraphicsPath p = BandPath(band, first, last, Radius))
                using (var fill = new SolidBrush(Theme.SurfaceAlt))
                    g.FillPath(fill, p);
                // The sorted column and the one under the mouse: a pill of accent tint inside the band.
                if ((hover && sortable) || sorted)
                {
                    var pill = new RectangleF(cell.X + 4, band.Y + 4, cell.Width - 8, band.Height - 8);
                    if (pill.Width > 8 && pill.Height > 8)
                        using (GraphicsPath p = Theme.RoundRect(pill, Math.Min(8, pill.Height / 2)))
                        using (var tint = new SolidBrush(Color.FromArgb(Theme.Dark ? 48 : sorted ? 26 : 16, Theme.Accent)))
                            g.FillPath(tint, p);
                }

                Color ink = sorted ? Theme.Accent : hover && sortable ? Theme.TextMain : Theme.TextMuted;
                string text = column.HeaderText ?? "";
                bool arrow = sorted || (hover && sortable);
                const int arrowW = 14;
                int textW = TextRenderer.MeasureText(g, text, HeaderFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                textW = Math.Min(textW, Math.Max(0, cell.Width - Pad - 6 - (arrow ? arrowW : 0)));
                bool centre = column.HeaderCell.Style.Alignment == DataGridViewContentAlignment.MiddleCenter;
                int x = centre ? cell.X + (cell.Width - textW - (arrow ? arrowW : 0)) / 2 : cell.X + Pad;
                var textBox = new Rectangle(x, (int)band.Y, textW + 1, (int)band.Height);
                TextRenderer.DrawText(g, text, HeaderFont, textBox, ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if (arrow)
                {
                    string glyph = sorted && _descending() ? IcoArrowDown : IcoArrowUp;
                    Color tone = sorted ? Theme.Accent : Color.FromArgb(150, Theme.TextMuted);
                    Theme.DrawIcon(g, glyph, 8f, tone, new RectangleF(textBox.Right + 3, band.Y, arrowW - 3, band.Height));
                }
            }
            finally { g.Restore(state); }
            e.Handled = true;
        }

        /// <summary>A rectangle with rounded corners only on the chosen ends (the first and the last column of the band).</summary>
        private static GraphicsPath BandPath(RectangleF r, bool roundLeft, bool roundRight, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (roundLeft) p.AddArc(r.X, r.Y, d, d, 180, 90);
            else p.AddLine(r.X, r.Y, r.X + 1, r.Y);
            if (roundRight)
            {
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            }
            else
            {
                p.AddLine(r.Right - 1, r.Y, r.Right, r.Y);
                p.AddLine(r.Right, r.Bottom, r.Right - 1, r.Bottom);
            }
            if (roundLeft) p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            else p.AddLine(r.X + 1, r.Bottom, r.X, r.Bottom);
            p.CloseFigure();
            return p;
        }

        /// <summary>The header cell under the mouse (−1: none) is drawn highlighted, with a hand cursor when a click sorts.</summary>
        private void SetHover(int column)
        {
            if (column == _hover) return;
            int old = _hover;
            _hover = column;
            if (old >= 0 && old < _grid.ColumnCount) _grid.InvalidateCell(old, -1);
            if (column >= 0 && column < _grid.ColumnCount) _grid.InvalidateCell(column, -1);
            bool sortable = column >= 0 && column < _grid.ColumnCount && _grid.Columns[column].SortMode != DataGridViewColumnSortMode.NotSortable;
            _grid.Cursor = sortable ? Cursors.Hand : Cursors.Default;
        }
    }
}
