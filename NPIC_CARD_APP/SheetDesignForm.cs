using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Page Design…" of a Card sheet design (Design Preview → Card sheet, Ctrl+D): paper and orientation, margins, how the
    /// cards are arranged (front and back side by side, one under the other, or on separate pages for double-sided
    /// printing), cards across and down, gaps, cut marks, and the title, subtitle, footer and captions with their sizes.
    /// The sheet on the right follows every change, with the students of the preview window.
    /// Works on a copy: Save returns it in <see cref="Result"/>, Cancel / Esc leave the design untouched.
    /// </summary>
    internal class SheetDesignForm : ModalForm
    {
        private readonly AppSettings _settings;
        private readonly string _id, _cardDesignName;
        private readonly SizeF _cardMm;
        private readonly IList<Student> _students;
        private readonly bool _back, _marks;

        private readonly TableLayoutPanel _grid;
        private int _row;
        private readonly TextBox _name, _title, _subtitle, _footer, _caption, _backCaption;
        private readonly ComboBox _paper, _orientation, _backs, _flip;
        private readonly NumericUpDown _top, _bottom, _left, _right, _cols, _rows, _gapX, _gapY, _pairGap,
            _markLength, _markOffset, _titleSize, _textSize, _captionSize;
        private readonly CheckBox _chkCenter;

        private readonly PdfExportForm.SheetCanvas _canvas;
        private readonly Label _info;
        private readonly Timer _previewTimer;
        private List<PdfExportForm.SheetPage> _pages = new List<PdfExportForm.SheetPage>();
        private int _page;
        private bool _showing;

        /// <summary>The edited design after Save (DialogResult.OK).</summary>
        public SheetPageDesign Result { get; private set; }

        /// <param name="settings">For the names of the other designs (a name must be unique).</param>
        /// <param name="design">The saved design to change, or a new copy (<paramref name="isNew"/>).</param>
        /// <param name="isNew">True for a copy that is not saved yet (from a built-in design or "New design").</param>
        /// <param name="cardMm">Card size on paper, turned like the card design.</param>
        /// <param name="students">Students shown in the preview (a sample student when there are none).</param>
        /// <param name="cardImage">Card pictures for the preview (those of the Design Preview window).</param>
        /// <param name="back">Back side shown, as in the Design Preview window.</param>
        /// <param name="marks">Cut marks shown, as in the Design Preview window.</param>
        /// <param name="cardDesignName">Card design name, for [design].</param>
        public SheetDesignForm(AppSettings settings, SheetPageDesign design, bool isNew, SizeF cardMm, IList<Student> students,
            Func<PdfExportForm.SheetCard, Image> cardImage, bool back, bool marks, string cardDesignName)
        {
            _settings = settings;
            SheetPageDesign current = design ?? new SheetPageDesign();
            _id = current.Id;
            _cardMm = cardMm;
            _students = students != null && students.Count > 0 ? students : new List<Student> { PdfExportForm.SampleStudent() };
            _back = back;
            _marks = marks;
            _cardDesignName = cardDesignName ?? "";

            Text = "Sheet Design";
            Subtitle = "Card sheet: paper, margins, how the cards are arranged, cut marks and the texts on the sheet";
            Glyph = Theme.IcoDocument;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(1140, work.Width), Math.Min(800, work.Height));
            MinimumSize = new Size(Math.Min(860, work.Width), Math.Min(560, work.Height));

            _grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, BackColor = Theme.Surface,
                Padding = new Padding(22, 10, 12, 10)
            };
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            // ---- Design name ----
            Section("Design");
            _name = Box(260);
            _name.Text = current.DisplayName;
            _name.MaxLength = 80;
            Row("Name", _name);
            if (isNew) Hint("A new design: Save adds it to My designs. The built-in designs stay as they are.");

            // ---- Paper ----
            Section("Paper");
            _paper = Combo(SheetPageDesign.PaperNames);
            _orientation = Combo(new[] { Lang.T("Portrait"), Lang.T("Landscape") });
            Row("Paper size", Pair(_paper, "Orientation", _orientation));
            _top = Number(0m, (decimal)SheetPageDesign.MaxMarginMm, 0.5m, 1);
            _bottom = Number(0m, (decimal)SheetPageDesign.MaxMarginMm, 0.5m, 1);
            _left = Number(0m, (decimal)SheetPageDesign.MaxMarginMm, 0.5m, 1);
            _right = Number(0m, (decimal)SheetPageDesign.MaxMarginMm, 0.5m, 1);
            Row("Margin top (mm)", Pair(_top, "Bottom", _bottom));
            Row("Margin left (mm)", Pair(_left, "Right", _right));

            // ---- Cards ----
            Section("Cards");
            _backs = Combo(new[]
            {
                Lang.T("Side by side"), Lang.T("Back under the front"), Lang.T("Double-sided: backs on the next page")
            });
            _backs.Width = 300;
            Row("Front and back", _backs);
            _flip = Combo(new[] { Lang.T("Mirrored left ↔ right (flip on long edge)"), Lang.T("Mirrored top ↔ bottom (flip on short edge)") });
            _flip.Width = 300;
            Row("Back pages", _flip);
            _cols = Number(0m, SheetPageDesign.MaxGrid, 1m, 0);
            _rows = Number(0m, SheetPageDesign.MaxGrid, 1m, 0);
            Row("Cards across", Pair(_cols, "Down", _rows));
            Hint("0 = as many as fit. A number larger than what fits is lowered to fit.");
            _gapX = Number(0m, (decimal)SheetPageDesign.MaxGapMm, 0.5m, 1);
            _gapY = Number(0m, (decimal)SheetPageDesign.MaxGapMm, 0.5m, 1);
            Row("Gap across (mm)", Pair(_gapX, "Down", _gapY));
            _pairGap = Number(0m, (decimal)SheetPageDesign.MaxGapMm, 0.5m, 1);
            Row("Front to back (mm)", _pairGap);
            _chkCenter = new CheckBox
            {
                Text = Lang.T("Centre the cards on the page from top to bottom"), AutoSize = true, ForeColor = Theme.TextMain,
                BackColor = Theme.Surface
            };
            Row("", _chkCenter);

            // ---- Cut marks ----
            Section("Cut marks");
            _markLength = Number(0.5m, (decimal)SheetPageDesign.MaxMarkMm, 0.1m, 1);
            _markOffset = Number(0m, (decimal)SheetPageDesign.MaxMarkMm, 0.1m, 1);
            Row("Length (mm)", Pair(_markLength, "Distance from card", _markOffset));
            Hint("Cut marks are turned on and off with the Cut marks box of the Design Preview window.");

            // ---- Text ----
            Section("Text");
            _title = Box(340);
            _subtitle = Box(340);
            _footer = Box(340);
            _caption = Box(340);
            _backCaption = Box(340);
            Row("Title", _title);
            Row("Subtitle", _subtitle);
            Row("Footer", _footer);
            Row("Above each front", _caption);
            Row("Above each back", _backCaption);
            _titleSize = Number((decimal)SheetPageDesign.MinTextPt, (decimal)SheetPageDesign.MaxTextPt, 0.5m, 1);
            _textSize = Number((decimal)SheetPageDesign.MinTextPt, (decimal)SheetPageDesign.MaxTextPt, 0.5m, 1);
            _captionSize = Number((decimal)SheetPageDesign.MinTextPt, (decimal)SheetPageDesign.MaxTextPt, 0.5m, 1);
            Row("Title size (pt)", Pair(_titleSize, "Text", Pair(_textSize, "Captions", _captionSize)));
            Hint(Lang.T("Title, subtitle and footer: [design]  [total]  [size]  [date]  [page]  [pages]") + "\n" +
                 Lang.T("Captions: [id]  [name]  [name kh]  [name en]  [no]") + "\n" +
                 Lang.T("An empty text is not printed and leaves no space. Double-sided back pages carry only the cards."));
            _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // filler so the last row is not stretched

            // ---- Preview (right) ----
            var preview = new Panel { Dock = DockStyle.Right, Width = Math.Max(360, Size.Width * 44 / 100), BackColor = Theme.AppBack };
            _canvas = new PdfExportForm.SheetCanvas { Dock = DockStyle.Fill, CardImage = cardImage, EmptyText = "" };
            _canvas.MouseWheel += (s, e) => TurnPage(e.Delta < 0 ? 1 : -1);
            _canvas.MouseEnter += (s, e) => _canvas.Focus();
            _info = new Label
            {
                Dock = DockStyle.Bottom, Height = 46, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true,
                Padding = new Padding(12, 0, 8, 0), BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextSoft, UseMnemonic = false
            };
            preview.Controls.Add(_canvas);
            preview.Controls.Add(_info);

            // ---- Footer: Reset on the left, Cancel / Save on the right ----
            var footer = ModalUi.Footer();
            Button save = ModalUi.Button("Save", PillKind.Primary, (s, e) => SaveAndClose());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary);
            cancel.DialogResult = DialogResult.Cancel;
            Button reset = ModalUi.Button("Reset to Standard", PillKind.Ghost, (s, e) => ShowDesign(new SheetPageDesign()));
            reset.Margin = new Padding(0, 0, 24, 0);
            new ToolTip().SetToolTip(reset, Lang.T("A4 portrait, front and back side by side, a title, captions and the page number"));
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            footer.Controls.Add(reset);

            Controls.Add(_grid);
            Controls.Add(new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Theme.Border });
            Controls.Add(preview);
            Controls.Add(footer);
            CancelButton = cancel;
            KeyPreview = true;

            // Every change redraws the sheet a moment later
            _previewTimer = new Timer { Interval = 150 };
            _previewTimer.Tick += (s, e) =>
            {
                _previewTimer.Stop();
                UpdatePreview();
            };
            foreach (NumericUpDown n in new[] { _top, _bottom, _left, _right, _cols, _rows, _gapX, _gapY, _pairGap, _markLength,
                         _markOffset, _titleSize, _textSize, _captionSize })
                n.ValueChanged += (s, e) => Changed();
            foreach (ComboBox c in new[] { _paper, _orientation, _backs, _flip }) c.SelectedIndexChanged += (s, e) => Changed();
            foreach (TextBox t in new[] { _title, _subtitle, _footer, _caption, _backCaption }) t.TextChanged += (s, e) => Changed();
            _chkCenter.CheckedChanged += (s, e) => Changed();

            ShowDesign(current);
        }

        /// <summary>Shows a design in the controls.</summary>
        private void ShowDesign(SheetPageDesign d)
        {
            _showing = true;
            try
            {
                _paper.SelectedItem = d.PaperName;
                _orientation.SelectedIndex = d.Landscape ? 1 : 0;
                float[] mm = d.MarginsMm;   // left, top, right, bottom
                _left.Value = Dec(mm[0], _left);
                _top.Value = Dec(mm[1], _top);
                _right.Value = Dec(mm[2], _right);
                _bottom.Value = Dec(mm[3], _bottom);
                _backs.SelectedIndex = (int)d.Backs >= 0 && (int)d.Backs < _backs.Items.Count ? (int)d.Backs : 0;
                _flip.SelectedIndex = d.DuplexFlipVertical ? 1 : 0;
                _cols.Value = d.ColumnCount;
                _rows.Value = d.RowCount;
                _gapX.Value = Dec(d.GapXMm, _gapX);
                _gapY.Value = Dec(d.GapYMm, _gapY);
                _pairGap.Value = Dec(d.PairGapMm, _pairGap);
                _chkCenter.Checked = d.CenterVertically;
                _markLength.Value = Dec(d.MarkLengthMm, _markLength);
                _markOffset.Value = Dec(d.MarkOffsetMm, _markOffset);
                _title.Text = d.TitleText;
                _subtitle.Text = d.SubtitleText;
                _footer.Text = d.FooterText;
                _caption.Text = d.CaptionText;
                _backCaption.Text = d.BackCaptionText;
                _titleSize.Value = Dec(d.TitlePt, _titleSize);
                _textSize.Value = Dec(d.TextPt, _textSize);
                _captionSize.Value = Dec(d.CaptionPt, _captionSize);
            }
            finally
            {
                _showing = false;
            }
            _page = 0;
            UpdatePreview();
        }

        /// <summary>The design as set in the controls (not checked).</summary>
        private SheetPageDesign ReadDesign()
        {
            return new SheetPageDesign
            {
                Id = _id,
                Name = _name.Text.Trim(),
                Paper = (string)_paper.SelectedItem ?? "A4",
                Landscape = _orientation.SelectedIndex == 1,
                MarginTop = (float)_top.Value,
                MarginBottom = (float)_bottom.Value,
                MarginLeft = (float)_left.Value,
                MarginRight = (float)_right.Value,
                Backs = (SheetBackPlacement)Math.Max(0, _backs.SelectedIndex),
                DuplexFlipVertical = _flip.SelectedIndex == 1,
                Columns = (int)_cols.Value,
                Rows = (int)_rows.Value,
                GapX = (float)_gapX.Value,
                GapY = (float)_gapY.Value,
                PairGap = (float)_pairGap.Value,
                CenterVertically = _chkCenter.Checked,
                MarkLength = (float)_markLength.Value,
                MarkOffset = (float)_markOffset.Value,
                Title = _title.Text.Trim(),
                Subtitle = _subtitle.Text.Trim(),
                Footer = _footer.Text.Trim(),
                Caption = _caption.Text.Trim(),
                BackCaption = _backCaption.Text.Trim(),
                TitleSize = (float)_titleSize.Value,
                TextSize = (float)_textSize.Value,
                CaptionSize = (float)_captionSize.Value
            };
        }

        private void SaveAndClose()
        {
            string name = _name.Text.Trim();
            if (name.Length == 0 || SheetDesigns.UniqueName(_settings, name, _id) != name)
            {
                AppDialog.Show(this, Lang.T(name.Length == 0 ? "Give the design a name." : "Another design already has this name."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _name.Focus();
                _name.SelectAll();
                return;
            }

            SheetPageDesign d = ReadDesign();
            // Must work with and without the back side (the Back side box can be changed later)
            if (!PdfExportForm.MeasureSheet(d, _cardMm, true).Fits || !PdfExportForm.MeasureSheet(d, _cardMm, false).Fits)
            {
                AppDialog.Show(this, Lang.T("The cards do not fit inside the margins. Make the margins, gaps or texts smaller, or choose a larger paper."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Result = d;
            DialogResult = DialogResult.OK;
            Close();
        }

        // ===================== Preview =====================

        private void Changed()
        {
            if (_showing) return;
            _flip.Enabled = _backs.SelectedIndex == (int)SheetBackPlacement.Duplex;
            _pairGap.Enabled = !_flip.Enabled;
            _previewTimer.Stop();
            _previewTimer.Start();
        }

        private void UpdatePreview()
        {
            _flip.Enabled = _backs.SelectedIndex == (int)SheetBackPlacement.Duplex;
            _pairGap.Enabled = !_flip.Enabled;

            SheetPageDesign d = ReadDesign();
            PdfExportForm.SheetGrid g = PdfExportForm.MeasureSheet(d, _cardMm, _back);
            _pages = PdfExportForm.SheetLayout(d, _cardMm, _students, _back, _marks, _cardDesignName);
            if (_page >= _pages.Count) _page = 0;
            _canvas.Page = _pages.Count > 0 ? _pages[_page] : null;

            string text;
            if (!g.Fits)
            {
                text = Lang.T("The cards do not fit inside the margins. Make the margins, gaps or texts smaller, or choose a larger paper.");
                _info.ForeColor = Theme.Danger;
            }
            else
            {
                string what = _back && d.Backs != SheetBackPlacement.Duplex ? Lang.T("front + back pairs") : Lang.T("cards");
                text = Lang.F("{0} across × {1} down = {2} {3} per page", g.Cols, g.Rows, g.PerPage, what);
                if ((d.ColumnCount > g.FitCols && d.ColumnCount > 0) || (d.RowCount > g.FitRows && d.RowCount > 0))
                    text += "  ·  " + Lang.F("at most {0} × {1} fit", g.FitCols, g.FitRows);
                text += "\n" + Lang.F("Page {0} of {1}", _page + 1, _pages.Count) + "  ·  " + Lang.T("mouse wheel turns the pages");
                _info.ForeColor = Theme.TextSoft;
            }
            _info.Text = text;
        }

        private void TurnPage(int delta)
        {
            int next = Math.Max(0, Math.Min(_pages.Count - 1, _page + delta));
            if (next == _page) return;
            _page = next;
            UpdatePreview();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.PageDown: TurnPage(1); return true;
                case Keys.PageUp: TurnPage(-1); return true;
                case Keys.Control | Keys.S: SaveAndClose(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _previewTimer.Dispose();
            base.Dispose(disposing);
        }

        // ===================== Building the grid =====================

        private void Section(string title)
        {
            var label = new Label
            {
                Text = title, AutoSize = true, ForeColor = Theme.Accent, BackColor = Theme.Surface,
                Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, _row == 0 ? 6 : 16, 0, 4)
            };
            _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _grid.Controls.Add(label, 0, _row);
            _grid.SetColumnSpan(label, 2);
            _row++;
        }

        private void Row(string caption, Control control)
        {
            var label = new Label
            {
                Text = caption, AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface,
                Margin = new Padding(0, 8, 8, 0)
            };
            control.Margin = new Padding(0, 4, 0, 4);
            _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _grid.Controls.Add(label, 0, _row);
            _grid.Controls.Add(control, 1, _row);
            _row++;
        }

        private void Hint(string text)
        {
            var hint = new Label
            {
                Text = Lang.T(text), AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Theme.TextMuted,
                BackColor = Theme.Surface, Font = Theme.Small, Margin = new Padding(0, 0, 0, 4), UseMnemonic = false
            };
            _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _grid.Controls.Add(hint, 1, _row++);
        }

        /// <summary>"[first]   Second caption [second]" on one line.</summary>
        private static Control Pair(Control first, string secondCaption, Control second)
        {
            var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Surface };
            first.Margin = new Padding(0, 0, 14, 0);
            flow.Controls.Add(first);
            flow.Controls.Add(new Label
            {
                Text = secondCaption, AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface,
                Margin = new Padding(0, 4, 8, 0)
            });
            second.Margin = new Padding(0);
            flow.Controls.Add(second);
            return flow;
        }

        private static ComboBox Combo(string[] items)
        {
            var box = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain,
                FlatStyle = FlatStyle.Flat, MaxDropDownItems = 16
            };
            box.Items.AddRange(items.Cast<object>().ToArray());
            return box;
        }

        private static NumericUpDown Number(decimal min, decimal max, decimal step, int decimals)
        {
            return new NumericUpDown
            {
                Minimum = min, Maximum = max, Increment = step, DecimalPlaces = decimals, Width = 70,
                BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, TextAlign = HorizontalAlignment.Right
            };
        }

        private static TextBox Box(int width)
        {
            return new TextBox
            {
                Width = width, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font(Rendering.CardFonts.KhmerSiemreap, 9.5f)
            };
        }

        /// <summary>A value for a number box, kept within its range.</summary>
        private static decimal Dec(float v, NumericUpDown box)
        {
            decimal d = Math.Round((decimal)v, box.DecimalPlaces);
            return Math.Max(box.Minimum, Math.Min(box.Maximum, d));
        }
    }
}
