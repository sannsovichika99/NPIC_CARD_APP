using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CardStudio.SerialGenerator;
using Microsoft.Win32;
using NPIC_CARD_APP;

namespace CardStudio.Admin
{
    /// <summary>
    /// The Apps strip of the main window: every administrator app on this PC, its state, and one button to use it.
    /// Card Studio is a program of its own (serial, Sign In), so it is started, or brought to the front when it is already open.
    /// The Serial Generator is built into ADMIN_CARD.exe (its files are linked, see ADMIN_CARD.csproj) and opens as a window of
    /// this program: it needs no installation. Its private key is not built in.
    /// To add an app: one more <see cref="AppTile"/> in the constructor and its case in <see cref="RefreshState"/>.
    /// </summary>
    //  ┌──────────────────────────────────────────────────────────────────────────────┐
    //  │ Apps   [▣] Card Studio          Switch To  …  [⚿] Serial Generator     Open  │
    //  │            ● Running · 1.0.2.1                    ● Ready                     │
    //  └──────────────────────────────────────────────────────────────────────────────┘
    internal sealed class AppsPanel : ShadowCard
    {
        /// <summary>Height of the strip, with the space for its shadow.</summary>
        public const int StripHeight = 60 + 2 * Theme.ShadowPad;

        private const string CardStudioExe = "NPIC_CARD_APP.exe", CardStudioProcess = "NPIC_CARD_APP";
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CardStudio";   // Installer\CardStudio.Setup\ProductInfo.cs

        private readonly AdminSettings _settings = AdminSettings.Current;
        private readonly AppTile _cardStudio, _generatorTile;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripItem _miFolder, _miAutomatic;

        private string _cardStudioPath, _cardStudioVersion;
        private GeneratorForm _generator;
        private bool _hasSerialKey;

        /// <summary>A line for the main window's status bar; true = a problem.</summary>
        public event Action<string, bool> Status;

        public AppsPanel() : base(new Padding(20, 8, 14, 8))
        {
            _cardStudio = new AppTile("Card Studio", Theme.IcoTemplate, OpenCardStudio, true) { Dock = DockStyle.Fill };
            _generatorTile = new AppTile("Serial Generator", Theme.IcoKey, OpenSerialGenerator, false) { Dock = DockStyle.Fill };

            _menu = new ContextMenuStrip
            {
                ShowImageMargin = false, BackColor = Theme.Surface, ForeColor = Theme.TextMain, Font = Theme.UiFont(9.75f),
                Renderer = new ToolStripProfessionalRenderer(new AdminForm.MenuColors())
            };
            _miFolder = MenuItem("Open Folder", OpenCardStudioFolder);
            MenuItem("Choose " + CardStudioExe + "…", () => ChooseCardStudio());
            _miAutomatic = MenuItem("Find Automatically", () => { _settings.CardStudioPath = null; _settings.Save(); Locate(); });
            _menu.Opening += (s, e) =>
            {
                _miFolder.Enabled = _cardStudioPath != null;
                _miAutomatic.Enabled = !string.IsNullOrEmpty(_settings.CardStudioPath);
            };
            _cardStudio.More.Click += (s, e) => _menu.Show(_cardStudio.More, new Point(0, _cardStudio.More.Height + 2));

            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.Surface, Margin = new Padding(0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.Controls.Add(new Label
            {
                Text = "Apps", Font = Theme.CardTitle, ForeColor = Theme.TextMain, BackColor = Theme.Surface, AutoSize = true,
                Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 16, 0)
            }, 0, 0);
            row.Controls.Add(_cardStudio, 1, 0);
            row.Controls.Add(_generatorTile, 2, 0);
            Controls.Add(row);

            FindSerialKey();
            Locate();
        }

        private ToolStripItem MenuItem(string text, Action action)
        {
            var item = new ToolStripMenuItem(text, null, (s, e) => action()) { ForeColor = Theme.TextMain, Padding = new Padding(0, 3, 0, 3) };
            _menu.Items.Add(item);
            return item;
        }

