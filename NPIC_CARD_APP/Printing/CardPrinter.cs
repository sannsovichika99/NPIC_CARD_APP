using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.Text;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP.Printing
{
    public class CardPrinter
    {
        private const float HundredthInchToMm = 0.254f;
        private readonly AppSettings _settings;

        /// <summary>Paper / source / size Windows actually used for the last job (filled while printing).</summary>
        public string LastJobInfo { get; private set; }

        public CardPrinter(AppSettings settings)
        {
            _settings = settings;
        }

        public PrinterSettings CreatePrinterSettings()
        {
            var ps = new PrinterSettings { PrinterName = _settings.PrinterName };
            if (!ps.IsValid)
                throw new InvalidOperationException("Printer not found: " + _settings.PrinterName);

            byte[] devMode = SavedDevMode();
            if (devMode != null)
            {
                try
                {
                    PrinterDevMode.Apply(ps, devMode);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        "Saved driver settings could not be applied. Open 'Driver Setup...' again.", ex);
                }
            }
            return ps;
        }

        /// <summary>The DEVMODE saved by 'Driver Setup...', or null. Throws if it belongs to another printer.</summary>
        private byte[] SavedDevMode()
        {
            if (string.IsNullOrEmpty(_settings.DevModeBase64)) return null;

            byte[] devMode;
            try { devMode = Convert.FromBase64String(_settings.DevModeBase64); }
            catch (FormatException) { throw new InvalidOperationException("Saved driver settings are damaged. Open 'Driver Setup...' again."); }

            // DEVMODEW starts with dmDeviceName: 32 UTF-16 chars (the printer name, cut to 31 chars)
            if (devMode.Length >= 64)
            {
                string device = Encoding.Unicode.GetString(devMode, 0, 64);
                int end = device.IndexOf('\0');
                if (end >= 0) device = device.Substring(0, end);
                if (device.Length > 0 && !_settings.PrinterName.StartsWith(device, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Saved driver settings are for \"" + device + "\", not \"" + _settings.PrinterName +
                        "\".\nOpen 'Driver Setup...' again.");
                }
            }
            return devMode;
        }

        /// <summary>Prints one tray load: slots[0] on slot 1, slots[1] on slot 2 … (null = leave that slot blank).</summary>
        public void Print(IList<Bitmap> slots, string documentName)
        {
            Send(documentName, (g, page) => DrawLoad(g, slots));
        }

        /// <summary>Draws one tray load (slots[i] on slot i + 1, nulls skipped) at the calibrated slot positions.</summary>
        public void DrawLoad(Graphics g, IList<Bitmap> slots)
        {
            for (int i = 0; i < slots.Count && i < AppSettings.MaxSlots; i++)
            {
                if (slots[i] == null) continue;
                PointF p = _settings.SlotPosition(i);
                DrawCard(g, slots[i], p.X, p.Y);
            }
        }

        /// <summary>
        /// Prints the <see cref="PositionGrid"/> over the WHOLE page. The L8050 only prints inside the ID-card
        /// area of the tray, so whatever lands on a card shows where that slot really is (see FindPositionForm).
        /// </summary>
        public void PrintPositionFinder()
        {
            Send("Card Studio Position Finder", (g, page) =>
            {
                // Cover at least 0..330 mm in both directions, whatever page size the driver reports
                // (anything outside the real page is simply clipped).
                float maxX = Math.Max(330f, page.Width + 10f);
                float maxY = Math.Max(330f, page.Height + 10f);
                PositionGrid.Draw(g, new RectangleF(0f, 0f, maxX, maxY));
            });
        }

        /// <summary>
        /// Builds a print job with the saved driver settings, millimetre units and the physical page corner as origin.
        /// drawPage(g, pageSizeMm, pageIndex) is called once per page. Used for printing.
        /// The caller disposes the document.
        /// </summary>
        public PrintDocument CreateDocument(string documentName, int pageCount, Action<Graphics, SizeF, int> drawPage)
        {
            var doc = new PrintDocument();
            try
            {
                doc.PrinterSettings = CreatePrinterSettings();
                byte[] devMode = SavedDevMode();
                if (devMode != null)
                    PrinterDevMode.Apply(doc.DefaultPageSettings, devMode);   // paper source / size for this job
                // Slot X/Y, the tray view and the card pockets all assume a portrait page. A "Landscape" left in
                // the saved driver settings would make Windows turn the page 90° → the card prints sideways.
                doc.DefaultPageSettings.Landscape = false;
                doc.DocumentName = documentName;
                doc.OriginAtMargins = false;
                doc.PrintController = new StandardPrintController(); // no "Printing page 1" popup

                int pageIndex = 0;
                doc.BeginPrint += (sender, e) => pageIndex = 0;     // preview may render the document more than once
                doc.PrintPage += (sender, e) =>
                {
                    bool preview = doc.PrintController != null && doc.PrintController.IsPreview;

                    PageSettings used = e.PageSettings;
                    SizeF page = new SizeF(e.PageBounds.Width * HundredthInchToMm, e.PageBounds.Height * HundredthInchToMm);
                    LastJobInfo = string.Format(CultureInfo.InvariantCulture,
                        "Paper: {0} ({1:0.0} x {2:0.0} mm{3})\nSource: {4}",
                        used.PaperSize.PaperName, page.Width, page.Height,
                        used.Landscape ? ", landscape" : "", used.PaperSource.SourceName);

                    Graphics g = e.Graphics;
                    g.PageUnit = GraphicsUnit.Millimeter;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    // On paper the origin is the printable-area corner → move it to the physical page corner.
                    // The preview already starts at the page corner, so it must not be shifted.
                    if (!preview)
                        g.TranslateTransform(-e.PageSettings.HardMarginX * HundredthInchToMm,
                                             -e.PageSettings.HardMarginY * HundredthInchToMm);

                    drawPage(g, page, pageIndex);
                    if (preview) DrawSlotOutlines(g);

                    pageIndex++;
                    e.HasMorePages = pageIndex < pageCount;
                };
                return doc;
            }
            catch
            {
                doc.Dispose();
                throw;
            }
        }

        /// <summary>Preview only: dashed red frames where the tray slots are (never printed).</summary>
        private void DrawSlotOutlines(Graphics g)
        {
            using (var pen = new Pen(Color.Red, 0.3f) { DashStyle = DashStyle.Dash })
            using (var font = new Font("Arial", 6f, FontStyle.Bold, GraphicsUnit.Point))
            using (var brush = new SolidBrush(Color.Red))
            {
                int shown = SlotsInUse();
                for (int i = 0; i < shown; i++)
                {
                    RectangleF r = _settings.SlotRect(i);
                    g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
                    g.DrawString("Slot " + (i + 1), font, brush, r.X, r.Y - 3f);
                }
            }
        }

        /// <summary>Prints a single-page job.</summary>
        private void Send(string documentName, Action<Graphics, SizeF> draw)
        {
            using (PrintDocument doc = CreateDocument(documentName, 1, (g, page, index) => draw(g, page)))
            {
                try
                {
                    doc.Print();
                }
                catch (InvalidPrinterException ex)
                {
                    throw new InvalidOperationException(
                        "Windows says the printer settings are not valid for \"" + _settings.PrinterName +
                        "\". Check that the printer is installed, then open 'Driver Setup...' again.", ex);
                }
                catch (Win32Exception ex)
                {
                    throw new InvalidOperationException(string.Format(
                        "Windows could not send the job to \"{0}\" (error {1}: {2}).\n" +
                        "Check that the printer is on and connected, then click 'Check Printer'.",
                        _settings.PrinterName, ex.NativeErrorCode, ex.Message), ex);
                }
            }
        }

        /// <summary>image must already be turned for the tray (see <see cref="TrayImage"/>).</summary>
        private void DrawCard(Graphics g, Bitmap image, float xMm, float yMm)
        {
            g.DrawImage(image, new RectangleF(xMm, yMm, _settings.SlotWidthMm, _settings.SlotHeightMm));
        }

        /// <summary>
        /// Turns a rendered card in place so it matches the tray pocket: optional 180° (front/back flip) plus a quarter turn when
        /// the card and the pocket stand different ways. A horizontal card (landscape, 85.6 x 54 mm) is turned 90° for a vertical
        /// pocket; a vertical custom design (portrait bitmap) already stands like a vertical pocket and prints upright there, and
        /// is turned 90° counter-clockwise (top to the left) for a horizontal pocket. Returns the same bitmap.
        /// </summary>
        public static Bitmap TrayImage(Bitmap card, AppSettings settings, bool rotate180)
        {
            int quarterTurns = rotate180 ? 2 : 0;   // clockwise
            if (card.Height > card.Width)
            {
                if (settings.CardOrientation == CardOrientation.Horizontal) quarterTurns += 3;
            }
            else if (settings.CardOrientation == CardOrientation.VerticalRight) quarterTurns += 1;
            else if (settings.CardOrientation == CardOrientation.VerticalLeft) quarterTurns += 3;

            switch (quarterTurns % 4)
            {
                case 1: card.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                case 2: card.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                case 3: card.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
            }
            return card;
        }

        public bool IsCardTraySelected()
        {
            return IsCardSource(PortraitPage(CreatePrinterSettings()).PaperSource.SourceName);
        }

        /// <summary>True when the paper source name is the ID card / PVC / disc tray.</summary>
        internal static bool IsCardSource(string source)
        {
            source = source ?? "";
            return source.IndexOf("Card", StringComparison.OrdinalIgnoreCase) >= 0
                || source.IndexOf("PVC", StringComparison.OrdinalIgnoreCase) >= 0
                || source.IndexOf("Disc", StringComparison.OrdinalIgnoreCase) >= 0
                || source.IndexOf("CD", StringComparison.Ordinal) >= 0;
        }

        /// <summary>Everything that would stop a card from printing. Empty list = ready.</summary>
        public List<string> FindProblems()
        {
            var problems = new List<string>();
            PrinterSettings ps;
            try
            {
                ps = CreatePrinterSettings();
            }
            catch (Exception ex)
            {
                problems.Add(ex.Message);
                return problems;
            }

            if (string.IsNullOrEmpty(_settings.DevModeBase64))
                problems.Add("'Driver Setup...' has not been done, so Paper Source / Paper Type are still the driver defaults.");

            string source = PortraitPage(ps).PaperSource.SourceName ?? "";
            if (!IsCardSource(source))
                problems.Add("Paper Source is \"" + source + "\", not the ID card tray. Fix it in 'Driver Setup...'.");

            SizeF page = PageSizeMm(PortraitPage(ps));
            // In Auto mode an unusable slot is not a problem: CardsPerLoad() simply prints fewer cards per load.
            // A fixed mode (2 … 4) prints on every one of its slots, so each of them must be usable.
            int needed = Math.Max(1, _settings.FixedSlots);
            for (int i = 0; i < needed; i++) AddIfNotNull(problems, SlotProblem(i, page));

            problems.AddRange(PrinterStatus.Check(_settings.PrinterName));
            return problems;
        }

        /// <summary>
        /// How many cards go in one tray load when printing cardCount cards.
        /// Fixed mode (1 … 4): that many. Auto: 1 for a single card; otherwise as many as there are usable slots in a row
        /// (see <see cref="UsableSlots"/>), but never more than cardCount.
        /// reason = why Auto fell back to slot 1 only although there are 2+ cards, otherwise null. Never throws.
        /// </summary>
        public int CardsPerLoad(int cardCount, out string reason)
        {
            reason = null;
            if (_settings.FixedSlots > 0) return _settings.FixedSlots;
            if (cardCount < 2) return 1;

            string why;
            int usable = UsableSlots(TryGetPageSizeMm(), out why);   // printer not available: only the overlap check
            if (usable == 1) reason = why;   // slot 3 / 4 not set up is normal (a 2-pocket tray): no warning for those
            return Math.Min(usable, cardCount);
        }

        /// <summary>
        /// Slots 1 … n that can print together: each one on the page (when its size is known) and not on top of an earlier
        /// slot. Slot 1 always counts. reason = why slot n + 1 cannot be used, or null when all
        /// <see cref="AppSettings.MaxSlots"/> can.
        /// </summary>
        public int UsableSlots(SizeF? page, out string reason)
        {
            reason = null;
            for (int i = 1; i < AppSettings.MaxSlots; i++)
            {
                reason = SlotProblem(i, page);
                if (reason != null) return i;
            }
            return AppSettings.MaxSlots;
        }

        /// <summary>Slots a full tray load prints on: the fixed mode's count, or the usable slots in Auto. Never throws.</summary>
        public int SlotsInUse()
        {
            if (_settings.FixedSlots > 0) return _settings.FixedSlots;
            string reason;
            return UsableSlots(TryGetPageSizeMm(), out reason);
        }

        /// <summary>
        /// Why slot <paramref name="index"/> (0 = slot 1) cannot be used — on top of an earlier slot, or outside the page
        /// (checked only when <paramref name="page"/> is known) — or null when it is fine.
        /// </summary>
        private string SlotProblem(int index, SizeF? page)
        {
            RectangleF me = _settings.SlotRect(index);
            for (int j = 0; j < index; j++)
            {
                RectangleF other = _settings.SlotRect(j);
                if (Math.Abs(me.X - other.X) < me.Width - 1f && Math.Abs(me.Y - other.Y) < me.Height - 1f)
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "Slot {0} (X {1:0.0}, Y {2:0.0} mm) overlaps slot {3} (X {4:0.0}, Y {5:0.0} mm). " +
                        "Change the Slot {0} X / Y and check it with 'Test Print'.",
                        index + 1, me.X, me.Y, j + 1, other.X, other.Y);
                }
            }
            return page.HasValue ? OutsideProblem(index + 1, me.X, me.Y, page.Value) : null;
        }

        /// <summary>A card drawn outside the page is cut off by Windows → the card comes out blank.</summary>
        private string OutsideProblem(int slot, float x, float y, SizeF page)
        {
            const float tolerance = 3f;
            if (x < -tolerance || y < -tolerance ||
                x + _settings.SlotWidthMm > page.Width + tolerance ||
                y + _settings.SlotHeightMm > page.Height + tolerance)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Slot {0} (X {1:0.0}, Y {2:0.0} mm, card {3:0.0} x {4:0.0} mm) is outside the page " +
                    "({5:0.0} x {6:0.0} mm), so it will print blank. Change the Slot X / Y.",
                    slot, x, y, _settings.SlotWidthMm, _settings.SlotHeightMm, page.Width, page.Height);
            }
            return null;
        }

        private static void AddIfNotNull(List<string> list, string item)
        {
            if (item != null) list.Add(item);
        }

        /// <summary>
        /// The page as it is printed: always portrait (see CreateDocument). DefaultPageSettings is a new object
        /// on every call, so the orientation has to be set on the copy that is actually read.
        /// </summary>
        private static PageSettings PortraitPage(PrinterSettings ps)
        {
            PageSettings page = ps.DefaultPageSettings;
            page.Landscape = false;
            return page;
        }

        /// <summary>Page size in mm (portrait, as printed).</summary>
        private static SizeF PageSizeMm(PageSettings page)
        {
            Rectangle b = page.Bounds;   // hundredths of an inch, orientation applied
            return new SizeF(b.Width * HundredthInchToMm, b.Height * HundredthInchToMm);
        }

        /// <summary>Page size (mm) of the selected printer, or null when it cannot be read.</summary>
        public SizeF? TryGetPageSizeMm()
        {
            try { return PageSizeMm(PortraitPage(CreatePrinterSettings())); }
            catch { return null; }
        }

        public string DescribePage()
        {
            PageSettings page = PortraitPage(CreatePrinterSettings());
            return string.Format(CultureInfo.InvariantCulture,
                "Paper: {0} ({1:0.0} x {2:0.0} mm{6})  |  Source: {3}  |  Hard margin: {4:0.0} / {5:0.0} mm",
                page.PaperSize.PaperName,
                PageSizeMm(page).Width,
                PageSizeMm(page).Height,
                page.PaperSource.SourceName,
                page.HardMarginX * HundredthInchToMm,
                page.HardMarginY * HundredthInchToMm,
                page.Landscape ? ", landscape" : "");
        }
    }
}
