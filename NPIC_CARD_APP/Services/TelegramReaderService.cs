using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    public sealed class TelegramReaderService : IDisposable
    {
        public const int PollTimeoutSeconds = 50;
        private static readonly int[] BackoffSeconds = { 2, 4, 8, 16, 30 };
        private static readonly string AllowedUpdates = Uri.EscapeDataString("[\"message\",\"edited_message\"]");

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
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(PollTimeoutSeconds + 15) };
        }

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

            var topic = await CallAsync(token, "createForumTopic", ct, new FormUrlEncodedContent(new[]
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
            foreach (string part in SplitMessage(text))
                await CallAsync(token, "sendMessage", ct, new FormUrlEncodedContent(new[]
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