        // ===================== State =====================

        /// <summary>Looks for Card Studio on this PC again (it may have been installed, updated or removed), then <see cref="RefreshState"/>.</summary>
        public void Locate()
        {
            _cardStudioPath = FindCardStudio();
            _cardStudioVersion = _cardStudioPath == null ? null : VersionOf(_cardStudioPath);
            RefreshState();
        }

        /// <summary>Running or not: cheap, called every few seconds.</summary>
        public void RefreshState()
        {
            string version = string.IsNullOrEmpty(_cardStudioVersion) ? "" : " · " + _cardStudioVersion;
            string where = _cardStudioPath ?? "Card Studio was not found on this PC";
            if (IsCardStudioRunning())
                _cardStudio.SetState("Running" + version, Theme.Success, "Switch To", where + "\nBring its window to the front (Ctrl+1)");
            else if (_cardStudioPath != null)
                _cardStudio.SetState("Not running" + version, Theme.TextMuted, "Open", where + "\nStart it (Ctrl+1)");
            else
                _cardStudio.SetState("Not found on this PC", Theme.Warning, "Choose…", where + ".\nInstall it with CardStudio-Setup.exe, or choose " + CardStudioExe);

            if (_generator != null)
                _generatorTile.SetState("Open", Theme.Success, "Switch To", "Bring the Serial Generator to the front (Ctrl+2)");
            else if (_hasSerialKey)
                _generatorTile.SetState("Ready", Theme.Success, "Open", "Make a serial number from a PC's Machine ID (Ctrl+2)");
            else
                _generatorTile.SetState("Needs serial-private.key", Theme.Warning, "Open", "Open it, then click Open Key… and choose serial-private.key (Ctrl+2)");
        }

        /// <summary>The key may be on a USB stick or a server, so it is only looked for at the start and after the generator closes.</summary>
        private void FindSerialKey()
        {
            _hasSerialKey = SigningKey.FindDefault() != null;
        }

        // ===================== Card Studio =====================

        /// <summary>Starts Card Studio, or brings it to the front when it is open. Not found: asks for the file.</summary>
        public void OpenCardStudio()
        {
            bool running;
            if (ShowCardStudioWindow(out running)) return;
            if (running)
            {
                Report("Card Studio is starting…", false);
                return;
            }

            Locate();
            if (_cardStudioPath == null && !ChooseCardStudio()) return;
            try
            {
                using (Process.Start(new ProcessStartInfo(_cardStudioPath)
                {
                    WorkingDirectory = Path.GetDirectoryName(_cardStudioPath), UseShellExecute = true
                })) { }
                Report("Card Studio is starting…", false);
            }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is InvalidOperationException)
            {
                Report("Card Studio could not be started: " + ex.Message, true);
            }
            RefreshState();
        }

