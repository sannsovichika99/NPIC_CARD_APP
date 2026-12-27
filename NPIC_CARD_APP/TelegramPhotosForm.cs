using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Telegram → Student Photos…: the photos students sent to the bot with /photo, each beside the photo on the card now.
    /// Use This Photo saves it in the photo folder (<see cref="PhotoApplier"/>; the old one is kept in _replaced), Reject
    /// changes nothing. Either way the student can be told on Telegram. New photos appear while the page is open.
    /// </summary>
    internal sealed class TelegramPhotosForm : ModalForm
    {
        /// <summary>
        /// Saves the picture file as the photo of the student with this NPIC-ID. Returns a line for the user, or null when it
        /// was not done (the user was told why). Throws IOException / UnauthorizedAccessException / InvalidOperationException.
        /// </summary>
        public delegate Task<string> PhotoApplier(string studentId, string file);

        private const int ShownSide = 1200;   // pixels: a phone photo is not kept in memory at its full size

        private readonly TelegramReaderService _reader;
        private readonly AppSettings _settings;
        private readonly PhotoApplier _apply;
        private readonly ListView _list;
        private readonly Label _lblStudent, _lblFrom, _lblNow, _lblNew, _lblStatus;
        private readonly PictureBox _picNow, _picNew;
        private readonly TextBox _txtReason;
        private readonly CheckBox _chkTell;
        private readonly Button _btnUse, _btnReject;
        private string _shown;      // Key of the photo shown
        private bool _filling, _busy;

        /// <param name="key">The photo to show first; null = the one waiting longest.</param>
        public TelegramPhotosForm(TelegramReaderService reader, AppSettings settings, PhotoApplier apply, string key)
        {
            _reader = reader;
            _settings = settings;
            _apply = apply;
            _shown = key;

            Text = "Student Photos";
            Subtitle = "Photos students sent with /photo: compare them with the card photo, then use or reject them";
            Glyph = Theme.IcoPhoto;
            DimOwner = false;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1000, work.Width), Math.Min(680, work.Height));
            MinimumSize = new Size(Math.Min(820, work.Width), Math.Min(520, work.Height));

            // ---- Photos waiting (left) ----
            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextMain, HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _list.Columns.Add("Received", 100);
            _list.Columns.Add("NPIC-ID", 110);
            _list.Columns.Add("Name", 120);
            _list.SelectedIndexChanged += (s, e) =>
            {
                if (_filling || _list.SelectedItems.Count == 0) return;
                _shown = ((StudentPhotoRequest)_list.SelectedItems[0].Tag).Key;
                _txtReason.Clear();
                ShowStatus("", Theme.TextSoft);
                ShowSelected();
            };
            var left = new Panel { Dock = DockStyle.Left, Width = 344, BackColor = Theme.Surface, Padding = new Padding(8, 8, 0, 0) };
            left.Controls.Add(_list);
            var divider = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Border };

            // ---- The two photos (right). Names are data: never looked up in the Khmer table. ----
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, BackColor = Theme.Surface, Padding = new Padding(18, 10, 18, 4)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int i = 0; i < 7; i++) body.RowStyles.Add(i == 3 ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.AutoSize));

            _lblStudent = Lang.Keep(new Label
            {
                AutoSize = true, Font = new Font(CardFonts.UI, 10.5f, FontStyle.Bold), ForeColor = Theme.TextMain, UseMnemonic = false
            });
            _lblFrom = Lang.Keep(new Label { AutoSize = true, ForeColor = Theme.TextSoft, UseMnemonic = false, Margin = new Padding(3, 2, 0, 6) });
            _lblNow = Caption();
            _lblNew = Caption();
            _picNow = Picture();
            _picNew = Picture();
            _txtReason = Lang.Keep(new TextBox { Dock = DockStyle.Fill, MaxLength = 300, Font = new Font(CardFonts.UI, 10f), Margin = new Padding(3, 0, 3, 4) });
            _lblStatus = Lang.Keep(new Label { AutoSize = true, MaximumSize = new Size(580, 0), UseMnemonic = false, Margin = new Padding(3, 2, 0, 2) });
            AddWide(body, _lblStudent, 0);
            AddWide(body, _lblFrom, 1);
            body.Controls.Add(_lblNow, 0, 2);
            body.Controls.Add(_lblNew, 1, 2);
            body.Controls.Add(_picNow, 0, 3);
            body.Controls.Add(_picNew, 1, 3);
            AddWide(body, new Label
            {
                Text = "Reason, when you reject it (sent to the student):", AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(3, 8, 0, 4)
            }, 4);
            AddWide(body, _txtReason, 5);
            AddWide(body, _lblStatus, 6);

            // ---- Buttons ----
            FlowLayoutPanel footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _btnUse = ModalUi.Button("Use This Photo", PillKind.Primary, (s, e) => UsePhoto());
            _btnReject = ModalUi.Button("Reject…", PillKind.Secondary, (s, e) => Reject());
            _chkTell = new CheckBox { Text = "Tell the student on Telegram", AutoSize = true, Checked = true, Margin = new Padding(0, 9, 14, 0) };
            footer.Controls.Add(btnClose);   // right-to-left flow
            footer.Controls.Add(_btnUse);
            footer.Controls.Add(_btnReject);
            footer.Controls.Add(_chkTell);
            var tip = new ToolTip();
            tip.SetTip(_btnUse, "Save it as the student's photo. The photo it replaces is kept in _replaced");
            tip.SetTip(_btnReject, "Delete this photo: the card photo is not changed");

            Controls.Add(body);
            Controls.Add(divider);
            Controls.Add(left);
            Controls.Add(footer);
            CancelButton = btnClose;
        }

        /// <summary>Shows this photo while the page is open already (its alert was clicked).</summary>
        public void ShowPhoto(string key)
        {
            if (key == null || _busy || IsDisposed) return;
            _shown = key;
            Reload();
        }

        /// <summary>A student sent a photo (UI thread): the list again; the photo shown stays.</summary>
        public void PhotoArrived()
        {
            if (IsHandleCreated && !IsDisposed && !_busy) Reload();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Reload();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true;   // a photo is being saved, or the student is being told
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SetPicture(_picNow, null);
                SetPicture(_picNew, null);
            }
            base.Dispose(disposing);
        }

        // ===================== List =====================

        private StudentPhotoRequest Selected
        {
            get { return _list.SelectedItems.Count == 0 ? null : (StudentPhotoRequest)_list.SelectedItems[0].Tag; }
        }

        /// <summary>The photos waiting, the oldest first; keeps the one shown, else shows the first.</summary>
        private void Reload()
        {
            var waiting = new List<StudentPhotoRequest>();
            try
            {
                waiting = _reader.Photos.Items.Where(p => p.IsPending).OrderBy(p => p.ReceivedLocal).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowStatus(Lang.F("Could not read the photos in {0}:", _reader.Photos.FilePath) + " " + ex.Message, Theme.Danger);
            }
            if (waiting.All(p => p.Key != _shown)) _shown = waiting.Count == 0 ? null : waiting[0].Key;

            _filling = true;
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (StudentPhotoRequest p in waiting)
                {
                    var item = new ListViewItem(new[]
                    {
                        p.ReceivedLocal.ToString("dd-MMM HH:mm", CultureInfo.InvariantCulture), p.StudentId, p.StudentName
                    }) { Tag = p };
                    _list.Items.Add(item);
                    if (p.Key != _shown) continue;
                    item.Selected = item.Focused = true;
                    item.EnsureVisible();
                }
            }
            finally
            {
                _list.EndUpdate();
                _filling = false;
            }
            ShowSelected();
        }

        private void ShowSelected()
        {
            StudentPhotoRequest p = Selected;
            EnableButtons();
            if (p == null)
            {
                _lblStudent.Text = Lang.T("No photo is waiting. Students send /photo to the bot.");
                _lblFrom.Text = _lblNow.Text = _lblNew.Text = "";
                SetPicture(_picNow, null);
                SetPicture(_picNew, null);
                return;
            }

            // The name now in the list, so a photo for a wrong NPIC-ID shows.
            TelegramReaderService.StudentFinder find = _reader.FindStudent;
            bool loaded;
            Student s = find == null ? null : find(p.StudentId, out loaded);
            _lblStudent.Text = p.StudentId + "  ·  " + (s == null ? Lang.T("not found in the loaded list")
                : string.Join("  ·  ", new[] { s.NameKh, s.NameEn }.Where(n => !string.IsNullOrWhiteSpace(n))));
            _lblStudent.ForeColor = s == null ? Theme.Danger : Theme.TextMain;
            _lblFrom.Text = Lang.F("Sent from Telegram by {0}", p.SenderDisplay) + "  ·  "
                + p.ReceivedLocal.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture);

            string folder = string.IsNullOrWhiteSpace(_settings.PhotoFolder) ? AppSettings.DefaultPhotoFolder : _settings.PhotoFolder;
            string now = CardRenderer.FindPhoto(folder, p.StudentId);
            ShowPicture(_picNow, _lblNow, "On the card now", now, now == null ? "no photo yet" : null);
            ShowPicture(_picNew, _lblNew, "New photo", _reader.Photos.PathOf(p), null);
        }

        /// <summary>The picture, and under its title the size; or why there is none.</summary>
        private static void ShowPicture(PictureBox box, Label caption, string title, string path, string none)
        {
            Image shown = null;
            string detail = none == null ? null : Lang.T(none);
            if (none == null)
            {
                try
                {
                    using (var ms = new MemoryStream(File.ReadAllBytes(path)))   // read at once: the file is not kept open
                    using (Image img = Image.FromStream(ms))
                    {
                        CardRenderer.ApplyExifOrientation(img);
                        detail = img.Width + " × " + img.Height;
                        double k = Math.Min(1, (double)ShownSide / Math.Max(img.Width, img.Height));
                        shown = new Bitmap(img, Math.Max(1, (int)(img.Width * k)), Math.Max(1, (int)(img.Height * k)));
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is OutOfMemoryException)
                {
                    detail = Lang.T("cannot be read");
                }
            }
            SetPicture(box, shown);
            caption.Text = Lang.T(title) + "  ·  " + detail;
        }

        private static void SetPicture(PictureBox box, Image image)
        {
            Image old = box.Image;
            box.Image = image;
            if (old != null) old.Dispose();
        }

        // ===================== Use / reject =====================

        private async void UsePhoto()
        {
            StudentPhotoRequest p = Selected;
            if (p == null || _busy) return;
            SetBusy(true);
            try
            {
                string done = await _apply(p.StudentId, _reader.Photos.PathOf(p));
                if (done != null) await Finish(p, true, "", done);
            }
            catch (Exception ex)
            {
                // Everything is shown here: escaping this async void handler would end the program.
                ShowStatus(Lang.T("The photo could not be saved:") + " " + ex.Message, Theme.Danger);
            }
            finally { SetBusy(false); }
        }

        private async void Reject()
        {
            StudentPhotoRequest p = Selected;
            if (p == null || _busy) return;
            if (AppDialog.Show(this, Lang.F("Reject the photo for {0}? It is deleted, and the card photo is not changed.", p.StudentId),
                    Lang.T("Student Photos"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            SetBusy(true);
            try { await Finish(p, false, _txtReason.Text, Lang.F("The photo for {0} was rejected.", p.StudentId)); }
            catch (Exception ex) { ShowStatus(ex.Message, Theme.Danger); }
            finally { SetBusy(false); }
        }

        /// <summary>Marks the photo done, tells the student when asked to, then shows the next one waiting.</summary>
        private async Task Finish(StudentPhotoRequest p, bool used, string reason, string done)
        {
            _reader.Photos.MarkDone(p.Key, used ? StudentPhotoRequest.StatusUsed : StudentPhotoRequest.StatusRejected);
            string warning = null;
            if (_chkTell.Checked)
            {
                string token = _settings.TelegramBotToken;
                if (string.IsNullOrEmpty(token)) warning = Lang.T("No bot token is saved, so the student was not told.");
                else
                {
                    ShowStatus("Telling the student on Telegram…", Theme.TextSoft);
                    try
                    {
                        await _reader.NotifyPhotoAsync(token, p, used, reason, CancellationToken.None);
                        done += "  " + Lang.T("The student was told on Telegram.");
                    }
                    catch (Exception ex)
                    {
                        warning = Lang.T("The student could not be told on Telegram:") + " " + TelegramReaderService.ExplainStudentChat(ex);
                    }
                }
            }
            if (IsDisposed) return;
            _txtReason.Clear();
            Reload();
            ShowStatus(warning == null ? done : done + "  ⚠ " + warning, warning == null ? Theme.Success : Theme.Warning);
        }

        private void SetBusy(bool busy)
        {
            if (IsDisposed) return;
            _busy = busy;
            _list.Enabled = !busy;
            UseWaitCursor = busy;
            EnableButtons();
        }

        private void EnableButtons()
        {
            _btnUse.Enabled = _btnReject.Enabled = _txtReason.Enabled = !_busy && Selected != null;
        }

        private void ShowStatus(string text, Color color)
        {
            _lblStatus.Text = Lang.T(text);
            _lblStatus.ForeColor = color;
        }

        // ===================== Layout =====================

        private static void AddWide(TableLayoutPanel body, Control c, int row)
        {
            body.Controls.Add(c, 0, row);
            body.SetColumnSpan(c, 2);
        }

        private static Label Caption()
        {
            return Lang.Keep(new Label { AutoSize = true, Font = new Font(CardFonts.UI, 8.25f, FontStyle.Bold), ForeColor = Theme.TextSoft });
        }

        private static PictureBox Picture()
        {
            return new PictureBox
            {
                Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.SurfaceAlt, BorderStyle = BorderStyle.FixedSingle
            };
        }
    }
}
