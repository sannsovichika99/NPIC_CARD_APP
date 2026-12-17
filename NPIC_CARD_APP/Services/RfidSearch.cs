using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// Lets every student search box find a student by RFID card number: NPIC-ID → card number of the RFID file
    /// (<see cref="RfidCardWriter"/>). The file is read again only when it changed (or a card was saved / removed), so a
    /// search box can ask on every keystroke. Card numbers match with or without their ':' / '-' / spaces
    /// ("04:A1:B2" also finds 04A1B2), from 4 characters on, anywhere in the number.
    /// </summary>
    public static class RfidSearch
    {
        private const int MinLength = 4;                                   // shorter text would match most cards
        private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(2);   // the file is a network share at times

        private static readonly object Gate = new object();
        private static string _path;                     // the RFID file last read
        private static DateTime _stamp;                  // its last write time then
        private static long _length;
        private static DateTime _checkedAt;              // when the file was last looked at
        private static bool _stale = true;
        private static Dictionary<string, string> _keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string> _uids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);   // as saved

        static RfidSearch()
        {
            RfidCardWriter.Saved += (s, e) => { lock (Gate) _stale = true; };
        }

        /// <summary>
        /// NPIC-ID → card number reduced to <see cref="Key"/>, of the RFID file of <paramref name="settings"/>
        /// (null = the file read last, else the default one). Empty when there is no file or it cannot be read.
        /// Read once per search, then pass it to <see cref="Matches"/> for each student.
        /// </summary>
        public static IReadOnlyDictionary<string, string> Cards(AppSettings settings)
        {
            lock (Gate)
            {
                string path = settings != null ? RfidCardWriter.FilePath(settings) : _path ?? RfidCardWriter.DefaultPath;
                DateTime now = DateTime.UtcNow;
                bool samePath = string.Equals(path, _path, StringComparison.OrdinalIgnoreCase);
                if (samePath && !_stale && now - _checkedAt < CheckEvery) return _keys;

                DateTime stamp = DateTime.MinValue;
                long length = -1;
                try
                {
                    var info = new FileInfo(path);
                    if (info.Exists) { stamp = info.LastWriteTimeUtc; length = info.Length; }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                                           ex is NotSupportedException) { }
                _checkedAt = now;
                if (samePath && !_stale && stamp == _stamp && length == _length) return _keys;

                var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var uids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (RfidRecord r in RfidCardWriter.Load(path))
                    {
                        string id = (r.StudentId ?? "").Trim(), key = Key(r.RfidUid);
                        if (id.Length == 0 || key.Length == 0) continue;
                        keys[id] = key;
                        uids[id] = r.RfidUid.Trim();
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException ||
                                           ex is ArgumentException || ex is NotSupportedException) { }

                _path = path;
                _stamp = stamp;
                _length = length;
                _stale = false;
                _keys = keys;
                _uids = uids;
                return keys;
            }
        }

        /// <summary>
        /// The RFID card number saved for <paramref name="studentId"/> in the RFID file of <paramref name="settings"/>, as it
        /// is written there ("04:A1:B2:C3"), or null when the student has no card (or the file cannot be read).
        /// </summary>
        public static string CardNumber(AppSettings settings, string studentId)
        {
            if (string.IsNullOrWhiteSpace(studentId)) return null;
            lock (Gate)
            {
                Cards(settings);   // re-reads the file when it changed
                string uid;
                return _uids.TryGetValue(studentId.Trim(), out uid) ? uid : null;
            }
        }

        /// <summary>A card number (or search text) without separators, upper case: "04:a1-b2" → "04A1B2".</summary>
        public static string Key(string uid)
        {
            return new string((uid ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        /// <summary>The search text as a card number to look for, or null when it is too short to be one.</summary>
        public static string QueryKey(string query)
        {
            string key = Key(query);
            return key.Length >= MinLength ? key : null;
        }

        /// <summary>True when the student's card number contains <paramref name="queryKey"/> (from <see cref="QueryKey"/>).</summary>
        public static bool Matches(IReadOnlyDictionary<string, string> cards, string studentId, string queryKey)
        {
            if (queryKey == null || cards == null || cards.Count == 0 || string.IsNullOrWhiteSpace(studentId)) return false;
            string key;
            return cards.TryGetValue(studentId.Trim(), out key) && key.Contains(queryKey);
        }
    }
}
