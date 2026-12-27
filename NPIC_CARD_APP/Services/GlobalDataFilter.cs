using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Data › SQL Data Filter…: one SQL condition over the loaded student list that the whole app then works with — the
    /// search, ◀ ▶, the Gallery, the previews, Preview &amp; PDF, the PDF Designer, RFID Cards, photo sync and the phone app
    /// all see only the students it keeps, in its ORDER BY order. The text is the same as the PDF Designer's SQL filter
    /// (<see cref="StudentSqlFilter"/>: <c>faculty = 'IT' AND HasPhoto = true ORDER BY name_en</c>); it runs in memory,
    /// nothing is sent to a database. It is saved in the settings (<see cref="AppSettings.DataFilterSql"/>,
    /// <see cref="AppSettings.DataFilterOn"/>), so it stays on for the next list loaded and after a restart.
    /// With <see cref="ByScan"/> ticked, a card scanned on the phone then narrows those students to one
    /// (<see cref="ScanId"/>, MainForm.PhoneScan.cs); only the tick is saved, not the student.
    /// </summary>
    public sealed class GlobalDataFilter
    {
        private readonly AppSettings _settings;
        private readonly Dictionary<string, bool> _hasPhoto = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private HashSet<string> _printedIds, _frontPrintedIds;   // null = print history not read yet

        public GlobalDataFilter(AppSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
            BeforeScan = new List<Student>();
        }

        /// <summary>The saved SQL text ("" = none written yet); kept while the filter is off.</summary>
        public string Sql
        {
            get { return (_settings.DataFilterSql ?? "").Trim(); }
        }

        /// <summary>The filter is in use.</summary>
        public bool On
        {
            get { return _settings.DataFilterOn && Sql.Length > 0; }
        }

        /// <summary>"Filter by phone scan" is ticked: a card scanned on the phone sets <see cref="ScanId"/>. Unticking shows everyone again.</summary>
        public bool ByScan
        {
            get { return _settings.DataFilterByScan; }
            set
            {
                _settings.DataFilterByScan = value;
                if (value) _settings.PhoneScanGlobalSearch = _settings.PhoneScanRfid = false;   // a scan does one thing
                else ScanId = null;
            }
        }

        /// <summary>NPIC-ID of the student scanned on the phone, the only one the app shows; null = no scan narrows the list.</summary>
        public string ScanId { get; private set; }

        /// <summary>The students the SQL keeps (all of them while it is off), before the phone scan narrows them.</summary>
        public List<Student> BeforeScan { get; private set; }

        /// <summary>The app works with fewer students than were loaded: by the SQL, a phone scan or both.</summary>
        public bool Narrows
        {
            get { return On || ScanId != null; }
        }

        /// <summary>Why the last <see cref="Apply"/> failed (an unknown column…), null when it worked or the filter is off.</summary>
        public string Error { get; private set; }

        /// <summary>Uses <paramref name="sql"/> from now on; null or blank turns the filter off (the last text is kept).</summary>
        public void Set(string sql)
        {
            string text = (sql ?? "").Trim();
            ScanId = null;   // another condition starts from all of its students
            if (text.Length == 0)
            {
                _settings.DataFilterOn = false;
                return;
            }
            _settings.DataFilterSql = text;
            _settings.DataFilterOn = true;
        }

        /// <summary>Turns the filter off; the SQL is kept for next time.</summary>
        public void TurnOff()
        {
            _settings.DataFilterOn = false;
            ScanId = null;
            Error = null;
        }

        /// <summary>
        /// The students of <paramref name="loaded"/> the filter keeps, in its ORDER BY order; <paramref name="loaded"/> itself
        /// when the filter is off. The photo folder and the print history are read again first, so HasPhoto and Printed are
        /// up to date. When the SQL does not fit this list nobody is kept and <see cref="Error"/> says why (rather than
        /// quietly showing every student while the user believes only some are in use). A phone scan narrows them further.
        /// </summary>
        public List<Student> Apply(List<Student> loaded)
        {
            BeforeScan = ApplySql(loaded);
            return Scan(ScanId);
        }

        /// <summary>
        /// Narrows <see cref="BeforeScan"/> to the student with this NPIC-ID (null = all of them again), without running the
        /// SQL again. A student who is not among them narrows nothing: <see cref="ScanId"/> is then null.
        /// </summary>
        public List<Student> Scan(string studentId)
        {
            string id = (studentId ?? "").Trim();
            List<Student> found = id.Length == 0 ? new List<Student>()
                : BeforeScan.Where(s => string.Equals((s.StudentId ?? "").Trim(), id, StringComparison.OrdinalIgnoreCase)).ToList();
            ScanId = found.Count > 0 ? id : null;
            return found.Count > 0 ? found : BeforeScan;
        }

        private List<Student> ApplySql(List<Student> loaded)
        {
            Error = null;
            if (loaded == null) return new List<Student>();
            if (!On) return loaded;
            Refresh();
            try
            {
                return StudentSqlFilter.Apply(Sql, loaded, Columns(loaded));
            }
            catch (SqlFilterException ex)
            {
                Error = ex.Message;
                return new List<Student>();
            }
        }

        /// <summary>Forgets what was read from the photo folder and the print history.</summary>
        public void Refresh()
        {
            _hasPhoto.Clear();
            _printedIds = null;
            _frontPrintedIds = null;
        }

        /// <summary>
        /// The columns the filter offers besides the list's own: the yes/no ones (the same rules as the PDF Designer's Filter
        /// menu) HasPhoto, Paid, Printed, FrontPrinted, Male, Female, the saved card RFID / HasRfid (<see cref="RfidColumns"/>),
        /// and StartDate / EndDate (start_date / end_date as dates, so <c>EndDate &lt; '2026-12-31'</c> compares dates even
        /// when some values of the list are not dates).
        /// </summary>
        public List<SqlFilterColumn> Columns(IEnumerable<Student> list)
        {
            bool hasFee = FeeStatus.ListHasColumn(list ?? new Student[0]);
            var columns = new List<SqlFilterColumn>
            {
                new SqlFilterColumn("HasPhoto", typeof(bool), "The photo is in the photo folder", s => HasPhoto(s)),
                new SqlFilterColumn("Paid", typeof(bool), "fee_status is fully paid", s => hasFee && FeeStatus.IsPaid(s)),
                new SqlFilterColumn("Printed", typeof(bool), "Both card sides are in the print history", s => IsPrinted(s, false)),
                new SqlFilterColumn("FrontPrinted", typeof(bool), "The front side is in the print history", s => IsPrinted(s, true)),
                new SqlFilterColumn("Male", typeof(bool), "gender is male (M / ប្រុស)", s => Gender(s) == 1),
                new SqlFilterColumn("Female", typeof(bool), "gender is female (F / ស្រី)", s => Gender(s) == 2)
            };
            columns.InsertRange(0, RfidColumns(_settings));
            columns.AddRange(DateColumns());
            return columns;
        }

        /// <summary>
        /// RFID (the card number as it is written in the RFID file, "" = no card, so <c>RFID IS NULL</c> finds the students
        /// without one) and HasRfid (yes/no). The file is read again only when it changed (<see cref="RfidSearch"/>). Also
        /// offered by the PDF Designer's SQL filter and the RFID export, so the same filter text works in all of them.
        /// </summary>
        public static List<SqlFilterColumn> RfidColumns(AppSettings settings)
        {
            return new List<SqlFilterColumn>
            {
                new SqlFilterColumn("RFID", typeof(string), "The RFID card number in the RFID file (IS NULL = no card)",
                    s => RfidSearch.CardNumber(settings, s.StudentId) ?? ""),
                new SqlFilterColumn("HasRfid", typeof(bool), "The RFID file has a card number for the student",
                    s => RfidSearch.CardNumber(settings, s.StudentId) != null)
            };
        }

        /// <summary>
        /// StartDate and EndDate: start_date / end_date as dates (<see cref="StudentDates"/>), so
        /// <c>EndDate &lt; '2026-12-31'</c> compares dates even when some values of the list are not dates. An empty end_date
        /// is start_date + 4 years (បរិញ្ញាបត្រ) or + 2 years (ជាន់ខ្ពស់). Also offered by the PDF Designer's SQL filter, so the
        /// same filter text works in both.
        /// </summary>
        public static List<SqlFilterColumn> DateColumns()
        {
            return new List<SqlFilterColumn>
            {
                new SqlFilterColumn("StartDate", typeof(DateTime),
                    "start_date as a date: StartDate >= '2025-01-01' (IS NULL = empty or not a date)", s => StudentDates.Start(s)),
                new SqlFilterColumn("EndDate", typeof(DateTime),
                    "end_date as a date; empty = start_date + 4 years (bachelor) or + 2 years (higher diploma): EndDate < '2026-12-31'",
                    s => StudentDates.End(s))
            };
        }

        /// <summary>The SQL on one short line, for the status bar, the menu and tooltips.</summary>
        public string Short(int max = 60)
        {
            string one = Regex.Replace(Sql, @"\s+", " ").Trim();
            return one.Length > max ? one.Substring(0, max - 1) + "…" : one;
        }

        // ===================== Computed columns =====================

        /// <summary>{NPIC-ID}.jpg / .png… is in the photo folder (Settings), as on the card.</summary>
        private bool HasPhoto(Student s)
        {
            string id = (s.StudentId ?? "").Trim();
            if (id.Length == 0) return false;
            bool has;
            if (!_hasPhoto.TryGetValue(id, out has))
                _hasPhoto[id] = has = CardRenderer.FindPhoto((_settings.PhotoFolder ?? "").Trim(), id) != null;
            return has;
        }

        /// <summary>Both card sides (or, with <paramref name="frontOnly"/>, the front side) are in the print history.</summary>
        private bool IsPrinted(Student s, bool frontOnly)
        {
            LoadPrintHistory();
            string id = (s.StudentId ?? "").Trim();
            return (frontOnly ? _frontPrintedIds : _printedIds).Contains(id);
        }

        private void LoadPrintHistory()
        {
            if (_printedIds != null && _frontPrintedIds != null) return;
            _printedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _frontPrintedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (IGrouping<string, PrintRecord> g in PrintHistory.Load().GroupBy(r => (r.StudentId ?? "").Trim(), StringComparer.OrdinalIgnoreCase))
                {
                    if (g.Key.Length == 0) continue;
                    bool front = g.Any(r => r.IsFront);
                    if (front) _frontPrintedIds.Add(g.Key);
                    if (front && g.Any(r => r.IsBack)) _printedIds.Add(g.Key);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                // Unreadable history: nobody counts as printed
            }
        }

        /// <summary>1 = male, 2 = female, 0 = not given.</summary>
        private static int Gender(Student s)
        {
            string g = KhmerText.Gender(s.Gender).Trim();
            if (g == "ប្រុស" || g == "ប") return 1;
            if (g == "ស្រី" || g == "ស") return 2;
            return 0;
        }
    }
}
