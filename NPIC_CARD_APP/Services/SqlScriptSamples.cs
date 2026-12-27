using System;
using System.Collections.Generic;
using System.IO;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Ready-made SQL scripts for the usual choices (ready to print, missing photo, not paid, one faculty, batches of 50…),
    /// written into the scripts folder (<see cref="SqlScriptStore"/>) as ordinary .sql files the user can run, change,
    /// rename or delete. They are installed once (<see cref="AppSettings.SqlSamplesVersion"/>); a file already there is
    /// never replaced, so the user's changes stay, and a deleted sample only comes back with Data › SQL Scripts › Add
    /// the sample scripts: a newer version installs only the samples added since. Names start with a topic ("Print – …", "Photo – …") so the list groups them.
    /// </summary>
    public static class SqlScriptSamples
    {
        /// <summary>Raise when samples are added, and give the new ones this number as <see cref="Sample.Since"/>: they are then installed once.</summary>
        public const int Version = 2;

        private sealed class Sample
        {
            public string Name, Description, Hint, Sql;
            public int Since = 1;   // the Version that added it
        }

        // Description = the first comment line (shown in My scripts); Hint = what to change or what the data needs.
        private static readonly Sample[] All =
        {
            new Sample
            {
                Name = "Print – Ready to print", Description = "Fully paid, has a photo, card not printed yet: the next cards to print",
                Hint = "Paid needs a fee_status column (Paid / Unpaid); without it nobody counts as paid.",
                Sql = "Paid = true AND HasPhoto = true AND Printed = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Print – Not printed yet", Description = "Students whose card is not in the print history yet",
                Sql = "Printed = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Print – Already printed", Description = "Students whose card front and back are in the print history",
                Sql = "Printed = true\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Print – Front printed, back missing", Description = "The front was printed but the back was not: print the backs",
                Sql = "FrontPrinted = true AND Printed = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Photo – Missing photo", Description = "No photo in the photo folder yet",
                Sql = "HasPhoto = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Photo – Paid but no photo", Description = "Fully paid students who still need a photo taken",
                Hint = "Needs a fee_status column (Paid / Unpaid).",
                Sql = "Paid = true AND HasPhoto = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Fee – Not fully paid", Description = "Students who have not fully paid",
                Hint = "Needs a fee_status column (Paid / Unpaid); without it every student is listed.",
                Sql = "Paid = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Gender – Female", Description = "Female students (F / ស្រី)",
                Sql = "Female = true\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Gender – Male", Description = "Male students (M / ប្រុស)",
                Sql = "Male = true\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Gender – Not given", Description = "Students whose gender is empty or not M / F",
                Sql = "Male = false AND Female = false\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Faculty – One faculty", Description = "The students of one faculty, by name",
                Hint = "Change 'IT' to the faculty as it is written in your list.",
                Sql = "faculty = 'IT'\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Faculty – Sorted by faculty and generation", Description = "Every student, by faculty, newest generation first, then by name",
                Hint = "Needs the faculty and gen_no columns.",
                Sql = "ORDER BY faculty, gen_no DESC, name_en"
            },
            new Sample
            {
                Name = "Generation – From 15 to 17", Description = "Students of generations 15, 16 and 17",
                Hint = "Change the numbers to the generations you need.",
                Sql = "gen_no BETWEEN 15 AND 17\nORDER BY gen_no, name_en"
            },
            new Sample
            {
                Name = "Batch – Rows 1 to 50", Description = "The first 50 students of the list, to print in batches",
                Hint = "For the next batch change the numbers: 51 AND 100, 101 AND 150…",
                Sql = "RowNo BETWEEN 1 AND 50"
            },
            new Sample
            {
                Name = "Name – Starts with a letter", Description = "English names that start with A",
                Hint = "Change 'A%' to another letter; '%sok%' finds names that contain sok.",
                Sql = "name_en LIKE 'A%'\nORDER BY name_en"
            },
            new Sample
            {
                Name = "Name – Missing name", Description = "Students without a Khmer or an English name: fix the list before printing",
                Hint = "Needs the name_kh and name_en columns.",
                Sql = "name_kh IS NULL OR name_en IS NULL\nORDER BY RowNo"
            },
            new Sample
            {
                Name = "Date – Born between two dates", Description = "Students born in 2004, 2005 or 2006, oldest first",
                Hint = "Change the dates (year-month-day). Needs the dob column.",
                Sql = "dob BETWEEN '2004-01-01' AND '2006-12-31'\nORDER BY dob"
            },
            new Sample
            {
                Name = "Date – Card ends before a date", Description = "Cards valid until before 1 January 2027",
                Hint = "Change the date (year-month-day). Needs the end_date column.",
                Sql = "end_date < '2027-01-01'\nORDER BY end_date, name_en"
            },
            new Sample
            {
                Name = "ID – Chosen students", Description = "Only the students whose NPIC-ID is in the list",
                Hint = "Put the IDs you need between the brackets, each in 'quotes', separated by commas.",
                Sql = "[NPIC-ID] IN ('e20200001', 'e20200002', 'e20200003')"
            },
            new Sample
            {
                Name = "RFID – No card saved", Description = "Students without a card number in the RFID file",
                Sql = "RFID IS NULL\nORDER BY name_en", Since = 2
            },
            new Sample
            {
                Name = "RFID – Card saved", Description = "Students with a card number in the RFID file",
                Sql = "RFID IS NOT NULL\nORDER BY name_en", Since = 2
            },
            new Sample
            {
                Name = "RFID – Printed but no card saved", Description = "The card is printed but its RFID number is not saved yet: tap these cards on the reader",
                Sql = "Printed = true AND RFID IS NULL\nORDER BY name_en", Since = 2
            },
            new Sample
            {
                Name = "RFID – Chosen cards", Description = "Only the students whose RFID card number is in the list",
                Hint = "Put the card numbers between the brackets, as they are written in the RFID file, each in 'quotes', separated by commas.",
                Sql = "RFID IN ('0012345678', '0012345679')", Since = 2
            }
        };

        /// <summary>Number of sample scripts.</summary>
        public static int Count
        {
            get { return All.Length; }
        }

        /// <summary>The text of each sample as it is saved: its comment lines (in the app's language), then the SQL.</summary>
        /// <param name="after">Only the samples added after this <see cref="Version"/>; 0 = all of them.</param>
        public static IEnumerable<KeyValuePair<string, string>> Scripts(int after = 0)
        {
            foreach (Sample s in All)
            {
                if (s.Since <= after) continue;
                // Lang.Translate, not Lang.T: no invisible word breaks (KhmerBreaks) in the saved file
                string text = "-- " + Lang.Translate(s.Description) + "\n" +
                              (string.IsNullOrEmpty(s.Hint) ? "" : "-- " + Lang.Translate(s.Hint) + "\n") +
                              s.Sql;
                yield return new KeyValuePair<string, string>(s.Name, text);
            }
        }

        /// <summary>
        /// Writes the samples that are not in the scripts folder; a script of the same name (perhaps changed by the user) is
        /// left as it is. Returns how many were written. Throws IOException / UnauthorizedAccessException when Windows refuses.
        /// </summary>
        /// <param name="after">Only the samples added after this <see cref="Version"/>; 0 = all of them.</param>
        public static int InstallMissing(int after = 0)
        {
            int written = 0;
            foreach (KeyValuePair<string, string> sample in Scripts(after))
            {
                if (SqlScriptStore.Exists(sample.Key)) continue;
                SqlScriptStore.Save(sample.Key, sample.Value);
                written++;
            }
            return written;
        }

        /// <summary>
        /// First start with this <see cref="Version"/>: installs the samples added since the last one, once. Quiet: when the folder cannot be
        /// written it is tried again at the next start. True when the settings changed (and should be saved).
        /// </summary>
        public static bool InstallOnce(AppSettings settings)
        {
            if (settings == null || settings.SqlSamplesVersion >= Version) return false;
            try
            {
                InstallMissing(settings.SqlSamplesVersion);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
            settings.SqlSamplesVersion = Version;
            return true;
        }
    }
}
