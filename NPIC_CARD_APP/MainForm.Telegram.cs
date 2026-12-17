using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Main window ↔ Telegram group reader (Telegram menu). The reader runs for the whole session once connected, also
    /// while the Group Message Reader page is closed; with "Connect when Card Studio starts" on it connects at start-up.
    /// Its events arrive on background threads and are marshalled with BeginInvoke.
    /// </summary>
    public partial class MainForm
    {
        private TelegramReaderService _telegram;
        private ToolStripMenuItem _miTelegramConnect;

        private TelegramReaderService Telegram
        {
            get
            {
                if (_telegram != null) return _telegram;
                _telegram = new TelegramReaderService(new JsonStorageService(JsonStorageService.DefaultPath));
                _telegram.ErrorOccurred += OnTelegramError;
                return _telegram;
            }
        }

        /// <summary>The Telegram menu: the reader page, connect / disconnect, and the saved messages file.</summary>
        private ToolStripMenuItem BuildTelegramMenu()
        {
            ToolStripMenuItem telegram = TopMenu("Telegram");
            AddCommand(telegram, "Group Message Reader…", Theme.IcoMessage, ShowTelegramReader, "Ctrl+Shift+Y",
                "Read new messages from your Telegram groups and forum topics through your bot, and save them to messages.json (Ctrl+Shift+Y)");
            _miTelegramConnect = AddCommand(telegram, "Connect", Theme.IcoSend, ToggleTelegramReader, null,
                "Start or stop reading the groups with the saved bot token");
            telegram.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(telegram, "Open Messages File", Theme.IcoOpenFolder, OpenTelegramMessagesFolder, null,
                "Show messages.json, where the group messages are saved, in Windows Explorer");
            telegram.DropDownOpening += (s, e) => UpdateTelegramMenu();
            return telegram;
        }

        private void UpdateTelegramMenu()
        {
            if (_miTelegramConnect == null) return;
            bool active = _telegram != null && _telegram.IsActive;
            _miTelegramConnect.Text = Lang.T(active ? "Disconnect" : "Connect");
        }

        private void ShowTelegramReader()
        {
            using (var form = new TelegramReaderForm(Telegram, _settings, () => SaveSettings(false)))
                form.ShowDialog(this);
        }

        /// <summary>Connect / Disconnect of the menu: with no saved token, opens the page to type one.</summary>
        private async void ToggleTelegramReader()
        {
            if (_telegram != null && _telegram.IsActive)
            {
                _settings.TelegramReaderEnabled = false;
                SaveSettings(false);
                await _telegram.StopAsync();
                SetStatus("Telegram group reader disconnected.");
                return;
            }
            string token = _settings.TelegramBotToken;
            if (string.IsNullOrEmpty(token))
            {
                ShowTelegramReader();
                return;
            }
            SetStatus("Connecting to Telegram…");
            if (await Telegram.StartAsync(token))
            {
                _settings.TelegramReaderEnabled = true;
                SaveSettings(false);
                SetStatus(Lang.F("Telegram group reader connected as @{0}.", Telegram.BotUsername));
            }
        }

        /// <summary>Connects at start-up when it was left on; a problem only shows in the status line and the bell.</summary>
        private async void StartTelegramReaderQuietly()
        {
            if (!_settings.TelegramReaderEnabled) return;
            string token = _settings.TelegramBotToken;
            if (string.IsNullOrEmpty(token)) return;   // settings from another PC / Windows user: type the token again
            try
            {
                await Telegram.StartAsync(token);
            }
            catch (ObjectDisposedException) { }   // the window closed meanwhile
        }

        private void StopTelegramReader()
        {
            if (_telegram == null) return;
            _telegram.ErrorOccurred -= OnTelegramError;
            _telegram.Dispose();
        }

        private void OnTelegramError(string message)   // background thread
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => SetStatus(Lang.T("Telegram group reader error:") + " " + message))); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        private void OpenTelegramMessagesFolder()
        {
            string path = _telegram != null ? _telegram.Store.FilePath : JsonStorageService.DefaultPath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", File.Exists(path) ? "/select,\"" + path + "\"" : "\"" + dir + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                ShowError(ex);
            }
        }
    }
}
