using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "About &amp; User Guide" page (F1), in English or Khmer: what Card Studio is, a first-time checklist, how to use
    /// every part of the app, keyboard shortcuts, troubleshooting, and a live System info topic (version, this PC,
    /// appearance, license, card design, student/photo sources, data files, printer, fonts, card images) that can be
    /// copied for support. Secrets (API token, keys, passwords) are never shown — only whether they are saved.
    /// Topics are listed on the left; the search box looks through every topic (Enter / F3 = next match).
    /// The English | ខ្មែរ switch changes the whole page and is remembered in <see cref="AppSettings.HelpKhmer"/>.
    /// Ctrl+F = search, Esc = clear the search, then close.
    /// UI names (buttons, menu items) stay in English in both languages, because the app itself is in English.
    /// </summary>
    public class HelpForm : ModalForm
    {
        /// <summary>Topics of the guide, in the order they are listed.</summary>
        public enum Page { Overview, QuickStart, Import, Photos, CardText, PrinterSetup, Printing, Rfid, History, Settings, Shortcuts, Troubleshooting, SystemInfo }

        private sealed class Topic
        {
            public string TitleEn, TitleKh, Glyph;
            public Action<GuideWriter> Write;
            public string Plain;   // the topic as plain text in the current language, for searching
            public NavItem Nav;
        }

        private readonly AppSettings _settings;
        private readonly List<Topic> _topics = new List<Topic>();
        private readonly RichTextBox _text;
        private readonly TextBox _txtSearch;
        private readonly Label _lblFind;
        private readonly PillTabs _lang;
        private readonly Button _btnClose, _btnCopy, _btnData;
        private readonly ToolTip _tip = new ToolTip();
        private readonly int _startTopic;
        private int _current = -1;
        private bool _kh;

        // System info facts, read once when the page opens (files may be on a slow network share).
        private readonly int _studentCount;
        private readonly string _studentSource;
        private string _installedVersion, _installedDir;
        private int _historyTotal, _historyToday, _rfidCount;
        private string _historyError, _rfidError;
        private string _windowsName, _cpuName;
        private ulong _ramTotal, _ramFree;              // bytes; 0 = unknown
        private long _diskFree = -1, _diskTotal = -1;   // bytes on the drive of the data folder; -1 = unknown
        private string _diskName;
        private int _designCount = -1;                  // saved Card Designer designs; -1 = unreadable
        private string _designName, _designError;       // design the Custom template prints (null = starter layout)

        /// <param name="studentCount">Students loaded in the main window (-1 = unknown: the Activity row is left out).</param>
        /// <param name="studentSource">Where they came from (file name, API host, SQL server), or empty.</param>
        public HelpForm(AppSettings settings, Page start = Page.Overview, int studentCount = -1, string studentSource = null)
        {
            // This page has its own English | ខ្មែរ switch: its texts are never translated by the app language (Lang).
            Lang.Keep(this);
            using (Lang.Suspend())
            {
                _settings = settings;
                _kh = settings.HelpKhmer;
                _studentCount = studentCount;
                _studentSource = studentSource ?? "";
                ReadFacts();   // before ApplyLanguage, which writes System info for the search index
                _startTopic = (int)start;
                Glyph = Theme.IcoQuestion;
                KeyPreview = true;
                Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
                Size = new Size(Math.Min(1040, work.Width), Math.Min(740, work.Height));
                MinimumSize = new Size(Math.Min(720, work.Width), Math.Min(480, work.Height));

                AddTopic("Overview", "ទិដ្ឋភាពទូទៅ", Theme.IcoHome, WriteOverview);
                AddTopic("Quick start", "ចាប់ផ្តើមរហ័ស", Theme.IcoInfo, WriteQuickStart);
                AddTopic("Import students", "នាំចូលនិស្សិត", Theme.IcoDownload, WriteImport);
                AddTopic("Photos", "រូបថត", Theme.IcoPhoto, WritePhotos);
                // The two Khmer names below are short forms of the page titles: the full ones do not fit the topic list.
                AddTopic("Card text & preview", "អត្ថបទ និងការមើលកាត", Theme.IcoFont, WriteCardText);
                AddTopic("Printer & tray setup", "ម៉ាស៊ីនបោះពុម្ព និងថាស", Theme.IcoSettings, WritePrinterSetup);
                AddTopic("Printing cards", "ការបោះពុម្ពកាត", Theme.IcoPrint, WritePrinting);
                AddTopic("RFID cards", "កាត RFID", Theme.IcoList, WriteRfid);
                AddTopic("History & gallery", "ប្រវត្តិ និងវិចិត្រសាល", Theme.IcoHistory, WriteHistory);
                AddTopic("Settings & folders", "ការកំណត់ និងថតឯកសារ", Theme.IcoFolder, WriteSettings);
                AddTopic("Keyboard shortcuts", "គ្រាប់ចុចកាត់", Theme.IcoMultiSelect, WriteShortcuts);
                AddTopic("Troubleshooting", "ដោះស្រាយបញ្ហា", Theme.IcoWarning, WriteTroubleshooting);
                AddTopic("System info", "ព័ត៌មានប្រព័ន្ធ", Theme.IcoDatabase, WriteSystemInfo);

                // ---- Toolbar: language, search ----
                _lang = new PillTabs("English", "ខ្មែរ") { Margin = new Padding(0, 0, 14, 0) };
                _lang.SelectedIndex = _kh ? 1 : 0;   // before the handler: the texts are applied once below
                _lang.SelectedIndexChanged += (s, e) => SetKhmer(_lang.SelectedIndex == 1);
                _tip.SetTip(_lang, "Language of the guide  ·  ភាសានៃការណែនាំ");

                _txtSearch = new TextBox { Width = 260, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 5, 12, 0) };
                _txtSearch.HandleCreated += (s, e) => UpdateCueBanner();
                _txtSearch.TextChanged += (s, e) => FindNext(true);
                _txtSearch.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { FindNext(false); e.Handled = e.SuppressKeyPress = true; }
                };
                _lblFind = new Label
                {
                    AutoSize = true, ForeColor = Theme.TextSoft, Font = Theme.Small, Margin = new Padding(0, 9, 0, 0),
                    UseMnemonic = false   // topic names contain "&"
                };

                var toolbar = ModalUi.Toolbar();
                toolbar.Controls.Add(_lang);
                toolbar.Controls.Add(_txtSearch);
                toolbar.Controls.Add(_lblFind);

                // ---- Topic list (left) ----
                // 260 px: the item draws its text from x = 54 with a 14 px right margin, leaving 192 px — room for the
                // longest title on screen (≈ 175 px, "ការកំណត់ និងថតឯកសារ" in bold) even when a short window adds a scroll bar.
                var nav = new Panel { Dock = DockStyle.Left, Width = Scale(260), BackColor = Theme.Surface, AutoScroll = true, Padding = new Padding(0, 8, 0, 8) };
                nav.Paint += (s, e) =>
                {
                    using (var pen = new Pen(Theme.GridLine)) e.Graphics.DrawLine(pen, nav.Width - 1, 0, nav.Width - 1, nav.Height);
                };
                for (int i = _topics.Count - 1; i >= 0; i--)   // Dock = Top stacks the last added on top: add bottom-up
                {
                    int index = i;
                    Topic t = _topics[i];
                    t.Nav = new NavItem(t.TitleEn, t.Glyph, (s, e) => ShowTopic(index)) { Dock = DockStyle.Top };
                    nav.Controls.Add(t.Nav);
                }

                // ---- Guide text (right) ----
                _text = new ModernRichTextBox
                {
                    Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false,
                    HideSelection = false, ScrollBars = RichTextBoxScrollBars.Vertical, WordWrap = true,
                    BackColor = Theme.Surface, ForeColor = Theme.TextMain, TabStop = true
                };
                var textHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(Scale(30), Scale(16), Scale(8), Scale(4)) };
                textHost.Controls.Add(_text);

                // ---- Footer ----
                var footer = ModalUi.Footer();
                _btnClose = ModalUi.Button("Close", PillKind.Primary, (s, e) => Close());
                _btnCopy = ModalUi.Button("Copy System Info", PillKind.Secondary, (s, e) => CopySystemInfo());
                _btnData = ModalUi.Button("Open Data Folder", PillKind.Secondary, (s, e) => OpenDataFolder());
                footer.Controls.Add(_btnClose);   // right-to-left: first added = rightmost
                footer.Controls.Add(_btnCopy);
                footer.Controls.Add(_btnData);

                // Docking runs in reverse add order: the fill control first, the edges last.
                Controls.Add(textHost);
                Controls.Add(nav);
                Controls.Add(toolbar);
                Controls.Add(footer);
                CancelButton = _btnClose;

                ApplyLanguage();   // the first topic is written in OnLoad
            }
        }

        private void AddTopic(string titleEn, string titleKh, string glyph, Action<GuideWriter> write)
        {
            _topics.Add(new Topic { TitleEn = titleEn, TitleKh = titleKh, Glyph = glyph, Write = write });
        }

        private int Scale(int px) { return (int)Math.Round(px * DeviceDpi / 96f); }

        /// <summary>The English or the Khmer text, for the language shown.</summary>
        private string T(string en, string kh) { return _kh ? kh : en; }

        private string TitleOf(Topic t) { return _kh ? t.TitleKh : t.TitleEn; }

        // Topic list in Khmer: the card font (Khmer OS Siemreap, else Khmer UI), 9.5 pt. Keep every Khmer topic name
        // under ~175 px on screen (measured on the window, which draws Khmer wider than an offscreen bitmap).
        private static readonly Font KhmerNavFont = new Font(CardFonts.KhmerSiemreap, 9.5f);
        private static readonly Font KhmerNavBoldFont = new Font(CardFonts.KhmerSiemreap, 9.5f, FontStyle.Bold);

        /// <summary>The first topic is written here, once every handle exists (the RichTextBox needs its handle).</summary>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ShowTopic(_startTopic);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_current >= 0) _topics[_current].Nav.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                // First Esc clears the search, the next one closes the window.
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();
                else Close();
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.F: _txtSearch.Focus(); _txtSearch.SelectAll(); return true;
                case Keys.F3: FindNext(false); return true;
                case Keys.Control | Keys.PageDown: ShowTopic((_current + 1) % _topics.Count); return true;
                case Keys.Control | Keys.PageUp: ShowTopic((_current + _topics.Count - 1) % _topics.Count); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ===================== Language =====================
        private void SetKhmer(bool khmer)
        {
            if (khmer == _kh) return;
            _kh = khmer;
            _settings.HelpKhmer = khmer;   // the main window saves the settings when this page closes
            ApplyLanguage();
            if (_current >= 0) ShowTopic(_current);
            if (_txtSearch.TextLength > 0) FindNext(true);
        }

        /// <summary>Window texts, topic names, buttons and the search index in the current language.</summary>
        private void ApplyLanguage()
        {
            using (Lang.Suspend())
            {
                Text = T("About & User Guide", "អំពី និងការណែនាំប្រើប្រាស់");
                Subtitle = T("What Card Studio does and how to use it", "Card Studio ធ្វើអ្វីខ្លះ និងរបៀបប្រើប្រាស់");

                foreach (Topic t in _topics)
                {
                    t.Nav.Text = TitleOf(t);
                    // Khmer titles in the Khmer card font: Segoe UI has no Khmer letters, so Windows would swap in
                    // a wider font that cuts the long titles off.
                    t.Nav.Font = _kh ? KhmerNavFont : Theme.Nav;
                    t.Nav.ActiveFont = _kh ? KhmerNavBoldFont : null;
                    t.Nav.Invalidate();
                    var plain = new GuideWriter(null, 1f, _kh);
                    t.Write(plain);
                    t.Plain = plain.PlainText;
                }

                _btnClose.Text = T("Close", "បិទ");
                _btnCopy.Text = T("Copy System Info", "ចម្លងព័ត៌មានប្រព័ន្ធ");
                _btnData.Text = T("Open Data Folder", "បើកថតទិន្នន័យ");
                _tip.SetTip(_btnCopy, T(
                    "Copy the version, Windows and PC details, card design, data sources, file locations, printer, fonts and card images " +
                    "of this PC — paste it in a message to support. Passwords, tokens and keys are never included.",
                    "ចម្លងកំណែ ព័ត៌មាន Windows និងកុំព្យូទ័រ ការរចនាកាត ប្រភពទិន្នន័យ ទីតាំងឯកសារ ម៉ាស៊ីនបោះពុម្ព ពុម្ពអក្សរ និងរូបភាពកាតនៃកុំព្យូទ័រនេះ " +
                    "— បិទភ្ជាប់វាក្នុងសារទៅអ្នកជំនួយបច្ចេកទេស។ ពាក្យសម្ងាត់ token និង key មិនត្រូវបានចម្លងទេ។"));
                _tip.SetTip(_btnData, T("Open ", "បើក ") + DataFolder +
                    T(" (settings, print history, RFID file).", " (ការកំណត់ ប្រវត្តិបោះពុម្ព ឯកសារ RFID)។"));

                _lblFind.Text = "";
                UpdateCueBanner();
            }
        }

        private void UpdateCueBanner()
        {
            if (_txtSearch.IsHandleCreated)
                SetCueBanner(_txtSearch, T("Search the guide…  (Ctrl+F)", "ស្វែងរកក្នុងការណែនាំ…  (Ctrl+F)"));
        }

        // ===================== View =====================
        private void ShowTopic(int index)
        {
            if (index < 0 || index >= _topics.Count) return;
            if (_current >= 0) _topics[_current].Nav.Active = false;
            _current = index;
            _topics[index].Nav.Active = true;

            // Redraw once at the end: the text is built piece by piece.
            bool live = _text.IsHandleCreated;
            if (live) Native.SendMessage(_text.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                _text.ReadOnly = false;
                _text.Clear();
                _topics[index].Write(new GuideWriter(_text, DeviceDpi / 96f, _kh));
                _text.ReadOnly = true;
                _text.Select(0, 0);
                _text.ScrollToCaret();
            }
            finally
            {
                if (live)
                {
                    Native.SendMessage(_text.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                    _text.Invalidate();
                }
            }
        }

        /// <summary>
        /// Finds the search text: from the top of the current topic (<paramref name="fromStart"/>) or after the current
        /// match, then in the following topics, wrapping round to the current one.
        /// </summary>
        private void FindNext(bool fromStart)
        {
            string q = _txtSearch.Text.Trim();
            if (q.Length == 0)
            {
                _lblFind.Text = "";
                _text.Select(0, 0);
                return;
            }

            int from = fromStart ? 0 : _text.SelectionStart + _text.SelectionLength;
            if (FindIn(q, from)) return;

            for (int k = 1; k <= _topics.Count; k++)
            {
                int i = (_current + k) % _topics.Count;
                if (_topics[i].Plain.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (i != _current) ShowTopic(i);
                if (FindIn(q, 0)) return;
            }

            _lblFind.Text = T("No match for “", "រកមិនឃើញ “") + q + "”";
            _lblFind.ForeColor = Theme.Warning;
        }

        private bool FindIn(string q, int from)
        {
            if (from >= _text.TextLength) return false;
            int at = _text.Find(q, from, RichTextBoxFinds.None);   // None = not case-sensitive
            if (at < 0) return false;
            _text.Select(at, q.Length);
            _text.ScrollToCaret();
            _lblFind.Text = T("Found in ", "រកឃើញក្នុង ") + TitleOf(_topics[_current]) +
                            T("   ·   Enter / F3 = next", "   ·   Enter / F3 = បន្ទាប់");
            _lblFind.ForeColor = Theme.TextSoft;
            return true;
        }

        // ===================== System facts =====================
        /// <summary>Uninstall entry written by the Card Studio installer (CardStudio.Setup, ProductInfo.UninstallKey).</summary>
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CardStudio";

        /// <summary>Installed version, print history and RFID counts. Never throws: a problem becomes a warning row.</summary>
        private void ReadFacts()
        {
            try
            {
                // The installer writes to the 64-bit registry on 64-bit Windows; this AnyCPU app may run as 32-bit.
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,
                           Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
                using (RegistryKey key = hklm.OpenSubKey(UninstallKey))
                {
                    if (key != null)
                    {
                        _installedVersion = key.GetValue("DisplayVersion") as string;
                        _installedDir = key.GetValue("InstallLocation") as string;
                    }
                }
            }
            catch (Exception) { _installedVersion = _installedDir = null; }   // no access: show the exe's own version

            try
            {
                List<PrintRecord> history = PrintHistory.Load();
                _historyTotal = history.Count;
                _historyToday = history.Count(r => r.PrintedAt.Date == DateTime.Today);
            }
            catch (Exception ex) { _historyError = FirstLine(ex.Message); }

            try { _rfidCount = RfidCardWriter.CheckFile(RfidCardWriter.FilePath(_settings)); }
            catch (Exception ex) { _rfidError = FirstLine(ex.Message); }

            try
            {
                IList<CustomCardDesign> designs = CustomCardStore.All();
                _designCount = designs.Count;
                CustomCardDesign chosen = CustomCardStore.Find(_settings.CustomDesignId) ?? (designs.Count > 0 ? designs[0] : null);
                _designName = chosen == null ? null : chosen.Name;
            }
            catch (Exception ex) { _designError = FirstLine(ex.Message); }

            ReadPcFacts();
        }

        /// <summary>Windows edition, processor, memory and free disk space. Each fact on its own: one failing leaves it blank.</summary>
        private void ReadPcFacts()
        {
            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,
                           Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
                {
                    using (RegistryKey key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (key != null)
                        {
                            string product = key.GetValue("ProductName") as string;
                            string release = (key.GetValue("DisplayVersion") ?? key.GetValue("ReleaseId")) as string;
                            string build = key.GetValue("CurrentBuild") as string;
                            object ubr = key.GetValue("UBR");
                            int buildNo;
                            // Windows 11 still says "Windows 10" in ProductName; build 22000 and later is Windows 11.
                            if (product != null && int.TryParse(build, out buildNo) && buildNo >= 22000 &&
                                product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                                product = "Windows 11" + product.Substring("Windows 10".Length);
                            if (!string.IsNullOrEmpty(product))
                                _windowsName = product +
                                               (string.IsNullOrEmpty(release) ? "" : " " + release) +
                                               (string.IsNullOrEmpty(build) ? "" : "  ·  build " + build + (ubr == null ? "" : "." + ubr));
                        }
                    }
                    using (RegistryKey cpu = hklm.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    {
                        string name = cpu == null ? null : cpu.GetValue("ProcessorNameString") as string;
                        if (!string.IsNullOrWhiteSpace(name)) _cpuName = string.Join(" ", name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                    }
                }
            }
            catch (Exception) { }

            try
            {
                var info = new Microsoft.VisualBasic.Devices.ComputerInfo();
                _ramTotal = info.TotalPhysicalMemory;
                _ramFree = info.AvailablePhysicalMemory;
            }
            catch (Exception) { _ramTotal = _ramFree = 0; }

            try
            {
                string root = Path.GetPathRoot(DataFolder);
                if (!string.IsNullOrEmpty(root) && !root.StartsWith(@"\\", StringComparison.Ordinal))
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady)
                    {
                        _diskFree = drive.AvailableFreeSpace;
                        _diskTotal = drive.TotalSize;
                        _diskName = drive.Name.TrimEnd('\\');
                    }
                }
            }
            catch (Exception) { _diskFree = _diskTotal = -1; }
        }

        /// <summary>1 536 → "1.5 KB", 8 589 934 592 → "8.0 GB".</summary>
        private static string Bytes(double bytes)
        {
            string[] units = { "bytes", "KB", "MB", "GB", "TB" };
            int u = 0;
            while (bytes >= 1024 && u < units.Length - 1) { bytes /= 1024; u++; }
            return u == 0 ? bytes.ToString("N0") + " " + units[0] : bytes.ToString("0.0") + " " + units[u];
        }

        /// <summary>Web address without its query string or user info, which may hold a key or token.</summary>
        private static string SafeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return url;
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri)) return url.Split('?')[0];
            return uri.Scheme + "://" + uri.Authority + uri.AbsolutePath;   // Authority leaves out user:password@
        }

        /// <summary>"saved" / "missing" text for a DPAPI-encrypted secret (never shows the secret itself).</summary>
        private string SecretState(string protectedValue, string plainValue, out bool warn)
        {
            warn = false;
            if (string.IsNullOrEmpty(protectedValue)) return T("not saved", "មិនបានរក្សាទុក");
            if (string.IsNullOrEmpty(plainValue))
            {
                warn = true;
                return T("saved by another Windows user or PC — enter it again", "រក្សាទុកដោយអ្នកប្រើ Windows ឬកុំព្យូទ័រផ្សេង — សូមបញ្ចូលម្តងទៀត");
            }
            return T("saved (encrypted for this Windows user)", "បានរក្សាទុក (បានអ៊ិនគ្រីបសម្រាប់អ្នកប្រើ Windows នេះ)");
        }

        /// <summary>
        /// The version to show: the installed version when this exe is the installed copy; otherwise the exe's own
        /// version, or "development build" when it was not stamped (0.0.0.0, e.g. run from Visual Studio).
        /// </summary>
        private string VersionText(out bool warn)
        {
            warn = false;
            string own = Application.ProductVersion;
            bool stamped = !string.IsNullOrEmpty(own) && own != "0.0.0.0";
            bool runningInstalled = !string.IsNullOrEmpty(_installedDir) && SamePath(_installedDir, AppDomain.CurrentDomain.BaseDirectory);

            if (!string.IsNullOrEmpty(_installedVersion) && runningInstalled) return _installedVersion;

            string dev = stamped ? own : T("Development build", "កំណែអភិវឌ្ឍន៍");
            if (!string.IsNullOrEmpty(_installedVersion))
            {
                warn = true;   // the installed copy is somewhere else: the user may be running the wrong one
                return dev + T("  ·  version " + _installedVersion + " is installed in " + _installedDir,
                               "  ·  កំណែ " + _installedVersion + " បានដំឡើងនៅ " + _installedDir);
            }
            return dev + T("  ·  not installed with the Card Studio installer", "  ·  មិនបានដំឡើងដោយកម្មវិធីដំឡើង Card Studio");
        }

        private static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        private static string FirstLine(string text)
        {
            return (text ?? "").Split('\n')[0].Trim();
        }

        // ===================== Actions =====================
        private static string DataFolder { get { return Path.GetDirectoryName(AppSettings.FilePath); } }

        private void CopySystemInfo()
        {
            var plain = new GuideWriter(null, 1f, _kh);
            WriteSystemInfo(plain);
            try
            {
                Clipboard.SetText(plain.PlainText);
                _lblFind.Text = T("System info copied to the clipboard.", "បានចម្លងព័ត៌មានប្រព័ន្ធទៅ clipboard។");
                _lblFind.ForeColor = Theme.Success;
            }
            catch (ExternalException ex)
            {
                AppDialog.Show(this, T("Could not copy to the clipboard:", "មិនអាចចម្លងទៅ clipboard បានទេ៖") + "\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenDataFolder()
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                Process.Start("explorer.exe", "\"" + DataFolder + "\"");
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, T("Could not open the folder:", "មិនអាចបើកថតបានទេ៖") + "\n\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ===================== Topics =====================
        private void WriteOverview(GuideWriter w)
        {
            w.Title(T("Card Studio — ID Card Printer", "Card Studio — កម្មវិធីបោះពុម្ពកាតសម្គាល់ខ្លួន"));
            w.Lead(T("Card Studio prints student ID cards for NPIC (National Polytechnic Institute of Cambodia) on an Epson " +
                     "card printer, and records the RFID chip number of every card it prints.",
                     "Card Studio បោះពុម្ពកាតសម្គាល់ខ្លួននិស្សិតរបស់ វិទ្យាស្ថានជាតិពហុបច្ចេកទេសកម្ពុជា (NPIC) ដោយប្រើម៉ាស៊ីនបោះពុម្ពកាត Epson " +
                     "ហើយកត់ត្រាលេខបន្ទះឈីប RFID នៃកាតនីមួយៗដែលបានបោះពុម្ព។"));

            w.Heading(T("What the system does", "ប្រព័ន្ធនេះធ្វើអ្វីខ្លះ"));
            w.Bullet(T("**Loads the student list** from Excel, CSV, Google Sheets, the school's web API or SQL Server.",
                       "**នាំចូលបញ្ជីនិស្សិត** ពី Excel, CSV, Google Sheets, Web API របស់សាលា ឬ SQL Server។"));
            w.Bullet(T("**Finds each student's photo** in a photo folder by student ID, and can download photos from Google Drive or OneDrive.",
                       "**ស្វែងរករូបថតនិស្សិតម្នាក់ៗ** ក្នុងថតរូបថត តាមអត្តលេខ ហើយអាចទាញយករូបថតពី Google Drive ឬ OneDrive។"));
            w.Bullet(T("**Draws both sides of the card** at real size (85.6 × 54 mm): the front with the student's details, photo, QR code " +
                       "and expiry date, and the back with the institute's details.",
                       "**គូរកាតទាំងពីរផ្នែក** តាមទំហំពិត (85.6 × 54 mm)៖ ផ្នែកខាងមុខមានព័ត៌មាននិស្សិត រូបថត QR code និងថ្ងៃផុតកំណត់ " +
                       "ហើយផ្នែកខាងក្រោយមានព័ត៌មានវិទ្យាស្ថាន។"));
            w.Bullet(T("**Prints one to four cards per tray load**, front and back separately, and checks the printer before every job.",
                       "**បោះពុម្ពកាតពីមួយដល់បួនក្នុងមួយថាស** ផ្នែកខាងមុខ និងខាងក្រោយដាច់ដោយឡែកពីគ្នា ហើយពិនិត្យម៉ាស៊ីនបោះពុម្ពមុនពេលបោះពុម្ពរាល់ដង។"));
            w.Bullet(T("**Keeps a print history** of every card side printed: who, which side, when, on which printer.",
                       "**រក្សាទុកប្រវត្តិបោះពុម្ព** នៃផ្នែកកាតនីមួយៗដែលបានបោះពុម្ព៖ អ្នកណា ផ្នែកណា ពេលណា និងលើម៉ាស៊ីនណា។"));
            w.Bullet(T("**Saves the RFID card number** (UID) of each printed card to a CSV file, which can be shared by several PCs.",
                       "**រក្សាទុកលេខកាត RFID** (UID) នៃកាតនីមួយៗដែលបានបោះពុម្ព ទៅក្នុងឯកសារ CSV ដែលកុំព្យូទ័រច្រើនគ្រឿងអាចប្រើរួមគ្នាបាន។"));

            w.Heading(T("The main window", "ផ្ទាំងមេ"));
            w.Bullet(T("**Menu bar (top)** — every command in three menus: **Data** (importing, CSV files, gallery, print history, " +
                       "RFID cards, print queue), **Card** (photo folder, background removal, card template, designer and text, PDF) " +
                       "and **App** (mobile app, full screen, settings, driver setup, folders and this guide).",
                       "**របារម៉ឺនុយ (ខាងលើ)** — ពាក្យបញ្ជាទាំងអស់ក្នុងម៉ឺនុយបី៖ **ទិន្នន័យ** (នាំចូល ឯកសារ CSV វិចិត្រសាល ប្រវត្តិបោះពុម្ព " +
                       "កាត RFID ជួរបោះពុម្ព) **កាត** (ថតរូបថត ការលុបផ្ទៃខាងក្រោយ គំរូកាត ការរចនា និងអត្ថបទកាត PDF) " +
                       "និង **កម្មវិធី** (កម្មវិធីទូរស័ព្ទ អេក្រង់ពេញ ការកំណត់ ការរៀបចំ driver ថតឯកសារ និងការណែនាំនេះ)។"));
            w.Bullet(T("**Header** — **Print side** (Front / Back) and **Print Selected**.",
                       "**ផ្នែកខាងលើ** — **Print side** (Front / Back) និង **Print Selected**។"));
            w.Bullet(T("**Summary line** (under the greeting) — students loaded (click: gallery), students selected with the number " +
                       "of tray loads and the side, and cards printed today (click: print history).",
                       "**បន្ទាត់សង្ខេប** (ក្រោមពាក្យស្វាគមន៍) — និស្សិតដែលបានផ្ទុក (ចុច៖ វិចិត្រសាល), និស្សិតដែលបានជ្រើស ព្រមទាំងចំនួនថាស " +
                       "និងផ្នែក ហើយនិងកាតដែលបានបោះពុម្ពថ្ងៃនេះ (ចុច៖ ប្រវត្តិបោះពុម្ព)។"));
            w.Bullet(T("**Students** — the search box and the list. Select one or more rows to preview and print them.",
                       "**Students** — ប្រអប់ស្វែងរក និងបញ្ជីនិស្សិត។ ជ្រើសរើសជួរមួយ ឬច្រើន ដើម្បីមើលជាមុន និងបោះពុម្ព។"));
            w.Bullet(T("**Card preview** — front and back of the selected student. The side that will print has a violet outline.",
                       "**Card preview** — ផ្នែកខាងមុខ និងខាងក្រោយនៃនិស្សិតដែលបានជ្រើស។ ផ្នែកដែលនឹងត្រូវបោះពុម្ពមានស៊ុមពណ៌ស្វាយ។"));
            w.Bullet(T("**Print setup** — three tabs: **Printer** (driver and checks), **Tray** (slot positions and card orientation) " +
                       "and **RFID** (save the printed card's chip number).",
                       "**Print setup** — មានបីផ្ទាំង៖ **Printer** (driver និងការពិនិត្យ), **Tray** (ទីតាំងរន្ធ និងទិសដៅកាត) " +
                       "និង **RFID** (រក្សាទុកលេខឈីបនៃកាតដែលបានបោះពុម្ព)។"));
            w.Bullet(T("**Status line (bottom)** — the result of the last action. Green = done, orange = needs attention, red = error.",
                       "**បន្ទាត់ស្ថានភាព (ខាងក្រោម)** — លទ្ធផលនៃសកម្មភាពចុងក្រោយ។ បៃតង = រួចរាល់, ទឹកក្រូច = ត្រូវពិនិត្យ, ក្រហម = កំហុស។"));

            w.Heading(T("The usual workflow", "លំដាប់ការងារធម្មតា"));
            w.Step(1, T("Import the students.", "នាំចូលបញ្ជីនិស្សិត។"));
            w.Step(2, T("Check that every student has a photo.", "ពិនិត្យថានិស្សិតគ្រប់រូបមានរូបថត។"));
            w.Step(3, T("Select the students and print the **front** side.", "ជ្រើសរើសនិស្សិត ហើយបោះពុម្ពផ្នែក **ខាងមុខ**។"));
            w.Step(4, T("Put the cards back in the tray and print the **back** side.", "ដាក់កាតចូលថាសវិញ ហើយបោះពុម្ពផ្នែក **ខាងក្រោយ**។"));
            w.Step(5, T("Tap each card on the RFID reader to save its number.", "ប៉ះកាតនីមួយៗលើឧបករណ៍អាន RFID ដើម្បីរក្សាទុកលេខកាត។"));
            w.Note(T("New to the app? Open **Quick start** in the list on the left.",
                     "ទើបប្រើលើកដំបូង? សូមបើក **ចាប់ផ្តើមរហ័ស** នៅក្នុងបញ្ជីខាងឆ្វេង។"));
        }

        private void WriteQuickStart(GuideWriter w)
        {
            string fonts = string.Join(", ", CardFonts.Required);
            w.Title(T("Quick start", "ចាប់ផ្តើមរហ័ស"));
            w.Lead(T("Do steps 1–3 once on each PC. After that, every print run is steps 4–8.",
                     "ធ្វើជំហានទី 1–3 តែម្តងគត់នៅលើកុំព្យូទ័រនីមួយៗ។ បន្ទាប់មក ការបោះពុម្ពរាល់លើកគឺជំហានទី 4–8។"));

            w.Heading(T("Set up the PC (once)", "រៀបចំកុំព្យូទ័រ (តែម្តង)"));
            w.Step(1, T("**Install the card fonts** for all users: " + fonts + ". The app warns at start-up when one is missing. " +
                        "See **System info** for what is installed.",
                        "**ដំឡើងពុម្ពអក្សរកាត** សម្រាប់អ្នកប្រើទាំងអស់៖ " + fonts + "។ កម្មវិធីនឹងព្រមាននៅពេលបើក ប្រសិនបើខ្វះពុម្ពអក្សរណាមួយ។ " +
                        "មើល **ព័ត៌មានប្រព័ន្ធ** ដើម្បីដឹងថាពុម្ពអក្សរណាបានដំឡើងហើយ។"));
            w.Step(2, T("**Install the Epson printer driver** (Epson L8050 with the card tray). In **Print setup → Printer**, pick the " +
                        "printer, then click **Driver Setup…** to save its paper source, paper type and quality.",
                        "**ដំឡើង driver ម៉ាស៊ីនបោះពុម្ព Epson** (Epson L8050 ជាមួយថាសកាត)។ នៅ **Print setup → Printer** ជ្រើសរើសម៉ាស៊ីនបោះពុម្ព " +
                        "រួចចុច **Driver Setup…** ដើម្បីរក្សាទុកប្រភពក្រដាស ប្រភេទក្រដាស និងគុណភាព។"));
            w.Step(3, T("**Calibrate the tray**: click **Test Print**, look at the calibration card, adjust **Slot X / Y** in the " +
                        "**Tray** tab and click **Save**. Repeat until the lines are centred (see **Printer & tray setup**).",
                        "**តម្រឹមថាស**៖ ចុច **Test Print** មើលកាតតម្រឹម កែ **Slot X / Y** នៅផ្ទាំង **Tray** ហើយចុច **Save**។ " +
                        "ធ្វើម្តងទៀតរហូតដល់បន្ទាត់នៅចំកណ្តាល (មើល **ម៉ាស៊ីនបោះពុម្ព និងថាស**)។"));

            w.Heading(T("Print a batch of cards", "បោះពុម្ពកាតមួយបាច់"));
            w.Step(4, T("**Import the students** — menu **Data → Import Students…** (Ctrl+L).",
                        "**នាំចូលនិស្សិត** — ម៉ឺនុយ **ទិន្នន័យ → Import Students…** (Ctrl+L)។"));
            w.Step(5, T("**Choose the photo folder** — menu **Card → Photo Folder…**. Photos are named after the student ID, " +
                        "for example NPIC24001.jpg.",
                        "**ជ្រើសរើសថតរូបថត** — ម៉ឺនុយ **កាត → Photo Folder…**។ ឈ្មោះរូបថតគឺជាអត្តលេខនិស្សិត ឧទាហរណ៍ NPIC24001.jpg។"));
            w.Step(6, T("**Check the card text** — menu **Card → Card Text…** (director signature, dates and fixed text).",
                        "**ពិនិត្យអត្ថបទកាត** — ម៉ឺនុយ **កាត → Card Text…** (ហត្ថលេខានាយក កាលបរិច្ឆេទ និងអត្ថបទថេរ)។"));
            w.Step(7, T("**Print** — select the students, choose **Front**, click **Print Selected** (Ctrl+P) and follow the " +
                        "tray-load messages. Then choose **Back** and print again with the same selection.",
                        "**បោះពុម្ព** — ជ្រើសរើសនិស្សិត ជ្រើស **Front** ចុច **Print Selected** (Ctrl+P) ហើយធ្វើតាមសារសម្រាប់ថាសនីមួយៗ។ " +
                        "បន្ទាប់មកជ្រើស **Back** ហើយបោះពុម្ពម្តងទៀតដោយប្រើការជ្រើសរើសដដែល។"));
            w.Step(8, T("**Save the RFID numbers** — the **RFID** tab opens after printing. Select each student, tap their " +
                        "card on the reader; it is saved automatically.",
                        "**រក្សាទុកលេខ RFID** — ផ្ទាំង **RFID** បើកដោយស្វ័យប្រវត្តិក្រោយការបោះពុម្ព។ ជ្រើសរើសនិស្សិតម្នាក់ៗ " +
                        "ហើយប៉ះកាតរបស់គេលើឧបករណ៍អាន។ លេខកាតត្រូវបានរក្សាទុកដោយស្វ័យប្រវត្តិ។"));
            w.Note(T("Not sure everything is ready? Menu **App → Settings & Help…** → **All Settings…** (Ctrl+,) shows every setting, with problems in orange.",
                     "មិនច្បាស់ថាអ្វីៗរួចរាល់ឬនៅ? ម៉ឺនុយ **កម្មវិធី → Settings & Help…** → **All Settings…** (Ctrl+,) បង្ហាញការកំណត់ទាំងអស់ ហើយបញ្ហាត្រូវបានបង្ហាញជាពណ៌ទឹកក្រូច។"));
        }

        private void WriteImport(GuideWriter w)
        {
            w.Title(T("Import students", "នាំចូលនិស្សិត"));
            w.Lead(T("Menu **Data → Import Students…** (Ctrl+L) shows every source. Importing replaces the current list.",
                     "ម៉ឺនុយ **ទិន្នន័យ → Import Students…** (Ctrl+L) បង្ហាញប្រភពទាំងអស់។ ការនាំចូលនឹងជំនួសបញ្ជីបច្ចុប្បន្ន។"));

            w.Heading(T("Sources", "ប្រភព"));
            w.Key("From Excel…", T("Opens the Excel Files page: the .xlsx / .xlsm workbooks of the Excel folder, checked and previewed " +
                                   "before one is loaded. Open Other File… (Ctrl+O) loads a workbook from another folder where it is; " +
                                   "Add Files… copies it into the Excel folder. (Ctrl+E)",
                                   "បើកទំព័រ ឯកសារ Excel៖ ឯកសារ .xlsx / .xlsm ក្នុងថត Excel ត្រូវបានពិនិត្យ និងមើលជាមុន " +
                                   "មុនពេលផ្ទុក។ បើកឯកសារផ្សេង… (Ctrl+O) ផ្ទុកឯកសារពីថតផ្សេង នៅកន្លែងដែលវានៅ " +
                                   "ហើយ បន្ថែមឯកសារ… ចម្លងវាចូលថត Excel។ (Ctrl+E)"));
            w.Key("From CSV…", T("A UTF-8 CSV file. (Ctrl+O)", "ឯកសារ CSV ប្រភេទ UTF-8។ (Ctrl+O)"));
            w.Key("From API…", T("The school's web API, returning JSON or CSV, with an optional access token. (Ctrl+I)",
                                 "Web API របស់សាលា ដែលផ្តល់ JSON ឬ CSV ព្រមទាំង access token (ស្រេចចិត្ត)។ (Ctrl+I)"));
            w.Key("SQL Server…", T("A table or a SELECT query. The app only reads the database. (Ctrl+D)",
                                   "តារាង ឬ SELECT query។ កម្មវិធីគ្រាន់តែអានទិន្នន័យប៉ុណ្ណោះ។ (Ctrl+D)"));
            w.Key("Google Sheets", T("A sheet shared as “Anyone with the link”. (Ctrl+Shift+G)",
                                     "Google Sheet ដែលចែករំលែកជា “Anyone with the link”។ (Ctrl+Shift+G)"));
            w.Key("Excel template", T("No list yet? **Save Excel Template…** gives an empty workbook with the right columns.",
                                      "មិនទាន់មានបញ្ជី? **Save Excel Template…** ផ្តល់ឯកសារ Excel ទទេដែលមានជួរឈរត្រឹមត្រូវ។"));

            w.Heading(T("Columns", "ជួរឈរ"));
            w.Para(T("Every source uses the same column names (row 1 of a sheet or CSV):",
                     "ប្រភពទាំងអស់ប្រើឈ្មោះជួរឈរដូចគ្នា (ជួរទី 1 នៃ sheet ឬ CSV)៖"));
            w.Key("NPIC-ID", T("Required. Printed on the card and used as the photo file name. Lists that still call it " +
                               "student_id (or StudentId) load the same way.",
                               "ចាំបាច់។ បោះពុម្ពលើកាត ហើយប្រើជាឈ្មោះឯកសាររូបថត។ បញ្ជីដែលនៅហៅវាថា " +
                               "student_id (ឬ StudentId) ក៏ផ្ទុកបានដូចគ្នា។"));
            w.Key("name_kh", T("Name in Khmer.", "ឈ្មោះជាអក្សរខ្មែរ។"));
            w.Key("name_en", T("Name in Latin letters (printed in capitals).", "ឈ្មោះជាអក្សរឡាតាំង (បោះពុម្ពជាអក្សរធំ)។"));
            w.Key("gender", T("M / F (or the Khmer words).", "M / F (ឬ ប្រុស / ស្រី)។"));
            w.Key("dob", T("Date of birth, dd-MMM-yyyy, e.g. 17-Nov-2002 (17/11/2002 also works).", "ថ្ងៃខែឆ្នាំកំណើត dd-MMM-yyyy ឧ. 17-Nov-2002 (17/11/2002 ក៏បាន)។"));
            w.Key("faculty", T("Faculty / department.", "មហាវិទ្យាល័យ / ដេប៉ាតឺម៉ង់។"));
            w.Key("degree", T("Degree / study level.", "សញ្ញាបត្រ / កម្រិតសិក្សា។"));
            w.Key("gen_no", T("Generation number.", "ជំនាន់ទី។"));
            w.Key("start_date", T("Card start date, dd-MMM-yyyy.", "ថ្ងៃចាប់ផ្ដើមកាត dd-MMM-yyyy។"));
            w.Key("end_date", T("Expiry date, dd-MMM-yyyy.", "ថ្ងៃផុតកំណត់ dd-MMM-yyyy។"));
            w.Key("fee_status", T("Optional. Paid / Unpaid (or បានបង់ / មិនទាន់បង់). Not printed: the Gallery's Show filter " +
                                  "lists the students who paid or not. A blank cell counts as not paid.",
                                  "ស្រេចចិត្ត។ Paid / Unpaid (ឬ បានបង់ / មិនទាន់បង់)។ មិនបោះពុម្ពលើកាតទេ៖ តម្រង បង្ហាញ ក្នុង Gallery " +
                                  "បង្ហាញនិស្សិតដែលបានបង់ ឬមិនទាន់បង់។ ក្រឡាទទេ រាប់ថាមិនទាន់បង់។"));
            w.Para(T("Lists made with the old names (student_id, StudentId, NameKh, … ValidUntil) still load.",
                     "បញ្ជីដែលប្រើឈ្មោះចាស់ (student_id, StudentId, NameKh, … ValidUntil) នៅតែផ្ទុកបាន។"));

            w.Heading(T("Good to know", "គួរដឹង"));
            w.Bullet(T("A list opened **from a file** comes back by itself the next time the app starts. Lists from the API, " +
                       "SQL Server or Google Sheets must be imported again.",
                       "បញ្ជីដែលបើក **ពីឯកសារ** នឹងត្រលប់មកវិញដោយស្វ័យប្រវត្តិ នៅពេលបើកកម្មវិធីលើកក្រោយ។ " +
                       "បញ្ជីពី API, SQL Server ឬ Google Sheets ត្រូវនាំចូលម្តងទៀត។"));
            w.Bullet(T("**CSV Files…** (Ctrl+Shift+C) manages the student CSV files of one folder: check, preview, create, " +
                       "rename, delete or load them.",
                       "**CSV Files…** (Ctrl+Shift+C) គ្រប់គ្រងឯកសារ CSV និស្សិតក្នុងថតមួយ៖ ពិនិត្យ មើលជាមុន បង្កើត ប្តូរឈ្មោះ លុប ឬនាំចូល។"));
            w.Bullet(T("**Excel Files…** (Ctrl+Shift+X) does the same for Excel workbooks (.xlsx / .xlsm). The Sheet column shows " +
                       "which sheet is loaded (the first one with an NPIC-ID column), and New… makes a workbook from the Excel template.",
                       "**Excel Files…** (Ctrl+Shift+X) ធ្វើដូចគ្នាសម្រាប់ឯកសារ Excel (.xlsx / .xlsm)។ ជួរឈរ សន្លឹក បង្ហាញសន្លឹកដែលនឹងត្រូវផ្ទុក " +
                       "(សន្លឹកទីមួយដែលមានជួរឈរ NPIC-ID) ហើយ ថ្មី… បង្កើតឯកសារពីគំរូ Excel។"));
            w.Bullet(T("**Search** (Ctrl+F) by ID, name or faculty. Esc clears the search; the Down arrow moves into the list.",
                       "**ស្វែងរក** (Ctrl+F) តាមអត្តលេខ ឈ្មោះ ឬមហាវិទ្យាល័យ។ Esc សម្អាតការស្វែងរក ហើយគ្រាប់ចុចព្រួញចុះ ផ្លាស់ទីទៅក្នុងបញ្ជី។"));
            w.Bullet(T("API tokens and SQL passwords are saved encrypted for the current Windows user only.",
                       "API token និងពាក្យសម្ងាត់ SQL ត្រូវបានរក្សាទុកដោយអ៊ិនគ្រីប សម្រាប់តែអ្នកប្រើ Windows បច្ចុប្បន្នប៉ុណ្ណោះ។"));
        }

        private void WritePhotos(GuideWriter w)
        {
            w.Title(T("Photos", "រូបថត"));
            w.Lead(T("Each card shows the photo whose file name is the student's ID.",
                     "កាតនីមួយៗបង្ហាញរូបថតដែលមានឈ្មោះឯកសារដូចអត្តលេខនិស្សិត។"));

            w.Heading(T("Photo folder", "ថតរូបថត"));
            w.Bullet(T("Menu **Card → Photo Folder…** lets you choose the folder, or open it in Explorer to add or rename photos.",
                       "ម៉ឺនុយ **កាត → Photo Folder…** អនុញ្ញាតឱ្យជ្រើសរើសថត ឬបើកវាក្នុង Explorer ដើម្បីបន្ថែម ឬប្តូរឈ្មោះរូបថត។"));
            w.Bullet(T("Name each photo **{StudentId}.jpg** (or .jpeg, .png, .bmp) — for example **NPIC24001.jpg**. " +
                       "The name must match the ID in the list exactly.",
                       "ដាក់ឈ្មោះរូបថតនីមួយៗជា **{StudentId}.jpg** (ឬ .jpeg, .png, .bmp) — ឧទាហរណ៍ **NPIC24001.jpg**។ " +
                       "ឈ្មោះត្រូវតែដូចអត្តលេខក្នុងបញ្ជីទាំងស្រុង។"));
            w.Bullet(T("After you change photos in Explorer, the preview refreshes when you come back to the app.",
                       "ក្រោយពេលកែរូបថតក្នុង Explorer ការមើលជាមុននឹងធ្វើបច្ចុប្បន្នភាព នៅពេលអ្នកត្រលប់មកកម្មវិធីវិញ។"));

            w.Heading(T("Download photos", "ទាញយករូបថត"));
            w.Bullet(T("**Google Drive Photos…** (Ctrl+Shift+D) — copies photos from a shared Drive folder into the photo folder.",
                       "**Google Drive Photos…** (Ctrl+Shift+D) — ចម្លងរូបថតពីថត Google Drive ដែលបានចែករំលែក មកក្នុងថតរូបថត។"));
            w.Bullet(T("**OneDrive Photos…** (Ctrl+Shift+O) — copies photos from a OneDrive folder (synced on this PC, or by link after signing in).",
                       "**OneDrive Photos…** (Ctrl+Shift+O) — ចម្លងរូបថតពីថត OneDrive (ដែលធ្វើសមកាលកម្មលើកុំព្យូទ័រនេះ ឬតាមតំណភ្ជាប់ក្រោយពេលចូលគណនី)។"));
            w.Bullet(T("**Team Photos…** (Card → Photo Folder…) — copies photos from the host PC of your team (App → Team…).",
                       "**រូបថតក្រុម…** (Card → ថតរូបថត…) — ចម្លងរូបថតពីកុំព្យូទ័រមេនៃក្រុមរបស់អ្នក (App → ក្រុម…)។"));

            w.Heading(T("Remove the background", "លុបផ្ទៃខាងក្រោយ"));
            w.Para(T("Select a student, then menu **Card → Remove Background…** (Ctrl+B). Crop the photo and remove the wall or " +
                     "screen behind the student. The original is kept in the **_original** sub-folder, so you can redo it or " +
                     "**Restore Original** at any time.",
                     "ជ្រើសរើសនិស្សិត រួចចុចម៉ឺនុយ **កាត → Remove Background…** (Ctrl+B)។ កាត់រូបថត ហើយលុបជញ្ជាំង ឬផ្ទាំងខាងក្រោយនិស្សិតចេញ។ " +
                     "រូបដើមត្រូវបានរក្សាទុកក្នុងថតរង **_original** ដូច្នេះអ្នកអាចធ្វើម្តងទៀត ឬចុច **Restore Original** នៅពេលណាក៏បាន។"));

            w.Heading(T("Edit a photo", "កែរូបថត"));
            w.Para(T("Select a student, then menu **Card → Edit Photo…** (Ctrl+R), or **Edit Photo…** in the Gallery. " +
                     "The photo with its crop frame is on the left, the finished result in the middle and the tools on the right. " +
                     "The result follows every change straight away.",
                     "ជ្រើសរើសនិស្សិត រួចចុចម៉ឺនុយ **កាត → Edit Photo…** (Ctrl+R) ឬ **Edit Photo…** ក្នុង Gallery។ " +
                     "រូបថតជាមួយស៊ុមកាត់នៅខាងឆ្វេង លទ្ធផលចុងក្រោយនៅកណ្ដាល ហើយឧបករណ៍នៅខាងស្ដាំ។ " +
                     "លទ្ធផលផ្លាស់ប្ដូរភ្លាមៗតាមការកែនីមួយៗ។"));
            w.Key(T("Rotate & Flip", "បង្វិល និងត្រឡប់"),
                  T("Turn the photo a quarter left or right (Ctrl+L / Ctrl+R), mirror it, and **Straighten** a photo taken at a slant " +
                    "(up to 15° either way; the photo zooms in a little so no empty corner shows).",
                    "បង្វិលរូបថតមួយភាគបួនទៅឆ្វេង ឬស្ដាំ (Ctrl+L / Ctrl+R) ត្រឡប់វា ហើយ **តម្រង់** រូបថតដែលថតទៀង " +
                    "(រហូតដល់ 15° ម្ខាងៗ រូបថតពង្រីកបន្តិច ដើម្បីកុំឱ្យឃើញជ្រុងទទេ)។"));
            w.Key(T("Adjust", "កែសម្រួល"),
                  T("**Brightness**, **Contrast**, **Saturation**, **Warmth** and **Sharpen**. **Auto Fix** makes a dull, dark or " +
                    "washed-out photo clear in one click. Double-click a slider's name to set it back to 0.",
                    "**ពន្លឺ** **កម្រិតពន្លឺផ្ទុយ** **កម្រិតពណ៌** **ភាពកក់ក្ដៅ** និង **ភាពច្បាស់**។ **កែស្វ័យប្រវត្តិ** ធ្វើឱ្យរូបថតស្រអាប់ ងងឹត " +
                    "ឬស្លេក ច្បាស់ឡើងវិញដោយចុចតែម្ដង។ ចុចពីរដងលើឈ្មោះរបារ ដើម្បីកំណត់វាទៅ 0 វិញ។"));
            w.Key(T("Crop", "កាត់"),
                  T("Drag inside the frame to move it, drag a corner to resize it, drag outside to draw a new one; arrow keys nudge it. " +
                    "**Card photo shape** keeps the frame the shape of the photo box on the card.",
                    "អូសក្នុងស៊ុមដើម្បីផ្លាស់ទី អូសជ្រុងដើម្បីប្ដូរទំហំ អូសខាងក្រៅដើម្បីគូរស៊ុមថ្មី គ្រាប់ចុចព្រួញរំកិលវាបន្តិច។ " +
                    "**រាងរូបថតលើកាត** រក្សាស៊ុមឱ្យមានរាងដូចប្រអប់រូបថតលើកាត។"));
            w.Key(T("Background", "ផ្ទៃខាងក្រោយ"),
                  T("**Keep** leaves it as it is; **White**, **Blue** or **Transparent** replace the wall behind the student, " +
                    "with the same **Tolerance** as Remove Background.",
                    "**រក្សាដដែល** ទុកវាដដែល **ស** **ខៀវ** ឬ **ថ្លា** ជំនួសជញ្ជាំងខាងក្រោយនិស្សិត " +
                    "ដោយប្រើ **កម្រិតអត់ធ្មត់** ដូច Remove Background។"));
            w.Key(T("Clothes", "សម្លៀកបំពាក់"),
                  T("**Upload…** a picture of clothes, such as a suit on a white background, and it is put over the photo. " +
                    "**Remove white background** takes the white around it out (raise **Tolerance** if white is left, lower it if " +
                    "the collar disappears; untick it for a cut-out PNG). Drag the clothes on the result, or use **Size**, " +
                    "**Move ↔** and **Move ↕**. Uploaded clothes stay in the list, and the last ones used, with their size and " +
                    "place, are ready for the next student.",
                    "**ផ្ទុកឡើង…** រូបភាពសម្លៀកបំពាក់ ដូចជាអាវធំលើផ្ទៃខាងក្រោយពណ៌ស ហើយវាត្រូវដាក់លើរូបថត។ " +
                    "**លុបផ្ទៃខាងក្រោយពណ៌ស** ដកពណ៌សជុំវិញវាចេញ (បង្កើន **កម្រិតអត់ធ្មត់** បើពណ៌សនៅសល់ បន្ថយវាបើកអាវបាត់ " +
                    "ដោះធីកសម្រាប់ PNG ដែលកាត់រួច)។ អូសសម្លៀកបំពាក់លើលទ្ធផល ឬប្រើ **ទំហំ** **ផ្លាស់ទី ↔** និង **ផ្លាស់ទី ↕**។ " +
                    "សម្លៀកបំពាក់ដែលបានផ្ទុកឡើងនៅក្នុងបញ្ជីជានិច្ច ហើយសម្លៀកបំពាក់ចុងក្រោយ ជាមួយទំហំ និងទីតាំងរបស់វា " +
                    "ត្រៀមរួចសម្រាប់និស្សិតបន្ទាប់។"));
            w.Key(T("Auto fit", "តម្រូវស្វ័យប្រវត្តិ"),
                  T("With **Fit to the student automatically** the page finds the head and neck and sizes and places the clothes to " +
                    "match, again after every change. Moving the clothes by hand turns it off. It needs a plain wall behind the " +
                    "student; when no head is found, place the clothes by hand.",
                    "ជាមួយ **តម្រូវទៅនឹងនិស្សិតដោយស្វ័យប្រវត្តិ** ទំព័ររកក្បាល និងក ហើយកំណត់ទំហំ និងទីតាំងសម្លៀកបំពាក់ឱ្យត្រូវគ្នា " +
                    "រាល់ពេលមានការកែ។ ការផ្លាស់ទីសម្លៀកបំពាក់ដោយដៃ នឹងបិទវា។ វាត្រូវការជញ្ជាំងធម្មតានៅខាងក្រោយនិស្សិត " +
                    "ពេលរកមិនឃើញក្បាល សូមដាក់សម្លៀកបំពាក់ដោយដៃ។"));
            w.Para(T("**Save Photo** (Ctrl+S) writes **{StudentId}.png** at full size and keeps the untouched photo in **_original**, " +
                     "the same folder Remove Background uses. Editing again always starts from that original, so changes never pile up, " +
                     "and **Restore Original** puts it back. **Reset All** undoes the changes on the page before you save.",
                     "**រក្សាទុករូបថត** (Ctrl+S) សរសេរ **{StudentId}.png** ទំហំពេញ ហើយរក្សាទុករូបថតមិនទាន់កែក្នុង **_original** " +
                     "ដែលជាថតដូចគ្នានឹង Remove Background។ ការកែម្ដងទៀតតែងចាប់ផ្ដើមពីរូបដើមនោះ ដូច្នេះការកែមិនជាន់គ្នាទេ " +
                     "ហើយ **ស្ដាររូបដើម** ដាក់វាត្រឡប់មកវិញ។ **កំណត់ទាំងអស់ឡើងវិញ** បោះបង់ការកែនៅលើទំព័រ មុនពេលរក្សាទុក។"));
            w.Note(T("Edit Photo also cleans the background, so after Remove Background use Edit Photo for further changes: it starts " +
                     "from the original, so choose the background again there.",
                     "Edit Photo ក៏សម្អាតផ្ទៃខាងក្រោយបានដែរ ដូច្នេះក្រោយ Remove Background សូមប្រើ Edit Photo សម្រាប់ការកែបន្ថែម៖ " +
                     "វាចាប់ផ្ដើមពីរូបដើម ដូច្នេះសូមជ្រើសផ្ទៃខាងក្រោយម្ដងទៀតនៅទីនោះ។"));

            w.Heading(T("Add clothes to many photos", "ដាក់សម្លៀកបំពាក់លើរូបថតច្រើន"));
            w.Para(T("Menu **Card → Add Clothes to Photos…** (Ctrl+Shift+A) puts the chosen clothes on many photos at once. " +
                     "Choose or **Upload…** the clothes, how to place them (**Fit to each student**, or the same size and place as in " +
                     "Edit Photo) and the background (Keep, White or Blue), tick the students, then click **Add Clothes**. " +
                     "Click a student to see the result first.",
                     "ម៉ឺនុយ **កាត → Add Clothes to Photos…** (Ctrl+Shift+A) ដាក់សម្លៀកបំពាក់ដែលបានជ្រើសលើរូបថតច្រើនក្នុងពេលតែមួយ។ " +
                     "ជ្រើស ឬ **ផ្ទុកឡើង…** សម្លៀកបំពាក់ របៀបដាក់វា (**តម្រូវតាមនិស្សិតម្នាក់ៗ** ឬទំហំ និងទីតាំងដូចក្នុង កែរូបថត) " +
                     "និងផ្ទៃខាងក្រោយ (រក្សាដដែល ស ឬខៀវ) ធីកនិស្សិត រួចចុច **ដាក់សម្លៀកបំពាក់**។ ចុចលើនិស្សិតម្នាក់ ដើម្បីមើលលទ្ធផលជាមុន។"));
            w.Bullet(T("Each photo starts from its original, is cut to the card's photo shape and is saved as {StudentId}.png, " +
                       "with the untouched photo kept in **_original**. Photos edited before are left out unless you untick " +
                       "**Skip photos that were edited before**.",
                       "រូបថតនីមួយៗចាប់ផ្ដើមពីរូបដើម ត្រូវបានកាត់តាមរាងរូបថតលើកាត ហើយរក្សាទុកជា {StudentId}.png " +
                       "ដោយរក្សារូបថតមិនទាន់កែក្នុង **_original**។ រូបថតដែលបានកែពីមុនត្រូវបានរំលង លុះត្រាតែអ្នកដោះធីក " +
                       "**រំលងរូបថតដែលបានកែពីមុន**។"));
            w.Bullet(T("**Add the clothes to new photos automatically** dresses every new photo from Google Drive, OneDrive and the " +
                       "phone app as soon as it arrives, with the same clothes, place and background.",
                       "**ដាក់សម្លៀកបំពាក់លើរូបថតថ្មីដោយស្វ័យប្រវត្តិ** ដាក់សម្លៀកបំពាក់លើរូបថតថ្មីពី Google Drive, OneDrive និង" +
                       "កម្មវិធីទូរស័ព្ទ ភ្លាមៗពេលវាមកដល់ ដោយប្រើសម្លៀកបំពាក់ ទីតាំង និងផ្ទៃខាងក្រោយដដែល។"));
            w.Bullet(T("Auto fit needs a plain wall behind the student. When no head is found, the size and place of Edit Photo are " +
                       "used: check those photos and fix them one by one in Edit Photo (Ctrl+R).",
                       "ការតម្រូវស្វ័យប្រវត្តិត្រូវការជញ្ជាំងធម្មតានៅខាងក្រោយនិស្សិត។ ពេលរកមិនឃើញក្បាល ទំហំ និងទីតាំងនៃ កែរូបថត ត្រូវបានប្រើ៖ " +
                       "សូមពិនិត្យរូបថតទាំងនោះ ហើយកែម្ដងមួយៗក្នុង កែរូបថត (Ctrl+R)។"));

            w.Note(T("**Gallery** (Ctrl+G) shows every student with their photo — the quickest way to spot missing photos.",
                     "**Gallery** (Ctrl+G) បង្ហាញនិស្សិតទាំងអស់ជាមួយរូបថត — ជាវិធីលឿនបំផុតដើម្បីរកមើលរូបថតដែលខ្វះ។"));
        }

        private void WriteCardText(GuideWriter w)
        {
            w.Title(T("Card text & preview", "អត្ថបទកាត និងការមើលជាមុន"));

            w.Heading(T("Card text", "អត្ថបទកាត"));
            w.Para(T("Menu **Card → Card Text…** edits the fixed text printed on every card (institute details, issue date, " +
                     "contact lines and so on) and chooses the **director signature** image. **Save** applies it to the preview " +
                     "straight away; **Cancel** or Esc changes nothing.",
                     "ម៉ឺនុយ **កាត → Card Text…** កែអត្ថបទថេរដែលបោះពុម្ពលើកាតគ្រប់សន្លឹក (ព័ត៌មានវិទ្យាស្ថាន ថ្ងៃចេញកាត ព័ត៌មានទំនាក់ទំនង ។ល។) " +
                     "និងជ្រើសរើសរូប **ហត្ថលេខានាយក**។ **Save** អនុវត្តលើការមើលជាមុនភ្លាមៗ ចំណែក **Cancel** ឬ Esc មិនផ្លាស់ប្តូរអ្វីទេ។"));

            w.Heading(T("Preview", "ការមើលជាមុន"));
            w.Bullet(T("The preview shows the **current row** of the list: front on the left, back on the right.",
                       "ការមើលជាមុនបង្ហាញ **ជួរបច្ចុប្បន្ន** នៃបញ្ជី៖ ផ្នែកខាងមុខនៅខាងឆ្វេង ផ្នែកខាងក្រោយនៅខាងស្តាំ។"));
            w.Bullet(T("**Click** a preview to make that side the print side (violet outline). **Double-click** it to enlarge.",
                       "**ចុច** លើរូបមើលជាមុន ដើម្បីកំណត់ផ្នែកនោះជាផ្នែកត្រូវបោះពុម្ព (ស៊ុមពណ៌ស្វាយ)។ **ចុចពីរដង** ដើម្បីពង្រីក។"));
            w.Bullet(T("**Enlarge** or F11 opens the full-screen preview; double-clicking a row in the list does the same.",
                       "**Enlarge** ឬ F11 បើកការមើលជាមុនពេញអេក្រង់។ ការចុចពីរដងលើជួរក្នុងបញ្ជីក៏ធ្វើដូចគ្នាដែរ។"));
            w.Bullet(T("**3D View** or Shift+F11 shows the card in 3D: drag to turn it, double-click or Space to flip it, " +
                       "the mouse wheel zooms and A spins it on its own.",
                       "**3D View** ឬ Shift+F11 បង្ហាញកាតជា 3D៖ អូសដើម្បីបង្វិល ចុចពីរដង ឬ Space ដើម្បីត្រឡប់ " +
                       "កង់កណ្ដុរពង្រីក/បង្រួម ហើយ A បង្វិលដោយស្វ័យប្រវត្តិ។"));
            w.Bullet(T("**Grid** puts a millimetre grid over the preview to check positions. The grid is never printed.",
                       "**Grid** បង្ហាញក្រឡាចត្រង្គមីលីម៉ែត្រលើការមើលជាមុន ដើម្បីពិនិត្យទីតាំង។ ក្រឡាចត្រង្គនេះមិនត្រូវបានបោះពុម្ពទេ។"));
        }

        private void WritePrinterSetup(GuideWriter w)
        {
            w.Title(T("Printer & tray setup", "រៀបចំម៉ាស៊ីនបោះពុម្ព និងថាស"));
            w.Lead(T("Everything is in the **Print setup** card at the bottom right of the main window.",
                     "អ្វីៗទាំងអស់នៅក្នុងប្រអប់ **Print setup** នៅជ្រុងខាងក្រោមខាងស្តាំនៃផ្ទាំងមេ។"));

            w.Heading(T("Printer tab", "ផ្ទាំង Printer"));
            w.Key("Printer list", T("Shows card printers only. Tick **Show all** to list every installed printer.",
                                    "បង្ហាញតែម៉ាស៊ីនបោះពុម្ពកាត។ ធីក **Show all** ដើម្បីបង្ហាញម៉ាស៊ីនបោះពុម្ពទាំងអស់ដែលបានដំឡើង។"));
            w.Key("Driver Setup…", T("Epson printers: save the paper source, paper type and quality. (Ctrl+Shift+E)",
                                     "ម៉ាស៊ីន Epson៖ រក្សាទុកប្រភពក្រដាស ប្រភេទក្រដាស និងគុណភាព។ (Ctrl+Shift+E)"));
            w.Key("Check Printer", T("Shows the page setup and any problem found (offline, error, stuck jobs, driver not set up).",
                                     "បង្ហាញការកំណត់ទំព័រ និងបញ្ហាដែលរកឃើញ (offline, កំហុស, ការងារជាប់គាំង, driver មិនទាន់រៀបចំ)។"));
            w.Key("Test Print", T("Prints a calibration card on each slot in use.", "បោះពុម្ពកាតតម្រឹមលើរន្ធនីមួយៗដែលកំពុងប្រើ។"));
            w.Key("Print Queue…", T("Jobs waiting in Windows — cancel a stuck job here.",
                                    "ការងារដែលកំពុងរង់ចាំក្នុង Windows — បោះបង់ការងារដែលជាប់គាំងនៅទីនេះ។"));

            w.Heading(T("Tray tab", "ផ្ទាំង Tray"));
            w.Key("Slot", T("The card pocket (1 to 4) whose position you edit. You can also click a slot on the map.",
                            "រន្ធដាក់កាត (1 ដល់ 4) ដែលអ្នកកែទីតាំង។ អ្នកក៏អាចចុចលើរន្ធនៅលើផែនទីបានដែរ។"));
            w.Key("Position", T("X and Y of that pocket on the tray, in millimetres.",
                                "X និង Y នៃរន្ធនោះលើថាស គិតជាមីលីម៉ែត្រ។"));
            w.Key("Per tray load", T("**Auto** = when 2 or more are selected, one card per slot that is set up (slot 1, 2, 3, 4 in order: on the page " +
                                     "and not on top of another slot). Slots 3 and 4 are not used until you give them a position. " +
                                     "**1** … **4** = always that many slots.",
                                     "**Auto** = នៅពេលជ្រើសរើស 2 ឬច្រើនជាងនេះ កាតមួយក្នុងរន្ធនីមួយៗដែលបានរៀបចំរួច (រន្ធទី 1, 2, 3, 4 តាមលំដាប់៖ នៅលើទំព័រ " +
                                     "ហើយមិនជាន់លើរន្ធផ្សេង)។ រន្ធទី 3 និង 4 មិនត្រូវបានប្រើទេ រហូតដល់អ្នកកំណត់ទីតាំងឱ្យវា។ " +
                                     "**1** … **4** = ប្រើរន្ធចំនួននោះជានិច្ច។"));
            w.Key("Card on tray", T("Horizontal, or Vertical (turn right / left 90°). If cards come out upside down, pick the other Vertical option.",
                                    "ផ្តេក ឬបញ្ឈរ (បង្វិលស្តាំ / ឆ្វេង 90°)។ ប្រសិនបើកាតចេញមកបញ្ច្រាស សូមជ្រើសជម្រើសបញ្ឈរមួយទៀត។"));
            w.Key("Rotate 180°", T("Turn the front and/or back side round when printing.",
                                   "បង្វិលផ្នែកខាងមុខ និង/ឬខាងក្រោយ 180° ពេលបោះពុម្ព។"));
            w.Key("Save", T("Saves the tray values. They are also saved when you print and when you close the app.",
                            "រក្សាទុកតម្លៃថាស។ វាក៏ត្រូវបានរក្សាទុកពេលបោះពុម្ព និងពេលបិទកម្មវិធីផងដែរ។"));

            w.Heading(T("Calibrating with Test Print", "តម្រឹមដោយប្រើ Test Print"));
            w.Para(T("The red line is the card edge, and each black line is 1 mm.",
                     "បន្ទាត់ក្រហមគឺគែមកាត ហើយបន្ទាត់ខ្មៅនីមួយៗ = 1 mm។"));
            w.Bullet(T("Lines cut off on the **right** → decrease X.   On the **left** → increase X.",
                       "បន្ទាត់ត្រូវកាត់បាត់នៅខាង **ស្តាំ** → បន្ថយ X។   នៅខាង **ឆ្វេង** → បង្កើន X។"));
            w.Bullet(T("Lines cut off at the **bottom** → decrease Y.   At the **top** → increase Y.",
                       "បន្ទាត់ត្រូវកាត់បាត់នៅខាង **ក្រោម** → បន្ថយ Y។   នៅខាង **លើ** → បង្កើន Y។"));
            w.Para(T("Change the value by the number of millimetres that are cut off, click **Save**, and test again.",
                     "ប្តូរតម្លៃតាមចំនួនមីលីម៉ែត្រដែលត្រូវកាត់បាត់ ចុច **Save** ហើយសាកល្បងម្តងទៀត។"));
        }

        private void WritePrinting(GuideWriter w)
        {
            w.Title(T("Printing cards", "ការបោះពុម្ពកាត"));

            w.Heading(T("Step by step", "មួយជំហានម្តងៗ"));
            w.Step(1, T("**Select the students** in the list. Use Ctrl+click or Shift+click to select several. " +
                        "The summary line under the greeting shows how many tray loads it will take.",
                        "**ជ្រើសរើសនិស្សិត** ក្នុងបញ្ជី។ ប្រើ Ctrl+ចុច ឬ Shift+ចុច ដើម្បីជ្រើសរើសច្រើននាក់។ " +
                        "បន្ទាត់សង្ខេបក្រោមពាក្យស្វាគមន៍ បង្ហាញថាត្រូវប្រើប៉ុន្មានថាស។"));
            w.Step(2, T("**Choose the side**: **Front** or **Back** in the header, or click the preview of that side.",
                        "**ជ្រើសរើសផ្នែក**៖ **Front** ឬ **Back** នៅផ្នែកខាងលើ ឬចុចលើរូបមើលជាមុននៃផ្នែកនោះ។"));
            w.Step(3, T("Click **Print Selected** (Ctrl+P). The app checks the printer first and warns you about any problem.",
                        "ចុច **Print Selected** (Ctrl+P)។ កម្មវិធីពិនិត្យម៉ាស៊ីនបោះពុម្ពជាមុន ហើយព្រមានអ្នកប្រសិនបើមានបញ្ហា។"));
            w.Step(4, T("For each tray load a message lists the students in **Slot 1**, **Slot 2** and so on (up to **Slot 4**). " +
                        "Click **OK** to send the job, then insert the tray when the printer light turns on.",
                        "សម្រាប់ថាសនីមួយៗ សារមួយបង្ហាញឈ្មោះនិស្សិតនៅ **Slot 1**, **Slot 2** ជាដើម (រហូតដល់ **Slot 4**)។ ចុច **OK** ដើម្បីផ្ញើការងារ " +
                        "រួចបញ្ចូលថាស នៅពេលភ្លើងម៉ាស៊ីនបោះពុម្ពភ្លឺ។"));
            w.Step(5, T("Wait until the card is finished and the tray is ejected before you click **OK** for the next load. " +
                        "**Cancel** stops the remaining loads.",
                        "រង់ចាំរហូតដល់កាតបោះពុម្ពរួច ហើយថាសត្រូវបានបញ្ចេញ មុននឹងចុច **OK** សម្រាប់ថាសបន្ទាប់។ " +
                        "**Cancel** បញ្ឈប់ថាសដែលនៅសល់។"));
            w.Step(6, T("Put the printed cards back in the tray turned over, choose the other side, and print again. " +
                        "The selection is kept, so you don't need to select the students again.",
                        "ដាក់កាតដែលបានបោះពុម្ពចូលថាសវិញដោយបង្វិលផ្ទុយ ជ្រើសរើសផ្នែកម្ខាងទៀត ហើយបោះពុម្ពម្តងទៀត។ " +
                        "ការជ្រើសរើសនៅដដែល ដូច្នេះមិនចាំបាច់ជ្រើសរើសនិស្សិតម្តងទៀតទេ។"));

            w.Heading(T("After printing", "ក្រោយពេលបោះពុម្ព"));
            w.Bullet(T("Every side printed is added to the **Print History** and the **Printed today** tile.",
                       "ផ្នែកនីមួយៗដែលបានបោះពុម្ពត្រូវបានបន្ថែមទៅក្នុង **Print History** និងប្រអប់ **Printed today**។"));
            w.Bullet(T("The **RFID** tab opens so you can save the card numbers (see **RFID cards**).",
                       "ផ្ទាំង **RFID** បើកឡើង ដើម្បីឱ្យអ្នករក្សាទុកលេខកាត (មើល **កាត RFID**)។"));
            w.Note(T("If the selected printer is not a card printer, the app asks before printing to it.",
                     "ប្រសិនបើម៉ាស៊ីនបោះពុម្ពដែលបានជ្រើសមិនមែនជាម៉ាស៊ីនបោះពុម្ពកាត កម្មវិធីនឹងសួរមុនពេលបោះពុម្ព។"));
        }

        private void WriteRfid(GuideWriter w)
        {
            w.Title(T("RFID cards", "កាត RFID"));
            w.Lead(T("Each printed card has an RFID chip. Card Studio saves the chip number (UID) next to the student's ID.",
                     "កាតនីមួយៗដែលបានបោះពុម្ពមានបន្ទះឈីប RFID។ Card Studio រក្សាទុកលេខឈីប (UID) ជាមួយអត្តលេខនិស្សិត។"));

            w.Heading(T("Save a card number", "រក្សាទុកលេខកាត"));
            w.Step(1, T("Open **Print setup → RFID**. It opens by itself after printing.",
                        "បើក **Print setup → RFID**។ វាបើកដោយស្វ័យប្រវត្តិក្រោយការបោះពុម្ព។"));
            w.Step(2, T("Select the student whose card you are holding. The tab shows whether their card was printed.",
                        "ជ្រើសរើសនិស្សិតដែលជាម្ចាស់កាតក្នុងដៃអ្នក។ ផ្ទាំងនេះបង្ហាញថាកាតរបស់គេបានបោះពុម្ពហើយឬនៅ។"));
            w.Step(3, T("Tap the card on the USB reader. The reader types the number and presses Enter, which saves it. " +
                        "You can also type the number and click **Upload**.",
                        "ប៉ះកាតលើឧបករណ៍អាន USB។ ឧបករណ៍អានវាយលេខកាត ហើយចុច Enter ដែលរក្សាទុកវាភ្លាម។ " +
                        "អ្នកក៏អាចវាយលេខដោយដៃ ហើយចុច **Upload** ផងដែរ។"));

            w.Heading(T("Safety checks", "ការការពារកំហុស"));
            w.Bullet(T("A card already saved for **another student** is refused, and nothing changes.",
                       "កាតដែលបានរក្សាទុកសម្រាប់ **និស្សិតផ្សេង** រួចហើយ នឹងត្រូវបដិសេធ ហើយគ្មានអ្វីផ្លាស់ប្តូរទេ។"));
            w.Bullet(T("If the student **already has a card**, the app asks before replacing it (for example after a reprint).",
                       "ប្រសិនបើនិស្សិត **មានកាតរួចហើយ** កម្មវិធីនឹងសួរមុនពេលជំនួស (ឧទាហរណ៍ ក្រោយពេលបោះពុម្ពឡើងវិញ)។"));
            w.Bullet(T("If the student has **no printed card** in the history, the app asks you to confirm.",
                       "ប្រសិនបើនិស្សិត **មិនមានកាតដែលបានបោះពុម្ព** ក្នុងប្រវត្តិ កម្មវិធីនឹងសួរឱ្យអ្នកបញ្ជាក់។"));
            w.Bullet(T("Changing the selected student clears the box, so a number is never saved for the wrong student.",
                       "ការប្តូរនិស្សិតដែលបានជ្រើស នឹងសម្អាតប្រអប់លេខ ដូច្នេះលេខកាតមិនដែលត្រូវរក្សាទុកសម្រាប់និស្សិតខុសឡើយ។"));

            w.Heading(T("The RFID file", "ឯកសារ RFID"));
            w.Bullet(T("By default the numbers are saved to **rfid-cards.csv** in the app data folder.",
                       "តាមលំនាំដើម លេខកាតត្រូវបានរក្សាទុកក្នុង **rfid-cards.csv** នៅក្នុងថតទិន្នន័យកម្មវិធី។"));
            w.Bullet(T("**Change…** moves it, for example to a shared network folder used by several PCs. An existing RFID file is " +
                       "used as it is; otherwise the current one is copied to the new place.",
                       "**Change…** ផ្លាស់ទីឯកសារនេះ ឧទាហរណ៍ទៅថតចែករំលែកលើបណ្តាញ ដែលកុំព្យូទ័រច្រើនគ្រឿងប្រើរួមគ្នា។ " +
                       "ប្រសិនបើមានឯកសារ RFID នៅទីនោះរួចហើយ វានឹងត្រូវប្រើដដែល បើមិនដូច្នោះទេ ឯកសារបច្ចុប្បន្ននឹងត្រូវចម្លងទៅទីតាំងថ្មី។"));
            w.Bullet(T("Menu **Data → RFID Cards** (Ctrl+Shift+R) lists every saved number and the loaded students who have no card yet.",
                       "ម៉ឺនុយ **ទិន្នន័យ → RFID Cards** (Ctrl+Shift+R) បង្ហាញលេខកាតទាំងអស់ដែលបានរក្សាទុក និងនិស្សិតដែលមិនទាន់មានកាត។"));
        }

        private void WriteHistory(GuideWriter w)
        {
            w.Title(T("History & gallery", "ប្រវត្តិ និងវិចិត្រសាល"));

            w.Heading("Print History (Ctrl+H)");
            w.Para(T("Every card side printed: student, side, slot, printer and time. Double-click a row to select that student " +
                     "in the main list. You can delete wrong records here.",
                     "ផ្នែកកាតនីមួយៗដែលបានបោះពុម្ព៖ និស្សិត ផ្នែក រន្ធ ម៉ាស៊ីនបោះពុម្ព និងពេលវេលា។ " +
                     "ចុចពីរដងលើជួរ ដើម្បីជ្រើសរើសនិស្សិតនោះក្នុងបញ្ជីមេ។ អ្នកអាចលុបកំណត់ត្រាដែលខុសនៅទីនេះ។"));

            w.Heading("Gallery (Ctrl+G)");
            w.Para(T("Every loaded student with their photo, details and print status. Missing photos stand out. Choose a student " +
                     "to select them in the main list. **Show** lists only the students with a missing photo, a print status, " +
                     "or a fee status (Fee paid / Fee not paid / No fee status, from the fee_status column). " +
                     "**Remove Background…** (Ctrl+B) and **Edit Photo…** (Ctrl+R) work on the chosen student's photo.",
                     "និស្សិតទាំងអស់ដែលបាននាំចូល ជាមួយរូបថត ព័ត៌មាន និងស្ថានភាពបោះពុម្ព។ រូបថតដែលខ្វះត្រូវបានបង្ហាញឱ្យឃើញច្បាស់។ " +
                     "ជ្រើសរើសនិស្សិត ដើម្បីជ្រើសគេក្នុងបញ្ជីមេ។ **បង្ហាញ** បង្ហាញតែនិស្សិតដែលខ្វះរូបថត តាមស្ថានភាពបោះពុម្ព " +
                     "ឬតាមស្ថានភាពបង់ថ្លៃ (បានបង់ / មិនទាន់បង់ / គ្មានស្ថានភាព ពីជួរឈរ fee_status)។ " +
                     "**Remove Background…** (Ctrl+B) និង **Edit Photo…** (Ctrl+R) កែរូបថតរបស់និស្សិតដែលបានជ្រើស។"));

            w.Heading("Print Queue");
            w.Para(T("The Windows queue of the card printer. Cancel a job that is stuck before printing again.",
                     "ជួររង់ចាំបោះពុម្ពរបស់ Windows សម្រាប់ម៉ាស៊ីនបោះពុម្ពកាត។ បោះបង់ការងារដែលជាប់គាំង មុននឹងបោះពុម្ពម្តងទៀត។"));
        }

        private void WriteSettings(GuideWriter w)
        {
            w.Title(T("Settings & folders", "ការកំណត់ និងថតឯកសារ"));

            w.Heading(T("Where things are saved", "កន្លែងរក្សាទុកទិន្នន័យ"));
            w.Para(T("All settings are saved automatically for the current Windows user in:",
                     "ការកំណត់ទាំងអស់ត្រូវបានរក្សាទុកដោយស្វ័យប្រវត្តិ សម្រាប់អ្នកប្រើ Windows បច្ចុប្បន្ន នៅក្នុង៖"));
            w.Mono(DataFolder);
            w.Key("settings.xml", T("Printer, tray, folders, card text, API / SQL / Google / OneDrive connections.",
                                    "ម៉ាស៊ីនបោះពុម្ព ថាស ថតឯកសារ អត្ថបទកាត ការភ្ជាប់ API / SQL / Google / OneDrive។"));
            w.Key("print-history.csv", T("Every card side printed.", "ផ្នែកកាតនីមួយៗដែលបានបោះពុម្ព។"));
            w.Key("card-checks.csv", T("Every card checked with the phone app (Card Check).",
                                       "កាតនីមួយៗដែលបានពិនិត្យដោយកម្មវិធីទូរស័ព្ទ (ពិនិត្យកាត)។"));
            w.Key("rfid-cards.csv", T("Saved RFID numbers (unless you moved the file with **Change…**).",
                                      "លេខកាត RFID ដែលបានរក្សាទុក (លើកលែងតែអ្នកបានផ្លាស់ទីវាដោយ **Change…**)។"));

            w.Heading("All Settings… (Ctrl+,)");
            w.Bullet(T("A read-only list of every setting of the app and this PC. Problems are shown in **orange**.",
                       "បញ្ជីការកំណត់ទាំងអស់របស់កម្មវិធី និងកុំព្យូទ័រនេះ (មើលបានតែប៉ុណ្ណោះ)។ បញ្ហាត្រូវបានបង្ហាញជា **ពណ៌ទឹកក្រូច**។"));
            w.Bullet(T("Double-click a file or folder row to open it in Explorer.",
                       "ចុចពីរដងលើជួរឯកសារ ឬថត ដើម្បីបើកវាក្នុង Explorer។"));
            w.Bullet(T("**Export…** saves the settings to a file, to back them up or set up another PC. Tokens, keys and " +
                       "passwords are not exported.",
                       "**Export…** រក្សាទុកការកំណត់ទៅក្នុងឯកសារ ដើម្បីបម្រុងទុក ឬរៀបចំកុំព្យូទ័រផ្សេងទៀត។ " +
                       "Token, key និងពាក្យសម្ងាត់ មិនត្រូវបាន export ទេ។"));
            w.Bullet(T("**Import…** replaces all settings with an exported file. The current settings are backed up first " +
                       "(settings.backup.xml).",
                       "**Import…** ជំនួសការកំណត់ទាំងអស់ដោយឯកសារដែលបាន export។ ការកំណត់បច្ចុប្បន្នត្រូវបានបម្រុងទុកជាមុន (settings.backup.xml)។"));

            w.Heading(T("Other", "ផ្សេងៗ"));
            w.Bullet(T("**Settings** — the last tab of the main window (also **App → Settings & Help…**). **Preferences** has the switches, saved at once, " +
                       "and **Edit details**: theme, main colour, language and photo folder, saved with **Save Changes**. The list at the left opens " +
                       "**All Settings**, **Folders**, **Backup & Restore**, **Telegram Bot**, **Epson Driver Setup**, **System Info**, " +
                       "**Check for Updates** and **License** in the same place. " +
                       "Their shortcuts (Ctrl+, Ctrl+Shift+F, Ctrl+Shift+B, Ctrl+Shift+E, Ctrl+Shift+I, Ctrl+U) open each one directly; Esc goes back.",
                       "**Settings** — ផ្ទាំងចុងក្រោយនៃបង្អួចមេ (ឬ **App → Settings & Help…**)។ **Preferences** មានប៊ូតុងបិទបើកដែលរក្សាទុកភ្លាមៗ " +
                       "និង **Edit details**៖ ស្បែក ពណ៌ចម្បង ភាសា និងថតរូបថត ដែលរក្សាទុកដោយ **Save Changes**។ បញ្ជីខាងឆ្វេងបើក " +
                       "**All Settings** **Folders** **Backup & Restore** **Telegram Bot** **Epson Driver Setup** **System Info** " +
                       "**Check for Updates** និង **License** នៅកន្លែងតែមួយ។ " +
                       "ផ្លូវកាត់ (Ctrl+, Ctrl+Shift+F, Ctrl+Shift+B, Ctrl+Shift+E, Ctrl+Shift+I, Ctrl+U) បើកនីមួយៗដោយផ្ទាល់ ហើយ Esc ត្រឡប់ក្រោយ។"));
            w.Bullet(T("**Check for Updates** (Ctrl+U) — looks for a newer version in Card Studio's GitHub releases (needs the " +
                       "internet) and installs it. Card Studio closes, Windows asks for " +
                       "administrator approval, and your settings, print history, RFID file and card images are kept. " +
                       "It also checks by itself once a day at start-up; untick the option on that page to stop this.",
                       "**Check for Updates** (Ctrl+U) — ស្វែងរកកំណែថ្មីនៅក្នុង GitHub releases របស់ Card Studio (ត្រូវការអ៊ីនធឺណិត) " +
                       "ហើយដំឡើងវា។ Card Studio នឹងបិទ Windows សុំការអនុញ្ញាតពីអ្នកគ្រប់គ្រង " +
                       "(administrator) ហើយការកំណត់ ប្រវត្តិបោះពុម្ព ឯកសារ RFID និងរូបភាពកាតរបស់អ្នកត្រូវបានរក្សាទុក។ " +
                       "កម្មវិធីក៏ពិនិត្យដោយខ្លួនឯងម្តងក្នុងមួយថ្ងៃពេលបើកដែរ — ដោះធីកជម្រើសនៅលើទំព័រនោះ ដើម្បីបញ្ឈប់។"));
            w.Bullet(T("**Folders…** (Ctrl+Shift+F) — every folder the app uses: open, change or create them.",
                       "**Folders…** (Ctrl+Shift+F) — ថតទាំងអស់ដែលកម្មវិធីប្រើ៖ បើក ប្តូរ ឬបង្កើតថត។"));
            w.Bullet(T("**Colour theme** (Light / Dark) — changes the app's colours and restarts it. Printed cards are not affected.",
                       "**Colour theme** (Light / Dark) — ប្តូរពណ៌កម្មវិធី ហើយចាប់ផ្តើមកម្មវិធីឡើងវិញ។ កាតដែលបោះពុម្ពមិនរងផលប៉ះពាល់ទេ។"));
            w.Bullet(T("**Primary colour** — choose the main colour of buttons, tabs and highlights (10 colours or any custom colour), " +
                       "with a live preview. The app restarts to apply it. Printed cards are not affected.",
                       "**Primary colour** — ជ្រើសរើសពណ៌ចម្បងរបស់ប៊ូតុង ផ្ទាំង និងការរំលេច (ពណ៌ ១០ ឬពណ៌ផ្ទាល់ខ្លួន) " +
                       "ដោយមានការមើលជាមុនភ្លាមៗ។ កម្មវិធីនឹងចាប់ផ្តើមឡើងវិញដើម្បីអនុវត្ត។ កាតដែលបោះពុម្ពមិនរងផលប៉ះពាល់ទេ។"));
            w.Bullet(T("**Language** — the flag menu (**EN ▾ / KH ▾**) in the top bar (or **Settings → Preferences**, Ctrl+Shift+L) shows " +
                       "every window of the app in English or Khmer. The app restarts to apply it, and this guide switches with it. " +
                       "Printed cards are not affected: their text comes from **Card Text…** and the card design.",
                       "**Language** — ម៉ឺនុយទង់ជាតិ (**EN ▾ / KH ▾**) នៅរបារខាងលើ (ឬ **Settings → Preferences**, Ctrl+Shift+L) បង្ហាញ" +
                       "គ្រប់ផ្ទាំងរបស់កម្មវិធីជាភាសាអង់គ្លេស ឬភាសាខ្មែរ។ កម្មវិធីនឹងចាប់ផ្តើមឡើងវិញដើម្បីអនុវត្ត ហើយការណែនាំនេះប្តូរតាម។ " +
                       "កាតដែលបោះពុម្ពមិនរងផលប៉ះពាល់ទេ៖ អត្ថបទរបស់វាមកពី **Card Text…** និងការរចនាកាត។"));
            w.Bullet(T("**Card images** (logos, stamp, QR and social icons) live in the **Assets** folder next to the app.",
                       "**រូបភាពកាត** (ឡូហ្គោ ត្រា QR និងរូបតំណាងបណ្តាញសង្គម) ស្ថិតនៅក្នុងថត **Assets** ជាប់នឹងកម្មវិធី។"));
            w.Bullet(T("**This guide** is available in English and Khmer — use the switch at the top. The choice is remembered.",
                       "**ការណែនាំនេះ** មានជាភាសាអង់គ្លេស និងភាសាខ្មែរ — ប្រើប៊ូតុងប្តូរភាសានៅខាងលើ។ ជម្រើសរបស់អ្នកត្រូវបានចងចាំ។"));
        }

        private void WriteShortcuts(GuideWriter w)
        {
            w.Title(T("Keyboard shortcuts", "គ្រាប់ចុចកាត់"));

            w.Heading(T("Main window", "ផ្ទាំងមេ"));
            w.Key("F1", T("This guide", "ការណែនាំនេះ"));
            w.Key("Ctrl+F", T("Search the student list", "ស្វែងរកក្នុងបញ្ជីនិស្សិត"));
            w.Key("Ctrl+P", T("Print the front of the selected students", "បោះពុម្ពខាងមុខនៃនិស្សិតដែលបានជ្រើស"));
            w.Key("Ctrl+Shift+P", T("Print card backs (no student needed)", "បោះពុម្ពខាងក្រោយកាត (មិនចាំបាច់ជ្រើសនិស្សិត)"));
            w.Key("F11", T("Full-screen card preview", "មើលកាតជាមុនពេញអេក្រង់"));
            w.Key("Shift+F11", T("3D card preview", "មើលកាតជាមុន 3D"));
            w.Key("Ctrl+Alt+C", T("Copy the card, front and back, as a picture", "ចម្លងកាត ខាងមុខ និងខាងក្រោយ ជារូបភាព"));
            w.Key("Ctrl+Alt+M", T("Copy the card with a message", "ចម្លងកាតជាមួយសារ"));
            w.Key("Ctrl+Shift+N", T("Notifications", "ការជូនដំណឹង"));
            w.Key("Ctrl+L", T("Import Students page", "ទំព័រ Import Students"));
            w.Key("Ctrl+E / Ctrl+O", T("Import from Excel / CSV", "នាំចូលពី Excel / CSV"));
            w.Key("Ctrl+I / Ctrl+D", T("Import from the web API / SQL Server", "នាំចូលពី Web API / SQL Server"));
            w.Key("Ctrl+Shift+G", T("Import from Google Sheets", "នាំចូលពី Google Sheets"));
            w.Key("Ctrl+Shift+C", T("CSV Files", "ឯកសារ CSV"));
            w.Key("Ctrl+Shift+X", T("Excel Files", "ឯកសារ Excel"));
            w.Key("Ctrl+Shift+D", T("Download photos from Google Drive", "ទាញយករូបថតពី Google Drive"));
            w.Key("Ctrl+Shift+O", T("Download photos from OneDrive", "ទាញយករូបថតពី OneDrive"));
            w.Key("Ctrl+B", T("Remove the background of the selected photo", "លុបផ្ទៃខាងក្រោយនៃរូបថតដែលបានជ្រើស"));
            w.Key("Ctrl+R", T("Edit the selected photo: rotate, adjust, crop, background", "កែរូបថតដែលបានជ្រើស៖ បង្វិល កែសម្រួល កាត់ ផ្ទៃខាងក្រោយ"));
            w.Key("Ctrl+Shift+A", T("Add clothes to many photos", "ដាក់សម្លៀកបំពាក់លើរូបថតច្រើន"));
            w.Key("Ctrl+G", T("Gallery", "វិចិត្រសាល (Gallery)"));
            w.Key("Ctrl+H", T("Print History", "ប្រវត្តិបោះពុម្ព"));
            w.Key("Ctrl+Shift+R", T("RFID Cards", "កាត RFID"));
            w.Key("Ctrl+Shift+7", T("Card Check: the cards checked with the phone app", "ពិនិត្យកាត៖ កាតដែលបានពិនិត្យដោយកម្មវិធីទូរស័ព្ទ"));
            w.Key("Ctrl+Shift+E", "Epson Driver Setup");
            w.Key("Ctrl+Shift+F", T("Folders", "ថតឯកសារ (Folders)"));
            w.Key("Ctrl+,", T("All Settings", "ការកំណត់ទាំងអស់"));
            w.Key("Ctrl+Shift+I", T("System info", "ព័ត៌មានប្រព័ន្ធ"));
            w.Key("Ctrl+U", T("Check for updates", "ពិនិត្យរកបច្ចុប្បន្នភាព"));
            w.Key("Ctrl+Shift+L", T("Switch the app language: English / Khmer", "ប្តូរភាសាកម្មវិធី៖ អង់គ្លេស / ខ្មែរ"));

            w.Heading(T("Lists and boxes", "បញ្ជី និងប្រអប់"));
            w.Key("Esc", T("In the search box: clear the search", "ក្នុងប្រអប់ស្វែងរក៖ សម្អាតការស្វែងរក"));
            w.Key(T("Down arrow", "ព្រួញចុះ"), T("From the search box into the list", "ពីប្រអប់ស្វែងរក ទៅក្នុងបញ្ជី"));
            w.Key(T("Double-click a row", "ចុចពីរដងលើជួរ"), T("Full-screen preview of that student", "មើលនិស្សិតនោះជាមុនពេញអេក្រង់"));
            w.Key("Enter", T("In the RFID box: save the card number", "ក្នុងប្រអប់ RFID៖ រក្សាទុកលេខកាត"));

            w.Heading(T("Edit Photo", "កែរូបថត"));
            w.Key("Ctrl+L / Ctrl+R", T("Rotate the photo a quarter left / right", "បង្វិលរូបថតមួយភាគបួនទៅឆ្វេង / ស្ដាំ"));
            w.Key(T("Arrow keys", "គ្រាប់ចុចព្រួញ"), T("Nudge the crop frame (Shift: 10 pixels)", "រំកិលស៊ុមកាត់ (Shift៖ 10 ភីកសែល)"));
            w.Key("Ctrl+S", T("Save the photo", "រក្សាទុករូបថត"));
            w.Key("Esc", T("Close without saving", "បិទដោយមិនរក្សាទុក"));

            w.Heading(T("Messages and this guide", "សារ និងការណែនាំនេះ"));
            w.Key("Ctrl+C", T("In any message: copy its text (useful for error messages)",
                              "ក្នុងសារណាមួយ៖ ចម្លងអត្ថបទ (មានប្រយោជន៍សម្រាប់សារកំហុស)"));
            w.Key("Enter / F3", T("In this guide: next search match", "ក្នុងការណែនាំនេះ៖ លទ្ធផលស្វែងរកបន្ទាប់"));
            w.Key("Ctrl+PgUp / PgDn", T("In this guide: previous / next topic", "ក្នុងការណែនាំនេះ៖ ប្រធានបទមុន / បន្ទាប់"));
        }

        private void WriteTroubleshooting(GuideWriter w)
        {
            w.Title(T("Troubleshooting", "ដោះស្រាយបញ្ហា"));

            Problem(w, T("“No card printer found”", "“No card printer found” (រកមិនឃើញម៉ាស៊ីនបោះពុម្ពកាត)"),
                T("Install the Epson L8050 driver, or tick **Show all** in **Print setup → Printer** and choose the printer.",
                  "ដំឡើង driver Epson L8050 ឬធីក **Show all** នៅ **Print setup → Printer** ហើយជ្រើសរើសម៉ាស៊ីនបោះពុម្ព។"));
            Problem(w, T("The card prints in the wrong place", "កាតបោះពុម្ពខុសទីតាំង"),
                T("Run **Test Print** and adjust Slot X / Y in the **Tray** tab (see **Printer & tray setup**).",
                  "ចុច **Test Print** ហើយកែ Slot X / Y នៅផ្ទាំង **Tray** (មើល **ម៉ាស៊ីនបោះពុម្ព និងថាស**)។"));
            Problem(w, T("The card is upside down or sideways", "កាតចេញមកបញ្ច្រាស ឬទិសខុស"),
                T("Change **Card on tray** (try the other Vertical option) or tick **Rotate 180°** for that side.",
                  "ប្តូរ **Card on tray** (សាកជម្រើសបញ្ឈរមួយទៀត) ឬធីក **Rotate 180°** សម្រាប់ផ្នែកនោះ។"));
            Problem(w, T("Nothing comes out / the job is stuck", "គ្មានអ្វីចេញមក / ការងារជាប់គាំង"),
                T("Click **Check Printer**, then **Print Queue…** and cancel the stuck job. Check the printer is on and has no error light.",
                  "ចុច **Check Printer** បន្ទាប់មក **Print Queue…** ហើយបោះបង់ការងារដែលជាប់គាំង។ ពិនិត្យថាម៉ាស៊ីនបោះពុម្ពបើក ហើយគ្មានភ្លើងកំហុស។"));
            Problem(w, T("A photo is missing on the card", "រូបថតមិនបង្ហាញលើកាត"),
                T("The file name must be exactly the student ID (e.g. NPIC24001.jpg) and be in the photo folder. " +
                  "**Gallery** shows who has no photo.",
                  "ឈ្មោះឯកសារត្រូវតែដូចអត្តលេខនិស្សិតទាំងស្រុង (ឧ. NPIC24001.jpg) ហើយស្ថិតក្នុងថតរូបថត។ " +
                  "**Gallery** បង្ហាញថាអ្នកណាគ្មានរូបថត។"));
            Problem(w, T("A photo is sideways, tilted, too dark or blurry", "រូបថតផ្អៀង ទៀង ងងឹតពេក ឬព្រិល"),
                T("Select the student and open **Card → Edit Photo…** (Ctrl+R): rotate or straighten it, try **Auto Fix** or the " +
                  "Brightness and Sharpen sliders, then **Save Photo**. **Restore Original** brings the first photo back.",
                  "ជ្រើសនិស្សិត ហើយបើក **កាត → Edit Photo…** (Ctrl+R)៖ បង្វិល ឬតម្រង់វា សាក **កែស្វ័យប្រវត្តិ** ឬរបារ " +
                  "ពន្លឺ និងភាពច្បាស់ រួចចុច **រក្សាទុករូបថត**។ **ស្ដាររូបដើម** យករូបថតដំបូងមកវិញ។"));
            Problem(w, T("Khmer text looks wrong or uses another font", "អក្សរខ្មែរមើលទៅខុស ឬប្រើពុម្ពអក្សរផ្សេង"),
                T("A card font is missing. Card Studio installs missing card fonts from **Assets\\Fonts** by itself when it starts. " +
                  "If one is still missing, check **System info**, install it from Assets\\Fonts for all users, then restart the app.",
                  "ខ្វះពុម្ពអក្សរកាត។ Card Studio ដំឡើងពុម្ពអក្សរកាតដែលខ្វះដោយស្វ័យប្រវត្តិពីថត **Assets\\Fonts** ពេលបើកកម្មវិធី។ " +
                  "បើនៅតែខ្វះ ពិនិត្យ **ព័ត៌មានប្រព័ន្ធ** ដំឡើងពុម្ពអក្សរពីថត Assets\\Fonts សម្រាប់អ្នកប្រើទាំងអស់ រួចបើកកម្មវិធីឡើងវិញ។"));
            Problem(w, T("“Missing in …\\Assets: …” in the status line", "“Missing in …\\Assets: …” នៅបន្ទាត់ស្ថានភាព"),
                T("Card images are missing next to the app. Reinstall Card Studio or copy the files back into the Assets folder.",
                  "រូបភាពកាតបាត់ពីថតកម្មវិធី។ ដំឡើង Card Studio ឡើងវិញ ឬចម្លងឯកសារត្រលប់ទៅថត Assets វិញ។"));
            Problem(w, "“RFID card … is already saved for student …”",
                T("That card belongs to another student. Check that you tapped the right card for the selected student.",
                  "កាតនោះជារបស់និស្សិតផ្សេង។ ពិនិត្យថាអ្នកបានប៉ះកាតត្រឹមត្រូវសម្រាប់និស្សិតដែលបានជ្រើស។"));
            Problem(w, "“The print history could not be saved”",
                T("The cards were printed, but the history file could not be written (disk full or no permission). " +
                  "Check the app data folder.",
                  "កាតបានបោះពុម្ពរួចហើយ ប៉ុន្តែមិនអាចសរសេរឯកសារប្រវត្តិបានទេ (ទំហំផ្ទុកពេញ ឬគ្មានសិទ្ធិ)។ ពិនិត្យថតទិន្នន័យកម្មវិធី។"));
            Problem(w, T("The students are gone after a restart", "និស្សិតបាត់ក្រោយពេលបើកកម្មវិធីឡើងវិញ"),
                T("Only lists opened from a file come back by themselves. Import from the API, SQL Server or Google Sheets again.",
                  "មានតែបញ្ជីដែលបើកពីឯកសារប៉ុណ្ណោះ ដែលត្រលប់មកវិញដោយស្វ័យប្រវត្តិ។ សូមនាំចូលពី API, SQL Server ឬ Google Sheets ម្តងទៀត។"));

            w.Note(T("Asking for help? Press Ctrl+C on the error message to copy it, and click **Copy System Info** below.",
                     "ត្រូវការជំនួយ? ចុច Ctrl+C លើសារកំហុស ដើម្បីចម្លងវា ហើយចុចប៊ូតុង **ចម្លងព័ត៌មានប្រព័ន្ធ** ខាងក្រោម។"));
        }

        private static void Problem(GuideWriter w, string problem, string fix)
        {
            w.Subheading(problem);
            w.Para(fix);
        }

        private void WriteSystemInfo(GuideWriter w)
        {
            w.Title(T("System info", "ព័ត៌មានប្រព័ន្ធ"));
            w.Lead(T("Live details of this installation. Open it any time with **App → Settings & Help…** → **System Info** in the menu bar (Ctrl+Shift+I). " +
                     "**Copy System Info** puts all of it on the clipboard.",
                     "ព័ត៌មានផ្ទាល់នៃការដំឡើងនេះ។ បើកវាបានគ្រប់ពេលតាម **កម្មវិធី → Settings & Help…** → **System Info** នៅរបារម៉ឺនុយ (Ctrl+Shift+I)។ " +
                     "ប៊ូតុង **ចម្លងព័ត៌មានប្រព័ន្ធ** ចម្លងទាំងអស់ទៅ clipboard។"));

            w.Heading(T("Application", "កម្មវិធី"));
            w.Row(T("Product", "ផលិតផល"), T("Card Studio — ID Card Printer", "Card Studio — កម្មវិធីបោះពុម្ពកាតសម្គាល់ខ្លួន"));
            bool versionWarn;
            string version = VersionText(out versionWarn);
            w.Row(T("Version", "កំណែ"), version, versionWarn);
            w.Row(T("App folder", "ថតកម្មវិធី"), AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                using (Process me = Process.GetCurrentProcess())
                    w.Row(T("Running", "កំពុងដំណើរការ"), T(
                        (Environment.Is64BitProcess ? "64-bit" : "32-bit") + "  ·  since " + AppDate.FormatWithTime(me.StartTime) +
                        "  ·  " + Bytes(me.WorkingSet64) + " memory in use",
                        (Environment.Is64BitProcess ? "64-bit" : "32-bit") + "  ·  តាំងពី " + AppDate.FormatWithTime(me.StartTime) +
                        "  ·  ប្រើអង្គចងចាំ " + Bytes(me.WorkingSet64)));
            }
            catch (Exception) { }

            w.Heading(T("This PC", "កុំព្យូទ័រនេះ"));
            w.Row("Windows", (_windowsName ?? RuntimeInformation.OSDescription.Trim()) +
                             (Environment.Is64BitOperatingSystem ? "  ·  64-bit" : "  ·  32-bit"));
            w.Row(".NET", RuntimeInformation.FrameworkDescription.Trim());
            w.Row(T("Computer / user", "កុំព្យូទ័រ / អ្នកប្រើ"), Environment.MachineName + " / " + Environment.UserName);
            w.Row(T("Processor", "ប្រូសេស្ស័រ (CPU)"), (_cpuName ?? T("Unknown", "មិនស្គាល់")) +
                  "  ·  " + Environment.ProcessorCount + T(" threads", " threads"));
            if (_ramTotal > 0)
            {
                bool lowRam = _ramFree < 1024UL * 1024 * 1024;   // under 1 GB free: large photo sets and the 3D preview get slow
                w.Row(T("Memory (RAM)", "អង្គចងចាំ (RAM)"), T(Bytes(_ramTotal) + " total  ·  " + Bytes(_ramFree) + " free",
                                                             "សរុប " + Bytes(_ramTotal) + "  ·  នៅទំនេរ " + Bytes(_ramFree)),
                      lowRam, lowRam ? T("close other programs", "សូមបិទកម្មវិធីផ្សេងៗ") : null);
            }
            if (_diskFree >= 0)
            {
                bool lowDisk = _diskFree < 1024L * 1024 * 1024;  // under 1 GB: settings, history and video export may fail
                w.Row(T("Free disk space", "ទំហំថាសនៅទំនេរ"), T(Bytes(_diskFree) + " free of " + Bytes(_diskTotal) + " on " + _diskName,
                                                               "នៅទំនេរ " + Bytes(_diskFree) + " ក្នុងចំណោម " + Bytes(_diskTotal) + " លើ " + _diskName),
                      lowDisk, lowDisk ? T("drive of the data folder is almost full", "ថាសនៃថតទិន្នន័យជិតពេញហើយ") : null);
            }
            Screen[] screens = Screen.AllScreens;
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            w.Row(T("Displays", "អេក្រង់"), T(
                screens.Length + (screens.Length == 1 ? " display" : " displays") + "  ·  main " + primary.Width + " × " + primary.Height +
                "  ·  scale " + Math.Round(DeviceDpi * 100 / 96f) + "%",
                screens.Length + " អេក្រង់  ·  អេក្រង់ចម្បង " + primary.Width + " × " + primary.Height +
                "  ·  ទំហំ " + Math.Round(DeviceDpi * 100 / 96f) + "%"));
            CultureInfo culture = CultureInfo.CurrentCulture;
            w.Row(T("Region & format", "តំបន់ និងទម្រង់"), culture.DisplayName + "  ·  " + DateTime.Now.ToString("d", culture) +
                  "  ·  " + TimeZoneInfo.Local.DisplayName);

            w.Heading(T("Appearance & language", "រូបរាង និងភាសា"));
            w.Row(T("App language", "ភាសាកម្មវិធី"), Lang.IsKhmerCode(_settings.UiLanguage) ? T("Khmer", "ខ្មែរ") : T("English", "អង់គ្លេស"));
            w.Row(T("Guide language", "ភាសាការណែនាំ"), _kh ? T("Khmer", "ខ្មែរ") : T("English", "អង់គ្លេស"));
            w.Row(T("Colour theme", "ពណ៌ផ្ទៃ"), _settings.DarkMode ? T("Dark", "ងងឹត") : T("Light", "ភ្លឺ"));
            w.Row(T("Primary colour", "ពណ៌ចម្បង"), AccentPalette.Describe(_settings.AccentColor));
            bool breaks = KhmerBreaks.Available;
            w.Row(T("Khmer line breaks", "ការកាត់បន្ទាត់អក្សរខ្មែរ"), breaks
                ? T("Available", "អាចប្រើបាន")
                : T("Not available — long Khmer text may wrap in the middle of a word",
                    "មិនអាចប្រើបាន — អក្សរខ្មែរវែងៗអាចកាត់បន្ទាត់កណ្តាលពាក្យ"), !breaks);

            w.Heading(T("Updates", "បច្ចុប្បន្នភាព"));
            w.Row(T("Updates from", "បច្ចុប្បន្នភាពពី"), UpdateService.ReleasesPage);
            string available = _settings.AvailableUpdateVersion;
            if (UpdateService.IsNewerThanRunning(available))
                w.Row(T("New version", "កំណែថ្មី"), T(available + " is available — Check for Updates (Ctrl+U)",
                                                       "កំណែ " + available + " អាចដំឡើងបាន — Check for Updates (Ctrl+U)"), true);
            w.Row(T("Check at start-up", "ពិនិត្យពេលបើកកម្មវិធី"), _settings.CheckUpdatesOnStartup
                ? T("On (at most once a day)", "បើក (យ៉ាងច្រើនម្តងក្នុងមួយថ្ងៃ)")
                : T("Off", "បិទ"));
            w.Row(T("Last checked", "ពិនិត្យចុងក្រោយ"), _settings.LastUpdateCheck == DateTime.MinValue
                ? T("Never", "មិនដែល")
                : AppDate.FormatWithTime(_settings.LastUpdateCheck));
            if (!string.IsNullOrEmpty(_settings.SkippedUpdateVersion))
                w.Row(T("Skipped version", "កំណែដែលបានរំលង"), _settings.SkippedUpdateVersion);

            w.Heading(T("License", "អាជ្ញាប័ណ្ណ"));
            LicenseStatus license = LicenseService.Check();
            w.Row(T("Status", "ស្ថានភាព"), license.IsActivated
                ? T("Activated on this PC", "បានធ្វើឱ្យសកម្មលើកុំព្យូទ័រនេះ")
                : license.Describe(), !license.IsActivated);
            if (license.IsActivated)
                w.Row(T("Expires", "ផុតកំណត់"), license.Expires == null
                    ? T("Never", "មិនផុតកំណត់")
                    : LicenseService.FormatDate(license.Expires.Value) + "  ·  " + license.DaysLeftText,
                    license.ExpiresSoon,
                    license.ExpiresSoon ? T("renew it: Settings & Help → License…", "បន្ត៖ Settings & Help → License…") : null);
            w.Row(T("Machine ID", "Machine ID"), LicenseService.MachineId);
            w.Row(T("License file", "ឯកសារអាជ្ញាប័ណ្ណ"), LicenseService.FilePath);

            w.Heading(T("Activity", "សកម្មភាព"));
            if (_studentCount >= 0)
                w.Row(T("Students loaded", "និស្សិតបាននាំចូល"), _studentCount == 0
                    ? T("None — Import Students… (Ctrl+L)", "គ្មាន — Import Students… (Ctrl+L)")
                    : _studentCount.ToString("N0") + (_studentSource.Length == 0 ? "" : T("  ·  from ", "  ·  ពី ") + _studentSource));
            w.Row(T("Cards printed", "កាតបានបោះពុម្ព"), _historyError != null
                ? T("Print history unreadable: ", "មិនអាចអានប្រវត្តិបោះពុម្ព៖ ") + _historyError
                : T(_historyTotal.ToString("N0") + " card sides in total  ·  " + _historyToday.ToString("N0") + " today",
                    "សរុប " + _historyTotal.ToString("N0") + " ផ្នែកកាត  ·  ថ្ងៃនេះ " + _historyToday.ToString("N0")),
                _historyError != null);
            w.Row(T("RFID cards saved", "កាត RFID បានរក្សាទុក"), _rfidError != null
                ? T("RFID file unreadable: ", "មិនអាចអានឯកសារ RFID៖ ") + _rfidError
                : _rfidCount.ToString("N0"),
                _rfidError != null);

            w.Heading(T("Card design", "ការរចនាកាត"));
            CardTemplate template = _settings.CardTemplate;
            w.Row(T("Card template", "គំរូកាត"), CardTemplates.Find(template).Name);
            if (template == CardTemplate.Custom)
                w.Row(T("Custom design", "ការរចនាផ្ទាល់ខ្លួន"), _designName ?? T("Starter layout (no design saved yet)", "ប្លង់ចាប់ផ្តើម (មិនទាន់រក្សាទុកការរចនា)"),
                      _designName == null, _designName == null ? T("open Card Designer… to make one", "បើក Card Designer… ដើម្បីបង្កើត") : null);
            w.Row(T("Saved designs", "ការរចនាបានរក្សាទុក"), _designError != null
                ? T("Card designs unreadable: ", "មិនអាចអានការរចនាកាត៖ ") + _designError
                : _designCount.ToString("N0"), _designError != null);
            w.Row(T("Card on tray", "កាតលើថាស"), DescribeOrientation(_settings.CardOrientation));
            w.Row(T("Per tray load", "ក្នុងមួយដងដាក់ថាស"), DescribeSlotMode(_settings.SlotMode));
            if (_settings.RotateFront180 || _settings.RotateBack180)
                w.Row(T("Rotate 180°", "បង្វិល 180°"),
                    _settings.RotateFront180 && _settings.RotateBack180 ? T("Front and back", "មុខ និងក្រោយ")
                    : _settings.RotateFront180 ? T("Front", "មុខ") : T("Back", "ក្រោយ"));

            w.Heading(T("Student & photo sources", "ប្រភពនិស្សិត និងរូបថត"));
            int sources = 0;
            if (!string.IsNullOrEmpty(_settings.LastCsvPath))
            {
                sources++;
                bool csvFound = File.Exists(_settings.LastCsvPath);
                w.Row(T("Last CSV / Excel file", "ឯកសារ CSV / Excel ចុងក្រោយ"), _settings.LastCsvPath, !csvFound,
                      csvFound ? null : T("not found", "រកមិនឃើញ"));
            }
            if (!string.IsNullOrEmpty(_settings.CsvFolder))
            {
                sources++;
                bool csvDir = Directory.Exists(_settings.CsvFolder);
                w.Row(T("CSV folder", "ថត CSV"), _settings.CsvFolder, !csvDir, csvDir ? null : T("not found", "រកមិនឃើញ"));
            }
            if (!string.IsNullOrEmpty(_settings.ExcelFolder))
            {
                sources++;
                bool excelDir = Directory.Exists(_settings.ExcelFolder);
                w.Row(T("Excel folder", "ថត Excel"), _settings.ExcelFolder, !excelDir, excelDir ? null : T("not found", "រកមិនឃើញ"));
            }
            bool warn;
            if (!string.IsNullOrEmpty(_settings.ApiUrl))
            {
                sources++;
                w.Row(T("Web API", "Web API"), SafeUrl(_settings.ApiUrl));
                string state = SecretState(_settings.ApiTokenProtected, _settings.ApiToken, out warn);
                w.Row(T("API token", "API token"), state, warn);
            }
            if (!string.IsNullOrEmpty(_settings.GoogleSheetUrl))
            {
                sources++;
                w.Row(T("Google Sheet", "Google Sheet"), SafeUrl(_settings.GoogleSheetUrl));
            }
            if (!string.IsNullOrEmpty(_settings.SqlServer))
            {
                sources++;
                w.Row("SQL Server", _settings.SqlServer +
                      (string.IsNullOrEmpty(_settings.SqlDatabase) ? "" : "  ·  " + _settings.SqlDatabase) + "  ·  " +
                      (_settings.SqlWindowsAuth
                          ? T("Windows sign-in", "ចូលដោយ Windows")
                          : T("SQL login ", "SQL login ") + _settings.SqlUser) +
                      (_settings.SqlEncrypt ? T("  ·  encrypted", "  ·  បានអ៊ិនគ្រីប") : ""));
                if (!_settings.SqlWindowsAuth)
                {
                    string state = SecretState(_settings.SqlPasswordProtected, _settings.SqlPassword, out warn);
                    w.Row(T("SQL password", "ពាក្យសម្ងាត់ SQL"), state, warn);
                }
            }
            bool hasPhotos = !string.IsNullOrEmpty(_settings.PhotoFolder);
            bool photosFound = hasPhotos && Directory.Exists(_settings.PhotoFolder);
            w.Row(T("Photo folder", "ថតរូបថត"), hasPhotos ? _settings.PhotoFolder : T("(not set)", "(មិនទាន់កំណត់)"), !photosFound,
                hasPhotos && !photosFound ? T("not found", "រកមិនឃើញ") : null);
            if (!string.IsNullOrEmpty(_settings.DriveFolderUrl))
            {
                string state = SecretState(_settings.DriveApiKeyProtected, _settings.DriveApiKey, out warn);
                w.Row(T("Google Drive photos", "រូបថត Google Drive"), SafeUrl(_settings.DriveFolderUrl) + T("  ·  API key ", "  ·  API key ") + state, warn);
            }
            if (!string.IsNullOrEmpty(_settings.OneDriveFolder))
            {
                bool signedIn = !string.IsNullOrEmpty(_settings.OneDriveRefreshTokenProtected);
                w.Row(T("OneDrive photos", "រូបថត OneDrive"), SafeUrl(_settings.OneDriveFolder) + "  ·  " + (signedIn
                    ? T("signed in", "បានចូល") + (string.IsNullOrEmpty(_settings.OneDriveAccount) ? "" : " " + _settings.OneDriveAccount)
                    : T("not signed in", "មិនទាន់ចូល")));
            }
            if (sources == 0)
                w.Row(T("Student data", "ទិន្នន័យនិស្សិត"), T("No source set up yet — Import Students… (Ctrl+L)",
                                                               "មិនទាន់កំណត់ប្រភព — Import Students… (Ctrl+L)"));

            w.Heading(T("Data files", "ឯកសារទិន្នន័យ"));
            w.Row(T("Settings", "ការកំណត់"), AppSettings.FilePath, !File.Exists(AppSettings.FilePath),
                T("not saved yet", "មិនទាន់រក្សាទុក"));
            if (File.Exists(AppSettings.BackupFilePath))
                w.Row(T("Settings backup", "ការបម្រុងទុកការកំណត់"), AppSettings.BackupFilePath + "  ·  " +
                      AppDate.FormatWithTime(File.GetLastWriteTime(AppSettings.BackupFilePath)));
            w.Row(T("Print history", "ប្រវត្តិបោះពុម្ព"), PrintHistory.FilePath, !File.Exists(PrintHistory.FilePath),
                T("nothing printed yet", "មិនទាន់បោះពុម្ពអ្វីទេ"));
            string rfid = RfidCardWriter.FilePath(_settings);
            w.Row(T("RFID file", "ឯកសារ RFID"), rfid, !File.Exists(rfid), T("no card saved yet", "មិនទាន់មានកាតរក្សាទុក"));
            w.Row(T("Card designs", "ការរចនាកាត"), CustomCardStore.Folder);

            w.Heading(T("Printing", "ការបោះពុម្ព"));
            string printer = _settings.PrinterName;
            bool hasPrinter = !string.IsNullOrEmpty(printer);
            string[] printers;
            try { printers = PrinterSettings.InstalledPrinters.Cast<string>().ToArray(); }
            catch (Exception) { printers = new string[0]; }   // print spooler stopped
            bool installed = hasPrinter && printers.Any(p => string.Equals(p, printer, StringComparison.OrdinalIgnoreCase));
            w.Row(T("Card printer", "ម៉ាស៊ីនបោះពុម្ពកាត"), hasPrinter ? printer : T("(none selected)", "(មិនទាន់ជ្រើសរើស)"),
                !hasPrinter || !installed,
                hasPrinter && !installed ? T("not installed on this PC", "មិនបានដំឡើងលើកុំព្យូទ័រនេះ") : null);
            w.Row(T("Driver settings", "ការកំណត់ driver"), string.IsNullOrEmpty(_settings.DevModeBase64)
                ? T("Driver defaults (Driver Setup… not used yet)", "លំនាំដើមរបស់ driver (មិនទាន់ប្រើ Driver Setup…)")
                : T("Saved from Driver Setup…", "បានរក្សាទុកពី Driver Setup…"));
            int cardPrinters = printers.Count(_settings.IsCardPrinter);
            w.Row(T("Printers on this PC", "ម៉ាស៊ីនបោះពុម្ពលើកុំព្យូទ័រនេះ"), T(
                printers.Length + " installed  ·  " + cardPrinters + " card " + (cardPrinters == 1 ? "printer" : "printers"),
                "បានដំឡើង " + printers.Length + "  ·  ម៉ាស៊ីនបោះពុម្ពកាត " + cardPrinters),
                printers.Length == 0, printers.Length == 0 ? T("is the Print Spooler service running?", "តើសេវា Print Spooler កំពុងដំណើរការទេ?") : null);

            w.Heading(T("Card images", "រូបភាពកាត"));
            string[] missing = AssetStore.MissingFiles();
            w.Row(T("Assets folder", "ថត Assets"), AssetStore.Folder);
            w.Row(T("Status", "ស្ថានភាព"), missing.Length == 0
                ? T("All " + AssetStore.RequiredFiles.Length + " images found", "រកឃើញរូបភាពទាំង " + AssetStore.RequiredFiles.Length)
                : T("Missing: ", "ខ្វះ៖ ") + string.Join(", ", missing), missing.Length > 0);

            w.Heading(T("Card fonts", "ពុម្ពអក្សរកាត"));
            foreach (string family in CardFonts.Required)
            {
                bool ok = CardFonts.IsInstalled(family);
                w.Row(family, ok ? T("Installed", "បានដំឡើង") : T("Missing — a fallback font is used", "ខ្វះ — ប្រើពុម្ពអក្សរជំនួស"), !ok);
            }
            bool fontFiles = Directory.Exists(FontInstaller.FontsFolder);
            w.Row(T("Font files", "ឯកសារពុម្ពអក្សរ"), FontInstaller.FontsFolder, !fontFiles,
                  fontFiles ? null : T("not found — missing fonts cannot be installed", "រកមិនឃើញ — មិនអាចដំឡើងពុម្ពអក្សរដែលខ្វះបានទេ"));
        }

        private string DescribeOrientation(CardOrientation o)
        {
            switch (o)
            {
                case CardOrientation.Horizontal: return T("Horizontal", "ផ្តេក");
                case CardOrientation.VerticalLeft: return T("Vertical (turn left 90°)", "បញ្ឈរ (បង្វិលឆ្វេង 90°)");
                default: return T("Vertical (turn right 90°)", "បញ្ឈរ (បង្វិលស្តាំ 90°)");
            }
        }

        private string DescribeSlotMode(SlotMode mode)
        {
            switch (mode)
            {
                case SlotMode.One: return T("1 — always slot 1 only", "1 — តែរន្ធទី 1 ជានិច្ច");
                case SlotMode.Two: return T("2 — always slot 1 + slot 2", "2 — រន្ធទី 1 + រន្ធទី 2 ជានិច្ច");
                case SlotMode.Three: return T("3 — always slots 1 to 3", "3 — រន្ធទី 1 ដល់ទី 3 ជានិច្ច");
                case SlotMode.Four: return T("4 — always slots 1 to 4", "4 — រន្ធទី 1 ដល់ទី 4 ជានិច្ច");
                default: return T("Auto — up to 4 cards per load, one per slot that is set up",
                                  "ស្វ័យប្រវត្តិ — រហូតដល់ 4 កាតក្នុងមួយដង មួយក្នុងរន្ធនីមួយៗដែលបានរៀបចំ");
            }
        }

        // ===================== Win32 =====================
        private const int WM_SETREDRAW = 0x000B;
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessage")]
        private static extern IntPtr SendMessageText(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static void SetCueBanner(TextBox box, string text)
        {
            SendMessageText(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
        }
    }

    /// <summary>
    /// <see cref="RichTextBox"/> on the RichEdit 4.1 control (msftedit.dll, part of Windows since XP SP1) instead of the
    /// old RichEdit 2.0 that WinForms uses: RichEdit 2.0 cannot shape Khmer (split words, misplaced subscript consonants).
    /// Falls back to the normal control if msftedit.dll cannot be loaded.
    /// </summary>
    internal class ModernRichTextBox : RichTextBox
    {
        private static bool _tried, _available;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string fileName);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (!_tried)
                {
                    _tried = true;
                    try { _available = LoadLibrary("msftedit.dll") != IntPtr.Zero; }
                    catch (Exception) { _available = false; }
                }
                if (_available) cp.ClassName = "RICHEDIT50W";
                return cp;
            }
        }
    }

    /// <summary>
    /// Writes one guide topic, either formatted into a <see cref="RichTextBox"/> or, when the box is null, as plain text
    /// (for searching and copying). Text between ** and ** is bold. Khmer pages use the Khmer card fonts
    /// (Khmer OS Siemreap for text, Khmer OS Muol Light for titles), with the usual fallbacks when they are missing.
    /// </summary>
    internal sealed class GuideWriter
    {
        /// <summary>The fonts of one language.</summary>
        private sealed class FontSet
        {
            public Font Title, Lead, Heading, Sub, Body, Bold, Key, Mono, Gap, TinyGap;
        }

        private static FontSet _english, _khmer;

        private static FontSet English
        {
            get
            {
                return _english ?? (_english = new FontSet
                {
                    Title = new Font("Segoe UI Semibold", 17f),
                    Lead = new Font("Segoe UI", 10.5f),
                    Heading = new Font("Segoe UI Semibold", 12.5f),
                    Sub = new Font("Segoe UI Semibold", 10.5f),
                    Body = new Font("Segoe UI", 10f),
                    Bold = new Font("Segoe UI Semibold", 10f),
                    Key = new Font("Segoe UI Semibold", 9.75f),
                    Mono = new Font("Consolas", 9.75f),
                    Gap = new Font("Segoe UI", 5f),
                    TinyGap = new Font("Segoe UI", 2f)
                });
            }
        }

        private static FontSet Khmer
        {
            get
            {
                if (_khmer != null) return _khmer;
                string text = CardFonts.KhmerSiemreap, title = CardFonts.MuolLight;
                return _khmer = new FontSet
                {
                    Title = new Font(title, 14f),
                    Lead = new Font(text, 10.5f),
                    Heading = new Font(title, 11f),
                    Sub = new Font(text, 10.5f, FontStyle.Bold),
                    Body = new Font(text, 10f),
                    Bold = new Font(text, 10f, FontStyle.Bold),
                    Key = new Font(text, 9.75f, FontStyle.Bold),
                    Mono = new Font("Consolas", 9.75f),
                    Gap = new Font("Segoe UI", 4f),
                    TinyGap = new Font("Segoe UI", 1.5f)
                };
            }
        }

        private readonly RichTextBox _box;
        private readonly float _scale;
        private readonly FontSet _f;
        private readonly StringBuilder _plain = new StringBuilder();
        private readonly bool _uiNames;   // Khmer guide in the Khmer app: buttons and pages named as the app shows them
        private bool _started;

        public GuideWriter(RichTextBox box, float scale, bool khmer)
        {
            _box = box;
            _scale = scale;
            _f = khmer ? Khmer : English;
            _uiNames = khmer && Lang.Khmer;
        }

        /// <summary>
        /// Khmer guide in the Khmer app (<see cref="Lang.Khmer"/>): **Print Selected** becomes **បោះពុម្ពដែលបានជ្រើស**, the label
        /// the app shows; each step of a path ("Print setup → Printer") is translated on its own. In the English app the Khmer
        /// guide keeps the English names, which are then the ones on screen.
        /// </summary>
        private string UiNames(string text)
        {
            if (!_uiNames || string.IsNullOrEmpty(text) || text.IndexOf("**", StringComparison.Ordinal) < 0) return text;
            string[] parts = text.Split(new[] { "**" }, StringSplitOptions.None);
            for (int i = 1; i < parts.Length; i += 2)
                parts[i] = string.Join(" → ", parts[i].Split(new[] { " → " }, StringSplitOptions.None).Select(Lang.Translate));
            return string.Join("**", parts);
        }

        public string PlainText { get { return _plain.ToString(); } }

        private int Px(int value) { return (int)Math.Round(value * _scale); }

        // ---------- Blocks ----------
        public void Title(string text)
        {
            Line(text, _f.Title, Theme.TextMain, 0, 0);
            Gap();
        }

        public void Lead(string text)
        {
            Rich(text, _f.Lead, _f.Lead, Theme.TextSoft, 0, 0, null);
            Gap();
        }

        public void Heading(string text)
        {
            if (_started) Gap();
            Line(text, _f.Heading, Theme.Accent, 0, 0);
            Gap();
        }

        public void Subheading(string text)
        {
            Gap();
            Line(text, _f.Sub, Theme.TextMain, 0, 0);
        }

        public void Para(string text)
        {
            Rich(text, _f.Body, _f.Bold, Theme.TextMain, 0, 0, null);
            Gap();
        }

        public void Bullet(string text)
        {
            Rich(text, _f.Body, _f.Bold, Theme.TextMain, Px(6), Px(18), "•\t");
            Gap();
        }

        public void Step(int number, string text)
        {
            Rich(text, _f.Body, _f.Bold, Theme.TextMain, Px(6), Px(26), number + ".\t");
            Gap();
        }

        /// <summary>Two columns: a key / name in bold on the left, its description on the right.</summary>
        public void Key(string key, string description)
        {
            Columns(key, _f.Key, Theme.Accent, description, Theme.TextMain, Px(160));
        }

        /// <summary>Two columns: setting name (muted) and value; a warning value is orange with an optional note.</summary>
        public void Row(string name, string value, bool warn = false, string note = null)
        {
            string shown = string.IsNullOrEmpty(value) ? "–" : value;
            if (warn && !string.IsNullOrEmpty(note)) shown += "   (" + note + ")";
            Columns(name, _f.Body, Theme.TextSoft, shown, warn ? Theme.Warning : Theme.TextMain, Px(170));
        }

        /// <summary>A file path or other literal text, in a monospaced font.</summary>
        public void Mono(string path)
        {
            Line(path, _f.Mono, Theme.TextMain, Px(6), 0);
            Gap();
        }

        public void Note(string text)
        {
            Gap();
            Rich(text, _f.Body, _f.Bold, Theme.Warning, Px(6), Px(22), "!\t");
        }

        /// <summary>A block of monospaced lines (code, command lines) kept together, with one gap after the block.</summary>
        public void Code(IEnumerable<string> lines)
        {
            foreach (string line in lines) Line(line.Length == 0 ? " " : line, _f.Mono, Theme.TextSoft, Px(12), 0);
            Gap();
        }

        /// <summary>Normal space between blocks, e.g. after a run of <see cref="Key"/> rows or a <see cref="Note"/>.</summary>
        public void Space()
        {
            Gap();
        }

        /// <summary>A horizontal divider line (Markdown "---").</summary>
        public void Rule()
        {
            Gap();
            Line(new string('─', 40), _f.Body, Theme.Border, 0, 0);
            Gap();
        }

        // ---------- Plumbing ----------
        private void Columns(string left, Font leftFont, Color leftColor, string right, Color rightColor, int column)
        {
            right = UiNames(right);
            _started = true;
            _plain.Append(left).Append(": ").AppendLine(StripBold(right));
            if (_box == null) return;

            int indent = Px(6);
            Paragraph(indent, column - indent, new[] { column });
            Append(left + "\t", leftFont, leftColor);
            AppendRich(right, _f.Body, _f.Bold, rightColor);
            Append("\n", _f.Body, rightColor);
            Gap(true);
        }

        private void Line(string text, Font font, Color color, int indent, int hanging)
        {
            _started = true;
            _plain.AppendLine(text);
            if (_box == null) return;
            Paragraph(indent, hanging, null);
            Append(text + "\n", font, color);
        }

        /// <summary>A paragraph with **bold** runs; <paramref name="marker"/> (bullet / number + tab) hangs in the margin.</summary>
        private void Rich(string text, Font body, Font bold, Color color, int indent, int hanging, string marker)
        {
            text = UiNames(text);
            _started = true;
            _plain.Append(marker == null ? "" : marker.Replace("\t", " ")).AppendLine(StripBold(text));
            if (_box == null) return;

            Paragraph(indent, hanging, hanging > 0 ? new[] { indent + hanging } : null);
            if (marker != null) Append(marker, bold, marker == "•\t" ? Theme.Accent : color);
            AppendRich(text, body, bold, color);
            Append("\n", body, color);
        }

        private void AppendRich(string text, Font body, Font bold, Color color)
        {
            string[] parts = text.Split(new[] { "**" }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length > 0) Append(parts[i], i % 2 == 1 ? bold : body, color);
        }

        /// <summary>Small vertical space between blocks.</summary>
        private void Gap(bool tiny = false)
        {
            if (_box == null) return;
            Paragraph(0, 0, null);
            Append("\n", tiny ? _f.TinyGap : _f.Gap, Theme.TextMain);
        }

        private void Paragraph(int indent, int hanging, int[] tabs)
        {
            _box.SelectionStart = _box.TextLength;
            _box.SelectionLength = 0;
            _box.SelectionIndent = indent;
            _box.SelectionHangingIndent = hanging;
            _box.SelectionTabs = tabs ?? new int[0];
        }

        private void Append(string text, Font font, Color color)
        {
            _box.SelectionStart = _box.TextLength;
            _box.SelectionLength = 0;
            _box.SelectionFont = font;
            _box.SelectionColor = color;
            _box.SelectedText = text;
        }

        private static string StripBold(string text)
        {
            return (text ?? "").Replace("**", "");
        }
    }
}
