using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Photos dragged from Explorer (or a browser, a phone's folder…) onto the main window. While the drag is over the
    /// window an overlay says what the drop will do:
    /// <list type="bullet">
    /// <item>one photo: it becomes the card photo of the student whose StudentId is its file name, else of the selected
    /// student; with Shift held it becomes their original photo instead (see <see cref="UploadOriginalFile"/>);</item>
    /// <item>several photos: each is saved for the student named by its file name, as Upload Photos › Many Photos does;</item>
    /// <item>a picture with no file behind it (an image dragged from a browser, a screenshot tool, Word…): treated as one
    /// photo, see <see cref="SavePictureData"/>.</item>
    /// <item>Excel / CSV files: the student list is loaded from them (MainForm.StudentDrop.cs).</item>
    /// </list>
    /// Ctrl+V pastes a copied photo the same way (MainForm.PhotoPaste.cs).
    /// A dropped photo is saved exactly as it is: no clothes are added automatically and Edit Photo is not offered.
    /// The upload itself runs after the drop has returned, so Explorer is not held up by the questions it may ask.
    /// </summary>
    public partial class MainForm
    {
        private const int DragKeyShift = 4;   // DragEventArgs.KeyState bit

        private PhotoDropOverlay _dropOverlay;

        // The plan of the drag in progress: DragOver comes many times a second, so the files are checked on disk and matched
        // to a student once per drag (and per Shift state), not on every mouse move.
        private string[] _planFiles;
        private bool _planShift;
        private PhotoDropPlan _plan;

        /// <summary>What dropping the dragged files would do; <see cref="Ok"/> false = nothing (the overlay says why).</summary>
        private sealed class PhotoDropPlan
        {
            public string[] Files;
            public bool Ok, Many, Original;
            public bool NoPhotos;      // only files that are not photos
            public bool StudentFiles;  // Excel / CSV student lists: the drop loads them (MainForm.StudentDrop.cs)
            public string Glyph;       // the overlay's icon; null = upload
            public bool FromData;      // a picture with no file: Files is filled in once it is saved (see SavePictureData)
            public string DataName;    // its file name when the source gives one (a browser does), else null
            public Student Student;
            public string Title, Detail;
        }

        /// <summary>Every control of the window (and ones added later, e.g. the Student Dashboard) accepts dropped photos.</summary>
        private void EnablePhotoDrop()
        {
            HookPhotoDrop(this);
            _dropOverlay = new PhotoDropOverlay { Visible = false };
            _dropOverlay.DragEnter += OnOverlayDrag;
            _dropOverlay.DragOver += OnOverlayDrag;
            _dropOverlay.DragLeave += (s, e) => HideDropOverlay(null);
            _dropOverlay.DragDrop += OnPhotoDrop;
            Controls.Add(_dropOverlay);
        }

        private void HookPhotoDrop(Control c)
        {
            if (c is PhotoDropOverlay) return;
            c.AllowDrop = true;
            c.DragEnter += OnWindowDragEnter;
            c.DragDrop += OnPhotoDrop;
            c.ControlAdded += (s, e) => HookPhotoDrop(e.Control);
            foreach (Control child in c.Controls) HookPhotoDrop(child);
        }

        /// <summary>Files dragged in over any control: the overlay fades in over the window and takes over the drag.</summary>
        private void OnWindowDragEnter(object sender, DragEventArgs e)
        {
            PhotoDropPlan plan = PlanPhotoDrop(e.Data, e.KeyState);
            if (plan == null) { e.Effect = DragDropEffects.None; return; }
            e.Effect = plan.Ok ? DragDropEffects.Copy & e.AllowedEffect : DragDropEffects.None;
            ShowDropOverlay(plan);
        }

        /// <summary>Over the overlay: its text follows the Shift key (photo / original photo).</summary>
        private void OnOverlayDrag(object sender, DragEventArgs e)
        {
            PhotoDropPlan plan = PlanPhotoDrop(e.Data, e.KeyState);
            e.Effect = plan != null && plan.Ok ? DragDropEffects.Copy & e.AllowedEffect : DragDropEffects.None;
            if (plan != null) ShowDropOverlay(plan);   // also brings it back while it fades out
        }

        private void OnPhotoDrop(object sender, DragEventArgs e)
        {
            PhotoDropPlan plan = PlanPhotoDrop(e.Data, e.KeyState);
            if (plan != null && plan.Ok && plan.FromData)
            {
                // Saved now: the dragged picture can only be read while the drop is going on.
                string file = SavePictureData(e.Data, plan.DataName);
                if (file == null)
                {
                    SetStatus(Lang.T("The dropped picture could not be read"));
                    plan = null;
                }
                else plan.Files = new[] { file };
            }
            // The upload starts once the overlay has faded out: Explorer is not held up by the questions it may ask, and
            // the window is painted again before a question or the progress shows.
            HideDropOverlay(plan == null || !plan.Ok ? null : (Action)(() =>
            {
                if (IsDisposed) return;
                Activate();
                RunPhotoPlan(plan);
            }));
        }

        /// <summary>Uploads what a dropped or pasted <paramref name="plan"/> holds (its <see cref="PhotoDropPlan.Ok"/> is true).</summary>
        private void RunPhotoPlan(PhotoDropPlan plan)
        {
            if (IsDisposed) return;
            if (plan.StudentFiles) { ImportDroppedStudentFiles(plan.Files); return; }
            if (plan.Many) { UploadPhotoFiles(plan.Files, true); return; }
            if (plan.Student != CurrentStudent() && _students.Contains(plan.Student)) SelectStudent(plan.Student);
            if (plan.Original) UploadOriginalFile(plan.Student, plan.Files[0], true);
            else UploadPhotoFile(plan.Student, plan.Files[0], true);
        }

        /// <summary>
        /// What dropping <paramref name="data"/> would do; null when it holds neither files nor a picture (e.g. dragged text).
        /// </summary>
        private PhotoDropPlan PlanPhotoDrop(IDataObject data, int keyState)
        {
            if (SettingsBusy) return null;   // a backup or restore is running
            string[] files = ReadFileDrop(data);
            string[] key = files;   // what the cached plan is for
            string dataName = null;
            bool fromData = files == null || files.Length == 0;
            if (fromData)
            {
                if (!HasPictureData(data, out dataName)) return null;
                key = new[] { "\0picture", dataName ?? "" };   // "\0": never a file path
            }

            bool shift = (keyState & DragKeyShift) != 0;
            if (_plan != null && _planShift == shift && _planFiles != null && _planFiles.SequenceEqual(key)) return _plan;
            _planFiles = key;
            _planShift = shift;
            return _plan = fromData ? MakePictureDataPlan(dataName, shift) : MakeDropPlan(files, shift);
        }

        /// <summary>The files in a drag or on the clipboard; null when there are none or the source went away mid-drag.</summary>
        private static string[] ReadFileDrop(IDataObject data)
        {
            try { return data == null ? null : data.GetData(DataFormats.FileDrop) as string[]; }
            catch (System.Runtime.InteropServices.ExternalException) { return null; }
        }

        /// <param name="studentLists">false (Ctrl+V paste): Excel / CSV files are ignored, only photos count.</param>
        private PhotoDropPlan MakeDropPlan(string[] files, bool shift, bool studentLists = true)
        {
            var plan = new PhotoDropPlan { Files = files };
            if (_photoUploadBusy) return BusyPlan(plan);
            string[] photos = files.Where(f => UploadExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()) && File.Exists(f))
                                   .ToArray();
            string[] lists = studentLists ? StudentListFiles(files) : new string[0];   // MainForm.StudentDrop.cs
            if (lists.Length > 0 && photos.Length > 0)
            {
                plan.Title = Lang.T("Drop photos and student lists separately");
                plan.Detail = Lang.T("Excel / CSV files import students; .jpg, .png or .bmp files upload photos");
                return plan;
            }
            if (lists.Length > 0) return PlanStudentFiles(plan, lists);
            if (photos.Length == 0)
            {
                plan.NoPhotos = true;
                plan.Title = Lang.T("Only photos or student lists can be dropped here");
                plan.Detail = Lang.T(".jpg, .png or .bmp photos · .xlsx or .csv student lists");
                return plan;
            }
            if (photos.Length > 1)
            {
                plan.Ok = plan.Many = true;
                plan.Files = photos;
                plan.Title = Lang.F("Drop to upload {0} photos", photos.Length);
                plan.Detail = Lang.T("Each photo is saved for the student whose StudentId is its file name");
                return plan;
            }

            plan.Files = photos;
            return PlanOnePhoto(plan, Path.GetFileNameWithoutExtension(photos[0]), shift);
        }

        /// <summary>A picture with no file behind it (see <see cref="HasPictureData"/>); <paramref name="name"/> may be null.</summary>
        private PhotoDropPlan MakePictureDataPlan(string name, bool shift)
        {
            var plan = new PhotoDropPlan { FromData = true, DataName = name };
            if (_photoUploadBusy) return BusyPlan(plan);
            return PlanOnePhoto(plan, name == null ? null : Path.GetFileNameWithoutExtension(name), shift);
        }

        private static PhotoDropPlan BusyPlan(PhotoDropPlan plan)
        {
            plan.Title = Lang.T("Photos are still being uploaded");
            plan.Detail = Lang.T("Drop again when the upload has finished");
            return plan;
        }

        /// <summary>
        /// One photo: for the student whose StudentId is <paramref name="stem"/> (its file name), else the selected student.
        /// </summary>
        private PhotoDropPlan PlanOnePhoto(PhotoDropPlan plan, string stem, bool shift)
        {
            stem = (stem ?? "").Trim();
            Student s = (stem.Length == 0 ? null
                            : _loaded.FirstOrDefault(st => string.Equals((st.StudentId ?? "").Trim(), stem, StringComparison.OrdinalIgnoreCase)))
                        ?? CurrentStudent();
            if (s == null)
            {
                plan.Title = Lang.T("Search for a student first (Ctrl+F).");
                plan.Detail = Lang.T("or name the photo {StudentId}.jpg");
                return plan;
            }
            plan.Ok = true;
            plan.Student = s;
            plan.Original = shift;
            plan.Title = Lang.F(plan.Original ? "Drop to set the original photo of {0}" : "Drop to set the photo of {0}", Describe(s));
            plan.Detail = Lang.T(plan.Original
                ? "Saved as it is; the card photo is kept"
                : "Saved as it is · hold Shift to upload it as the original photo instead");
            return plan;
        }

        private void ShowDropOverlay(PhotoDropPlan plan)
        {
            if (!_dropOverlay.Visible)
            {
                _dropOverlay.Bounds = ClientRectangle;
                _dropOverlay.TakeSnapshot(this);
                _dropOverlay.SetMessage(plan.Ok, plan.Title, plan.Detail, plan.Glyph);
                _dropOverlay.BringToFront();
                _dropOverlay.Visible = true;
            }
            else _dropOverlay.SetMessage(plan.Ok, plan.Title, plan.Detail, plan.Glyph);
            _dropOverlay.FadeIn();
        }

        /// <summary>Fades the overlay out, then hides it and runs <paramref name="then"/> (if any) once the window is repainted.</summary>
        private void HideDropOverlay(Action then)
        {
            _planFiles = null;   // the next drag is planned afresh: the selected student or the photos may change meanwhile
            if (_dropOverlay == null || !_dropOverlay.Visible)
            {
                if (then != null) BeginInvoke(then);
                return;
            }
            _dropOverlay.FadeOut(() =>
            {
                _dropOverlay.Visible = false;
                _dropOverlay.ClearSnapshot();
                Update();   // the window under it is painted at once, before a question or the upload's progress
                if (then != null) BeginInvoke(then);
            });
        }

        /// <summary>
        /// Covers the window while photos are dragged over it: the window dimmed behind a dashed drop zone with an upload icon,
        /// what the drop will do and a hint. Red when the drop would do nothing. Fades in and out; the dimmed window is drawn
        /// once per drag, so following the mouse only repaints the drop zone.
        /// </summary>
        private sealed class PhotoDropOverlay : Control
        {
            private const int FadeInMs = 160, FadeOutMs = 120;
            private const int DimAlpha = 215;

            private Bitmap _snapshot;   // the window as it was when the drag came in
            private Bitmap _dimmed;     // the same, dimmed: what a fully shown overlay draws behind the zone
            private bool _ok;
            private string _title, _detail;
            private string _glyph = Theme.IcoUpload;

            private readonly Timer _timer = new Timer { Interval = 15 };
            private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
            private float _shown;           // 0 = invisible … 1 = fully shown
            private float _from, _to;
            private int _duration;
            private Action _faded;          // after fading out

            public PhotoDropOverlay()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                         ControlStyles.Opaque, true);
                AllowDrop = true;
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                TabStop = false;
                _timer.Tick += (s, e) => Step();
            }

            public void SetMessage(bool ok, string title, string detail, string glyph)
            {
                glyph = glyph ?? Theme.IcoUpload;
                if (ok == _ok && title == _title && detail == _detail && glyph == _glyph) return;
                _ok = ok;
                _glyph = glyph;
                _title = title;
                _detail = detail;
                Invalidate(Rectangle.Ceiling(Zone()));   // the dimmed window around it stays as it is
            }

            public void FadeIn() { Animate(1f, FadeInMs, null); }

            public void FadeOut(Action done) { Animate(0f, FadeOutMs, done); }

            private void Animate(float to, int duration, Action done)
            {
                // A new drag came in while the last drop was fading out: that drop's upload still runs.
                Action pending = _faded;
                _faded = done;
                if (pending != null && !ReferenceEquals(pending, done)) pending();
                if (_to == to && _timer.Enabled) return;   // already on its way there
                if (_shown == to && !_timer.Enabled)
                {
                    if (to == 0f) Finish();
                    return;
                }
                _from = _shown;
                _to = to;
                _duration = Math.Max(1, (int)(duration * Math.Abs(to - _shown)));   // turning back half-way takes half the time
                _clock.Restart();
                _timer.Start();
                Step();
            }

            private void Step()
            {
                float t = Math.Min(1f, _clock.ElapsedMilliseconds / (float)_duration);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);   // ease-out cubic
                _shown = _from + (_to - _from) * eased;
                Invalidate();
                Update();
                if (t < 1f) return;
                _timer.Stop();
                _shown = _to;
                if (_to == 0f) Finish();
            }

            private void Finish()
            {
                Action done = _faded;
                _faded = null;
                if (done != null) done();
            }

            /// <summary>What the window shows right now, plain and dimmed, to draw behind the drop zone.</summary>
            public void TakeSnapshot(Form owner)
            {
                ClearSnapshot();
                Size size = owner.ClientSize;
                if (size.Width <= 0 || size.Height <= 0) return;
                try
                {
                    // Premultiplied ARGB: the format GDI+ draws fastest, which keeps every fade frame quick.
                    _snapshot = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(_snapshot))
                        g.CopyFromScreen(owner.PointToScreen(Point.Empty), Point.Empty, size);
                    _dimmed = new Bitmap(_snapshot);
                    using (Graphics g = Graphics.FromImage(_dimmed))
                    using (var dim = new SolidBrush(Color.FromArgb(DimAlpha, Theme.AppBack)))
                        g.FillRectangle(dim, 0, 0, size.Width, size.Height);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is ArgumentException)
                {
                    ClearSnapshot();   // locked screen / remote session: a plain background instead
                }
            }

            public void ClearSnapshot()
            {
                if (_snapshot != null) { _snapshot.Dispose(); _snapshot = null; }
                if (_dimmed != null) { _dimmed.Dispose(); _dimmed = null; }
            }

            private RectangleF Zone()
            {
                float inset = 24 * DeviceDpi / 96f;
                return new RectangleF(inset, inset, Width - 2 * inset, Height - 2 * inset);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                float k = DeviceDpi / 96f;
                float a = Math.Max(0f, Math.Min(1f, _shown));

                // Background: the dimmed window when fully shown (one blit); during a fade the window and a lighter dim.
                if (_snapshot == null)
                    using (var back = new SolidBrush(Theme.AppBack)) g.FillRectangle(back, e.ClipRectangle);
                else if (a >= 1f)
                    g.DrawImage(_dimmed, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
                else
                {
                    g.DrawImage(_snapshot, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
                    using (var dim = new SolidBrush(Color.FromArgb((int)(DimAlpha * a), Theme.AppBack)))
                        g.FillRectangle(dim, e.ClipRectangle);
                }

                RectangleF zone = Zone();
                if (zone.Width < 40 || zone.Height < 40 || a <= 0f) return;
                zone.Offset(0, (1f - a) * 10 * k);   // drifts up a little as it fades in

                Theme.HighQuality(g);
                Color tone = _ok ? Theme.Accent : Theme.Danger;
                using (GraphicsPath p = Theme.RoundRect(zone, 18 * k))
                {
                    using (var fill = new SolidBrush(Color.FromArgb((int)(28 * a), tone))) g.FillPath(fill, p);
                    using (var pen = new Pen(Color.FromArgb((int)(255 * a), tone), 2.5f * k) { DashStyle = DashStyle.Dash })
                        g.DrawPath(pen, p);
                }

                float mid = zone.Top + zone.Height / 2;
                float icon = 64 * k;
                Theme.DrawIcon(g, _glyph, icon * 0.8f, Color.FromArgb((int)(255 * a), tone),
                    new RectangleF(zone.Left, mid - icon - 28 * k, zone.Width, icon));
                var line = new RectangleF(zone.Left + 24 * k, mid - 12 * k, zone.Width - 48 * k, 40 * k);
                Theme.DrawText(g, _title, Theme.Greeting, Color.FromArgb((int)(255 * a), Theme.TextMain), line, StringAlignment.Center);
                line.Y += 44 * k;
                line.Height = 26 * k;
                Theme.DrawText(g, _detail, Theme.Nav, Color.FromArgb((int)(255 * a), Theme.TextSoft), line, StringAlignment.Center);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _timer.Dispose();
                    ClearSnapshot();
                }
                base.Dispose(disposing);
            }
        }
    }
}
