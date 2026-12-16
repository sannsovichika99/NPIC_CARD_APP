using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP.Rendering
{
    // =====================================================================
    // PDF Designer: a free page layout (text boxes, tables and pictures placed anywhere) exported as a PDF.
    //   - PdfDesign / PdfDesignPage / PdfItem: the document, saved as XML in %AppData%\NPIC_CARD_APP\PdfDesigns\{Id}.xml;
    //   - PdfDesignRenderer: draws a page on screen and writes the PDF from the same layout code, so both match;
    //   - positions and sizes are millimetres from the top-left corner of the page.
    // =====================================================================

    public enum PdfTextAlign { Left, Center, Right }

    /// <summary>Where the text of a table cell sits between the top and bottom of its row.</summary>
    public enum PdfVerticalAlign { Top, Middle, Bottom }

    public enum PdfOrientation { Portrait, Landscape }

    /// <summary>A PDF Designer document: paper and pages.</summary>
    [XmlRoot("PdfDesign")]
    public sealed class PdfDesign
    {
        /// <summary>Paper names (portrait sizes in <see cref="PaperSize"/>).</summary>
        public static readonly string[] PaperNames = { "A4", "A5", "Letter", "Legal" };

        public const float DefaultMarginMm = 15f;

        // No default page here: XmlSerializer adds the saved pages to whatever list the constructor makes.
        public PdfDesign()
        {
            Id = "";
            Name = "PDF design";
            Paper = "A4";
            MarginMm = DefaultMarginMm;
            Pages = new List<PdfDesignPage>();
        }

        public string Id { get; set; }
        public string Name { get; set; }
        public string Paper { get; set; }
        public bool Landscape { get; set; }
        public DateTime Saved { get; set; }

        /// <summary>
        /// Free space around the page: Align lines objects up with it, and a long data table continues on the next page
        /// at this distance from the top and bottom edges.
        /// </summary>
        public float MarginMm { get; set; }

        /// <summary>The whole design is exported once for each data record (certificates, letters), not once in total.</summary>
        public bool OnePerRecord { get; set; }

        /// <summary><see cref="MarginMm"/> kept between 0 and a third of the shorter page side.</summary>
        [XmlIgnore]
        public float Margin
        {
            get
            {
                SizeF p = PageMm;
                float m = float.IsNaN(MarginMm) ? DefaultMarginMm : MarginMm;
                return Math.Max(0f, Math.Min(Math.Min(p.Width, p.Height) / 3f, m));
            }
        }

        /// <summary>
        /// Records on one copy of the design: the highest place on the card sheet (<see cref="PdfItem.Slot"/>), 1 when the
        /// design is not a card sheet.
        /// </summary>
        [XmlIgnore]
        public int SlotCount
        {
            get
            {
                int most = (Pages ?? new List<PdfDesignPage>()).SelectMany(p => p.Items ?? new List<PdfItem>())
                    .Where(i => i != null).Select(i => i.Slot).DefaultIfEmpty(0).Max();
                return Math.Max(1, most);
            }
        }

        /// <summary>True when some object has a place on a card sheet: the design repeats for the records, a page of them at a time.</summary>
        [XmlIgnore]
        public bool IsSheet
        {
            get { return (Pages ?? new List<PdfDesignPage>()).Any(p => (p.Items ?? new List<PdfItem>()).Any(i => i != null && i.Slot > 0)); }
        }

        /// <summary>True when some text or table cell has a data field ({NameKh}…) or a table repeats for each record.</summary>
        public bool UsesData()
        {
            foreach (PdfDesignPage p in Pages ?? new List<PdfDesignPage>())
                foreach (PdfItem item in p.Items ?? new List<PdfItem>())
                {
                    if (item.Slot > 0) return true;   // a card sheet
                    var text = item as PdfTextItem;
                    if (text != null && PdfFieldContext.HasFields(text.Text)) return true;
                    var table = item as PdfTableItem;
                    if (table != null && (table.DataRows || table.Rows.Any(r => r.Cells.Any(PdfFieldContext.HasFields)))) return true;
                    var card = item as PdfCardItem;
                    if (card != null && (card.Side == PdfCardSide.Front || card.Repeat)) return true;   // the front shows the record
                }
            return false;
        }

        [XmlArray("Pages"), XmlArrayItem("Page")]
        public List<PdfDesignPage> Pages { get; set; }

        /// <summary>Paper name as saved, "A4" when unknown.</summary>
        [XmlIgnore]
        public string PaperName
        {
            get
            {
                string p = PaperNames.FirstOrDefault(n => string.Equals(n, (Paper ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                return p ?? "A4";
            }
        }

        /// <summary>Page size in millimetres, turned for landscape.</summary>
        [XmlIgnore]
        public SizeF PageMm
        {
            get
            {
                SizeF size = PaperSize(PaperName);
                return Landscape ? new SizeF(size.Height, size.Width) : size;
            }
        }

        public static SizeF PaperSize(string paper)
        {
            switch ((paper ?? "").Trim().ToUpperInvariant())
            {
                case "A5": return new SizeF(148f, 210f);
                case "LETTER": return new SizeF(215.9f, 279.4f);
                case "LEGAL": return new SizeF(215.9f, 355.6f);
                default: return new SizeF(210f, 297f);
            }
        }

        /// <summary>At least one page, no null items, tables with complete rows. Call after loading.</summary>
        public void Normalize()
        {
            if (Pages == null) Pages = new List<PdfDesignPage>();
            Pages.RemoveAll(p => p == null);
            if (Pages.Count == 0) Pages.Add(new PdfDesignPage());
            foreach (PdfDesignPage p in Pages)
            {
                if (p.Items == null) p.Items = new List<PdfItem>();
                p.Items.RemoveAll(i => i == null);
                foreach (PdfTableItem t in p.Items.OfType<PdfTableItem>()) t.Normalize();
            }
            if (string.IsNullOrWhiteSpace(Name)) Name = "PDF design";
        }

        /// <summary>Deep copy (pictures share their bytes, which never change).</summary>
        public PdfDesign Clone()
        {
            var copy = (PdfDesign)MemberwiseClone();
            copy.Pages = (Pages ?? new List<PdfDesignPage>()).Select(p => p.Clone()).ToList();
            return copy;
        }
    }

    public sealed class PdfDesignPage
    {
        public PdfDesignPage() { Items = new List<PdfItem>(); }

        /// <summary>Items in drawing order: the last one is on top.</summary>
        [XmlArray("Items"),
         XmlArrayItem("Text", typeof(PdfTextItem)),
         XmlArrayItem("Table", typeof(PdfTableItem)),
         XmlArrayItem("Image", typeof(PdfImageItem)),
         XmlArrayItem("Card", typeof(PdfCardItem))]
        public List<PdfItem> Items { get; set; }

        public PdfDesignPage Clone()
        {
            return new PdfDesignPage { Items = (Items ?? new List<PdfItem>()).Select(i => i.Clone()).ToList() };
        }
    }

    // ===================== Items =====================

    /// <summary>Something placed on a page. Properties with [Category] are shown in the PDF Designer property list.</summary>
    public abstract class PdfItem
    {
        public const float MinSizeMm = 4f;

        [Category("1. Position"), DisplayName("Left (mm)"), Description("Distance from the left edge of the paper.")]
        public float X { get; set; }

        [Category("1. Position"), DisplayName("Top (mm)"), Description("Distance from the top edge of the paper.")]
        public float Y { get; set; }

        [Category("1. Position"), DisplayName("Width (mm)"), Description("Width on the paper. Drag the handles on the page to change it.")]
        public float Width { get; set; }

        /// <summary>Height in mm. Text and tables set it themselves from their content (<see cref="PdfDesignRenderer.Layout"/>).</summary>
        [Browsable(false)]
        public float Height { get; set; }

        /// <summary>
        /// Card sheet: 0 = the record of the page (Data ▾); 1, 2, 3… = the 1st, 2nd, 3rd… record of the page. A design with
        /// places repeats until every record has one (see <see cref="PdfDesign.SlotCount"/>).
        /// </summary>
        [Category("9. Card sheet"), DisplayName("Place on the sheet"),
         Description("0 = the record of the page (Data ▾). 1, 2, 3… = the 1st, 2nd, 3rd… record on this page of a card sheet: " +
                     "the design repeats until every record has a place, and {Page} / {Pages} count the whole PDF. + Card sheet sets them.")]
        public int Slot { get; set; }

        /// <summary>
        /// Card group: printed with every copy of the nearest card with <see cref="PdfCardItem.Repeat"/> on its page, at the
        /// same place beside that copy, its fields filled with that copy's student (see <see cref="PdfDesignRenderer.GroupCardOf"/>).
        /// </summary>
        [Category("8. Card group"), DisplayName("Repeat with the card"),
         Description("On: this object belongs to the group of the nearest card with Repeat for each record. It moves with the card, " +
                     "and Preview (F5) and Export print it with every card, its fields ({NameKh}, {NameEn}, {No}…) showing that card's student. " +
                     "Off: printed once on each page (page title, page number).")]
        public bool RepeatWithCard { get; set; }

        [Browsable(false), XmlIgnore]
        public abstract string Kind { get; }

        [Browsable(false), XmlIgnore]
        public RectangleF Bounds { get { return new RectangleF(X, Y, Width, Height); } }

        /// <summary>True when the height can be dragged (pictures); text and tables grow with their content.</summary>
        [Browsable(false), XmlIgnore]
        public virtual bool ResizesHeight { get { return false; } }

        /// <summary>Short description for the status line ("Text “Title”").</summary>
        public abstract string Describe();

        public virtual PdfItem Clone() { return (PdfItem)MemberwiseClone(); }

        // Colours are saved as #RRGGBB ("" = none): Color is not XML-serializable.
        internal static string ToHex(Color c)
        {
            if (c.IsEmpty || c.A == 0) return "";
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        internal static Color FromHex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return Color.Empty;
            string h = hex.Trim().TrimStart('#');
            uint v;
            if (!uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return Color.Empty;
            if (h.Length == 6) return Color.FromArgb(255, (int)(v >> 16) & 255, (int)(v >> 8) & 255, (int)v & 255);
            if (h.Length == 8) return Color.FromArgb((int)(v >> 24) & 255, (int)(v >> 16) & 255, (int)(v >> 8) & 255, (int)v & 255);
            return Color.Empty;
        }

        /// <summary>True when a colour is set (not Empty / Transparent).</summary>
        internal static bool Visible(Color c) { return !c.IsEmpty && c.A > 0; }
    }

    /// <summary>A text box: any number of lines, wrapped to its width; its height follows the text.</summary>
    public sealed class PdfTextItem : PdfItem
    {
        public PdfTextItem()
        {
            Text = "Text";
            FontName = CardFonts.KhmerSiemreap;
            SizePt = 12f;
            Color = PdfDesignRenderer.Ink;
            Align = PdfTextAlign.Left;
            Fill = Color.Empty;
            Border = Color.Empty;
            BorderPt = 0.75f;
            Width = 70f;
        }

        /// <summary>The text; lines are separated by "\n". Edited on the page (double-click) or in the Text box above the list.</summary>
        [Browsable(false)]
        public string Text { get; set; }

        [Category("2. Text"), DisplayName("Font"), TypeConverter(typeof(InstalledFontConverter)),
         Description("Any font installed on this PC. Khmer OS fonts also have Latin letters, so one font can show both.")]
        public string FontName { get; set; }

        [Category("2. Text"), DisplayName("Size (pt)"), Description("Text size in points (Word sizes: 12 = normal text).")]
        public float SizePt { get; set; }

        [Category("2. Text"), DisplayName("Bold")]
        public bool Bold { get; set; }

        [Category("2. Text"), DisplayName("Italic")]
        public bool Italic { get; set; }

        [Category("2. Text"), DisplayName("Underline")]
        public bool Underline { get; set; }

        [Category("2. Text"), DisplayName("Colour"), XmlIgnore]
        public Color Color { get; set; }

        [Browsable(false), XmlElement("Color")]
        public string ColorHex { get { return ToHex(Color); } set { Color = FromHex(value); } }

        [Category("2. Text"), DisplayName("Alignment"), Description("Left, centre or right inside the box.")]
        public PdfTextAlign Align { get; set; }

        [Category("3. Box"), DisplayName("Background"), XmlIgnore,
         Description("Colour behind the text. Transparent (on the Web tab) = none.")]
        public Color Fill { get; set; }

        [Browsable(false), XmlElement("Fill")]
        public string FillHex { get { return ToHex(Fill); } set { Fill = FromHex(value); } }

        [Category("3. Box"), DisplayName("Border colour"), XmlIgnore, Description("Line around the box. Transparent = none.")]
        public Color Border { get; set; }

        [Browsable(false), XmlElement("Border")]
        public string BorderHex { get { return ToHex(Border); } set { Border = FromHex(value); } }

        [Category("3. Box"), DisplayName("Border (pt)"), Description("Thickness of the border line.")]
        public float BorderPt { get; set; }

        [Category("3. Box"), DisplayName("Padding (mm)"), Description("Space between the box edge and the text.")]
        public float PaddingMm { get; set; }

        public override string Kind { get { return "Text"; } }

        public override string Describe()
        {
            string first = (Text ?? "").Split('\n')[0].Trim();
            if (first.Length > 30) first = first.Substring(0, 30) + "…";
            return first.Length == 0 ? Lang.T("Text (empty)") : Lang.F("Text “{0}”", first);
        }
    }

    /// <summary>One table row: the text of each cell, left to right.</summary>
    public sealed class PdfTableRow
    {
        public PdfTableRow() { Cells = new List<string>(); }

        [XmlElement("Cell")]
        public List<string> Cells { get; set; }

        /// <summary>
        /// Alignment of each cell that has its own, one letter per column: L, C, R; '.' (or none) = the table's alignment.
        /// Null when no cell of the row has its own.
        /// </summary>
        [XmlAttribute("Align")]
        public string AlignCodes { get; set; }

        /// <summary>The alignment cell <paramref name="column"/> has of its own, or null (it follows the table).</summary>
        public PdfTextAlign? GetAlign(int column)
        {
            if (AlignCodes == null || column < 0 || column >= AlignCodes.Length) return null;
            switch (AlignCodes[column])
            {
                case 'L': return PdfTextAlign.Left;
                case 'C': return PdfTextAlign.Center;
                case 'R': return PdfTextAlign.Right;
                default: return null;
            }
        }

        /// <summary>Gives cell <paramref name="column"/> its own alignment; null = it follows the table again.</summary>
        public void SetAlign(int column, PdfTextAlign? align)
        {
            AlignCodes = WithCode(AlignCodes, column,
                align == PdfTextAlign.Left ? 'L' : align == PdfTextAlign.Center ? 'C' : align == PdfTextAlign.Right ? 'R' : '.');
        }

        /// <summary>
        /// Vertical alignment of each cell that has its own, one letter per column: T, M, B; '.' (or none) = the table's.
        /// Null when no cell of the row has its own.
        /// </summary>
        [XmlAttribute("VAlign")]
        public string VAlignCodes { get; set; }

        /// <summary>The vertical alignment cell <paramref name="column"/> has of its own, or null (it follows the table).</summary>
        public PdfVerticalAlign? GetVAlign(int column)
        {
            if (VAlignCodes == null || column < 0 || column >= VAlignCodes.Length) return null;
            switch (VAlignCodes[column])
            {
                case 'T': return PdfVerticalAlign.Top;
                case 'M': return PdfVerticalAlign.Middle;
                case 'B': return PdfVerticalAlign.Bottom;
                default: return null;
            }
        }

        /// <summary>Gives cell <paramref name="column"/> its own vertical alignment; null = it follows the table again.</summary>
        public void SetVAlign(int column, PdfVerticalAlign? align)
        {
            VAlignCodes = WithCode(VAlignCodes, column,
                align == PdfVerticalAlign.Top ? 'T' : align == PdfVerticalAlign.Middle ? 'M' : align == PdfVerticalAlign.Bottom ? 'B' : '.');
        }

        /// <summary>A column was put in at <paramref name="column"/>: the cells right of it keep their alignment.</summary>
        public void InsertColumn(int column)
        {
            AlignCodes = InsertCode(AlignCodes, column);
            VAlignCodes = InsertCode(VAlignCodes, column);
        }

        /// <summary>Column <paramref name="column"/> was taken out.</summary>
        public void RemoveColumn(int column)
        {
            AlignCodes = RemoveCode(AlignCodes, column);
            VAlignCodes = RemoveCode(VAlignCodes, column);
        }

        /// <summary>No alignment for columns past <paramref name="columns"/>.</summary>
        public void TrimColumns(int columns)
        {
            columns = Math.Max(0, columns);
            if (AlignCodes != null && AlignCodes.Length > columns) AlignCodes = Tidy(AlignCodes.Substring(0, columns));
            if (VAlignCodes != null && VAlignCodes.Length > columns) VAlignCodes = Tidy(VAlignCodes.Substring(0, columns));
        }

        private static string WithCode(string codes, int column, char code)
        {
            if (column < 0) return codes;
            var b = new System.Text.StringBuilder(codes ?? "");
            while (b.Length <= column) b.Append('.');
            b[column] = code;
            return Tidy(b.ToString());
        }

        private static string InsertCode(string codes, int column)
        {
            return string.IsNullOrEmpty(codes) || column >= codes.Length ? codes : Tidy(codes.Insert(Math.Max(0, column), "."));
        }

        private static string RemoveCode(string codes, int column)
        {
            return string.IsNullOrEmpty(codes) || column < 0 || column >= codes.Length ? codes : Tidy(codes.Remove(column, 1));
        }

        /// <summary>No trailing '.'; null when no cell has its own.</summary>
        private static string Tidy(string codes)
        {
            codes = (codes ?? "").TrimEnd('.');
            return codes.Length == 0 ? null : codes;
        }

        public PdfTableRow Clone()
        {
            return new PdfTableRow { Cells = new List<string>(Cells ?? new List<string>()), AlignCodes = AlignCodes, VAlignCodes = VAlignCodes };
        }
    }

    /// <summary>A table: rows of cells, relative column widths, optional header row. Row heights follow the text.</summary>
    public sealed class PdfTableItem : PdfItem
    {
        public PdfTableItem()
        {
            Rows = new List<PdfTableRow>();
            ColumnWidths = new List<float>();
            FontName = CardFonts.KhmerSiemreap;
            SizePt = 10f;
            TextColor = PdfDesignRenderer.Ink;
            Align = PdfTextAlign.Left;
            VerticalAlign = PdfVerticalAlign.Middle;   // as tables were before there was a choice (older designs load with it)
            HeaderRow = true;
            HeaderBold = true;
            HeaderAlign = PdfTextAlign.Center;
            HeaderFill = Color.FromArgb(226, 230, 240);
            StripeFill = Color.FromArgb(246, 247, 251);
            BorderColor = Color.FromArgb(70, 72, 84);
            BorderPt = 0.5f;
            PaddingMm = 1.5f;
            MinRowMm = 7f;
            Width = 150f;
        }

        /// <summary>A new table with <paramref name="rows"/> × <paramref name="columns"/> cells and header texts.</summary>
        public static PdfTableItem Create(int rows, int columns)
        {
            var t = new PdfTableItem();
            for (int r = 0; r < rows; r++)
            {
                var row = new PdfTableRow();
                for (int c = 0; c < columns; c++) row.Cells.Add(r == 0 ? Lang.F("Column {0}", c + 1) : "");
                t.Rows.Add(row);
            }
            for (int c = 0; c < columns; c++) t.ColumnWidths.Add(1f);
            return t;
        }

        [Browsable(false), XmlArray("Rows"), XmlArrayItem("Row")]
        public List<PdfTableRow> Rows { get; set; }

        /// <summary>Relative widths: a column with 2 is twice as wide as one with 1. Drag the column lines on the page.</summary>
        [Browsable(false), XmlArray("Widths"), XmlArrayItem("W")]
        public List<float> ColumnWidths { get; set; }

        [Category("2. Text"), DisplayName("Font"), TypeConverter(typeof(InstalledFontConverter)),
         Description("Font of every cell. Khmer OS fonts also have Latin letters.")]
        public string FontName { get; set; }

        [Category("2. Text"), DisplayName("Size (pt)")]
        public float SizePt { get; set; }

        [Category("2. Text"), DisplayName("Colour"), XmlIgnore]
        public Color TextColor { get; set; }

        [Browsable(false), XmlElement("TextColor")]
        public string TextColorHex { get { return ToHex(TextColor); } set { TextColor = FromHex(value); } }

        [Category("2. Text"), DisplayName("Alignment"),
         Description("Alignment of the cells under the header. A cell can have its own: Align cells ▾ above the cells.")]
        public PdfTextAlign Align { get; set; }

        [Category("2. Text"), DisplayName("Vertical alignment"), DefaultValue(PdfVerticalAlign.Middle),
         Description("Where the text sits in a row taller than it: top, middle or bottom. A cell can have its own: Align cells ▾ above the cells.")]
        public PdfVerticalAlign VerticalAlign { get; set; }

        [Category("3. Header"), DisplayName("Header row"), Description("The first row is the header: shaded, and bold when Bold header is on.")]
        public bool HeaderRow { get; set; }

        [Category("3. Header"), DisplayName("Bold header")]
        public bool HeaderBold { get; set; }

        [Category("3. Header"), DisplayName("Header alignment")]
        public PdfTextAlign HeaderAlign { get; set; }

        [Category("3. Header"), DisplayName("Header shading"), XmlIgnore, Description("Fill of the header row. Transparent = none.")]
        public Color HeaderFill { get; set; }

        [Browsable(false), XmlElement("HeaderFill")]
        public string HeaderFillHex { get { return ToHex(HeaderFill); } set { HeaderFill = FromHex(value); } }

        [Category("4. Table"), DisplayName("Striped rows"), Description("Every second row under the header is shaded.")]
        public bool Stripes { get; set; }

        [Category("4. Table"), DisplayName("Stripe colour"), XmlIgnore]
        public Color StripeFill { get; set; }

        [Browsable(false), XmlElement("StripeFill")]
        public string StripeFillHex { get { return ToHex(StripeFill); } set { StripeFill = FromHex(value); } }

        [Category("4. Table"), DisplayName("Line colour"), XmlIgnore, Description("Colour of the cell borders. Transparent = no lines.")]
        public Color BorderColor { get; set; }

        [Browsable(false), XmlElement("BorderColor")]
        public string BorderColorHex { get { return ToHex(BorderColor); } set { BorderColor = FromHex(value); } }

        [Category("4. Table"), DisplayName("Line (pt)"), Description("Thickness of the cell borders. 0 = no lines.")]
        public float BorderPt { get; set; }

        [Category("4. Table"), DisplayName("Cell padding (mm)"), Description("Space between the cell border and its text.")]
        public float PaddingMm { get; set; }

        [Category("4. Table"), DisplayName("Row height (mm)"), Description("Smallest row height. A row with more text grows.")]
        public float MinRowMm { get; set; }

        [Category("5. Data"), DisplayName("Repeat for each record"),
         Description("The row under the header is printed once for every record of the data (Data ▾), with its fields " +
                     "({NameKh}, {StudentId}, {No}…) filled in. A long list continues on the next page with the header repeated.")]
        public bool DataRows { get; set; }

        /// <summary>The row repeated for each record (the one under the header), or -1 when <see cref="DataRows"/> is off.</summary>
        [Browsable(false), XmlIgnore]
        public int TemplateRow
        {
            get
            {
                if (!DataRows || Rows == null) return -1;
                int r = HeaderRow ? 1 : 0;
                return r < Rows.Count ? r : -1;
            }
        }

        /// <summary>Row heights from the last <see cref="PdfDesignRenderer.Layout"/>, in mm.</summary>
        [Browsable(false), XmlIgnore]
        public float[] RowHeights { get; set; }

        [Browsable(false), XmlIgnore]
        public int ColumnCount { get { return ColumnWidths == null ? 0 : ColumnWidths.Count; } }

        /// <summary>At least one row and column; every row has one cell per column; no null text; positive widths.</summary>
        public void Normalize()
        {
            if (Rows == null) Rows = new List<PdfTableRow>();
            if (ColumnWidths == null) ColumnWidths = new List<float>();
            Rows.RemoveAll(r => r == null);
            int cols = Math.Max(ColumnWidths.Count, Rows.Count == 0 ? 0 : Rows.Max(r => r.Cells == null ? 0 : r.Cells.Count));
            cols = Math.Max(1, cols);
            while (ColumnWidths.Count < cols) ColumnWidths.Add(ColumnWidths.Count == 0 ? 1f : ColumnWidths.Average());
            for (int c = 0; c < ColumnWidths.Count; c++)
                if (!(ColumnWidths[c] > 0f) || float.IsInfinity(ColumnWidths[c])) ColumnWidths[c] = 1f;
            if (Rows.Count == 0) Rows.Add(new PdfTableRow());
            foreach (PdfTableRow r in Rows)
            {
                if (r.Cells == null) r.Cells = new List<string>();
                while (r.Cells.Count < cols) r.Cells.Add("");
                if (r.Cells.Count > cols) r.Cells.RemoveRange(cols, r.Cells.Count - cols);
                for (int c = 0; c < cols; c++) if (r.Cells[c] == null) r.Cells[c] = "";
                r.TrimColumns(cols);
            }
        }

        public override string Kind { get { return "Table"; } }

        public override string Describe()
        {
            return Lang.F("Table {0} × {1}", Rows == null ? 0 : Rows.Count, ColumnCount);
        }

        public override PdfItem Clone()
        {
            var copy = (PdfTableItem)MemberwiseClone();
            copy.Rows = (Rows ?? new List<PdfTableRow>()).Select(r => r.Clone()).ToList();
            copy.ColumnWidths = new List<float>(ColumnWidths ?? new List<float>());
            copy.RowHeights = RowHeights == null ? null : (float[])RowHeights.Clone();
            return copy;
        }
    }

    /// <summary>A picture (logo, stamp, photo) stretched to its box.</summary>
    public sealed class PdfImageItem : PdfItem
    {
        private Image _picture;

        public PdfImageItem()
        {
            KeepRatio = true;
            Width = 40f;
            Height = 40f;
        }

        private byte[] _data;

        /// <summary>The picture file (PNG or JPEG bytes).</summary>
        [Browsable(false)]
        public byte[] Data
        {
            get { return _data; }
            set { _data = value; _picture = null; }
        }

        [Category("1. Position"), DisplayName("Height (mm)"), XmlIgnore]
        public float HeightMm { get { return Height; } set { Height = value; } }

        [Category("2. Picture"), DisplayName("Keep proportions"), Description("Corner handles keep the picture's width-to-height ratio.")]
        public bool KeepRatio { get; set; }

        [Browsable(false), XmlIgnore]
        public override bool ResizesHeight { get { return true; } }

        /// <summary>The decoded picture (kept; null when the bytes are not a picture).</summary>
        [Browsable(false), XmlIgnore]
        public Image Picture
        {
            get
            {
                if (_picture == null && Data != null && Data.Length > 0)
                {
                    try { _picture = Image.FromStream(new MemoryStream(Data)); }
                    catch (ArgumentException) { }
                }
                return _picture;
            }
        }

        /// <summary>Height ÷ width of the picture (1 when unknown).</summary>
        [Browsable(false), XmlIgnore]
        public float Ratio
        {
            get
            {
                Image p = Picture;
                return p == null || p.Width == 0 ? 1f : p.Height / (float)p.Width;
            }
        }

        /// <summary>A picture from a file or the clipboard: at most 2400 px, PNG when it has transparency, else JPEG.</summary>
        public static PdfImageItem FromImage(Image source, float widthMm)
        {
            const int MaxPx = 2400;
            float scale = Math.Min(1f, MaxPx / (float)Math.Max(source.Width, source.Height));
            int w = Math.Max(1, (int)Math.Round(source.Width * scale)), h = Math.Max(1, (int)Math.Round(source.Height * scale));
            bool alpha = Image.IsAlphaPixelFormat(source.PixelFormat);
            byte[] data;
            using (var bmp = new Bitmap(w, h, alpha ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(alpha ? Color.Transparent : Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(source, new Rectangle(0, 0, w, h));
                }
                using (var ms = new MemoryStream())
                {
                    if (alpha) bmp.Save(ms, ImageFormat.Png);
                    else
                    {
                        ImageCodecInfo jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                        using (var args = new EncoderParameters(1))
                        {
                            args.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                            bmp.Save(ms, jpeg, args);
                        }
                    }
                    data = ms.ToArray();
                }
            }
            var item = new PdfImageItem { Data = data, Width = widthMm };
            item.Height = widthMm * item.Ratio;
            return item;
        }

        public override string Kind { get { return "Image"; } }

        public override string Describe() { return Lang.T("Picture"); }
    }

    public enum PdfCardSide { Front, Back }

    /// <summary>Where the back of a front card is printed (Preview and Export only; the page shows the front you design).</summary>
    public enum PdfCardBack { None, Beside, NextPage }

    /// <summary>Card design of a <see cref="PdfCardItem"/>: the one chosen in Card Template…, or a fixed one.</summary>
    public enum PdfCardDesign { CardTemplate, Classic, Modern, Minimal, Ribbon, Custom }

    /// <summary>
    /// A student ID card drawn by <see cref="CardRenderer"/>, exactly as it prints: the front with the data of the record
    /// (Data ▾; a sample student when there is none) or of one chosen student, or the back. Its height follows its width
    /// (84.6 × 54 mm; 54 × 84.6 mm when turned a quarter).
    /// </summary>
    public sealed class PdfCardItem : PdfItem
    {
        public const float Ratio = CardRenderer.CardHeightMm / CardRenderer.CardWidthMm;
        public static readonly Color DefaultCutLineColor = Color.FromArgb(160, 160, 160);

        /// <summary>
        /// The student a card shows on screen (set by the PDF Designer from the record shown): the "Student on the card"
        /// rows of the property list. Null = the rows stay empty.
        /// </summary>
        public static Func<PdfCardItem, Student> ShownStudent { get; set; }

        public PdfCardItem()
        {
            Width = CardRenderer.CardWidthMm;
            Height = CardRenderer.CardHeightMm;
            StudentId = "";
            Rounded = true;
            CutLine = true;
            CutLineColor = DefaultCutLineColor;
            CutLinePt = 0.25f;
            RepeatGapMm = DefaultRepeatGapMm;
        }

        public const float DefaultRepeatGapMm = 4f;

        // ---- 1. Position ----

        [Category("1. Position"), DisplayName("Height (mm)"), XmlIgnore,
         Description("Follows the width: a card keeps its proportions. Real size is 84.6 × 54 mm (54 × 84.6 mm when the card stands).")]
        public float HeightMm { get { return Height; } }

        [Category("1. Position"), DisplayName("Rotation (°)"), TypeConverter(typeof(CardRotationConverter)),
         Description("Turns the card on the page: 0, 90 (clockwise), 180 or 270. At 90 and 270 a horizontal card stands upright " +
                     "and a vertical card (Card Designer) lies down.")]
        public int Rotation { get; set; }

        /// <summary>Turned a quarter (90 or 270).</summary>
        [Browsable(false), XmlIgnore]
        public bool QuarterTurned { get { return ((Rotation % 360) + 360) % 360 % 180 == 90; } }

        /// <summary>
        /// The card stands upright on the page (taller than wide): a horizontal design turned a quarter, or a vertical custom
        /// design (Card Designer → Orientation) not turned.
        /// </summary>
        [Browsable(false), XmlIgnore]
        public bool Upright { get { return QuarterTurned != PdfDesignRenderer.DesignStands(this); } }

        /// <summary>
        /// <see cref="Upright"/> as of the last <see cref="PdfDesignRenderer.Layout"/> (null = never laid out). When it changes,
        /// the frame turns: its height becomes its width.
        /// </summary>
        [Browsable(false), XmlIgnore]
        internal bool? LaidUpright { get; set; }

        // ---- 2. Card ----

        [Category("2. Card"), DisplayName("Side"),
         Description("Front: the student's data and photo. Back: the same for every student. Double-click the card to turn it over.")]
        public PdfCardSide Side { get; set; }

        [Category("2. Card"), DisplayName("Card design"),
         Description("CardTemplate = the design chosen in Card Template…; or always Classic, Modern, Minimal, Ribbon or Custom (Card Designer).")]
        public PdfCardDesign Design { get; set; }

        [Category("2. Card"), DisplayName("Student"), TypeConverter(typeof(CardStudentConverter)),
         Description("(record shown) = the record of Data ▾ (◀ ▶ turns it; every record with One copy per record). " +
                     "Or pick one student from the list: this card always shows that student.")]
        public string StudentId { get; set; }

        [Category("2. Card"), DisplayName("Repeat for each record"),
         Description("Design this one card; Preview (F5) and Export repeat it for every record of Data ▾: from this card to the right " +
                     "and down as many as fit inside the margins, then on new pages. Put the card where the first one goes (top left).")]
        public bool Repeat { get; set; }

        [Category("2. Card"), DisplayName("Space between cards (mm)"),
         Description("Gap between the repeated cards (and between a front and its back beside it).")]
        public float RepeatGapMm { get; set; }

        [Category("2. Card"), DisplayName("Show back card"),
         Description("Prints the back of each front card in Preview (F5) and Export. None = fronts only. Beside = the back right of its front. " +
                     "NextPage = after each page of fronts, a page of backs mirrored left to right, so each back lands behind its front " +
                     "when the paper is printed on both sides.")]
        public PdfCardBack ShowBack { get; set; }

        // ---- 3. Look ----

        [Category("3. Look"), DisplayName("Rounded corners"), Description("Round corners like a printed PVC card (3.18 mm).")]
        public bool Rounded { get; set; }

        [Category("3. Look"), DisplayName("Black and white"), Description("Prints the card in shades of grey.")]
        public bool Grayscale { get; set; }

        [Category("3. Look"), DisplayName("Cut line"), Description("A thin line around the card, to cut it out after printing.")]
        public bool CutLine { get; set; }

        [Category("3. Look"), DisplayName("Cut line colour"), XmlIgnore]
        public Color CutLineColor { get; set; }

        [Browsable(false), XmlElement("CutLineColor")]
        public string CutLineColorHex
        {
            get { return ToHex(CutLineColor); }
            set { CutLineColor = string.IsNullOrWhiteSpace(value) ? DefaultCutLineColor : FromHex(value); }
        }

        [Category("3. Look"), DisplayName("Cut line (pt)"), Description("Thickness of the cut line.")]
        public float CutLinePt { get; set; }

        // ---- 4. Student on the card (read only) ----

        private Student Shown { get { return ShownStudent == null ? null : ShownStudent(this); } }

        private string Info(Func<Student, string> value)
        {
            Student s = Shown;
            return s == null ? "" : value(s) ?? "";
        }

        [Category("4. Student on the card"), DisplayName("Student ID"), XmlIgnore,
         Description("The student this card shows now (the record shown, or the student picked above).")]
        public string InfoId { get { return Info(s => s.StudentId); } }

        [Category("4. Student on the card"), DisplayName("Name (Khmer)"), XmlIgnore]
        public string InfoNameKh { get { return Info(s => s.NameKh); } }

        [Category("4. Student on the card"), DisplayName("Name (Latin)"), XmlIgnore]
        public string InfoNameEn { get { return Info(s => s.NameEn); } }

        [Category("4. Student on the card"), DisplayName("Gender"), XmlIgnore]
        public string InfoGender { get { return Info(s => s.Gender); } }

        [Category("4. Student on the card"), DisplayName("Date of birth"), XmlIgnore]
        public string InfoDateOfBirth { get { return Info(s => s.DateOfBirth); } }

        [Category("4. Student on the card"), DisplayName("Faculty"), XmlIgnore]
        public string InfoFaculty { get { return Info(s => s.Faculty); } }

        [Category("4. Student on the card"), DisplayName("Degree"), XmlIgnore]
        public string InfoDegree { get { return Info(s => s.Level); } }

        [Category("4. Student on the card"), DisplayName("Generation"), XmlIgnore]
        public string InfoGeneration { get { return Info(s => s.Generation); } }

        [Category("4. Student on the card"), DisplayName("Valid until"), XmlIgnore]
        public string InfoValidUntil { get { return Info(s => s.ValidUntil); } }

        [Category("4. Student on the card"), DisplayName("Photo"), XmlIgnore,
         Description("The photo file of the student in the photo folder (Settings), or missing.")]
        public string InfoPhoto
        {
            get
            {
                Student s = Shown;
                if (s == null) return "";
                string file = CardRenderer.FindPhoto(PdfDesignRenderer.CardPhotoFolder, s.StudentId);
                return file == null ? Lang.T("missing") : Path.GetFileName(file);
            }
        }

        /// <summary>The student on the front of an exported page (set by <see cref="PdfDesignRenderer.BuildPages"/>).</summary>
        [Browsable(false), XmlIgnore]
        public Student Record { get; set; }

        public override string Kind { get { return "Card"; } }

        public override string Describe() { return Lang.T(Side == PdfCardSide.Back ? "Card (back)" : "Card (front)"); }
    }

    /// <summary>Rotation of a card: 0, 90, 180 or 270 degrees.</summary>
    public sealed class CardRotationConverter : Int32Converter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return true; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            return new StandardValuesCollection(new[] { 0, 90, 180, 270 });
        }
    }

    /// <summary>
    /// The Student drop-down of a card: "(record shown)" and every student of the chosen data, shown as "ID — name" and
    /// saved as the ID. An ID can also be typed.
    /// </summary>
    public sealed class CardStudentConverter : StringConverter
    {
        private const string Dash = " — ";
        private const int MaxListed = 3000;

        /// <summary>The students to choose from (set by the PDF Designer: the data of Data ▾).</summary>
        public static Func<IList<Student>> Students { get; set; }

        private static string RecordShown { get { return Lang.T("(record shown)"); } }

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return false; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            var ids = new List<string> { "" };
            IList<Student> all = Students == null ? null : Students();
            if (all != null)
                ids.AddRange(all.Select(s => (s.StudentId ?? "").Trim()).Where(id => id.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxListed));
            return new StandardValuesCollection(ids);
        }

        /// <summary>The student with this ID in the chosen data, or null.</summary>
        public static Student Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || Students == null) return null;
            IList<Student> all = Students();
            return all == null ? null : all.FirstOrDefault(s => string.Equals((s.StudentId ?? "").Trim(), id.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType != typeof(string)) return base.ConvertTo(context, culture, value, destinationType);
            string id = (value as string ?? "").Trim();
            if (id.Length == 0) return RecordShown;
            Student s = Find(id);
            if (s == null) return id;
            string name = new[] { s.NameKh, s.NameEn }.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            return name == null ? id : id + Dash + name.Trim();
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            string text = value as string;
            if (text == null) return base.ConvertFrom(context, culture, value);
            text = text.Trim();
            if (text.Length == 0 || text == RecordShown || text.StartsWith("(", StringComparison.Ordinal)) return "";
            int dash = text.IndexOf(Dash, StringComparison.Ordinal);
            return dash >= 0 ? text.Substring(0, dash).Trim() : text;
        }
    }

    /// <summary>Drop-down of the fonts installed on this PC (a name can still be typed).</summary>
    public sealed class InstalledFontConverter : StringConverter
    {
        private static StandardValuesCollection _values;

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return false; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            if (_values == null)
            {
                using (var fonts = new InstalledFontCollection())
                    _values = new StandardValuesCollection(fonts.Families.Select(f => f.Name)
                        .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray());
            }
            return _values;
        }
    }

    /// <summary>Drop-down of the paper names.</summary>
    public sealed class PaperNameConverter : StringConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return true; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            return new StandardValuesCollection(PdfDesign.PaperNames);
        }
    }

    // ===================== Data fields =====================

    /// <summary>
    /// Data fields in PDF Designer text and table cells, filled from one record of the imported list:
    ///   {NPIC-ID} {name_kh} {name_en} {gender} {dob} {faculty} {degree} {gen_no} {start_date} {end_date} (the old names
    ///   {student_id} {StudentId} {NameKh} … {ValidUntil} work too), any column
    ///   header of the list ({Phone}), and {No} (record / row number), {Count} (records), {Date} (today), {Page} {Pages}.
    /// A format after a colon: {DateOfBirth:KhmerDate}, {StudentId:KhmerDigits}, {NameEn:Upper}, {Gender:KhmerGender}.
    /// {Gender:Male} / {Gender:Female} are student counts (see <see cref="CountFields"/>), not formats; {FilterMale} /
    /// {FilterFemale} count the same within the filtered records (see <see cref="FilterCountFields"/>).
    /// A field that cannot be filled (no data chosen, a name the list does not have) stays as it was typed, so it shows.
    /// </summary>
    public sealed class PdfFieldContext
    {
        private static readonly Regex Token = new Regex(@"\{([^{}\r\n:]{1,60})(?::([A-Za-z]{1,20}))?\}",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>Fields every student list has (also the ones loaded from the API or SQL Server, which keep no columns).</summary>
        public static readonly string[] StudentFields = StudentColumns.All;

        /// <summary>Fields that do not come from the list.</summary>
        public static readonly string[] SpecialFields = { "No", "Count", "Date", "Page", "Pages" };

        /// <summary>
        /// Student counts of the whole chosen data (before the Data ▾ › Filter), filled from <see cref="Totals"/>:
        /// name and what it counts. {Count} is the number of records used (after the filter).
        /// </summary>
        public static readonly string[][] CountFields =
        {
            new[] { "CountAll", "All students" },
            new[] { "CountPaid", "Fully paid" },
            new[] { "CountNotPaid", "Not fully paid" },
            new[] { "CountPhoto", "Has photo" },
            new[] { "CountNoPhoto", "Missing photo" },
            new[] { "CountReady", "Fully paid and has a photo" },
            new[] { "CountPaidNoPhoto", "Fully paid, missing photo" },
            new[] { "CountPrinted", "Card printed" },
            new[] { "CountNotPrinted", "Card not printed yet" },
            new[] { "Gender:Male", "Male" },
            new[] { "Gender:Female", "Female" }
        };

        /// <summary>
        /// Gender counts of the records used (after the Data ▾ › Filter, like {Count}), filled from <see cref="Totals"/>:
        /// name and what it counts. Without a filter they equal {Gender:Male} / {Gender:Female}.
        /// </summary>
        public static readonly string[][] FilterCountFields =
        {
            new[] { "FilterMale", "Male in the filter" },
            new[] { "FilterFemale", "Female in the filter" }
        };

        public static readonly string[] Formats = { "Upper", "KhmerDigits", "KhmerDate", "KhmerGender" };

        public PdfFieldContext()
        {
            Today = DateTime.Today;
            Count = -1;
        }

        /// <summary>The record the fields are read from (null = none: list fields stay as typed).</summary>
        public Student Record { get; set; }

        /// <summary>{No}: 1 for the first record (0 = unknown, stays as typed).</summary>
        public int Number { get; set; }

        /// <summary>{Count}: number of records (-1 = unknown).</summary>
        public int Count { get; set; }

        /// <summary>{Page} / {Pages} (0 = unknown).</summary>
        public int Page { get; set; }
        public int Pages { get; set; }

        public DateTime Today { get; set; }

        /// <summary>{CountPaid}, {CountPhoto}… (see <see cref="CountFields"/>); null = unknown, they stay as typed.</summary>
        public IDictionary<string, int> Totals { get; set; }

        /// <summary>
        /// Card sheet: the records of the data and the place of <see cref="Record"/> in them, so an object in place k of the
        /// sheet (<see cref="PdfItem.Slot"/>) reads the record k − 1 after it. Null = no data.
        /// </summary>
        public IList<Student> Records { get; set; }
        public int Index { get; set; }

        /// <summary>The same context for another record (row of a data table, or the next copy of the design).</summary>
        public PdfFieldContext For(Student record, int number)
        {
            var c = (PdfFieldContext)MemberwiseClone();
            c.Record = record;
            c.Number = number;
            return c;
        }

        /// <summary>
        /// The fields of an object in place <paramref name="slot"/> of a card sheet: the record that many places after
        /// <see cref="Index"/> ({No} = its number in the data). This context itself for place 0 or without data; null when
        /// the data has no record left for the place (the last page of the sheet).
        /// </summary>
        public PdfFieldContext ForSlot(int slot)
        {
            if (slot <= 0 || Records == null || Records.Count == 0) return this;
            int i = Index + slot - 1;
            if (i < 0 || i >= Records.Count) return null;
            PdfFieldContext c = For(Records[i], i + 1);
            c.Index = i;
            return c;
        }

        /// <summary>True when the text has at least one {field}.</summary>
        public static bool HasFields(string text)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf('{') >= 0 && Token.IsMatch(text);
        }

        /// <summary>The text with every field that can be filled replaced by its value.</summary>
        public string Resolve(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text ?? "";
            return Token.Replace(text, m =>
            {
                string name = m.Groups[1].Value.Trim(), format = m.Groups[2].Value;
                string count = CountWithFormat(name, format, m.Value);
                if (count != null) return count;
                string value = Value(name);
                return value == null ? m.Value : Format(value, format);
            });
        }

        /// <summary>
        /// {Gender:Male} / {Gender:Female} (also {Sex:Female}…): a student count of <see cref="Totals"/>, not a format of the
        /// record's gender. They stay as typed while there is no data. Null for every other field.
        /// </summary>
        private string CountWithFormat(string name, string format, string typed)
        {
            if (format.Length == 0) return null;
            string key = (StudentColumns.Find(name) == StudentColumns.Gender ? "Gender" : name) + ":" + format;
            if (!CountFields.Any(c => string.Equals(c[0], key, StringComparison.OrdinalIgnoreCase))) return null;
            int total;
            return Totals != null && Totals.TryGetValue(key, out total) ? total.ToString(CultureInfo.InvariantCulture) : typed;
        }

        private string Value(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "no": return Number > 0 ? Number.ToString(CultureInfo.InvariantCulture) : null;
                case "count": return Count >= 0 ? Count.ToString(CultureInfo.InvariantCulture) : null;
                case "date": return AppDate.Format(Today);
                case "page": return Page > 0 ? Page.ToString(CultureInfo.InvariantCulture) : null;
                case "pages": return Pages > 0 ? Pages.ToString(CultureInfo.InvariantCulture) : null;
            }
            int total;
            if (Totals != null && Totals.TryGetValue(name, out total)) return total.ToString(CultureInfo.InvariantCulture);
            return Record == null ? null : FieldOf(Record, name);
        }

        /// <summary>A field of a record: a student field (new or old name), else a column of the list; null when it has neither.</summary>
        public static string FieldOf(Student s, string name)
        {
            switch (StudentColumns.Find(name))
            {
                case StudentColumns.StudentId: return s.StudentId ?? "";
                case StudentColumns.NameKh: return s.NameKh ?? "";
                case StudentColumns.NameEn: return s.NameEn ?? "";
                case StudentColumns.Gender: return s.Gender ?? "";
                case StudentColumns.DateOfBirth: return s.DateOfBirth ?? "";
                case StudentColumns.Faculty: return s.Faculty ?? "";
                case StudentColumns.Degree: return s.Level ?? "";
                case StudentColumns.Generation: return s.Generation ?? "";
                case StudentColumns.StartDate: return s.StartDate ?? "";
                case StudentColumns.EndDate: return s.ValidUntil ?? "";
            }
            string value;
            return s.Columns.TryGetValue((name ?? "").Trim(), out value) ? value ?? "" : null;
        }

        private static string Format(string value, string format)
        {
            switch ((format ?? "").ToLowerInvariant())
            {
                case "upper": return value.ToUpperInvariant();
                case "lower": return value.ToLowerInvariant();
                case "khmerdigits": return KhmerText.Digits(value);
                case "khmerdate": return KhmerText.Date(value);
                case "khmergender": return KhmerText.Gender(value);
                default: return value;
            }
        }

        /// <summary>
        /// Field names of a list, for the Insert field menu: its column headers in file order, or the student fields
        /// that have values when the list keeps no columns (API, SQL Server).
        /// </summary>
        public static List<string> FieldsOf(IList<Student> records)
        {
            var names = new List<string>();
            if (records == null || records.Count == 0) return names;
            Student withColumns = records.FirstOrDefault(r => r.Columns.Count > 0);
            if (withColumns != null)
                names.AddRange(withColumns.Columns.Keys.Where(k => !string.IsNullOrWhiteSpace(k) && k.IndexOfAny(new[] { '{', '}', ':' }) < 0));
            else
                names.AddRange(StudentFields.Where(f => records.Any(r => !string.IsNullOrEmpty(FieldOf(r, f)))));
            return names;
        }
    }

    // ===================== Library =====================

    /// <summary>Saved PDF designs: one file per design in %AppData%\NPIC_CARD_APP\PdfDesigns\{Id}.xml (part of Backup).</summary>
    public static class PdfDesignStore
    {
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(PdfDesign));

        /// <summary>%AppData%\NPIC_CARD_APP\PdfDesigns</summary>
        public static string Folder
        {
            get { return Path.Combine(Path.GetDirectoryName(AppSettings.FilePath), "PdfDesigns"); }
        }

        /// <summary>Every saved design, newest first. Unreadable files are skipped.</summary>
        public static List<PdfDesign> All()
        {
            var list = new List<PdfDesign>();
            if (!Directory.Exists(Folder)) return list;
            foreach (string file in Directory.GetFiles(Folder, "*.xml"))
            {
                PdfDesign d = Read(file);
                if (d != null) list.Add(d);
            }
            return list.OrderByDescending(d => d.Saved).ToList();
        }

        /// <summary>The saved design with this id, or null.</summary>
        public static PdfDesign Load(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            string file = Path.Combine(Folder, id + ".xml");
            return File.Exists(file) ? Read(file) : null;
        }

        private static PdfDesign Read(string file)
        {
            try
            {
                using (var stream = File.OpenRead(file))
                {
                    var d = (PdfDesign)Serializer.Deserialize(stream);
                    d.Id = Path.GetFileNameWithoutExtension(file);
                    d.Normalize();
                    return d;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Writes the design (a new one gets an id). The old file is replaced only once the new one is complete.</summary>
        public static void Save(PdfDesign design)
        {
            if (string.IsNullOrWhiteSpace(design.Id)) design.Id = NewId();
            design.Saved = DateTime.Now;
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, design.Id + ".xml"), temp = file + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                Serializer.Serialize(writer, design);
            if (File.Exists(file)) File.Replace(temp, file, null);
            else File.Move(temp, file);
        }

        public static void Delete(string id)
        {
            PdfDesign d = Load(id);
            if (d == null) return;
            File.Delete(Path.Combine(Folder, d.Id + ".xml"));
        }

        public static string NewId()
        {
            return "pdf-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
                   Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        /// <summary>"PDF design 3": the base name with the first free number (or the base itself when free).</summary>
        public static string UniqueName(string baseName, string exceptId)
        {
            baseName = string.IsNullOrWhiteSpace(baseName) ? "PDF design" : baseName.Trim();
            var taken = new HashSet<string>(All().Where(d => d.Id != exceptId).Select(d => (d.Name ?? "").Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (!taken.Contains(baseName)) return baseName;
            for (int i = 2; ; i++)
            {
                string name = baseName + " " + i;
                if (!taken.Contains(name)) return name;
            }
        }

        /// <summary>A new, unsaved design with one page; <paramref name="starter"/> adds a title, a paragraph and a table.</summary>
        public static PdfDesign CreateNew(bool starter)
        {
            var d = new PdfDesign { Name = UniqueName(Lang.T("PDF design"), null) };
            var page = new PdfDesignPage();
            d.Pages.Add(page);
            if (starter)
            {
                page.Items.Add(new PdfTextItem
                {
                    Text = Lang.T("Title"), SizePt = 20f, Bold = true, Align = PdfTextAlign.Center, X = 20f, Y = 20f, Width = 170f
                });
                page.Items.Add(new PdfTextItem
                {
                    Text = Lang.T("Double-click to write. Drag to move. Alt+drag or Ctrl+D to clone."),
                    SizePt = 11f, X = 20f, Y = 38f, Width = 170f
                });
                PdfTableItem table = PdfTableItem.Create(4, 3);
                table.X = 20f;
                table.Y = 52f;
                table.Width = 170f;
                page.Items.Add(table);
            }
            foreach (PdfItem i in page.Items) PdfDesignRenderer.Layout(i);
            return d;
        }
    }

    // ===================== Drawing and PDF export =====================

    /// <summary>
    /// Layout and drawing of PDF Designer items. The screen and the PDF use the same code: on screen the Graphics is set
    /// to millimetres; for the PDF, fills and lines are written as vector shapes and the text of each item is drawn by
    /// GDI+ into a transparent picture (any font, Khmer included, exactly as on screen).
    /// </summary>
    public static class PdfDesignRenderer
    {
        public const float MmPerPt = 25.4f / 72f;
        public static readonly Color Ink = Color.FromArgb(33, 33, 40);
        private const float MeasurePxPerMm = 20f;   // text is measured at 20 px/mm and scaled (widths are linear without hinting)
        private const float ExportDpi = 400f;
        private const double MaxLayerPixels = 9e6;  // a full-page text layer drops to ~300 dpi to keep memory low

        private static readonly Bitmap Probe = new Bitmap(1, 1);

        // ---------- Fonts ----------

        private static float SafeSize(float pt) { return float.IsNaN(pt) ? 10f : Math.Max(2f, Math.Min(400f, pt)); }

        public static FontStyle Style(bool bold, bool italic, bool underline)
        {
            FontStyle s = FontStyle.Regular;
            if (bold) s |= FontStyle.Bold;
            if (italic) s |= FontStyle.Italic;
            if (underline) s |= FontStyle.Underline;
            return s;
        }

        /// <summary>The font, or the closest one that works (style the family lacks, font not installed).</summary>
        public static Font MakeFont(string family, float size, FontStyle style, GraphicsUnit unit)
        {
            string name = !string.IsNullOrWhiteSpace(family) && CardFonts.IsInstalled(family.Trim()) ? family.Trim() : CardFonts.UI;
            try
            {
                FontStyle use = style;
                using (var fam = new FontFamily(name))
                {
                    if (!fam.IsStyleAvailable(use))
                    {
                        FontStyle underline = style & FontStyle.Underline;
                        FontStyle[] tries = { style & ~FontStyle.Italic, style & ~FontStyle.Bold, underline, FontStyle.Bold | underline };
                        use = tries.FirstOrDefault(fam.IsStyleAvailable);
                        if (!fam.IsStyleAvailable(use)) use = FontStyle.Regular;
                    }
                }
                return new Font(name, size, use, unit);
            }
            catch (ArgumentException)
            {
                return new Font("Segoe UI", size, style, unit);
            }
        }

        private static StringFormat Format(PdfTextAlign align, StringAlignment vertical)
        {
            var f = (StringFormat)StringFormat.GenericTypographic.Clone();
            f.Alignment = align == PdfTextAlign.Center ? StringAlignment.Center
                        : align == PdfTextAlign.Right ? StringAlignment.Far : StringAlignment.Near;
            f.LineAlignment = vertical;
            f.Trimming = StringTrimming.None;
            // GenericTypographic has LineLimit, which drops a line that does not fit the box entirely. Line heights
            // differ by a hair between the measuring size and the drawing size (screen zoom, 400 dpi export), so the
            // last line could vanish: draw it even when it pokes out a fraction of a millimetre.
            f.FormatFlags &= ~StringFormatFlags.LineLimit;
            return f;
        }

        /// <summary>Height in mm of <paramref name="text"/> wrapped to <paramref name="widthMm"/> (one line at least).</summary>
        public static float MeasureHeight(string text, string family, float sizePt, FontStyle style, float widthMm)
        {
            float k = MeasurePxPerMm;
            string t = string.IsNullOrEmpty(text) ? " " : text.EndsWith("\n", StringComparison.Ordinal) ? text + " " : text;
            using (Font f = MakeFont(family, SafeSize(sizePt) * MmPerPt * k, style, GraphicsUnit.Pixel))
            using (StringFormat sf = Format(PdfTextAlign.Left, StringAlignment.Near))
            using (Graphics g = Graphics.FromImage(Probe))
            {
                g.PageUnit = GraphicsUnit.Pixel;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                SizeF s = g.MeasureString(t, f, new SizeF(Math.Max(1f, widthMm * k), 1e6f), sf);
                return Math.Max(s.Height, f.GetHeight(g)) / k;
            }
        }

        /// <summary>Text in a box of a Graphics set to millimetres. The box gets a hair more width than was measured,
        /// so the drawing never breaks a line that the measurement kept.</summary>
        private static void DrawString(Graphics g, string text, string family, float sizePt, FontStyle style, Color color,
            RectangleF box, PdfTextAlign align, bool middle)
        {
            DrawString(g, text, family, sizePt, style, color, box, align, middle ? StringAlignment.Center : StringAlignment.Near);
        }

        private static void DrawString(Graphics g, string text, string family, float sizePt, FontStyle style, Color color,
            RectangleF box, PdfTextAlign align, StringAlignment vertical)
        {
            if (string.IsNullOrEmpty(text) || box.Width <= 0f) return;
            float extra = box.Width * 0.004f + 0.05f;
            if (align == PdfTextAlign.Left) box.Width += extra;
            else if (align == PdfTextAlign.Center) { box.X -= extra / 2f; box.Width += extra; }
            else { box.X -= extra; box.Width += extra; }
            using (Font f = MakeFont(family, SafeSize(sizePt) * MmPerPt, style, GraphicsUnit.World))
            using (var brush = new SolidBrush(Opaque(color, Ink)))
            using (StringFormat sf = Format(align, vertical))
            {
                TextRenderingHint old = g.TextRenderingHint;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.DrawString(text, f, brush, box, sf);
                g.TextRenderingHint = old;
            }
        }

        private static Color Opaque(Color c, Color fallback)
        {
            return PdfItem.Visible(c) ? Color.FromArgb(255, c) : fallback;
        }

        // ---------- Layout ----------

        /// <summary>The text as it is shown: fields filled from <paramref name="fields"/> (null = as typed).</summary>
        private static string Shown(string text, PdfFieldContext fields)
        {
            return fields == null ? text : fields.Resolve(text);
        }

        /// <summary>
        /// Sets the height of a text box or table from its content (pictures keep theirs). With <paramref name="fields"/>
        /// the height follows the filled-in values, as they are drawn.
        /// </summary>
        public static void Layout(PdfItem item, PdfFieldContext fields = null)
        {
            fields = FieldsOf(item, fields);
            item.Width =Math.Max(PdfItem.MinSizeMm, float.IsNaN(item.Width) ? 50f : item.Width);
            var text = item as PdfTextItem;
            if (text != null)
            {
                float pad = Math.Max(0f, text.PaddingMm);
                text.Height = MeasureHeight(Shown(text.Text, fields), text.FontName, text.SizePt, TextStyle(text),
                    Math.Max(1f, text.Width - 2f * pad)) + 2f * pad;
                return;
            }
            var table = item as PdfTableItem;
            if (table != null)
            {
                table.Normalize();
                float[] xs = ColumnEdges(table);
                float pad = Math.Max(0f, table.PaddingMm);
                var heights = new float[table.Rows.Count];
                for (int r = 0; r < table.Rows.Count; r++)
                {
                    float h = Math.Max(2f, table.MinRowMm);
                    for (int c = 0; c < table.ColumnCount; c++)
                    {
                        string cell = Shown(table.Rows[r].Cells[c], fields);
                        if (string.IsNullOrEmpty(cell)) continue;
                        float w = Math.Max(1f, xs[c + 1] - xs[c] - 2f * pad);
                        h = Math.Max(h, MeasureHeight(cell, table.FontName, table.SizePt, CellStyle(table, r), w) + 2f * pad);
                    }
                    heights[r] = h;
                }
                table.RowHeights = heights;
                table.Height = heights.Sum();
                return;
            }
            var cardItem = item as PdfCardItem;
            if (cardItem != null)
            {
                // The frame stands or lies like the card. When that changed (Rotation, Card design, or a design made vertical
                // in Card Designer) the frame turns and keeps its long side: the old height becomes the width. Before the
                // first layout (just loaded or copied), the frame's own shape says how it was laid out.
                bool upright = cardItem.Upright;
                bool laidUpright = cardItem.LaidUpright ?? item.Height > item.Width + 0.01f;
                if (laidUpright != upright && !float.IsNaN(item.Height) && item.Height > 0f) item.Width = item.Height;
                cardItem.LaidUpright = upright;
                item.Height = upright ? item.Width / PdfCardItem.Ratio : item.Width * PdfCardItem.Ratio;
                return;
            }
            item.Height = Math.Max(PdfItem.MinSizeMm, float.IsNaN(item.Height) ? 40f : item.Height);
        }

        public static void LayoutAll(PdfDesign design, PdfFieldContext fields = null)
        {
            foreach (PdfDesignPage p in design.Pages)
                foreach (PdfItem i in p.Items) Layout(i, fields);
        }

        private static FontStyle TextStyle(PdfTextItem t) { return Style(t.Bold, t.Italic, t.Underline); }

        private static bool IsHeader(PdfTableItem t, int row) { return t.HeaderRow && row == 0; }

        private static FontStyle CellStyle(PdfTableItem t, int row)
        {
            return IsHeader(t, row) && t.HeaderBold ? FontStyle.Bold : FontStyle.Regular;
        }

        /// <summary>How a cell is aligned: its own alignment, else the header's or the table's.</summary>
        public static PdfTextAlign CellAlign(PdfTableItem t, int row, int column)
        {
            PdfTextAlign? own = row >= 0 && t.Rows != null && row < t.Rows.Count && t.Rows[row] != null ? t.Rows[row].GetAlign(column) : null;
            return own ?? (IsHeader(t, row) ? t.HeaderAlign : t.Align);
        }

        /// <summary>Where a cell's text sits in its row: its own vertical alignment, else the table's.</summary>
        public static PdfVerticalAlign CellVAlign(PdfTableItem t, int row, int column)
        {
            PdfVerticalAlign? own = row >= 0 && t.Rows != null && row < t.Rows.Count && t.Rows[row] != null ? t.Rows[row].GetVAlign(column) : null;
            return own ?? t.VerticalAlign;
        }

        private static StringAlignment Vertical(PdfVerticalAlign v)
        {
            return v == PdfVerticalAlign.Top ? StringAlignment.Near : v == PdfVerticalAlign.Bottom ? StringAlignment.Far : StringAlignment.Center;
        }

        /// <summary>X of every column line (left edge … right edge), in mm on the page.</summary>
        public static float[] ColumnEdges(PdfTableItem t)
        {
            int n = Math.Max(1, t.ColumnCount);
            float total = t.ColumnWidths == null ? 0f : t.ColumnWidths.Sum();
            var xs = new float[n + 1];
            xs[0] = t.X;
            for (int c = 0; c < n; c++)
            {
                float share = total > 0f && t.ColumnWidths != null && c < t.ColumnWidths.Count ? t.ColumnWidths[c] / total : 1f / n;
                xs[c + 1] = xs[c] + share * t.Width;
            }
            xs[n] = t.X + t.Width;
            return xs;
        }

        /// <summary>Y of every row line (top … bottom), in mm on the page.</summary>
        public static float[] RowEdges(PdfTableItem t)
        {
            if (t.RowHeights == null || t.RowHeights.Length != t.Rows.Count) Layout(t);
            var ys = new float[t.Rows.Count + 1];
            ys[0] = t.Y;
            for (int r = 0; r < t.Rows.Count; r++) ys[r + 1] = ys[r] + t.RowHeights[r];
            return ys;
        }

        /// <summary>Row and column of the cell under <paramref name="mm"/>, or false when outside the table.</summary>
        public static bool CellAt(PdfTableItem t, PointF mm, out int row, out int column)
        {
            row = column = -1;
            if (!t.Bounds.Contains(mm)) return false;
            float[] xs = ColumnEdges(t), ys = RowEdges(t);
            for (int c = 0; c < xs.Length - 1; c++) if (mm.X < xs[c + 1] || c == xs.Length - 2) { column = c; break; }
            for (int r = 0; r < ys.Length - 1; r++) if (mm.Y < ys[r + 1] || r == ys.Length - 2) { row = r; break; }
            return row >= 0 && column >= 0;
        }

        // ---------- Screen ----------

        /// <summary>
        /// Draws every item of a page on a Graphics set to millimetres (origin = top-left of the paper), with fields
        /// filled from <paramref name="fields"/> (null = as typed).
        /// </summary>
        public static void DrawPage(Graphics g, PdfDesignPage page, PdfItem skip = null, PdfFieldContext fields = null)
        {
            foreach (PdfItem item in page.Items)
                if (item != skip) DrawItem(g, item, fields);
        }

        /// <summary>
        /// The fields an object shows: those of its place on a card sheet (<see cref="PdfItem.Slot"/>), as typed when the data
        /// has no record left for that place.
        /// </summary>
        public static PdfFieldContext FieldsOf(PdfItem item, PdfFieldContext fields)
        {
            return fields == null || item.Slot <= 0 ? fields : fields.ForSlot(item.Slot);
        }

        public static void DrawItem(Graphics g, PdfItem item, PdfFieldContext fields = null)
        {
            fields = FieldsOf(item, fields);
            var text = item as PdfTextItem;
            if (text != null)
            {
                if (PdfItem.Visible(text.Fill))
                    using (var b = new SolidBrush(Opaque(text.Fill, Color.White))) g.FillRectangle(b, text.Bounds);
                DrawTextLayer(g, text, fields);
                if (PdfItem.Visible(text.Border) && text.BorderPt > 0f)
                    using (var pen = new Pen(Opaque(text.Border, Ink), text.BorderPt * MmPerPt))
                        g.DrawRectangle(pen, text.X, text.Y, text.Width, text.Height);
                return;
            }
            var table = item as PdfTableItem;
            if (table != null)
            {
                foreach (KeyValuePair<RectangleF, Color> fill in TableFills(table))
                    using (var b = new SolidBrush(fill.Value)) g.FillRectangle(b, fill.Key);
                DrawTableText(g, table, fields);
                if (PdfItem.Visible(table.BorderColor) && table.BorderPt > 0f)
                    using (var pen = new Pen(Opaque(table.BorderColor, Ink), table.BorderPt * MmPerPt))
                        foreach (RectangleF line in TableLines(table))
                            g.DrawLine(pen, line.Left, line.Top, line.Right, line.Bottom);
                return;
            }
            var image = item as PdfImageItem;
            if (image != null)
            {
                Image pic = image.Picture;
                if (pic == null) return;
                InterpolationMode old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(pic, image.Bounds);
                g.InterpolationMode = old;
                return;
            }
            var card = item as PdfCardItem;
            if (card != null) DrawCard(g, card, fields);
        }

        // ---------- Cards ----------

        /// <summary>Settings the cards are drawn with (photo folder, card texts, Card Template…). Set by the PDF Designer.</summary>
        public static AppSettings CardSettings { get; set; }

        /// <summary>The folder the student photos are found in (the "Photo" row of a card's property list).</summary>
        public static string CardPhotoFolder { get { return Settings.PhotoFolder; } }

        /// <summary>On the front of a card while no data is chosen.</summary>
        private static readonly Student SampleStudent = new Student
        {
            StudentId = "NPIC24001", NameKh = "សុខ សុភា", NameEn = "Sok Sophea", Gender = "F",
            DateOfBirth = "15-Mar-2005", Faculty = "បច្ចេកវិទ្យាព័ត៌មាន", Level = "បរិញ្ញាបត្របច្ចេកវិទ្យា",
            Generation = "17", ValidUntil = "30-Dec-2027"
        };

        private const int CardCacheSize = 24;
        private const int ScreenCardPx = 1100;   // long side: ~330 dpi at real size, sharp on screen up to ~350% zoom
        private const float CornerMm = 3.18f;    // corner radius of a CR80 card (85.6 mm long side)
        private static readonly Dictionary<string, Bitmap> CardCache = new Dictionary<string, Bitmap>();
        private static readonly LinkedList<string> CardOrder = new LinkedList<string>();   // most recently used first

        /// <summary>Forgets the cards drawn so far (a photo, the card texts or the card design may have changed).</summary>
        public static void ClearCardCache()
        {
            foreach (Bitmap b in CardCache.Values) if (b != null) b.Dispose();
            CardCache.Clear();
            CardOrder.Clear();
        }

        private static AppSettings Settings { get { return CardSettings ?? (CardSettings = new AppSettings()); } }

        private static CardTemplate TemplateOf(PdfCardItem c)
        {
            switch (c.Design)
            {
                case PdfCardDesign.Classic: return CardTemplate.Classic;
                case PdfCardDesign.Modern: return CardTemplate.Modern;
                case PdfCardDesign.Minimal: return CardTemplate.Minimal;
                case PdfCardDesign.Ribbon: return CardTemplate.Ribbon;
                case PdfCardDesign.Custom: return CardTemplate.Custom;
                default: return Settings.CardTemplate;
            }
        }

        /// <summary>
        /// The student of a card (either side): the record of an exported page, else the student picked in its property
        /// list, else the record shown (<paramref name="fields"/>), else a sample.
        /// </summary>
        public static Student StudentOf(PdfCardItem c, PdfFieldContext fields)
        {
            return c.Record ?? CardStudentConverter.Find(c.StudentId) ?? (fields != null ? fields.Record : null) ?? SampleStudent;
        }

        /// <summary>The student drawn on the card: none on the back.</summary>
        private static Student CardStudent(PdfCardItem c, PdfFieldContext fields)
        {
            return c.Side == PdfCardSide.Back ? null : StudentOf(c, fields);
        }

        private static int RotationOf(PdfCardItem c) { return ((c.Rotation % 360) + 360) % 360 / 90 * 90; }

        /// <summary>
        /// The card's design stands (taller than wide) before any Rotation: a custom design whose Orientation is Vertical.
        /// The built-in designs always lie.
        /// </summary>
        public static bool DesignStands(PdfCardItem c)
        {
            return c != null && TemplateOf(c) == CardTemplate.Custom && CustomCardStore.ForSettings(Settings).IsVertical;
        }

        /// <summary>Same key = same picture: design, side, look and (front) every value of the student.</summary>
        private static string CardKey(PdfCardItem c, Student s)
        {
            CardTemplate t = TemplateOf(c);
            string key = t + "|" + (t == CardTemplate.Custom ? Settings.CustomDesignId + "|" + DesignStands(c) : "") + "|" + c.Side + "|" +
                         RotationOf(c) + "|" + c.Rounded + "|" + c.Grayscale;
            if (s == null) return key;
            var parts = new List<string>
            {
                s.StudentId, s.NameKh, s.NameEn, s.Gender, s.DateOfBirth, s.Faculty, s.Level, s.Generation, s.StartDate, s.ValidUntil
            };
            foreach (KeyValuePair<string, string> col in s.Columns) parts.Add(col.Key + "=" + col.Value);
            return key + "|" + string.Join("\u001f", parts);
        }

        /// <summary>
        /// The card as it is placed: drawn by <see cref="CardRenderer"/> (600 dpi), made at most <paramref name="maxLongPx"/>
        /// pixels long, black and white, with white rounded corners, then turned. Null when it cannot be drawn.
        /// </summary>
        private static Bitmap RenderCard(PdfCardItem c, Student s, int maxLongPx)
        {
            Bitmap full = null;
            try
            {
                CardTemplate t = TemplateOf(c);
                full = c.Side == PdfCardSide.Back ? CardRenderer.RenderBack(Settings, t) : CardRenderer.RenderFront(s, Settings, t);
                if (full == null) return null;
                // At most maxLongPx on the long side (the height, for a vertical design)
                double scale = Math.Min(1.0, maxLongPx / (double)Math.Max(full.Width, full.Height));
                int w = Math.Max(1, (int)Math.Round(full.Width * scale));
                int h = Math.Max(1, (int)Math.Round(full.Height * scale));
                var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    var dest = new Rectangle(0, 0, w, h);
                    if (c.Grayscale)
                        using (var attrs = new ImageAttributes())
                        {
                            attrs.SetColorMatrix(GrayMatrix());
                            g.DrawImage(full, dest, 0, 0, full.Width, full.Height, GraphicsUnit.Pixel, attrs);
                        }
                    else g.DrawImage(full, dest);
                    if (c.Rounded)
                    {
                        // White outside the rounded edge (the paper colour): the rectangle and the rounded card, filled
                        // alternately, leave the four corners
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var corners = new GraphicsPath(FillMode.Alternate))
                        {
                            corners.AddRectangle(new RectangleF(-1f, -1f, w + 2f, h + 2f));
                            corners.AddPolygon(RoundedOutline(new RectangleF(0f, 0f, w, h), Math.Max(w, h) * CornerMm / CardRenderer.CardWidthMm).ToArray());
                            g.FillPath(Brushes.White, corners);
                        }
                    }
                }
                switch (RotationOf(c))
                {
                    case 90: bmp.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                    case 180: bmp.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                    case 270: bmp.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
                }
                return bmp;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is ExternalException || ex is IOException ||
                                       ex is OutOfMemoryException || ex is InvalidOperationException)
            {
                return null;
            }
            finally
            {
                if (full != null) full.Dispose();
            }
        }

        private static ColorMatrix GrayMatrix()
        {
            const float r = 0.299f, g = 0.587f, b = 0.114f;
            return new ColorMatrix(new[]
            {
                new[] { r, r, r, 0f, 0f },
                new[] { g, g, g, 0f, 0f },
                new[] { b, b, b, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { 0f, 0f, 0f, 0f, 1f }
            });
        }

        /// <summary>
        /// The edge of a rectangle with rounded corners as points (each corner 8 short lines): filled for the corners of
        /// the picture, and drawn as the cut line on screen and in the PDF (which has no curves).
        /// </summary>
        private static List<PointF> RoundedOutline(RectangleF r, float radius)
        {
            const int Steps = 8;
            radius = Math.Max(0f, Math.Min(radius, Math.Min(r.Width, r.Height) / 2f));
            var pts = new List<PointF>();
            // Corner centres clockwise from the top left, with the angle each arc starts at
            var corners = new[]
            {
                new { X = r.Left + radius, Y = r.Top + radius, From = 180.0 },
                new { X = r.Right - radius, Y = r.Top + radius, From = 270.0 },
                new { X = r.Right - radius, Y = r.Bottom - radius, From = 0.0 },
                new { X = r.Left + radius, Y = r.Bottom - radius, From = 90.0 }
            };
            foreach (var c in corners)
                for (int i = 0; i <= Steps; i++)
                {
                    double a = (c.From + 90.0 * i / Steps) * Math.PI / 180.0;
                    pts.Add(new PointF(c.X + (float)(radius * Math.Cos(a)), c.Y + (float)(radius * Math.Sin(a))));
                }
            return pts;
        }

        /// <summary>The cut line around a card on the page, in mm (closed: the first point repeated at the end).</summary>
        private static List<PointF> CutOutline(PdfCardItem c)
        {
            RectangleF r = c.Bounds;
            if (!c.Rounded)
                return new List<PointF> { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Bottom),
                                          new PointF(r.Left, r.Bottom), new PointF(r.Left, r.Top) };
            float longSide = Math.Max(r.Width, r.Height);
            List<PointF> pts = RoundedOutline(r, longSide * CornerMm / CardRenderer.CardWidthMm);
            pts.Add(pts[0]);
            return pts;
        }

        private static bool HasCutLine(PdfCardItem c) { return c.CutLine && c.CutLinePt > 0f && PdfItem.Visible(c.CutLineColor); }

        /// <summary>The card for the screen, kept for the next paint (a few dozen at most).</summary>
        private static Bitmap ScreenCard(PdfCardItem c, Student s)
        {
            string key = CardKey(c, s);
            Bitmap bmp;
            if (CardCache.TryGetValue(key, out bmp))
            {
                CardOrder.Remove(key);
                CardOrder.AddFirst(key);
                return bmp;
            }
            bmp = RenderCard(c, s, ScreenCardPx);
            CardCache[key] = bmp;   // null too: a card that failed is not drawn again on every paint
            CardOrder.AddFirst(key);
            while (CardOrder.Count > CardCacheSize)
            {
                string old = CardOrder.Last.Value;
                CardOrder.RemoveLast();
                Bitmap gone;
                if (CardCache.TryGetValue(old, out gone) && gone != null) gone.Dispose();
                CardCache.Remove(old);
            }
            return bmp;
        }

        private static void DrawCard(Graphics g, PdfCardItem c, PdfFieldContext fields)
        {
            Bitmap bmp = ScreenCard(c, CardStudent(c, fields));
            RectangleF r = c.Bounds;
            if (bmp == null)
            {
                using (var b = new SolidBrush(Color.FromArgb(236, 238, 243))) g.FillRectangle(b, r);
                DrawString(g, Lang.T("The card could not be drawn."), CardFonts.UI, 9f, FontStyle.Regular, Color.Gray, r,
                    PdfTextAlign.Center, true);
            }
            else
            {
                InterpolationMode old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bmp, r);
                g.InterpolationMode = old;
            }
            if (HasCutLine(c))
                using (var pen = new Pen(Opaque(c.CutLineColor, Ink), c.CutLinePt * MmPerPt))
                    g.DrawLines(pen, CutOutline(c).ToArray());
        }

        /// <summary>The card in the PDF: a JPEG at the export resolution, stored once for the same student, side and look.</summary>
        private static void WriteCard(PdfWriter pdf, PdfCardItem c, Dictionary<string, int> cards)
        {
            Student s = CardStudent(c, null);
            string key = CardKey(c, s);
            int id;
            if (!cards.TryGetValue(key, out id))
            {
                float longMm = Math.Max(c.Width, c.Height);
                int px = Math.Max(200, (int)Math.Ceiling(longMm / 25.4f * ExportDpi));
                using (Bitmap bmp = RenderCard(c, s, px))
                    id = bmp == null ? -1 : pdf.AddImage(bmp);
                cards[key] = id;
            }
            if (id >= 0) pdf.DrawImage(id, c.Bounds);
            else pdf.FillRectangle(c.Bounds, Color.FromArgb(236, 238, 243));
            if (HasCutLine(c))
            {
                List<PointF> pts = CutOutline(c);
                Color color = Opaque(c.CutLineColor, Ink);
                for (int i = 1; i < pts.Count; i++)
                    pdf.DrawLine(pts[i - 1].X, pts[i - 1].Y, pts[i].X, pts[i].Y, c.CutLinePt, color);
            }
        }

        private static void DrawTextLayer(Graphics g, PdfTextItem t, PdfFieldContext fields = null)
        {
            float pad = Math.Max(0f, t.PaddingMm);
            var box = new RectangleF(t.X + pad, t.Y + pad, Math.Max(1f, t.Width - 2f * pad), Math.Max(1f, t.Height - 2f * pad));
            DrawString(g, Shown(t.Text, fields), t.FontName, t.SizePt, TextStyle(t), t.Color, box, t.Align, false);
        }

        private static void DrawTableText(Graphics g, PdfTableItem t, PdfFieldContext fields = null)
        {
            float[] xs = ColumnEdges(t), ys = RowEdges(t);
            float pad = Math.Max(0f, t.PaddingMm);
            for (int r = 0; r < t.Rows.Count; r++)
                for (int c = 0; c < t.ColumnCount; c++)
                {
                    string cell = Shown(t.Rows[r].Cells[c], fields);
                    if (string.IsNullOrEmpty(cell)) continue;
                    var box = new RectangleF(xs[c] + pad, ys[r] + pad, Math.Max(1f, xs[c + 1] - xs[c] - 2f * pad),
                        Math.Max(1f, ys[r + 1] - ys[r] - 2f * pad));
                    DrawString(g, cell, t.FontName, t.SizePt, CellStyle(t, r), t.TextColor, box, CellAlign(t, r, c),
                        Vertical(CellVAlign(t, r, c)));
                }
        }

        /// <summary>Header shading and stripes.</summary>
        private static List<KeyValuePair<RectangleF, Color>> TableFills(PdfTableItem t)
        {
            var fills = new List<KeyValuePair<RectangleF, Color>>();
            float[] ys = RowEdges(t);
            int first = t.HeaderRow ? 1 : 0;
            if (t.HeaderRow && t.Rows.Count > 0 && PdfItem.Visible(t.HeaderFill))
                fills.Add(new KeyValuePair<RectangleF, Color>(new RectangleF(t.X, ys[0], t.Width, ys[1] - ys[0]), Opaque(t.HeaderFill, Color.White)));
            if (t.Stripes && PdfItem.Visible(t.StripeFill))
                for (int r = first + 1; r < t.Rows.Count; r += 2)
                    fills.Add(new KeyValuePair<RectangleF, Color>(new RectangleF(t.X, ys[r], t.Width, ys[r + 1] - ys[r]), Opaque(t.StripeFill, Color.White)));
            return fills;
        }

        /// <summary>Every cell border as a line (a RectangleF from its start to its end point).</summary>
        private static List<RectangleF> TableLines(PdfTableItem t)
        {
            var lines = new List<RectangleF>();
            float[] xs = ColumnEdges(t), ys = RowEdges(t);
            float top = ys[0], bottom = ys[ys.Length - 1];
            foreach (float y in ys) lines.Add(RectangleF.FromLTRB(t.X, y, t.X + t.Width, y));
            foreach (float x in xs) lines.Add(RectangleF.FromLTRB(x, top, x, bottom));
            return lines;
        }

        // ---------- PDF ----------

        /// <summary>
        /// Writes the whole design as a PDF file, with its fields filled from <paramref name="records"/> (see
        /// <see cref="BuildPages"/>). Returns the number of pages written.
        /// </summary>
        public static int Export(PdfDesign design, string path, IList<Student> records = null, IDictionary<string, int> totals = null)
        {
            List<List<PdfItem>> pages = BuildPages(design, records, totals);
            SizeF page = design.PageMm;
            using (var pdf = new PdfWriter(path, design.Name))
            {
                var pictures = new Dictionary<byte[], int>();   // the same picture (clones share the bytes) is stored once
                var cards = new Dictionary<string, int>();       // and the same card (a back, a student twice)
                foreach (List<PdfItem> items in pages)
                {
                    pdf.BeginPage(page.Width, page.Height);
                    foreach (PdfItem item in items) WriteItem(pdf, item, pictures, cards);
                    pdf.EndPage();
                }
            }
            return pages.Count;
        }

        /// <summary>
        /// The pages to print, as copies of the design's items with every field filled in and laid out:
        ///   - normally the design once; its fields come from the first record, {Count} is the number of records;
        ///   - with <see cref="PdfDesign.OnePerRecord"/>, the design once for each record ({No} = 1, 2, 3…);
        ///   - a table with <see cref="PdfTableItem.DataRows"/> gets its template row once per record; when the list is
        ///     longer than the page it continues on new pages (header repeated), and the objects under it move down;
        ///     objects inside the top or bottom margin (page numbers, running titles) stay put and repeat on the new pages;
        ///   - a card sheet (objects with a <see cref="PdfItem.Slot"/>): the design once for every <see cref="PdfDesign.SlotCount"/>
        ///     records, place k showing the k-th record of its copy; places with no record left are not printed;
        ///   - repeating cards (<see cref="PdfCardItem.Repeat"/>): the first page as designed, every page after it filled with
        ///     cards from the top margin (the title above the cards is printed once);
        ///   - {Page} / {Pages} count the pages of the copy they are on (of the whole PDF for a card sheet).
        /// </summary>
        /// <param name="totals">{CountPaid}, {CountPhoto}… (<see cref="PdfFieldContext.CountFields"/>); null = they stay as typed.</param>
        public static List<List<PdfItem>> BuildPages(PdfDesign design, IList<Student> records, IDictionary<string, int> totals = null)
        {
            design.Normalize();
            PdfDesign source = design;
            design = ExpandCards(source, false);
            records = records ?? new Student[0];
            bool sheet = design.IsSheet;
            var copies = new List<List<List<PdfItem>>>();
            if ((design.OnePerRecord || sheet) && records.Count > 0)
            {
                // Repeating cards: the first copy is the design as laid out (title above the cards…); the copies after it
                // are the cards alone, filling the paper from the top margin (see ExpandCards)
                PdfDesign more = sheet ? ExpandCards(source, true) : design;
                var each = new PdfFieldContext { Count = records.Count, Totals = totals, Records = records };
                for (int i = 0; i < records.Count; )
                {
                    PdfDesign d = i == 0 ? design : more;
                    int step = sheet ? d.SlotCount : 1;
                    PdfFieldContext f = each.For(records[i], i + 1);
                    f.Index = i;
                    copies.Add(ExpandCopy(d, records, f, sheet ? step : 0));
                    i += step;
                }
            }
            else
            {
                var once = new PdfFieldContext
                {
                    Record = records.Count > 0 ? records[0] : null, Count = records.Count > 0 ? records.Count : -1, Totals = totals,
                    Records = records.Count > 0 ? records : null
                };
                copies.Add(ExpandCopy(design, records, once, 0));
            }

            // Page numbers are known only now: of each copy, or of the whole PDF for a card sheet
            var output = new List<List<PdfItem>>();
            int all = copies.Sum(c => c.Count);
            foreach (List<List<PdfItem>> copy in copies)
            {
                var numbers = new PdfFieldContext { Pages = sheet ? all : copy.Count };
                int first = sheet ? output.Count : 0;
                for (int i = 0; i < copy.Count; i++)
                {
                    numbers.Page = first + i + 1;
                    foreach (PdfItem item in copy[i])
                        if (FillFields(item, numbers)) Layout(item);
                    output.Add(copy[i]);
                }
            }
            return output;
        }

        private const int MaxRepeatPlaces = 500;

        /// <summary>
        /// Records on one copy of the design when it is a card sheet (made by hand or by repeating cards), its data tables
        /// listing just those; 0 when it is not a sheet.
        /// </summary>
        public static int SheetRecordsPerCopy(PdfDesign design)
        {
            if (design == null) return 0;
            PdfDesign d = ExpandCards(design, false);
            return d.IsSheet ? d.SlotCount : 0;
        }

        /// <summary>
        /// The repeating card <paramref name="item"/> belongs to: with <see cref="PdfItem.RepeatWithCard"/>, the card with
        /// <see cref="PdfCardItem.Repeat"/> on the page whose centre is nearest. Null = not in a card group.
        /// </summary>
        public static PdfCardItem GroupCardOf(PdfItem item, IList<PdfItem> pageItems)
        {
            if (item == null || !item.RepeatWithCard || item.Slot > 0 || IsRepeatCard(item) || pageItems == null) return null;
            PointF mid = new PointF(item.X + item.Width / 2f, item.Y + item.Height / 2f);
            PdfCardItem best = null;
            float bestD = float.MaxValue;
            foreach (PdfCardItem c in pageItems.OfType<PdfCardItem>())
            {
                if (c == item || !IsRepeatCard(c)) continue;
                float dx = c.X + c.Width / 2f - mid.X, dy = c.Y + c.Height / 2f - mid.Y, d = dx * dx + dy * dy;
                if (d < bestD) { best = c; bestD = d; }
            }
            return best;
        }

        /// <summary>A card that repeats for every record (not a place of a card sheet made by hand).</summary>
        public static bool IsRepeatCard(PdfItem item)
        {
            var c = item as PdfCardItem;
            return c != null && c.Repeat && c.Slot == 0;
        }

        /// <summary>The objects that repeat with <paramref name="card"/> (title, subtitle…), in drawing order.</summary>
        public static List<PdfItem> GroupMembers(PdfCardItem card, IList<PdfItem> pageItems)
        {
            if (!IsRepeatCard(card) || pageItems == null) return new List<PdfItem>();
            return pageItems.Where(i => i != card && GroupCardOf(i, pageItems) == card).ToList();
        }

        /// <summary>The room one copy of a card group takes: the card, its back beside it, and its members.</summary>
        public static RectangleF GroupBounds(PdfCardItem c, IEnumerable<PdfItem> members)
        {
            RectangleF b = c.Bounds;
            if (c.Side == PdfCardSide.Front && c.ShowBack == PdfCardBack.Beside)
                b = RectangleF.Union(b, new RectangleF(c.X + c.Width + Math.Max(0f, c.RepeatGapMm), c.Y, c.Width, c.Height));
            foreach (PdfItem m in members ?? Enumerable.Empty<PdfItem>()) b = RectangleF.Union(b, m.Bounds);
            return b;
        }

        /// <summary>
        /// How far each copy of a repeating card group is moved on its page: (0, 0) for the group as designed, then to the
        /// right and down, as many as fit inside the margins.
        /// </summary>
        public static List<PointF> RepeatOffsets(PdfCardItem c, IList<PdfItem> members, SizeF page, float margin)
        {
            float gap = Math.Max(0f, c.RepeatGapMm);
            RectangleF g = GroupBounds(c, members);
            float cellW = Math.Max(1f, g.Width), cellH = Math.Max(1f, g.Height);
            // A group put inside the margin still repeats from where it is
            float right = Math.Max(page.Width - margin, g.Right), bottom = Math.Max(page.Height - margin, g.Bottom);
            int cols = Math.Max(1, (int)Math.Floor((right - g.X + gap) / (cellW + gap) + 0.0001f));
            int rows = Math.Max(1, (int)Math.Floor((bottom - g.Y + gap) / (cellH + gap) + 0.0001f));
            cols = Math.Min(cols, MaxRepeatPlaces);
            rows = Math.Max(1, Math.Min(rows, MaxRepeatPlaces / cols));
            var offsets = new List<PointF>();
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                    offsets.Add(new PointF(k * (cellW + gap), r * (cellH + gap)));
            return offsets;
        }

        /// <summary>
        /// The design with its repeating cards laid out as a card sheet and their backs added: a card with
        /// <see cref="PdfCardItem.Repeat"/> and its group (<see cref="PdfItem.RepeatWithCard"/>: title, subtitle…) become one
        /// copy per place (<see cref="RepeatOffsets"/>), each with the next <see cref="PdfItem.Slot"/>; <see cref="PdfCardItem.ShowBack"/> puts the back beside each front or on a page of
        /// its own after the fronts (mirrored left to right for printing on both sides). The design itself is not changed.
        /// </summary>
        /// <param name="continuation">
        /// The pages after the first copy: the repeating cards move up to the top margin and fill the whole paper; what
        /// was in that space (the page title above the cards) is left out, and pages without cards are not printed again.
        /// Objects in the top or bottom margin (running title, page number) and everything else stay as designed.
        /// </param>
        private static PdfDesign ExpandCards(PdfDesign design, bool continuation)
        {
            Func<PdfCardItem, bool> expands = c => IsRepeatCard(c) || (c.Side == PdfCardSide.Front && c.ShowBack != PdfCardBack.None);
            if (!design.Pages.Any(p => p.Items.OfType<PdfCardItem>().Any(expands))) return design;
            continuation = continuation && design.Pages.Any(p => p.Items.Any(IsRepeatCard));

            PdfDesign d = design.Clone();
            SizeF size = d.PageMm;
            float margin = d.Margin;
            if (continuation)
            {
                d.Pages = d.Pages.Where(p => p.Items.Any(i => IsRepeatCard(i) || i.Slot > 0)).ToList();
                foreach (PdfDesignPage p in d.Pages) FillFromTop(p, margin);
            }
            int next = d.IsSheet ? d.SlotCount : 0;   // places of a card sheet made by hand keep their records
            var pages = new List<PdfDesignPage>();
            foreach (PdfDesignPage p in d.Pages)
            {
                var items = new List<PdfItem>();
                var backs = new List<PdfItem>();
                foreach (PdfItem it in p.Items) Layout(it);
                foreach (PdfItem item in p.Items)
                {
                    if (GroupCardOf(item, p.Items) != null) continue;   // printed with its card
                    var c = item as PdfCardItem;
                    if (c == null || !expands(c))
                    {
                        items.Add(item);
                        continue;
                    }
                    bool repeat = IsRepeatCard(c);
                    List<PdfItem> group = repeat ? GroupMembers(c, p.Items) : new List<PdfItem>();
                    List<PointF> offsets = repeat ? RepeatOffsets(c, group, size, margin) : new List<PointF> { PointF.Empty };
                    // The card and its members in their drawing order
                    List<PdfItem> unit = group.Concat(new[] { (PdfItem)c }).OrderBy(i => p.Items.IndexOf(i)).ToList();
                    float gap = Math.Max(0f, c.RepeatGapMm);
                    for (int k = 0; k < offsets.Count; k++)
                    {
                        float dx = offsets[k].X, dy = offsets[k].Y;
                        foreach (PdfItem source in unit)
                        {
                            PdfItem copy = source.Clone();
                            copy.RepeatWithCard = false;
                            copy.X = (float)Math.Round(source.X + dx, 2);
                            copy.Y = (float)Math.Round(source.Y + dy, 2);
                            if (repeat) copy.Slot = next + k + 1;   // every copy shows its own record
                            var front = copy as PdfCardItem;
                            if (source != c)
                            {
                                items.Add(copy);
                                continue;
                            }
                            front.Repeat = false;
                            front.ShowBack = PdfCardBack.None;
                            if (repeat) front.StudentId = "";
                            items.Add(front);
                            if (c.Side != PdfCardSide.Front || c.ShowBack == PdfCardBack.None) continue;

                            var back = (PdfCardItem)front.Clone();
                            back.Side = PdfCardSide.Back;
                            if (c.ShowBack == PdfCardBack.Beside)
                            {
                                back.X = (float)Math.Round(front.X + front.Width + gap, 2);
                                items.Add(back);
                            }
                            else
                            {
                                // Turned over on the long edge: left and right change places, a quarter turn goes the other way
                                back.X = (float)Math.Round(size.Width - front.X - front.Width, 2);
                                back.Rotation = (360 - ((c.Rotation % 360) + 360) % 360) % 360;
                                backs.Add(back);
                            }
                        }
                    }
                    if (repeat) next += offsets.Count;
                }
                p.Items = items;
                pages.Add(p);
                if (backs.Count > 0) pages.Add(new PdfDesignPage { Items = backs });
            }
            d.Pages = pages;
            return d;
        }

        /// <summary>
        /// A page after the first: its repeating cards (with their groups) move up to the top margin, so they fill the whole
        /// paper; the objects in the space they move into (page title, subtitle above the cards) are left out.
        /// </summary>
        private static void FillFromTop(PdfDesignPage p, float margin)
        {
            foreach (PdfItem it in p.Items) Layout(it);
            List<PdfCardItem> cards = p.Items.OfType<PdfCardItem>().Where(IsRepeatCard).ToList();
            if (cards.Count == 0) return;
            var moving = new HashSet<PdfItem>(cards);
            float top = float.MaxValue;
            foreach (PdfCardItem c in cards)
            {
                List<PdfItem> members = GroupMembers(c, p.Items);
                moving.UnionWith(members);
                top = Math.Min(top, GroupBounds(c, members).Top);
            }
            float newTop = Math.Max(0f, Math.Min(top, margin));
            float shift = newTop - top;
            if (shift > -0.01f) return;   // already at the top

            // Left out: what lies between the new top and the cards (objects inside the top margin stay)
            p.Items = p.Items.Where(i => moving.Contains(i) || i.Slot > 0 ||
                                         !(i.Y < top - 0.01f && i.Y + i.Height > newTop + 0.01f)).ToList();
            foreach (PdfItem i in moving) i.Y = (float)Math.Round(i.Y + shift, 2);
        }

        /// <param name="sheetStep">Records on one copy of a card sheet (0 = not a sheet): its data tables list only those.</param>
        private static List<List<PdfItem>> ExpandCopy(PdfDesign design, IList<Student> records, PdfFieldContext fields, int sheetStep)
        {
            var copy = new List<List<PdfItem>>();
            foreach (PdfDesignPage p in design.Pages) copy.AddRange(ExpandPage(p, design.PageMm, design.Margin, records, fields, sheetStep));
            return copy;
        }

        /// <summary>Puts the values of <paramref name="fields"/> into the item's text. True when something changed.</summary>
        private static bool FillFields(PdfItem item, PdfFieldContext fields)
        {
            bool changed = false;
            var text = item as PdfTextItem;
            if (text != null)
            {
                string v = fields.Resolve(text.Text);
                changed = v != (text.Text ?? "");
                text.Text = v;
            }
            var table = item as PdfTableItem;
            if (table != null)
                foreach (PdfTableRow row in table.Rows)
                    for (int c = 0; c < row.Cells.Count; c++)
                    {
                        string v = fields.Resolve(row.Cells[c]);
                        if (v != (row.Cells[c] ?? "")) changed = true;
                        row.Cells[c] = v;
                    }
            return changed;
        }

        private static PdfTableRow FilledRow(PdfTableRow row, PdfFieldContext fields)
        {
            return new PdfTableRow
            {
                Cells = row.Cells.Select(fields.Resolve).ToList(), AlignCodes = row.AlignCodes, VAlignCodes = row.VAlignCodes
            };
        }

        /// <summary>One page of the design with its fields filled in: one page, or more when a data table runs over.</summary>
        private static List<List<PdfItem>> ExpandPage(PdfDesignPage page, SizeF size, float margin, IList<Student> records, PdfFieldContext fields,
                                                      int sheetStep)
        {
            // A data table on a card sheet lists the students of the cards on this copy, in the same order ({No} goes on
            // counting across the pages); elsewhere it lists every record
            int rowFrom = 0, rowTo = records.Count;
            if (sheetStep > 0 && records.Count > 0)
            {
                rowFrom = Math.Max(0, Math.Min(records.Count, fields.Index));
                rowTo = Math.Min(records.Count, rowFrom + sheetStep);
            }
            var items = new List<PdfItem>();
            PdfTableItem flow = null;      // the top data table: it continues on new pages
            float flowDesignBottom = 0f;   // its bottom as designed (with one template row)
            PdfFieldContext pageFields = fields;
            foreach (PdfItem source in page.Items)
            {
                // An object in a place of a card sheet reads the record of that place; none left = not printed
                fields = pageFields.ForSlot(source.Slot);
                if (fields == null) continue;
                PdfItem item = source.Clone();
                item.Slot = 0;   // filled in: drawn as it is
                var card = item as PdfCardItem;
                if (card != null)
                {
                    // A card with a student picked shows that student (from this data if there, else the data of Data ▾)
                    string id = (card.StudentId ?? "").Trim();
                    Student pick = id.Length == 0 ? null
                        : records.FirstOrDefault(r => string.Equals((r.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase))
                          ?? CardStudentConverter.Find(id);
                    card.Record = pick ?? fields.Record ?? SampleStudent;
                }
                var table = item as PdfTableItem;
                int template = table == null ? -1 : table.TemplateRow;
                FillFields(item, fields);
                Layout(item);
                if (template >= 0)
                {
                    float designBottom = table.Y + table.Height;
                    var src = (PdfTableItem)source;
                    var rows = new List<PdfTableRow>();
                    for (int r = 0; r < template; r++) rows.Add(FilledRow(src.Rows[r], fields));
                    if (rowTo <= rowFrom) rows.Add(FilledRow(src.Rows[template], fields));
                    for (int i = rowFrom; i < rowTo; i++) rows.Add(FilledRow(src.Rows[template], fields.For(records[i], i + 1)));
                    for (int r = template + 1; r < src.Rows.Count; r++) rows.Add(FilledRow(src.Rows[r], fields));
                    table.Rows = rows;
                    Layout(table);
                    if (flow == null || table.Y < flow.Y)
                    {
                        flow = table;
                        flowDesignBottom = designBottom;
                    }
                }
                items.Add(item);
            }
            if (flow == null) return new List<List<PdfItem>> { items };

            float pageH = size.Height;
            float limit = Math.Min(pageH, Math.Max(pageH - margin, flowDesignBottom));   // the table stops here
            float nextTop = Math.Min(flow.Y, margin);                                        // and goes on from here
            int head = flow.HeaderRow ? 1 : 0;                                               // repeated on every page
            // Objects in the top or bottom margin (page number, running title) stay put and repeat on every new page
            var furniture = margin > 0f
                ? items.Where(i => i != flow && (i.Y >= pageH - margin - 0.01f || i.Y + i.Height <= margin + 0.01f)).ToList()
                : new List<PdfItem>();
            var below = items.Where(i => i != flow && !furniture.Contains(i) && i.Y >= flowDesignBottom - 0.01f).ToList();
            var current = items.Where(i => !below.Contains(i)).ToList();
            int flowIndex = current.IndexOf(flow);
            current.RemoveAt(flowIndex);
            Func<List<PdfItem>> newPage = () => furniture.Select(i => i.Clone()).ToList();

            var pages = new List<List<PdfItem>>();
            float[] heights = flow.RowHeights;
            int next = 0;
            float top = flow.Y, bottom = top;
            bool first = true;
            while (true)
            {
                var rows = new List<PdfTableRow>();
                float y = top;
                if (!first)
                    for (int h = 0; h < head; h++) { rows.Add(flow.Rows[h].Clone()); y += heights[h]; }
                int body = 0;   // rows other than the header: at least one per page, so the list always moves on
                while (next < flow.Rows.Count)
                {
                    if (y + heights[next] > limit + 0.01f && body > 0) break;
                    rows.Add(flow.Rows[next].Clone());
                    y += heights[next];
                    if (next >= head) body++;
                    next++;
                }
                var chunk = (PdfTableItem)flow.Clone();
                chunk.Rows = rows;
                chunk.Y = top;
                Layout(chunk);
                if (first) current.Insert(flowIndex, chunk);
                else current.Add(chunk);
                bottom = chunk.Y + chunk.Height;
                if (next >= flow.Rows.Count) break;
                pages.Add(current);
                current = newPage();
                top = nextTop;
                first = false;
            }

            if (below.Count > 0)
            {
                // What was under the table stays under it; when it no longer fits, it goes to a new page
                float shift = bottom - flowDesignBottom;
                float lowest = below.Max(i => i.Y + i.Height);
                if (shift > 0f && lowest + shift > limit + 0.01f && lowest <= limit + 0.01f)
                {
                    pages.Add(current);
                    current = newPage();
                    shift = nextTop - below.Min(i => i.Y);
                }
                foreach (PdfItem i in below)
                {
                    i.Y += shift;
                    current.Add(i);
                }
            }
            pages.Add(current);
            return pages;
        }

        private static void WriteItem(PdfWriter pdf, PdfItem item, Dictionary<byte[], int> pictures, Dictionary<string, int> cards)
        {
            var card = item as PdfCardItem;
            if (card != null)
            {
                WriteCard(pdf, card, cards);
                return;
            }
            var text = item as PdfTextItem;
            if (text != null)
            {
                if (PdfItem.Visible(text.Fill)) pdf.FillRectangle(text.Bounds, Opaque(text.Fill, Color.White));
                if (!string.IsNullOrWhiteSpace(text.Text)) WriteLayer(pdf, text.Bounds, g => DrawTextLayer(g, text));
                if (PdfItem.Visible(text.Border) && text.BorderPt > 0f) pdf.DrawRectangle(text.Bounds, text.BorderPt, Opaque(text.Border, Ink));
                return;
            }
            var table = item as PdfTableItem;
            if (table != null)
            {
                foreach (KeyValuePair<RectangleF, Color> fill in TableFills(table)) pdf.FillRectangle(fill.Key, fill.Value);
                if (table.Rows.Any(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c))))
                    WriteLayer(pdf, table.Bounds, g => DrawTableText(g, table));
                if (PdfItem.Visible(table.BorderColor) && table.BorderPt > 0f)
                    foreach (RectangleF line in TableLines(table))
                        pdf.DrawLine(line.Left, line.Top, line.Right, line.Bottom, table.BorderPt, Opaque(table.BorderColor, Ink));
                return;
            }
            var image = item as PdfImageItem;
            if (image != null && image.Picture != null)
            {
                int id;
                if (!pictures.TryGetValue(image.Data, out id))
                {
                    Image pic = image.Picture;
                    if (Image.IsAlphaPixelFormat(pic.PixelFormat))
                        using (var bmp = new Bitmap(pic)) id = pdf.AddAlphaImage(bmp);
                    else id = pdf.AddImage(pic);
                    pictures[image.Data] = id;
                }
                pdf.DrawImage(id, image.Bounds);
            }
        }

        /// <summary>Draws <paramref name="draw"/> (in page millimetres) into a transparent picture over <paramref name="box"/>.</summary>
        private static void WriteLayer(PdfWriter pdf, RectangleF box, Action<Graphics> draw)
        {
            // Text can reach a little outside its box (italic overhang, tall Khmer marks)
            box.Inflate(1.5f, 1.5f);
            float dpi = ExportDpi;
            double pixels = box.Width * box.Height * Math.Pow(dpi / 25.4, 2);
            if (pixels > MaxLayerPixels) dpi = (float)(dpi * Math.Sqrt(MaxLayerPixels / pixels));
            float ppm = dpi / 25.4f;
            int w = Math.Max(1, (int)Math.Ceiling(box.Width * ppm)), h = Math.Max(1, (int)Math.Ceiling(box.Height * ppm));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.ScaleTransform(ppm, ppm);
                    g.TranslateTransform(-box.X, -box.Y);
                    draw(g);
                }
                int id = pdf.AddAlphaImage(bmp);
                pdf.DrawImage(id, new RectangleF(box.X, box.Y, w / ppm, h / ppm));
            }
        }
    }
}
