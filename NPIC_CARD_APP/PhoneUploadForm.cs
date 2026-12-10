using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Scan &amp; Send Photo" (top bar): a QR code that any phone camera can scan. It opens a web page served by
    /// <see cref="MobileLinkServer"/> where the person takes or chooses a photo and sends it to the PC, for the student
    /// selected in the main window or any other one picked on the phone. No phone app is needed. The QR code carries an
    /// upload-only code that stops working when this window closes. Photos that arrive show here straight away.
    /// <para>Wi-Fi: the QR code holds this PC's local address (phone on the same Wi-Fi). Internet: it holds an https
    /// address from ngrok (<see cref="NgrokTunnel"/>), for a phone on 4G / 5G or any other network.</para>
    /// </summary>
    public class PhoneUploadForm : ModalForm
    {
        private readonly MobileLinkServer _server;
        private readonly string _uploadToken;
        private readonly Student _student;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;
        private readonly NgrokTunnel _tunnel = new NgrokTunnel();
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();

        private readonly PillTabs _mode;
        private readonly PictureBox _qr, _photo;
        private readonly ComboBox _cmbHost;
        private readonly FlowLayoutPanel _retryRow;
        private readonly Label _lblQrHint, _lblStatus;
        private readonly List<string> _hosts;
        private int _received;
        private int _openRun;   // the latest internet start, so an older one that ends late changes nothing

        /// <param name="uploadToken">The upload-only code from <see cref="MobileLinkServer.BeginPhotoUpload"/>.</param>
        /// <param name="student">The student the phone page opens with, or null to pick one on the phone.</param>
        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk (the main window's settings object).</param>
        public PhoneUploadForm(MobileLinkServer server, string uploadToken, Student student, AppSettings settings, Action saveSettings)
        {
            _server = server;
            _uploadToken = uploadToken;
            _student = student;
            _settings = settings;
            _saveSettings = saveSettings;

            Text = "Scan & Send Photo";
            Subtitle = "Scan the QR code with a phone camera, take or choose a photo, and it arrives on this PC";
            Glyph = Theme.IcoQrCode;
            Resizable = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(880, work.Width), Math.Min(640, work.Height));
            MinimumSize = new Size(Math.Min(740, work.Width), Math.Min(580, work.Height));

            // ---- Left: Wi-Fi / Internet, the QR code and the address it points to ----
            var left = new Panel { Dock = DockStyle.Left, Width = 330, BackColor = Theme.Surface, Padding = new Padding(22, 14, 10, 12) };
            _mode = new PillTabs("Wi-Fi", "Internet") { Margin = new Padding(0) };
            var track = new RoundTrack { Margin = new Padding(0) };
            track.Controls.Add(_mode);
            var modeRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 8)
            };
            modeRow.Controls.Add(track);
            _qr = new PictureBox { Dock = DockStyle.Top, Height = 270, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Surface };
            _hosts = MobileLinkServer.LocalAddresses();
            _cmbHost = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string h in _hosts) _cmbHost.Items.Add(h + ":" + server.Port);
            _lblQrHint = new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.TextSoft, Padding = new Padding(0, 10, 0, 0), UseMnemonic = false
            };
            _retryRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Visible = false,
                Padding = new Padding(0, 6, 0, 0)
            };
            _retryRow.Controls.Add(ModalUi.Button("Try Again", PillKind.Secondary, (s, e) => { _tunnel.Stop(); OpenTunnel(); }));
            left.Controls.Add(_lblQrHint);
            left.Controls.Add(_retryRow);
            left.Controls.Add(_cmbHost);
            left.Controls.Add(_qr);
            left.Controls.Add(modeRow);

            // ---- Right: who the photo is for, the steps, what arrived ----
            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface, Padding = new Padding(10, 18, 22, 12)
            };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            AddRow(right, Caption("Photo for"));
            AddRow(right, new Label
            {
                Text = student == null ? Lang.T("Any student: choose the student on the phone")
                                       : student.StudentId + " — " + (string.IsNullOrEmpty(student.NameEn) ? student.NameKh : student.NameEn) +
                                         (string.IsNullOrEmpty(student.NameKh) || string.IsNullOrEmpty(student.NameEn) ? "" : "  ·  " + student.NameKh),
                AutoSize = true, ForeColor = Theme.TextMain, Font = new Font(Font, FontStyle.Bold), UseMnemonic = false,
                MaximumSize = new Size(460, 0), Margin = new Padding(0, 2, 0, 2)
            });
            if (student != null)
                AddRow(right, new Label
                {
                    Text = "The phone can still change to another student.", AutoSize = true, ForeColor = Theme.TextSoft,
                    Margin = new Padding(0, 0, 0, 6)
                });

            AddRow(right, Caption("How to"));
            AddRow(right, new Label
            {
                Text = Lang.T("1. Wi-Fi: connect the phone to the same Wi-Fi as this PC. Internet: any network works.") + "\n" +
                       Lang.T("2. Open the phone camera, point it at the QR code and open the link.") + "\n" +
                       Lang.T("3. Take or choose a photo, then tap Send to PC."),
                AutoSize = true, ForeColor = Theme.TextMain, MaximumSize = new Size(460, 0), Margin = new Padding(0, 2, 0, 6)
            });

            AddRow(right, Caption("Received"));
            _lblStatus = new Label
            {
                Text = Lang.T("Waiting for a photo from the phone…"), AutoSize = true, ForeColor = Theme.TextSoft, UseMnemonic = false,
                MaximumSize = new Size(460, 0), Margin = new Padding(0, 2, 0, 6)
            };
            AddRow(right, _lblStatus);
            _photo = new PictureBox
            {
                Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Surface, Margin = new Padding(0, 4, 0, 0)
            };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            right.Controls.Add(_photo, 0, right.RowCount++);

            // ---- Footer ----
            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(btnClose);
            footer.Controls.Add(ModalUi.Button("ngrok Settings…", PillKind.Secondary, (s, e) => EditNgrok()));
            footer.Controls.Add(ModalUi.Button("Allow in Firewall", PillKind.Secondary,
                (s, e) => MobileLinkForm.AllowInFirewall(this, _server.Port)));
            footer.Controls.Add(ModalUi.Button("Copy Link", PillKind.Ghost, (s, e) => CopyLink()));

            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(footer);
            CancelButton = btnClose;

            if (_hosts.Count > 0) _cmbHost.SelectedIndex = 0;
            _cmbHost.SelectedIndexChanged += (s, e) => ShowQr();
            _mode.SelectedIndex = settings.PhotoUploadInternet ? 1 : 0;
            _mode.SelectedIndexChanged += (s, e) =>
            {
                _settings.PhotoUploadInternet = Internet;
                _saveSettings();
                ShowMode();
            };
            _server.PhotoSaved += OnPhotoSaved;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ShowMode();   // after the window is up: starting ngrok takes a few seconds
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _server.PhotoSaved -= OnPhotoSaved;
            _closing.Cancel();
            _tunnel.Dispose();   // stops ngrok when this window started it
            Replace(_qr, null);
            Replace(_photo, null);
            base.OnFormClosed(e);
        }

        private bool Internet { get { return _mode.SelectedIndex == 1; } }

        // ===================== QR code =====================

        private void ShowMode()
        {
            _cmbHost.Visible = !Internet && _hosts.Count > 1;   // several networks (Wi-Fi + cable, VPN…): pick the phone's one
            _retryRow.Visible = false;
            if (Internet && _tunnel.PublicUrl == null) OpenTunnel();
            else ShowQr();
        }

        private async void OpenTunnel()
        {
            int run = ++_openRun;
            _retryRow.Visible = false;
            Replace(_qr, null);
            _lblQrHint.Text = Lang.T("Starting ngrok for an internet address…");
            _lblQrHint.ForeColor = Theme.TextSoft;
            string problem = null;
            try
            {
                string exe = NgrokTunnel.FindExe(_settings.NgrokPath);
                await _tunnel.OpenAsync(exe, _server.Port, _settings.NgrokDomain, _closing.Token);
            }
            catch (NgrokException ex) { problem = ex.Message; }
            catch (OperationCanceledException) { return; }   // the window closed
            if (IsDisposed || run != _openRun || !Internet) return;
            if (problem == null)
            {
                ShowQr();
                return;
            }
            _lblQrHint.Text = Lang.T(problem);
            _lblQrHint.ForeColor = Theme.Warning;
            _retryRow.Visible = true;
        }

        /// <summary>Address the phone opens in the chosen mode; null when there is none (no network, ngrok not open).</summary>
        private string Url()
        {
            string id = _student == null ? null : _student.StudentId;
            if (Internet)
                return _tunnel.PublicUrl == null ? null
                    : MobileLinkServer.PhotoUploadUrl(_tunnel.PublicUrl, _uploadToken, id, Lang.Khmer, true);
            if (_hosts.Count == 0) return null;
            string host = _hosts[Math.Max(0, _cmbHost.SelectedIndex)];
            return MobileLinkServer.PhotoUploadUrl(host, _server.Port, _uploadToken, id, Lang.Khmer);
        }

        private void ShowQr()
        {
            string url = Url();
            if (url == null)
            {
                Replace(_qr, null);
                if (!Internet)
                {
                    _lblQrHint.Text = Lang.T("No network found. Connect this PC to Wi-Fi or a network cable.");
                    _lblQrHint.ForeColor = Theme.Warning;
                }
                return;
            }
            Replace(_qr, MobileLinkForm.DrawQr(url));
            string security = Lang.T("Anyone who scans this code can change student photos until this window is closed. Show it only to staff.");
            if (Internet)
                _lblQrHint.Text = Lang.T("Works from any network (4G / 5G or another Wi-Fi) through ngrok:") + "\n" +
                                  new Uri(_tunnel.PublicUrl).Host + "\n\n" +
                                  Lang.T("The first time, the phone may show an ngrok warning page: tap Visit Site.") + "\n\n" + security;
            else
                _lblQrHint.Text = Lang.T("Works with the normal phone camera, no app needed. The phone must be on the same Wi-Fi as this PC.") +
                                  "\n\n" + security + "\n\n" + Lang.T("The phone cannot open the page? Press Allow in Firewall.");
            _lblQrHint.ForeColor = Theme.TextSoft;
        }

        private void EditNgrok()
        {
            using (var form = new NgrokSettingsForm(_settings, _saveSettings))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
            }
            _tunnel.Stop();   // a new domain or ngrok.exe: open the tunnel again with it
            if (Internet) OpenTunnel();
        }

        private void CopyLink()
        {
            string url = Url();
            if (url == null) return;
            try
            {
                Clipboard.SetText(url);
                AppDialog.Show(this, "The link is copied. Send it to the phone (e.g. in a chat) if the camera cannot scan the QR code. " +
                                     "It works only while this window is open.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (System.Runtime.InteropServices.ExternalException) { }
        }

        // ===================== Photos that arrive (server thread) =====================
        private void OnPhotoSaved(Student s, string path, string device)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => ShowReceived(s, path, device))); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        private void ShowReceived(Student s, string path, string device)
        {
            if (IsDisposed) return;
            _received++;
            string who = s.StudentId + " — " + (string.IsNullOrEmpty(s.NameEn) ? s.NameKh : s.NameEn);
            _lblStatus.Text = "✓ " + Lang.F("Photo saved for {0} at {1}", who, DateTime.Now.ToString("HH:mm:ss")) +
                              (string.IsNullOrEmpty(device) ? "" : "  (" + device + ")") +
                              (_received > 1 ? "\n" + Lang.F("{0} photos received while this window is open.", _received) : "");
            _lblStatus.ForeColor = Theme.Success;
            Replace(_photo, LoadUnlocked(path));
        }

        /// <summary>A copy of the picture, so the file stays free to be edited or replaced; null when it cannot be read.</summary>
        private static Image LoadUnlocked(string path)
        {
            try
            {
                using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                using (Image img = Image.FromStream(ms))
                    return new Bitmap(img);
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // ===================== Helpers =====================
        private static void Replace(PictureBox box, Image image)
        {
            Image old = box.Image;
            box.Image = image;
            if (old != null) old.Dispose();
        }

        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 8, 0, 0) };
        }

        private static void AddRow(TableLayoutPanel table, Control c)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(c, 0, table.RowCount++);
        }
    }
}
