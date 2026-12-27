using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// /check, in a private chat with the bot: the student types their NPIC-ID, phone number or whole name and gets the
    /// picture of their card (front) with their information, and buttons to check again or to correct what is wrong
    /// (/update, with the NPIC-ID filled in). Opened by /check, by the button under the /update menu, and in a group by the
    /// button of the bot's answer; "/check NPIC-0012" answers at once.
    /// <para>
    /// /video is the same, but the answer is a short video of the card turning, front and back (<see cref="RenderVideo"/>).
    /// The 🎬 button under a card picture makes it for that student. It counts as one more check.
    /// </para>
    /// <para>
    /// The card has personal information, so it is never sent to a group, only a whole value finds a student
    /// (<see cref="StudentLookup"/>), a name or phone of several students shows none of them, and one chat gets at most
    /// <see cref="MaxChecksPerHour"/> answers an hour. Everything runs on the reader's poll loop, one update at a time.
    /// </para>
    /// </summary>
    public sealed partial class TelegramReaderService
    {
        /// <summary>How many times one chat can look for a student in an hour, found or not.</summary>
        public const int MaxChecksPerHour = 10;

        /// <summary>Width in pixels of the card picture sent: easy to read on a phone, too small to print a card from.</summary>
        public const int CheckCardWidth = 1000;

        /// <summary>
        /// Called on the reader's background thread for /check: the students an NPIC-ID, phone or name stands for (none =
        /// empty), or null when no student list is loaded. Null = /check answers that it cannot be used now.
        /// </summary>
        public Func<string, IList<Student>> LookUpStudents { get; set; }

        /// <summary>
        /// Called on the reader's background thread for /check: the front of the student's card as a JPEG of
        /// <see cref="CheckCardWidth"/>. Must end when the token is cancelled, so that the reader can stop.
        /// </summary>
        public Func<Student, CancellationToken, Task<byte[]>> RenderCard { get; set; }

        /// <summary>
        /// Called on the reader's background thread for /video: an .mp4 (H.264) of the student's card turning. Must end when
        /// the token is cancelled, so that the reader can stop. Null, or an exception = the video cannot be made now.
        /// </summary>
        public Func<Student, CancellationToken, Task<CardVideo>> RenderVideo { get; set; }

        /// <summary>A card video to send, with the size Telegram shows it at.</summary>
        public sealed class CardVideo
        {
            public byte[] Mp4;
            public int Width, Height, Seconds;
        }

        /// <summary>/check, /video or /photo (TelegramReaderService.Photo.cs): all three start with finding the student.</summary>
        private enum CheckKind { Card, Video, Photo }

        private sealed class CheckSession
        {
            public bool Awaiting;   // the next message is what to look for
            public CheckKind Kind;  // what the student gets once they are found
            public string PhotoId, PhotoName;   // /photo: the next picture is for this student; null = none is waited for
            public DateTime LastUsed;
            public readonly Queue<DateTime> Checks = new Queue<DateTime>();   // of the last hour
            public readonly Queue<DateTime> Photos = new Queue<DateTime>();   // sent in the last hour
        }

        private readonly Dictionary<long, CheckSession> _checkSessions = new Dictionary<long, CheckSession>();

        /// <summary>Prefix of the callback_data of the /check, /video and /photo buttons (at most 64 bytes in all).</summary>
        private const string CheckPrefix = "c:";
        private const string CheckNew = CheckPrefix + "new", CheckFix = CheckPrefix + "fix:", CheckVideo = CheckPrefix + "vid:",
            CheckPhoto = CheckPrefix + "pho:", CheckEnd = CheckPrefix + "end";

        private static class CheckText
        {
            public const string CommandDescription = "ពិនិត្យព័ត៌មាន និងមើលរូបកាតនិស្សិត";
            public const string Open = "🔍 ពិនិត្យព័ត៌មាន និងកាត";
            public const string Again = "🔍 ពិនិត្យម្ដងទៀត";
            public const string Fix = "📝 កែព័ត៌មានដែលខុស";
            public const string Ask = "🔍 ពិនិត្យព័ត៌មាន និងកាតនិស្សិត\n\nសូមវាយមួយក្នុងចំណោមខាងក្រោម៖\n" + AskWhat;
            public const string AskWhat = "• អត្តលេខ (NPIC-ID) ឧ. NPIC-2024-0012\n• លេខទូរស័ព្ទ ឧ. 012 345 678\n• ឈ្មោះពេញ ជាខ្មែរ ឬឡាតាំង ឧ. SOK SAN";
            public const string NotFound = "⚠️ រកមិនឃើញនិស្សិត «{0}» ទេ។ សូមពិនិត្យអក្ខរាវិរុទ្ធ រួចវាយអត្តលេខ (NPIC-ID) លេខទូរស័ព្ទ ឬឈ្មោះពេញ ម្ដងទៀត។";
            public const string Several = "⚠️ មាននិស្សិតច្រើននាក់ត្រូវនឹង «{0}»។ សូមវាយអត្តលេខ (NPIC-ID) របស់អ្នកវិញ។";
            public const string NotNow = "⚠️ ឥឡូវនេះមិនអាចពិនិត្យបានទេ។ សូមព្យាយាមម្ដងទៀតនៅពេលក្រោយ។";
            public const string TooMany = "⏳ អ្នកបានពិនិត្យច្រើនដងពេកហើយ។ សូមព្យាយាមម្ដងទៀតក្នុងរយៈពេល {0} នាទី។";
            public const string PrivateOnly = "🔒 ដើម្បីការពារព័ត៌មានផ្ទាល់ខ្លួន សូមពិនិត្យព័ត៌មាន និងកាត ក្នុងការជជែកផ្ទាល់ជាមួយ bot។";
            public const string NoPicture = "⚠️ មិនអាចបង្ហាញរូបកាតបានទេនៅពេលនេះ។";
            public const string VideoCommandDescription = "មើលវីដេអូកាតនិស្សិត (មុខ និងខ្នង)";
            public const string OpenVideo = "🎬 មើលវីដេអូកាត";
            public const string AskVideo = "🎬 វីដេអូកាតនិស្សិត\n\nសូមវាយមួយក្នុងចំណោមខាងក្រោម៖\n" + AskWhat;
            public const string MakingVideo = "⏳ កំពុងបង្កើតវីដេអូកាត… សូមរង់ចាំបន្តិច។";
            public const string NoVideo = "⚠️ មិនអាចបង្កើតវីដេអូកាតបានទេនៅពេលនេះ។ សូមប្រើ /check ដើម្បីមើលរូបកាត។";
            public const string FixHint = "ប្រសិនបើមានព័ត៌មានខុស សូមចុច «" + Fix + "»។";
        }

        // ===================== Messages and buttons =====================

        /// <summary>True when the bot asked this private chat what to look for.</summary>
        private bool AwaitsCheck(long chatId)
        {
            CheckSession s;
            return _checkSessions.TryGetValue(chatId, out s) && s.Awaiting && DateTime.Now - s.LastUsed < ButtonSessionLifetime;
        }

        /// <summary>The next message is no longer what to look for, nor a photo: the student went on with something else.</summary>
        private void EndCheck(long chatId)
        {
            CheckSession s;
            if (!_checkSessions.TryGetValue(chatId, out s)) return;
            s.Awaiting = false;
            s.PhotoId = null;
        }

        /// <summary>
        /// /check, /video or /photo in a private chat: asks what to look for, or answers at once when
        /// <paramref name="query"/> says it.
        /// </summary>
        private async Task StartCheckAsync(string token, long chatId, string query, CheckKind kind, CancellationToken ct)
        {
            BeginCheck(chatId, kind);
            if (string.IsNullOrWhiteSpace(query)) await SendCheckAsync(token, chatId, AskText(kind), null, ct).ConfigureAwait(false);
            else await CheckAsync(token, chatId, query, ct).ConfigureAwait(false);
        }

        /// <summary>The next message says which student.</summary>
        private void BeginCheck(long chatId, CheckKind kind)
        {
            // A field of /update that was asked for is not any more (its Back button still works).
            ButtonSession update = ButtonSessionOf(chatId);
            if (update != null) update.Awaiting = null;
            EndMessage(chatId);

            CheckSession s = CheckSessionOf(chatId);
            s.Awaiting = true;
            s.Kind = kind;
            s.PhotoId = null;
        }

        private static string AskText(CheckKind kind)
        {
            return kind == CheckKind.Video ? CheckText.AskVideo : kind == CheckKind.Photo ? PhotoText.AskWho + CheckText.AskWhat : CheckText.Ask;
        }

        /// <summary>The button data that asks for a student again.</summary>
        private static string AgainData(CheckKind kind)
        {
            return kind == CheckKind.Video ? CheckVideo : kind == CheckKind.Photo ? CheckPhoto : CheckNew;
        }

        /// <summary>Looks for the student and sends the card picture or video with the information, or asks for the photo.</summary>
        private async Task CheckAsync(string token, long chatId, string query, CancellationToken ct)
        {
            Student s = await FindOneAsync(token, chatId, query, ct).ConfigureAwait(false);
            if (s == null) return;
            CheckKind kind = CheckSessionOf(chatId).Kind;
            if (kind == CheckKind.Photo) await AskPhotoAsync(token, chatId, s, ct).ConfigureAwait(false);
            else if (kind == CheckKind.Video) await SendVideoAsync(token, chatId, s, ct).ConfigureAwait(false);
            else await SendCardAsync(token, chatId, s, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// The one student the NPIC-ID, phone or name stands for. Null when nobody (or more than one) was found, or the chat
        /// looked too often: the student is told, and can type another one.
        /// </summary>
        private async Task<Student> FindOneAsync(string token, long chatId, string query, CancellationToken ct)
        {
            CheckSession session = CheckSessionOf(chatId);
            DateTime now = DateTime.Now;
            while (session.Checks.Count > 0 && now - session.Checks.Peek() >= TimeSpan.FromHours(1)) session.Checks.Dequeue();
            if (session.Checks.Count >= MaxChecksPerHour)
            {
                int minutes = Math.Max(1, (int)Math.Ceiling((session.Checks.Peek().AddHours(1) - now).TotalMinutes));
                await SendCheckAsync(token, chatId, string.Format(CultureInfo.InvariantCulture, CheckText.TooMany, minutes), null, ct).ConfigureAwait(false);
                return null;
            }

            query = string.Join(" ", (query ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            IList<Student> found = null;
            Func<string, IList<Student>> lookUp = LookUpStudents;
            if (lookUp != null)
            {
                try { found = lookUp(query); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("LookUpStudents: " + ex.Message); }
            }
            if (found == null)
            {
                await SendCheckAsync(token, chatId, CheckText.NotNow,
                    Markup(Row(RawButton(CheckText.Again, AgainData(session.Kind)))), ct).ConfigureAwait(false);
                return null;
            }

            session.Checks.Enqueue(now);
            if (found.Count != 1)
            {
                var typed = new StringInfo(query);   // cut between whole Khmer clusters and emoji
                string shown = typed.LengthInTextElements > 40 ? typed.SubstringByTextElements(0, 40) + "…" : query;
                await SendCheckAsync(token, chatId, string.Format(CultureInfo.InvariantCulture,
                    found.Count == 0 ? CheckText.NotFound : CheckText.Several, shown), null, ct).ConfigureAwait(false);
                return null;
            }

            session.Awaiting = false;
            return found[0];
        }

        /// <summary>A /check, /video or /photo button was pressed. Always answered, so Telegram stops its spinner.</summary>
        private async Task HandleCheckButtonAsync(string token, Dictionary<string, object> button, CancellationToken ct)
        {
            string buttonId = TelegramMessage.Json.Str(button, "id"), data = TelegramMessage.Json.Str(button, "data") ?? "";
            var chat = TelegramMessage.Json.Obj(TelegramMessage.Json.Obj(button, "message"), "chat");
            long? chatId = TelegramMessage.Json.Long(chat, "id");
            if (buttonId == null) return;
            bool isPrivate = chatId.HasValue && TelegramMessage.Json.Str(chat, "type") == "private";
            await AnswerButtonAsync(token, buttonId, isPrivate ? null : ButtonText.PrivateOnly, !isPrivate, ct).ConfigureAwait(false);
            if (!isPrivate) return;

            if (data == CheckNew) await StartCheckAsync(token, chatId.Value, null, CheckKind.Card, ct).ConfigureAwait(false);
            else if (data.StartsWith(CheckVideo, StringComparison.Ordinal))
                await StartCheckAsync(token, chatId.Value, data.Substring(CheckVideo.Length), CheckKind.Video, ct).ConfigureAwait(false);
            else if (data.StartsWith(CheckPhoto, StringComparison.Ordinal))
                await StartCheckAsync(token, chatId.Value, data.Substring(CheckPhoto.Length), CheckKind.Photo, ct).ConfigureAwait(false);
            else if (data == CheckEnd)
            {
                EndCheck(chatId.Value);
                long? messageId = TelegramMessage.Json.Long(TelegramMessage.Json.Obj(button, "message"), "message_id");
                if (messageId.HasValue) await RemoveKeyboardAsync(token, chatId.Value, messageId.Value, ct).ConfigureAwait(false);
                await SendCheckAsync(token, chatId.Value, PhotoText.Cancelled, null, ct).ConfigureAwait(false);
            }
            else if (data.StartsWith(CheckFix, StringComparison.Ordinal))
                await StartButtonsAsync(token, chatId.Value, data.Substring(CheckFix.Length), false, ct).ConfigureAwait(false);
        }

        private CheckSession CheckSessionOf(long chatId)
        {
            DateTime now = DateTime.Now;
            foreach (long old in _checkSessions.Where(p => now - p.Value.LastUsed > ButtonSessionLifetime).Select(p => p.Key).ToList())
                _checkSessions.Remove(old);
            CheckSession s;
            if (!_checkSessions.TryGetValue(chatId, out s)) _checkSessions[chatId] = s = new CheckSession();
            s.LastUsed = now;
            return s;
        }

        // ===================== Answers =====================

        /// <summary>The card picture with the information under it; the information alone when the card cannot be drawn or sent.</summary>
        private async Task SendCardAsync(string token, long chatId, Student s, CancellationToken ct)
        {
            string info = InfoText(s), markup = FoundMarkup(s, false);
            byte[] jpeg = null;
            Func<Student, CancellationToken, Task<byte[]>> render = RenderCard;
            if (render != null)
            {
                try { jpeg = await render(s, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("RenderCard: " + ex.Message); }
            }

            if (jpeg != null)
            {
                var form = new MultipartFormDataContent();   // disposed by the call
                AddPart(form, "chat_id", chatId.ToString(CultureInfo.InvariantCulture));
                AddPart(form, "caption", TextNormalizer.Normalize(info));
                AddPart(form, "reply_markup", TextNormalizer.Normalize(markup));
                var photo = new ByteArrayContent(jpeg);
                photo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                form.Add(photo, "\"photo\"", "\"card.jpg\"");
                if (await BotCallAsync(token, "sendPhoto", ct, form).ConfigureAwait(false) != null) return;
            }
            await SendCheckAsync(token, chatId, info + "\n\n" + CheckText.NoPicture, markup, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// The video of the card turning, with the information under it. Making it takes some seconds, so the student is told
        /// first; the text alone is sent when the video cannot be made or sent.
        /// </summary>
        private async Task SendVideoAsync(string token, long chatId, Student s, CancellationToken ct)
        {
            string info = InfoText(s), markup = FoundMarkup(s, true);
            var waiting = await BotCallAsync(token, "sendMessage", ct, Field("chat_id", chatId), Field("text", CheckText.MakingVideo))
                .ConfigureAwait(false) as Dictionary<string, object>;
            long? waitingId = TelegramMessage.Json.Long(waiting, "message_id");

            CardVideo video = null;
            Func<Student, CancellationToken, Task<CardVideo>> render = RenderVideo;
            if (render != null)
            {
                try { video = await render(s, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("RenderVideo: " + ex.Message); }
            }

            bool sent = false;
            if (video != null)
            {
                await BotCallAsync(token, "sendChatAction", ct, Field("chat_id", chatId), Field("action", "upload_video")).ConfigureAwait(false);
                var form = new MultipartFormDataContent();   // disposed by the call
                AddPart(form, "chat_id", chatId.ToString(CultureInfo.InvariantCulture));
                AddPart(form, "caption", TextNormalizer.Normalize(info));
                AddPart(form, "reply_markup", TextNormalizer.Normalize(markup));
                AddPart(form, "width", video.Width.ToString(CultureInfo.InvariantCulture));
                AddPart(form, "height", video.Height.ToString(CultureInfo.InvariantCulture));
                AddPart(form, "duration", video.Seconds.ToString(CultureInfo.InvariantCulture));
                AddPart(form, "supports_streaming", "true");
                var file = new ByteArrayContent(video.Mp4);
                file.Headers.ContentType = new MediaTypeHeaderValue("video/mp4");
                form.Add(file, "\"video\"", "\"card.mp4\"");
                sent = await BotCallAsync(token, "sendVideo", ct, form).ConfigureAwait(false) != null;
            }
            if (!sent) await SendCheckAsync(token, chatId, info + "\n\n" + CheckText.NoVideo, markup, ct).ConfigureAwait(false);
            if (waitingId.HasValue)
                await BotCallAsync(token, "deleteMessage", ct, Field("chat_id", chatId), Field("message_id", waitingId.Value)).ConfigureAwait(false);
        }

        private static void AddPart(MultipartFormDataContent form, string name, string value)
        {
            form.Add(new StringContent(value, Encoding.UTF8), "\"" + name + "\"");
        }

        private Task SendCheckAsync(string token, long chatId, string text, string markup, CancellationToken ct)
        {
            return BotCallAsync(token, "sendMessage", ct, Field("chat_id", chatId), Field("text", text), Field("reply_markup", markup));
        }

        /// <summary>What is printed on the card, as text (a photo caption: at most 1024 characters).</summary>
        private static string InfoText(Student s)
        {
            var sb = new StringBuilder();
            Action<string, string> line = (label, value) =>
            {
                value = (value ?? "").Trim();
                if (value.Length > 80) value = value.Substring(0, 80);
                sb.Append(label).Append(": ").Append(value.Length == 0 ? "—" : value).Append('\n');
            };
            line("🪪 " + StudentCorrectionParser.LabelId, s.StudentId);
            line(StudentCorrectionParser.LabelNameKh, s.NameKh);
            line(StudentCorrectionParser.LabelNameEn, (s.NameEn ?? "").ToUpperInvariant());
            line(StudentCorrectionParser.LabelGender, KhmerText.Gender(s.Gender));
            line(StudentCorrectionParser.LabelDob, KhmerText.Date(s.DateOfBirth));
            line("មហាវិទ្យាល័យ", s.Faculty);
            line("កម្រិត", s.Level);
            line("ជំនាន់ទី", KhmerText.Generation(s.Generation));
            string expiry = KhmerText.Expiry(s.ValidUntil);
            if (expiry.Length > 0) sb.Append(expiry).Append('\n');
            return sb.Append('\n').Append(CheckText.FixHint).ToString();
        }

        /// <summary>Under a card: its video (not under the video itself), correct what is wrong, send a new photo, check again.</summary>
        private static string FoundMarkup(Student s, bool video)
        {
            var rows = new List<object>();
            if (!video) rows.Add(Row(RawButton(CheckText.OpenVideo, WithId(CheckVideo, s))));
            rows.Add(Row(RawButton(CheckText.Fix, WithId(CheckFix, s))));
            rows.Add(Row(RawButton(PhotoText.Open, WithId(CheckPhoto, s))));
            rows.Add(Row(RawButton(CheckText.Again, AgainData(video ? CheckKind.Video : CheckKind.Card))));
            return Markup(rows.ToArray());
        }

        /// <summary>The callback_data with the student's NPIC-ID, when it fits in a button; without it, the bot asks for it.</summary>
        private static string WithId(string action, Student s)
        {
            string data = action + (s.StudentId ?? "").Trim();
            return Encoding.UTF8.GetByteCount(data) > 64 ? action : data;
        }

        private static Dictionary<string, object> RawButton(string text, string data)
        {
            return new Dictionary<string, object> { { "text", text }, { "callback_data", data } };
        }
    }
}
