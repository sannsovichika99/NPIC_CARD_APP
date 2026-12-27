using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace NPIC_CARD_APP.Services
{
    /// <summary>A photo a student sent with /photo of the Telegram bot, for the staff to check.</summary>
    public sealed class StudentPhotoRequest
    {
        public const string StatusUsed = "used", StatusRejected = "rejected";

        public long ChatId { get; set; }
        public long MessageId { get; set; }
        public string SenderName { get; set; }
        /// <summary>The sender's @username without the @, or null.</summary>
        public string SenderUsername { get; set; }
        /// <summary>The student the photo is for, as in the loaded list when it was sent.</summary>
        public string StudentId { get; set; }
        public string StudentName { get; set; }
        public DateTime ReceivedLocal { get; set; }
        /// <summary>Name of the picture in <see cref="StudentPhotoStore.Folder"/>; it is deleted once the request is done.</summary>
        public string FileName { get; set; }
        /// <summary>"" = waiting, else <see cref="StatusUsed"/> or <see cref="StatusRejected"/>.</summary>
        public string Status { get; set; }
        public DateTime? DoneLocal { get; set; }

        public bool IsPending { get { return string.IsNullOrEmpty(Status); } }

        public string Key
        {
            get { return ChatId.ToString(CultureInfo.InvariantCulture) + "/" + MessageId.ToString(CultureInfo.InvariantCulture); }
        }

        /// <summary>"First Last (@username)".</summary>
        public string SenderDisplay
        {
            get
            {
                string name = SenderName ?? "";
                if (!string.IsNullOrEmpty(SenderUsername)) name = (name + " (@" + SenderUsername + ")").Trim();
                return name.Length > 0 ? name : ChatId.ToString(CultureInfo.InvariantCulture);
            }
        }

        public StudentPhotoRequest Clone()
        {
            return (StudentPhotoRequest)MemberwiseClone();
        }
    }

    /// <summary>
    /// The photos of /photo: student-photos.json next to messages.json, and the pictures waiting in the folder
    /// student-photos beside it. Used from the reader's background thread and the UI thread; every request handed out is a
    /// copy. Methods throw IOException / UnauthorizedAccessException when a file cannot be read or written.
    /// </summary>
    public sealed class StudentPhotoStore
    {
        private const string TimeFormat = "yyyy-MM-dd HH:mm:ss";
        private readonly object _gate = new object();
        private List<StudentPhotoRequest> _items;   // null = not read yet

        public StudentPhotoStore(string messagesPath)
        {
            string dir = Path.GetDirectoryName(messagesPath) ?? "";
            FilePath = Path.Combine(dir, "student-photos.json");
            Folder = Path.Combine(dir, "student-photos");
        }

        public string FilePath { get; private set; }

        /// <summary>The pictures of the requests still waiting.</summary>
        public string Folder { get; private set; }

        public List<StudentPhotoRequest> Items
        {
            get { lock (_gate) return Loaded().Select(p => p.Clone()).ToList(); }
        }

        public int PendingCount
        {
            get { lock (_gate) return Loaded().Count(p => p.IsPending); }
        }

        public string PathOf(StudentPhotoRequest p)
        {
            return Path.Combine(Folder, Path.GetFileName(p.FileName ?? ""));
        }

        /// <summary>
        /// Saves the picture and the request. A photo the same sender sent for the same student that is still waiting is
        /// dropped: only the newest is checked.
        /// </summary>
        public void Add(StudentPhotoRequest photo, byte[] picture, string extension)
        {
            lock (_gate)
            {
                List<StudentPhotoRequest> items = Loaded();
                photo.FileName = photo.ChatId.ToString(CultureInfo.InvariantCulture) + "-"
                    + photo.MessageId.ToString(CultureInfo.InvariantCulture) + extension;
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(PathOf(photo), picture);

                List<StudentPhotoRequest> old = items.Where(p => p.Key == photo.Key || p.IsPending && p.ChatId == photo.ChatId
                    && string.Equals(p.StudentId, photo.StudentId, StringComparison.OrdinalIgnoreCase)).ToList();
                Save(items.Except(old).Concat(new[] { photo.Clone() }).ToList());
                foreach (StudentPhotoRequest p in old.Where(p => p.FileName != photo.FileName)) DeletePicture(p);
            }
        }

        /// <summary>Marks the request used or rejected and deletes its picture. False when it is not waiting any more.</summary>
        public bool MarkDone(string key, string status)
        {
            lock (_gate)
            {
                StudentPhotoRequest p = Loaded().FirstOrDefault(x => x.Key == key && x.IsPending);
                if (p == null) return false;
                StudentPhotoRequest done = p.Clone();
                done.Status = status;
                done.DoneLocal = DateTime.Now;
                Save(_items.Select(x => x == p ? done : x).ToList());
                DeletePicture(p);
                return true;
            }
        }

        private void DeletePicture(StudentPhotoRequest p)
        {
            if (string.IsNullOrEmpty(p.FileName)) return;
            try { File.Delete(PathOf(p)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private List<StudentPhotoRequest> Loaded()
        {
            return _items ?? (_items = JsonListFile.Read(FilePath, FromDict));
        }

        private void Save(List<StudentPhotoRequest> items)
        {
            JsonListFile.Write(FilePath, items.Select(ToDict));
            _items = items;
        }

        private static Dictionary<string, object> ToDict(StudentPhotoRequest p)
        {
            return new Dictionary<string, object>
            {
                { "chat_id", p.ChatId }, { "message_id", p.MessageId },
                { "sender_name", p.SenderName ?? "" }, { "sender_username", p.SenderUsername },
                { "student_id", p.StudentId ?? "" }, { "student_name", p.StudentName ?? "" },
                { "received", p.ReceivedLocal.ToString(TimeFormat, CultureInfo.InvariantCulture) }, { "file", p.FileName ?? "" },
                { "status", p.Status ?? "" },
                { "done", p.DoneLocal.HasValue ? p.DoneLocal.Value.ToString(TimeFormat, CultureInfo.InvariantCulture) : null }
            };
        }

        private static StudentPhotoRequest FromDict(Dictionary<string, object> d)
        {
            long? chat = TelegramMessage.Json.Long(d, "chat_id"), message = TelegramMessage.Json.Long(d, "message_id");
            if (!chat.HasValue || !message.HasValue) return null;
            DateTime received, done;
            DateTime.TryParseExact(TelegramMessage.Json.Str(d, "received"), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out received);
            return new StudentPhotoRequest
            {
                ChatId = chat.Value, MessageId = message.Value,
                SenderName = TelegramMessage.Json.Str(d, "sender_name") ?? "", SenderUsername = TelegramMessage.Json.Str(d, "sender_username"),
                StudentId = TelegramMessage.Json.Str(d, "student_id") ?? "", StudentName = TelegramMessage.Json.Str(d, "student_name") ?? "",
                ReceivedLocal = received, FileName = TelegramMessage.Json.Str(d, "file") ?? "", Status = TelegramMessage.Json.Str(d, "status") ?? "",
                DoneLocal = DateTime.TryParseExact(TelegramMessage.Json.Str(d, "done"), TimeFormat, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out done) ? done : (DateTime?)null
            };
        }
    }
}
