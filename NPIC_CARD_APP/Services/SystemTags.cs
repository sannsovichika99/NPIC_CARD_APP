using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The default tags Card Studio adds by itself. They are in the tag list of every workspace, after the user's own tags:
    ///   rfid    — the student has a saved RFID card: added when the card is scanned, and to everyone who already has one.
    ///             Removed when the card is deleted.
    ///   printed — a side of the card was sent to the printer.
    ///   success — the print job finished in the printer without being cancelled (<see cref="Printing.PrintJobWatcher"/>).
    ///   today   — the card was printed today: removed once the day is over.
    /// A default tag taken out of the tag list (Active unticked) is no longer added.
    /// </summary>
    public static class SystemTags
    {
        public const string Rfid = "rfid", Success = "success", Printed = "printed", Today = "today";

        /// <summary>The definitions a tag list starts with, in order; the ID is given by <see cref="StudentTags"/>.</summary>
        internal static IEnumerable<TagDefinition> Definitions()
        {
            yield return Define(Rfid, "The student has an RFID card (added after the card is scanned)", 0x25, 0x63, 0xEB);
            yield return Define(Success, "The card was printed successfully (the print job finished)", 0x16, 0xA3, 0x4A);
            yield return Define(Printed, "The card was sent to the printer", 0x93, 0x33, 0xEA);
            yield return Define(Today, "The card was printed today (removed when the day is over)", 0xEA, 0x58, 0x0C);
        }

        private static TagDefinition Define(string name, string description, int r, int g, int b)
        {
            return new TagDefinition { TagName = name, TagDescription = Lang.T(description), TagColor = Color.FromArgb(r, g, b) };
        }

        internal static bool IsDefault(string tag)
        {
            return new[] { Rfid, Success, Printed, Today }.Contains(tag, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Adds those of <paramref name="tags"/> that are active in the tag list to the students.</summary>
        public static void Add(IEnumerable<StudentTagTarget> students, params string[] tags)
        {
            List<string> active = Active(tags);
            if (active.Count > 0) StudentTags.Apply(students, active, new string[0]);
        }

        /// <summary>Takes <paramref name="tag"/> off the students.</summary>
        public static void Remove(IEnumerable<string> studentIds, string tag)
        {
            StudentTags.Apply(studentIds.Select(id => new StudentTagTarget { StudentId = id }), null, new[] { tag });
        }

        /// <summary>
        /// Brings the tags up to date: "today" is taken off every student without a card printed today, "rfid" is added to every
        /// student with a card in the RFID file, and the default tags are saved in the tag list when they are not there yet.
        /// Returns true when a student's tags changed. Throws when a file cannot be read or is open in Excel: nothing is taken
        /// off then, call it again later.
        /// </summary>
        public static bool Sync(string rfidPath)
        {
            List<StudentTagTarget> cards = Active(Rfid).Count == 0 ? new List<StudentTagTarget>()
                : RfidCardWriter.Load(rfidPath)
                    .Where(r => !string.IsNullOrWhiteSpace(r.StudentId) && !string.IsNullOrWhiteSpace(r.RfidUid))
                    .Select(r => new StudentTagTarget { StudentId = r.StudentId.Trim(), NameKh = r.NameKh, NameEn = r.NameEn }).ToList();

            Dictionary<string, StudentTagEntry> before = StudentTags.Load();
            bool changed = false;

            if (before.Values.Any(e => e.Has(Today)) && StudentTags.RemoveWhere(Today, StudentsNotPrintedToday) > 0) changed = true;

            List<StudentTagTarget> untagged = cards.Where(c =>
            {
                StudentTagEntry e;
                return !before.TryGetValue(c.StudentId, out e) || !e.Has(Rfid);
            }).ToList();
            if (untagged.Count > 0)
            {
                Add(untagged, Rfid);
                changed = true;
            }

            StudentTags.SaveDefaults();
            return changed;
        }

        /// <summary>
        /// Called while the tags file is locked. A print is written to the history before its tag, so every student who was
        /// tagged on any PC is already in the history read here.
        /// </summary>
        private static Func<string, bool> StudentsNotPrintedToday()
        {
            var printed = new HashSet<string>(
                PrintHistory.Load().Where(r => r.PrintedAt.Date == DateTime.Today).Select(r => (r.StudentId ?? "").Trim()),
                StringComparer.OrdinalIgnoreCase);
            return id => !printed.Contains(id);
        }

        /// <summary>Those of <paramref name="tags"/> that are active, spelled as in the tag list.</summary>
        private static List<string> Active(params string[] tags)
        {
            return StudentTags.LoadTagList().Where(t => tags.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();
        }
    }
}
