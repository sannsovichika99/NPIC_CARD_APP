using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Look of one cell of a report sheet (<see cref="ReportExcelWriter"/>).</summary>
    public enum ReportCell
    {
        Text = 0, Header = 1, Title = 2, Note = 3, Bold = 4, Number = 5, TotalNumber = 6, Good = 7, Bad = 8,
        Percent = 9, TotalPercent = 10, TotalText = 11
    }

    /// <summary>One worksheet of a report workbook: optional title lines, then a table (header row + rows).</summary>
    public sealed class ReportSheet
    {
        public string Name;                                       // tab name (31 characters at most; Excel's rule)
        public List<string> TitleLines = new List<string>();      // first one big and bold, the others muted
        public List<string> Header = new List<string>();
        public List<double> Widths = new List<double>();          // column widths in characters (missing = 14)
        public List<object[]> Rows = new List<object[]>();        // string, int, double (percent 0…1)
        public List<ReportCell[]> Styles = new List<ReportCell[]>();   // per row; null = Text / Number by value type
        public bool AutoFilter;                                   // filter buttons on the header row

        public void Add(object[] values, ReportCell[] styles = null)
        {
            Rows.Add(values);
            Styles.Add(styles);
        }
    }

    /// <summary>
    /// Writes report workbooks (.xlsx) without Excel installed: inline text, real numbers (so Excel can sum and sort them),
    /// a navy header row frozen at the top. Same look as the Excel template (<see cref="ExcelTemplateWriter"/>).
    /// </summary>
    public static class ReportExcelWriter
    {
        private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string PkgRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

        public static void Write(string path, IList<ReportSheet> sheets)
        {
            if (sheets == null || sheets.Count == 0) throw new ArgumentException("A workbook needs at least one sheet.");
            var names = UniqueNames(sheets);

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var types = new StringBuilder();
                types.Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">")
                     .Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>")
                     .Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>")
                     .Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>")
                     .Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
                for (int i = 0; i < sheets.Count; i++)
                    types.AppendFormat("<Override PartName=\"/xl/worksheets/sheet{0}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>", i + 1);
                types.Append("</Types>");
                Add(zip, "[Content_Types].xml", types.ToString());

                Add(zip, "_rels/.rels",
                    "<Relationships xmlns=\"" + PkgRelNs + "\">" +
                    "<Relationship Id=\"rId1\" Type=\"" + RelNs + "/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>");

                var workbook = new StringBuilder();
                workbook.Append("<workbook xmlns=\"").Append(MainNs).Append("\" xmlns:r=\"").Append(RelNs).Append("\">")
                        .Append("<bookViews><workbookView activeTab=\"0\"/></bookViews><sheets>");
                for (int i = 0; i < sheets.Count; i++)
                    workbook.AppendFormat("<sheet name=\"{0}\" sheetId=\"{1}\" r:id=\"rId{1}\"/>", Escape(names[i]), i + 1);
                workbook.Append("</sheets>");
                bool anyFilter = false;
                for (int i = 0; i < sheets.Count; i++) anyFilter |= sheets[i].AutoFilter && sheets[i].Header.Count > 0;
                if (anyFilter)
                {
                    // Excel expects the hidden _FilterDatabase name for every sheet with filter buttons.
                    workbook.Append("<definedNames>");
                    for (int i = 0; i < sheets.Count; i++)
                    {
                        ReportSheet s = sheets[i];
                        if (!s.AutoFilter || s.Header.Count == 0) continue;
                        workbook.AppendFormat("<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"{0}\" hidden=\"1\">'{1}'!{2}</definedName>",
                            i, Escape(names[i].Replace("'", "''")), AbsoluteRange(s));
                    }
                    workbook.Append("</definedNames>");
                }
                workbook.Append("</workbook>");
                Add(zip, "xl/workbook.xml", workbook.ToString());

                var rels = new StringBuilder();
                rels.Append("<Relationships xmlns=\"").Append(PkgRelNs).Append("\">");
                for (int i = 0; i < sheets.Count; i++)
                    rels.AppendFormat("<Relationship Id=\"rId{0}\" Type=\"{1}/worksheet\" Target=\"worksheets/sheet{0}.xml\"/>", i + 1, RelNs);
                rels.AppendFormat("<Relationship Id=\"rId{0}\" Type=\"{1}/styles\" Target=\"styles.xml\"/>", sheets.Count + 1, RelNs);
                rels.Append("</Relationships>");
                Add(zip, "xl/_rels/workbook.xml.rels", rels.ToString());

                Add(zip, "xl/styles.xml", StylesXml());
                for (int i = 0; i < sheets.Count; i++)
                    Add(zip, "xl/worksheets/sheet" + (i + 1) + ".xml", SheetXml(sheets[i], i == 0));
            }
        }

        // cellXfs order = the ReportCell values.
        private static string StylesXml()
        {
            // Navy = the accent colour of the card and the Excel template (46, 49, 146).
            return "<styleSheet xmlns=\"" + MainNs + "\">" +
                   "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"0.0%\"/></numFmts>" +
                   "<fonts count=\"7\">" +
                   "<font><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +                                       // 0 normal
                   "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +           // 1 header
                   "<font><b/><sz val=\"14\"/><color rgb=\"FF2E3192\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +           // 2 title
                   "<font><sz val=\"10\"/><color rgb=\"FF686B82\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +              // 3 note
                   "<font><b/><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +                                     // 4 bold
                   "<font><b/><sz val=\"11\"/><color rgb=\"FF22A064\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +           // 5 good
                   "<font><b/><sz val=\"11\"/><color rgb=\"FFD63048\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +           // 6 bad
                   "</fonts>" +
                   "<fills count=\"4\">" +
                   "<fill><patternFill patternType=\"none\"/></fill>" +
                   "<fill><patternFill patternType=\"gray125\"/></fill>" +
                   "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF2E3192\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
                   "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFEEEEF8\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
                   "</fills>" +
                   "<borders count=\"2\">" +
                   "<border><left/><right/><top/><bottom/><diagonal/></border>" +
                   "<border><left/><right/><top style=\"thin\"><color rgb=\"FF2E3192\"/></top><bottom/><diagonal/></border>" +
                   "</borders>" +
                   "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                   "<cellXfs count=\"12\">" +
                   "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                                   // 0 text
                   "<xf numFmtId=\"49\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyAlignment=\"1\"><alignment vertical=\"center\"/></xf>" +   // 1 header
                   "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +                                             // 2 title
                   "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +                                             // 3 note
                   "<xf numFmtId=\"0\" fontId=\"4\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +                                             // 4 bold
                   "<xf numFmtId=\"3\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                                     // 5 number #,##0
                   "<xf numFmtId=\"3\" fontId=\"4\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +   // 6 total number
                   "<xf numFmtId=\"49\" fontId=\"5\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>" +                    // 7 good
                   "<xf numFmtId=\"49\" fontId=\"6\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>" +                    // 8 bad
                   "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +                                   // 9 percent
                   "<xf numFmtId=\"164\" fontId=\"4\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" + // 10 total percent
                   "<xf numFmtId=\"49\" fontId=\"4\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +  // 11 total text
                   "</cellXfs>" +
                   "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                   "</styleSheet>";
        }

        private static int HeaderRow(ReportSheet s)
        {
            return s.TitleLines.Count == 0 ? 1 : s.TitleLines.Count + 2;   // a blank row between the title and the table
        }

        private static int ColumnCount(ReportSheet s)
        {
            int n = s.Header.Count;
            foreach (object[] r in s.Rows) n = Math.Max(n, r == null ? 0 : r.Length);
            return Math.Max(n, 1);
        }

        private static string AbsoluteRange(ReportSheet s)
        {
            int top = HeaderRow(s), bottom = top + Math.Max(s.Rows.Count, 1);
            return "$A$" + top + ":$" + ColumnLetter(ColumnCount(s) - 1) + "$" + bottom;
        }

        private static string SheetXml(ReportSheet s, bool selected)
        {
            int headerRow = HeaderRow(s);
            int columns = ColumnCount(s);
            var sb = new StringBuilder();
            sb.Append("<worksheet xmlns=\"").Append(MainNs).Append("\" xmlns:r=\"").Append(RelNs).Append("\">");
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"").Append(selected ? " tabSelected=\"1\"" : "").Append(">");
            if (s.Header.Count > 0)
                sb.AppendFormat("<pane ySplit=\"{0}\" topLeftCell=\"A{1}\" activePane=\"bottomLeft\" state=\"frozen\"/>" +
                                "<selection pane=\"bottomLeft\" activeCell=\"A{1}\" sqref=\"A{1}\"/>", headerRow, headerRow + 1);
            sb.Append("</sheetView></sheetViews>");
            sb.Append("<sheetFormatPr defaultRowHeight=\"15\"/>");

            sb.Append("<cols>");
            for (int c = 0; c < columns; c++)
            {
                double w = c < s.Widths.Count && s.Widths[c] > 0 ? s.Widths[c] : 14;
                sb.AppendFormat("<col min=\"{0}\" max=\"{0}\" width=\"{1}\" customWidth=\"1\"/>",
                    c + 1, w.ToString(CultureInfo.InvariantCulture));
            }
            sb.Append("</cols>");

            sb.Append("<sheetData>");
            for (int i = 0; i < s.TitleLines.Count; i++)
            {
                int r = i + 1;
                sb.AppendFormat("<row r=\"{0}\"{1}>", r, i == 0 ? " ht=\"22\" customHeight=\"1\"" : "");
                TextCell(sb, "A" + r, s.TitleLines[i], i == 0 ? ReportCell.Title : ReportCell.Note);
                sb.Append("</row>");
            }
            if (s.Header.Count > 0)
            {
                sb.AppendFormat("<row r=\"{0}\" ht=\"22\" customHeight=\"1\">", headerRow);
                for (int c = 0; c < s.Header.Count; c++)
                    TextCell(sb, ColumnLetter(c) + headerRow, s.Header[c], ReportCell.Header);
                sb.Append("</row>");
            }
            for (int i = 0; i < s.Rows.Count; i++)
            {
                int r = headerRow + 1 + i;
                object[] values = s.Rows[i] ?? new object[0];
                ReportCell[] styles = s.Styles[i];
                sb.AppendFormat("<row r=\"{0}\">", r);
                for (int c = 0; c < values.Length; c++)
                {
                    object v = values[c];
                    if (v == null) continue;
                    string cellRef = ColumnLetter(c) + r;
                    ReportCell? style = styles != null && c < styles.Length ? styles[c] : (ReportCell?)null;
                    if (v is int || v is long || v is double || v is float || v is decimal)
                    {
                        double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                        sb.Append("<c r=\"").Append(cellRef).Append("\" s=\"").Append((int)(style ?? ReportCell.Number)).Append("\"><v>")
                          .Append(d.ToString("R", CultureInfo.InvariantCulture)).Append("</v></c>");
                    }
                    else TextCell(sb, cellRef, Convert.ToString(v, CultureInfo.InvariantCulture), style ?? ReportCell.Text);
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (s.AutoFilter && s.Header.Count > 0)
                sb.Append("<autoFilter ref=\"").Append(AbsoluteRange(s).Replace("$", "")).Append("\"/>");
            sb.Append("<pageMargins left=\"0.5\" right=\"0.5\" top=\"0.75\" bottom=\"0.75\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("<pageSetup orientation=\"landscape\" fitToHeight=\"0\"/>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        private static void TextCell(StringBuilder sb, string cellRef, string text, ReportCell style)
        {
            sb.Append("<c r=\"").Append(cellRef).Append("\" s=\"").Append((int)style).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
              .Append(Escape(Clean(text))).Append("</t></is></c>");
        }

        /// <summary>Sheet names Excel accepts: no : \ / ? * [ ], at most 31 characters, not blank, each one different.</summary>
        private static List<string> UniqueNames(IList<ReportSheet> sheets)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = new List<string>();
            foreach (ReportSheet s in sheets)
            {
                var sb = new StringBuilder();
                foreach (char ch in (s.Name ?? "").Trim())
                    sb.Append(":\\/?*[]".IndexOf(ch) >= 0 ? '-' : ch);
                string name = sb.ToString().Trim('\'');
                if (name.Length == 0) name = "Sheet";
                if (name.Length > 31) name = name.Substring(0, 31);
                string unique = name;
                for (int n = 2; !used.Add(unique); n++)
                {
                    string suffix = " (" + n + ")";
                    unique = (name.Length + suffix.Length > 31 ? name.Substring(0, 31 - suffix.Length) : name) + suffix;
                }
                names.Add(unique);
            }
            return names;
        }

        /// <summary>Characters XML 1.0 cannot hold (control codes a pasted cell may carry) are dropped.</summary>
        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (char ch in text)
                if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20 && ch != 0xFFFE && ch != 0xFFFF) sb.Append(ch);
            return sb.ToString();
        }

        private static void Add(ZipArchive zip, string name, string xml)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name);
            using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n");
                w.Write(xml);
            }
        }

        private static string ColumnLetter(int index)   // 0 → A, 25 → Z, 26 → AA
        {
            string s = "";
            for (int n = index + 1; n > 0; n = (n - 1) / 26)
                s = (char)('A' + (n - 1) % 26) + s;
            return s;
        }

        private static string Escape(string text)
        {
            return SecurityElement.Escape(text);
        }
    }
}
