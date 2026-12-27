using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// /update with buttons, in a private chat with the bot. The menu message has one button per field (NPIC-ID, Khmer
    /// name, Latin name, gender, date of birth, phone, note), then Send and Cancel, then /check and /message. A field button turns the
    /// message into "type the new value", with ⬅️ Back (and 🗑 Clear once it has a value); gender is two buttons instead. The value the
    /// student types is checked (NPIC-ID without spaces, a date of birth that can be read), then the menu comes again under
    /// it with the values so far. Send saves the request exactly like a typed /update form (<see cref="SaveCorrectionAsync"/>).
    /// <para>
    /// The NPIC-ID only says who the student is: it is never corrected. Once it is one of the loaded list it is locked (no
    /// button any more); a mistyped one can be typed again while it is not in the list, or after Cancel.
    /// </para>
    /// <para>
    /// What a student entered is kept in memory, one per chat, for 24 hours since its last use; a button of an older menu
    /// message only says to send /update again. Everything runs on the reader's poll loop, one update at a time.
    /// </para>
    /// </summary>
    public sealed partial class TelegramReaderService
    {
        private sealed class ButtonField
        {
            public readonly string Key, Label, Prompt, Example;
            public readonly int MaxLength;

            public ButtonField(string key, string label, string prompt, string example, int maxLength)
            {
                Key = key;
                Label = label;
                Prompt = prompt;
                Example = example;
                MaxLength = maxLength;
            }
        }

        private const string KeyId = "id", KeyGender = "g", KeyDob = "dob", KeyNameEn = "en";

        /// <summary>The fields, in the order of the menu; the labels are those of the typed form, so the request reads the same.</summary>
        private static readonly ButtonField[] ButtonFields =
        {
            new ButtonField(KeyId, StudentCorrectionParser.LabelId, "សូមវាយអត្តលេខ (NPIC-ID) របស់អ្នក", "ឧ. NPIC-2024-0012", 40),
            new ButtonField("kh", StudentCorrectionParser.LabelNameKh, "សូមវាយឈ្មោះខ្មែរដែលត្រឹមត្រូវ", "ឧ. សុខ សាន", 100),
            new ButtonField(KeyNameEn, StudentCorrectionParser.LabelNameEn, "សូមវាយឈ្មោះឡាតាំងដែលត្រឹមត្រូវ", "ឧ. SOK SAN", 100),
            new ButtonField(KeyGender, StudentCorrectionParser.LabelGender, "សូមជ្រើសរើសភេទ", null, 20),
            new ButtonField(KeyDob, StudentCorrectionParser.LabelDob, "សូមវាយថ្ងៃខែឆ្នាំកំណើត ជា ថ្ងៃ-ខែ-ឆ្នាំ", "ឧ. 15-03-2007", 40),
            new ButtonField("ph", StudentCorrectionParser.LabelPhone, "សូមវាយលេខទូរស័ព្ទរបស់អ្នក", "ឧ. 012 345 678", 40),
            new ButtonField("note", StudentCorrectionParser.LabelNote, "សូមសរសេរអ្វីដែលចង់ប្រាប់បន្ថែម", null, 300)
        };

        /// <summary>What one student entered so far (private chat id → session).</summary>
        private sealed class ButtonSession
        {
            public long ChatId;
            public long MessageId;          // the bot message that has the buttons now; 0 = none yet
            public string Awaiting;         // key of the field whose value is being typed, or null (menu)
            public bool IdNotFound;         // the NPIC-ID is not in the loaded student list
            public bool IdLocked;           // it is in the list: the student cannot change it any more
            public DateTime LastUsed;
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        private readonly Dictionary<long, ButtonSession> _buttonSessions = new Dictionary<long, ButtonSession>();
        private static readonly TimeSpan ButtonSessionLifetime = TimeSpan.FromHours(24);

        /// <summary>Prefix of the callback_data of every /update button (at most 64 bytes in all).</summary>
        private const string ButtonPrefix = "u:";
        private const string NoKeyboard = "{\"inline_keyboard\":[]}";

        private static class ButtonText
        {
            public const string Greeting = "សួស្ដី! 👋 Bot នេះទទួលសំណើកែព័ត៌មាននិស្សិតដែលខុស។\n"
                + "ដើម្បីមើលព័ត៌មាន និងរូបកាតរបស់អ្នក សូមចុច «" + CheckText.Open + "»។\n"
                + "ដើម្បីសរសេរទៅអ្នកគ្រប់គ្រង សូមចុច «" + MessageText.Open + "»។\n\n";
            public const string Title = "📝 កែព័ត៌មាននិស្សិត\n\n";
            public const string HowTo = "👉 ចុចលើព័ត៌មានដែលខុស ដើម្បីបញ្ចូលព័ត៌មានត្រឹមត្រូវ។ បំពេញរួច ចុច «✅ ផ្ញើសំណើ»។";
            public const string IdNotFound = "⚠️ រកមិនឃើញអត្តលេខនេះក្នុងបញ្ជីនិស្សិតទេ។ សូមពិនិត្យម្ដងទៀត។";
            public const string EnterId = "🪪 បញ្ចូលអត្តលេខ (NPIC-ID)";
            public const string IdLocked = "🔒 អត្តលេខ (NPIC-ID) មិនអាចកែបានទេ។ បើវាយអត្តលេខខុស សូមចុច «❌ បោះបង់» រួចចាប់ផ្ដើមម្ដងទៀត។";
            public const string Entered = "បានបញ្ចូល: ";
            public const string BackHint = "ចុច «⬅️ ត្រឡប់ក្រោយ» ដើម្បីត្រឡប់ទៅបញ្ជីវិញ។";
            public const string Back = "⬅️ ត្រឡប់ក្រោយ";
            public const string Clear = "🗑 លុបចេញ";
            public const string Send = "✅ ផ្ញើសំណើ";
            public const string Cancel = "❌ បោះបង់";
            public const string Male = "👨 ប្រុស";
            public const string Female = "👩 ស្រី";
            public const string StartAgain = "📝 ចាប់ផ្ដើមម្ដងទៀត";
            public const string NewRequest = "📝 ផ្ញើសំណើថ្មី";
            public const string OpenBot = "📲 កែដោយចុចប៊ូតុង";
            public const string Cancelled = "❌ បានបោះបង់ការកែព័ត៌មាន។";
            public const string Expired = "⌛ ប៊ូតុងនេះលែងប្រើបានហើយ។ សូមផ្ញើ /update ម្ដងទៀត។";
            public const string PrivateOnly = "សូមប្រើប៊ូតុង នៅក្នុងការជជែកផ្ទាល់ជាមួយ bot។";
            public const string NeedId = "សូមបញ្ចូលអត្តលេខ (NPIC-ID) ជាមុនសិន។";
            public const string NeedChange = "សូមបញ្ចូលព័ត៌មានដែលត្រូវកែ យ៉ាងហោចណាស់មួយ ក្រៅពីអត្តលេខ។";
            public const string IdHasSpace = "អត្តលេខមិនមានដកឃ្លាទេ។ សូមវាយម្ដងទៀត។";
            public const string BadDate = "មិនអាចអានថ្ងៃខែឆ្នាំកំណើតបានទេ។ សូមសរសេរជា ថ្ងៃ-ខែ-ឆ្នាំ ឧ. 15-03-2007";
            public const string PickGender = "សូមចុចប៊ូតុង «ប្រុស» ឬ «ស្រី»។";
        }

        // ===================== Messages from the student =====================

        /// <summary>True when the student of this private chat picked a field and the bot waits for its value.</summary>
        private bool AwaitsTypedValue(long chatId)
        {
            ButtonSession s = ButtonSessionOf(chatId);
            return s != null && s.Awaiting != null;
        }

        /// <summary>
        /// Shows the menu as a new message (keeping what the student entered before: /update again only brings the buttons
        /// back down). <paramref name="presetId"/>: the NPIC-ID of "/update NPIC-0012".
        /// </summary>
        private async Task StartButtonsAsync(string token, long chatId, string presetId, bool greet, CancellationToken ct)
        {
            ButtonSession s = ButtonSessionOf(chatId);
            if (s == null)
            {
                s = new ButtonSession { ChatId = chatId };
                lock (_buttonSessions) _buttonSessions[chatId] = s;
            }
            else if (s.MessageId != 0)
                await RemoveKeyboardAsync(token, chatId, s.MessageId, ct).ConfigureAwait(false);   // one message has the buttons

            EndCheck(chatId);
            EndMessage(chatId);
            s.LastUsed = DateTime.Now;
            s.Awaiting = null;
            s.MessageId = 0;
            if (!string.IsNullOrWhiteSpace(presetId))
            {
                string current;
                if (s.Values.TryGetValue(KeyId, out current) && !string.Equals(current, presetId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    s.Values.Clear();   // another student: what was entered is not about them
                    s.IdLocked = s.IdNotFound = false;
                }
                SetValue(s, FieldOf(KeyId), presetId.Trim());   // a wrong one is just not kept
            }
            await ShowAsync(token, s, (greet ? ButtonText.Greeting : "") + MenuText(s), MenuMarkup(s), ct).ConfigureAwait(false);
        }

        /// <summary>The student typed the value of the field they picked: keep it and show the menu again, or say what is wrong.</summary>
        private async Task TypedValueAsync(string token, long chatId, string text, CancellationToken ct)
        {
            ButtonSession s = ButtonSessionOf(chatId);
            if (s == null || s.Awaiting == null) return;
            s.LastUsed = DateTime.Now;
            ButtonField f = FieldOf(s.Awaiting);

            string value = string.Join(" ", (text ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            string problem = SetValue(s, f, value);
            if (problem != null)
            {
                // The question again under the student's message, with what is wrong.
                await RemoveKeyboardAsync(token, chatId, s.MessageId, ct).ConfigureAwait(false);
                s.MessageId = 0;
                await ShowAsync(token, s, "⚠️ " + problem + "\n\n" + PromptText(s, f), PromptMarkup(s, f), ct).ConfigureAwait(false);
                return;
            }

            // The question becomes a record of the answer; the menu comes again under the student's message.
            s.Awaiting = null;
            if (s.MessageId != 0)
                await EditAsync(token, chatId, s.MessageId, "✔️ " + f.Label + ": " + s.Values[f.Key], NoKeyboard, ct).ConfigureAwait(false);
            s.MessageId = 0;
            await ShowAsync(token, s, MenuText(s), MenuMarkup(s), ct).ConfigureAwait(false);
        }

        // ===================== Buttons =====================

        /// <summary>
        /// A button of an /update menu was pressed (callback_query). Always answered, so Telegram stops its spinner. False
        /// only when Send could not save the request (the reader then stops, and the button is read again on the next connect).
        /// </summary>
        private async Task<bool> HandleButtonAsync(string token, Dictionary<string, object> button, CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            string buttonId = TelegramMessage.Json.Str(button, "id");
            string data = TelegramMessage.Json.Str(button, "data") ?? "";
            var msg = TelegramMessage.Json.Obj(button, "message");
            var chat = TelegramMessage.Json.Obj(msg, "chat");
            long? chatId = TelegramMessage.Json.Long(chat, "id"), messageId = TelegramMessage.Json.Long(msg, "message_id");
            if (buttonId == null) return true;
            if (!data.StartsWith(ButtonPrefix, StringComparison.Ordinal) || !chatId.HasValue || !messageId.HasValue)
            {
                await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
                return true;
            }
            if (TelegramMessage.Json.Str(chat, "type") != "private")
            {
                await AnswerButtonAsync(token, buttonId, ButtonText.PrivateOnly, true, ct).ConfigureAwait(false);
                return true;
            }

            EndCheck(chatId.Value);
            EndMessage(chatId.Value);
            string action = data.Substring(ButtonPrefix.Length);
            if (action == "new")   // after Send or Cancel: a new menu
            {
                await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
                await RemoveKeyboardAsync(token, chatId.Value, messageId.Value, ct).ConfigureAwait(false);
                await StartButtonsAsync(token, chatId.Value, null, false, ct).ConfigureAwait(false);
                return true;
            }

            ButtonSession s = ButtonSessionOf(chatId.Value);
            if (s == null || s.MessageId != messageId.Value)
            {
                // An older menu (or one from before Card Studio was restarted): its buttons no longer apply.
                await AnswerButtonAsync(token, buttonId, ButtonText.Expired, true, ct).ConfigureAwait(false);
                await RemoveKeyboardAsync(token, chatId.Value, messageId.Value, ct).ConfigureAwait(false);
                return true;
            }
            s.LastUsed = DateTime.Now;

            if (s.IdLocked && (action == "f:" + KeyId || action == "x:" + KeyId))
            {
                await AnswerButtonAsync(token, buttonId, ButtonText.IdLocked, true, ct).ConfigureAwait(false);
                return true;
            }

            ButtonField f;
            if (action.StartsWith("f:", StringComparison.Ordinal) && (f = FieldOf(action.Substring(2))) != null)
            {
                s.Awaiting = f.Key;   // the field asked: its question, with Back
                await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
                await ShowAsync(token, s, PromptText(s, f), PromptMarkup(s, f), ct).ConfigureAwait(false);
                return true;
            }
            if (action == "g:m" || action == "g:f")
            {
                s.Values[KeyGender] = action == "g:m" ? "ប្រុស" : "ស្រី";
                s.Awaiting = null;
                await AnswerButtonAsync(token, buttonId, "✔️ " + s.Values[KeyGender], false, ct).ConfigureAwait(false);
                await ShowAsync(token, s, MenuText(s), MenuMarkup(s), ct).ConfigureAwait(false);
                return true;
            }
            if (action.StartsWith("x:", StringComparison.Ordinal) && (f = FieldOf(action.Substring(2))) != null)
            {
                s.Values.Remove(f.Key);
                if (f.Key == KeyId) s.IdNotFound = false;
                s.Awaiting = null;
                await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
                await ShowAsync(token, s, MenuText(s), MenuMarkup(s), ct).ConfigureAwait(false);
                return true;
            }
            if (action == "back")
            {
                s.Awaiting = null;
                await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
                await ShowAsync(token, s, MenuText(s), MenuMarkup(s), ct).ConfigureAwait(false);
                return true;
            }
            if (action == "cancel")
            {
                lock (_buttonSessions) _buttonSessions.Remove(chatId.Value);
                await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
                await EditAsync(token, chatId.Value, messageId.Value, ButtonText.Cancelled,
                    Markup(Row(Button(ButtonText.StartAgain, "new"))), ct).ConfigureAwait(false);
                return true;
            }
            if (action == "send") return await SendButtonsAsync(token, button, s, buttonId, cts).ConfigureAwait(false);

            await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);
            return true;
        }

        /// <summary>Send: the values as a typed /update form, saved like one; the menu message becomes the answer.</summary>
        private async Task<bool> SendButtonsAsync(string token, Dictionary<string, object> button, ButtonSession s, string buttonId,
                                                  CancellationTokenSource cts)
        {
            CancellationToken ct = cts.Token;
            if (!s.Values.ContainsKey(KeyId))
            {
                await AnswerButtonAsync(token, buttonId, ButtonText.NeedId, true, ct).ConfigureAwait(false);
                return true;
            }
            if (s.Values.Keys.All(k => k == KeyId))
            {
                await AnswerButtonAsync(token, buttonId, ButtonText.NeedChange, true, ct).ConfigureAwait(false);
                return true;
            }
            await AnswerButtonAsync(token, buttonId, null, false, ct).ConfigureAwait(false);

            var from = TelegramMessage.Json.Obj(button, "from");
            var c = new StudentCorrection
            {
                ChatId = s.ChatId,
                ChatTitle = "",
                MessageId = s.MessageId,   // the menu message: the staff's answer later replies to it
                SenderId = TelegramMessage.Json.Long(from, "id"),
                SenderName = ((TelegramMessage.Json.Str(from, "first_name") ?? "") + " " + (TelegramMessage.Json.Str(from, "last_name") ?? "")).Trim(),
                SenderUsername = TelegramMessage.Json.Str(from, "username"),
                ReceivedLocal = DateTime.Now,
                Text = FormText(s)
            };
            if (!StudentCorrectionParser.Parse(c.Text, c) || string.IsNullOrWhiteSpace(c.StudentId)) return true;   // cannot happen: checked above

            long chatId = s.ChatId, menu = s.MessageId;
            bool saved = await SaveCorrectionAsync(c,
                answer => EditAsync(token, chatId, menu, answer, Markup(Row(Button(ButtonText.NewRequest, "new"))), ct), cts).ConfigureAwait(false);
            if (saved)
                lock (_buttonSessions) _buttonSessions.Remove(chatId);
            return saved;
        }

        // ===================== Session =====================

        private ButtonSession ButtonSessionOf(long chatId)
        {
            lock (_buttonSessions)
            {
                DateTime now = DateTime.Now;
                foreach (long old in _buttonSessions.Where(p => now - p.Value.LastUsed > ButtonSessionLifetime).Select(p => p.Key).ToList())
                    _buttonSessions.Remove(old);
                ButtonSession s;
                return _buttonSessions.TryGetValue(chatId, out s) ? s : null;
            }
        }

        private static ButtonField FieldOf(string key)
        {
            return ButtonFields.FirstOrDefault(f => f.Key == key);
        }

        /// <summary>Checks and keeps a typed value; returns what is wrong with it (for the student), or null.</summary>
        private string SetValue(ButtonSession s, ButtonField f, string value)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0) return f.Prompt;
            if (value.Length > f.MaxLength) value = value.Substring(0, f.MaxLength).Trim();

            if (f.Key == KeyId)
            {
                if (s.IdLocked) return null;   // stays as it is
                if (value.IndexOf(' ') >= 0) return ButtonText.IdHasSpace;
                value = value.ToUpperInvariant();
                s.IdNotFound = false;
                StudentFinder find = FindStudent;
                if (find != null)
                {
                    try
                    {
                        bool listLoaded;
                        s.IdLocked = find(value, out listLoaded) != null;
                        s.IdNotFound = !s.IdLocked && listLoaded;
                    }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("FindStudent: " + ex.Message); }
                }
            }
            else if (f.Key == KeyNameEn) value = value.ToUpperInvariant();
            else if (f.Key == KeyGender)
            {
                value = GenderOf(value);
                if (value == null) return ButtonText.PickGender;
            }
            else if (f.Key == KeyDob)
            {
                DateTime dob;
                if (!StudentCorrectionParser.TryParseDob(value, out dob)) return ButtonText.BadDate;
                value = dob.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            }
            s.Values[f.Key] = value;
            return null;
        }

        /// <summary>ប្រុស / ស្រី for a gender typed instead of pressed (M, male, boy…), else null.</summary>
        private static string GenderOf(string text)
        {
            string g = (text ?? "").Trim().ToLowerInvariant();
            if (g == "m" || g == "male" || g == "boy" || g == "ប្រុស") return "ប្រុស";
            if (g == "f" || g == "female" || g == "girl" || g == "ស្រី") return "ស្រី";
            return null;
        }

        /// <summary>The values as the typed form ("/update" then "label: value" lines), for the parser and the staff.</summary>
        private static string FormText(ButtonSession s)
        {
            var sb = new StringBuilder("/update");
            foreach (ButtonField f in ButtonFields)
            {
                string v;
                if (s.Values.TryGetValue(f.Key, out v)) sb.Append('\n').Append(f.Label).Append(": ").Append(v);
            }
            return sb.ToString();
        }

        /// <summary>"NPIC-0012" of "/update NPIC-0012" (one word after the command on its line), else null.</summary>
        private static string UpdateArgument(string text)
        {
            string first = (text ?? "").Trim().Split('\n')[0].Trim();
            int space = first.IndexOfAny(new[] { ' ', '\t' });
            if (space < 0) return null;
            string arg = first.Substring(space + 1).Trim();
            return arg.Length == 0 || arg.IndexOfAny(new[] { ' ', '\t' }) >= 0 ? null : arg;
        }

        /// <summary>"SOK SAN" of "/check SOK SAN" (all of the message after the command), or "".</summary>
        private static string TextAfterCommand(string text)
        {
            string t = (text ?? "").Trim();
            int space = t.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
            return space < 0 ? "" : t.Substring(space + 1).Trim();
        }

        // ===================== Texts and keyboards =====================

        private static string MenuText(ButtonSession s)
        {
            var sb = new StringBuilder(ButtonText.Title);
            foreach (ButtonField f in ButtonFields)
            {
                string v;
                bool has = s.Values.TryGetValue(f.Key, out v);
                sb.Append(f.Key == KeyId && s.IdLocked ? "🔒 " : has ? "✔️ " : "▫️ ").Append(f.Label).Append(": ").Append(has ? v : "—").Append('\n');
            }
            if (s.IdNotFound) sb.Append('\n').Append(ButtonText.IdNotFound).Append('\n');
            return sb.Append('\n').Append(ButtonText.HowTo).ToString();
        }

        /// <summary>NPIC-ID alone on the first row (until it is locked), the other fields two by two, then Send and Cancel, then /check and /message.</summary>
        private static string MenuMarkup(ButtonSession s)
        {
            var rows = new List<object>();
            if (!s.IdLocked) rows.Add(Row(FieldButton(s, ButtonFields[0])));
            for (int i = 1; i < ButtonFields.Length; i += 2)
                rows.Add(i + 1 < ButtonFields.Length
                    ? Row(FieldButton(s, ButtonFields[i]), FieldButton(s, ButtonFields[i + 1]))
                    : Row(FieldButton(s, ButtonFields[i])));
            rows.Add(Row(Button(ButtonText.Send, "send"), Button(ButtonText.Cancel, "cancel")));
            rows.Add(Row(RawButton(CheckText.Open, CheckNew)));
            rows.Add(Row(RawButton(MessageText.Open, MessageNew)));
            return Markup(rows.ToArray());
        }

        private static Dictionary<string, object> FieldButton(ButtonSession s, ButtonField f)
        {
            bool has = s.Values.ContainsKey(f.Key);
            return Button(f.Key == KeyId && !has ? ButtonText.EnterId : (has ? "✔️ " : "✏️ ") + f.Label, "f:" + f.Key);
        }

        private static string PromptText(ButtonSession s, ButtonField f)
        {
            var sb = new StringBuilder("✏️ ").Append(f.Label).Append("\n\n").Append(f.Prompt);
            if (f.Example != null) sb.Append('\n').Append(f.Example);
            string v;
            if (s.Values.TryGetValue(f.Key, out v)) sb.Append("\n\n").Append(ButtonText.Entered).Append(v);
            return sb.Append("\n\n").Append(ButtonText.BackHint).ToString();
        }

        /// <summary>Gender: ប្រុស / ស្រី. Every field: ⬅️ Back, and 🗑 Clear when it has a value.</summary>
        private static string PromptMarkup(ButtonSession s, ButtonField f)
        {
            var rows = new List<object>();
            if (f.Key == KeyGender) rows.Add(Row(Button(ButtonText.Male, "g:m"), Button(ButtonText.Female, "g:f")));
            rows.Add(s.Values.ContainsKey(f.Key)
                ? Row(Button(ButtonText.Back, "back"), Button(ButtonText.Clear, "x:" + f.Key))
                : Row(Button(ButtonText.Back, "back")));
            return Markup(rows.ToArray());
        }

        /// <summary>The button in a group's answer that opens the /update buttons in a private chat with the bot (null without its @username).</summary>
        private string OpenBotMarkup()
        {
            return OpenBotMarkup(ButtonText.OpenBot, "update");
        }

        /// <summary>A button that opens a private chat with the bot and sends "/start <paramref name="start"/>" there.</summary>
        private string OpenBotMarkup(string text, string start)
        {
            string bot = BotUsername;
            if (string.IsNullOrEmpty(bot)) return null;
            return Markup(Row(new Dictionary<string, object>
            {
                { "text", text }, { "url", "https://t.me/" + bot + "?start=" + start }
            }));
        }

        private static Dictionary<string, object> Button(string text, string action)
        {
            return new Dictionary<string, object> { { "text", text }, { "callback_data", ButtonPrefix + action } };
        }

        /// <summary>One row of buttons. A List, not an array: an object[] given alone to Markup's params would be taken as all the rows.</summary>
        private static List<object> Row(params Dictionary<string, object>[] buttons)
        {
            return buttons.Cast<object>().ToList();
        }

        private static string Markup(params object[] rows)
        {
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "inline_keyboard", rows } });
        }

        // ===================== Bot API =====================

        /// <summary>Shows the text and buttons in the session's message (edited), or in a new message when it has none or cannot be edited.</summary>
        private async Task ShowAsync(string token, ButtonSession s, string text, string markup, CancellationToken ct)
        {
            if (s.MessageId != 0 && await EditAsync(token, s.ChatId, s.MessageId, text, markup, ct).ConfigureAwait(false)) return;
            var sent = await BotCallAsync(token, "sendMessage", ct,
                Field("chat_id", s.ChatId), Field("text", text), Field("reply_markup", markup)).ConfigureAwait(false) as Dictionary<string, object>;
            long? id = TelegramMessage.Json.Long(sent, "message_id");
            if (id.HasValue) s.MessageId = id.Value;
        }

        private async Task<bool> EditAsync(string token, long chatId, long messageId, string text, string markup, CancellationToken ct)
        {
            return await BotCallAsync(token, "editMessageText", ct, Field("chat_id", chatId), Field("message_id", messageId),
                Field("text", text), Field("reply_markup", markup)).ConfigureAwait(false) != null;
        }

        private Task RemoveKeyboardAsync(string token, long chatId, long messageId, CancellationToken ct)
        {
            if (messageId == 0) return Task.FromResult(0);
            return BotCallAsync(token, "editMessageReplyMarkup", ct, Field("chat_id", chatId), Field("message_id", messageId),
                Field("reply_markup", NoKeyboard));
        }

        /// <summary>Answers a pressed button (stops its spinner); <paramref name="text"/> shows as a toast, or a box with <paramref name="alert"/>.</summary>
        private Task AnswerButtonAsync(string token, string buttonId, string text, bool alert, CancellationToken ct)
        {
            return BotCallAsync(token, "answerCallbackQuery", ct, Field("callback_query_id", buttonId), Field("text", text),
                Field("show_alert", alert ? "true" : null));
        }

        /// <summary>
        /// A call for the buttons: its result, or null when it failed (network, the student blocked the bot, an old message
        /// that cannot be edited…), which is only logged. "message is not modified" counts as done. Fields with a null
        /// value are left out.
        /// </summary>
        private Task<object> BotCallAsync(string token, string method, CancellationToken ct, params KeyValuePair<string, string>[] fields)
        {
            return BotCallAsync(token, method, ct, Form(fields.Where(f => f.Value != null)));
        }

        /// <summary>The same with a body made by the caller (a picture to upload); it is disposed.</summary>
        private async Task<object> BotCallAsync(string token, string method, CancellationToken ct, HttpContent form)
        {
            try
            {
                return await CallAsync(token, method, ct, form).ConfigureAwait(false)
                    ?? true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return null;
            }
            catch (TelegramApiException ex) when ((ex.Message ?? "").IndexOf("not modified", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;   // the message already shows this
            }
            catch (Exception ex) when (IsTransient(ex))
            {
                System.Diagnostics.Debug.WriteLine("Telegram " + method + ": " + SecureTokenProvider.Redact(ex.Message));
                return null;
            }
        }

        private static KeyValuePair<string, string> Field(string name, string value)
        {
            return new KeyValuePair<string, string>(name, value);
        }

        private static KeyValuePair<string, string> Field(string name, long value)
        {
            return new KeyValuePair<string, string>(name, value.ToString(CultureInfo.InvariantCulture));
        }
    }
}
