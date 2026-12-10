using System;
using System.Drawing;
using System.Net.Sockets;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Scan &amp; Send Photo" button of the top bar: opens a window beside this one with a QR code for the selected student,
    /// which a phone camera scans to send that student's photo to this PC through a web page (no phone app). The window
    /// stays open and its QR code follows the selection (<see cref="OnSelectionChanged"/>). Uses the Mobile App link
    /// server: started for the time the window is open when it was not running, and stopped again afterwards.
    /// </summary>
    public partial class MainForm
    {
        private PhoneUploadForm _phoneUpload;   // open Scan & Send Photo window, or null

        private void ShowPhoneUpload()
        {
            if (_phoneUpload != null)
            {
                if (_phoneUpload.WindowState == FormWindowState.Minimized) _phoneUpload.WindowState = FormWindowState.Normal;
                _phoneUpload.Activate();
                return;
            }
            if (_students.Count == 0)
            {
                AppDialog.Show(this, "Load the student list first (Data → Import Students…): the phone sends the photo for one of its students.",
                    Lang.T("Scan & Send Photo"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (PhotoFolderForUpload() == null) return;

            MobileLinkServer server = Mobile;
            bool startedHere = false;
            if (!server.Running)
            {
                int port = _settings.MobileLinkPort <= 0 ? MobileLinkServer.DefaultPort : _settings.MobileLinkPort;
                try
                {
                    server.Start(port, MobileLinkToken());
                    startedHere = true;
                }
                catch (SocketException ex)
                {
                    AppDialog.Show(this, ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                            ? Lang.F("Port {0} is already used by another program. Choose another port on the Mobile App page (App → Mobile App…).", port)
                            : Lang.F("The mobile app link could not start on port {0}:", port) + "\n" + ex.Message,
                        Lang.T("Scan & Send Photo"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            var form = new PhoneUploadForm(server, CurrentStudent(), _settings, () => SaveSettings(false), ShowClothesBatch);
            PlaceBeside(form);
            form.FormClosed += (s, e) =>
            {
                if (_phoneUpload == form) _phoneUpload = null;
                server.EndPhotoUpload();   // every QR code shown stops working with its window
                if (startedHere && !_settings.MobileLinkEnabled) server.Stop();   // unless the Mobile App page turned it on meanwhile
            };
            _phoneUpload = form;
            form.Show(this);   // not modal: the student list stays usable, and the QR code follows its selection
        }

        /// <summary>Puts the Scan &amp; Send Photo window at the right of this window, so the student list stays in view.</summary>
        private void PlaceBeside(Form form)
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            Rectangle area = WindowState == FormWindowState.Minimized ? work : Rectangle.Intersect(Bounds, work);
            if (area.Width <= 0 || area.Height <= 0) area = work;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(Math.Max(work.Left, area.Right - form.Width - 16),
                                      Math.Max(work.Top, Math.Min(area.Bottom - form.Height - 16, work.Bottom - form.Height)));
        }

        /// <summary>The Mobile App pairing code, made and saved the first time it is needed (as the Mobile App page does).</summary>
        private string MobileLinkToken()
        {
            if (string.IsNullOrEmpty(_settings.MobileLinkToken))
            {
                _settings.MobileLinkToken = MobileLinkServer.NewToken();
                SaveSettings(false);
            }
            return _settings.MobileLinkToken;
        }
    }
}
