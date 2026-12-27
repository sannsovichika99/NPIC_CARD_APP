using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// /photo, in a private chat with the bot: the student says who they are, as for /check, then sends a new photo for the
    /// card, as a picture or as a .jpg / .png file. A photo sent with "/photo NPIC-0012" as its caption needs no question.
    /// <para>
    /// The bot cannot know who is writing, so the photo is never put on a card by itself: it waits in <see cref="Photos"/>
    /// until the staff use or reject it (Telegram → Student Photos…), and the bot tells the student
    /// (<see cref="NotifyPhotoAsync"/>). One chat can send <see cref="MaxPhotosPerHour"/> photos an hour.
    /// </para>
    /// </summary>
    public sealed partial class TelegramReaderService
    {
        /// <summary>How many photos one chat can send in an hour.</summary>
        public const int MaxPhotosPerHour = 5;

        /// <summary>Shorter side, in pixels, of the smallest photo that still prints well on a card.</summary>
        public const int MinPhotoSide = 300;

        private const int MaxPhotoBytes = 15 * 1024 * 1024;      // as for the phone app
        private const long MaxPhotoPixels = 60L * 1000 * 1000;   // a small file can unpack to a huge picture

        /// <summary>The photos of /photo (student-photos.json and the folder student-photos next to messages.json).</summary>
        public StudentPhotoStore Photos { get; private set; }

        /// <summary>A student sent a photo with /photo, and it was saved for the staff. Background thread.</summary>
        public event Action<StudentPhotoRequest> StudentPhotoReceived;

        private static class PhotoText
        {
            public const string CommandDescription = "ផ្ញើរូបថតថ្មីសម្រាប់កាតនិស្សិត";
            public const string Open = "📷 ផ្ញើរូបថតថ្មី";
            public const string PrivateOnly = "🔒 ដើម្បីការពារព័ត៌មានផ្ទាល់ខ្លួន សូមផ្ញើរូបថត ក្នុងការជជែកផ្ទាល់ជាមួយ bot។";
            public const string Cancel = "❌ បោះបង់";
            public const string AskWho = "📷 ផ្ញើរូបថតថ្មីសម្រាប់កាត\n\nជាដំបូង សូមវាយមួយក្នុងចំណោមខាងក្រោម៖\n";
            public const string AskPhoto = "📷 សូមផ្ញើរូបថតសម្រាប់៖\n{0}\n\n"
                + "• រូបថតថ្មី ឃើញមុខច្បាស់ មើលត្រង់\n• ផ្ទៃខាងក្រោយពណ៌ស មិនពាក់មួក ឬវ៉ែនតាខ្មៅ\n• មានតែម្នាក់ក្នុងរូប\n\n"
                + "ដើម្បីឱ្យរូបច្បាស់ជាង អាចផ្ញើជាឯកសារ (File) .jpg ឬ .png។";
            public const string NeedPicture = "⚠️ សូមផ្ញើជារូបថត ឬឯកសារ .jpg / .png ប៉ុណ្ណោះ។ បើមិនចង់ផ្ញើទេ សូមចុច «" + Cancel + "»។";
            public const string Unreadable = "⚠️ មិនអាចបើករូបនេះបានទេ។ សូមផ្ញើរូបថតផ្សេង (.jpg ឬ .png)។";
            public const string TooSmall = "⚠️ រូបថតនេះតូចពេក ({0} × {1})។ សូមផ្ញើរូបថតដែលធំជាងនេះ យ៉ាងតិច {2} × {2}។";
            public const string TooBig = "⚠️ រូបថតនេះធំពេក។ សូមផ្ញើរូបថតដែលតូចជាង 15 MB។";
            public const string NoDownload = "⚠️ មិនអាចទទួលរូបថតបានទេ។ សូមផ្ញើម្ដងទៀត។";
            public const string TooMany = "⏳ អ្នកបានផ្ញើរូបថតច្រើនពេកហើយ។ សូមព្យាយាមម្ដងទៀតក្នុងរយៈពេល {0} នាទី។";
            public const string Received = "✅ បានទទួលរូបថតសម្រាប់៖\n{0}\n\nបុគ្គលិកនឹងពិនិត្យមុនដាក់លើកាត ហើយ bot នឹងប្រាប់អ្នកពីលទ្ធផល។ អរគុណ! 🙏";
            public const string Cancelled = "❌ បានបោះបង់ការផ្ញើរូបថត។";
            public const string Used = "✅ រូបថតថ្មីត្រូវបានដាក់លើកាតហើយ៖\n{0}\n\nសូមផ្ញើ /check ដើម្បីមើលកាតរបស់អ្នក។";
            public const string Rejected = "❌ រូបថតសម្រាប់កាតនេះមិនត្រូវបានទទួលយកទេ៖\n{0}";
            public const string Reason = "\n\nមូលហេតុ៖ ";
            public const string SendAgain = "\n\nសូមផ្ញើរូបថតផ្សេងដោយ /photo។";
        }

        // ===================== From the student =====================

        /// <summary>The student was found: the next picture of this chat is their photo.</summary>
        private Task AskPhotoAsync(string token, long chatId, Models.Student s, CancellationToken ct)
        {
            CheckSession session = SetPhotoStudent(chatId, s);
            return SendCheckAsync(token, chatId, string.Format(CultureInfo.InvariantCulture, PhotoText.AskPhoto,
                PhotoOf(session.PhotoId, session.PhotoName)), PhotoCancelMarkup(), ct);
        }

        private CheckSession SetPhotoStudent(long chatId, Models.Student s)
        {
            CheckSession session = CheckSessionOf(chatId);
            session.PhotoId = (s.StudentId ?? "").Trim();
            session.PhotoName = string.IsNullOrWhiteSpace(s.NameKh) ? s.NameEn ?? "" : s.NameKh.Trim();
            return session;
        }

        private bool AwaitsPhoto(long chatId)
        {
            CheckSession s;
            return _checkSessions.TryGetValue(chatId, out s) && s.PhotoId != null && DateTime.Now - s.LastUsed < ButtonSessionLifetime;
        }

        /// <summary>
        /// A picture or other file came for /photo: with the caption "/photo NPIC-0012", or while the bot waits for one.
        /// False when it could not be saved: the reader stops.
        /// </summary>
        private async Task<bool> HandlePhotoAsync(string token, Dictionary<string, object> msg, long chatId, long messageId,
                                                  string caption, bool isCommand, CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            string fileId;
            long size;
            bool isPicture = PictureOf(msg, out fileId, out size);
            if (isCommand)
            {
                string query = TextAfterCommand(caption);
                BeginCheck(chatId, CheckKind.Photo);
                if (query.Length == 0)
                {
                    await SendCheckAsync(token, chatId, AskText(CheckKind.Photo), null, ct).ConfigureAwait(false);
                    return true;
                }
                Models.Student s = await FindOneAsync(token, chatId, query, ct).ConfigureAwait(false);
                if (s == null) return true;
                if (!isPicture)
                {
                    await AskPhotoAsync(token, chatId, s, ct).ConfigureAwait(false);
                    return true;
                }
                SetPhotoStudent(chatId, s);
            }

            CheckSession session = CheckSessionOf(chatId);
            string problem = !isPicture ? PhotoText.NeedPicture : size > MaxPhotoBytes ? PhotoText.TooBig : null;
            DateTime now = DateTime.Now;
            while (session.Photos.Count > 0 && now - session.Photos.Peek() >= TimeSpan.FromHours(1)) session.Photos.Dequeue();
            if (problem == null && session.Photos.Count >= MaxPhotosPerHour)
                problem = string.Format(CultureInfo.InvariantCulture, PhotoText.TooMany,
                    Math.Max(1, (int)Math.Ceiling((session.Photos.Peek().AddHours(1) - now).TotalMinutes)));

            byte[] picture = null;
            string extension = null;
            if (problem == null)
            {
                try
                {
                    picture = await DownloadAsync(token, fileId, ct).ConfigureAwait(false);
                    problem = PictureProblem(picture, out extension);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return false;   // stopped meanwhile: the photo is read again on the next connect
                }
                catch (Exception ex) when (IsTransient(ex))
                {
                    System.Diagnostics.Debug.WriteLine("Telegram getFile: " + SecureTokenProvider.Redact(ex.Message));
                    problem = PhotoText.NoDownload;
                }
            }
            if (problem != null)
            {
                await SendCheckAsync(token, chatId, problem, PhotoCancelMarkup(), ct).ConfigureAwait(false);   // still waiting for one
                return true;
            }

            var from = TelegramMessage.Json.Obj(msg, "from");
            var request = new StudentPhotoRequest
            {
                ChatId = chatId, MessageId = messageId, ReceivedLocal = now, Status = "",
                StudentId = session.PhotoId, StudentName = session.PhotoName,
                SenderName = ((TelegramMessage.Json.Str(from, "first_name") ?? "") + " " + (TelegramMessage.Json.Str(from, "last_name") ?? "")).Trim(),
                SenderUsername = TelegramMessage.Json.Str(from, "username")
            };
            try
            {
                Photos.Add(request, picture, extension);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Fail(cts, Lang.F("Could not save a student's photo to {0}:", Photos.Folder) + " " + ex.Message
                    + "\n" + Lang.T("It will be read again the next time you connect."));
                return false;
            }
            session.Photos.Enqueue(now);
            session.PhotoId = null;
            Raise(StudentPhotoReceived, request);
            await SendCheckAsync(token, chatId, string.Format(CultureInfo.InvariantCulture, PhotoText.Received,
                PhotoOf(request.StudentId, request.StudentName)), null, ct).ConfigureAwait(false);
            return true;
        }

        /// <summary>The largest size of a sent picture, or a .jpg / .png sent as a file; false for anything else.</summary>
        private static bool PictureOf(Dictionary<string, object> msg, out string fileId, out long size)
        {
            Dictionary<string, object> file = null;
            object value;
            var sizes = msg.TryGetValue("photo", out value) ? value as object[] : null;
            if (sizes != null)
                file = sizes.OfType<Dictionary<string, object>>().OrderByDescending(p =>
                    (TelegramMessage.Json.Long(p, "width") ?? 0) * (TelegramMessage.Json.Long(p, "height") ?? 0)).FirstOrDefault();
            else
            {
                var document = TelegramMessage.Json.Obj(msg, "document");
                string mime = TelegramMessage.Json.Str(document, "mime_type");
                if (mime == "image/jpeg" || mime == "image/png") file = document;
            }
            fileId = TelegramMessage.Json.Str(file, "file_id");
            size = TelegramMessage.Json.Long(file, "file_size") ?? 0;
            return fileId != null;
        }

        /// <summary>A file sent to the bot (getFile, then its content).</summary>
        private async Task<byte[]> DownloadAsync(string token, string fileId, CancellationToken ct)
        {
            var file = await CallAsync(token, "getFile", ct, Form(new[] { Field("file_id", fileId) })).ConfigureAwait(false) as Dictionary<string, object>;
            string path = TelegramMessage.Json.Str(file, "file_path");
            if (string.IsNullOrEmpty(path)) throw new TelegramApiException(0, "getFile: no file_path in the answer.", 0);
            string url = "https://api.telegram.org/file/bot" + token + "/" + string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
            using (HttpResponseMessage response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                    throw new TelegramApiException((int)response.StatusCode, "getFile: " + (int)response.StatusCode, 0);
                return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
        }

        /// <summary>What is wrong with the picture (for the student), or null and its <paramref name="extension"/>.</summary>
        private static string PictureProblem(byte[] picture, out string extension)
        {
            extension = null;
            if (picture.Length > MaxPhotoBytes) return PhotoText.TooBig;
            try
            {
                using (var ms = new MemoryStream(picture))
                using (Image header = Image.FromStream(ms, false, false))   // its size only: nothing is unpacked yet
                {
                    if (header.RawFormat.Guid == ImageFormat.Jpeg.Guid) extension = ".jpg";
                    else if (header.RawFormat.Guid == ImageFormat.Png.Guid) extension = ".png";
                    else return PhotoText.Unreadable;
                    if ((long)header.Width * header.Height > MaxPhotoPixels) return PhotoText.TooBig;
                    if (Math.Min(header.Width, header.Height) < MinPhotoSide)
                        return string.Format(CultureInfo.InvariantCulture, PhotoText.TooSmall, header.Width, header.Height, MinPhotoSide);
                }
                using (var ms = new MemoryStream(picture))
                using (Image.FromStream(ms, false, true)) return null;   // the whole picture is good
            }
            catch (Exception ex) when (ex is ArgumentException || ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)
            {
                return PhotoText.Unreadable;
            }
        }

        private static string PhotoOf(string studentId, string name)
        {
            return "🪪 " + studentId + (string.IsNullOrEmpty(name) ? "" : " · " + name);
        }

        private static string PhotoCancelMarkup()
        {
            return Markup(Row(RawButton(PhotoText.Cancel, CheckEnd)));
        }

        // ===================== To the student =====================

        /// <summary>
        /// Tells the student, as an answer to their photo, that it is on the card (<paramref name="used"/>), or that it was not
        /// accepted and why (<paramref name="reason"/>, may be empty). Works whether or not the reader is connected. Throws
        /// like <see cref="PostToTopicAsync"/>; <see cref="ExplainStudentChat"/> gives the reason for the user.
        /// </summary>
        public Task NotifyPhotoAsync(string token, StudentPhotoRequest p, bool used, string reason, CancellationToken ct)
        {
            token = CheckToken(token);
            string text = string.Format(CultureInfo.InvariantCulture, used ? PhotoText.Used : PhotoText.Rejected, PhotoOf(p.StudentId, p.StudentName));
            if (!used) text += (string.IsNullOrWhiteSpace(reason) ? "" : PhotoText.Reason + reason.Trim()) + PhotoText.SendAgain;
            return CallAsync(token, "sendMessage", ct, Form(new[]
            {
                Field("chat_id", p.ChatId), Field("text", text),
                Field("reply_parameters", "{\"message_id\":" + p.MessageId.ToString(CultureInfo.InvariantCulture) + ",\"allow_sending_without_reply\":true}")
            }));
        }
    }
}
