using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// One thing the team shares, as every PC of the team knows it. The first letter of the key is its kind:
    ///   P — a printed card side, H — a row of the RFID card history: only ever added (<see cref="IsLog"/>);
    ///   R — the RFID card of a student, T — one tag of one student, D — a tag of the tag list: the newest change wins.
    /// </summary>
    internal sealed class TeamItem
    {
        public const char Sep = '\u001F';

        public string Key;
        /// <summary>The fields, joined by <see cref="Sep"/>; null = deleted. Not kept for a log item: the CSV file has it.</summary>
        public string Value;
        /// <summary>When it was changed, in milliseconds of the local time (the CSV files have local times too).</summary>
        public long Stamp;
        /// <summary>Computer that changed it.</summary>
        public string By;
        /// <summary>Host: its number in the order the host learnt of the changes. A member asks for those after the last it has.</summary>
        public long Seq;
        /// <summary>Member: changed here and not sent to the host yet.</summary>
        public bool Dirty;

        public char Kind { get { return Key[0]; } }
        public bool IsLog { get { return Kind == 'P' || Kind == 'H'; } }

        /// <summary>Of two changes the PCs made without knowing of each other, the later one wins; the same one on every PC.</summary>
        public bool IsNewerThan(TeamItem other)
        {
            return Stamp != other.Stamp ? Stamp > other.Stamp : string.CompareOrdinal(By, other.By) > 0;
        }

        /// <summary>Same content? Who changed a tag, and the student's name beside it, do not count.</summary>
        public static bool Same(char kind, string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (kind == 'R') return a == b;
            int fields = kind == 'T' ? 2 : 4;
            string[] x = a.Split(Sep), y = b.Split(Sep);
            for (int i = kind == 'T' ? 1 : 0; i < fields; i++)
                if (x[i] != y[i]) return false;
            return true;
        }
    }

    /// <summary>A PC of the team, as the host keeps it.</summary>
    public sealed class TeamMember
    {
        public string Id, Computer, User;
        public DateTime LastSeenUtc;
        public bool IsHost;
        public bool Online;
    }

    /// <summary>
    /// team-sync.txt in the data folder of the workspace: what this PC and the team both know. The difference between this and
    /// the CSV files is what was changed here since the last sync, also with Excel. Losing it does no harm: this PC then
    /// starts again like one that just joined (everything is put together, the newest change wins, nothing is deleted).
    /// </summary>
    internal sealed class TeamState
    {
        public const string FileName = "team-sync.txt";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public Guid TeamId;
        /// <summary>A new one whenever the host starts its numbering again: the members then send everything they have.</summary>
        public string Epoch = "";
        /// <summary>Host: the last number given. Member: the last number received.</summary>
        public long Seq;
        /// <summary>The RFID file the cards were read from.</summary>
        public string RfidPath = "";
        public readonly Dictionary<string, TeamItem> Items = new Dictionary<string, TeamItem>(StringComparer.Ordinal);
        public readonly Dictionary<string, TeamMember> Members = new Dictionary<string, TeamMember>(StringComparer.Ordinal);
        /// <summary>PCs the host removed: refused until they join again with the code.</summary>
        public readonly HashSet<string> Removed = new HashSet<string>(StringComparer.Ordinal);

        public static string FilePath { get { return Path.Combine(DataWorkspace.DataFolder, FileName); } }

        /// <summary>Forgets what the team knows, not who is in it.</summary>
        public void Reset()
        {
            Items.Clear();
            Seq = 0;
            Epoch = Guid.NewGuid().ToString("N");
        }

        /// <summary>The saved state of this team, or an empty one: none saved, another team's, or damaged.</summary>
        public static TeamState Load(Guid teamId)
        {
            var s = new TeamState { TeamId = teamId };
            s.Reset();
            if (!File.Exists(FilePath)) return s;
            var read = new TeamState();
            try
            {
                foreach (string line in File.ReadLines(FilePath, Utf8))
                {
                    string[] f = line.Split('\t');
                    switch (f[0])
                    {
                        case "#team":
                            read.TeamId = Guid.Parse(f[1]);
                            if (read.TeamId != teamId) return s;
                            break;
                        case "#epoch": read.Epoch = f[1]; break;
                        case "#seq": read.Seq = Long(f[1]); break;
                        case "#rfid": read.RfidPath = Unescape(f[1]); break;
                        case "#removed": read.Removed.Add(f[1]); break;
                        case "#member":
                            read.Members[f[1]] = new TeamMember
                            {
                                Id = f[1], Computer = Unescape(f[2]), User = Unescape(f[3]), LastSeenUtc = new DateTime(Long(f[4]), DateTimeKind.Utc)
                            };
                            break;
                        case "#end": return read.TeamId == teamId ? read : s;
                        default:
                            var item = new TeamItem
                            {
                                Key = Unescape(f[0]), Stamp = Long(f[1]), By = Unescape(f[2]), Seq = Long(f[3]), Dirty = f[4] == "1",
                                Value = f.Length > 5 ? Unescape(f[5]) : null
                            };
                            read.Items[item.Key] = item;
                            break;
                    }
                }
            }
            catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is OverflowException ||
                                       ex is ArgumentException) { }
            return s;   // no "#end": cut off
        }

        public void Save()
        {
            string tmp = FilePath + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var w = new StreamWriter(fs, Utf8) { NewLine = "\n" })
            {
                w.WriteLine("#team\t" + TeamId.ToString("N"));
                w.WriteLine("#epoch\t" + Epoch);
                w.WriteLine("#seq\t" + Num(Seq));
                w.WriteLine("#rfid\t" + Escape(RfidPath));
                foreach (TeamMember m in Members.Values)
                    w.WriteLine("#member\t" + m.Id + "\t" + Escape(m.Computer) + "\t" + Escape(m.User) + "\t" + Num(m.LastSeenUtc.Ticks));
                foreach (string id in Removed) w.WriteLine("#removed\t" + id);
                foreach (TeamItem i in Items.Values)
                    w.WriteLine(Escape(i.Key) + "\t" + Num(i.Stamp) + "\t" + Escape(i.By) + "\t" + Num(i.Seq) + "\t" + (i.Dirty ? "1" : "0") +
                                (i.Value == null ? "" : "\t" + Escape(i.Value)));
                w.WriteLine("#end");
                w.Flush();
                fs.Flush(true);
            }
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }

        public static void Delete()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }

        private static string Num(long n) { return n.ToString(CultureInfo.InvariantCulture); }
        private static long Long(string s) { return long.Parse(s, CultureInfo.InvariantCulture); }

        private static string Escape(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");
        }

        private static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] != '\\' || i + 1 == s.Length) { sb.Append(s[i]); continue; }
                char c = s[++i];
                sb.Append(c == 't' ? '\t' : c == 'n' ? '\n' : c == 'r' ? '\r' : c);
            }
            return sb.ToString();
        }
    }

    /// <summary>How much of other PCs' work was written to the files of this PC.</summary>
    public sealed class TeamChanges
    {
        public int Prints, Cards, Tags;

        public bool Any { get { return Prints + Cards + Tags > 0; } }

        internal void Count(TeamItem item)
        {
            if (item.Kind == 'P') Prints++;
            else if (item.Kind == 'R') Cards++;
            else if (item.Kind == 'T' || item.Kind == 'D') Tags++;
        }

        public string Describe()
        {
            var parts = new List<string>();
            if (Prints > 0) parts.Add(Lang.F("{0} printed card side(s)", Prints));
            if (Cards > 0) parts.Add(Lang.F("{0} RFID card(s)", Cards));
            if (Tags > 0) parts.Add(Lang.F("{0} tag change(s)", Tags));
            return string.Join(", ", parts);
        }
    }

    /// <summary>
    /// Keeps the print history, student tags and RFID cards of this PC the same as the team's. It finds the changes made here
    /// by comparing the CSV files with <see cref="TeamState"/>, and writes the changes of the others into them. The files are
    /// always written before the state: when a file is open in Excel nothing is taken as done, and it is tried again later.
    /// <para>Print history deleted on one PC stays on the others, and does not come back on that PC.</para>
    /// Not thread-safe: <see cref="TeamLink"/> uses it under one lock.
    /// </summary>
    internal sealed class TeamSync
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private const char Sep = TeamItem.Sep;

        private readonly bool _host;
        private readonly string _computer;
        private readonly Func<string> _rfidPath;
        /// <summary>Content of the log items (P, H) by key, as last read from the files.</summary>
        private readonly Dictionary<string, string> _logs = new Dictionary<string, string>(StringComparer.Ordinal);
        private string _filesRead;   // times and sizes of the files at the last Scan

        public TeamState State { get; private set; }

        public TeamSync(Guid teamId, bool host, string computer, Func<string> rfidPath)
        {
            _host = host;
            _computer = computer;
            _rfidPath = rfidPath;
            State = TeamState.Load(teamId);
        }

        // ===================== What changed on this PC =====================

        private sealed class Local { public string Value; public long Stamp; }

        /// <summary>Brings the state up to date with the files. True when something was changed here. Throws when a file cannot be read.</summary>
        public bool Scan()
        {
            string rfidPath = _rfidPath();
            string files = FileTimes(PrintHistory.FilePath, StudentTags.FilePath, StudentTags.DefinitionPath, rfidPath,
                RfidCardWriter.HistoryPath(rfidPath));
            if (files == _filesRead) return false;

            string rfidFolder = Path.GetDirectoryName(rfidPath);
            if (!string.IsNullOrEmpty(rfidFolder) && !Directory.Exists(rfidFolder) && !string.IsNullOrEmpty(State.RfidPath))
                throw new IOException(Lang.F("The folder of the RFID file is not available: {0}", rfidFolder));

            // Another RFID file was chosen, or a file is gone: that is not "every card was deleted". Start again like a new PC.
            bool otherFile = State.RfidPath.Length > 0 && !string.Equals(State.RfidPath, rfidPath, StringComparison.OrdinalIgnoreCase);
            if (otherFile || (!File.Exists(rfidPath) && HasLive('R')) || (!File.Exists(StudentTags.FilePath) && HasLive('T')))
                State.Reset();

            Dictionary<string, Local> here = ReadFiles(rfidPath);
            bool changed = false;
            long now = ToStamp(DateTime.Now);
            foreach (KeyValuePair<string, Local> p in here)
            {
                TeamItem known;
                State.Items.TryGetValue(p.Key, out known);
                char kind = p.Key[0];
                if (kind == 'P' || kind == 'H')
                {
                    if (known == null) { Change(p.Key, null, 0); changed = true; }
                    continue;
                }
                if (known != null && TeamItem.Same(kind, known.Value, p.Value.Value)) continue;
                long stamp = Math.Min(p.Value.Stamp, now);
                // Changed after this PC knew the other value, whatever its clock says.
                Change(p.Key, p.Value.Value, known == null ? stamp : Math.Max(stamp, known.Stamp + 1));
                changed = true;
            }
            foreach (TeamItem gone in State.Items.Values
                         .Where(i => (i.Kind == 'R' || i.Kind == 'T') && i.Value != null && !here.ContainsKey(i.Key)).ToList())
            {
                Change(gone.Key, null, Math.Max(now, gone.Stamp + 1));
                changed = true;
            }
            State.RfidPath = rfidPath;
            if (changed) State.Save();
            _filesRead = files;
            return changed;
        }

        private bool HasLive(char kind)
        {
            return State.Items.Values.Any(i => i.Kind == kind && i.Value != null);
        }

        private void Change(string key, string value, long stamp)
        {
            State.Items[key] = new TeamItem
            {
                Key = key, Value = value, Stamp = stamp, By = _computer, Dirty = !_host, Seq = _host ? ++State.Seq : 0
            };
        }

        private static string FileTimes(params string[] paths)
        {
            var sb = new StringBuilder();
            foreach (string path in paths)
            {
                var f = new FileInfo(path);
                sb.Append(path).Append('|').Append(f.Exists ? f.LastWriteTimeUtc.Ticks + "|" + f.Length : "-").Append('\n');
            }
            return sb.ToString();
        }

        private Dictionary<string, Local> ReadFiles(string rfidPath)
        {
            var here = new Dictionary<string, Local>(StringComparer.Ordinal);
            var logs = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (PrintRecord r in PrintHistory.Load())
            {
                string value = Join(Format(r.PrintedAt), r.StudentId, r.NameKh, r.NameEn, r.Faculty, r.Level, r.Generation, r.Side,
                    r.Slot.ToString(CultureInfo.InvariantCulture), r.Printer, r.Document, r.User, r.Computer);
                logs[KeyOf('P', value)] = value;
            }
            foreach (RfidHistoryRecord r in RfidCardWriter.LoadHistory(rfidPath))
            {
                string value = Join(r.ChangedAt.HasValue ? Format(r.ChangedAt) : r.ChangedAtText, r.StudentId, r.NameKh, r.NameEn,
                    r.OldUid, r.NewUid, r.Reason, r.Note, r.ChangedBy, r.Computer);
                logs[KeyOf('H', value)] = value;
            }
            foreach (string key in logs.Keys) here[key] = new Local();

            foreach (RfidRecord r in RfidCardWriter.Load(rfidPath))
            {
                if (string.IsNullOrWhiteSpace(r.StudentId) || string.IsNullOrWhiteSpace(r.RfidUid)) continue;
                string value = CardValue(r), key = KeyOf('R', value);
                if (!here.ContainsKey(key)) here[key] = new Local { Value = value, Stamp = ToStamp(r.UploadedAt) };
            }
            foreach (StudentTagEntry e in StudentTags.Load().Values)
                foreach (string tag in e.Tags)
                {
                    string value = Join(e.StudentId, tag, e.NameKh, e.NameEn, e.UpdatedBy);
                    here[KeyOf('T', value)] = new Local { Value = value, Stamp = ToStamp(e.UpdatedAt) };
                }
            foreach (TagDefinition d in StudentTags.LoadDefinitions())
            {
                string value = Join(d.TagName, d.TagDescription, d.TagColor.HasValue ? StudentTags.ToHex(d.TagColor.Value) : "",
                    d.IsActive ? "1" : "0", d.UpdatedBy);
                // A default tag nobody changed yet must not win over the colour or description chosen on another PC long ago.
                bool untouched = SystemTags.IsDefault(d.TagName) && d.UpdatedAt == d.CreatedAt;
                here[KeyOf('D', value)] = new Local { Value = value, Stamp = untouched ? 1 : ToStamp(d.UpdatedAt) };
            }

            _logs.Clear();
            foreach (KeyValuePair<string, string> p in logs) _logs[p.Key] = p.Value;
            return here;
        }

        // ===================== Host =====================

        /// <summary>
        /// Takes in the changes of a member. <paramref name="refused"/>: items of which the host has a newer change; the member
        /// takes the host's. Throws, with nothing taken in, when a file cannot be written.
        /// </summary>
        public TeamChanges TakeIn(IEnumerable<TeamItem> incoming, List<TeamItem> refused, Action<string> warn)
        {
            var accepted = new Dictionary<string, TeamItem>(StringComparer.Ordinal);
            Func<string, TeamItem> current = key =>
            {
                TeamItem i;
                return accepted.TryGetValue(key, out i) || State.Items.TryGetValue(key, out i) ? i : null;
            };
            Dictionary<string, string> owners = null;   // card number → item key of the student who has it

            // Deleted cards first: a card taken from one student and given to another in the same batch is no conflict.
            foreach (TeamItem item in incoming.Where(IsValid).OrderBy(i => i.Value == null ? 0 : 1).ToList())
            {
                TeamItem known = current(item.Key);
                if (item.IsLog)
                {
                    if (known == null) accepted[item.Key] = item;
                    continue;
                }
                if (known != null)
                {
                    if (TeamItem.Same(item.Kind, known.Value, item.Value)) continue;
                    if (!item.IsNewerThan(known)) { refused.Add(known); continue; }
                }
                if (item.Kind == 'R')
                {
                    if (owners == null) owners = State.Items.Values.Where(i => i.Kind == 'R' && i.Value != null)
                        .GroupBy(CardNumber, StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(g => g.Key, g => g.First().Key, StringComparer.OrdinalIgnoreCase);
                    string ownerKey;
                    TeamItem owner = item.Value != null && owners.TryGetValue(CardNumber(item), out ownerKey) && ownerKey != item.Key
                        ? current(ownerKey) : null;
                    if (owner != null && owner.Value != null && Same(CardNumber(owner), CardNumber(item)))
                    {
                        // Two PCs saved the same card for two students: the card belongs to the student it was saved for last.
                        bool itemWins = item.IsNewerThan(owner);
                        TeamItem winner = itemWins ? item : owner, loser = itemWins ? owner : item;
                        TeamItem history = ConflictHistory(loser, winner);
                        accepted[history.Key] = history;
                        warn(Lang.F("RFID card {0} was saved for {1} and for {2}. It was kept for {2}, where it was saved last.",
                            CardNumber(winner), loser.Value.Split(Sep)[0], winner.Value.Split(Sep)[0]));
                        if (!itemWins && known != null) { refused.Add(known); continue; }   // back to the card the student had
                        accepted[loser.Key] = new TeamItem
                            { Key = loser.Key, Stamp = Math.Max(loser.Stamp, winner.Stamp) + 1, By = _computer };
                        if (!itemWins) continue;
                    }
                    if (item.Value != null) owners[CardNumber(item)] = item.Key;
                }
                accepted[item.Key] = item;
            }

            TeamChanges changes = WriteFiles(accepted.Values);
            foreach (TeamItem item in accepted.Values)
            {
                item.Seq = ++State.Seq;
                Learn(item);
            }
            if (accepted.Count > 0) State.Save();
            return changes;
        }

        /// <summary>The next <paramref name="max"/> changes after number <paramref name="since"/>, with the content of the log items.</summary>
        public List<TeamItem> After(long since, int max, out long last, out bool more)
        {
            List<TeamItem> page = State.Items.Values.Where(i => i.Seq > since).OrderBy(i => i.Seq).Take(max + 1).ToList();
            more = page.Count > max;
            if (more) page.RemoveAt(max);
            last = page.Count > 0 ? page[page.Count - 1].Seq : State.Seq;
            return page.Select(WithContent).Where(i => i != null).ToList();
        }

        private TeamItem ConflictHistory(TeamItem loser, TeamItem winner)
        {
            string[] l = loser.Value.Split(Sep), w = winner.Value.Split(Sep);
            string value = Join(Format(DateTime.Now), l[0], l[2], l[3], l[1], "", RfidReplacement.Correction,
                "Team: the same card was saved for " + w[0] + " on " + winner.By, w[6], winner.By);
            return new TeamItem { Key = KeyOf('H', value), Value = value, By = _computer };
        }

        // ===================== Member =====================

        /// <summary>The next changes made here to send, with the content of the log items.</summary>
        public List<TeamItem> ToSend(int max)
        {
            var list = new List<TeamItem>();
            foreach (TeamItem i in State.Items.Values.Where(i => i.Dirty))
            {
                TeamItem full = WithContent(i);
                if (full == null) i.Dirty = false;   // a print deleted here before it was ever sent
                else list.Add(full);
                if (list.Count == max) break;
            }
            return list;
        }

        /// <summary>The host started its numbering again (or this is another start): everything here is sent again.</summary>
        public void StartWith(string epoch)
        {
            if (State.Epoch == epoch) return;
            State.Epoch = epoch;
            State.Seq = 0;
            foreach (TeamItem i in State.Items.Values) i.Dirty = true;
        }

        /// <summary>
        /// Writes what the host sent into the files, then takes <paramref name="sent"/> as delivered. Throws, with nothing taken
        /// as done, when a file cannot be written.
        /// </summary>
        public TeamChanges TakeReply(IList<TeamItem> sent, IEnumerable<TeamItem> received, long seq)
        {
            var sentKeys = new HashSet<string>(sent.Select(i => i.Key), StringComparer.Ordinal);
            var news = new Dictionary<string, TeamItem>(StringComparer.Ordinal);
            var learnt = new List<TeamItem>();
            foreach (TeamItem item in received.Where(IsValid))
            {
                TeamItem known;
                State.Items.TryGetValue(item.Key, out known);
                if (known != null && item.IsLog) continue;
                // Changed here, but not sent yet: the later change stays, as it will at the host.
                if (known != null && known.Dirty && !sentKeys.Contains(item.Key) && !item.IsNewerThan(known)) continue;
                if (known != null && TeamItem.Same(item.Kind, known.Value, item.Value)) learnt.Add(item);
                else news[item.Key] = item;
            }

            TeamChanges changes = WriteFiles(news.Values);
            bool save = news.Count > 0 || sent.Count > 0 || seq != State.Seq;
            foreach (TeamItem i in sent)
            {
                TeamItem mine;
                if (State.Items.TryGetValue(i.Key, out mine)) mine.Dirty = false;
            }
            foreach (TeamItem item in learnt.Concat(news.Values)) Learn(item);
            State.Seq = seq;
            if (save) State.Save();
            return changes;
        }

        // ===================== Files =====================

        /// <summary>Remembers an item that is in the files now. The content of a log item is kept apart from the state.</summary>
        private void Learn(TeamItem item)
        {
            if (item.IsLog)
            {
                _logs[item.Key] = item.Value;
                item = new TeamItem { Key = item.Key, Stamp = item.Stamp, By = item.By, Seq = item.Seq };
            }
            State.Items[item.Key] = item;
        }

        private TeamItem WithContent(TeamItem i)
        {
            if (!i.IsLog) return i;
            string value;
            return _logs.TryGetValue(i.Key, out value) ? new TeamItem { Key = i.Key, Value = value, Stamp = i.Stamp, By = i.By, Seq = i.Seq } : null;
        }

        /// <summary>Prints before tags: the tag "today" is checked against the print history.</summary>
        private TeamChanges WriteFiles(ICollection<TeamItem> items)
        {
            var changes = new TeamChanges();
            if (items.Count == 0) return changes;
            ILookup<char, TeamItem> by = items.ToLookup(i => i.Kind);

            if (by['P'].Any()) PrintHistory.Merge(by['P'].Select(i => ToPrint(i.Value.Split(Sep))));
            if (by['H'].Any() || by['R'].Any())
                RfidCardWriter.MergeTeam(_rfidPath(), by['R'].Select(ToCard).ToList(), by['H'].Select(i => ToHistory(i.Value.Split(Sep))).ToList());
            StudentTags.MergeTeamDefinitions(by['D'].Select(ToDefinition).ToList());
            StudentTags.MergeTeam(by['T'].Select(ToTag).ToList());

            foreach (TeamItem i in items) changes.Count(i);
            return changes;
        }

        private static PrintRecord ToPrint(string[] f)
        {
            return new PrintRecord
            {
                PrintedAt = ParseDate(f[0]) ?? DateTime.MinValue, StudentId = f[1], NameKh = f[2], NameEn = f[3], Faculty = f[4],
                Level = f[5], Generation = f[6], Side = f[7], Slot = int.Parse(f[8], CultureInfo.InvariantCulture), Printer = f[9],
                Document = f[10], User = f[11], Computer = f[12]
            };
        }

        private static RfidHistoryRecord ToHistory(string[] f)
        {
            return new RfidHistoryRecord
            {
                ChangedAt = ParseDate(f[0]), ChangedAtText = f[0], StudentId = f[1], NameKh = f[2], NameEn = f[3], OldUid = f[4],
                NewUid = f[5], Reason = f[6], Note = f[7], ChangedBy = f[8], Computer = f[9]
            };
        }

        private static string CardValue(RfidRecord r)
        {
            return Join(r.StudentId, r.RfidUid, r.NameKh, r.NameEn, Format(r.PrintedAt), Format(r.UploadedAt), r.UploadedBy, r.Computer,
                r.Generation);
        }

        private RfidCardWriter.TeamCard ToCard(TeamItem item)
        {
            TeamItem known;
            State.Items.TryGetValue(item.Key, out known);
            string before = known == null ? null : known.Value;
            var card = new RfidCardWriter.TeamCard
            {
                StudentId = item.Value == null ? item.Key.Split(Sep)[1] : item.Value.Split(Sep)[0],
                StillKnown = row => (row == null || row.RfidUid.Trim().Length == 0 ? null : CardValue(row)) == before
            };
            if (item.Value == null) return card;
            string[] f = item.Value.Split(Sep);
            card.Card = new RfidRecord
            {
                StudentId = f[0], RfidUid = f[1], NameKh = f[2], NameEn = f[3], PrintedAt = ParseDate(f[4]), UploadedAt = ParseDate(f[5]),
                UploadedBy = f[6], Computer = f[7], Generation = f[8]
            };
            return card;
        }

        private static StudentTags.TeamTag ToTag(TeamItem item)
        {
            string[] f = (item.Value ?? item.Key.Substring(2)).Split(Sep);   // deleted: the key has the student and the tag
            return new StudentTags.TeamTag
            {
                StudentId = f[0], Tag = f[1], NameKh = f.Length > 2 ? f[2] : "", NameEn = f.Length > 3 ? f[3] : "",
                ChangedBy = f.Length > 4 ? f[4] : item.By, Present = item.Value != null, ChangedAt = FromStamp(item.Stamp)
            };
        }

        private static TagDefinition ToDefinition(TeamItem item)
        {
            string[] f = item.Value.Split(Sep);
            return new TagDefinition
            {
                TagName = f[0], TagDescription = f[1], TagColor = StudentTags.ParseColor(f[2]), IsActive = f[3] == "1", UpdatedBy = f[4],
                UpdatedAt = FromStamp(item.Stamp)
            };
        }

        // ===================== Items =====================

        /// <summary>An item from the network: the fields its kind has, readable, and the key that belongs to them.</summary>
        private static bool IsValid(TeamItem i)
        {
            if (string.IsNullOrEmpty(i.Key) || i.Key.Length < 3 || i.Key[1] != Sep || i.By == null) return false;
            int at = "PHRTD".IndexOf(i.Kind);
            if (at < 0 || i.Stamp < 0 || i.Stamp > DateTime.MaxValue.Ticks / TimeSpan.TicksPerMillisecond) return false;
            string[] key = i.Key.Split(Sep);
            if (i.Value == null)
                return (i.Kind == 'R' && key.Length == 2 || i.Kind == 'T' && key.Length == 3) && key.Skip(1).All(k => k.Trim().Length > 0);
            string[] f = i.Value.Split(Sep);
            if (f.Length != new[] { 13, 10, 9, 5, 5 }[at] || i.Value.Length > 8000 || i.Value.IndexOfAny(new[] { '\r', '\n' }) >= 0) return false;
            if (KeyOf(i.Kind, i.Value) != i.Key) return false;
            int slot;
            switch (i.Kind)
            {
                case 'P': return ParseDate(f[0]).HasValue && int.TryParse(f[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot);
                case 'R': return f[0].Length > 0 && f[1].Length > 0;
                case 'T': return f[0].Length > 0 && StudentTags.Clean(f[1]) == f[1];
                case 'D': return StudentTags.Clean(f[0]) == f[0] && StudentTags.CleanDescription(f[1]) == f[1];
                default: return true;
            }
        }

        private static string KeyOf(char kind, string value)
        {
            string[] f = value.Split(Sep);
            switch (kind)
            {
                case 'P': return "P" + Sep + Hash(Join(f[0], f[1], f[7], f[8], f[10], f[11], f[12]));
                case 'H': return "H" + Sep + Hash(value);
                case 'R':
                case 'D': return kind.ToString() + Sep + f[0].ToLowerInvariant();
                default: return "T" + Sep + f[0].ToLowerInvariant() + Sep + f[1].ToLowerInvariant();
            }
        }

        private static string CardNumber(TeamItem card) { return card.Value.Split(Sep)[1]; }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        private static string Hash(string text)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)), 0, 12).Replace("-", "");
        }

        /// <summary>The fields as the CSV files give them back: trimmed, on one line.</summary>
        private static string Join(params string[] fields)
        {
            return string.Join(Sep.ToString(), fields.Select(f =>
                (f ?? "").Replace(Sep, ' ').Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Trim()));
        }

        private static string Format(DateTime? at)
        {
            return at.HasValue ? at.Value.ToString(DateFormat, CultureInfo.InvariantCulture) : "";
        }

        private static DateTime? ParseDate(string text)
        {
            DateTime at;
            return DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at) ? at : (DateTime?)null;
        }

        /// <summary>No date = older than everything.</summary>
        private static long ToStamp(DateTime? at) { return at.HasValue ? Math.Max(1, at.Value.Ticks / TimeSpan.TicksPerMillisecond) : 1; }

        /// <summary>Null for an item that had no date.</summary>
        private static DateTime? FromStamp(long stamp)
        {
            if (stamp > DateTime.MaxValue.Ticks / TimeSpan.TicksPerMillisecond) return DateTime.MaxValue;
            var at = new DateTime(stamp * TimeSpan.TicksPerMillisecond);
            return at.Year < 1900 ? (DateTime?)null : at;
        }

        // ===================== Network form =====================

        public static List<Dictionary<string, object>> ToJson(IEnumerable<TeamItem> items)
        {
            return items.Select(i => new Dictionary<string, object> { { "k", i.Key }, { "v", i.Value }, { "s", i.Stamp }, { "b", i.By } }).ToList();
        }

        public static List<TeamItem> FromJson(IEnumerable<Dictionary<string, object>> list)
        {
            return list.Select(o => new TeamItem
            {
                Key = TeamProtocol.Str(o, "k"), Value = TeamProtocol.Str(o, "v"), Stamp = TeamProtocol.Num(o, "s"), By = TeamProtocol.Str(o, "b")
            }).ToList();
        }
    }
}
