using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Where the back of each card goes on a card sheet.</summary>
    public enum SheetBackPlacement
    {
        /// <summary>Front and back side by side.</summary>
        Beside,

        /// <summary>Back under the front.</summary>
        Below,

        /// <summary>A page of fronts, then a page of backs at the mirrored places (double-sided printing).</summary>
        Duplex
    }

    /// <summary>
    /// Sheet Design of the "Card sheet" layout (Preview &amp; PDF → Card sheet → Page Design…): paper, margins, how the
    /// cards are arranged, cut marks and the texts printed on the sheet. Saved in settings.xml; the defaults give the
    /// standard sheet: A4 portrait, front and back side by side with a caption, a title and the page number.
    /// Placeholders: [design] [total] [size] [date] [page] [pages] in the page texts,
    /// [id] [name] [name kh] [name en] [no] in the captions.
    /// </summary>
    public class SheetPageDesign
    {
        public const string DefaultTitle = "Student ID cards — [design]";
        public const string DefaultSubtitle = "[total] student(s)  ·  card [size]  ·  print at 100%  ·  [date]";
        public const string DefaultFooter = "Page [page] of [pages]";
        public const string DefaultCaption = "[id]  ·  [name]";
        public const string DefaultBackCaption = "Back";

        public static readonly string[] PaperNames = { "A4", "A3", "A5", "Letter", "Legal" };

        public const float MaxMarginMm = 50f, MaxGapMm = 40f, MinTextPt = 5f, MaxTextPt = 24f, MaxMarkMm = 10f;
        public const int MaxGrid = 20;

        /// <summary>"builtin:…" for the designs that come with the app, "my:…" for saved ones (see <see cref="SheetDesigns"/>).</summary>
        [XmlAttribute]
        public string Id { get; set; }

        public string Name { get; set; }

        [XmlIgnore]
        public bool BuiltIn { get { return (Id ?? "").StartsWith(SheetDesigns.BuiltInPrefix, StringComparison.Ordinal); } }

        [XmlIgnore]
        public string DisplayName { get { return BuiltIn ? Lang.T(Name) : (Name ?? ""); } }

        public string Paper { get; set; }
        public bool Landscape { get; set; }

        /// <summary>Margins in millimetres.</summary>
        public float MarginTop { get; set; }
        public float MarginLeft { get; set; }
        public float MarginRight { get; set; }
        public float MarginBottom { get; set; }

        /// <summary>Space between the cards across and down (mm).</summary>
        public float GapX { get; set; }
        public float GapY { get; set; }

        /// <summary>Space between a card's front and its back (mm), side by side or one under the other.</summary>
        public float PairGap { get; set; }

        /// <summary>Cards (or front + back pairs) across and down the page: 0 = as many as fit.</summary>
        public int Columns { get; set; }
        public int Rows { get; set; }

        public SheetBackPlacement Backs { get; set; }

        /// <summary>Double-sided: the back pages are mirrored top ↔ bottom (flip on short edge), not left ↔ right.</summary>
        public bool DuplexFlipVertical { get; set; }

        /// <summary>Centre the cards between the heading and the footer, not at the top.</summary>
        public bool CenterVertically { get; set; }

        /// <summary>Cut marks: length and distance from the card (mm).</summary>
        public float MarkLength { get; set; }
        public float MarkOffset { get; set; }

        /// <summary>Texts of the page (empty = not printed; no room is kept for them).</summary>
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Footer { get; set; }

        /// <summary>Text above each front and above each back (empty = no caption).</summary>
        public string Caption { get; set; }
        public string BackCaption { get; set; }

        /// <summary>Sizes in points: title, subtitle and footer, captions.</summary>
        public float TitleSize { get; set; }
        public float TextSize { get; set; }
        public float CaptionSize { get; set; }

        public SheetPageDesign()
        {
            Id = SheetDesigns.DefaultId;
            Name = "Standard sheet (A4)";
            Paper = "A4";
            MarginTop = 10f;
            MarginBottom = 10f;
            MarginLeft = MarginRight = 12f;
            GapX = 8f;
            GapY = 6f;
            PairGap = 6f;
            Backs = SheetBackPlacement.Beside;
            MarkLength = 2.2f;
            MarkOffset = 0.8f;
            Title = DefaultTitle;
            Subtitle = DefaultSubtitle;
            Footer = DefaultFooter;
            Caption = DefaultCaption;
            BackCaption = DefaultBackCaption;
            TitleSize = 11f;
            TextSize = 8f;
            CaptionSize = 7f;
        }

        public SheetPageDesign Clone()
        {
            return (SheetPageDesign)MemberwiseClone();
        }

        // ===================== Resolved values (out-of-range or missing values fall back to the defaults) =====================

        [XmlIgnore]
        public SizeF PageMm
        {
            get
            {
                SizeF size;
                switch ((Paper ?? "").Trim().ToUpperInvariant())
                {
                    case "A3": size = new SizeF(297f, 420f); break;
                    case "A5": size = new SizeF(148f, 210f); break;
                    case "LETTER": size = new SizeF(215.9f, 279.4f); break;
                    case "LEGAL": size = new SizeF(215.9f, 355.6f); break;
                    default: size = new SizeF(210f, 297f); break;
                }
                return Landscape ? new SizeF(size.Height, size.Width) : size;
            }
        }

        [XmlIgnore]
        public string PaperName
        {
            get
            {
                string p = PaperNames.FirstOrDefault(n => string.Equals(n, (Paper ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                return p ?? "A4";
            }
        }

        /// <summary>Margins in millimetres: left, top, right, bottom.</summary>
        [XmlIgnore]
        public float[] MarginsMm
        {
            get
            {
                return new[] { MarginLeft, MarginTop, MarginRight, MarginBottom }
                    .Select(v => Clamp(v, 0f, MaxMarginMm, 10f)).ToArray();
            }
        }

        [XmlIgnore] public float GapXMm { get { return Clamp(GapX, 0f, MaxGapMm, 8f); } }
        [XmlIgnore] public float GapYMm { get { return Clamp(GapY, 0f, MaxGapMm, 6f); } }
        [XmlIgnore] public float PairGapMm { get { return Clamp(PairGap, 0f, MaxGapMm, 6f); } }
        [XmlIgnore] public float MarkLengthMm { get { return Clamp(MarkLength, 0.5f, MaxMarkMm, 2.2f); } }
        [XmlIgnore] public float MarkOffsetMm { get { return Clamp(MarkOffset, 0f, MaxMarkMm, 0.8f); } }
        [XmlIgnore] public float TitlePt { get { return Clamp(TitleSize, MinTextPt, MaxTextPt, 11f); } }
        [XmlIgnore] public float TextPt { get { return Clamp(TextSize, MinTextPt, MaxTextPt, 8f); } }
        [XmlIgnore] public float CaptionPt { get { return Clamp(CaptionSize, MinTextPt, MaxTextPt, 7f); } }
        [XmlIgnore] public int ColumnCount { get { return Columns < 0 || Columns > MaxGrid ? 0 : Columns; } }
        [XmlIgnore] public int RowCount { get { return Rows < 0 || Rows > MaxGrid ? 0 : Rows; } }

        /// <summary>The texts as printed: the built-in designs' texts are in the app's language.</summary>
        [XmlIgnore] public string TitleText { get { return Shown(Title); } }
        [XmlIgnore] public string SubtitleText { get { return Shown(Subtitle); } }
        [XmlIgnore] public string FooterText { get { return Shown(Footer); } }
        [XmlIgnore] public string CaptionText { get { return Shown(Caption); } }
        [XmlIgnore] public string BackCaptionText { get { return Shown(BackCaption); } }

        /// <summary>Room is kept above the cards for a caption.</summary>
        [XmlIgnore]
        public bool HasCaptions { get { return CaptionText.Trim().Length > 0 || BackCaptionText.Trim().Length > 0; } }

        private string Shown(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return BuiltIn ? Lang.T(text) : text;
        }

        /// <summary>The texts in the app's language, for a copy of a built-in design that the user will edit.</summary>
        internal void TranslateTexts()
        {
            Title = TitleText;
            Subtitle = SubtitleText;
            Footer = FooterText;
            Caption = CaptionText;
            BackCaption = BackCaptionText;
        }

        private static readonly Regex Placeholder = new Regex(@"\[([^\[\]]{1,20})\]", RegexOptions.Compiled);

        /// <summary>
        /// Puts the values in place of the placeholders. <paramref name="value"/> gets the lower-case key ("name kh") and
        /// returns null for an unknown one, which then stays as typed.
        /// </summary>
        public static string Fill(string text, Func<string, string> value)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Placeholder.Replace(text, m => value(m.Groups[1].Value.Trim().ToLowerInvariant()) ?? m.Value);
        }

        /// <summary>A caption for a student: placeholders filled, separators left over by empty fields removed.</summary>
        public static string FillCaption(string text, Student s, int index)
        {
            string nameEn = (s.NameEn ?? "").Trim(), nameKh = (s.NameKh ?? "").Trim();
            string filled = Fill(text, key =>
            {
                switch (key)
                {
                    case "id": return (s.StudentId ?? "").Trim();
                    case "name": return nameEn.Length > 0 ? nameEn : nameKh;
                    case "name en": return nameEn;
                    case "name kh": return nameKh;
                    case "no": return (index + 1).ToString(CultureInfo.InvariantCulture);
                    default: return null;
                }
            });
            return filled.Trim(' ', '·', '-', '|', ',', '/');
        }

        private static float Clamp(float v, float min, float max, float fallback)
        {
            if (float.IsNaN(v) || v < min || v > max) return fallback;
            return v;
        }
    }

    /// <summary>
    /// The Card sheet designs: built-in designs that come with the app (copied to change them) and "My designs" saved in
    /// settings.xml (<see cref="AppSettings.SheetDesigns"/>). The one in use is <see cref="AppSettings.SheetDesignId"/>.
    /// </summary>
    public static class SheetDesigns
    {
        public const string BuiltInPrefix = "builtin:", MyPrefix = "my:";
        public const string DefaultId = BuiltInPrefix + "sheet";

        /// <summary>The designs that come with the app (new copies each call).</summary>
        public static List<SheetPageDesign> BuiltIns()
        {
            var standard = new SheetPageDesign();

            SheetPageDesign stacked = standard.Clone();
            stacked.Id = BuiltInPrefix + "stacked";
            stacked.Name = "Back under front (A4)";
            stacked.Backs = SheetBackPlacement.Below;
            stacked.PairGap = 3f;

            SheetPageDesign duplex = standard.Clone();
            duplex.Id = BuiltInPrefix + "duplex";
            duplex.Name = "Double-sided printing (A4)";
            duplex.Backs = SheetBackPlacement.Duplex;

            SheetPageDesign gang = standard.Clone();
            gang.Id = BuiltInPrefix + "gang";
            gang.Name = "Most cards per A4, no text (double-sided)";
            gang.Backs = SheetBackPlacement.Duplex;
            gang.MarginTop = gang.MarginBottom = gang.MarginLeft = gang.MarginRight = 7f;
            gang.GapX = gang.GapY = 2f;
            gang.Title = gang.Subtitle = gang.Footer = gang.Caption = gang.BackCaption = "";
            gang.CenterVertically = true;

            SheetPageDesign letter = standard.Clone();
            letter.Id = BuiltInPrefix + "letter";
            letter.Name = "Standard sheet (Letter)";
            letter.Paper = "Letter";

            return new List<SheetPageDesign> { standard, stacked, duplex, gang, letter };
        }

        public static List<SheetPageDesign> All(AppSettings settings)
        {
            return BuiltIns().Concat(Mine(settings)).ToList();
        }

        /// <summary>My designs (never null; designs without an id get one).</summary>
        public static List<SheetPageDesign> Mine(AppSettings settings)
        {
            if (settings.SheetDesigns == null) settings.SheetDesigns = new List<SheetPageDesign>();
            settings.SheetDesigns.RemoveAll(d => d == null);
            foreach (SheetPageDesign d in settings.SheetDesigns)
                if (string.IsNullOrEmpty(d.Id) || d.BuiltIn) d.Id = NewId();
            return settings.SheetDesigns;
        }

        /// <summary>The design in use, or the standard sheet when it is gone.</summary>
        public static SheetPageDesign Current(AppSettings settings)
        {
            return Find(settings, settings.SheetDesignId) ?? BuiltIns()[0];
        }

        public static SheetPageDesign Find(AppSettings settings, string id)
        {
            return All(settings).FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.Ordinal));
        }

        /// <summary>A copy of <paramref name="source"/> ready to save as a new design ("… (copy)", new id, texts in the app's language).</summary>
        public static SheetPageDesign CopyOf(AppSettings settings, SheetPageDesign source)
        {
            SheetPageDesign copy = source.Clone();
            copy.TranslateTexts();
            copy.Id = NewId();
            copy.Name = UniqueName(settings, source.DisplayName + " " + Lang.T("(copy)"), null);
            return copy;
        }

        /// <summary>Adds a new design or replaces the saved one with the same id, and makes it the design in use.</summary>
        public static void Save(AppSettings settings, SheetPageDesign design)
        {
            if (design.BuiltIn) throw new InvalidOperationException("Built-in designs cannot be changed.");
            List<SheetPageDesign> mine = Mine(settings);
            int at = mine.FindIndex(d => d.Id == design.Id);
            if (at >= 0) mine[at] = design;
            else mine.Add(design);
            settings.SheetDesignId = design.Id;
        }

        public static void Delete(AppSettings settings, string id)
        {
            Mine(settings).RemoveAll(d => d.Id == id);
            if (settings.SheetDesignId == id) settings.SheetDesignId = DefaultId;
        }

        public static string UniqueName(AppSettings settings, string wanted, string exceptId)
        {
            wanted = string.IsNullOrWhiteSpace(wanted) ? Lang.T("My design") : wanted.Trim();
            var taken = new HashSet<string>(All(settings).Where(d => d.Id != exceptId).Select(d => d.DisplayName),
                StringComparer.CurrentCultureIgnoreCase);
            string name = wanted;
            for (int i = 2; taken.Contains(name); i++) name = wanted + " " + i.ToString(CultureInfo.InvariantCulture);
            return name;
        }

        private static string NewId()
        {
            return MyPrefix + Guid.NewGuid().ToString("N").Substring(0, 12);
        }
    }
}
