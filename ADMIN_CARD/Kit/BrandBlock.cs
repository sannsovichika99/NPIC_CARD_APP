using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

// The sidebar's logo block. Card Studio dropped it from its UI kit (UiKit.cs) when its sidebar became a menu bar; the admin tool
// still has a sidebar, so it keeps its own copy here.

namespace NPIC_CARD_APP
{
    /// <summary>Sidebar brand block: logo badge, app name and subtitle, with a divider underneath.</summary>
    internal sealed class BrandBlock : Control
    {
        private readonly Image _logo;
        private readonly string _subtitle;

        public BrandBlock(string title, string subtitle, Image logo)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
                     ControlStyles.UserPaint, true);
            Text = title; _subtitle = Lang.T(subtitle); _logo = logo;
            BackColor = Theme.Surface;
            Dock = DockStyle.Top;
            Height = 96;
        }

        private bool _compact;
        /// <summary>Icon-only sidebar: just the logo badge, centred.</summary>
        public bool Compact { get { return _compact; } set { if (_compact != value) { _compact = value; Invalidate(); } } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Surface);
            Theme.HighQuality(g);

            var badge = new RectangleF(_compact ? (Width - 44) / 2f : 18, _compact ? 26 : 24, _compact ? 44 : 48, _compact ? 44 : 48);
            Theme.DrawShadow(g, badge, 12, _logo != null ? Theme.BrandBlue : Theme.Accent, 6, 14, 3f);
            using (GraphicsPath p = Theme.RoundRect(badge, 12))
            {
                if (_logo != null)
                {
                    // The logo's navy line art needs a light tile, so the badge stays white in dark mode too.
                    using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(Theme.Dark ? 0 : 60, Theme.BrandBlue))) g.DrawPath(pen, p);
                    RectangleF inner = badge;
                    inner.Inflate(-3, -3);
                    float scale = Math.Min(inner.Width / _logo.Width, inner.Height / _logo.Height);
                    float w = _logo.Width * scale, h = _logo.Height * scale;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(_logo, inner.X + (inner.Width - w) / 2, inner.Y + (inner.Height - h) / 2, w, h);
                }
                else
                {
                    using (var b = new LinearGradientBrush(badge, Theme.VioletA, Theme.VioletB, 45f)) g.FillPath(b, p);
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    Theme.DrawText(g, "NP", Theme.NavBold, Color.White, badge, StringAlignment.Center);
                    g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                }
            }

            int inset = 20;
            if (!_compact)
            {
                Theme.DrawText(g, Text, Theme.Brand, Theme.TextMain, new RectangleF(76, 28, Width - 82, 22));
                Theme.DrawText(g, _subtitle, Theme.Small, Theme.TextMuted, new RectangleF(76, 49, Width - 82, 18));
            }
            else
            {
                inset = 14;
            }
            using (var pen = new Pen(Theme.GridLine))
                g.DrawLine(pen, inset, Height - 1, Width - inset, Height - 1);
        }
    }
}
