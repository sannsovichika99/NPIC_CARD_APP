using System;
using System.Drawing;
using System.Windows.Forms;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// The alert in the bottom-right corner of the screen when a student sends a correction with /update to the bot (who,
    /// which NPIC-ID and what to change), or writes to the staff with /message. It does not take the focus, stays 12 seconds (longer while the mouse is on
    /// it), and clicking it opens the request or message. One at a time: a new one replaces the text and counts up (per title).
    /// </summary>
    internal sealed class TelegramCorrectionToast : Form
    {
        private const int VisibleSeconds = 12;
        private static TelegramCorrectionToast _current;

        private readonly Label _title, _body, _hint, _close;
        private readonly Timer _timer = new Timer { Interval = VisibleSeconds * 1000 };
        private Action _open;
        private string _shownTitle;
        private int _count;

        private TelegramCorrectionToast()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Surface;
            Size = new Size(380, 150);
            Padding = new Padding(18, 12, 12, 12);
            Cursor = Cursors.Hand;

            _close = new Label
            {
                Text = "✕", AutoSize = false, Size = new Size(24, 24), TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.TextMuted, Font = Theme.Nav, Location = new Point(Width - 34, 8), Cursor = Cursors.Default
            };
            _close.Click += (s, e) => Close();
            _title = new Label
            {
                AutoSize = false, Location = new Point(18, 12), Size = new Size(Width - 56, 26),
                Font = Theme.CardTitle, ForeColor = Theme.Accent, AutoEllipsis = true
            };
            _body = new Label
            {
                AutoSize = false, Location = new Point(18, 40), Size = new Size(Width - 30, 78),
                Font = Theme.Nav, ForeColor = Theme.TextMain, AutoEllipsis = true
            };
            _hint = new Label
            {
                AutoSize = false, Location = new Point(18, Height - 28), Size = new Size(Width - 30, 20),
                Font = Theme.Small, ForeColor = Theme.TextMuted
            };
            Controls.AddRange(new Control[] { _close, _title, _body, _hint });

            foreach (Control c in new Control[] { this, _title, _body, _hint })
            {
                c.Click += (s, e) => { Action open = _open; Close(); if (open != null) open(); };
                c.MouseEnter += (s, e) => _timer.Stop();
                c.MouseLeave += (s, e) => { if (!Bounds.Contains(Cursor.Position)) _timer.Start(); };
            }
            _timer.Tick += (s, e) => Close();
        }

        /// <summary>
        /// Shows the alert (or updates the one on screen) near <paramref name="owner"/>'s screen corner;
        /// <paramref name="hint"/> (translated) says what a click does.
        /// </summary>
        public static void Show(Form owner, string title, string body, string hint, Action open)
        {
            TelegramCorrectionToast t = _current;
            if (t == null || t.IsDisposed)
            {
                t = _current = new TelegramCorrectionToast();
                t.FormClosed += (s, e) => { if (_current == s) _current = null; };
            }
            t._count = t._shownTitle == title ? t._count + 1 : 1;
            t._shownTitle = title;
            t._title.Text = t._count > 1 ? title + "  (" + t._count + ")" : title;
            t._body.Text = body;
            t._hint.Text = hint;
            t._open = open;

            Rectangle area = Screen.FromControl(owner).WorkingArea;
            t.Location = new Point(area.Right - t.Width - 16, area.Bottom - t.Height - 16);
            if (!t.Visible) t.Show();   // ShowWithoutActivation: the focus stays where the user is typing
            t._timer.Stop();
            t._timer.Start();
            System.Media.SystemSounds.Asterisk.Play();
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, CS_DROPSHADOW = 0x20000;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var stripe = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(stripe, 0, 0, 5, Height);
            using (var pen = new Pen(Theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
