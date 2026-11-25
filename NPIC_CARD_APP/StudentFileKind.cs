using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>A student file as Load Students reads it (<see cref="StudentFileKind.Read"/>).</summary>
    internal sealed class StudentTable
    {
        /// <summary>The non-blank rows; row 0 = header.</summary>
        public List<List<string>> Rows = new List<List<string>>();

        /// <summary>Excel: the sheet that is read. Null for a CSV file.</summary>
        public string Sheet;

        /// <summary>Excel: the worksheets of the workbook, in tab order. Empty for a CSV file.</summary>
        public List<string> Sheets = new List<string>();
    }

    /// <summary>
    /// What differs between the CSV Files and the Excel Files pages (<see cref="StudentFilesForm"/>): which files are listed,
    /// the folder setting, how a file is read and how New… creates one, and the texts that name the file type.
    /// The texts are English; the page translates them where it shows them.
    /// </summary>
    internal abstract class StudentFileKind
    {
        public static readonly StudentFileKind Csv = new CsvKind();
        public static readonly StudentFileKind Excel = new ExcelKind();

        /// <summary>Extensions listed by the page (lower case); the first one is what New… creates.</summary>
        public string[] Extensions { get; protected set; }

        /// <summary>True for workbooks: the page shows the sheet Load Students reads.</summary>
        public bool HasSheets { get; protected set; }

        public string Title { get; protected set; }              // "CSV Files"
        public string Glyph { get; protected set; }
        public string Noun { get; protected set; }               // "CSV file": "3 CSV files" in the folder bar
        public string AddFilter { get; protected set; }          // Add Files… dialog
        public string AddTitle { get; protected set; }           // "Add CSV files to {0}"
        public string OpenTitle { get; protected set; }          // Open Other File… dialog
        public string OpenTip { get; protected set; }
        public string NewTitle { get; protected set; }           // New… name prompt
        public string NewSubtitle { get; protected set; }
        public string NewTip { get; protected set; }
        public string AddTip { get; protected set; }
        public string EditTip { get; protected set; }
        public string DefaultTip { get; protected set; }         // Use Default tool tip, the folder path follows
        public string FolderPrompt { get; protected set; }       // Change Folder… dialog
        public string NoFolderText { get; protected set; }       // empty list: no folder chosen
        public string EmptyFolderText { get; protected set; }    // empty list: no file in the folder
        public string ChooseFolderFirst { get; protected set; }
        public string OpenNowQuestion { get; protected set; }    // after New…
        public string NoProgramText { get; protected set; }      // Edit could not open the file
        public string NoIdText { get; protected set; }           // why a file without student_id cannot be loaded (the page adds the Edit hint)

        public string NewExtension { get { return Extensions[0]; } }

        /// <summary>%AppData%\NPIC_CARD_APP\CSV or \Excel: the folder Use Default goes back to.</summary>
        public abstract string DefaultFolder { get; }
        public abstract string GetFolder(AppSettings s);
        public abstract void SetFolder(AppSettings s, string folder);

        public bool IsDefaultFolder(string folder) { return AppSettings.SameFolderPath(folder, DefaultFolder); }

        /// <summary>True for a file the page lists: one of <see cref="Extensions"/>, and not an Office lock file ("~$list.xlsx").</summary>
        public bool Matches(string path)
        {
            string name = Path.GetFileName(path ?? "") ?? "";
            if (name.StartsWith("~$", StringComparison.Ordinal)) return false;   // Excel's "open by …" file next to an open workbook
            string ext = Path.GetExtension(name);
            return Extensions.Any(x => string.Equals(x, ext, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The rows Load Students reads. Throws an I/O error, or one for which <see cref="IsFormatError"/> is true.</summary>
        public abstract StudentTable Read(string path);

        /// <summary>Writes a new student file with the standard header row and no students.</summary>
        public abstract void Create(string path);

        /// <summary>True for what <see cref="Read"/> throws when the file is not a valid file of its type (damaged, .xls…).</summary>
        public static bool IsFormatError(Exception ex) { return ex is InvalidDataException || ex is XmlException; }

        private static List<List<string>> NonBlank(IEnumerable<List<string>> rows)
        {
            return rows.Where(r => !r.All(string.IsNullOrWhiteSpace)).ToList();
        }

        // ===================== CSV =====================
        private sealed class CsvKind : StudentFileKind
        {
            public CsvKind()
            {
                Extensions = new[] { ".csv" };
                Title = "CSV Files";
                Glyph = Theme.IcoDocument;
                Noun = "CSV file";
                AddFilter = "CSV UTF-8 (*.csv)|*.csv";
                AddTitle = "Add CSV files to {0}";
                OpenTitle = "Load students from a CSV file in another folder";
                OpenTip = "Load a CSV file from another folder (a USB drive, Downloads…) without copying it here (Ctrl+O)";
                NewTitle = "New CSV File";
                NewSubtitle = "An empty student list with the standard columns";
                NewTip = "Create an empty student CSV with the standard columns (Ctrl+N)";
                AddTip = "Copy CSV files from elsewhere into this folder (you can also drop them on the list)";
                EditTip = "Open the file in Excel, or the program Windows uses for .csv, to edit it (Ctrl+E)";
                DefaultTip = "List the default CSV folder in the app data folder:";
                FolderPrompt = "Folder with the student CSV files";
                NoFolderText = "No CSV folder is chosen yet.\nClick Change Folder… and pick the folder with your student CSV files.";
                EmptyFolderText = "There are no CSV files in this folder yet.\n\n" +
                                  "Click New… to create one, Add Files… to copy some in, or drop .csv files here.";
                ChooseFolderFirst = "Choose the CSV folder first (Change Folder…).";
                OpenNowQuestion = "Open it now to fill in the students (one per row), then save it as CSV UTF-8?";
                NoProgramText = "Is a program such as Excel installed for .csv files?";
                NoIdText = "The first row has no 'student_id' column, so the students cannot be loaded.";
            }

            public override string DefaultFolder { get { return AppSettings.DefaultCsvFolder; } }
            public override string GetFolder(AppSettings s) { return s.CsvFolder; }
            public override void SetFolder(AppSettings s, string folder) { s.CsvFolder = folder; }

            /// <summary>Parsed like <see cref="CsvStudentLoader"/>; opened with shared access so a file open in Excel can still be read.</summary>
            public override StudentTable Read(string path)
            {
                string text;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                    text = reader.ReadToEnd();

                var rows = new List<List<string>>();
                foreach (string line in text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None))
                    if (!string.IsNullOrWhiteSpace(line)) rows.Add(CsvStudentLoader.ParseLine(line));
                return new StudentTable { Rows = NonBlank(rows) };
            }

            public override void Create(string path)
            {
                // UTF-8 with BOM, so Excel shows Khmer text correctly when it opens the file.
                File.WriteAllText(path, CsvStudentLoader.Header + "\r\n", new UTF8Encoding(true));
            }
        }

        // ===================== Excel =====================
        private sealed class ExcelKind : StudentFileKind
        {
            public ExcelKind()
            {
                Extensions = new[] { ".xlsx", ".xlsm", ".xls" };   // .xls is listed so the page can say how to convert it
                HasSheets = true;
                Title = "Excel Files";
                Glyph = Theme.IcoList;
                Noun = "Excel file";
                AddFilter = "Excel workbook (*.xlsx;*.xlsm;*.xls)|*.xlsx;*.xlsm;*.xls";
                AddTitle = "Add Excel files to {0}";
                OpenTitle = "Load students from an Excel file in another folder";
                OpenTip = "Load an Excel file from another folder (a USB drive, Downloads…) without copying it here (Ctrl+O)";
                NewTitle = "New Excel File";
                NewSubtitle = "A workbook made from the Excel template: Students and Instructions sheets";
                NewTip = "Create a student workbook from the Excel template, with the standard columns (Ctrl+N)";
                AddTip = "Copy Excel workbooks from elsewhere into this folder (you can also drop them on the list)";
                EditTip = "Open the workbook in Excel to edit it (Ctrl+E)";
                DefaultTip = "List the default Excel folder in the app data folder:";
                FolderPrompt = "Folder with the student Excel files";
                NoFolderText = "No Excel folder is chosen yet.\nClick Change Folder… and pick the folder with your student Excel files.";
                EmptyFolderText = "There are no Excel files in this folder yet.\n\n" +
                                  "Click New… to create one from the template, Add Files… to copy some in, or drop .xlsx files here.";
                ChooseFolderFirst = "Choose the Excel folder first (Change Folder…).";
                OpenNowQuestion = "Open it now in Excel to fill in the Students sheet (one student per row)?";
                NoProgramText = "Is Excel, or another program for .xlsx files, installed?";
                NoIdText = "No sheet has a 'student_id' column in its first row, so the students cannot be loaded.";
            }

            public override string DefaultFolder { get { return AppSettings.DefaultExcelFolder; } }
            public override string GetFolder(AppSettings s) { return s.ExcelFolder; }
            public override void SetFolder(AppSettings s, string folder) { s.ExcelFolder = folder; }

            /// <summary>The sheet <see cref="ExcelStudentLoader.Load"/> reads: the first one with a student_id column.</summary>
            public override StudentTable Read(string path)
            {
                ExcelTable t = ExcelStudentLoader.ReadTable(path);
                return new StudentTable { Rows = NonBlank(t.Rows), Sheet = t.Sheet, Sheets = t.Sheets };
            }

            public override void Create(string path)
            {
                ExcelTemplateWriter.Write(path);
            }
        }
    }
}
