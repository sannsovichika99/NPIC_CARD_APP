using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Reads students from an Excel workbook (.xlsx / .xlsm) without needing Excel or any extra library:
    /// an .xlsx file is a zip of XML parts, read here with System.IO.Compression + XmlReader.
    /// Uses the first visible worksheet whose header row has an 'NPIC-ID' column. The columns are the
    /// same as for CSV import. Real Excel date cells in dob / start_date / end_date become dd-MMM-yyyy.
    /// </summary>
    public static class ExcelStudentLoader
    {
        private const string RelNs = "/relationships";
        private static readonly string[] DateColumns = StudentColumns.Dates;

        public static bool IsExcelFile(string path)
        {
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            return ext == ".xlsx" || ext == ".xlsm" || ext == ".xls";
        }

        /// <summary><paramref name="requireStudentId"/> false: any sheet is read (PDF Designer data), every column kept.</summary>
        public static List<Student> Load(string path, bool requireStudentId = true)
        {
            return CsvStudentLoader.FromRows(ReadTable(path).Rows, "The first row of the Excel sheet", requireStudentId);
        }

        /// <summary>
        /// The sheet <see cref="Load"/> reads, as text: the first visible worksheet whose header row has an 'NPIC-ID' column,
        /// else the first one. Date cells of dob / start_date / end_date are already dd-MMM-yyyy. Used by Load and by the
        /// Excel Files page, so the page checks exactly what Load Students would read.
        /// </summary>
        /// <exception cref="InvalidDataException">An old .xls file, not a valid workbook (or password-protected), or no worksheets.</exception>
        public static ExcelTable ReadTable(string path)
        {
            if (string.Equals(Path.GetExtension(path), ".xls", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(
                    "Old Excel 97-2003 (.xls) files are not supported.\n\n" +
                    "Open the file in Excel, choose File > Save As > \"Excel Workbook (*.xlsx)\", then import the new file.");

            // FileShare.ReadWrite: the workbook can still be imported while it is open in Excel.
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (ZipArchive zip = OpenZip(fs))
            {
                string sheetPath;
                return ReadTable(zip, out sheetPath);
            }
        }

        /// <summary>
        /// <see cref="ReadTable(string)"/> on an open workbook; <paramref name="sheetPath"/> = the zip path of the worksheet
        /// part that was read (for <see cref="ExcelStudentWriter"/>, which adds rows to that same sheet).
        /// </summary>
        internal static ExcelTable ReadTable(ZipArchive zip, out string sheetPath)
        {
            string workbookPath = FindWorkbookPath(zip);
            Dictionary<string, Rel> rels = ReadRels(zip, workbookPath);

            bool date1904;
            List<SheetRef> sheets = ReadSheetRefs(zip, workbookPath, rels, out date1904);
            if (sheets.Count == 0)
                throw new InvalidDataException("The workbook has no worksheets.");

            Rel sharedRel = rels.Values.FirstOrDefault(x => x.Type.EndsWith("/sharedStrings", StringComparison.OrdinalIgnoreCase));
            List<string> shared = sharedRel != null ? ReadSharedStrings(zip, sharedRel.Target) : new List<string>();

            List<List<string>> chosen = null;
            string chosenName = null;
            sheetPath = null;
            foreach (SheetRef sheet in sheets)
            {
                List<List<string>> rows = ReadSheet(zip, sheet.Path, shared);
                if (chosen == null) { chosen = rows; chosenName = sheet.Name; sheetPath = sheet.Path; }   // fallback: first sheet (gives a clear header error)
                if (HeaderIndex(rows, StudentColumns.StudentId) >= 0) { chosen = rows; chosenName = sheet.Name; sheetPath = sheet.Path; break; }
            }

            ConvertDateSerials(chosen, date1904);
            return new ExcelTable(chosen, chosenName, sheets.Select(x => x.Name).ToList());
        }

        /// <summary>Zip paths of the Excel tables (Insert › Table) on the worksheet part <paramref name="sheetPath"/>.</summary>
        internal static List<string> TableParts(ZipArchive zip, string sheetPath)
        {
            return ReadRels(zip, sheetPath).Values
                .Where(x => x.Type.EndsWith("/table", StringComparison.OrdinalIgnoreCase) && Entry(zip, x.Target) != null)
                .Select(x => x.Target).ToList();
        }

        /// <summary>Zip path of the workbook part (xl/workbook.xml in files Excel writes).</summary>
        internal static string WorkbookPart(ZipArchive zip)
        {
            return FindWorkbookPath(zip);
        }

        /// <summary>The part at <paramref name="path"/> (zip paths are matched without regard to case), or null.</summary>
        internal static ZipArchiveEntry FindEntry(ZipArchive zip, string path)
        {
            return Entry(zip, path);
        }

        // ===================== Workbook structure =====================
        private sealed class Rel
        {
            public string Type;
            public string Target;   // resolved, zip-relative path
        }

        private sealed class SheetRef
        {
            public string Name;   // tab name, as Excel shows it
            public string Path;   // zip-relative path of the worksheet part
        }

        private static ZipArchive OpenZip(Stream stream)
        {
            try
            {
                return new ZipArchive(stream, ZipArchiveMode.Read);
            }
            catch (InvalidDataException)
            {
                throw new InvalidDataException(
                    "This file is not a valid .xlsx workbook.\n\n" +
                    "If it is password-protected, remove the password in Excel first; if it is an old .xls file, " +
                    "save it as \"Excel Workbook (*.xlsx)\".");
            }
        }

        private static string FindWorkbookPath(ZipArchive zip)
        {
            Rel doc = ReadRels(zip, "").Values
                .FirstOrDefault(x => x.Type.EndsWith("/officeDocument", StringComparison.OrdinalIgnoreCase));
            string path = doc != null ? doc.Target : "xl/workbook.xml";
            if (Entry(zip, path) == null)
                throw new InvalidDataException("This file is not a valid .xlsx workbook (no workbook part found).");
            return path;
        }

        /// <summary>Reads the .rels file that belongs to <paramref name="partPath"/> ("" = the package itself).</summary>
        private static Dictionary<string, Rel> ReadRels(ZipArchive zip, string partPath)
        {
            string dir = DirectoryOf(partPath);
            string relsPath = (dir.Length > 0 ? dir + "/" : "") + "_rels/" + FileNameOf(partPath) + ".rels";
            var result = new Dictionary<string, Rel>(StringComparer.Ordinal);

            ZipArchiveEntry entry = Entry(zip, relsPath);
            if (entry == null) return result;

            using (XmlReader r = OpenXml(entry))
            {
                while (r.Read())
                {
                    if (r.NodeType != XmlNodeType.Element || r.LocalName != "Relationship") continue;
                    string id = r.GetAttribute("Id");
                    string target = r.GetAttribute("Target");
                    if (id == null || target == null) continue;
                    if (string.Equals(r.GetAttribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase)) continue;
                    result[id] = new Rel { Type = r.GetAttribute("Type") ?? "", Target = ResolvePath(dir, target) };
                }
            }
            return result;
        }

        /// <summary>Worksheets in workbook tab order: the visible ones (the hidden ones only when no sheet is visible).</summary>
        private static List<SheetRef> ReadSheetRefs(ZipArchive zip, string workbookPath, Dictionary<string, Rel> rels, out bool date1904)
        {
            var visible = new List<SheetRef>();
            var hidden = new List<SheetRef>();
            date1904 = false;

            using (XmlReader r = OpenXml(Entry(zip, workbookPath)))
            {
                while (r.Read())
                {
                    if (r.NodeType != XmlNodeType.Element) continue;
                    if (r.LocalName == "workbookPr")
                    {
                        string d = r.GetAttribute("date1904");
                        date1904 = d == "1" || string.Equals(d, "true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (r.LocalName == "sheet")
                    {
                        string relId = RelationshipId(r);
                        Rel rel;
                        if (relId == null || !rels.TryGetValue(relId, out rel)) continue;
                        if (!rel.Type.EndsWith("/worksheet", StringComparison.OrdinalIgnoreCase)) continue;   // skip chart sheets
                        string state = r.GetAttribute("state");
                        var sheet = new SheetRef { Name = r.GetAttribute("name") ?? "", Path = rel.Target };
                        (string.IsNullOrEmpty(state) || state == "visible" ? visible : hidden).Add(sheet);
                    }
                }
            }
            return visible.Count > 0 ? visible : hidden;
        }

        /// <summary>The r:id attribute of a &lt;sheet&gt;, whatever prefix / namespace version the file uses.</summary>
        private static string RelationshipId(XmlReader r)
        {
            string id = null;
            if (r.MoveToFirstAttribute())
            {
                do
                {
                    if (r.LocalName == "id" && r.NamespaceURI.EndsWith(RelNs, StringComparison.OrdinalIgnoreCase))
                    {
                        id = r.Value;
                        break;
                    }
                } while (r.MoveToNextAttribute());
                r.MoveToElement();
            }
            return id;
        }

        // ===================== Cell data =====================
        private static List<string> ReadSharedStrings(ZipArchive zip, string path)
        {
            var list = new List<string>();
            ZipArchiveEntry entry = Entry(zip, path);
            if (entry == null) return list;

            using (XmlReader r = OpenXml(entry))
            {
                while (!r.EOF)
                {
                    if (r.NodeType == XmlNodeType.Element && r.LocalName == "si") { list.Add(ReadRichText(r)); continue; }
                    r.Read();
                }
            }
            return list;
        }

        private static List<List<string>> ReadSheet(ZipArchive zip, string path, List<string> shared)
        {
            var rows = new List<List<string>>();
            ZipArchiveEntry entry = Entry(zip, path);
            if (entry == null) return rows;

            using (XmlReader r = OpenXml(entry))
            {
                List<string> row = null;
                int nextCol = 0;
                while (!r.EOF)
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        if (r.LocalName == "row")
                        {
                            row = new List<string>();
                            rows.Add(row);
                            nextCol = 0;
                        }
                        else if (r.LocalName == "c")
                        {
                            string cellRef = r.GetAttribute("r");
                            string type = r.GetAttribute("t");
                            int col = cellRef != null ? ColumnIndex(cellRef) : nextCol;
                            nextCol = col + 1;
                            string value = ReadCell(r, type, shared);   // moves past </c>
                            if (row != null && col >= 0)
                            {
                                while (row.Count < col) row.Add("");
                                if (row.Count == col) row.Add(value); else row[col] = value;
                            }
                            continue;
                        }
                    }
                    r.Read();
                }
            }
            return rows;
        }

        /// <summary>Reads one &lt;c&gt; element (reader on its start tag) and leaves the reader after it.</summary>
        private static string ReadCell(XmlReader r, string type, List<string> shared)
        {
            if (r.IsEmptyElement) { r.Read(); return ""; }

            string v = null, inline = null;
            int depth = r.Depth;
            r.Read();
            while (!r.EOF && !(r.NodeType == XmlNodeType.EndElement && r.Depth == depth))
            {
                if (r.NodeType == XmlNodeType.Element)
                {
                    if (r.LocalName == "v") { v = r.ReadElementContentAsString(); continue; }
                    if (r.LocalName == "is") { inline = ReadRichText(r); continue; }
                    if (r.LocalName == "f") { r.Skip(); continue; }
                }
                r.Read();
            }
            r.Read();   // past </c>

            switch (type)
            {
                case "s":
                    int index;
                    return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)
                           && index >= 0 && index < shared.Count ? shared[index] : "";
                case "inlineStr":
                    return inline ?? v ?? "";
                case "str":
                    return v ?? "";
                case "b":
                    return v == "1" ? "TRUE" : v == null ? "" : "FALSE";
                case "e":
                    return "";   // #N/A, #REF! … → treat as empty
                case "d":
                    DateTime iso;
                    return DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out iso)
                        ? AppDate.Format(iso) : (v ?? "");
                default:
                    return FormatNumber(v);
            }
        }

        /// <summary>Concatenates the &lt;t&gt; runs of an &lt;si&gt; / &lt;is&gt; element (skipping phonetic hints).</summary>
        private static string ReadRichText(XmlReader r)
        {
            if (r.IsEmptyElement) { r.Read(); return ""; }

            var sb = new StringBuilder();
            int depth = r.Depth;
            r.Read();
            while (!r.EOF && !(r.NodeType == XmlNodeType.EndElement && r.Depth == depth))
            {
                if (r.NodeType == XmlNodeType.Element)
                {
                    if (r.LocalName == "t") { sb.Append(r.ReadElementContentAsString()); continue; }
                    if (r.LocalName == "rPh") { r.Skip(); continue; }
                }
                r.Read();
            }
            r.Read();   // past the end tag
            return sb.ToString();
        }

        /// <summary>"24001" stays "24001" (not "24001.0"); float noise like 14.000000000000002 becomes "14".</summary>
        private static string FormatNumber(string v)
        {
            double d;
            if (string.IsNullOrEmpty(v) || !double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                return v ?? "";
            double rounded = Math.Round(d);
            if (Math.Abs(d - rounded) < 1e-9 && Math.Abs(rounded) < 1e15)
                return ((long)rounded).ToString(CultureInfo.InvariantCulture);
            return d.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Date cells are stored as day numbers (e.g. 39156 = 15-Mar-2007); the app shows them as dd-MMM-yyyy.</summary>
        private static void ConvertDateSerials(List<List<string>> rows, bool date1904)
        {
            int headerRow = 0;
            while (headerRow < rows.Count && rows[headerRow].All(string.IsNullOrWhiteSpace)) headerRow++;
            if (headerRow >= rows.Count) return;

            foreach (string column in DateColumns)
            {
                int col = HeaderIndex(rows, column);
                if (col < 0) continue;
                for (int i = headerRow + 1; i < rows.Count; i++)
                {
                    List<string> row = rows[i];
                    double serial;
                    if (col >= row.Count ||
                        !double.TryParse(row[col], NumberStyles.Float, CultureInfo.InvariantCulture, out serial) ||
                        serial < 1 || serial > 2958465)
                        continue;
                    if (date1904) serial += 1462;
                    row[col] = AppDate.Format(DateTime.FromOADate(serial));
                }
            }
        }

        /// <summary>Column index of student column <paramref name="name"/> (old names count) in the first non-blank row, or -1.</summary>
        private static int HeaderIndex(List<List<string>> rows, string name)
        {
            foreach (List<string> row in rows)
            {
                if (row.All(string.IsNullOrWhiteSpace)) continue;
                for (int i = 0; i < row.Count; i++)
                    if (string.Equals(StudentColumns.Canonical(row[i]), name, StringComparison.OrdinalIgnoreCase))
                        return i;
                return -1;
            }
            return -1;
        }

        // ===================== Helpers =====================
        /// <summary>"B12" → 1 (zero-based column).</summary>
        private static int ColumnIndex(string cellRef)
        {
            int col = 0, letters = 0;
            foreach (char ch in cellRef)
            {
                char c = char.ToUpperInvariant(ch);
                if (c < 'A' || c > 'Z') break;
                col = col * 26 + (c - 'A' + 1);
                letters++;
            }
            return letters == 0 ? -1 : col - 1;
        }

        private static XmlReader OpenXml(ZipArchiveEntry entry)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                CloseInput = true
            };
            return XmlReader.Create(entry.Open(), settings);
        }

        private static ZipArchiveEntry Entry(ZipArchive zip, string path)
        {
            if (path == null) return null;
            path = path.TrimStart('/');
            return zip.GetEntry(path) ??
                   zip.Entries.FirstOrDefault(e => string.Equals(e.FullName.Replace('\\', '/'), path, StringComparison.OrdinalIgnoreCase));
        }

        private static string ResolvePath(string baseDir, string target)
        {
            target = target.Replace('\\', '/');
            string combined = target.StartsWith("/") ? target.TrimStart('/') : (baseDir.Length > 0 ? baseDir + "/" + target : target);
            var parts = new List<string>();
            foreach (string part in combined.Split('/'))
            {
                if (part.Length == 0 || part == ".") continue;
                if (part == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); continue; }
                parts.Add(part);
            }
            return string.Join("/", parts);
        }

        private static string DirectoryOf(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash < 0 ? "" : path.Substring(0, slash);
        }

        private static string FileNameOf(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash < 0 ? path : path.Substring(slash + 1);
        }
    }

    /// <summary>The worksheet <see cref="ExcelStudentLoader.ReadTable"/> read, and the names of the workbook's worksheets.</summary>
    public sealed class ExcelTable
    {
        /// <summary>Every row of the sheet as text, blank rows included (the loaders skip them).</summary>
        public List<List<string>> Rows { get; private set; }

        /// <summary>Tab name of the sheet that was read.</summary>
        public string Sheet { get; private set; }

        /// <summary>Tab names of the worksheets, in workbook order (the visible ones, unless every sheet is hidden).</summary>
        public List<string> Sheets { get; private set; }

        internal ExcelTable(List<List<string>> rows, string sheet, List<string> sheets)
        {
            Rows = rows;
            Sheet = sheet;
            Sheets = sheets;
        }
    }
}