        private bool ChooseCardStudio()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = "Choose " + CardStudioExe, Filter = "Card Studio (" + CardStudioExe + ")|" + CardStudioExe, FileName = CardStudioExe
            })
            {
                if (_cardStudioPath != null) dlg.InitialDirectory = Path.GetDirectoryName(_cardStudioPath);
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return false;
                if (!string.Equals(Path.GetFileName(dlg.FileName), CardStudioExe, StringComparison.OrdinalIgnoreCase))
                {
                    Report("That is not Card Studio: choose " + CardStudioExe + ".", true);
                    return false;
                }
                _settings.CardStudioPath = dlg.FileName;
                _settings.Save();
            }
            Locate();
            return _cardStudioPath != null;
        }

        private void OpenCardStudioFolder()
        {
            if (_cardStudioPath == null) return;
            try { using (Process.Start("explorer.exe", "/select,\"" + _cardStudioPath + "\"")) { } }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException) { Report(ex.Message, true); }
        }

        /// <summary>
        /// The file chosen last time, the installed Card Studio, then NPIC_CARD_APP\bin\Release or Debug in any folder above
        /// the exe (when run from the repo's ADMIN_CARD\bin). Null = not on this PC.
        /// </summary>
        private string FindCardStudio()
        {
            if (!string.IsNullOrEmpty(_settings.CardStudioPath) && File.Exists(_settings.CardStudioPath)) return _settings.CardStudioPath;

            string installed = InstalledFolder();
            if (installed != null)
            {
                string exe = Path.Combine(installed, CardStudioExe);
                if (File.Exists(exe)) return exe;
            }

            for (var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); d != null; d = d.Parent)
                foreach (string configuration in new[] { "Release", "Debug" })
                {
                    string candidate = Path.Combine(d.FullName, "NPIC_CARD_APP", "bin", configuration, CardStudioExe);
                    if (File.Exists(candidate)) return candidate;
                }
            return null;
        }

        /// <summary>Install folder written by Card Studio's setup, or null.</summary>
        private static string InstalledFolder()
        {
            try
            {
                RegistryView view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey key = hklm.OpenSubKey(UninstallKey))
                {
                    string dir = key == null ? null : key.GetValue("InstallLocation") as string;
                    return string.IsNullOrWhiteSpace(dir) ? null : dir;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { return null; }
        }

        private static string VersionOf(string exe)
        {
            try
            {
                FileVersionInfo v = FileVersionInfo.GetVersionInfo(exe);
                return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart).ToString(v.FilePrivatePart > 0 ? 4 : 3);
            }
            catch (IOException) { return null; }
        }

        private static bool IsCardStudioRunning()
        {
            Process[] all = CardStudioProcesses();
            foreach (Process p in all) p.Dispose();
            return all.Length > 0;
        }

        /// <summary>Card Studio of this Windows session (not of another signed-in user).</summary>
        private static Process[] CardStudioProcesses()
        {
            int session;
            using (Process self = Process.GetCurrentProcess()) session = self.SessionId;
            var mine = new List<Process>();
            foreach (Process p in Process.GetProcessesByName(CardStudioProcess))
            {
                if (IsInSession(p, session)) mine.Add(p);
                else p.Dispose();
            }
            return mine.ToArray();
        }

        private static bool IsInSession(Process p, int session)
        {
            try { return p.SessionId == session; }
            catch (InvalidOperationException) { return false; }   // it has just ended
        }

        private static bool ShowCardStudioWindow(out bool running)
        {
            Process[] all = CardStudioProcesses();
            running = all.Length > 0;
            try
            {
                foreach (Process p in all)
                {
                    IntPtr window = p.MainWindowHandle;
                    if (window == IntPtr.Zero) continue;
                    if (IsIconic(window)) ShowWindow(window, SW_RESTORE);
                    SetForegroundWindow(GetLastActivePopup(window));   // its open popup, if any, else the window itself
                    return true;
                }
            }
            catch (InvalidOperationException) { }   // it has just closed
            finally { foreach (Process p in all) p.Dispose(); }
            return false;
        }

        // ===================== Serial Generator =====================

        /// <summary>Opens the Serial Generator beside this window (one window), or brings it to the front.</summary>
        public void OpenSerialGenerator()
        {
            if (_generator != null)
            {
                if (_generator.WindowState == FormWindowState.Minimized) _generator.WindowState = FormWindowState.Normal;
                _generator.Activate();
                return;
            }
            _generator = new GeneratorForm();
            _generator.FormClosed += (s, e) =>
            {
                _generator = null;
                if (IsDisposed || Disposing) return;
                FindSerialKey();   // a key may have been opened there
                RefreshState();
            };
            _generator.Show();
            RefreshState();
        }

        // ===================== Helpers =====================

        private void Report(string text, bool problem)
        {
            if (Status != null) Status(text, problem);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _menu.Dispose();
            base.Dispose(disposing);
        }

        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetLastActivePopup(IntPtr hWnd);

        // ===================== Tile =====================

        /// <summary>One app: icon badge, name, state line, and its button (plus "…" for more).</summary>
        private sealed class AppTile : TableLayoutPanel
        {
            private readonly string _name;
            private readonly Label _state;
            private readonly PillButton _open;
            private readonly ToolTip _tip = new ToolTip();
            private Color _tone = Theme.TextMuted;

            /// <summary>The "…" button; null when the app has no menu.</summary>
            public readonly PillButton More;

            public AppTile(string name, string glyph, Action open, bool more)
            {
                _name = name;
                BackColor = Theme.Surface;
                Margin = new Padding(0);
                Padding = new Padding(0, 0, 10, 0);
                ColumnCount = 4;
                RowCount = 1;
                ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50f));
                ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

                var badge = new Panel { Size = new Size(40, 40), Anchor = AnchorStyles.Left, BackColor = Theme.Surface, Margin = new Padding(0) };
                badge.Paint += (s, e) =>
                {
                    Theme.HighQuality(e.Graphics);
                    var r = new RectangleF(0, 0, badge.Width - 1, badge.Height - 1);
                    using (GraphicsPath p = Theme.RoundRect(r, 10))
                    using (var b = new SolidBrush(Theme.AccentSoft)) e.Graphics.FillPath(b, p);
                    if (Theme.IconFamily == null) return;
                    using (var font = new Font(Theme.IconFamily, 18f, GraphicsUnit.Pixel))
                        TextRenderer.DrawText(e.Graphics, glyph, font, new Rectangle(0, 0, badge.Width, badge.Height), Theme.Accent,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                };

                var text = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Margin = new Padding(0) };
                var title = new Label
                {
                    Text = name, Dock = DockStyle.Top, Height = 22, Font = Theme.UiFont(9.75f, true), ForeColor = Theme.TextMain,
                    BackColor = Theme.Surface, AutoEllipsis = true, TextAlign = ContentAlignment.BottomLeft
                };
                _state = new Label
                {
                    Dock = DockStyle.Top, Height = 20, Font = Theme.Small, ForeColor = Theme.TextSoft, BackColor = Theme.Surface,
                    AutoEllipsis = true, Padding = new Padding(11, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft
                };
                _state.Paint += (s, e) =>
                {
                    Theme.HighQuality(e.Graphics);
                    using (var dot = new SolidBrush(_tone)) e.Graphics.FillEllipse(dot, 4, 7, 6, 6);
                };
                text.Controls.Add(_state);   // Dock = Top stacks the last added control on top
                text.Controls.Add(title);

                _open = new PillButton(PillKind.Secondary)
                {
                    Text = "Open", AutoSize = true, Padding = new Padding(10, 0, 10, 0), MinimumSize = new Size(92, 32),
                    Anchor = AnchorStyles.None, Margin = new Padding(6, 0, 0, 0)
                };
                _open.Click += (s, e) => open();

                Controls.Add(badge, 0, 0);
                Controls.Add(text, 1, 0);
                Controls.Add(_open, 2, 0);
                if (more)
                {
                    More = new PillButton(PillKind.Ghost)
                    {
                        Text = "…", AccessibleName = "More for " + name, AutoSize = true, MinimumSize = new Size(32, 32),
                        Anchor = AnchorStyles.None, Margin = new Padding(2, 0, 0, 0)
                    };
                    _tip.SetToolTip(More, "Folder, or choose another copy");
                    Controls.Add(More, 3, 0);
                }
            }

            public void SetState(string state, Color tone, string button, string tooltip)
            {
                if (_state.Text != state) _state.Text = state;
                if (_open.Text != button) _open.Text = button;
                _open.AccessibleName = _name + ": " + button;
                if (_tip.GetToolTip(_open) != tooltip) _tip.SetToolTip(_open, tooltip);
                if (_tone == tone) return;
                _tone = tone;
                _state.Invalidate();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _tip.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
