using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Excel workbooks and CSV files dragged from Explorer onto the main window load the student list, as Load Students
    /// on the Excel Files / CSV Files page does: one file is loaded and remembered for the next start, several files are
    /// loaded together as one list (a student whose NPIC-ID is in an earlier file is left out).
    /// The drag itself is handled by MainForm.PhotoDrop.cs: its overlay shows what the drop will do.
    /// </summary>
    public partial class MainForm
    {
        private static readonly string[] StudentListExtensions = { ".xlsx", ".xlsm", ".xls", ".csv" };

        /// <summary>The dropped files that are student lists (Excel or CSV) and exist, in the order they were dragged.</summary>
        private static string[] StudentListFiles(string[] files)
        {
            return files.Where(f => StudentListExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())
                                    && !Path.GetFileName(f).StartsWith("~$", StringComparison.Ordinal)   // Excel's lock file
                                    && File.Exists(f))
                        .ToArray();
        }

        /// <summary>Fills in <paramref name="plan"/> for loading the student lists <paramref name="lists"/>.</summary>
        private PhotoDropPlan PlanStudentFiles(PhotoDropPlan plan, string[] lists)
        {
            plan.Ok = plan.StudentFiles = true;
            plan.Files = lists;
            plan.Glyph = Theme.IcoDownload;
            plan.Title = lists.Length == 1
                ? Lang.F("Drop to import students from {0}", Path.GetFileName(lists[0]))
                : Lang.F("Drop to import students from {0} files", lists.Length);
            string replaces = _loaded.Count == 0
                ? ""
                : Lang.F(" · asks before replacing the {0} student(s) loaded now", _loaded.Count);
            plan.Detail = (lists.Length == 1
                ? Lang.T("Excel or CSV student list")
                : Lang.T("Loaded as one list; a student already in an earlier file is left out")) + replaces;
            return plan;
        }

        /// <summary>Loads the dropped student lists (runs after the overlay has faded out).</summary>
        private void ImportDroppedStudentFiles(string[] lists)
        {
            if (!Allow(Permission.ImportData)) return;   // MainForm.Roles.cs
            if (IsDisposed || lists == null || lists.Length == 0) return;
            if (_loaded.Count > 0)
            {
                string from = lists.Length == 1
                    ? Path.GetFileName(lists[0])
                    : Lang.F("{0} files", lists.Length);
                string text = Lang.F("Replace the {0} student(s) loaded now ({1}) with the students of {2}?",
                                  _loaded.Count, _source, from) +
                              "\n\n" + Lang.T("The file(s) they came from are not changed: you can load them again later.");
                if (AppDialog.Show(this, text, Lang.T("Import students"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    SetStatus(Lang.T("Import cancelled: the loaded students were kept"));
                    return;
                }
            }
            CancelAutoLoad();   // a start-up load from the API / SQL Server finishing later must not replace the dropped list
            UseWaitCursor = true;
            try
            {
                if (lists.Length == 1) LoadStudents(lists[0]);
                else LoadStudents(lists.ToList());
            }
            finally
            {
                UseWaitCursor = false;
            }
        }
    }
}
