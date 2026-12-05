using System;

namespace NPIC_CARD_APP.Rendering
{
    /// <summary>
    /// Khmer lunar calendar (ចន្ទគតិ, Chhankitek rules — the same method as the momentkh library):
    /// 16-Dec-2024 → "ថ្ងៃចន្ទ ១រោច ខែមិគសិរ ឆ្នាំរោង ឆស័ក ព.ស ២៥៦៨". Works for dates from 1 January 1900.
    /// </summary>
    public static class KhmerLunar
    {
        // Lunar months, in the order the calculation uses (មិគសិរ = 0 … កត្តិក = 11, then the two leap months).
        private const int Jesth = 6, Asadh = 7, Srap = 8, Kadeuk = 11, Pathamasadh = 12, Tutiyasadh = 13, Pisakh = 5, Boss = 1;

        private static readonly string[] MonthNames =
        {
            "មិគសិរ", "បុស្ស", "មាឃ", "ផល្គុន", "ចេត្រ", "ពិសាខ", "ជេស្ឋ", "អាសាឍ",
            "ស្រាពណ៍", "ភទ្របទ", "អស្សុជ", "កត្តិក", "បឋមាសាឍ", "ទុតិយាសាឍ"
        };

        private static readonly string[] Animals =
        {
            "ជូត", "ឆ្លូវ", "ខាល", "ថោះ", "រោង", "ម្សាញ់", "មមី", "មមែ", "វក", "រកា", "ច", "កុរ"
        };

        private static readonly string[] Saks =
        {
            "សំរឹទ្ធិស័ក", "ឯកស័ក", "ទោស័ក", "ត្រីស័ក", "ចត្វាស័ក", "បញ្ចស័ក", "ឆស័ក", "សប្តស័ក", "អដ្ឋស័ក", "នព្វស័ក"
        };

        private static readonly string[] WeekDays = { "អាទិត្យ", "ចន្ទ", "អង្គារ", "ពុធ", "ព្រហស្បតិ៍", "សុក្រ", "សៅរ៍" };

        /// <summary>1 January 1900 was ១កើត ខែបុស្ស: every date is counted from it.</summary>
        private static readonly DateTime Epoch = new DateTime(1900, 1, 1);

        /// <summary>
        /// Full lunar date, e.g. "ថ្ងៃចន្ទ ១រោច ខែមិគសិរ ឆ្នាំរោង ឆស័ក ព.ស ២៥៦៨"; "" before 1900.
        /// The animal year changes at Khmer New Year (taken as 14 April) and the ស័ក at ថ្ងៃឡើងស័ក (taken as 16 April).
        /// </summary>
        public static string Format(DateTime date)
        {
            date = date.Date;
            int month, day;
            if (!Find(date, out month, out day)) return "";
            string dayText = day < 15 ? KhmerText.Digits((day + 1).ToString()) + "កើត"
                                      : KhmerText.Digits((day - 14).ToString()) + "រោច";
            return "ថ្ងៃ" + WeekDays[(int)date.DayOfWeek] + " " + dayText + " ខែ" + MonthNames[month] +
                   " ឆ្នាំ" + Animals[AnimalIndex(date)] + " " + Saks[SakIndex(date)] +
                   " ព.ស " + KhmerText.Digits(BuddhistYear(date).ToString());
        }

        /// <summary>
        /// Lunar month (index into the month names) and day (0–14 = ១–១៥កើត, 15–29 = ១–១៥រោច) of <paramref name="date"/>.
        /// False before 1900.
        /// </summary>
        public static bool Find(DateTime date, out int month, out int day)
        {
            date = date.Date;
            month = Boss;
            day = 0;
            if (date < Epoch) return false;
            DateTime start = Epoch;
            while (true)
            {
                int length = DaysInMonth(month, MaybeBuddhistYear(start));
                if (date < start.AddDays(length))
                {
                    day = (int)(date - start).TotalDays;
                    return true;
                }
                start = start.AddDays(length);
                month = NextMonth(month, MaybeBuddhistYear(start));
            }
        }

        /// <summary>Buddhist Era year: it changes the day after Visak Bochea (១៥កើត ខែពិសាខ).</summary>
        public static int BuddhistYear(DateTime date)
        {
            DateTime visak = VisakBochea(date.Year);
            return date.Date > visak ? date.Year + 544 : date.Year + 543;
        }

