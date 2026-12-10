using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Scan &amp; Send Photo" (top bar): a window that stays open beside the main window and shows a QR code for the
    /// student selected there; selecting another student changes the QR code (<see cref="SetStudent"/>). Any phone camera
    /// can scan it: it opens a web page served by <see cref="MobileLinkServer"/> where the student takes or chooses a photo
    /// and sends it to the PC. No phone app is needed. Each QR code carries an upload-only code for its own student only,
    /// and every code stops working when this window closes. Photos that arrive show here straight away.
    /// The QR code holds this PC's local address: the phone must be on the same Wi-Fi.
    /// </summary>
    public class PhoneUploadForm : ModalForm
    {
        private readonly MobileLinkServer _server;
        private Student _student;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;
        private readonly CheckBox _chkClothes;
        private readonly Label _lblClothes;
        private bool _loadingClothes;

        private readonly PictureBox _qr, _photo;
        private readonly ComboBox _cmbHost;
        private readonly Label _lblQrHint, _lblStatus, _lblWho;
        private readonly List<string> _hosts;
        private int _received;

        /// <param name="student">The student selected in the main window, or null.</param>
        /// <param name="settings">The main window's settings: the clothes put on new photos (<see cref="PhotoDresser.TryAutoDress"/>).</param>
        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk.</param>
        /// <param name="chooseClothes">Opens Add Clothes to Photos, where the clothes picture is chosen.</param>
        public PhoneUploadForm(MobileLinkServer server, Student student, AppSettings settings, Action saveSettings, Action chooseClothes)
        {
            _server = server;
            _student = student;
            _settings = settings;
            _saveSettings = saveSettings;

            Text = "Scan & Send Photo";
            Subtitle = "Select a student in the list, then the student scans the QR code to send their photo";
            Glyph = Theme.IcoQrCode;
            Resizable = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(880, work.Width), Math.Min(640, work.Height));
            MinimumSize = new Size(Math.Min(740, work.Width), Math.Min(580, work.Height));

            // ---- Left: the QR code and the address it points to ----
            var left = new Panel { Dock = DockStyle.Left, Width = 330, BackColor = Theme.Surface, Padding = new Padding(22, 14, 10, 12) };
            _qr = new PictureBox { Dock = DockStyle.Top, Height = 270, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Surface };
            _hosts = MobileLinkServer.LocalAddresses();
            _cmbHost = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string h in _hosts) _cmbHost.Items.Add(h + ":" + server.Port);
            _lblQrHint = new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.TextSoft, Padding = new Padding(0, 10, 0, 0), UseMnemonic = false
            };
            left.Controls.Add(_lblQrHint);
            left.Controls.Add(_cmbHost);
            left.Controls.Add(_qr);

            // ---- Right: who the photo is for, the steps, what arrived ----
            var right = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface, Padding = new Padding(10, 18, 22, 12)
            };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            AddRow(right, Caption("Photo for"));
            _lblWho = new Label
            {
                AutoSize = true, ForeColor = Theme.TextMain, Font = new Font(Font, FontStyle.Bold), UseMnemonic = false,
                MaximumSize = new Size(460, 0), Margin = new Padding(0, 2, 0, 2)
            };
            AddRow(right, _lblWho);
            AddRow(right, new Label
            {
                Text = "Select another student in the main window: the QR code changes to that student.", AutoSize = true,
                ForeColor = Theme.TextSoft, MaximumSize = new Size(460, 0), Margin = new Padding(0, 0, 0, 6)
            });

            // The jacket / uniform put on each photo that arrives (the same choice as on Add Clothes to Photos).
            AddRow(right, Caption("Clothes"));
            var clothesRow = new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 2, 0, 0)
            };
            _chkClothes = new CheckBox
            {
                Text = Lang.T("Add the clothes to new photos automatically"), AutoSize = true, Margin = new Padding(0, 6, 12, 0)
            };
            _chkClothes.CheckedChanged += (s, e) =>
            {
                if (_loadingClothes) return;
                _settings.PhotoClothesAutoNew = _chkClothes.Checked;
                _saveSettings();
                ShowClothes();
            };
            clothesRow.Controls.Add(_chkClothes);
            clothesRow.Controls.Add(ModalUi.Button("Clothes…", PillKind.Ghost, (s, e) => { chooseClothes(); ShowClothes(); }));
            AddRow(right, clothesRow);
            _lblClothes = new Label
            {
                AutoSize = true, ForeColor = Theme.TextSoft, UseMnemonic = false, MaximumSize = new Size(460, 0), Margin = new Padding(0, 0, 0, 6)
            };
            AddRow(right, _lblClothes);
            ShowClothes();

            AddRow(right, Caption("How to"));
            AddRow(right, new Label
            {
                Text = Lang.T("1. Select the student in the main window, and connect the phone to the same Wi-Fi as this PC.") + "\n" +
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
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());   // shown with Show, not ShowDialog
            footer.Controls.Add(btnClose);
            footer.Controls.Add(ModalUi.Button("Allow in Firewall", PillKind.Secondary,
                (s, e) => MobileLinkForm.AllowInFirewall(this, _server.Port)));
            footer.Controls.Add(ModalUi.Button("Copy Link", PillKind.Ghost, (s, e) => CopyLink()));

            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(footer);
            CancelButton = btnClose;

            if (_hosts.Count > 0) _cmbHost.SelectedIndex = 0;
            _cmbHost.Visible = _hosts.Count > 1;   // several networks (Wi-Fi + cable, VPN…): pick the phone's one
            _cmbHost.SelectedIndexChanged += (s, e) => ShowQr();
            SetStudent(student);
            _server.PhotoSaved += OnPhotoSaved;
        }

        /// <summary>The clothes switch as the settings have it: off and greyed out while no clothes picture is chosen.</summary>
        private void ShowClothes()
        {
            if (IsDisposed) return;
            DressOptions o = DressOptions.From(_settings);
            bool chosen = o != null && File.Exists(o.ClothesFile);
            _loadingClothes = true;
            _chkClothes.Enabled = chosen;
            _chkClothes.Checked = chosen && _settings.PhotoClothesAutoNew;
            _loadingClothes = false;
            if (!chosen)
            {
                _lblClothes.Text = Lang.T("No clothes chosen yet: click Clothes… to choose a jacket or uniform.");
                _lblClothes.ForeColor = Theme.Warning;
            }
            else
            {
                _lblClothes.Text = Lang.F("Clothes: {0}", Path.GetFileNameWithoutExtension(o.ClothesFile)) + "  ·  " +
                                   Lang.T(_settings.PhotoClothesAutoNew ? "put on each photo that arrives." : "turned off: photos arrive as taken.");
                _lblClothes.ForeColor = Theme.TextSoft;
            }
        }

        /// <summary>Shows the QR code for <paramref name="student"/> (the main window's selection changed); null = none.</summary>
        public void SetStudent(Student student)
        {
            if (IsDisposed) return;
            _student = student;
            _lblWho.Text = student == null
                ? Lang.T("No student selected")
                : student.StudentId + " — " + (string.IsNullOrEmpty(student.NameEn) ? student.NameKh : student.NameEn) +
                  (string.IsNullOrEmpty(student.NameKh) || string.IsNullOrEmpty(student.NameEn) ? "" : "  ·  " + student.NameKh);
            ShowQr();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _server.PhotoSaved -= OnPhotoSaved;
            Replace(_qr, null);
            Replace(_photo, null);
            base.OnFormClosed(e);
        }

        // ===================== QR code =====================

        /// <summary>
        /// Address the phone opens for the selected student; null with the reason in <paramref name="problem"/> when there is
        /// none (no student, no network, the link stopped).
        /// </summary>
        private string Url(out string problem)
        {
            problem = null;
            if (_student == null || string.IsNullOrWhiteSpace(_student.StudentId))
                problem = _student == null ? "Select a student in the main window to show their QR code."
                                           : "This student has no student ID, so a photo cannot be sent for them.";
            else if (!_server.Running)
                problem = "The phone link has stopped. Close this window and click Scan & Send Photo again.";
            else if (_hosts.Count == 0)
                problem = "No network found. Connect this PC to Wi-Fi or a network cable.";
            if (problem != null) return null;
            string host = _hosts[Math.Max(0, _cmbHost.SelectedIndex)];
            string token = _server.PhotoUploadToken(_student.StudentId);   // works for this student only
            return MobileLinkServer.PhotoUploadUrl(host, _server.Port, token, _student.StudentId, Lang.Khmer);
        }

        private void ShowQr()
        {
            string problem;
            string url = Url(out problem);
            if (url == null)
            {
                Replace(_qr, null);
                _lblQrHint.Text = Lang.T(problem);
                _lblQrHint.ForeColor = _student == null ? Theme.TextSoft : Theme.Warning;
                return;
            }
            Replace(_qr, MobileLinkForm.DrawQr(url));
            string security = Lang.T("Anyone who scans this code can change this student's photo until this window is closed.");
            _lblQrHint.Text = Lang.T("Works with the normal phone camera, no app needed. The phone must be on the same Wi-Fi as this PC.") +
                              "\n\n" + security + "\n\n" + Lang.T("The phone cannot open the page? Press Allow in Firewall.");
            _lblQrHint.ForeColor = Theme.TextSoft;
        }

        private void CopyLink()
        {
            string problem;
            string url = Url(out problem);
            if (url == null)
            {
                AppDialog.Show(this, problem, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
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
