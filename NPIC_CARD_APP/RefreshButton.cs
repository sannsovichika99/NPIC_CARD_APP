using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Square refresh button in the style of the toolbar fields (rounded, soft fill, same height as the search box and the
    /// filter drop-downs). <see cref="PlayDone"/> confirms a refresh the user asked for: the arrows turn once, then a green
    /// ✓ shows for a moment. Click, Enter or Space raises <see cref="Control.Click"/>.
    /// </summary>
    internal sealed class RefreshButton : Control
    {
        private const int Radius = 10, SpinMs = 650, CheckMs = 1100;
        private readonly Timer _anim = new Timer { Interval = 15 };
        private DateTime _start;
        private float _angle;
        private bool _hover, _down, _check;

        public RefreshButton()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                     ControlStyles.Selectable, true);
            BackColor = Theme.Surface;
            Size = new Size(38, 38);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = Lang.T("Refresh");
            _anim.Tick += (s, e) => Animate();
        }

        /// <summary>The refresh is done: one turn of the arrows, then a green ✓ for a moment.</summary>
        public void PlayDone()
        {
            _start = DateTime.Now;
            _check = false;
            _anim.Start();
            Invalidate();
        }

        private void Animate()
        {
            double t = (DateTime.Now - _start).TotalMilliseconds;
            if (t < SpinMs)
            {
                double x = t / SpinMs;
                _angle = (float)(360 * (1 - Math.Pow(1 - x, 3)));   // ease-out: fast start, gentle stop
                _check = false;
            }
            else if (t < SpinMs + CheckMs)
            {
                _angle = 0;
                _check = true;
            }
            else
            {
                _anim.Stop();
                _angle = 0;
                _check = false;
            }
            Invalidate();
        }

        // ===================== Mouse & keys =====================
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _anim.Dispose();
            base.Dispose(disposing);
        }

        // ===================== Painting =====================
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Theme.HighQuality(g);
            bool focus = Focused && ShowFocusCues, busy = _anim.Enabled;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath p = Theme.RoundRect(r, Radius))
            {
                Color fill = _down ? Theme.AccentSoft
                           : _hover ? Blend(Theme.SurfaceAlt, Theme.AccentSoft, 0.5f)
                           : Theme.SurfaceAlt;
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                Color edge = focus ? Theme.AccentLight
                           : _hover || busy ? Color.FromArgb(150, Theme.AccentLight)
                           : Theme.Border;
                using (var pen = new Pen(edge, focus ? 1.5f : 1f)) g.DrawPath(pen, p);
            }

            float cx = Width / 2f, cy = Height / 2f;
            if (_check)
            {
                const float d = 22f;
                var disc = new RectangleF(cx - d / 2, cy - d / 2, d, d);
                using (var b = new SolidBrush(DashboardColors.Good)) g.FillEllipse(b, disc);
                Theme.DrawIcon(g, Theme.IcoCheck, 11f, Color.White, disc);
                return;
            }

            Color ink = _hover || busy || _down ? Theme.Accent : Theme.TextSoft;
            GraphicsState state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(_angle);
            Theme.DrawIcon(g, Theme.IcoSync, 15f, ink, new RectangleF(-14, -14, 28, 28));
            g.Restore(state);
        }

        private static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
    }
}