        /// <summary>Visak Bochea (១៥កើត ខែពិសាខ) of a Gregorian year.</summary>
        public static DateTime VisakBochea(int year)
        {
            // Visak Bochea is between April and early June: find the start of ខែពិសាខ that year.
            DateTime d = new DateTime(year, 4, 1);
            int month, day;
            if (!Find(d, out month, out day)) return new DateTime(year, 5, 15);
            DateTime monthStart = d.AddDays(-day);
            while (month != Pisakh)
            {
                monthStart = monthStart.AddDays(DaysInMonth(month, MaybeBuddhistYear(monthStart)));
                month = NextMonth(month, MaybeBuddhistYear(monthStart));
            }
            return monthStart.AddDays(14);
        }

        private static int AnimalIndex(DateTime date)
        {
            int be = date.Month < 4 || (date.Month == 4 && date.Day < 14) ? date.Year + 543 : date.Year + 544;
            return (be + 4) % 12;
        }

        private static int SakIndex(DateTime date)
        {
            int be = date.Month < 4 || (date.Month == 4 && date.Day < 16) ? date.Year + 543 : date.Year + 544;
            return (be - 1182) % 10;   // ចុល្លសករាជ
        }

        /// <summary>BE year used for the month rules: January–April belong to the previous one.</summary>
        private static int MaybeBuddhistYear(DateTime date)
        {
            return date.Month <= 4 ? date.Year + 543 : date.Year + 544;
        }

        private static int DaysInMonth(int month, int beYear)
        {
            if (month == Jesth && IsLeapDay(beYear)) return 30;
            if (month == Pathamasadh || month == Tutiyasadh) return 30;
            return month % 2 == 0 ? 29 : 30;
        }

        private static int NextMonth(int month, int beYear)
        {
            switch (month)
            {
                case Jesth: return IsLeapMonth(beYear) ? Pathamasadh : Asadh;
                case Pathamasadh: return Tutiyasadh;
                case Tutiyasadh: return Srap;
                case Kadeuk: return 0;   // មិគសិរ
                default: return month + 1;
            }
        }

        // ---- Chhankitek leap rules ----

        private static long Aharkun(int beYear)
        {
            return (beYear * 292207L + 499) / 800 + 4;
        }

        private static long Kromthupul(int beYear)
        {
            return 800 - (beYear * 292207L + 499) % 800;
        }

        private static bool IsSolarLeap(int beYear)
        {
            return Kromthupul(beYear) <= 207;
        }

        private static long Avoman(int beYear)
        {
            return (11 * Aharkun(beYear) + 25) % 692;
        }

        private static long Bodithey(int beYear)
        {
            long ahk = Aharkun(beYear);
            return ((11 * ahk + 25) / 692 + ahk + 29) % 30;
        }

        /// <summary>0 = normal, 1 = leap month, 2 = leap day, 3 = both (before the protetin correction).</summary>
        private static int BoditheyLeap(int beYear)
        {
            long avoman = Avoman(beYear);
            long bodithey = Bodithey(beYear);

            bool monthLeap = bodithey >= 25 || bodithey <= 5;
            bool dayLeap;
            if (IsSolarLeap(beYear)) dayLeap = avoman <= 126;
            else dayLeap = avoman <= 137 && Avoman(beYear + 1) != 0;   // 137 followed by 0 is a normal year

            if (bodithey == 25 && Bodithey(beYear + 1) == 5) monthLeap = false;   // 25 then 5: only 5 is a leap month
            if (bodithey == 24 && Bodithey(beYear + 1) == 6) monthLeap = true;    // 24 then 6: 24 is a leap month

            if (monthLeap && dayLeap) return 3;
            if (monthLeap) return 1;
            if (dayLeap) return 2;
            return 0;
        }

        /// <summary>0 = normal, 1 = leap month, 2 = leap day (never both in one year).</summary>
        private static int ProtetinLeap(int beYear)
        {
            int b = BoditheyLeap(beYear);
            if (b == 3) return 1;
            if (b == 1 || b == 2) return b;
            return BoditheyLeap(beYear - 1) == 3 ? 2 : 0;   // the leap day moves to the year after a "both" year
        }

        private static bool IsLeapMonth(int beYear)
        {
            return ProtetinLeap(beYear) == 1;
        }

        private static bool IsLeapDay(int beYear)
        {
            return ProtetinLeap(beYear) == 2;
        }
    }
}
