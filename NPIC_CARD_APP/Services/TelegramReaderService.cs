using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Telegram answered a Bot API call with ok = false (or not with JSON at all).</summary>
    public sealed class TelegramApiException : Exception
    {
        public TelegramApiException(int errorCode, string description, int retryAfter)
            : base(SecureTokenProvider.Redact(description))
        {
            ErrorCode = errorCode;
            RetryAfter = retryAfter;
        }

        /// <summary>HTTP-like error code: 401 / 404 bad token, 409 another reader or a webhook, 429 too many requests…</summary>
        public int ErrorCode { get; private set; }

        /// <summary>Seconds Telegram asked to wait (429), else 0.</summary>
        public int RetryAfter { get; private set; }
    }

    /// <summary>
    /// Reads new text messages and media captions from the Telegram groups / supergroups (forum topics included) a bot is
    /// in, by long polling getUpdates, and saves them with <see cref="JsonStorageService"/>.
    /// <para>
    /// <see cref="StartAsync"/> checks the token with getMe, then polls on a background task until <see cref="StopAsync"/>.
    /// The offset moves past an update only once its message is saved, so nothing is lost when saving fails: it is read
    /// again on the next connect. 401 / 404 (bad token) and 409 (another reader or a webhook) stop the reader; 429 waits
    /// as long as Telegram asks; network errors retry after 2, 4, 8, 16, then every 30 seconds.
    /// </para>
    /// <para>The events are raised on background threads: subscribers marshal to the UI thread themselves.</para>
    /// </summary>
    public sealed partial class TelegramReaderService : IDisposable
    {
        public const int PollTimeoutSeconds = 50;
        private static readonly int[] BackoffSeconds = { 2, 4, 8, 16, 30 };
        // callback_query: the buttons of the commands (TelegramReaderService.UpdateButtons.cs, .Check.cs, .Message.cs).
        private static readonly string AllowedUpdates = Uri.EscapeDataString("[\"message\",\"edited_message\",\"callback_query\"]");

        private readonly HttpClient _http;
        private readonly object _gate = new object();
        private CancellationTokenSource _cts;
        private Task _loop;
        private long _offset;
        private ReaderStatus _status = ReaderStatus.Disconnected;
        private string _statusDetail = "";
        private bool _disposed;

        static TelegramReaderService()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        public TelegramReaderService(JsonStorageService store)
        {
            if (store == null) throw new ArgumentNullException("store");
            Store = store;
            Corrections = new StudentCorrectionStore(store.FilePath);
            Messages = new StudentMessageStore(store.FilePath);
            Photos = new StudentPhotoStore(store.FilePath);
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(PollTimeoutSeconds + 15) };
        }

        /// <summary>Finds a student of the loaded list by NPIC-ID (null = not found); <paramref name="listLoaded"/> false when no list is loaded.</summary>
        public delegate Models.Student StudentFinder(string studentId, out bool listLoaded);

        /// <summary>
        /// Called on the reader's background thread for each /update request, to show the student's values now and to
        /// tell the student when the NPIC-ID is not in the list. Null = no check.
        /// </summary>
        public StudentFinder FindStudent { get; set; }

        /// <summary>
        /// Called on the reader's background thread for a correction a student wrote in their own words in a group (no
        /// NPIC-ID): the student of the loaded list it is about, or null when none or several
        /// (<see cref="StudentCorrectionTextReader.Match"/>). Null = the staff type the NPIC-ID on Student Corrections.
        /// </summary>
        public Func<StudentCorrection, Models.Student> MatchStudent { get; set; }

        /// <summary>The /update requests of the students (student-corrections.json / .xlsx next to messages.json).</summary>
        public StudentCorrectionStore Corrections { get; private set; }

        /// <summary>
        /// A student sent a correction with /update, or wrote one in a group, and it was saved (request, and why
        /// student-corrections.xlsx could not be written — already translated — or null when it was). A correction written in
        /// a group may have no <see cref="StudentCorrection.StudentId"/> yet.
        /// </summary>
        public event Action<StudentCorrection, string> CorrectionReceived;

        /// <summary>Status changed (new status, a line for the user — already redacted, may be empty).</summary>
        public event Action<ReaderStatus, string> StatusChanged;

        /// <summary>A message was saved: a new one, or an edit of a saved one.</summary>
        public event Action<TelegramMessage> MessageReceived;

        /// <summary>A problem that stopped the reader, or that the user should know about (already redacted).</summary>
        public event Action<string> ErrorOccurred;

        public JsonStorageService Store { get; private set; }

        public ReaderStatus Status
        {
            get { lock (_gate) return _status; }
        }

        /// <summary>The line shown with <see cref="Status"/>, e.g. the last error or the retry countdown.</summary>
        public string StatusDetail
        {
            get { lock (_gate) return _statusDetail; }
        }

        /// <summary>@username of the bot (from getMe), once a token was accepted.</summary>
        public string BotUsername { get; private set; }

        /// <summary>Id of the bot being read (from getMe) once a token was accepted; null while checking a new one.</summary>
        public long? BotId { get; private set; }

        /// <summary>True from Start until the reader stops (Validating, Connecting, Connected, Reconnecting).</summary>
        public bool IsActive
        {
            get
            {
                ReaderStatus s = Status;
                return s == ReaderStatus.Validating || s == ReaderStatus.Connecting || s == ReaderStatus.Connected
                    || s == ReaderStatus.Reconnecting;
            }
        }

        /// <summary>
        /// Checks the token (getMe) and starts reading. False when it could not start; the reason was sent through
        /// <see cref="ErrorOccurred"/> and is in <see cref="StatusDetail"/>. Does nothing (false) while already active.
        /// </summary>
        public async Task<bool> StartAsync(string token)
        {
            token = (token ?? "").Trim();
            CancellationTokenSource cts;
            lock (_gate)
            {
                if (_disposed) throw new ObjectDisposedException(GetType().Name);
                if (_cts != null) return false;   // already starting, running or stopping
                cts = _cts = new CancellationTokenSource();
            }
            CancellationToken ct = cts.Token;   // read now: StopAsync may dispose cts while this method waits

            if (!SecureTokenProvider.LooksValid(token))
            {
                Fail(cts, Lang.T("This is not a bot token. Copy it again from @BotFather: it looks like 123456789:AAH…"));
                return false;
            }

            BotId = null;   // the previous bot's, until getMe answers for this token
            SetStatus(ReaderStatus.Validating, "");
            try
            {
                await Task.Run(() => Store.Load()).ConfigureAwait(false);
            }
            catch (InvalidDataException ex)
            {
                Fail(cts, ex.Message);
                return false;
            }

            try
            {
                var me = await CallAsync(token, "getMe", ct).ConfigureAwait(false) as Dictionary<string, object>;
                BotUsername = TelegramMessage.Json.Str(me, "username") ?? "";
                BotId = TelegramMessage.Json.Long(me, "id") ?? SecureTokenProvider.BotIdOf(token);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return false;   // Stop during the check: StopAsync sets the status
            }
            catch (TelegramApiException ex) when (ex.ErrorCode == 401 || ex.ErrorCode == 404)
            {
                Fail(cts, Lang.T("Telegram did not accept this bot token (wrong or revoked). Get the token again from @BotFather."));
                return false;
            }
            catch (Exception ex) when (IsTransient(ex))
            {
                Fail(cts, Lang.T("Could not reach Telegram. Check the internet connection, then connect again.") + "\n" + Describe(ex));
                return false;
            }

            await RegisterUpdateCommandAsync(token, ct).ConfigureAwait(false);

            lock (_gate)
            {
                if (_cts != cts || ct.IsCancellationRequested) return false;
                _status = ReaderStatus.Connecting;
                _statusDetail = "";
                _loop = Task.Run(() => PollLoopAsync(token, cts));
            }
            RaiseStatus(ReaderStatus.Connecting, "");
            return true;
        }

        /// <summary>Stops reading and waits for the poll in progress to end. Safe to call when not running.</summary>
        public async Task StopAsync()
        {
            CancellationTokenSource cts;
            Task loop;
            lock (_gate)
            {
                cts = _cts;
                loop = _loop;
                if (cts == null) return;
            }
            SetStatus(ReaderStatus.Stopping, "");
            cts.Cancel();
            if (loop != null)
            {
                try { await loop.ConfigureAwait(false); }
                catch (Exception) { }   // the loop reports its own errors
            }
            lock (_gate)
            {
                if (_cts == cts)
                {
                    _cts = null;
                    _loop = null;
                }
            }
            cts.Dispose();
            SetStatus(ReaderStatus.Disconnected, "");
        }

        /// <summary>Stops (waiting at most 3 seconds for the poll in progress) and releases the HTTP client.</summary>
        public void Dispose()
        {
            CancellationTokenSource cts;
            Task loop;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                cts = _cts;
                loop = _loop;
                _cts = null;
                _loop = null;
            }
            if (cts != null)
            {
                cts.Cancel();
                // The loop never needs the UI thread (ConfigureAwait(false), events are raised, not invoked), so waiting
                // here while the window closes cannot dead-lock.
                if (loop != null)
                {
                    try { loop.Wait(TimeSpan.FromSeconds(3)); }
                    catch (AggregateException) { }
                }
            }
            _http.Dispose();
        }

        // ===================== Polling =====================

        private async Task PollLoopAsync(string token, CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            int failures = 0;
            while (!ct.IsCancellationRequested)
            {
                object result;
                try
                {
                    string query = "getUpdates?offset=" + _offset.ToString(CultureInfo.InvariantCulture)
                        + "&timeout=" + PollTimeoutSeconds + "&allowed_updates=" + AllowedUpdates;
                    result = await CallAsync(token, query, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch (TelegramApiException ex) when (ex.ErrorCode == 401 || ex.ErrorCode == 404)
                {
                    Fail(cts, Lang.T("Telegram no longer accepts the bot token (it was revoked or changed). Get the new token from @BotFather and connect again."));
                    return;
                }
                catch (TelegramApiException ex) when (ex.ErrorCode == 409)
                {
                    Fail(cts, Lang.T("Another program is already reading this bot's messages, or the bot has a webhook. " +
                        "Close the other reader (another Card Studio, another PC), or delete the webhook, then connect again.")
                        + "\n" + ex.Message);
                    return;
                }
                catch (TelegramApiException ex) when (ex.ErrorCode == 429)
                {
                    int wait = Math.Max(1, ex.RetryAfter);
                    SetStatus(ReaderStatus.Reconnecting, Lang.F("Telegram asked to wait {0} s (too many requests).", wait));
                    if (!await DelayAsync(wait, ct).ConfigureAwait(false)) return;
                    continue;
                }
                catch (Exception ex) when (IsTransient(ex))
                {
                    int wait = BackoffSeconds[Math.Min(failures, BackoffSeconds.Length - 1)];
                    failures++;
                    SetStatus(ReaderStatus.Reconnecting, Lang.F("Connection problem — trying again in {0} s.", wait) + " " + Describe(ex));
                    if (!await DelayAsync(wait, ct).ConfigureAwait(false)) return;
                    continue;
                }

                failures = 0;
                if (Status != ReaderStatus.Connected) SetStatus(ReaderStatus.Connected, "");

                var updates = result as object[];
                if (updates == null) continue;
                foreach (object item in updates)
                {
                    if (ct.IsCancellationRequested) return;
                    var update = item as Dictionary<string, object>;
                    long? updateId = TelegramMessage.Json.Long(update, "update_id");
                    if (!updateId.HasValue) continue;

                    TelegramMessage message = TelegramMessage.FromUpdate(update, DateTimeOffset.Now);
                    if (message != null)
                    {
                        message.BotId = BotId;
                        TelegramMessage saved;
                        bool changed;
                        try
                        {
                            saved = Store.Upsert(message, out changed);
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
                        {
                            Fail(cts, Lang.F("Could not save a message to {0}:", Store.FilePath) + " " + SecureTokenProvider.Redact(ex.Message)
                                + "\n" + Lang.T("It will be read again the next time you connect."));
                            return;
                        }
                        if (changed) Raise(MessageReceived, saved);
                    }
                    if (!await HandleStudentCommandAsync(token, update, cts).ConfigureAwait(false)) return;
                    _offset = updateId.Value + 1;   // confirmed to Telegram by the next getUpdates
                }
            }
        }

        /// <summary>Waits; false when stopped meanwhile.</summary>
        private static async Task<bool> DelayAsync(int seconds, CancellationToken ct)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), ct).ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        // ===================== Student corrections (/update) =====================

        /// <summary>
        /// Students correct their information by sending /update to the bot (in a private chat, or in a group) with a
        /// filled-in form (<see cref="StudentCorrectionParser.Template"/>). In a private chat the form alone works too, and
        /// /update alone, /start (or any other message) opens the buttons instead: one per field, each asking for the new
        /// value, with a Back button (<see cref="StartButtonsAsync"/>). In a group, /update alone gets the form and a button
        /// that opens the buttons in a private chat with the bot. A request is saved in <see cref="Corrections"/> (JSON
        /// first, then the workbook), the student gets an answer and <see cref="CorrectionReceived"/> is raised.
        /// In a group, a correction written in the student's own words (<see cref="StudentCorrectionTextReader.IsFreeText"/>)
        /// is saved too, as Import Chat Export would, and answered (<see cref="SaveFreeTextAsync"/>).
        /// False when the request could not be saved: the reader then stops, and the update is read again on the next connect.
        /// </summary>
        private async Task<bool> HandleStudentCommandAsync(string token, Dictionary<string, object> update, CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            var button = TelegramMessage.Json.Obj(update, "callback_query");
            if (button != null)
            {
                string data = TelegramMessage.Json.Str(button, "data") ?? "";
                if (data.StartsWith(CheckPrefix, StringComparison.Ordinal))
                    await HandleCheckButtonAsync(token, button, ct).ConfigureAwait(false);
                else if (data.StartsWith(MessagePrefix, StringComparison.Ordinal))
                    await HandleMessageButtonAsync(token, button, ct).ConfigureAwait(false);
                else return await HandleButtonAsync(token, button, cts).ConfigureAwait(false);
                return true;
            }

            var msg = TelegramMessage.Json.Obj(update, "message");
            bool edited = false;
            if (msg == null)
            {
                msg = TelegramMessage.Json.Obj(update, "edited_message");
                edited = msg != null;
            }
            if (msg == null) return true;

            var chat = TelegramMessage.Json.Obj(msg, "chat");
            string chatType = TelegramMessage.Json.Str(chat, "type");
            bool isPrivate = chatType == "private";
            if (!isPrivate && chatType != "group" && chatType != "supergroup") return true;
            long? chatId = TelegramMessage.Json.Long(chat, "id"), messageId = TelegramMessage.Json.Long(msg, "message_id");
            if (!chatId.HasValue || !messageId.HasValue) return true;

            var from = TelegramMessage.Json.Obj(msg, "from");
            if (TelegramMessage.Json.Bool(from, "is_bot")) return true;
            string text = TelegramMessage.Json.Str(msg, "text");
            if (string.IsNullOrWhiteSpace(text)) text = TelegramMessage.Json.Str(msg, "caption");
            bool noText = string.IsNullOrWhiteSpace(text);
            if (noText && !isPrivate) return true;
            text = noText ? "" : TextNormalizer.Normalize(text);   // ស+ី+ុ typed on a phone = ស+៊+ី in the student list

            long? thread = TelegramMessage.Json.Bool(msg, "is_topic_message") ? TelegramMessage.Json.Long(msg, "message_thread_id") : null;
            Func<string, Task> reply = answer => edited ? Task.FromResult(0)
                : ReplyQuietlyAsync(token, chatId.Value, thread, messageId.Value, answer, ct);
            // In a group: the answer, with a button that opens the /update buttons in a private chat with the bot.
            Func<string, Task> groupReply = answer => edited ? Task.FromResult(0)
                : ReplyQuietlyAsync(token, chatId.Value, thread, messageId.Value, answer, ct, OpenBotMarkup());

            string command = StudentCorrectionParser.CommandOf(text);

            // /message: to the staff, only ever from a private chat. A picture without a caption is refused there.
            if (isPrivate)
            {
                // A photo for the card, asked for by /photo or sent with it as the caption.
                if (!edited && MediaKeys.Any(msg.ContainsKey) && (command == "photo" || command == null && AwaitsPhoto(chatId.Value)))
                    return await HandlePhotoAsync(token, msg, chatId.Value, messageId.Value, text, command == "photo", cts).ConfigureAwait(false);

                bool? handled = await HandleStaffMessageAsync(token, msg, chatId.Value, messageId.Value, text, command, edited, cts).ConfigureAwait(false);
                if (handled.HasValue) return handled.Value;
                if (noText) return true;
            }
            else if (command == "message")
            {
                if (!edited)
                    await ReplyQuietlyAsync(token, chatId.Value, thread, messageId.Value, MessageText.PrivateOnly, ct,
                        OpenBotMarkup(MessageText.Open, "message")).ConfigureAwait(false);
                return true;
            }

            // /check, /video and /photo (or the button of a group's answer, "/start check"): the student's information with the
            // picture or video of the card, or a new photo for it. Only ever in a private chat.
            string card = isPrivate && command == "start" ? UpdateArgument(text) : command;
            if (card == "check" || card == "video" || card == "photo")
            {
                if (edited) return true;
                CheckKind kind = card == "video" ? CheckKind.Video : card == "photo" ? CheckKind.Photo : CheckKind.Card;
                if (isPrivate)
                    await StartCheckAsync(token, chatId.Value, command == card ? TextAfterCommand(text) : null, kind, ct).ConfigureAwait(false);
                else
                    await ReplyQuietlyAsync(token, chatId.Value, thread, messageId.Value, kind == CheckKind.Photo ? PhotoText.PrivateOnly : CheckText.PrivateOnly, ct,
                        OpenBotMarkup(kind == CheckKind.Video ? CheckText.OpenVideo : kind == CheckKind.Photo ? PhotoText.Open : CheckText.Open, card)).ConfigureAwait(false);
                return true;
            }
            if (isPrivate && !edited && command == null && AwaitsCheck(chatId.Value) && !StudentCorrectionParser.LooksLikeForm(text))
            {
                await CheckAsync(token, chatId.Value, text, ct).ConfigureAwait(false);
                return true;
            }

            if (isPrivate && !edited && command == null && AwaitsPhoto(chatId.Value) && !StudentCorrectionParser.LooksLikeForm(text))
            {
                await SendCheckAsync(token, chatId.Value, PhotoText.NeedPicture, PhotoCancelMarkup(), ct).ConfigureAwait(false);
                return true;
            }

            // Buttons (private chat): the value the student types for the field they picked.
            if (isPrivate && !edited && command == null && AwaitsTypedValue(chatId.Value) && !StudentCorrectionParser.LooksLikeForm(text))
            {
                await TypedValueAsync(token, chatId.Value, text, ct).ConfigureAwait(false);
                return true;
            }

            bool isUpdate = StudentCorrectionParser.IsUpdateCommand(command)
                || isPrivate && command == null && StudentCorrectionParser.LooksLikeForm(text);

            var c = new StudentCorrection
            {
                ChatId = chatId.Value,
                ChatTitle = isPrivate ? "" : TelegramMessage.Json.Str(chat, "title") ?? "",
                MessageId = messageId.Value,
                ThreadId = thread,
                SenderId = TelegramMessage.Json.Long(from, "id"),
                SenderName = ((TelegramMessage.Json.Str(from, "first_name") ?? "") + " " + (TelegramMessage.Json.Str(from, "last_name") ?? "")).Trim(),
                SenderUsername = TelegramMessage.Json.Str(from, "username"),
                ReceivedLocal = DateTime.Now,
                Text = text
            };

            if (!isUpdate)
            {
                // In a private chat every other message opens the buttons; in a group only the bot's own commands get an
                // answer, and a correction written in the student's own words is saved without one.
                if (isPrivate)
                {
                    if (!edited) await StartButtonsAsync(token, chatId.Value, null, true, ct).ConfigureAwait(false);
                }
                else if (command == "start" || command == "help") await groupReply(BotText.Welcome).ConfigureAwait(false);
                else if (command == null && !StudentCorrectionParser.LooksLikeForm(text))
                    return await SaveFreeTextAsync(c, edited, reply, cts).ConfigureAwait(false);
                return true;
            }

            if (!StudentCorrectionParser.Parse(text, c))
            {
                // "/update" alone (or "/update NPIC-0012"): the buttons in a private chat, the form to fill in in a group.
                if (isPrivate)
                {
                    if (!edited) await StartButtonsAsync(token, chatId.Value, UpdateArgument(text), false, ct).ConfigureAwait(false);
                }
                else await groupReply(BotText.SendForm).ConfigureAwait(false);
                return true;
            }
            if (string.IsNullOrWhiteSpace(c.StudentId))
            {
                await reply(BotText.NoId).ConfigureAwait(false);
                return true;
            }
            if (c.Changes().Count == 0)
            {
                await reply(BotText.NothingToChange).ConfigureAwait(false);
                return true;
            }
            return await SaveCorrectionAsync(c, reply, cts).ConfigureAwait(false);
        }

        /// <summary>
        /// A message of a group that may be a correction in the student's own words ("លេខរៀងទី 14 ខុសថ្ងៃខែកំណើត…"): saved as
        /// Import Chat Export saves one (<see cref="StudentCorrectionTextReader"/>), about the student of the loaded list
        /// whose name it gives (<see cref="MatchStudent"/>), or with no NPIC-ID for the staff to type. The student gets
        /// "received" (<see cref="BotText.ReceivedFreeText"/>, through <paramref name="reply"/>, which skips edits).
        /// The same text again in the same group (forwarded into another topic) is not a new request and gets no answer;
        /// an edit is read again while the request waits (keeping its NPIC-ID), and left alone once it is done.
        /// False when it could not be saved: the reader stops.
        /// </summary>
        private async Task<bool> SaveFreeTextAsync(StudentCorrection c, bool edited, Func<string, Task> reply, CancellationTokenSource cts)
        {
            if (!StudentCorrectionTextReader.ReadFreeText(c)) return true;

            StudentCorrection saved = null;
            string textKey = TelegramNameFinder.NameKey(c.Text);
            foreach (StudentCorrection x in Corrections.Items)
            {
                if (x.Key == c.Key) saved = x;
                else if (x.ChatId == c.ChatId && TelegramNameFinder.NameKey(x.Text) == textKey) return true;
            }
            if (saved != null)
            {
                if (!edited || !saved.IsPending) return true;   // read already, or updated / rejected since
                c.ReceivedLocal = saved.ReceivedLocal;
                c.StudentId = saved.StudentId;                   // matched, or typed by the staff
            }

            Models.Student s = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(c.StudentId))
                {
                    StudentFinder find = FindStudent;
                    bool listLoaded;
                    if (find != null) s = find(c.StudentId, out listLoaded);
                }
                else
                {
                    Func<StudentCorrection, Models.Student> match = MatchStudent;
                    if (match != null) s = match(c);
                    if (s != null) c.StudentId = (s.StudentId ?? "").Trim();
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("MatchStudent: " + ex.Message); }
            StudentCorrectionStore.FillCurrent(c, s);
            StudentCorrectionTextReader.Resolve(c, s);
            // The answer for a message in the student's own words, in place of the one for a /update form.
            Func<string, Task> received = formAnswer => reply(BotText.ReceivedFreeText(c));
            return await SaveCorrectionAsync(c, received, cts, true).ConfigureAwait(false);
        }

        /// <summary>
        /// Saves a request (typed form or buttons): the student's values now (unless <paramref name="studentFilled"/>), the
        /// JSON file, the workbook, then the answer (<paramref name="reply"/>, null = none) and <see cref="CorrectionReceived"/>.
        /// False when it could not be saved: the reader stops.
        /// </summary>
        private async Task<bool> SaveCorrectionAsync(StudentCorrection c, Func<string, Task> reply, CancellationTokenSource cts,
                                                     bool studentFilled = false)
        {
            bool listLoaded = false;
            StudentFinder find = FindStudent;
            if (find != null && !studentFilled)
            {
                try { StudentCorrectionStore.FillCurrent(c, find(c.StudentId, out listLoaded)); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("FindStudent: " + ex.Message); }
            }

            try
            {
                Corrections.Upsert(c);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Fail(cts, Lang.F("Could not save a student's correction to {0}:", Corrections.FilePath) + " " + ex.Message
                    + "\n" + Lang.T("It will be read again the next time you connect."));
                return false;
            }

            string excelProblem = null;
            try
            {
                Corrections.WriteExcel();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                excelProblem = Lang.F("{0} could not be written (is it open in Excel?). The request is saved and will be in it next time.",
                    Path.GetFileName(Corrections.ExcelPath)) + " " + ex.Message;
            }

            if (reply != null) await reply(BotText.Received(c, listLoaded)).ConfigureAwait(false);
            Action<StudentCorrection, string> handler = CorrectionReceived;
            if (handler != null)
            {
                try { handler(c, excelProblem); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Telegram CorrectionReceived handler: " + ex.Message); }
            }
            return true;
        }

        /// <summary>
        /// Tells the student, as an answer to their /update message, that their information was corrected
        /// (<paramref name="updated"/>) or that the request was not accepted. Works whether or not the reader is connected.
        /// Throws like <see cref="PostToTopicAsync"/>; <see cref="Explain"/> gives the reason for the user.
        /// </summary>
        public async Task NotifyStudentAsync(string token, StudentCorrection c, bool updated, CancellationToken ct)
        {
            token = CheckToken(token);
            string text = updated ? BotText.Updated(c) : BotText.Rejected(c);
            var fields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("chat_id", c.ChatId.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("text", text),
                new KeyValuePair<string, string>("reply_parameters",
                    "{\"message_id\":" + c.MessageId.ToString(CultureInfo.InvariantCulture) + ",\"allow_sending_without_reply\":true}")
            };
            if (c.ThreadId.HasValue)
                fields.Add(new KeyValuePair<string, string>("message_thread_id", c.ThreadId.Value.ToString(CultureInfo.InvariantCulture)));
            await CallAsync(token, "sendMessage", ct, Form(fields)).ConfigureAwait(false);
        }

        /// <summary>Answers a student's message; a failure (network, the student blocked the bot…) is only logged.</summary>
        private async Task ReplyQuietlyAsync(string token, long chatId, long? threadId, long replyTo, string text, CancellationToken ct,
                                             string replyMarkup = null)
        {
            var fields = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("chat_id", chatId.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("text", text),
                new KeyValuePair<string, string>("reply_parameters",
                    "{\"message_id\":" + replyTo.ToString(CultureInfo.InvariantCulture) + ",\"allow_sending_without_reply\":true}")
            };
            if (threadId.HasValue)
                fields.Add(new KeyValuePair<string, string>("message_thread_id", threadId.Value.ToString(CultureInfo.InvariantCulture)));
            if (replyMarkup != null) fields.Add(new KeyValuePair<string, string>("reply_markup", replyMarkup));
            try
            {
                await CallAsync(token, "sendMessage", ct, Form(fields)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex) when (IsTransient(ex))
            {
                System.Diagnostics.Debug.WriteLine("Telegram reply: " + SecureTokenProvider.Redact(ex.Message));
            }
        }

        /// <summary>The commands students use, in the order of the bot's menu, with what the menu says about them.</summary>
        private static readonly KeyValuePair<string, string>[] BotCommands =
        {
            Field("update", BotText.UpdateCommandDescription), Field("check", CheckText.CommandDescription),
            Field("video", CheckText.VideoCommandDescription), Field("photo", PhotoText.CommandDescription),
            Field("message", MessageText.CommandDescription), Field("start", BotText.StartCommandDescription)
        };

        private static Dictionary<string, object> CommandEntry(string command, string description)
        {
            return new Dictionary<string, object> { { "command", command }, { "description", description } };
        }

        /// <summary>
        /// Adds the bot's commands (<see cref="BotCommands"/>) to its command menu in Telegram, keeping those it already has.
        /// Best effort: a failure does not stop the reader.
        /// </summary>
        private async Task RegisterUpdateCommandAsync(string token, CancellationToken ct)
        {
            try
            {
                var existing = await CallAsync(token, "getMyCommands", ct).ConfigureAwait(false) as object[] ?? new object[0];
                List<Dictionary<string, object>> commands = existing.OfType<Dictionary<string, object>>()
                    .Where(c => !string.IsNullOrEmpty(TelegramMessage.Json.Str(c, "command")))
                    .Select(c => CommandEntry(TelegramMessage.Json.Str(c, "command"),
                        TelegramMessage.Json.Str(c, "description") ?? TelegramMessage.Json.Str(c, "command")))
                    .ToList();
                int before = commands.Count, at = 0;   // a missing one goes after the one before it in BotCommands
                foreach (KeyValuePair<string, string> c in BotCommands)
                {
                    int known = commands.FindIndex(x => (string)x["command"] == c.Key);
                    if (known >= 0) { at = known + 1; continue; }
                    commands.Insert(at++, CommandEntry(c.Key, c.Value));
                }
                if (commands.Count == before) return;
                await CallAsync(token, "setMyCommands", ct, Form(new[]
                {
                    new KeyValuePair<string, string>("commands", new JavaScriptSerializer().Serialize(commands))
                })).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex) when (IsTransient(ex))
            {
                System.Diagnostics.Debug.WriteLine("Telegram setMyCommands: " + SecureTokenProvider.Redact(ex.Message));
            }
        }

        /// <summary>What the bot answers students — always in Khmer, whatever language Card Studio is shown in.</summary>
        private static class BotText
        {
            public const string UpdateCommandDescription = "កែព័ត៌មានដែលខុស (ឈ្មោះ ថ្ងៃខែឆ្នាំកំណើត…)";
            public const string StartCommandDescription = "របៀបកែព័ត៌មាន";

            private const string HowTo =
                "សូមចម្លងទម្រង់ខាងក្រោម បំពេញតែព័ត៌មានដែលខុស (ទុកចោលបន្ទាត់ដែលត្រឹមត្រូវ) រួចផ្ញើមកវិញ។\n" +
                "ថ្ងៃខែឆ្នាំកំណើត សរសេរជា ថ្ងៃ-ខែ-ឆ្នាំ ឧ. 15-03-2007\n\n";

            public static string Welcome
            {
                get
                {
                    return "សួស្ដី! 👋 Bot នេះទទួលសំណើកែព័ត៌មាននិស្សិតដែលខុស ដូចជា ឈ្មោះខ្មែរ ឈ្មោះឡាតាំង ភេទ ថ្ងៃខែឆ្នាំកំណើត។\n\n"
                        + HowTo + StudentCorrectionParser.Template;
                }
            }

            public static string SendForm
            {
                get { return "📝 " + HowTo + StudentCorrectionParser.Template; }
            }

            public static string NoId
            {
                get { return "⚠️ សូមបញ្ចូលអត្តលេខ (NPIC-ID) របស់អ្នក ដើម្បីយើងស្គាល់ថាជានិស្សិតណា។\n\n" + StudentCorrectionParser.Template; }
            }

            public static string NothingToChange
            {
                get { return "⚠️ មិនមានព័ត៌មានត្រូវកែទេ។ សូមបំពេញយ៉ាងហោចណាស់មួយបន្ទាត់ ក្រៅពីអត្តលេខ។\n\n" + StudentCorrectionParser.Template; }
            }

            public static string Received(StudentCorrection c, bool listLoaded)
            {
                var sb = new System.Text.StringBuilder("✅ បានទទួលសំណើកែព័ត៌មានរបស់អ្នក\n\n");
                sb.Append(StudentCorrectionParser.LabelId).Append(": ").Append(c.StudentId).Append('\n');
                foreach (KeyValuePair<string, string> change in c.Changes())
                    sb.Append(change.Key).Append(": ").Append(change.Value).Append('\n');
                if (listLoaded && !c.StudentFound)
                    sb.Append("\n⚠️ រកមិនឃើញអត្តលេខនេះក្នុងបញ្ជីនិស្សិតទេ។ សូមពិនិត្យអត្តលេខម្ដងទៀត ហើយផ្ញើ /update ថ្មី ប្រសិនបើខុស។\n");
                if (c.DateOfBirthUnclear)
                    sb.Append("\n⚠️ មិនអាចអានថ្ងៃខែឆ្នាំកំណើតបានច្បាស់ទេ។ សូមសរសេរជា ថ្ងៃ-ខែ-ឆ្នាំ ឧ. 15-03-2007\n");
                sb.Append("\nបុគ្គលិកនឹងពិនិត្យ និងកែប្រែឱ្យឆាប់ៗ។ អរគុណ! 🙏");
                return sb.ToString();
            }

            /// <summary>
            /// For a correction written in a group in the student's own words: what was read (the NPIC-ID only when one
            /// student of the list matched it, so a wrong match shows), without the /update hints of <see cref="Received"/>.
            /// </summary>
            public static string ReceivedFreeText(StudentCorrection c)
            {
                var sb = new System.Text.StringBuilder("✅ បានទទួលសំណើកែព័ត៌មានរបស់អ្នក\n\n");
                if (!string.IsNullOrWhiteSpace(c.StudentId))
                    sb.Append(StudentCorrectionParser.LabelId).Append(": ").Append(c.StudentId).Append('\n');
                foreach (KeyValuePair<string, string> change in c.Changes())
                    sb.Append(change.Key).Append(": ").Append(change.Value).Append('\n');
                sb.Append("\nបុគ្គលិកនឹងពិនិត្យ និងកែប្រែឱ្យឆាប់ៗ។ អរគុណ! 🙏");
                return sb.ToString();
            }

            /// <summary>The fields written to the student's record (from <paramref name="c"/>, as applied).</summary>
            public static string Updated(StudentCorrection c)
            {
                var sb = new System.Text.StringBuilder("✅ ព័ត៌មានរបស់អ្នកត្រូវបានកែរួចរាល់ហើយ\n\n");
                sb.Append(StudentCorrectionParser.LabelId).Append(": ").Append(c.StudentId).Append('\n');
                foreach (KeyValuePair<string, string> change in c.Changes())
                    if (change.Key != StudentCorrectionParser.LabelPhone && change.Key != StudentCorrectionParser.LabelNote)
                        sb.Append(change.Key).Append(": ").Append(change.Value).Append('\n');
                sb.Append("\nអរគុណ! 🙏");
                return sb.ToString();
            }

            public static string Rejected(StudentCorrection c)
            {
                string id = string.IsNullOrWhiteSpace(c.StudentId) ? "" : " (" + StudentCorrectionParser.LabelId + ": " + c.StudentId + ")";
                return "❌ សំណើកែព័ត៌មានរបស់អ្នក" + id + " មិនត្រូវបានទទួលយកទេ។\n" +
                       "សូមពិនិត្យព័ត៌មានម្ដងទៀត ហើយផ្ញើ /update ថ្មី ឬទាក់ទងការិយាល័យដោយផ្ទាល់។";
            }
        }

        // ===================== Forum topics =====================

        /// <summary>Longest text of one Telegram message.</summary>
        public const int MaxMessageLength = 4096;

        /// <summary>Longest name of a forum topic.</summary>
        public const int MaxTopicNameLength = 128;

        /// <summary>
        /// Creates the forum topic <paramref name="name"/> in the group <paramref name="chatId"/> (createForumTopic). Works
        /// whether or not the reader is connected. The group must have Topics turned on and the bot must be an admin there
        /// with the "Manage topics" right. Throws <see cref="TelegramApiException"/>, HttpRequestException /
        /// TaskCanceledException (no answer).
        /// </summary>
        /// <returns>The new topic's message_thread_id.</returns>
        public async Task<long> CreateTopicAsync(string token, long chatId, string name, CancellationToken ct)
        {
            token = CheckToken(token);
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new ArgumentException("A topic needs a name.", "name");
            if (name.Length > MaxTopicNameLength) name = name.Substring(0, MaxTopicNameLength);

            var topic = await CallAsync(token, "createForumTopic", ct, Form(new[]
            {
                new KeyValuePair<string, string>("chat_id", chatId.ToString(CultureInfo.InvariantCulture)),
                new KeyValuePair<string, string>("name", name)
            })).ConfigureAwait(false) as Dictionary<string, object>;
            long? threadId = TelegramMessage.Json.Long(topic, "message_thread_id");
            if (!threadId.HasValue) throw new TelegramApiException(0, "createForumTopic: no message_thread_id in the answer.", 0);
            return threadId.Value;
        }

        /// <summary>
        /// Posts <paramref name="text"/> in the forum topic <paramref name="threadId"/> of the group (sendMessage, split at
        /// line ends into messages of at most <see cref="MaxMessageLength"/>). Throws like <see cref="CreateTopicAsync"/>;
        /// <see cref="IsTopicGone"/> tells when the topic no longer exists.
        /// </summary>
        public async Task PostToTopicAsync(string token, long chatId, long threadId, string text, CancellationToken ct)
        {
            token = CheckToken(token);
            text = TextNormalizer.Normalize(text);   // before the split, so a part's length is its final length
            foreach (string part in SplitMessage(text))
                await CallAsync(token, "sendMessage", ct, Form(new[]
                {
                    new KeyValuePair<string, string>("chat_id", chatId.ToString(CultureInfo.InvariantCulture)),
                    new KeyValuePair<string, string>("message_thread_id", threadId.ToString(CultureInfo.InvariantCulture)),
                    new KeyValuePair<string, string>("text", part)
                })).ConfigureAwait(false);
        }

        /// <summary>Telegram answered that the forum topic posted to does not exist (any more): it was deleted.</summary>
        public static bool IsTopicGone(Exception ex)
        {
            var api = ex as TelegramApiException;
            if (api == null) return false;
            string d = api.Message ?? "";
            return d.IndexOf("thread not found", StringComparison.OrdinalIgnoreCase) >= 0
                || d.IndexOf("TOPIC_DELETED", StringComparison.OrdinalIgnoreCase) >= 0
                || d.IndexOf("TOPIC_ID_INVALID", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string CheckToken(string token)
        {
            token = (token ?? "").Trim();
            if (!SecureTokenProvider.LooksValid(token))
                throw new TelegramApiException(401, Lang.T("This is not a bot token. Copy it again from @BotFather: it looks like 123456789:AAH…"), 0);
            return token;
        }

        /// <summary>The text in parts of at most <see cref="MaxMessageLength"/>, cut at line ends where it can; no empty parts.</summary>
        private static List<string> SplitMessage(string text)
        {
            var parts = new List<string>();
            string rest = (text ?? "").Trim();
            while (rest.Length > MaxMessageLength)
            {
                int cut = rest.LastIndexOf('\n', MaxMessageLength - 1);
                if (cut <= 0) cut = MaxMessageLength;
                parts.Add(rest.Substring(0, cut).TrimEnd());
                rest = rest.Substring(cut).TrimStart();
            }
            if (rest.Length > 0) parts.Add(rest);
            return parts;
        }

        /// <summary>The reason a Bot API call failed, for the user (translated, redacted).</summary>
        public static string Explain(Exception ex)
        {
            var api = ex as TelegramApiException;
            if (api != null)
            {
                string d = api.Message ?? "";
                if (api.ErrorCode == 401 || api.ErrorCode == 404)
                    return Lang.T("Telegram did not accept this bot token (wrong or revoked). Get the token again from @BotFather.");
                if (d.IndexOf("not a forum", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Lang.T("Topics are not turned on in this group. In the group's settings turn on Topics, then try again.");
                if (d.IndexOf("not enough rights", StringComparison.OrdinalIgnoreCase) >= 0
                    || d.IndexOf("ADMIN_REQUIRED", StringComparison.OrdinalIgnoreCase) >= 0
                    || d.IndexOf("RIGHT_FORBIDDEN", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Lang.T("The bot cannot create topics in this group. Make it a group admin with the Manage topics right, then try again.");
                if (d.IndexOf("TOPIC_CLOSED", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Lang.T("This topic is closed. Reopen it in Telegram, or type another topic name, then try again.");
                if (d.IndexOf("chat not found", StringComparison.OrdinalIgnoreCase) >= 0
                    || d.IndexOf("kicked", StringComparison.OrdinalIgnoreCase) >= 0
                    || d.IndexOf("not a member", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Lang.T("The bot is no longer in this group. Add it to the group again, then try again.");
                if (api.ErrorCode == 429)
                    return Lang.F("Telegram asked to wait {0} s (too many requests).", Math.Max(1, api.RetryAfter));
                return Lang.F("Telegram: {0}", api.Message);
            }
            if (ex is TaskCanceledException || ex is HttpRequestException || ex is WebException || ex is IOException)
                return Lang.T("Could not reach Telegram. Check the internet connection, then connect again.") + " " + Describe(ex);
            return SecureTokenProvider.Redact(ex.Message);
        }

        /// <summary>
        /// The POST body of a Bot API call. Every value goes through <see cref="TextNormalizer.Normalize"/>: Khmer typed out
        /// of order (ស+ី+ុ) is sent as ស+៊+ី, accents are joined to their letters (NFC) and broken characters, which
        /// Telegram refuses, are replaced. Ids, numbers and other plain ASCII values are left as they are.
        /// </summary>
        private static FormUrlEncodedContent Form(IEnumerable<KeyValuePair<string, string>> fields)
        {
            var normalized = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> f in fields)
                normalized.Add(new KeyValuePair<string, string>(f.Key, TextNormalizer.Normalize(f.Value)));
            return new FormUrlEncodedContent(normalized);
        }

        /// <summary>
        /// One Bot API call: the "result" of an ok answer, else <see cref="TelegramApiException"/>. HttpClient timeouts come
        /// out as TaskCanceledException without <paramref name="ct"/> being cancelled. With <paramref name="form"/>, a POST
        /// of those fields (text of any length and script); without, a GET.
        /// </summary>
        private async Task<object> CallAsync(string token, string methodAndQuery, CancellationToken ct, HttpContent form = null)
        {
            string url = "https://api.telegram.org/bot" + token + "/" + methodAndQuery;
            using (form)
            using (HttpResponseMessage response = form == null
                ? await _http.GetAsync(url, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false)
                : await _http.PostAsync(url, form, ct).ConfigureAwait(false))
            {
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                Dictionary<string, object> json = null;
                try
                {
                    json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(body) as Dictionary<string, object>;
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }

                if (json != null && TelegramMessage.Json.Bool(json, "ok"))
                {
                    object result;
                    json.TryGetValue("result", out result);
                    return result;
                }

                long? code = TelegramMessage.Json.Long(json, "error_code");
                string description = TelegramMessage.Json.Str(json, "description");
                long? retryAfter = TelegramMessage.Json.Long(TelegramMessage.Json.Obj(json, "parameters"), "retry_after");
                throw new TelegramApiException(
                    code.HasValue ? (int)code.Value : (int)response.StatusCode,
                    string.IsNullOrEmpty(description) ? (int)response.StatusCode + " " + response.ReasonPhrase : description,
                    retryAfter.HasValue ? (int)Math.Min(retryAfter.Value, 3600) : 0);
            }
        }

        private static bool IsTransient(Exception ex)
        {
            return ex is HttpRequestException || ex is TaskCanceledException || ex is TelegramApiException
                || ex is WebException || ex is IOException;
        }

        /// <summary>Short, redacted reason of a failed call.</summary>
        private static string Describe(Exception ex)
        {
            var api = ex as TelegramApiException;
            if (api != null) return Lang.F("Telegram: {0}", api.Message);
            if (ex is TaskCanceledException) return Lang.T("No answer from Telegram (timed out).");
            Exception inner = ex;
            while (inner.InnerException != null) inner = inner.InnerException;
            return SecureTokenProvider.Redact(inner.Message);
        }

        // ===================== Status =====================

        /// <summary>Ends this run with an error (already translated): Error status, <see cref="ErrorOccurred"/>, ready for a new Start.</summary>
        private void Fail(CancellationTokenSource cts, string message)
        {
            message = SecureTokenProvider.Redact(message);
            lock (_gate)
            {
                if (_cts != cts) return;   // stopped meanwhile
                _cts = null;
                _loop = null;
                _status = ReaderStatus.Error;
                _statusDetail = message;
            }
            cts.Dispose();
            RaiseStatus(ReaderStatus.Error, message);
            Raise(ErrorOccurred, message);
        }

        private void SetStatus(ReaderStatus status, string detail)
        {
            detail = SecureTokenProvider.Redact(detail ?? "");
            lock (_gate)
            {
                if (_status == status && _statusDetail == detail) return;
                _status = status;
                _statusDetail = detail;
            }
            RaiseStatus(status, detail);
        }

        private void RaiseStatus(ReaderStatus status, string detail)
        {
            Action<ReaderStatus, string> handler = StatusChanged;
            if (handler == null) return;
            try { handler(status, detail); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Telegram StatusChanged handler: " + ex.Message); }
        }

        private static void Raise<T>(Action<T> handler, T value)
        {
            if (handler == null) return;
            try { handler(value); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Telegram event handler: " + ex.Message); }
        }
    }
}
