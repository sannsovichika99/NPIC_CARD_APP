using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Adds, changes or deletes a student row of a student workbook (.xlsx / .xlsm) without Excel, for Data › Enroll Student….
    /// The row goes into the sheet <see cref="ExcelStudentLoader"/> reads (the first one with an NPIC-ID column), under its
    /// last filled row; the rest of the workbook (other sheets, styles, formulas, shared strings) is left as it is.
    /// <para>
    /// Cells are written as text ("inline strings"), so "0012" and "15-Mar-2007" stay exactly as given. A column the sheet
    /// does not have yet (e.g. Phone in the template) is added after its last column, styled like the header row.
    /// An Excel table (Insert › Table) that ends at the last row grows by the new row.
    /// </para>
    /// <para>
    /// Safe for the file: the workbook is changed in memory, written to "&lt;name&gt;.tmp" next to it and only then put in
    /// place, so a failure never leaves a half-written workbook. A workbook open in Excel is refused (Excel would
    /// otherwise overwrite the new row when it saves).
    /// </para>
    /// </summary>
    public static class ExcelStudentWriter
    {
        /// <summary>
        /// Adds one row. <paramref name="values"/>: header → text. A header is matched the way the loader matches columns
        /// (old names count, case / spaces / '-' / '_' ignored); empty values are skipped. Returns the Excel row number.
        /// </summary>
        /// <exception cref="IOException">The workbook is open in Excel (or another program), or cannot be written.</exception>
        /// <exception cref="InvalidDataException">Not a valid workbook, or no sheet with an NPIC-ID column.</exception>
        public static int AppendRow(string path, IList<KeyValuePair<string, string>> values)
        {
            return Save(path, values, null);
        }

        /// <summary>
        /// Changes the row of the student whose NPIC-ID is <paramref name="studentId"/> (the first such row). Columns are
        /// matched as in <see cref="AppendRow"/>; an empty value clears its cell, a column not in <paramref name="values"/>
        /// is left as it is. Returns the Excel row number.
        /// </summary>
        /// <exception cref="IOException">The workbook is open in Excel (or another program), or cannot be written.</exception>
        /// <exception cref="InvalidDataException">Not a valid workbook, no NPIC-ID column, or no row with that NPIC-ID.</exception>
        public static int UpdateRow(string path, string studentId, IList<KeyValuePair<string, string>> values)
        {
            if (string.IsNullOrWhiteSpace(studentId)) throw new ArgumentException("No NPIC-ID given.");
            return Save(path, values, studentId.Trim());
        }

        /// <summary>
        /// Deletes the row of the student whose NPIC-ID is <paramref name="studentId"/> (the first such row) and moves the
        /// rows under it up, so the list has no gap. When the sheet has formulas, merged cells or links, whose references
        /// would not follow, the row is only emptied (<paramref name="rowRemoved"/> false): the loader skips blank rows.
        /// Returns the Excel row number the student had.
        /// </summary>
        /// <exception cref="IOException">The workbook is open in Excel (or another program), or cannot be written.</exception>
        /// <exception cref="InvalidDataException">Not a valid workbook, no NPIC-ID column, or no row with that NPIC-ID.</exception>
        public static int DeleteRow(string path, string studentId, out bool rowRemoved)
        {
            if (string.IsNullOrWhiteSpace(studentId)) throw new ArgumentException("No NPIC-ID given.");
            Book book = Book.Open(path);
            int targetIndex = book.FindRow(studentId.Trim());

            int row = 0;
            bool removed = false;
            book.Buffer.Position = 0;
            using (ZipArchive zip = Open(book.Buffer, ZipArchiveMode.Update))
            {
                bool formulas = false;
                Rewrite(ExcelStudentLoader.FindEntry(zip, book.SheetPath), doc =>
                {
                    formulas = HasFormulas(doc);
                    row = RemoveRow(doc, targetIndex, book.TableRanges, out removed);
                });
                if (removed)
                    foreach (string part in book.Tables)
                        Rewrite(ExcelStudentLoader.FindEntry(zip, part), doc => ShrinkTable(doc, row));
                if (formulas) RecalculateOnOpen(zip, book.WorkbookPath);
            }

            WriteSafely(path, book.Buffer.ToArray());
            rowRemoved = removed;
            return row;
        }

        /// <summary>Adds a row (<paramref name="updateId"/> null) or changes the row of <paramref name="updateId"/>.</summary>
        private static int Save(string path, IList<KeyValuePair<string, string>> values, string updateId)
        {
            Book book = Book.Open(path);
            List<string> header = book.Header;
            int targetIndex = updateId == null ? -1 : book.FindRow(updateId);

            // Column of every value; a header the sheet lacks goes after its last column (never for an empty value).
            int width = LastFilled(header) + 1;
            var cells = new SortedDictionary<int, string>();
            var newHeaders = new SortedDictionary<int, string>();
            foreach (KeyValuePair<string, string> v in values)
            {
                string text = (v.Value ?? "").Trim();
                if (string.IsNullOrWhiteSpace(v.Key)) continue;
                int col = FindColumn(header, v.Key);
                if (text.Length == 0 && (updateId == null || col < 0)) continue;   // nothing to write or to clear
                if (col < 0)
                {
                    KeyValuePair<int, string> added = newHeaders.FirstOrDefault(h => SameColumn(h.Value, v.Key));
                    col = added.Value != null ? added.Key : width++;
                    newHeaders[col] = v.Key.Trim();
                }
                cells[col] = text;
            }
            if (cells.Count == 0) throw new ArgumentException("There is nothing to write.");

            int row;
            book.Buffer.Position = 0;
            using (ZipArchive zip = Open(book.Buffer, ZipArchiveMode.Update))
            {
                int headerRow = 0, newRow = 0;
                bool formulas = false;
                Rewrite(ExcelStudentLoader.FindEntry(zip, book.SheetPath), doc =>
                {
                    formulas = HasFormulas(doc);
                    newRow = WriteRow(doc, cells, newHeaders, targetIndex, out headerRow);
                });
                if (updateId == null)
                    foreach (string part in book.Tables)
                        Rewrite(ExcelStudentLoader.FindEntry(zip, part), doc => ExtendTable(doc, headerRow, newRow));
                if (formulas) RecalculateOnOpen(zip, book.WorkbookPath);
                row = newRow;
            }

            WriteSafely(path, book.Buffer.ToArray());
            return row;
        }

        /// <summary>A workbook read into memory (locked against Excel while it is read), with its student sheet located.</summary>
        private sealed class Book
        {
            public MemoryStream Buffer;
            public string SheetPath;
            public string WorkbookPath;
            public List<string> Tables;                 // table parts on the student sheet
            public List<int[]> TableRanges;             // { start row, end row } of each table
            public ExcelTable Table;                    // one entry per <row> of the sheet, in order
            public int HeaderIndex;
            public List<string> Header;
            public int IdColumn;

            public static Book Open(string path)
            {
                if (string.Equals(Path.GetExtension(path), ".xls", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Old Excel 97-2003 (.xls) files cannot be changed. Save it as .xlsx in Excel first.");

                var b = new Book { Buffer = new MemoryStream(), TableRanges = new List<int[]>() };
                // FileShare.None: fails while Excel has the workbook open.
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    fs.CopyTo(b.Buffer);

                using (ZipArchive read = ExcelStudentWriter.Open(b.Buffer, ZipArchiveMode.Read))
                {
                    b.Table = ExcelStudentLoader.ReadTable(read, out b.SheetPath);
                    b.WorkbookPath = ExcelStudentLoader.WorkbookPart(read);
                    b.Tables = ExcelStudentLoader.TableParts(read, b.SheetPath);
                    foreach (string part in b.Tables)
                    {
                        string[] refs = ((string)ReadXml(ExcelStudentLoader.FindEntry(read, part)).Root.Attribute("ref") ?? "").Split(':');
                        int c1, r1, c2, r2;
                        if (refs.Length == 2 && SplitRef(refs[0], out c1, out r1) && SplitRef(refs[1], out c2, out r2))
                            b.TableRanges.Add(new[] { r1, r2 });
                        else
                            b.TableRanges.Add(new[] { 0, int.MaxValue });   // unreadable: treat as covering everything
                    }
                }

                // An index into Table.Rows is the same <row> in the sheet XML.
                b.HeaderIndex = b.Table.Rows.FindIndex(r => !r.All(string.IsNullOrWhiteSpace));
                b.Header = b.HeaderIndex < 0 ? null : b.Table.Rows[b.HeaderIndex];
                b.IdColumn = b.Header == null ? -1 : b.Header.FindIndex(h => StudentColumns.Find(h) == StudentColumns.StudentId);
                if (b.IdColumn < 0)
                    throw new InvalidDataException("No sheet of this workbook has an 'NPIC-ID' column in its first row.");
                return b;
            }

            /// <summary>Index (into Table.Rows / the sheet's &lt;row&gt; list) of the first row with this NPIC-ID.</summary>
            public int FindRow(string studentId)
            {
                for (int i = HeaderIndex + 1; i < Table.Rows.Count; i++)
                {
                    List<string> r = Table.Rows[i];
                    if (IdColumn < r.Count && string.Equals((r[IdColumn] ?? "").Trim(), studentId, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
                throw new InvalidDataException(string.Format("{0} is not in this workbook any more.", studentId));
            }
        }

        // ===================== Sheet =====================

        /// <summary>
        /// Writes the cells into the <paramref name="rowIndex"/>-th &lt;row&gt; of the sheet, or (-1) into a new row under the
        /// last filled one. Returns the row number written; <paramref name="headerRow"/> = the header's.
        /// </summary>
        private static int WriteRow(XDocument doc, SortedDictionary<int, string> cells, SortedDictionary<int, string> newHeaders,
                                    int rowIndex, out int headerRow)
        {
            XNamespace ns = doc.Root.Name.Namespace;
            XElement sheetData = doc.Root.Element(ns + "sheetData");
            if (sheetData == null) throw new InvalidDataException("The student sheet has no cells.");

            // Row number of every <row>: its r attribute, else the one after the previous row.
            var rows = new List<KeyValuePair<int, XElement>>();
            int prev = 0;
            foreach (XElement r in sheetData.Elements(ns + "row"))
            {
                prev = ParseInt((string)r.Attribute("r"), prev + 1);
                rows.Add(new KeyValuePair<int, XElement>(prev, r));
            }
            List<KeyValuePair<int, XElement>> filled = rows.Where(x => HasValue(x.Value, ns)).ToList();
            if (filled.Count == 0) throw new InvalidDataException("The student sheet has no header row.");

            XElement headerEl = filled[0].Value;
            headerRow = filled[0].Key;

            if (newHeaders.Count > 0)
            {
                XElement lastHeaderCell = headerEl.Elements(ns + "c").LastOrDefault(c => CellHasValue(c, ns));
                string headerStyle = lastHeaderCell == null ? null : (string)lastHeaderCell.Attribute("s");
                foreach (KeyValuePair<int, string> h in newHeaders)
                    SetCell(headerEl, ns, headerRow, h.Key, h.Value, headerStyle);
                headerEl.SetAttributeValue("spans", null);
            }

            int target;
            XElement rowEl;
            if (rowIndex >= 0)
            {
                if (rowIndex >= rows.Count) throw new InvalidDataException("The student sheet changed while it was being saved.");
                target = rows[rowIndex].Key;
                rowEl = rows[rowIndex].Value;
            }
            else
            {
                target = filled[filled.Count - 1].Key + 1;
                // An empty row Excel keeps for its formatting may already stand at the target: fill that one.
                rowEl = rows.Where(x => x.Key == target).Select(x => x.Value).FirstOrDefault();
                if (rowEl == null)
                {
                    rowEl = new XElement(ns + "row", new XAttribute("r", target));
                    XElement after = rows.Where(x => x.Key > target).Select(x => x.Value).FirstOrDefault();
                    if (after != null) after.AddBeforeSelf(rowEl); else sheetData.Add(rowEl);
                }
            }
            rowEl.SetAttributeValue("spans", null);   // a size hint only; stale after new cells

            XElement above = target - 1 == headerRow ? null : rows.Where(x => x.Key == target - 1).Select(x => x.Value).FirstOrDefault();
            foreach (KeyValuePair<int, string> cell in cells)
                SetCell(rowEl, ns, target, cell.Key, cell.Value, StyleFor(doc, ns, above, cell.Key));

            UpdateDimension(doc, ns, target, Math.Max(cells.Keys.Max(), newHeaders.Count > 0 ? newHeaders.Keys.Max() : 0));
            return target;
        }

        /// <summary>
        /// Takes the <paramref name="rowIndex"/>-th &lt;row&gt; out and renumbers the rows under it, or only empties it when
        /// that is not safe (formulas, merged cells, links, or a table starting below it). Returns its row number.
        /// </summary>
        private static int RemoveRow(XDocument doc, int rowIndex, List<int[]> tableRanges, out bool removed)
        {
            XNamespace ns = doc.Root.Name.Namespace;
            XElement sheetData = doc.Root.Element(ns + "sheetData");
            if (sheetData == null) throw new InvalidDataException("The student sheet has no cells.");
            List<XElement> rows = sheetData.Elements(ns + "row").ToList();
            if (rowIndex < 0 || rowIndex >= rows.Count) throw new InvalidDataException("The student sheet changed while it was being saved.");

            int prev = 0, target = 0;
            var numbers = new List<int>();
            foreach (XElement r in rows)
            {
                prev = ParseInt((string)r.Attribute("r"), prev + 1);
                numbers.Add(prev);
            }
            target = numbers[rowIndex];
            XElement rowEl = rows[rowIndex];

            bool safe = !doc.Descendants(ns + "f").Any() && doc.Root.Element(ns + "mergeCells") == null &&
                        doc.Root.Element(ns + "hyperlinks") == null &&
                        tableRanges.All(t => target > t[0]);   // in or below every table, never above one
            if (!safe)
            {
                foreach (XElement c in rowEl.Elements(ns + "c").ToList())
                {
                    c.SetAttributeValue("t", null);
                    c.SetAttributeValue("cm", null);
                    c.SetAttributeValue("vm", null);
                    c.Elements().Remove();
                }
                removed = false;
                return target;
            }

            rowEl.Remove();
            for (int i = rowIndex + 1; i < rows.Count; i++)
            {
                int n = numbers[i] - 1;
                rows[i].SetAttributeValue("r", n.ToString(CultureInfo.InvariantCulture));
                foreach (XElement c in rows[i].Elements(ns + "c"))
                {
                    string r = (string)c.Attribute("r");
                    int col, oldRow;
                    if (r != null && SplitRef(r, out col, out oldRow))
                        c.SetAttributeValue("r", ColumnLetter(col) + n.ToString(CultureInfo.InvariantCulture));
                }
            }

            // The used range and a sheet filter lose a row when they reach below the deleted one.
            XElement dim = doc.Root.Element(ns + "dimension");
            if (dim != null) dim.SetAttributeValue("ref", ShrinkRef((string)dim.Attribute("ref"), target, 1));
            XElement filter = doc.Root.Element(ns + "autoFilter");
            if (filter != null) filter.SetAttributeValue("ref", ShrinkRef((string)filter.Attribute("ref"), target, 2));
            removed = true;
            return target;
        }

        /// <summary>A table that held the deleted row ends one row higher (it keeps at least one data row).</summary>
        private static void ShrinkTable(XDocument doc, int deletedRow)
        {
            XElement root = doc.Root;
            string oldRef = (string)root.Attribute("ref") ?? "";
            string newRef = ShrinkRef(oldRef, deletedRow, 2);
            if (newRef == oldRef) return;
            root.SetAttributeValue("ref", newRef);
            XElement filter = root.Element(root.Name.Namespace + "autoFilter");
            if (filter != null && (string)filter.Attribute("ref") == oldRef) filter.SetAttributeValue("ref", newRef);
        }

        private static bool HasFormulas(XDocument doc)
        {
            return doc.Descendants(doc.Root.Name.Namespace + "f").Any();
        }

        /// <summary>
        /// The sheet has formulas whose saved results may be out of date after the change (e.g. a count of the students):
        /// ask Excel to calculate the workbook again when it opens it (calcPr fullCalcOnLoad).
        /// </summary>
        private static void RecalculateOnOpen(ZipArchive zip, string workbookPath)
        {
            ZipArchiveEntry entry = ExcelStudentLoader.FindEntry(zip, workbookPath);
            if (entry == null) return;
            Rewrite(entry, doc =>
            {
                XNamespace ns = doc.Root.Name.Namespace;
                XElement calc = doc.Root.Element(ns + "calcPr");
                if (calc == null)
                {
                    calc = new XElement(ns + "calcPr");
                    // Schema order: … sheets, functionGroups, externalReferences, definedNames, calcPr, …
                    XElement after = new[] { "definedNames", "externalReferences", "functionGroups", "sheets" }
                        .Select(n => doc.Root.Element(ns + n)).FirstOrDefault(e => e != null);
                    if (after == null) return;
                    after.AddAfterSelf(calc);
                }
                calc.SetAttributeValue("fullCalcOnLoad", "1");
            });
        }

        /// <summary>
        /// "A1:K9" after row <paramref name="deletedRow"/> went away: "A1:K8" when the row was inside, unchanged when below.
        /// The range keeps at least <paramref name="minRows"/> rows. Text that is not a range is returned as it is.
        /// </summary>
        private static string ShrinkRef(string value, int deletedRow, int minRows)
        {
            string[] parts = (value ?? "").Split(':');
            int c1, r1, c2, r2;
            if (parts.Length != 2 || !SplitRef(parts[0], out c1, out r1) || !SplitRef(parts[1], out c2, out r2)) return value;
            if (deletedRow > r2 || deletedRow < r1) return value;
            int end = Math.Max(r1 + minRows - 1, r2 - 1);
            return parts[0] + ":" + ColumnLetter(c2) + end.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Puts text in column <paramref name="col"/> of a row: replaces the cell there, or adds one in column order. "" clears it.</summary>
        private static void SetCell(XElement row, XNamespace ns, int rowNumber, int col, string text, string style)
        {
            XElement found = null, before = null;
            int prev = -1;
            foreach (XElement c in row.Elements(ns + "c"))
            {
                string r = (string)c.Attribute("r");
                int index = r != null ? ColumnIndex(r) : prev + 1;
                prev = index;
                if (index == col) { found = c; break; }
                if (index > col) { before = c; break; }
            }
            if (text.Length == 0)   // clear: the cell keeps its place and style, without a value
            {
                if (found == null) return;
                found.SetAttributeValue("t", null);
                found.SetAttributeValue("cm", null);
                found.SetAttributeValue("vm", null);
                found.Elements().Remove();
                return;
            }
            if (found == null)
            {
                found = new XElement(ns + "c");
                if (style != null) found.SetAttributeValue("s", style);
                XElement ext = row.Element(ns + "extLst");   // cells come before a row's extension list
                if (before != null) before.AddBeforeSelf(found);
                else if (ext != null) ext.AddBeforeSelf(found);
                else row.Add(found);
            }
            found.SetAttributeValue("r", ColumnLetter(col) + rowNumber.ToString(CultureInfo.InvariantCulture));
            found.SetAttributeValue("t", "inlineStr");
            found.SetAttributeValue("cm", null);
            found.SetAttributeValue("vm", null);
            found.Elements().Remove();   // old value, formula or text
            found.Add(new XElement(ns + "is",
                new XElement(ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text)));
        }

        /// <summary>Style of a new cell: the one of the cell above (a data row), else the column's (the template's Text columns).</summary>
        private static string StyleFor(XDocument doc, XNamespace ns, XElement rowAbove, int col)
        {
            if (rowAbove != null)
            {
                int prev = -1;
                foreach (XElement c in rowAbove.Elements(ns + "c"))
                {
                    string r = (string)c.Attribute("r");
                    int index = r != null ? ColumnIndex(r) : prev + 1;
                    prev = index;
                    if (index == col) return (string)c.Attribute("s");
                    if (index > col) break;
                }
            }
            XElement cols = doc.Root.Element(ns + "cols");
            if (cols == null) return null;
            foreach (XElement c in cols.Elements(ns + "col"))
            {
                int min = ParseInt((string)c.Attribute("min"), 0), max = ParseInt((string)c.Attribute("max"), 0);
                if (col + 1 >= min && col + 1 <= max) return (string)c.Attribute("style");
            }
            return null;
        }

        /// <summary>The used range "A1:K12" grows to take the new row and columns; dropped when it cannot be read (it is optional).</summary>
        private static void UpdateDimension(XDocument doc, XNamespace ns, int row, int col)
        {
            XElement dim = doc.Root.Element(ns + "dimension");
            if (dim == null) return;
            string value = (string)dim.Attribute("ref") ?? "";
            string[] parts = value.Split(':');
            int endCol, endRow;
            if (!SplitRef(parts[parts.Length - 1], out endCol, out endRow)) { dim.Remove(); return; }
            string start = parts.Length > 1 ? parts[0] : "A1";
            dim.SetAttributeValue("ref", start + ":" + ColumnLetter(Math.Max(endCol, col)) +
                                         Math.Max(endRow, row).ToString(CultureInfo.InvariantCulture));
        }

        // ===================== Tables =====================

        /// <summary>A table from the header row down to the row above the new one grows by that row.</summary>
        private static void ExtendTable(XDocument doc, int headerRow, int newRow)
        {
            XElement root = doc.Root;
            if (ParseInt((string)root.Attribute("totalsRowCount"), 0) > 0) return;   // a totals row sits at the bottom: leave it
            string oldRef = (string)root.Attribute("ref") ?? "";
            string[] parts = oldRef.Split(':');
            int startCol, startRow, endCol, endRow;
            if (parts.Length != 2 || !SplitRef(parts[0], out startCol, out startRow) || !SplitRef(parts[1], out endCol, out endRow)) return;
            if (startRow != headerRow || endRow != newRow - 1) return;

            string newRef = parts[0] + ":" + ColumnLetter(endCol) + newRow.ToString(CultureInfo.InvariantCulture);
            root.SetAttributeValue("ref", newRef);
            XElement filter = root.Element(root.Name.Namespace + "autoFilter");
            if (filter != null && (string)filter.Attribute("ref") == oldRef) filter.SetAttributeValue("ref", newRef);
        }

        // ===================== Zip / file =====================

        private static ZipArchive Open(Stream stream, ZipArchiveMode mode)
        {
            try
            {
                return new ZipArchive(stream, mode, true);
            }
            catch (InvalidDataException)
            {
                throw new InvalidDataException(
                    "This file is not a valid .xlsx workbook.\n\n" +
                    "If it is password-protected, remove the password in Excel first.");
            }
        }

        private static XDocument ReadXml(ZipArchiveEntry entry)
        {
            if (entry == null) throw new InvalidDataException("A part of the workbook is missing.");
            using (Stream s = entry.Open())
            using (XmlReader r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                return XDocument.Load(r, LoadOptions.PreserveWhitespace);
        }

        /// <summary>Reads an XML part, lets <paramref name="change"/> edit it and writes it back (UTF-8, no BOM, layout kept).</summary>
        private static void Rewrite(ZipArchiveEntry entry, Action<XDocument> change)
        {
            if (entry == null) throw new InvalidDataException("A part of the workbook is missing.");
            using (Stream s = entry.Open())
            {
                var copy = new MemoryStream();
                s.CopyTo(copy);
                copy.Position = 0;
                XDocument doc;
                using (XmlReader r = XmlReader.Create(copy, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                    doc = XDocument.Load(r, LoadOptions.PreserveWhitespace);
                change(doc);

                s.SetLength(0);
                using (XmlWriter w = XmlWriter.Create(s, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
                    doc.Save(w);
            }
        }

        /// <summary>Writes the new workbook next to the old one, then swaps it in.</summary>
        private static void WriteSafely(string path, byte[] bytes)
        {
            string temp = path + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                try
                {
                    File.Replace(temp, path, null, true);
                }
                catch (PlatformNotSupportedException)   // a drive without File.Replace (some network shares)
                {
                    File.Copy(temp, path, true);
                }
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // ===================== Helpers =====================

        private static int FindColumn(List<string> header, string name)
        {
            for (int i = 0; i < header.Count; i++)
                if (SameColumn(header[i], name)) return i;
            return -1;
        }

        private static bool SameColumn(string a, string b)
        {
            string x = StudentColumns.Canonical(a), y = StudentColumns.Canonical(b);
            return x.Length > 0 && string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
        }

        private static int LastFilled(List<string> row)
        {
            for (int i = row.Count - 1; i >= 0; i--)
                if (!string.IsNullOrWhiteSpace(row[i])) return i;
            return -1;
        }

        private static bool HasValue(XElement row, XNamespace ns)
        {
            return row.Elements(ns + "c").Any(c => CellHasValue(c, ns));
        }

        private static bool CellHasValue(XElement c, XNamespace ns)
        {
            XElement v = c.Element(ns + "v");
            if (v != null && v.Value.Trim().Length > 0) return true;
            XElement inline = c.Element(ns + "is");
            return inline != null && inline.Value.Trim().Length > 0;
        }

        /// <summary>"K12" → column 10 (zero-based), row 12.</summary>
        private static bool SplitRef(string cellRef, out int col, out int row)
        {
            col = -1;
            row = 0;
            cellRef = (cellRef ?? "").Replace("$", "");
            int i = 0;
            int letters = 0;
            while (i < cellRef.Length && char.IsLetter(cellRef[i])) { letters = letters * 26 + (char.ToUpperInvariant(cellRef[i]) - 'A' + 1); i++; }
            if (i == 0 || i == cellRef.Length) return false;
            if (!int.TryParse(cellRef.Substring(i), NumberStyles.None, CultureInfo.InvariantCulture, out row)) return false;
            col = letters - 1;
            return true;
        }

        private static int ColumnIndex(string cellRef)
        {
            int col = 0;
            foreach (char ch in cellRef)
            {
                char c = char.ToUpperInvariant(ch);
                if (c < 'A' || c > 'Z') break;
                col = col * 26 + (c - 'A' + 1);
            }
            return col - 1;
        }

        private static string ColumnLetter(int index)   // 0 → A, 25 → Z, 26 → AA
        {
            string s = "";
            for (int n = index + 1; n > 0; n = (n - 1) / 26)
                s = (char)('A' + (n - 1) % 26) + s;
            return s;
        }

        private static int ParseInt(string text, int fallback)
        {
            int n;
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }
    }
}
