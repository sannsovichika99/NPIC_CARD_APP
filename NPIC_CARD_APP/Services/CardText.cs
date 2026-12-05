using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;
using System.Xml.Serialization;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Texts that are the same for every card in a batch. Edited with "Card Text..." (PropertyGrid).</summary>
    public class CardText
    {
        [Category("1. Front"), DisplayName("Issue line 1"),
         Description("Issue date in the lunar calendar. Tokens, filled from each student's start_date (today's date if it is empty): " +
                     "{lunar_date} = ថ្ងៃចន្ទ ១រោច ខែមិគសិរ ឆ្នាំរោង ឆស័ក ព.ស ២៥៦៨, {start_date} = ថ្ងៃទី៣០ ខែធ្នូ ឆ្នាំ២០២៥.")]
        public string IssueLine1 { get; set; }

        [Category("1. Front"), DisplayName("Issue line 2"),
         Description("Place and issue date. Tokens, filled from each student's start_date (today's date if it is empty): " +
                     "{start_date} = ថ្ងៃទី៣០ ខែធ្នូ ឆ្នាំ២០២៥, {lunar_date} = ថ្ងៃចន្ទ ១រោច ខែមិគសិរ ឆ្នាំរោង ឆស័ក ព.ស ២៥៦៨.")]
        public string IssueLine2 { get; set; }

        public const string DefaultIssueLine1 = "ថ្ងៃចេញប័ណ្ណ " + LunarDateToken;
        public const string DefaultIssueLine2 = "រាជធានីភ្នំពេញ " + StartDateToken;
        public const string LunarDateToken = "{lunar_date}";
        public const string StartDateToken = "{start_date}";

        /// <summary>Issue line 1 for a student: the tokens filled from the student's start_date.</summary>
        public string IssueLine1For(Student s)
        {
            return FillIssueDate(IssueLine1, s);
        }

        /// <summary>Issue line 2 for a student: the tokens filled from the student's start_date.</summary>
        public string IssueLine2For(Student s)
        {
            return FillIssueDate(IssueLine2, s);
        }

        /// <summary>
        /// Replaces {lunar_date} and {start_date} with the student's start_date (Khmer lunar / solar date).
        /// No student, or no valid start_date: today's date, the day the card is printed.
        /// </summary>
        public static string FillIssueDate(string template, Student s)
        {
            if (string.IsNullOrEmpty(template) || template.IndexOf('{') < 0) return template ?? "";
            DateTime date;
            if (s == null || !KhmerText.TryParseDate(s.StartDate, out date)) date = DateTime.Today;
            return template.Replace(LunarDateToken, KhmerLunar.Format(date))
                           .Replace(StartDateToken, KhmerText.LongDate(date));
        }

        /// <summary>
        /// Settings saved when the issue lines were fixed text ("ថ្ងៃចេញប័ណ្ណ ថ្ងៃចន្ទ …" / "រាជធានីភ្នំពេញ ថ្ងៃទី…"):
        /// they become the templates that take the date from start_date. Lines that already use a token are kept.
        /// </summary>
        public void MigrateIssueLines()
        {
            if (IsFixedDateLine(IssueLine1, "ថ្ងៃចេញប័ណ្ណ")) IssueLine1 = DefaultIssueLine1;
            if (IsFixedDateLine(IssueLine2, "រាជធានីភ្នំពេញ")) IssueLine2 = DefaultIssueLine2;
        }

        private static bool IsFixedDateLine(string line, string prefix)
        {
            return line != null && line.IndexOf('{') < 0 && line.Trim().StartsWith(prefix, StringComparison.Ordinal);
        }

        [Category("1. Front"), DisplayName("Director title")]
        public string DirectorTitle { get; set; }

        [Category("1. Front"), DisplayName("Director name")]
        public string DirectorName { get; set; }

        [Category("1. Front"), DisplayName("Director signature"),
         Description("Signature image printed over the stamp; its white background is removed automatically. " +
                     "Default: Assets\\director_signature.png. Click … to choose another PNG/JPG — it is copied into the app's settings folder. " +
                     "Clear the text to print no signature."),
         Editor(typeof(SignatureFileEditor), typeof(UITypeEditor))]
        public string SignaturePath { get; set; }

        /// <summary>Default <see cref="SignaturePath"/>, relative to the app folder so it survives moving the app.</summary>
        public const string DefaultSignaturePath = @"Assets\director_signature.png";

        /// <summary>Full path of <see cref="SignaturePath"/> (a relative path is read from the app folder); "" = no signature.</summary>
        [Browsable(false), XmlIgnore]
        public string SignatureFile
        {
            get { return ResolveAppPath(SignaturePath); }
        }

        [Category("1. Front"), DisplayName("QR template"),
         Description("Text in each student's QR code. Tokens: {StudentId} {NameEn} {NameKh}.")]
        public string QrTemplate { get; set; }

        [Category("2. Back"), DisplayName("Address")]
        public string AddressKh { get; set; }

        [Category("2. Back"), DisplayName("Email")]
        public string Email { get; set; }

        [Category("2. Back"), DisplayName("Website")]
        public string Website { get; set; }

        [Category("2. Back"), DisplayName("QR source"),
         Description("Image = print Assets\\qrcode_for_back_card.png as it is.  Generate = build the QR code from 'QR text' below.")]
        public BackQrSource BackQrSource { get; set; }

        [Category("2. Back"), DisplayName("QR text"),
         Description("Link or text put in the back QR code when 'QR source' is Generate (same on every card). " +
                     "Leave empty to use the Website. Keep it short (a link of up to ~60 characters): the QR is only 11 mm wide.")]
        public string BackQrText { get; set; }

        [Category("2. Back"), DisplayName("QR logo"),
         Description("Optional logo in the centre of the generated back QR (only when 'QR source' is Generate). " +
                     "Default: Assets\\npic_png.png (the NPIC logo). Click … to upload another PNG/JPG — it is copied into the app's settings folder. " +
                     "Clear the text to remove the logo."),
         Editor(typeof(QrLogoFileEditor), typeof(UITypeEditor))]
        public string BackQrLogoPath { get; set; }

        /// <summary>Default <see cref="BackQrLogoPath"/>: the NPIC logo, relative to the app folder so it survives moving the app.</summary>
        public const string DefaultBackQrLogoPath = @"Assets\npic_png.png";

        /// <summary>Full path of <see cref="BackQrLogoPath"/> (a relative path is read from the app folder); "" = no logo.</summary>
        [Browsable(false), XmlIgnore]
        public string BackQrLogoFile
        {
            get { return ResolveAppPath(BackQrLogoPath); }
        }

        /// <summary>Makes a path saved relative to the app folder (e.g. Assets\npic_png.png) absolute.</summary>
        public static string ResolveAppPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                return Path.IsPathRooted(path) ? path : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path.Trim());
            }
            catch (ArgumentException)
            {
                return path;   // invalid characters: the file is simply not found
            }
        }

        [Category("2. Back"), DisplayName("QR logo size (%)"),
         Description("Logo width as a percentage of the QR width (10–30). Bigger is easier to see but harder to scan; 20–25 is safe.")]
        public int BackQrLogoPercent { get; set; }

        [Category("2. Back"), DisplayName("Ornament (Tacteing)"),
         Description("Characters typed in the Tacteing font for the ornament under ជាតិ សាសនា ព្រះមហាក្សត្រ. Change it if the shape is not the one you want.")]
        public string OrnamentText { get; set; }

        public CardText()
        {
            IssueLine1 = DefaultIssueLine1;
            IssueLine2 = DefaultIssueLine2;
            DirectorTitle = "នាយកវិទ្យាស្ថាន";
            DirectorName = "តាន់ កុសល";
            SignaturePath = DefaultSignaturePath;
            QrTemplate = "{StudentId}";
            AddressKh = "ភូមិព្រៃពពេល សង្កាត់សំរោងក្រោម ខណ្ឌពោធិ៍សែនជ័យ រាជធានីភ្នំពេញ";
            Email = "info@npic.edu.kh";
            Website = "www.npic.edu.kh";
            OrnamentText = "3";
            BackQrSource = BackQrSource.Generate;
            BackQrText = "https://heylink.me/npic.card/";
            BackQrLogoPath = DefaultBackQrLogoPath;
            BackQrLogoPercent = 22;
        }
    }

    /// <summary>Where the QR code on the back of the card comes from.</summary>
    public enum BackQrSource
    {
        /// <summary>The fixed picture Assets\qrcode_for_back_card.png.</summary>
        Image,
        /// <summary>Generated from <see cref="CardText.BackQrText"/>.</summary>
        Generate
    }
}
