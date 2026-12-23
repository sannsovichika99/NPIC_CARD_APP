using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Card Check: the cards checked with the phone app (Scan → Check card: NPIC-ID in the QR code, RFID chip over NFC, or
    /// typed), live, in the main window in place of the cards (Card Check in the greeting row, Report → Card Check, Ctrl+Shift+7).
    ///   Tiles:  cards checked, valid, need attention (expired, lost, replaced, not in the list) and unknown, of the period.
    ///   Left:   the card checked last, or the row chosen: the verdict, the photo, the student and each check.
    ///   Right:  the checks of the period (card-checks.csv), newest first; double-click opens the student's card.
    /// The verdict comes from <see cref="CardVerifier"/>, as the phone shows it.
    /// </summary>
    internal sealed class CardCheckView : UserControl
    {
        private enum Period { Today = 0, Week = 1, Month = 2 }
        private enum Filter { All = 0, Valid = 1, Attention = 2, Unknown = 3 }
        private enum Col { Time, Result, Id, Name, ReadBy, Phone }

        private readonly AppSettings _settings;
        private List<CardCheck> _checks = new List<CardCheck>();   // of the period, oldest first
        private List<CardCheck> _shown = new List<CardCheck>();    // after the filter and the search, newest first
        private string _readError;
        private bool _filling;

        private readonly MetricCard _statAll, _statValid, _statAttention, _statUnknown;
        private readonly SegmentPicker _segPeriod, _segFilter;
        private readonly SearchField _search;
        private readonly DataGridView _grid;
        private readonly Label _lblEmpty, _lblLink;
        private readonly ResultCard _result;

        /// <summary>Open Student, or a row double-clicked: the NPIC-ID to show on the card page.</summary>
        public event Action<string> StudentOpened;
        /// <summary>Mobile App… was clicked.</summary>
        public event EventHandler MobileAppClicked;

        public CardCheckView(AppSettings settings)
        {
            _settings = settings;
            DoubleBuffered = true;
            BackColor = Theme.AppBack;
            Margin = new Padding(0);
            var tip = new ToolTip();

            // ---- Tiles ----
            _statAll = new MetricCard("Cards checked", Theme.IcoPhone, Theme.Accent);
            _statValid = new MetricCard("Valid", Theme.IcoCheck, Theme.Success);
            _statAttention = new MetricCard("Need attention", Theme.IcoWarning, Theme.Warning);
            _statUnknown = new MetricCard("Unknown card", Theme.IcoQuestion, Theme.Danger);
            tip.SetTip(_statAttention, "Expired, reported lost, replaced by another card, to check by RFID, or not in the loaded student list");
            var stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 124, ColumnCount = 4, RowCount = 1, BackColor = Theme.AppBack,
                Padding = new Padding(0), Margin = new Padding(0)
            };
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            MetricCard[] tiles = { _statAll, _statValid, _statAttention, _statUnknown };
            for (int i = 0; i < tiles.Length; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
                tiles[i].Dock = DockStyle.Fill;
                stats.Controls.Add(tiles[i], i, 0);
            }

            // ---- The card checked last / chosen ----
            _result = new ResultCard();
            _result.OpenClicked += (s, e) => Open(_result.Check);

            // ---- Period, result filter, search | Mobile App… ----
            _segPeriod = new SegmentPicker(new[] { "Today", "Last 7 days", "Last 30 days" }) { Margin = new Padding(0, 6, 10, 0) };
            _segPeriod.SelectedIndex = (int)Period.Today;
            _segPeriod.SelectedIndexChanged += (s, e) => Reload();
            _segFilter = new SegmentPicker(new[] { "All", "Valid", "Need attention", "Unknown card" }) { Margin = new Padding(0, 6, 10, 0) };
            _segFilter.SelectedIndex = (int)Filter.All;
            _segFilter.SelectedIndexChanged += (s, e) => ShowRows(null);
            _search = new SearchField(Theme.UiFont(9.75f)) { Width = 220, Height = 36, Margin = new Padding(0, 1, 0, 0), Chip = "Ctrl+F", Clearable = true, FocusFill = true };
            _search.Box.HandleCreated += (s, e) => Lang.SetCueBanner(_search.Box, "ID, name, card number, phone…");
            _search.Box.TextChanged += (s, e) => ShowRows(null);
            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                BackColor = Theme.Surface, Padding = new Padding(0, 0, 0, 10), Margin = new Padding(0)
            };
            toolbar.Controls.Add(_segPeriod);
            toolbar.Controls.Add(_segFilter);
            toolbar.Controls.Add(_search);

            // ---- The checks ----
            _grid = StudentGroupsForm.NewGrid();
            _grid.VirtualMode = true;
            _grid.MultiSelect = false;
            _grid.RowTemplate.Height = 36;
            _grid.DefaultCellStyle.Padding = new Padding(GridHeader.Pad - 2, 0, 6, 0);
            _grid.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.TextMain;
            GridHeader.Attach(_grid);
            AddColumn(Col.Time, "Time", 84, false);
            AddColumn(Col.Result, "Result", Lang.Khmer ? 200 : 170, false);
            AddColumn(Col.Id, "NPIC-ID", 96, false);
            AddColumn(Col.Name, "Name", 140, true);
            AddColumn(Col.ReadBy, "Read by", 80, false);
            AddColumn(Col.Phone, "Phone", 110, false);
            _grid.Columns[(int)Col.Result].DefaultCellStyle.Font = Theme.UiFont(9f, true);
            _grid.CellValueNeeded += (s, e) => { if (e.RowIndex < _shown.Count) e.Value = CellText(_shown[e.RowIndex], (Col)e.ColumnIndex); };
            _grid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _shown.Count || e.ColumnIndex != (int)Col.Result) return;
                e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = Theme.ReadableInk(Ink(_shown[e.RowIndex].Result));
            };
            _grid.SelectionChanged += (s, e) =>
            {
                if (!_filling && _grid.CurrentRow != null && _grid.CurrentRow.Index < _shown.Count) ShowCheck(_shown[_grid.CurrentRow.Index]);
            };
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.RowIndex < _shown.Count) Open(_shown[e.RowIndex]); };

            _lblEmpty = Lang.Keep(new Label
            {
                Visible = false, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.TextSoft, BackColor = Theme.Surface,
                UseMnemonic = false, Font = Theme.UiFont(9.75f), Padding = new Padding(24, 0, 24, 0)
            });
            _grid.Controls.Add(_lblEmpty);
            _grid.Resize += (s, e) => PlaceEmpty();

            // ---- Footer: the phones ----
            _lblLink = Lang.Keep(new Label
            {
                Dock = DockStyle.Fill, AutoEllipsis = true, UseMnemonic = false, Font = Theme.Small, BackColor = Theme.Surface,
                TextAlign = ContentAlignment.MiddleLeft
            });
            PillButton mobile = ModalUi.SmallIconTool(Theme.IcoPhone, "Mobile App…", (s, e) => MobileAppClicked?.Invoke(this, EventArgs.Empty));
            mobile.Dock = DockStyle.Right;
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Theme.Surface, Padding = new Padding(0, 4, 0, 4) };
            footer.Controls.Add(_lblLink);
            footer.Controls.Add(mobile);

            var list = new ShadowCard(new Padding(20, 14, 20, 4));
            // Docking runs in reverse add order: the fill control first, the edges last.
            list.Controls.Add(_grid);
            list.Controls.Add(footer);
            list.Controls.Add(toolbar);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Theme.AppBack, Padding = new Padding(0), Margin = new Padding(0)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 400f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.Resize += (s, e) => body.ColumnStyles[0].Width = body.Width < 1200 ? 330 : 400;
            body.Controls.Add(_result, 0, 0);
            body.Controls.Add(list, 1, 0);

            Controls.Add(body);
            Controls.Add(stats);
            ShowPhones(false, new List<string>());
        }

        private void AddColumn(Col col, string header, int width, bool fill)
        {
            var c = new DataGridViewTextBoxColumn
            {
                Name = col.ToString(), HeaderText = header, Width = width, MinimumWidth = Math.Min(width, 80),
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            if (fill)
            {
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                c.MinimumWidth = width;
            }
            _grid.Columns.Add(c);
        }

        // ===================== Called by the main window (UI thread) =====================

        /// <summary>Reads the checks of the period again (the view was opened, F5, another period).</summary>
        public void Reload()
        {
            _readError = null;
            _grid.Columns[(int)Col.Time].Width = _segPeriod.SelectedIndex == (int)Period.Today ? 84 : 140;   // with the date
            try { _checks = CardCheckLog.Load(Since); }
            catch (Exception ex) when (CardVerifier.IsReadError(ex))
            {
                _checks = new List<CardCheck>();
                _readError = ex.Message;
            }
            ShowRows(_checks.LastOrDefault());
        }

        /// <summary>A card was just checked on a phone: it comes on top and is shown at the left, whatever was chosen.</summary>
        public void Add(CardCheck check)
        {
            _checks.Add(check);
            _checks.RemoveAll(c => c.CheckedAt < Since);   // left open overnight: Today starts again
            ShowRows(check);
        }

        /// <summary>The line under the list: whether phones can connect, and which are connected.</summary>
        public void ShowPhones(bool running, List<string> phones)
        {
            _lblLink.ForeColor = phones.Count > 0 ? Theme.ReadableInk(Theme.Success) : running ? Theme.TextSoft : Theme.ReadableInk(Theme.Warning);
            _lblLink.Text = !running ? Lang.T("○ The phone link is off. Open Mobile App… and press Start.")
                : phones.Count == 0 ? Lang.T("○ No phone connected. Open Card Studio on the phone.")
                : "● " + Lang.F("Connected: {0}", string.Join(", ", phones));
        }

        /// <summary>Main window keys while the view is shown.</summary>
        public bool HandleKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F5: Reload(); return true;
                case Keys.Control | Keys.F: _search.Box.Focus(); _search.Box.SelectAll(); return true;
                case Keys.Enter:
                    if (!_grid.Focused) return false;
                    Open(_result.Check);
                    return true;
                case Keys.Escape:
                    if (_search.Box.TextLength == 0) return false;
                    _search.Box.Clear();
                    return true;
            }
            return false;
        }

        // ===================== Showing =====================

        private DateTime Since
        {
            get
            {
                switch ((Period)_segPeriod.SelectedIndex)
                {
                    case Period.Week: return DateTime.Today.AddDays(-6);
                    case Period.Month: return DateTime.Today.AddDays(-29);
                    default: return DateTime.Today;
                }
            }
        }

        /// <param name="focus">The check to show at the left; null = keep the one shown.</param>
        private void ShowRows(CardCheck focus)
        {
            var filter = (Filter)_segFilter.SelectedIndex;
            string q = _search.Box.Text.Trim();
            _shown = _checks.Where(c => (filter == Filter.All || GroupOf(c.Result) == filter) && Matches(c, q)).Reverse().ToList();

            CardCheck show = focus ?? _result.Check;
            _filling = true;
            try
            {
                _grid.RowCount = _shown.Count;
                int row = show == null ? -1 : _shown.IndexOf(show);
                if (row >= 0) _grid.CurrentCell = _grid[0, row];   // scrolls to it
                else { _grid.CurrentCell = null; _grid.ClearSelection(); }
                _grid.Invalidate();
            }
            finally { _filling = false; }
            ShowCheck(_checks.Contains(show) ? show : null);

            int all = _checks.Count;
            _statAll.Value = all.ToString("N0");
            _statAll.Caption = Lang.F("{0} student(s)", _checks.Where(c => !string.IsNullOrEmpty(c.StudentId))
                                                              .Select(c => c.StudentId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            ShowShare(_statValid, Filter.Valid);
            ShowShare(_statAttention, Filter.Attention);
            ShowShare(_statUnknown, Filter.Unknown);

            _lblEmpty.ForeColor = _readError != null ? Theme.Danger : Theme.TextSoft;
            _lblEmpty.Text = _readError != null ? Lang.F("Could not read the card checks: {0}", _readError)
                : all > 0 ? Lang.T("No check matches the filter.")
                : _segPeriod.SelectedIndex == (int)Period.Today ? Lang.T("No card checked today.") : Lang.T("No card checked in this period.");
            _lblEmpty.Visible = _shown.Count == 0;
            PlaceEmpty();
        }

        private void ShowShare(MetricCard tile, Filter group)
        {
            int n = _checks.Count(c => GroupOf(c.Result) == group);
            float share = _checks.Count == 0 ? 0 : (float)n / _checks.Count;
            tile.Value = n.ToString("N0");
            tile.Caption = _checks.Count == 0 ? "" : (int)Math.Round(share * 100) + "%";
            tile.SetBar(new[] { share }, new[] { tile.Color });
        }

        private void ShowCheck(CardCheck check)
        {
            string path = check == null ? null : CardRenderer.FindPhoto(_settings.PhotoFolder, check.StudentId);
            _result.Show(check, path);
        }

        private void PlaceEmpty()
        {
            int top = _grid.ColumnHeadersHeight;
            _lblEmpty.Bounds = new Rectangle(0, top, _grid.ClientSize.Width, Math.Max(0, _grid.ClientSize.Height - top));
        }

        private void Open(CardCheck check)
        {
            if (check != null && !string.IsNullOrEmpty(check.StudentId)) StudentOpened?.Invoke(check.StudentId);
        }

        private static Filter GroupOf(CardCheckResult result)
        {
            return result == CardCheckResult.Valid ? Filter.Valid : result == CardCheckResult.Unknown ? Filter.Unknown : Filter.Attention;
        }

        private static bool Matches(CardCheck c, string q)
        {
            if (q.Length == 0) return true;
            string card = RfidSearch.QueryKey(q);
            return new[] { c.StudentId, c.NameKh, c.NameEn, c.Phone, c.Code, c.Faculty }
                       .Any(v => v != null && v.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (card != null && RfidSearch.Key(c.RfidUid).Contains(card));
        }

        private string CellText(CardCheck c, Col col)
        {
            switch (col)
            {
                case Col.Time: return c.CheckedAt.Date == DateTime.Today ? c.CheckedAt.ToString("HH:mm:ss") : AppDate.FormatWithTime(c.CheckedAt);
                case Col.Result: return Mark(c.Result) + "  " + Lang.T(CardCheck.Title(c.Result));
                case Col.Id: return string.IsNullOrEmpty(c.StudentId) ? "—" : c.StudentId;
                case Col.Name: return string.IsNullOrEmpty(c.StudentId) ? c.Code : (c.NameKh + "  " + c.NameEn).Trim();
                case Col.ReadBy: return ReadBy(c.Kind);
                default: return c.Phone;
            }
        }

        private static string Mark(CardCheckResult r)
        {
            return r == CardCheckResult.Valid ? "✔" : IsWarning(r) ? "⚠" : "✘";
        }

        /// <summary>Not refused, but someone should look: amber instead of red.</summary>
        private static bool IsWarning(CardCheckResult r)
        {
            return r == CardCheckResult.NotInList || r == CardCheckResult.CheckRfid;
        }

        private static string ReadBy(CardCheckKind kind)
        {
            return Lang.T(kind == CardCheckKind.Nfc ? "RFID" : kind == CardCheckKind.Typed ? "Typed" : "QR code");
        }

        private static Color Ink(CardCheckResult r)
        {
            return r == CardCheckResult.Valid ? Theme.Success : IsWarning(r) ? Theme.Warning : Theme.Danger;
        }

        // ===================== The card at the left =====================

        /// <summary>One check in full: a verdict band to read from a distance, the photo and the student, then each check on a line.</summary>
        private sealed class ResultCard : ShadowCard
        {
            private const int Inner = 18, PhotoW = 96, PhotoH = 124;
            private static readonly Font BodyFont = Theme.UiFont(9f), VerdictFont = Theme.UiFont(14f, true), KhmerFont = new Font(CardFonts.UI, 12f, FontStyle.Bold);
            private readonly PillButton _open;
            private Image _photo;
            private string _photoKey;

            public CardCheck Check { get; private set; }
            public event EventHandler OpenClicked;

            public ResultCard() : base(new Padding(Inner, Inner, Inner, 14))
            {
                _open = ModalUi.Button("Open Student", PillKind.Secondary, (s, e) => OpenClicked?.Invoke(this, EventArgs.Empty));
                _open.Dock = DockStyle.Bottom;
                _open.Visible = false;
                Controls.Add(_open);
            }

            public void Show(CardCheck check, string photoPath)
            {
                Check = check;
                LoadPhoto(photoPath);
                _open.Visible = check != null && !string.IsNullOrEmpty(check.StudentId);
                AccessibleName = check == null ? "" : Lang.T(CardCheck.Title(check.Result)) + " " + check.StudentId;
                Invalidate();
            }

            private void LoadPhoto(string path)
            {
                string key = null;
                try { if (path != null) key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks; }
                catch (Exception ex) when (CardVerifier.IsReadError(ex)) { }
                if (key == _photoKey) return;
                _photoKey = key;
                if (_photo != null) _photo.Dispose();
                _photo = null;
                if (key == null) return;
                try
                {
                    // Read into memory, so the file stays free for a new photo, and kept small: phone photos are 12 MP.
                    using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                    using (Image img = Image.FromStream(ms))
                    {
                        CardRenderer.ApplyExifOrientation(img);
                        const int w = PhotoW * 2, h = PhotoH * 2;
                        float scale = Math.Max((float)w / img.Width, (float)h / img.Height);
                        float dw = img.Width * scale, dh = img.Height * scale;
                        var small = new Bitmap(w, h);
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(img, (w - dw) / 2, (h - dh) / 3, dw, dh);   // the top third for faces, as on the card
                        }
                        _photo = small;
                    }
                }
                catch (Exception ex) when (CardVerifier.IsReadError(ex) || ex is ArgumentException || ex is OutOfMemoryException ||
                                           ex is System.Runtime.InteropServices.ExternalException) { }   // shown as no photo
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _photo != null) _photo.Dispose();
                base.Dispose(disposing);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                RectangleF card = CardBounds;
                float x = card.X + Inner, y = card.Y + Inner, w = card.Width - 2 * Inner;
                if (w < 120) return;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                if (Check == null)
                {
                    float top = card.Y + Math.Max(40, card.Height / 2 - 90);
                    var disc = new RectangleF(card.X + (card.Width - 72) / 2, top, 72, 72);
                    using (var b = new SolidBrush(Theme.AccentSoft)) g.FillEllipse(b, disc);
                    Theme.DrawIcon(g, Theme.IcoPhone, 30f, Theme.Accent, disc);
                    Centre(g, Lang.T("Waiting for a card"), Theme.CardTitle, Theme.TextMain, new RectangleF(x, disc.Bottom + 14, w, 26));
                    Centre(g, Lang.T("On the phone: Scan → Check card. Scan the QR code, hold the RFID card to the phone, or type the NPIC-ID."),
                        BodyFont, Theme.TextSoft, new RectangleF(x, disc.Bottom + 44, w, 70));
                    return;
                }

                // ---- Verdict ----
                Color ink = Ink(Check.Result);
                Color soft = Check.Result == CardCheckResult.Valid ? Theme.SuccessSoft
                           : IsWarning(Check.Result) ? Theme.WarningSoft : Theme.DangerSoft;
                var band = new RectangleF(x, y, w, 68);
                using (GraphicsPath p = Theme.RoundRect(band, 12))
                using (var b = new SolidBrush(soft)) g.FillPath(b, p);
                var icon = new RectangleF(x + 14, y + 14, 40, 40);
                using (var b = new SolidBrush(ink)) g.FillEllipse(b, icon);
                Theme.DrawIcon(g, Check.Result == CardCheckResult.Valid ? Theme.IcoCheck
                                : IsWarning(Check.Result) ? Theme.IcoWarning
                                : Check.Result == CardCheckResult.Unknown ? Theme.IcoQuestion : Theme.IcoError, 18f, Theme.Surface, icon);
                float tx = icon.Right + 12, tw = band.Right - tx - 8;
                Line(g, Lang.T(CardCheck.Title(Check.Result)), VerdictFont, Theme.ReadableInk(ink), tx, y + 9, tw, 30);
                string when = Check.CheckedAt.Date == DateTime.Today ? Check.CheckedAt.ToString("HH:mm:ss") : AppDate.FormatWithTime(Check.CheckedAt);
                Line(g, string.Join("  ·  ", new[] { when, ReadBy(Check.Kind), Check.Phone }.Where(s => !string.IsNullOrEmpty(s))),
                    Theme.Small, Theme.TextSoft, tx, y + 39, tw, 20);
                y = band.Bottom + 16;

                // ---- Photo and student ----
                if (!string.IsNullOrEmpty(Check.StudentId))
                {
                    var photo = new RectangleF(x, y, PhotoW, PhotoH);
                    using (GraphicsPath p = Theme.RoundRect(photo, 10))
                    {
                        using (var b = new SolidBrush(Theme.Tile)) g.FillPath(b, p);
                        if (_photo != null)
                        {
                            GraphicsState state = g.Save();
                            g.SetClip(p);
                            g.DrawImage(_photo, photo);
                            g.Restore(state);
                        }
                        else Theme.DrawIcon(g, Theme.IcoPeople, 30f, Theme.TextMuted, photo);
                    }
                    float ix = photo.Right + 16, iw = x + w - ix;
                    Line(g, Check.NameKh, KhmerFont, Theme.TextMain, ix, y, iw, 32);
                    Line(g, Check.NameEn, Theme.CardTitle, Theme.TextMain, ix, y + 33, iw, 24);
                    Line(g, Check.StudentId, Theme.CardTitle, Theme.ReadableInk(Theme.Accent), ix, y + 57, iw, 24);
                    using (var f = new Font(CardFonts.UI, 9f))
                    {
                        Line(g, Check.Faculty, f, Theme.TextSoft, ix, y + 82, iw, 21);
                        Line(g, Check.Level, f, Theme.TextSoft, ix, y + 103, iw, 21);
                    }
                    y = photo.Bottom + 14;
                }

                // ---- Each check ----
                float bottom = (_open.Visible ? _open.Top : card.Bottom) - 6;
                foreach (Fact f in Facts(Check))
                {
                    // GDI+, so long Khmer text breaks between words (Localization\KhmerBreaks.cs)
                    float h = Math.Max(26, (float)Math.Ceiling(g.MeasureString(f.Text, BodyFont, (int)w - 30).Height) + 9);
                    if (y + h > bottom) break;
                    Line(g, f.Mark, BodyFont, Theme.ReadableInk(f.Ink), x + 4, y + 4, 24, 18);
                    using (var b = new SolidBrush(Theme.TextMain)) g.DrawString(f.Text, BodyFont, b, new RectangleF(x + 28, y + 4, w - 30, h - 4));
                    y += h;
                }
            }

            private static void Line(Graphics g, string text, Font font, Color color, float x, float y, float w, float h)
            {
                TextRenderer.DrawText(g, text ?? "", font, Rectangle.Round(new RectangleF(x, y, w, h)), color,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            private static void Centre(Graphics g, string text, Font font, Color color, RectangleF r)
            {
                using (var b = new SolidBrush(color))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                    g.DrawString(text, font, b, r, sf);
            }

            private struct Fact
            {
                public string Mark, Text;
                public Color Ink;
            }

            private static Fact Good(string text) { return new Fact { Mark = "✔", Text = text, Ink = Theme.Success }; }
            private static Fact Warn(string text) { return new Fact { Mark = "⚠", Text = text, Ink = Theme.Warning }; }
            private static Fact Bad(string text) { return new Fact { Mark = "✘", Text = text, Ink = Theme.Danger }; }

            private static IEnumerable<Fact> Facts(CardCheck c)
            {
                if (c.Result == CardCheckResult.CheckRfid)
                    yield return Warn(Lang.T("This student has a card reported lost, with the same QR code. Hold the RFID card to the phone to see which one this is."));
                switch (c.Result)
                {
                    case CardCheckResult.Unknown:
                        yield return Bad(Lang.T("No student, RFID card or printed card matches."));
                        yield return new Fact { Mark = "›", Text = Lang.F("Read: {0}", c.Code), Ink = Theme.TextSoft };
                        yield break;
                    case CardCheckResult.Blocked:
                        yield return Bad(Lang.F("RFID card {0} was reported lost on {1}. Do not accept it.", c.RfidUid, AppDate.Reformat(c.OldCardAt)));
                        break;
                    case CardCheckResult.Replaced:
                        yield return Bad(Lang.F("RFID card {0} was taken out of use on {1}.", c.RfidUid, AppDate.Reformat(c.OldCardAt)));
                        break;
                    case CardCheckResult.NotInList:
                        yield return Warn(Lang.T("The student is not in the list loaded in Card Studio."));
                        break;
                    case CardCheckResult.Expired:
                        yield return Bad(Lang.F("Card expired on {0}", DateOf(c.ValidUntil)));
                        break;
                    default:
                        DateTime end;
                        yield return string.IsNullOrEmpty(c.ValidUntil) ? Warn(Lang.T("No end date in the student list"))
                                   : KhmerText.TryParseDate(c.ValidUntil, out end) ? Good(Lang.F("Valid until {0}", AppDate.Format(end)))
                                   : Warn(Lang.F("The end date in the student list cannot be read: {0}", c.ValidUntil));
                        break;
                }
                yield return c.PrintedAt.HasValue ? Good(Lang.F("Printed on {0}", AppDate.FormatWithTime(c.PrintedAt.Value)))
                                                  : Warn(Lang.T("No print in the history"));
                if (c.Result != CardCheckResult.Blocked && c.Result != CardCheckResult.Replaced)
                    yield return string.IsNullOrEmpty(c.RfidUid) ? Warn(Lang.T("No RFID card saved")) : Good(Lang.F("Card number {0}", c.RfidUid));
            }

            private static string DateOf(string listDate)
            {
                DateTime d;
                return KhmerText.TryParseDate(listDate, out d) ? AppDate.Format(d) : listDate;
            }
        }
    }
}
