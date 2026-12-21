using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Settings &amp; Help → Telegram Bot… (also Telegram → Bot Settings…, and Bot Settings… on the Group Message Reader): the
    /// bot the group reader uses. The bot token (masked), Connect / Disconnect, the bot's @username, the reader's status,
    /// where messages.json is saved, "Connect when Card Studio starts", the Name after phrases (the words a student's name
    /// follows in a group message, used by the reader to find the student) and how to add the bot to a group. The token is
    /// saved (DPAPI-encrypted) only once Telegram accepted it; the phrases are saved at once. The reader keeps running when
    /// this page closes.
    /// </summary>
    internal sealed class TelegramBotSettingsForm : ModalForm
    {
        private const string Caption = "Telegram Bot";

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;

        private readonly TextBox _txtToken;
        private readonly CheckBox _chkShowToken, _chkAutoStart;
        private readonly Label _lblState, _lblDetail, _lblBot, _lblFile;
        private readonly PillButton _btnConnect;
        private readonly ToolTip _tip = new ToolTip();
        // ---- Name after: one chip per phrase (a click removes it), then the box and buttons to add or reset them ----
        private List<string> _markers;
        private readonly FlowLayoutPanel _phrases;
        private readonly TextBox _txtPhrase;
        private readonly PillButton _btnAddPhrase, _btnResetPhrases;
        private bool _busy;
        private bool _syncing;   // the auto-start box follows the settings: no save

        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk (the main window's settings object).</param>
        public TelegramBotSettingsForm(TelegramReaderService reader, AppSettings settings, Action saveSettings)
        {
            _reader = reader;
            _settings = settings;
            _saveSettings = saveSettings;

            Text = Caption;
            Subtitle = "The bot that reads your Telegram groups and forum topics for the Group Message Reader";
            Glyph = Theme.IcoMessage;
            KeyPreview = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(760, work.Width), Math.Min(640, work.Height));
            MinimumSize = new Size(Math.Min(600, work.Width), Math.Min(520, work.Height));

            // ---- Token, bot, status, file, auto-start ----
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 6, BackColor = Theme.Surface,
                Padding = new Padding(0), Margin = new Padding(0)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 6; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _txtToken = new TextBox
            {
                Width = 400, UseSystemPasswordChar = true, Text = settings.TelegramBotToken, Margin = new Padding(0, 4, 10, 4)
            };
            _txtToken.HandleCreated += (s, e) => Lang.SetCueBanner(_txtToken, "Paste the bot token from @BotFather, e.g. 123456789:AAH…");
            _txtToken.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter || _reader.IsActive) return;
                e.SuppressKeyPress = true;
                ToggleConnect();
            };
            _chkShowToken = new CheckBox { Text = "Show", AutoSize = true, Margin = new Padding(0, 6, 0, 0), ForeColor = Theme.TextMain, BackColor = Theme.Surface };
            _chkShowToken.CheckedChanged += (s, e) => _txtToken.UseSystemPasswordChar = !_chkShowToken.Checked;
            var tokenRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Theme.Surface };
            tokenRow.Controls.Add(_txtToken);
            tokenRow.Controls.Add(_chkShowToken);

            _lblBot = Value(false);
            _lblState = Value(true);
            _lblDetail = Value(false);
            _lblDetail.MaximumSize = new Size(560, 0);
            // The path is data, and long: cut with "…", the whole of it in the tooltip.
            _lblFile = Lang.Keep(new Label
            {
                Dock = DockStyle.Fill, AutoSize = false, Height = 26, AutoEllipsis = true, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand, ForeColor = Theme.Accent,
                BackColor = Theme.Surface, Margin = new Padding(0, 3, 0, 3)
            });
            _lblFile.Click += (s, e) => OpenFile();
            _chkAutoStart = new CheckBox
            {
                Text = "Connect when Card Studio starts", AutoSize = true, Checked = settings.TelegramReaderEnabled,
                Margin = new Padding(0, 6, 0, 6), ForeColor = Theme.TextMain, BackColor = Theme.Surface
            };
            _chkAutoStart.CheckedChanged += (s, e) =>
            {
                if (_syncing) return;
                _settings.TelegramReaderEnabled = _chkAutoStart.Checked;
                _saveSettings();
            };

            grid.Controls.Add(CaptionLabel("Bot token"), 0, 0);
            grid.Controls.Add(tokenRow, 1, 0);
            grid.Controls.Add(CaptionLabel("Bot"), 0, 1);
            grid.Controls.Add(_lblBot, 1, 1);
            grid.Controls.Add(CaptionLabel("Status"), 0, 2);
            grid.Controls.Add(_lblState, 1, 2);
            grid.Controls.Add(_lblDetail, 1, 3);
            grid.Controls.Add(CaptionLabel("Saved to"), 0, 4);
            grid.Controls.Add(_lblFile, 1, 4);
            grid.Controls.Add(_chkAutoStart, 1, 5);

            // ---- Name after ----
            var namesTitle = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 30, Text = "Name after", Font = Theme.UiFont(9.75f, true),
                ForeColor = Theme.TextMain, BackColor = Theme.Surface, TextAlign = ContentAlignment.BottomLeft
            };
            var namesHint = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 40, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                Font = Theme.Small, UseMnemonic = false, Padding = new Padding(0, 4, 0, 0),
                Text = "The words a student's name comes after in a group message, e.g. ខ្ញុំបាទឈ្មោះ. The Group Message Reader " +
                       "finds the student with them (Find Student, Copy Name, Create Topic…). Click a phrase to remove it."
            };
            _markers = TelegramNameFinder.ParseMarkers(settings.TelegramNameMarkers);
            _phrases = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                BackColor = Theme.Surface, Padding = new Padding(0, 2, 0, 10)
            };
            _txtPhrase = new TextBox { Width = 190, Margin = new Padding(0, 5, 6, 0) };
            _txtPhrase.HandleCreated += (s, e) => Lang.SetCueBanner(_txtPhrase, "New phrase, e.g. ខ្ញុំបាទឈ្មោះ");
            _txtPhrase.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                AddPhrase();
            };
            _btnAddPhrase = ModalUi.ToolButton("Add", (s, e) => AddPhrase());
            _btnResetPhrases = ModalUi.ToolButton("Reset", (s, e) => ResetPhrases());
            _tip.SetTip(_btnResetPhrases, "Put back the phrases Card Studio starts with");
            BuildPhraseButtons();

            var hint = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 64, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                Font = Theme.Small, UseMnemonic = false, Padding = new Padding(0, 10, 0, 0),
                Text = "Add the bot to the group. So it can read every message, in @BotFather send /setprivacy → Disable, " +
                       "then remove the bot from the group and add it again (or make it a group admin). " +
                       "Only messages sent after that are read; older chat history cannot be."
            };

            var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface, Padding = new Padding(22, 14, 22, 8) };
            // Docking runs in reverse add order: the bottom one first.
            body.Controls.Add(hint);
            body.Controls.Add(Hairline());
            body.Controls.Add(_phrases);
            body.Controls.Add(namesHint);
            body.Controls.Add(namesTitle);
            body.Controls.Add(Hairline());
            body.Controls.Add(grid);

            // ---- Footer: Open Messages File · Close · Connect ----
            var footer = ModalUi.Footer();
            _btnConnect = ModalUi.Button("Connect", PillKind.Primary, (s, e) => ToggleConnect());
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            Button btnFile = ModalUi.Button("Open Messages File", PillKind.Secondary, (s, e) => OpenFile());
            _tip.SetTip(btnFile, "Show messages.json, where the group messages are saved, in Windows Explorer");
            footer.Controls.Add(_btnConnect);   // right-to-left flow: Connect rightmost
            footer.Controls.Add(btnClose);
            footer.Controls.Add(btnFile);
            CancelButton = btnClose;

            Controls.Add(body);
            Controls.Add(footer);

            _reader.StatusChanged += OnStatusChanged;
            RefreshState();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _reader.StatusChanged -= OnStatusChanged;
                _tip.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_txtToken.TextLength == 0 || !_reader.IsActive) _txtToken.Focus();
            else _btnConnect.Focus();
        }

        // ===================== Connect / Disconnect =====================

        private async void ToggleConnect()
        {
            if (_busy) return;
            _busy = true;
            _btnConnect.Enabled = false;
            try
            {
                if (_reader.IsActive)
                {
                    _settings.TelegramReaderEnabled = false;
                    _saveSettings();
                    await _reader.StopAsync();
                    return;
                }

                string token = _txtToken.Text.Trim();
                if (token.Length == 0)
                {
                    AppDialog.Show(this, "Paste the bot token from @BotFather first.", Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    _txtToken.Focus();
                    return;
                }

                if (await _reader.StartAsync(token))
                {
                    // Kept only once Telegram accepted it, DPAPI-encrypted for this Windows user.
                    _settings.TelegramBotToken = token;
                    _settings.TelegramReaderEnabled = true;
                    _saveSettings();
                    if (IsDisposed) return;
                    _txtToken.Text = token;
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed)
                {
                    _btnConnect.Enabled = true;
                    RefreshState();
                }
            }
        }

        private void OnStatusChanged(ReaderStatus status, string detail)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!IsDisposed) RefreshState(); })); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        private void RefreshState()
        {
            ReaderStatus status = _reader.Status;
            string detail = _reader.StatusDetail;
            Color color;
            _lblState.Text = Lang.T(StatusText(status, out color));
            _lblState.ForeColor = color;
            _lblDetail.Text = detail ?? "";
            _lblDetail.ForeColor = status == ReaderStatus.Error ? Theme.Danger : Theme.TextSoft;
            _lblDetail.Visible = !string.IsNullOrEmpty(detail);

            bool active = _reader.IsActive;
            _lblBot.Text = string.IsNullOrEmpty(_reader.BotUsername) ? Lang.T("Not checked yet") : "@" + _reader.BotUsername;
            _lblBot.ForeColor = string.IsNullOrEmpty(_reader.BotUsername) ? Theme.TextSoft : Theme.TextMain;
            _lblFile.Text = _reader.Store.FilePath;
            _tip.SetToolTip(_lblFile, _reader.Store.FilePath);
            _btnConnect.Text = Lang.T(active || status == ReaderStatus.Stopping ? "Disconnect" : "Connect");
            _btnConnect.Enabled = !_busy && status != ReaderStatus.Stopping;
            _txtToken.ReadOnly = active;

            // Connect / Disconnect (here or in the Telegram menu) turns "Connect when Card Studio starts" on or off.
            if (_chkAutoStart.Checked != _settings.TelegramReaderEnabled)
            {
                _syncing = true;
                try { _chkAutoStart.Checked = _settings.TelegramReaderEnabled; }
                finally { _syncing = false; }
            }
        }

        /// <summary>The status line of the reader (English, for Lang.T) and its colour; also used by the Group Message Reader.</summary>
        internal static string StatusText(ReaderStatus status, out Color color)
        {
            switch (status)
            {
                case ReaderStatus.Validating: color = Theme.Warning; return "● Checking the bot token…";
                case ReaderStatus.Connecting: color = Theme.Warning; return "● Connecting…";
                case ReaderStatus.Connected: color = Theme.Success; return "● Connected — reading new group messages";
                case ReaderStatus.Reconnecting: color = Theme.Warning; return "● Reconnecting…";
                case ReaderStatus.Stopping: color = Theme.TextMuted; return "● Disconnecting…";
                case ReaderStatus.Error: color = Theme.Danger; return "● Stopped by a problem";
                default: color = Theme.TextMuted; return "● Disconnected — paste the bot token and press Connect";
            }
        }

        private void OpenFile()
        {
            string path = _reader.Store.FilePath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", File.Exists(path) ? "/select,\"" + path + "\"" : "\"" + dir + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                AppDialog.Show(this, ex.Message, Lang.T(Caption), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // ===================== Name after =====================

        /// <summary>The Name after row: one chip per phrase (a click removes it), then the box and buttons to add or reset them.</summary>
        private void BuildPhraseButtons()
        {
            _phrases.SuspendLayout();
            _phrases.Controls.Remove(_txtPhrase);
            _phrases.Controls.Remove(_btnAddPhrase);
            _phrases.Controls.Remove(_btnResetPhrases);
            foreach (Control old in _phrases.Controls.Cast<Control>().ToList()) old.Dispose();

            foreach (string marker in _markers)
            {
                string phrase = marker;
                PillButton chip = ModalUi.ToolButton(phrase + "  ✕", (s, e) => RemovePhrase(phrase));
                chip.UseMnemonic = false;
                _tip.SetToolTip(chip, Lang.F("Remove \"{0}\"", phrase));
                _phrases.Controls.Add(chip);
            }
            if (_markers.Count == 0)
                _phrases.Controls.Add(new Label
                {
                    Text = "No phrases: add the words that come before a student's name", AutoSize = true,
                    ForeColor = Theme.Warning, BackColor = Theme.Surface, Margin = new Padding(0, 9, 8, 0)
                });
            _phrases.SetFlowBreak(_phrases.Controls[_phrases.Controls.Count - 1], true);   // the box on a line of its own
            _phrases.Controls.Add(_txtPhrase);
            _phrases.Controls.Add(_btnAddPhrase);
            _phrases.Controls.Add(_btnResetPhrases);
            _phrases.ResumeLayout(true);
        }

        private void AddPhrase()
        {
            string phrase = _txtPhrase.Text.Trim();
            if (phrase.Length == 0)
            {
                _txtPhrase.Focus();
                return;
            }
            if (!_markers.Any(m => string.Equals(m, phrase, StringComparison.OrdinalIgnoreCase))) _markers.Add(phrase);
            _txtPhrase.Clear();
            PhrasesChanged();
            _txtPhrase.Focus();
        }

        private void RemovePhrase(string phrase)
        {
            _markers.RemoveAll(m => string.Equals(m, phrase, StringComparison.OrdinalIgnoreCase));
            PhrasesChanged();
        }

        private void ResetPhrases()
        {
            _markers = TelegramNameFinder.DefaultMarkers.ToList();
            PhrasesChanged();
        }

        /// <summary>Saves the phrases at once and rebuilds their chips; the reader finds the names again when this page closes.</summary>
        private void PhrasesChanged()
        {
            _settings.TelegramNameMarkers = TelegramNameFinder.JoinMarkers(_markers);
            _saveSettings();
            BuildPhraseButtons();
        }

        // ===================== Layout helpers =====================

        private static Panel Hairline()
        {
            return new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.GridLine, Margin = new Padding(0) };
        }

        private static Label Value(bool bold)
        {
            var l = new Label
            {
                AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface, UseMnemonic = false,
                Margin = new Padding(0, 6, 0, 6), MaximumSize = new Size(560, 0)
            };
            // The app's UI font: Control.DefaultFont has no Khmer letters, so bold Khmer came out small and clipped.
            if (bold) l.Font = Theme.UiFont(9.75f, true);
            return l;
        }

        private static Label CaptionLabel(string caption)
        {
            return new Label
            {
                Text = caption, AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 6, 8, 6)
            };
        }
    }
}
