using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Clothes on the Edit Photo page: a picture of clothes (a suit, a uniform…) uploaded once and put over the finished photo.
    /// Uploaded pictures are kept by <see cref="ClothesLibrary"/>, so they stay in the list for every student.
    /// A picture with a white backdrop (a .jpg) has the white taken out from its edges; a cut-out .png can keep it.
    /// With "Fit to the student automatically" the clothes are sized and placed on the head and neck the page finds
    /// (<see cref="PhotoDresser.Fit"/>); moving them by hand turns that off. The clothes are drawn last, over the new background.
    /// The last clothes and how they were placed are remembered in the settings, so a whole class can get the same suit.
    /// </summary>
    public partial class PhotoEditorForm
    {
        private readonly AppSettings _settings;
        private ComboBox _cmbClothes;
        private PillButton _btnClothesDelete;
        private CheckBox _chkClothesWhite, _chkClothesAuto;
        private Label _lblClothesFit;
        private Slider _clothesTolerance, _clothesSize, _clothesX, _clothesY;
        private Bitmap _clothes;                          // the chosen picture with its backdrop taken out; null = no clothes
        private bool _clothesDirty;                       // _clothes must be made again before the next result
        private bool _fillingClothes;                     // the list is being filled: not a choice of the user

        private bool _dragging;
        private Point _dragFrom;
        private int _dragX, _dragY;

        // ===================== Tools =====================
        private void BuildClothesTools(TableLayoutPanel tools)
        {
            tools.Controls.Add(Section("Clothes"));

            _cmbClothes = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, Margin = new Padding(0, 2, 0, 6) };
            _cmbClothes.SelectedIndexChanged += (s, e) => { if (!_fillingClothes) ClothesChosen(); };
            _tip.SetTip(_cmbClothes, "Clothes put over the photo. Upload… adds a picture to the list");
            tools.Controls.Add(_cmbClothes);

            var row = Row();
            row.Controls.Add(Tool("Upload…", "Add a picture of clothes (PNG or JPG), e.g. a suit on a white background", UploadClothes));
            _btnClothesDelete = Tool("Delete", "Take the chosen clothes off the list (student photos already saved keep them)", DeleteClothes);
            row.Controls.Add(_btnClothesDelete);
            tools.Controls.Add(row);

            _chkClothesAuto = new CheckBox { Text = "Fit to the student automatically", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 2) };
            _tip.SetTip(_chkClothesAuto, "Find the head and neck and size and place the clothes to match. Moving the clothes by hand turns it off");
            _chkClothesAuto.CheckedChanged += (s, e) => { if (_chkClothesAuto.Checked) Schedule(false); else _lblClothesFit.Text = ""; };
            tools.Controls.Add(_chkClothesAuto);
            _lblClothesFit = new Label { AutoSize = true, ForeColor = Theme.Warning, Margin = new Padding(0, 0, 0, 4), MaximumSize = new Size(290, 0) };
            tools.Controls.Add(_lblClothesFit);

            _clothesSize = new Slider("Size", 40, 300, v => v + "%", 100);
            _clothesX = new Slider("Move ↔", -60, 60, v => (v > 0 ? "+" : "") + v + "%");
            _clothesY = new Slider("Move ↕", -80, 80, v => (v > 0 ? "+" : "") + v + "%");
            foreach (Slider sl in new[] { _clothesSize, _clothesX, _clothesY })
            {
                _tip.SetTip(sl.NameLabel, "Drag the clothes on the result to move them. Double-click the name to set it back");
                sl.Changed += (s, e) => { _chkClothesAuto.Checked = false; Schedule(false); };
                tools.Controls.Add(sl);
            }

            _chkClothesWhite = new CheckBox { Text = "Remove white background", AutoSize = true, Checked = true, Margin = new Padding(0, 6, 0, 2) };
            _tip.SetTip(_chkClothesWhite, "Take the white around the clothes out. Untick it for a cut-out PNG that has no backdrop");
            _chkClothesWhite.CheckedChanged += (s, e) => { _clothesDirty = true; UpdateClothesUi(); Schedule(false); };
            tools.Controls.Add(_chkClothesWhite);

            _clothesTolerance = new Slider("Tolerance", 4, 120, v => v.ToString(), PhotoDresser.DefaultTolerance);
            _tip.SetTip(_clothesTolerance.NameLabel, "Raise it if white is left around the clothes; lower it if the shirt or collar disappears");
            _clothesTolerance.Changed += (s, e) => { _clothesDirty = true; Schedule(false); };
            tools.Controls.Add(_clothesTolerance);

            // Drag the clothes on the result.
            _picResult.MouseDown += (s, e) =>
            {
                if (_clothes == null || e.Button != MouseButtons.Left) return;
                _dragging = true;
                _dragFrom = e.Location;
                _dragX = _clothesX.Value;
                _dragY = _clothesY.Value;
            };
            _picResult.MouseMove += (s, e) =>
            {
                _picResult.Cursor = _clothes != null ? Cursors.SizeAll : Cursors.Default;
                if (!_dragging) return;
                SizeF shown = ShownResultSize();
                if (shown.Width < 1 || shown.Height < 1) return;
                int x = _dragX + (int)Math.Round((e.X - _dragFrom.X) * 100f / shown.Width);
                int y = _dragY + (int)Math.Round((e.Y - _dragFrom.Y) * 100f / shown.Height);
                if (x == _clothesX.Value && y == _clothesY.Value) return;
                _chkClothesAuto.Checked = false;
                Slider.Quiet++;   // one redraw for both sliders
                try { _clothesX.Value = x; _clothesY.Value = y; }
                finally { Slider.Quiet--; }
                UpdateResult();
            };
            _picResult.MouseUp += (s, e) => _dragging = false;
        }

        /// <summary>On-screen size of the result picture (the picture box zooms it to fit).</summary>
        private SizeF ShownResultSize()
        {
            Image img = _picResult.Image;
            if (img == null) return SizeF.Empty;
            float scale = Math.Min((float)_picResult.ClientSize.Width / img.Width, (float)_picResult.ClientSize.Height / img.Height);
            return new SizeF(img.Width * scale, img.Height * scale);
        }

        private void UpdateClothesUi()
        {
            bool on = _cmbClothes.SelectedIndex > 0;
            _btnClothesDelete.Enabled = on;
            _clothesSize.Enabled = _clothesX.Enabled = _clothesY.Enabled = _chkClothesWhite.Enabled = _chkClothesAuto.Enabled = on;
            _clothesTolerance.Enabled = on && _chkClothesWhite.Checked;
            if (!on) _lblClothesFit.Text = "";
        }

        private void FillClothesList(string select)
        {
            _fillingClothes = true;
            try { ClothesLibrary.Fill(_cmbClothes, select); }
            finally { _fillingClothes = false; }
        }

        private void ClothesChosen()
        {
            _clothesDirty = true;
            UpdateClothesUi();
            UpdateResult();
        }

        /// <summary>Upload…: adds a picture to the list and puts it on, fitted to the student.</summary>
        private void UploadClothes()
        {
            string name = ClothesLibrary.Upload(this, Text);
            if (name == null) return;

            // The white is taken out unless the picture is a PNG with see-through parts already.
            Slider.Quiet++;
            try
            {
                foreach (Slider sl in new[] { _clothesSize, _clothesX, _clothesY, _clothesTolerance }) sl.Reset();
                _chkClothesWhite.Checked = !ClothesLibrary.HasTransparency(name);
                _chkClothesAuto.Checked = true;
            }
            finally { Slider.Quiet--; }
            FillClothesList(name);
            ClothesChosen();
        }

        private void DeleteClothes()
        {
            string name = ClothesLibrary.Chosen(_cmbClothes);
            if (name == null || !ClothesLibrary.Delete(this, name, Text)) return;
            FillClothesList(null);
            ClothesChosen();
        }

        // ===================== Settings =====================
        /// <summary>Starts with the clothes and placing used last (none when the page has no settings).</summary>
        private void LoadClothesSettings()
        {
            using (SuspendUpdates())
            {
                if (_settings != null)
                {
                    _clothesSize.Value = _settings.PhotoClothesSize > 0 ? _settings.PhotoClothesSize : 100;
                    _clothesX.Value = _settings.PhotoClothesX;
                    _clothesY.Value = _settings.PhotoClothesY;
                    _clothesTolerance.Value = _settings.PhotoClothesTolerance > 0 ? _settings.PhotoClothesTolerance : PhotoDresser.DefaultTolerance;
                    _chkClothesWhite.Checked = !_settings.PhotoClothesKeepWhite;
                    _chkClothesAuto.Checked = !_settings.PhotoClothesFixedPlace;
                }
                FillClothesList(_settings == null ? null : _settings.PhotoClothes);
            }
            _clothesDirty = true;
            UpdateClothesUi();
        }

        /// <summary>Saved with the photo: the next student (and Add Clothes to Photos) starts with the same clothes.</summary>
        private void RememberClothes()
        {
            if (_settings == null) return;
            _settings.PhotoClothes = ClothesLibrary.Chosen(_cmbClothes) ?? "";
            _settings.PhotoClothesSize = _clothesSize.Value;
            _settings.PhotoClothesX = _clothesX.Value;
            _settings.PhotoClothesY = _clothesY.Value;
            _settings.PhotoClothesTolerance = _clothesTolerance.Value;
            _settings.PhotoClothesKeepWhite = !_chkClothesWhite.Checked;
            _settings.PhotoClothesFixedPlace = !_chkClothesAuto.Checked;
        }

        /// <summary>Reset All: no clothes, default size and place.</summary>
        private void ResetClothes()
        {
            foreach (Slider sl in new[] { _clothesSize, _clothesX, _clothesY, _clothesTolerance }) sl.Reset();
            _chkClothesWhite.Checked = true;
            _chkClothesAuto.Checked = true;
            FillClothesList(null);
            _clothesDirty = true;
            UpdateClothesUi();
        }

        // ===================== Drawing =====================
        /// <summary>Loads the chosen picture again and takes its white backdrop out (only when something about it changed).</summary>
        private void PrepareClothes()
        {
            if (!_clothesDirty) return;
            _clothesDirty = false;
            if (_clothes != null) { _clothes.Dispose(); _clothes = null; }

            string name = ClothesLibrary.Chosen(_cmbClothes);
            if (name == null) return;
            string path = Path.Combine(AppSettings.ClothesFolder, name);
            if (File.Exists(path)) _clothes = PhotoDresser.LoadClothes(path, _chkClothesWhite.Checked, _clothesTolerance.Value);
        }

        /// <summary>
        /// Draws the clothes over <paramref name="photo"/>. <paramref name="fit"/> = the live result: when auto fit is on, the
        /// clothes are fitted to the head on it first and the sliders follow. The saved photo uses the sliders as they are.
        /// </summary>
        private void DrawClothes(Bitmap photo, bool fit = false)
        {
            PrepareClothes();
            if (_clothes == null) return;

            if (fit && _chkClothesAuto.Checked)
            {
                ClothesFit f = PhotoDresser.Fit(photo, _clothes);
                _lblClothesFit.Text = f == null ? Lang.T("The head was not found: place the clothes by hand.") : "";
                if (f != null)
                {
                    Slider.Quiet++;
                    try
                    {
                        _clothesSize.Value = f.SizePct;
                        _clothesX.Value = f.XPct;
                        _clothesY.Value = f.YPct;
                    }
                    finally { Slider.Quiet--; }
                }
            }
            PhotoDresser.Draw(photo, _clothes, _clothesSize.Value, _clothesX.Value, _clothesY.Value);
        }
    }
}
