using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Edit Photo page: rotate / flip / straighten a student photo, fix its brightness, contrast, colour and sharpness,
    /// crop it to the card's photo shape and (optionally) replace the backdrop. The left pane is the working photo with the
    /// crop frame, the middle one the finished result, the right one the tools.
    /// Saving works like <see cref="BackgroundRemovalForm"/>: {StudentId}.png is written at full resolution and the untouched
    /// photo is kept in "_original\", so editing again always starts from it and Restore Original puts it back.
    /// </summary>
    public partial class PhotoEditorForm : ModalForm
    {
        private const int PreviewSide = 720;            // live preview works on a downscaled copy (fast)
        private const float MaxStraighten = 15f;         // degrees either way
        private const float BrightnessRange = 0.4f;      // ±100 on the slider = ± this much of full white
        private const float WarmthRange = 0.12f;         // ±100 on the slider = red / blue scaled by ± this much

        private static readonly Color IdBlue = Color.FromArgb(67, 142, 219);   // same blue as Remove Background
        private const float CardShape = CardRenderer.PhotoWidthMm / CardRenderer.PhotoHeightMm;

        private readonly string _photoFolder;
        private readonly string _sourcePath;             // the untouched original (backup when one exists)
        private readonly string _studentId;
        private readonly Bitmap _full;                   // original, full resolution
        private readonly Bitmap _small;                  // downscaled copy for the live preview

        // Geometry: quarter turns (0–3) clockwise, mirror, then a small straighten angle.
        private int _quarterTurns;
        private bool _flipH, _flipV;

        private Bitmap _geoSmall;                        // _small after the geometry (cached: tone sliders do not change it)
        private Bitmap _work;                            // _geoSmall after the tone: what the crop frame is drawn on
        private bool _syncingCrop;                       // true while the working image is swapped under the frame

        private readonly PhotoCropView _cropView;
        private readonly PictureBox _picResult;
        private readonly CheckBox _chkCardShape;
        private readonly Slider _straighten, _brightness, _contrast, _saturation, _warmth, _sharpen, _tolerance;
        private readonly RadioButton _rdoKeep, _rdoWhite, _rdoBlue, _rdoTransparent;
        private readonly Timer _debounce;
        private readonly TextureBrush _checker;
        private readonly ToolTip _tip = new ToolTip();
        private bool _toneDirty;                         // the debounce must rebuild _work, not only the result
        private bool _geoDirty;                          // the straighten angle changed: _geoSmall must be made again

        /// <summary>Path of the saved photo, or null when nothing was saved.</summary>
        public string SavedPath { get; private set; }

        /// <summary>True when the page put the original photo back.</summary>
        public bool Restored { get; private set; }

        /// <param name="settings">Where the clothes last used are remembered; null = start without clothes and remember nothing.</param>
        public PhotoEditorForm(string photoFolder, string studentId, AppSettings settings = null)
        {
            _settings = settings;
            _photoFolder = photoFolder;
            _studentId = studentId;
            _sourcePath = BackgroundRemovalForm.FindOriginal(photoFolder, studentId) ?? CardRenderer.FindPhoto(photoFolder, studentId);
            if (_sourcePath == null) throw new FileNotFoundException("No photo found for " + studentId + " in " + photoFolder);
            _full = BackgroundRemover.Load(_sourcePath);
            _small = BackgroundRemover.Downscale(_full, PreviewSide);
            _checker = new TextureBrush(BackgroundRemover.Checkerboard());

            Text = "Edit Photo";
            Subtitle = "Rotate, adjust colour, crop and clean the background of student " + studentId;
            Glyph = Theme.IcoEdit;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1120, 700);
            MinimumSize = new Size(900, 580);
            Font = new Font(CardFonts.UI, 9f);
            BackColor = Theme.Surface;
            ShowInTaskbar = false;
            MinimizeBox = false;
            KeyPreview = true;

            _debounce = new Timer { Interval = 90 };
            _debounce.Tick += (s, e) =>
            {
                _debounce.Stop();
                if (_toneDirty) RebuildWork(false); else UpdateResult();   // UpdateResult also redoes changed clothes
            };

            // ---- Photo with crop frame / result ----
            _cropView = new PhotoCropView { Dock = DockStyle.Fill, Margin = new Padding(4) };
            _cropView.CropChanged += (s, e) => { if (!_syncingCrop) Schedule(false); };
            _picResult = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(4), BackColor = Theme.Tile };

            var previews = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(12, 12, 6, 0) };
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            previews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            previews.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            previews.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            previews.Controls.Add(Caption("Photo — drag to crop"), 0, 0);
            previews.Controls.Add(Caption("Result"), 1, 0);
            previews.Controls.Add(_cropView, 0, 1);
            previews.Controls.Add(_picResult, 1, 1);

            // ---- Tools ----
            var tools = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(14, 10, 14, 12), BackColor = Theme.SurfaceAlt
            };
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            // Rotate & Flip
            tools.Controls.Add(Section("Rotate & Flip"));
            var turnRow = Row();
            turnRow.Controls.Add(Tool("Rotate Left", "Turn the photo a quarter to the left", () => Turn(3)));
            turnRow.Controls.Add(Tool("Rotate Right", "Turn the photo a quarter to the right", () => Turn(1)));
            turnRow.Controls.Add(Tool("Flip ↔", "Mirror the photo left to right", () => Flip(true)));
            turnRow.Controls.Add(Tool("Flip ↕", "Mirror the photo top to bottom", () => Flip(false)));
            tools.Controls.Add(turnRow);
            _straighten = new Slider("Straighten", (int)(-MaxStraighten * 2), (int)(MaxStraighten * 2), v => (v / 2f).ToString("0.0") + "°");
            _tip.SetTip(_straighten.NameLabel, "Turn the photo a little when it was taken at a slant (double-click the name to reset)");
            _straighten.Changed += (s, e) => { _geoDirty = true; Schedule(true); };
            tools.Controls.Add(_straighten);

            // Adjust
            tools.Controls.Add(Section("Adjust"));
            _brightness = AdjustSlider("Brightness", -100, 100);
            _contrast = AdjustSlider("Contrast", -100, 100);
            _saturation = AdjustSlider("Saturation", -100, 100);
            _warmth = AdjustSlider("Warmth", -100, 100);
            _sharpen = AdjustSlider("Sharpen", 0, 100);
            foreach (Slider sl in new[] { _brightness, _contrast, _saturation, _warmth, _sharpen }) tools.Controls.Add(sl);
            var adjustRow = Row();
            adjustRow.Controls.Add(Tool("Auto Fix", "Stretch the light and dark parts of the photo to the full range", AutoFix));
            adjustRow.Controls.Add(Tool("Reset Adjust", "Put brightness, contrast, saturation, warmth and sharpen back to 0", ResetTone));
            tools.Controls.Add(adjustRow);

            // Crop
            tools.Controls.Add(Section("Crop"));
            _chkCardShape = new CheckBox { Text = "Card photo shape", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 4) };
            _tip.SetTip(_chkCardShape, string.Format("Keep the frame at {0} x {1} mm, the size of the photo box on the card",
                CardRenderer.PhotoWidthMm, CardRenderer.PhotoHeightMm));
            _chkCardShape.CheckedChanged += (s, e) => _cropView.AspectRatio = _chkCardShape.Checked ? CardShape : 0f;
            var cropRow = Row();
            cropRow.Controls.Add(_chkCardShape);
            cropRow.Controls.Add(Tool("Reset Crop", null, () => _cropView.ResetCrop()));
            tools.Controls.Add(cropRow);

            // Background
            tools.Controls.Add(Section("Background"));
            _rdoKeep = Choice("Keep", true);
            _rdoWhite = Choice("White", false);
            _rdoBlue = Choice("Blue", false);
            _rdoTransparent = Choice("Transparent", false);
            _tip.SetTip(_rdoKeep, "Leave the background as it is");
            var bgRow = Row();
            bgRow.Controls.Add(_rdoKeep);
            bgRow.Controls.Add(_rdoWhite);
            bgRow.Controls.Add(_rdoBlue);
            bgRow.Controls.Add(_rdoTransparent);
            tools.Controls.Add(bgRow);
            _tolerance = new Slider("Tolerance", 5, 160, v => v.ToString(), 48);
            _tip.SetTip(_tolerance.NameLabel, "Raise it if background is left over; lower it if parts of the face, hair or clothes disappear");
            _tolerance.Changed += (s, e) => Schedule(false);
            tools.Controls.Add(_tolerance);

            // Clothes (PhotoEditorForm.Clothes.cs)
            BuildClothesTools(tools);

            var hint = new Label
            {
                AutoSize = false, Dock = DockStyle.Top, Height = 110, ForeColor = Theme.TextSoft, Margin = new Padding(0, 12, 0, 0),
                Text = "Drag inside the frame to move it, drag a corner to resize, drag outside to draw a new one (arrow keys nudge). " +
                       "Double-click a slider's name to set it back."
            };
            tools.Controls.Add(hint);

            var toolsScroll = new Panel { Dock = DockStyle.Right, Width = 330, AutoScroll = true, BackColor = Theme.SurfaceAlt };
            toolsScroll.Controls.Add(tools);
            toolsScroll.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.GridLine)) e.Graphics.DrawLine(pen, 0, 0, 0, toolsScroll.Height);
            };

            // ---- Buttons ----
            Button btnSave = ModalUi.Button("Save Photo", PillKind.Primary);
            Button btnCancel = ModalUi.Button("Cancel", PillKind.Secondary);
            btnCancel.DialogResult = DialogResult.Cancel;
            btnSave.Click += (s, e) => Save();
            Button btnReset = ModalUi.Button("Reset All", PillKind.Ghost, (s, e) => ResetAll());
            _tip.SetTip(btnReset, "Undo every change made on this page (the saved photo is not touched until Save Photo)");
            Button btnRestore = ModalUi.Button("Restore Original", PillKind.Ghost);
            btnRestore.Visible = BackgroundRemovalForm.FindOriginal(photoFolder, studentId) != null;
            _tip.SetTip(btnRestore, "Put back the photo as it was before it was first edited");
            btnRestore.Click += (s, e) => Restore();
            var buttons = ModalUi.Footer();
            buttons.Controls.Add(btnCancel);
            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnReset);
            buttons.Controls.Add(btnRestore);
            btnReset.Margin = new Padding(0, 0, 8, 0);
            btnRestore.Margin = new Padding(0, 0, 8, 0);

            Controls.Add(previews);
            Controls.Add(toolsScroll);
            Controls.Add(buttons);
            AcceptButton = btnSave;
            CancelButton = btnCancel;

            _cropView.AspectRatio = CardShape;
            UpdateBackgroundUi();
            LoadClothesSettings();
            RebuildWork(true);
        }

        // ===================== UI helpers =====================
        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = new Font(CardFonts.UI, 9f, FontStyle.Bold), Margin = new Padding(4, 0, 0, 4) };
        }

        private static Label Section(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, Font = Theme.SmallCaps, ForeColor = Theme.TextMuted,
                Margin = new Padding(0, 14, 0, 6)
            };
        }

        private static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 4) };
        }

        private PillButton Tool(string text, string tip, Action onClick)
        {
            PillButton b = ModalUi.ToolButton(text, (s, e) => onClick());
            b.MinimumSize = new Size(0, 30);
            b.Margin = new Padding(0, 0, 6, 6);
            if (tip != null) _tip.SetTip(b, tip);
            return b;
        }

        private Slider AdjustSlider(string name, int min, int max)
        {
            var sl = new Slider(name, min, max, v => v > 0 && min < 0 ? "+" + v : v.ToString());
            _tip.SetTip(sl.NameLabel, "Double-click the name to set it back to 0");
            sl.Changed += (s, e) => Schedule(true);
            return sl;
        }

        private RadioButton Choice(string text, bool isChecked)
        {
            var r = new RadioButton { Text = text, AutoSize = true, Checked = isChecked, Margin = new Padding(0, 4, 10, 4) };
            r.CheckedChanged += (s, e) => { if (r.Checked) { UpdateBackgroundUi(); UpdateResult(); } };
            return r;
        }

        private void UpdateBackgroundUi()
        {
            if (_tolerance != null) _tolerance.Enabled = !_rdoKeep.Checked;
        }

        /// <summary>Restarts the debounce; <paramref name="tone"/> = the working photo must be rebuilt, not only the result.</summary>
        private void Schedule(bool tone)
        {
            if (tone) _toneDirty = true;
            _debounce.Stop();
            _debounce.Start();
        }

        // ===================== Commands =====================
        private void Turn(int quarters)
        {
            // A quarter turn of a mirrored photo turns the other way: keep "turn" meaning what the user sees.
            if (_flipH ^ _flipV) quarters = (4 - quarters) % 4;
            _quarterTurns = (_quarterTurns + quarters) % 4;
            RebuildWork(true);
        }

        private void Flip(bool horizontal)
        {
            // The mirror is applied after the quarter turns, so it is always along the axis the user sees.
            if (horizontal) _flipH = !_flipH; else _flipV = !_flipV;
            RebuildWork(true);
        }

        private void ResetTone()
        {
            using (SuspendUpdates())
                foreach (Slider sl in new[] { _brightness, _contrast, _saturation, _warmth, _sharpen }) sl.Reset();
            RebuildWork(false);
        }

        private void ResetAll()
        {
            using (SuspendUpdates())
            {
                foreach (Slider sl in new[] { _straighten, _brightness, _contrast, _saturation, _warmth, _sharpen, _tolerance }) sl.Reset();
                _quarterTurns = 0;
                _flipH = _flipV = false;
                _rdoKeep.Checked = true;
                _chkCardShape.Checked = true;
                ResetClothes();
            }
            UpdateBackgroundUi();
            RebuildWork(true);
        }

        /// <summary>
        /// Sets brightness and contrast so the darkest and lightest 1% of the photo land near black and white:
        /// fixes most dull, too dark or washed-out photos in one click.
        /// </summary>
        private void AutoFix()
        {
            int[] hist = new int[256];
            int total = LumaHistogram(_geoSmall, hist);
            if (total == 0) return;
            float lo = Percentile(hist, total, 0.01f) / 255f, hi = Percentile(hist, total, 0.99f) / 255f;
            if (hi - lo < 0.05f) return;   // a flat photo: nothing to stretch

            const float targetLo = 0.03f, targetHi = 0.97f;
            float c = (targetHi - targetLo) / (hi - lo);
            float b = targetLo - 0.5f - (lo - 0.5f) * c;   // offset so lo -> targetLo with ToneMatrix's formula
            using (SuspendUpdates())
            {
                _contrast.Value = (int)Math.Round((c - 1f) * 100f);
                _brightness.Value = (int)Math.Round(b / BrightnessRange * 100f);
            }
            RebuildWork(false);
        }

        private IDisposable SuspendUpdates()
        {
            _debounce.Stop();
            Slider.Quiet++;
            return new Undo(() => { Slider.Quiet--; _toneDirty = false; _debounce.Stop(); });
        }

        private sealed class Undo : IDisposable
        {
            private Action _a;
            public Undo(Action a) { _a = a; }
            public void Dispose() { if (_a != null) { _a(); _a = null; } }
        }

        // ===================== Processing =====================
        /// <summary>Rebuilds the working photo under the crop frame. <paramref name="geometry"/> = the rotation changed too.</summary>
        private void RebuildWork(bool geometry)
        {
            _toneDirty = false;
            Cursor = Cursors.WaitCursor;
            try
            {
                // Straighten (_geoDirty) keeps the photo's size, so unlike a turn or flip the crop frame stays where it is below.
                if (geometry || _geoDirty || _geoSmall == null)
                {
                    _geoDirty = false;
                    Bitmap oldGeo = _geoSmall;
                    _geoSmall = ApplyGeometry(_small);
                    if (oldGeo != null) oldGeo.Dispose();
                }

                Bitmap work = ApplyTone(_geoSmall);
                bool sameSize = _work != null && _work.Size == work.Size && !geometry;
                RectangleF crop = _cropView.Crop;

                _syncingCrop = true;
                try
                {
                    _cropView.Image = work;              // selects the whole photo...
                    if (sameSize) _cropView.Crop = crop; // ...so put the frame back where it was
                    else _cropView.ResetCrop();
                }
                finally { _syncingCrop = false; }

                if (_work != null) _work.Dispose();
                _work = work;
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                AppDialog.Show(this, "Could not process the photo:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Cursor = Cursors.Default;
            UpdateResult();
        }

        /// <summary>Recomputes the result from the working photo. Transparent results are shown on a checkerboard.</summary>
        private void UpdateResult()
        {
            if (_work == null) return;
            Bitmap shown;
            Cursor = Cursors.WaitCursor;
            try
            {
                using (Bitmap cropped = CropTo(_work, _cropView.Crop))
                using (Bitmap result = ApplyBackground(cropped))
                {
                    DrawClothes(result, true);   // the live result: auto fit places the clothes here
                    shown = new Bitmap(result.Width, result.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(shown))
                    {
                        g.FillRectangle(_checker, 0, 0, shown.Width, shown.Height);
                        g.DrawImage(result, 0, 0, result.Width, result.Height);
                    }
                }
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                AppDialog.Show(this, "Could not process the photo:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Cursor = Cursors.Default;

            Image old = _picResult.Image;
            _picResult.Image = shown;
            if (old != null) old.Dispose();
        }

        /// <summary>The finished photo at full resolution: geometry, crop (scaled from the preview), tone, background.</summary>
        private Bitmap RenderFull()
        {
            using (Bitmap geo = ApplyGeometry(_full))
            {
                float sx = (float)geo.Width / _work.Width, sy = (float)geo.Height / _work.Height;
                RectangleF c = _cropView.Crop;
                using (Bitmap cropped = CropTo(geo, new RectangleF(c.X * sx, c.Y * sy, c.Width * sx, c.Height * sy)))
                using (Bitmap toned = ApplyTone(cropped))
                {
                    Bitmap result = ApplyBackground(toned);
                    DrawClothes(result);
                    return result;
                }
            }
        }

        /// <summary>Quarter turns, mirror, then the straighten angle (zoomed just enough that no empty corner shows).</summary>
        private Bitmap ApplyGeometry(Bitmap src)
        {
            var turned = new Bitmap(src);
            turned.RotateFlip(RotateFlipFor(_quarterTurns, _flipH, _flipV));

            float angle = _straighten.Value / 2f;
            if (Math.Abs(angle) < 0.01f) return turned;

            using (turned)
            {
                int w = turned.Width, h = turned.Height;
                double rad = Math.Abs(angle) * Math.PI / 180.0;
                float zoom = (float)(Math.Cos(rad) + Math.Max((double)w / h, (double)h / w) * Math.Sin(rad));
                var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TranslateTransform(w / 2f, h / 2f);
                    g.RotateTransform(angle);
                    g.ScaleTransform(zoom, zoom);
                    g.DrawImage(turned, -w / 2f, -h / 2f, w, h);
                }
                return bmp;
            }
        }

        private static RotateFlipType RotateFlipFor(int quarters, bool flipH, bool flipV)
        {
            // Flipping both ways is the same as a half turn.
            if (flipH && flipV) { quarters = (quarters + 2) % 4; flipH = flipV = false; }
            if (flipH)
                return quarters == 0 ? RotateFlipType.RotateNoneFlipX : quarters == 1 ? RotateFlipType.Rotate90FlipX
                     : quarters == 2 ? RotateFlipType.Rotate180FlipX : RotateFlipType.Rotate270FlipX;
            if (flipV)
                return quarters == 0 ? RotateFlipType.RotateNoneFlipY : quarters == 1 ? RotateFlipType.Rotate90FlipY
                     : quarters == 2 ? RotateFlipType.Rotate180FlipY : RotateFlipType.Rotate270FlipY;
            return quarters == 0 ? RotateFlipType.RotateNoneFlipNone : quarters == 1 ? RotateFlipType.Rotate90FlipNone
                 : quarters == 2 ? RotateFlipType.Rotate180FlipNone : RotateFlipType.Rotate270FlipNone;
        }

        /// <summary>Brightness, contrast, saturation and warmth in one colour matrix, then sharpening.</summary>
        private Bitmap ApplyTone(Bitmap src)
        {
            var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                if (IsIdentityTone())
                    g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height));
                else
                    using (var attrs = new ImageAttributes())
                    {
                        attrs.SetColorMatrix(new ColorMatrix(ToneMatrix()));
                        g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, attrs);
                    }
            }
            if (_sharpen.Value > 0) Sharpen(bmp, _sharpen.Value / 100f);
            return bmp;
        }

        private bool IsIdentityTone()
        {
            return _brightness.Value == 0 && _contrast.Value == 0 && _saturation.Value == 0 && _warmth.Value == 0;
        }

        /// <summary>
        /// GDI+ colour matrix (row vectors: out = in · M). Contrast pivots on mid-grey: out = (in − 0.5)·c + 0.5 + brightness.
        /// </summary>
        private float[][] ToneMatrix()
        {
            float b = _brightness.Value / 100f * BrightnessRange;
            float c = 1f + _contrast.Value / 100f;
            float s = 1f + _saturation.Value / 100f;
            float w = _warmth.Value / 100f * WarmthRange;

            // Saturation around the luminance (weights for linear RGB, as GDI+ samples use).
            const float lr = 0.3086f, lg = 0.6094f, lb = 0.0820f;
            float[][] sat =
            {
                new[] { (1 - s) * lr + s, (1 - s) * lr, (1 - s) * lr, 0f, 0f },
                new[] { (1 - s) * lg, (1 - s) * lg + s, (1 - s) * lg, 0f, 0f },
                new[] { (1 - s) * lb, (1 - s) * lb, (1 - s) * lb + s, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { 0f, 0f, 0f, 0f, 1f },
            };
            float t = 0.5f * (1 - c) + b;
            float[][] contrast =
            {
                new[] { c, 0f, 0f, 0f, 0f },
                new[] { 0f, c, 0f, 0f, 0f },
                new[] { 0f, 0f, c, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { t, t, t, 0f, 1f },
            };
            float[][] warm =
            {
                new[] { 1f + w, 0f, 0f, 0f, 0f },
                new[] { 0f, 1f, 0f, 0f, 0f },
                new[] { 0f, 0f, 1f - w, 0f, 0f },
                new[] { 0f, 0f, 0f, 1f, 0f },
                new[] { 0f, 0f, 0f, 0f, 1f },
            };
            return Multiply(Multiply(sat, contrast), warm);
        }

        private static float[][] Multiply(float[][] a, float[][] b)
        {
            var r = new float[5][];
            for (int i = 0; i < 5; i++)
            {
                r[i] = new float[5];
                for (int j = 0; j < 5; j++)
                {
                    float sum = 0;
                    for (int k = 0; k < 5; k++) sum += a[i][k] * b[k][j];
                    r[i][j] = sum;
                }
            }
            return r;
        }

        /// <summary>3×3 sharpen (centre 1 + 4a, edges −a) on the colour channels, in place. Alpha is left alone.</summary>
        private static void Sharpen(Bitmap bmp, float amount)
        {
            int w = bmp.Width, h = bmp.Height;
            if (w < 3 || h < 3) return;
            var rect = new Rectangle(0, 0, w, h);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                var src = new byte[stride * h];
                Marshal.Copy(data.Scan0, src, 0, src.Length);
                var dst = (byte[])src.Clone();
                float centre = 1f + 4f * amount;

                for (int y = 1; y < h - 1; y++)
                {
                    int row = y * stride;
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = row + x * 4;
                        for (int ch = 0; ch < 3; ch++)
                        {
                            int p = i + ch;
                            float v = src[p] * centre
                                    - amount * (src[p - 4] + src[p + 4] + src[p - stride] + src[p + stride]);
                            dst[p] = (byte)(v < 0 ? 0 : v > 255 ? 255 : v + 0.5f);
                        }
                    }
                }
                Marshal.Copy(dst, 0, data.Scan0, dst.Length);
            }
            finally { bmp.UnlockBits(data); }
        }

        /// <summary>Copy of <paramref name="src"/> inside <paramref name="crop"/> (pixels of src); the whole photo when the frame is empty.</summary>
        private static Bitmap CropTo(Bitmap src, RectangleF crop)
        {
            Rectangle area = Rectangle.Round(crop);
            area.Intersect(new Rectangle(0, 0, src.Width, src.Height));
            if (area.Width < 1 || area.Height < 1) area = new Rectangle(0, 0, src.Width, src.Height);

            var cropped = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(cropped))
                g.DrawImage(src, new Rectangle(0, 0, area.Width, area.Height), area, GraphicsUnit.Pixel);
            return cropped;
        }

        /// <summary>A new bitmap with the backdrop replaced, or a plain copy for Keep.</summary>
        private Bitmap ApplyBackground(Bitmap src)
        {
            if (_rdoKeep.Checked) return new Bitmap(src);
            Color fill = _rdoBlue.Checked ? IdBlue : _rdoTransparent.Checked ? Color.Transparent : Color.White;
            return BackgroundRemover.Remove(src, _tolerance.Value, fill);
        }

        private static int LumaHistogram(Bitmap bmp, int[] hist)
        {
            int w = bmp.Width, h = bmp.Height, total = 0;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var px = new byte[data.Stride * h];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                for (int y = 0; y < h; y++)
                    for (int x = 0, i = y * data.Stride; x < w; x++, i += 4)
                    {
                        if (px[i + 3] < 128) continue;   // skip see-through pixels
                        hist[(px[i + 2] * 77 + px[i + 1] * 150 + px[i] * 29) >> 8]++;
                        total++;
                    }
            }
            finally { bmp.UnlockBits(data); }
            return total;
        }

        private static int Percentile(int[] hist, int total, float p)
        {
            long want = (long)(total * p), seen = 0;
            for (int v = 0; v < 256; v++)
            {
                seen += hist[v];
                if (seen > want) return v;
            }
            return 255;
        }

        // ===================== Save / Restore =====================
        /// <summary>
        /// Backs up the original into "_original\" (first time only, so editing again never loses it) and writes
        /// {StudentId}.png at full resolution. PNG keeps transparency and is lossless for the card print.
        /// </summary>
        private void Save()
        {
            string target;
            Cursor = Cursors.WaitCursor;
            try
            {
                using (Bitmap result = RenderFull())
                    target = PhotoDresser.SaveEdited(_photoFolder, _studentId, _sourcePath, result);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                AppDialog.Show(this, "Could not save the photo:\n\n" + ex.Message +
                    "\n\nIf the photo is open in another program, close it and try again.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Cursor = Cursors.Default;

            RememberClothes();
            SavedPath = target;
            DialogResult = DialogResult.OK;
        }

        private void Restore()
        {
            try
            {
                SavedPath = BackgroundRemovalForm.RestoreOriginal(_photoFolder, _studentId);
                Restored = SavedPath != null;
            }
            catch (Exception ex)
            {
                AppDialog.Show(this, "Could not restore the original photo:\n\n" + ex.Message, Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: DialogResult = DialogResult.Cancel; return true;
                case Keys.Control | Keys.S: Save(); return true;
                case Keys.Control | Keys.L: Turn(3); return true;
                case Keys.Control | Keys.R: Turn(1); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _debounce.Dispose();
                _tip.Dispose();
                _cropView.Image = null;
                if (_picResult.Image != null) _picResult.Image.Dispose();
                if (_work != null) _work.Dispose();
                if (_geoSmall != null) _geoSmall.Dispose();
                if (_clothes != null) _clothes.Dispose();
                _checker.Dispose();
                _small.Dispose();
                _full.Dispose();
            }
            base.Dispose(disposing);
        }

        // ===================== Slider row =====================
        /// <summary>Name, track bar and value on one row. Double-click the name to put the default back.</summary>
        private sealed class Slider : TableLayoutPanel
        {
            /// <summary>While above 0, sliders change without raising <see cref="Changed"/> (bulk resets).</summary>
            public static int Quiet;

            private readonly TrackBar _bar;
            private readonly Label _value;
            private readonly Func<int, string> _format;
            private readonly int _default;

            public readonly Label NameLabel;
            public event EventHandler Changed;

            public Slider(string name, int min, int max, Func<int, string> format, int defaultValue = 0)
            {
                _format = format;
                _default = Math.Max(min, Math.Min(max, defaultValue));
                Dock = DockStyle.Top;
                AutoSize = true;
                ColumnCount = 3;
                RowCount = 1;
                Margin = new Padding(0, 0, 0, 2);
                ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104f));
                ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46f));

                NameLabel = new Label
                {
                    Text = name, AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                    Margin = new Padding(0, 0, 4, 0), Cursor = Cursors.Hand
                };
                NameLabel.DoubleClick += (s, e) => Reset();
                _bar = new TrackBar
                {
                    Minimum = min, Maximum = max, Value = _default, TickStyle = TickStyle.None, AutoSize = false, Height = 30,
                    SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 20), Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 0)
                };
                _value = new Label { AutoSize = true, Margin = new Padding(2, 8, 0, 0), ForeColor = Theme.TextSoft };
                _bar.ValueChanged += (s, e) =>
                {
                    _value.Text = _format(_bar.Value);
                    if (Quiet == 0 && Changed != null) Changed(this, EventArgs.Empty);
                };

                Controls.Add(NameLabel, 0, 0);
                Controls.Add(_bar, 1, 0);
                Controls.Add(_value, 2, 0);
                _value.Text = _format(_default);
            }

            public int Value
            {
                get { return _bar.Value; }
                set { _bar.Value = Math.Max(_bar.Minimum, Math.Min(_bar.Maximum, value)); }
            }

            public void Reset() { Value = _default; }

            protected override void OnEnabledChanged(EventArgs e)
            {
                base.OnEnabledChanged(e);
                NameLabel.ForeColor = Enabled ? Theme.TextMain : Theme.TextMuted;
                _value.ForeColor = Enabled ? Theme.TextSoft : Theme.TextMuted;
            }
        }
    }
}
