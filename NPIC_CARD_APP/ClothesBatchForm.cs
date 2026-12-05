using System;
using System.Collections.Generic;
using System.Drawing;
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
    /// Add Clothes to Photos: puts the chosen clothes (a suit, a uniform…) on many student photos in one go, each fitted to the
    /// student's head and neck (<see cref="PhotoDresser"/>), with a live preview of the selected student. Every photo is saved
    /// like Edit Photo does: {StudentId}.png, with the untouched photo kept in "_original". It also turns on adding the clothes
    /// to every new photo from Google Drive, OneDrive and the phone app.
    /// </summary>
    public class ClothesBatchForm : ModalForm
    {
        private sealed class Row
        {
            public Student Student;
            public ListViewItem Item;
            public bool HasPhoto, Edited;
        }

        private readonly AppSettings _settings;
        private readonly string _photoFolder;
        private readonly List<Row> _rows = new List<Row>();
        private readonly ComboBox _cmbClothes;
        private readonly CheckBox _chkWhite, _chkSkipEdited, _chkAutoNew;
        private readonly RadioButton _rdoFit, _rdoSame, _rdoKeep, _rdoWhite, _rdoBlue;
        private readonly ListView _list;
        private readonly PictureBox _preview;
        private readonly Label _lblPreview, _lblStatus;
        private readonly PillButton _btnStart, _btnClose;
        private readonly System.Windows.Forms.Timer _previewTimer;
        private readonly ToolTip _tip = new ToolTip();
        private CancellationTokenSource _cts;
        private bool _running, _closeWhenDone, _filling;
        private bool _ready;   // the page is shown: list check events are the user's from now on

        /// <summary>Photos that got the clothes while the page was open.</summary>
        public int DressedCount { get; private set; }

        public ClothesBatchForm(IList<Student> students, AppSettings settings)
        {
            _settings = settings;
            _photoFolder = settings.PhotoFolder ?? "";

            Text = "Add Clothes to Photos";
            Subtitle = "Put a suit or uniform on many student photos at once, fitted to each student";
            Glyph = Theme.IcoPeople;
            Size = new Size(1120, 700);
            MinimumSize = new Size(900, 560);
            KeyPreview = true;

            // ---- Options (left) ----
            var opts = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(14, 10, 14, 12), BackColor = Theme.SurfaceAlt };
            opts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            opts.Controls.Add(Section("Clothes"));
            _cmbClothes = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 6) };
            _cmbClothes.SelectedIndexChanged += (s, e) => { if (!_filling) { UpdateUi(); SchedulePreview(); } };
            opts.Controls.Add(_cmbClothes);
            PillButton btnUpload = ModalUi.ToolButton("Upload…", (s, e) => Upload());
            btnUpload.Margin = new Padding(0, 0, 6, 6);
            _tip.SetTip(btnUpload, "Add a picture of clothes (PNG or JPG), e.g. a suit on a white background");
            opts.Controls.Add(btnUpload);
            _chkWhite = Check("Remove white background", !settings.PhotoClothesKeepWhite);
            _tip.SetTip(_chkWhite, "Take the white around the clothes out. Untick it for a cut-out PNG that has no backdrop");
            opts.Controls.Add(_chkWhite);

            opts.Controls.Add(Section("Place"));
            _rdoFit = Radio("Fit to each student (automatic)", !settings.PhotoClothesFixedPlace);
            _rdoSame = Radio("Same size and place as in Edit Photo", settings.PhotoClothesFixedPlace);
            _tip.SetTip(_rdoFit, "Find each student's head and neck and size and place the clothes to match. " +
                                 "When no head is found, the size and place of Edit Photo are used");
            opts.Controls.Add(Group(_rdoFit, _rdoSame));

            opts.Controls.Add(Section("Background"));
            ClothesBackground bg;
            if (!Enum.TryParse(settings.PhotoClothesBackground ?? "", true, out bg)) bg = ClothesBackground.Keep;
            _rdoKeep = Radio("Keep", bg == ClothesBackground.Keep);
            _rdoWhite = Radio("White", bg == ClothesBackground.White);
            _rdoBlue = Radio("Blue", bg == ClothesBackground.Blue);
            var bgRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, Margin = new Padding(0) };
            bgRow.Controls.AddRange(new Control[] { _rdoKeep, _rdoWhite, _rdoBlue });
            opts.Controls.Add(bgRow);

            opts.Controls.Add(Section("Photos"));
            _chkSkipEdited = Check("Skip photos that were edited before", true);
            _tip.SetTip(_chkSkipEdited, "Leave out photos changed with Edit Photo or Remove Background, so their changes are kept");
            _chkSkipEdited.CheckedChanged += (s, e) => CheckDefault();
            opts.Controls.Add(_chkSkipEdited);
            var checkRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 0) };
            checkRow.Controls.Add(SmallButton("Tick All", "Tick every student who has a photo", () => SetChecks(r => r.HasPhoto)));
            checkRow.Controls.Add(SmallButton("Tick None", null, () => SetChecks(r => false)));
            opts.Controls.Add(checkRow);

            opts.Controls.Add(Section("New photos"));
            _chkAutoNew = Check("Add the clothes to new photos automatically", settings.PhotoClothesAutoNew);
            _tip.SetTip(_chkAutoNew, "Photos downloaded from Google Drive or OneDrive, or taken with the phone app, get these clothes, " +
                                     "place and background as soon as they arrive");
            _chkAutoNew.CheckedChanged += (s, e) => Remember();
            opts.Controls.Add(_chkAutoNew);
            opts.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(290, 0), ForeColor = Theme.TextSoft, Margin = new Padding(0, 10, 0, 0),
                Text = "Each photo starts from its original, is cut to the card's photo shape and keeps the original in _original. " +
                       "Fine-tune one student in Edit Photo (Ctrl+R)."
            });

            var optsScroll = new Panel { Dock = DockStyle.Left, Width = 330, AutoScroll = true, BackColor = Theme.SurfaceAlt };
            optsScroll.Controls.Add(opts);

            // ---- Students (middle) and preview (right) ----
            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, CheckBoxes = true,
                HideSelection = false, GridLines = true, BorderStyle = BorderStyle.None
            };
            _list.Columns.Add("NPIC-ID", 110);
            _list.Columns.Add("Name", 190);
            _list.Columns.Add("Status", 190);
            _list.SelectedIndexChanged += (s, e) => SchedulePreview();
            // The list sends check events for every row while its window is made: those are not the user's, and reading the
            // rows then throws. Only clicks after the page is shown count (_ready).
            _list.ItemCheck += (s, e) =>
            {
                if (!_ready || _filling || e.Index < 0 || e.Index >= _list.Items.Count) return;
                var row = _list.Items[e.Index].Tag as Row;
                if (_running || (row != null && !row.HasPhoto)) e.NewValue = e.CurrentValue;   // nothing to dress
            };
            _list.ItemChecked += (s, e) => { if (_ready && !_filling) UpdateUi(); };

            _preview = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Tile };
            _lblPreview = new Label { Dock = DockStyle.Bottom, Height = 44, ForeColor = Theme.TextSoft, Padding = new Padding(4, 6, 4, 0) };
            var previewPanel = new Panel { Dock = DockStyle.Right, Width = 300, Padding = new Padding(10, 10, 12, 0) };
            previewPanel.Controls.Add(_preview);
            previewPanel.Controls.Add(_lblPreview);
            previewPanel.Controls.Add(new Label { Text = "Preview", Dock = DockStyle.Top, Height = 22, Font = new Font(CardFonts.UI, 9f, FontStyle.Bold) });

            var listPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 10, 0, 0) };
            listPanel.Controls.Add(_list);

            // ---- Footer ----
            _btnStart = ModalUi.Button("Add Clothes", PillKind.Primary, (s, e) => { if (_running) Stop(); else Start(); });
            _btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => Close());
            _lblStatus = new Label { AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 10, 16, 0) };
            var footer = ModalUi.Footer();
            footer.Controls.Add(_btnClose);
            footer.Controls.Add(_btnStart);
            footer.Controls.Add(_lblStatus);

            Controls.Add(listPanel);
            Controls.Add(previewPanel);
            Controls.Add(optsScroll);
            Controls.Add(footer);
            CancelButton = _btnClose;

            _previewTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _previewTimer.Tick += (s, e) => { _previewTimer.Stop(); UpdatePreview(); };

            _filling = true;
            try { ClothesLibrary.Fill(_cmbClothes, settings.PhotoClothes); }
            finally { _filling = false; }
            FillStudents(students);
            UpdateUi();
        }

        // ===================== UI helpers =====================
        private static Label Section(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = Theme.SmallCaps, ForeColor = Theme.TextMuted, Margin = new Padding(0, 14, 0, 6) };
        }

        private CheckBox Check(string text, bool on)
        {
            var c = new CheckBox { Text = text, AutoSize = true, Checked = on, Margin = new Padding(0, 4, 0, 2) };
            c.CheckedChanged += (s, e) => SchedulePreview();
            return c;
        }

        private RadioButton Radio(string text, bool on)
        {
            var r = new RadioButton { Text = text, AutoSize = true, Checked = on, Margin = new Padding(0, 4, 10, 2) };
            r.CheckedChanged += (s, e) => { if (r.Checked) SchedulePreview(); };
            return r;
        }

        private static FlowLayoutPanel Group(params Control[] items)
        {
            var p = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            p.Controls.AddRange(items);
            return p;
        }

        private PillButton SmallButton(string text, string tip, Action onClick)
        {
            PillButton b = ModalUi.ToolButton(text, (s, e) => onClick());
            b.MinimumSize = new Size(0, 30);
            if (tip != null) _tip.SetTip(b, tip);
            return b;
        }

        private void SchedulePreview()
        {
            _previewTimer.Stop();
            _previewTimer.Start();
        }

        // ===================== Students =====================
        /// <summary>One row per student; who has a photo and who was edited before is read from the folder listings once.</summary>
        private void FillStudents(IList<Student> students)
        {
            var photos = FileStems(_photoFolder);
            var originals = FileStems(Path.Combine(_photoFolder, BackgroundRemovalForm.BackupFolderName));

            _filling = true;
            _list.BeginUpdate();
            try
            {
                foreach (Student s in students)
                {
                    string id = (s.StudentId ?? "").Trim();
                    if (id.Length == 0) continue;
                    var row = new Row { Student = s, Edited = originals.Contains(id) };
                    row.HasPhoto = row.Edited || photos.Contains(id);
                    row.Item = new ListViewItem(new[] { id, s.NameEn ?? s.NameKh ?? "", "" }) { Tag = row };
                    _list.Items.Add(row.Item);
                    _rows.Add(row);
                }
            }
            finally
            {
                _list.EndUpdate();
                _filling = false;
            }
            CheckDefault();
            if (_list.Items.Count > 0)
            {
                Row first = _rows.FirstOrDefault(r => r.HasPhoto) ?? _rows[0];
                first.Item.Selected = true;
                first.Item.EnsureVisible();
            }
        }

        private static HashSet<string> FileStems(string folder)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (Directory.Exists(folder))
                    foreach (string f in Directory.GetFiles(folder))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".bmp") set.Add(Path.GetFileNameWithoutExtension(f));
                    }
            }
            catch (Exception) { }
            return set;
        }

        /// <summary>Ticks every student with a photo, except the edited ones when they are skipped.</summary>
        private void CheckDefault()
        {
            SetChecks(r => r.HasPhoto && !(r.Edited && _chkSkipEdited.Checked));
        }

        private void SetChecks(Func<Row, bool> on)
        {
            if (_running) return;
            _filling = true;
            _list.BeginUpdate();
            try
            {
                foreach (Row r in _rows)
                {
                    r.Item.Checked = on(r);
                    r.Item.SubItems[2].Text = Lang.T(!r.HasPhoto ? "No photo" : r.Edited ? "Edited before" : "Ready");
                    r.Item.ForeColor = r.HasPhoto ? Theme.TextMain : Theme.TextMuted;
                }
            }
            finally
            {
                _list.EndUpdate();
                _filling = false;
            }
            UpdateUi();
        }

        private void UpdateUi()
        {
            int ticked = _rows.Count(r => r.Item.Checked);
            bool clothes = ClothesLibrary.Chosen(_cmbClothes) != null;
            _btnStart.Enabled = _running || (clothes && ticked > 0);
            if (!_running)
                _lblStatus.Text = !clothes ? Lang.T("Choose or upload the clothes first.")
                                           : Lang.F("{0} of {1} photos ticked", ticked, _rows.Count(r => r.HasPhoto));
        }

        private void Upload()
        {
            string name = ClothesLibrary.Upload(this, Text);
            if (name == null) return;
            _chkWhite.Checked = !ClothesLibrary.HasTransparency(name);
            _filling = true;
            try { ClothesLibrary.Fill(_cmbClothes, name); }
            finally { _filling = false; }
            UpdateUi();
            SchedulePreview();
        }

        // ===================== Options =====================
        private DressOptions Options()
        {
            string name = ClothesLibrary.Chosen(_cmbClothes);
            if (name == null) return null;
            return new DressOptions
            {
                ClothesFile = Path.Combine(AppSettings.ClothesFolder, name),
                RemoveWhite = _chkWhite.Checked,
                Tolerance = _settings.PhotoClothesTolerance > 0 ? _settings.PhotoClothesTolerance : PhotoDresser.DefaultTolerance,
                AutoFit = _rdoFit.Checked,
                SizePct = _settings.PhotoClothesSize > 0 ? _settings.PhotoClothesSize : 100,
                XPct = _settings.PhotoClothesX,
                YPct = _settings.PhotoClothesY,
                Background = _rdoBlue.Checked ? ClothesBackground.Blue : _rdoWhite.Checked ? ClothesBackground.White : ClothesBackground.Keep
            };
        }

        /// <summary>Keeps the choices in the settings (the main window saves them): Edit Photo and new photos use them too.</summary>
        private void Remember()
        {
            string name = ClothesLibrary.Chosen(_cmbClothes);
            _settings.PhotoClothes = name ?? "";
            _settings.PhotoClothesKeepWhite = !_chkWhite.Checked;
            _settings.PhotoClothesFixedPlace = _rdoSame.Checked;
            _settings.PhotoClothesBackground = _rdoBlue.Checked ? "Blue" : _rdoWhite.Checked ? "White" : "";
            _settings.PhotoClothesAutoNew = _chkAutoNew.Checked;
        }

        // ===================== Preview =====================
        private void UpdatePreview()
        {
            Row row = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as Row : null;
            DressOptions o = Options();
            Image shown = null;
            string note = "";
            try
            {
                if (row == null) note = "Select a student to see the result.";
                else if (!row.HasPhoto) note = "This student has no photo.";
                else
                {
                    string id = row.Student.StudentId.Trim();
                    string source = BackgroundRemovalForm.FindOriginal(_photoFolder, id) ?? CardRenderer.FindPhoto(_photoFolder, id);
                    if (source == null) note = "This student has no photo.";
                    else
                    {
                        using (Bitmap full = BackgroundRemover.Load(source))
                        using (Bitmap small = BackgroundRemover.Downscale(full, 700))
                        {
                            if (o == null)
                            {
                                shown = PhotoDresser.CropToCard(small);
                                note = "Choose or upload the clothes first.";
                            }
                            else
                            {
                                bool fitted;
                                using (Bitmap clothes = PhotoDresser.LoadClothes(o.ClothesFile, o.RemoveWhite, o.Tolerance))
                                    shown = PhotoDresser.Render(small, o, clothes, out fitted);
                                if (!fitted) note = "The head was not found: the size and place of Edit Photo are used.";
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                note = Lang.T("Could not process the photo:") + " " + ex.Message;
            }

            Image old = _preview.Image;
            _preview.Image = shown;
            if (old != null) old.Dispose();
            _lblPreview.Text = Lang.T(note);
        }

        // ===================== Run =====================
        private void Start()
        {
            DressOptions o = Options();
            List<Row> todo = _rows.Where(r => r.Item.Checked && r.HasPhoto).ToList();
            if (o == null || todo.Count == 0) return;
            if (!File.Exists(o.ClothesFile))
            {
                AppDialog.Show(this, "The clothes picture is missing:\n" + o.ClothesFile, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string ask = Lang.F("Add the clothes to {0} photos?", todo.Count) + "\n\n" +
                         Lang.T("Each photo is saved as {StudentId}.png; the untouched photo is kept in _original, so Restore Original can bring it back.");
            if (AppDialog.Show(this, ask, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Remember();
            _running = true;
            _cts = new CancellationTokenSource();
            CancellationToken cancel = _cts.Token;
            _btnStart.Text = Lang.T("Stop");
            _btnClose.Enabled = false;
            foreach (Control c in new Control[] { _cmbClothes, _chkWhite, _rdoFit, _rdoSame, _rdoKeep, _rdoWhite, _rdoBlue, _chkSkipEdited })
                c.Enabled = false;

            int done = 0, placedByHand = 0, failed = 0;
            string folder = _photoFolder;
            Task.Run(() =>
            {
                foreach (Row r in todo)
                {
                    if (cancel.IsCancellationRequested) break;
                    string status;
                    try
                    {
                        bool fitted;
                        PhotoDresser.Dress(folder, r.Student.StudentId.Trim(), o, out fitted);
                        status = fitted ? "Clothes added" : "Clothes added (head not found: placed like Edit Photo)";
                        Interlocked.Increment(ref done);
                        if (!fitted) Interlocked.Increment(ref placedByHand);
                    }
                    catch (Exception ex)
                    {
                        status = Lang.T("Failed:") + " " + ex.Message;
                        Interlocked.Increment(ref failed);
                    }
                    Row row = r;
                    string text = status;
                    int n = done + failed;
                    Ui(() =>
                    {
                        row.Edited = true;
                        row.Item.SubItems[2].Text = Lang.T(text);
                        // _filling: ItemCheck refuses tick changes while _running, which would undo this untick too.
                        _filling = true;
                        try { row.Item.Checked = false; }
                        finally { _filling = false; }
                        row.Item.EnsureVisible();
                        _lblStatus.Text = Lang.F("{0} of {1} photos…", n, todo.Count);
                    });
                }
            }).ContinueWith(t => Ui(() =>
            {
                _running = false;
                DressedCount += done;
                _btnStart.Text = Lang.T("Add Clothes");
                _btnClose.Enabled = true;
                foreach (Control c in new Control[] { _cmbClothes, _chkWhite, _rdoFit, _rdoSame, _rdoKeep, _rdoWhite, _rdoBlue, _chkSkipEdited })
                    c.Enabled = true;
                UpdateUi();
                _lblStatus.Text = Lang.F("Clothes added to {0} photos", done) +
                                  (placedByHand > 0 ? Lang.F(" ({0} placed like Edit Photo)", placedByHand) : "") +
                                  (failed > 0 ? Lang.F(", {0} failed", failed) : "") +
                                  (cancel.IsCancellationRequested ? Lang.T(" — stopped") : "") + ".";
                SchedulePreview();
                if (_closeWhenDone) Close();
            }));
        }

        private void Stop()
        {
            if (_cts != null) _cts.Cancel();
            _btnStart.Enabled = false;
        }

        /// <summary>Runs on the window's thread (from the worker); ignored once the window is gone.</summary>
        private void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _ready = true;
            UpdateUi();
            SchedulePreview();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_running)
            {
                // Finish the photo in hand, then close.
                e.Cancel = true;
                _closeWhenDone = true;
                Stop();
                return;
            }
            Remember();
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _previewTimer.Dispose();
                _tip.Dispose();
                if (_preview.Image != null) _preview.Image.Dispose();
                if (_cts != null) _cts.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
