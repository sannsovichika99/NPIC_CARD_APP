using System;
using System.Net.Sockets;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Scan &amp; Send Photo" button of the top bar: shows a QR code that a phone camera scans to send a photo to this PC
    /// through a web page (no phone app). Uses the Mobile App link server: started for the time the window is open when
    /// it was not running, and stopped again afterwards.
    /// </summary>
    public partial class MainForm
    {
        private void ShowPhoneUpload()
        {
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

            string uploadToken = server.BeginPhotoUpload();
            try
            {
                Student student = CurrentStudent();
                using (var form = new PhoneUploadForm(server, uploadToken, student, _settings, () => SaveSettings(false)))
                    form.ShowDialog(this);
            }
            finally
            {
                server.EndPhotoUpload(uploadToken);   // the QR code shown stops working with its window
                if (startedHere) server.Stop();
            }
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
