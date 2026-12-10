using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "ngrok Settings" (Scan &amp; Send Photo → Internet): where ngrok.exe is, its authtoken (saved in ngrok's own settings
    /// with "ngrok config add-authtoken", never in Card Studio's) and an optional fixed domain, so the QR code stays the same.
    /// </summary>
    public class NgrokSettingsForm : ModalForm
    {
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;
        private readonly TextBox _txtExe, _txtToken, _txtDomain;
        private readonly Label _lblStatus;

        public NgrokSettingsForm(AppSettings settings, Action saveSettings)
        {
            _settings = settings;
            _saveSettings = saveSettings;

            Text = "ngrok Settings";
            Subtitle = "Send photos from phones on any network: ngrok gives this PC a safe https address";
            Glyph = Theme.IcoSettings;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(760, work.Width), Math.Min(470, work.Height));

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Theme.Surface, Padding = new Padding(22, 16, 22, 8)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var help = new Label
            {
                Text = Lang.T("1. Download ngrok (free) and sign up at ngrok.com.") + "\n" +
                       Lang.T("2. Copy your authtoken from the ngrok dashboard, paste it here and press Save Authtoken (once per PC).") + "\n" +
                       Lang.T("3. Optional: get your free fixed domain in the ngrok dashboard (Domains) and type it here, so the QR code stays the same."),
                AutoSize = true, ForeColor = Theme.TextSoft, MaximumSize = new Size(680, 0), Margin = new Padding(0, 0, 0, 10)
            };
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(help, 0, table.RowCount);
            table.SetColumnSpan(help, 3);
            table.RowCount++;

            _txtExe = PhotoSyncUi.MakeText(settings.NgrokPath, "Found by itself when empty");
            AddRow(table, "ngrok program", _txtExe,
                PhotoSyncUi.RowButton("Browse…", PillKind.Secondary, (s, e) => BrowseExe()),
                PhotoSyncUi.RowButton("Download…", PillKind.Ghost, (s, e) => PhotoSyncUi.OpenUrl(NgrokTunnel.DownloadUrl, ShowError)));

            _txtToken = PhotoSyncUi.MakeText("", "Paste the authtoken from the ngrok dashboard");
            _txtToken.UseSystemPasswordChar = true;
            AddRow(table, "Authtoken", _txtToken,
                PhotoSyncUi.RowButton("Save Authtoken", PillKind.Secondary, (s, e) => SaveAuthtoken()),
                PhotoSyncUi.RowButton("Get Authtoken…", PillKind.Ghost, (s, e) => PhotoSyncUi.OpenUrl(NgrokTunnel.AuthtokenUrl, ShowError)));

            _txtDomain = PhotoSyncUi.MakeText(settings.NgrokDomain, "Optional, e.g. name.ngrok-free.app");
            AddRow(table, "Fixed domain", _txtDomain,
                PhotoSyncUi.RowButton("Get a Domain…", PillKind.Ghost, (s, e) => PhotoSyncUi.OpenUrl(NgrokTunnel.DomainsUrl, ShowError)));

            _lblStatus = new Label
            {
                AutoSize = true, ForeColor = Theme.TextSoft, UseMnemonic = false, MaximumSize = new Size(680, 0), Margin = new Padding(0, 14, 0, 0)
            };
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(_lblStatus, 0, table.RowCount);
            table.SetColumnSpan(_lblStatus, 3);
            table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            table.RowCount++;

            var footer = ModalUi.Footer();
            Button btnSave = ModalUi.Button("Save", PillKind.Primary, (s, e) => Save());
            Button btnCancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(btnSave);
            footer.Controls.Add(btnCancel);

            Controls.Add(table);
            Controls.Add(footer);
            CancelButton = btnCancel;
            _txtExe.TextChanged += (s, e) => ShowFound();
            ShowFound();
        }

        private void ShowFound()
        {
            string exe = NgrokTunnel.FindExe(_txtExe.Text);
            _lblStatus.Text = exe == null ? Lang.T("ngrok.exe is not found on this PC. Download it, then choose it with Browse… if it is still not found.")
                                          : Lang.F("ngrok found: {0}", exe);
            _lblStatus.ForeColor = exe == null ? Theme.Warning : Theme.TextSoft;
        }

        private void BrowseExe()
        {
            using (var dlg = new OpenFileDialog
            {
                Title = Lang.T("Choose ngrok.exe"), Filter = "ngrok (ngrok.exe)|ngrok.exe|" + Lang.T("Programs") + " (*.exe)|*.exe",
                FileName = "ngrok.exe", CheckFileExists = true
            })
            {
                string current = NgrokTunnel.FindExe(_txtExe.Text);
                if (current != null) dlg.InitialDirectory = Path.GetDirectoryName(current);
                if (dlg.ShowDialog(this) == DialogResult.OK) _txtExe.Text = dlg.FileName;
            }
        }

        private void SaveAuthtoken()
        {
            string exe = NgrokTunnel.FindExe(_txtExe.Text);
            if (exe == null)
            {
                ShowError("ngrok.exe is not found on this PC. Download it, then choose it with Browse… if it is still not found.");
                return;
            }
            if (_txtToken.TextLength == 0)
            {
                ShowError("Paste the authtoken from the ngrok dashboard first.");
                return;
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                NgrokTunnel.AddAuthtoken(exe, _txtToken.Text);
                _txtToken.Clear();
                _lblStatus.Text = "✓ " + Lang.T("The authtoken is saved in ngrok's settings on this PC.");
                _lblStatus.ForeColor = Theme.Success;
            }
            catch (NgrokException ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void Save()
        {
            string path = _txtExe.Text.Trim().Trim('"');
            if (path.Length > 0 && !File.Exists(path))
            {
                ShowError(Lang.F("This file does not exist:\n{0}", path));
                return;
            }
            string domain = NgrokTunnel.NormalizeDomain(_txtDomain.Text);
            if (domain == null)
            {
                ShowError("The fixed domain is not valid. Type it as it is shown in the ngrok dashboard, e.g. name.ngrok-free.app, or leave it empty.");
                return;
            }
            _settings.NgrokPath = path;
            _settings.NgrokDomain = domain;
            _saveSettings();
            DialogResult = DialogResult.OK;
        }

        private void ShowError(string message)
        {
            AppDialog.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static void AddRow(TableLayoutPanel table, string caption, Control field, params Control[] buttons)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label
            {
                Text = caption, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 12, 8, 0)
            }, 0, table.RowCount);
            table.Controls.Add(field, 1, table.RowCount);
            var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
            flow.Controls.AddRange(buttons);
            table.Controls.Add(flow, 2, table.RowCount);
            table.RowCount++;
        }
    }
}
