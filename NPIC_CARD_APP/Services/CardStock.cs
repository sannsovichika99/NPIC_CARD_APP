using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>The things kept in stock for the cards.</summary>
    public enum StockItem
    {
        /// <summary>Card lanyards (ខ្សែរកាត).</summary>
        Lanyard,
        /// <summary>Card holders / sleeves (សំបកកាត).</summary>
        Holder,
        /// <summary>Blank cards, nothing printed yet (កាតមិនទាន់ព្រីន).</summary>
        Blank,
        /// <summary>Cards with the back printed, waiting for the student's front (កាតព្រីនខាងក្រោយ).</summary>
        BackPrinted
    }

    /// <summary>One change of the stock: cards received, backs printed, a stock count, damaged cards…</summary>
    public sealed class StockEntry
    {
        public DateTime At { get; set; }
        public StockItem Item { get; set; }
        /// <summary>How many came in (positive) or went out (negative).</summary>
        public int Change { get; set; }
        public string Note { get; set; }
        public string User { get; set; }
    }

    /// <summary>What is in stock now: the changes of the ledger, less what the students already received.</summary>
    public sealed class StockSummary
    {
        public int Lanyards, Holders, Blank, BackPrinted;
        /// <summary>Cards finished (front + back printed) and received by the student: the Complete check of the students.</summary>
        public int Finished;

        public int Of(StockItem item)
        {
            switch (item)
            {
                case StockItem.Lanyard: return Lanyards;
                case StockItem.Holder: return Holders;
                case StockItem.Blank: return Blank;
                default: return BackPrinted;
            }
        }
    }

    /// <summary>
    /// Card Stock (Report menu): lanyards, holders, blank cards and back-printed cards, kept as a ledger of changes in
    /// card-stock.csv in the data folder of the workspace in use (UTF-8 with BOM, backed up with the rest of the data folder).
    /// A card received by a student is not written here: every student ticked Complete (<see cref="ContactLog"/>) takes a
    /// back-printed card, and the lanyard / holder chosen in the popup when ticking, so clearing the tick puts them back.
    /// </summary>
    public static class CardStock
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private static readonly string[] Columns = { "Date", "Item", "Change", "Note", "User" };
        private static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        /// <summary>Every item, in the order the page shows them.</summary>
        public static readonly StockItem[] Items = { StockItem.Lanyard, StockItem.Holder, StockItem.Blank, StockItem.BackPrinted };

        /// <summary>
        /// What a student can receive with the card, chosen in the Complete popup. The card itself (a back-printed card) is not
        /// a choice: every student ticked Complete always takes one.
        /// </summary>
        public static readonly StockItem[] ChoiceItems = { StockItem.Lanyard, StockItem.Holder };

        private const string NoneCode = "none";

        /// <summary>
        /// What a student ticked Complete received: always the back-printed card, plus the items chosen in the popup (a lanyard
        /// and a holder for a record saved before the popup, with no Received value). Empty when the student is not complete.
        /// </summary>
        public static List<StockItem> ReceivedItems(ContactRecord c)
        {
            var list = new List<StockItem>();
            if (c == null || !c.Complete) return list;
            list.Add(StockItem.BackPrinted);
            if (string.IsNullOrWhiteSpace(c.Received)) { list.AddRange(ChoiceItems); return list; }
            foreach (string code in c.Received.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                StockItem item;
                if (TryParseItem(code, out item) && ChoiceItems.Contains(item) && !list.Contains(item)) list.Add(item);
            }
            return list;
        }

        /// <summary>The <see cref="ContactRecord.Received"/> value for the chosen items ("none" when none was chosen).</summary>
        public static string ReceivedCode(IEnumerable<StockItem> items)
        {
            List<string> codes = ChoiceItems.Where(i => items != null && items.Contains(i)).Select(CodeOf).ToList();
            return codes.Count == 0 ? NoneCode : string.Join(";", codes);
        }

        public static string FilePath
        {
            get { return Path.Combine(DataWorkspace.DataFolder, "card-stock.csv"); }
        }

        /// <summary>English name of an item (the key of its Khmer text).</summary>
        public static string NameOf(StockItem item)
        {
            switch (item)
            {
                case StockItem.Lanyard: return "Card lanyards";
                case StockItem.Holder: return "Card holders";
                case StockItem.Blank: return "Blank cards";
                default: return "Back-printed cards";
            }
        }

        private static string CodeOf(StockItem item)
        {
            switch (item)
            {
                case StockItem.Lanyard: return "lanyard";
                case StockItem.Holder: return "holder";
                case StockItem.Blank: return "blank";
                default: return "back-printed";
            }
        }

        private static bool TryParseItem(string code, out StockItem item)
        {
            foreach (StockItem i in Items)
                if (string.Equals(CodeOf(i), (code ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) { item = i; return true; }
            item = StockItem.Lanyard;
            return false;
        }

        /// <summary>Every change, oldest first. Empty when the file is not there yet; lines that cannot be read are skipped.</summary>
        public static List<StockEntry> Load()
        {
            var list = new List<StockEntry>();
            string path = FilePath;
            if (!File.Exists(path)) return list;

            string text;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                text = reader.ReadToEnd();

            bool header = true;
            foreach (string line in text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (header) { header = false; continue; }
                List<string> v = CsvStudentLoader.ParseLine(line);
                DateTime at;
                StockItem item;
                int change;
                if (!DateTime.TryParseExact(Get(v, 0).Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) continue;
                if (!TryParseItem(Get(v, 1), out item)) continue;
                if (!int.TryParse(Get(v, 2).Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out change)) continue;
                list.Add(new StockEntry { At = at, Item = item, Change = change, Note = Get(v, 3), User = Get(v, 4) });
            }
            list.Sort((a, b) => a.At.CompareTo(b.At));
            return list;
        }

        /// <summary>Adds the changes to the ledger (read, add, write the whole file again).</summary>
        public static void Add(IEnumerable<StockEntry> entries)
        {
            List<StockEntry> all = Load();
            all.AddRange(entries.Where(e => e != null && e.Change != 0));
            Save(all);
        }

        /// <summary>Writes every change to a temp file, then replaces the file with it.</summary>
        public static void Save(IEnumerable<StockEntry> entries)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(",", Columns)).Append("\r\n");
            foreach (StockEntry e in entries.Where(e => e != null).OrderBy(e => e.At))
            {
                sb.Append(e.At.ToString(DateFormat, CultureInfo.InvariantCulture)).Append(',')
                  .Append(CodeOf(e.Item)).Append(',')
                  .Append(e.Change.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(Escape(OneLine(e.Note))).Append(',')
                  .Append(Escape(e.User ?? "")).Append("\r\n");
            }

            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, sb.ToString(), Utf8Bom);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        /// <summary>
        /// The stock now: the ledger's changes per item, less what every student ticked Complete in <paramref name="contacts"/>
        /// received (<see cref="ReceivedItems"/>). Finished = the students ticked Complete.
        /// </summary>
        public static StockSummary Summarize(IEnumerable<StockEntry> ledger, IEnumerable<ContactRecord> contacts)
        {
            var s = new StockSummary();
            foreach (StockEntry e in ledger ?? Enumerable.Empty<StockEntry>()) Add(s, e.Item, e.Change);
            foreach (ContactRecord c in contacts ?? Enumerable.Empty<ContactRecord>())
            {
                if (c == null || !c.Complete) continue;
                s.Finished++;
                foreach (StockItem item in ReceivedItems(c)) Add(s, item, -1);
            }
            return s;
        }

        private static void Add(StockSummary s, StockItem item, int change)
        {
            switch (item)
            {
                case StockItem.Lanyard: s.Lanyards += change; break;
                case StockItem.Holder: s.Holders += change; break;
                case StockItem.Blank: s.Blank += change; break;
                default: s.BackPrinted += change; break;
            }
        }

        /// <summary>The stock now, read from both files. Throws the file errors of either.</summary>
        public static StockSummary Current()
        {
            return Summarize(Load(), ContactLog.Load().Values);
        }

        private static string Get(List<string> values, int i) { return i < values.Count ? values[i] ?? "" : ""; }

        private static string OneLine(string value)
        {
            return string.Join(" ", (value ?? "").Split(new[] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
        }

        private static string Escape(string value)
        {
            value = value ?? "";
            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
