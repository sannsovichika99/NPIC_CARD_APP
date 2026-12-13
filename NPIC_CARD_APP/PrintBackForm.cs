using System;
using System.Drawing;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Print Back" popup: shows the card back (the same for every student) and asks how many copies to print.
    /// No student has to be selected. The main window does the printing, tray load by tray load; this page only picks
    /// <see cref="Copies"/>.
    /// </summary>
    public class PrintBackForm : ModalForm
    {
        public const int MaxCopies = 500;

        /// <summary>The "50 cards · 2 per tray load" shortcut.</summary>
        public const int QuickCopies = 50, QuickPerLoad = 2;

        /// <summary>Card counts offered in the Copies dropdown; any other number 1 … <see cref="MaxCopies"/> can be typed.</summary>
        private static readonly int[] CopyChoices = { 1, 2, 4, 10, 20, 30, 40, 50, 100, 200, 300, 400, 500 };

        private readonly ComboBox _copies;
        private readonly ComboBox _perLoadBox;
        private readonly Label _loads;
        private readonly CheckBox _noPrompt;
        private readonly PictureBox _preview;
        private readonly int _perLoad;

        /// <summary>Number of card backs to print (1 … <see cref="MaxCopies"/>), or 0 when the Copies box holds no valid number.</summary>
        public int Copies
        {
            get
            {
                int n;
                return int.TryParse(_copies.Text.Trim(), out n) && n >= 1 && n <= MaxCopies ? n : 0;
            }
        }

        /// <summary>Cards per tray load chosen here (1 … 4), or 0 = as Print setup (<see cref="_perLoad"/> for 2+ copies).</summary>
        public int PerLoad { get { return Math.Max(0, _perLoadBox.SelectedIndex); } }

        /// <summary>Start printing at once: no printer check warning and no "Tray load n of m" message before each tray load.</summary>
        public bool NoPrompt { get { return _noPrompt.Checked; } }

        /// <param name="settings">Card design and tray settings (the back is rendered from them).</param>
        /// <param name="suggested">Copies shown at first, e.g. the number of selected students.</param>
        /// <param name="perLoad">Cards per tray load when printing 2 or more (1 … 4, see CardPrinter.CardsPerLoad).</param>
        public PrintBackForm(AppSettings settings, int suggested, int perLoad)
        {
            _perLoad = Math.Max(1, Math.Min(AppSettings.MaxSlots, perLoad));

            Text = "Print Back";
            Subtitle = "The back is the same for every student — no student needs to be selected";
            Glyph = Theme.IcoPrint;
            Resizable = false;
            Size = new Size(520, 545);
            KeyPreview = true;

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(22, 14, 22, 0), BackColor = Theme.Surface
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 220f));
            for (int i = 0; i < 5; i++) body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // ---- Back preview (as designed, not turned for the tray) ----
            _preview = new PictureBox
            {
                Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.SurfaceAlt,
                Margin = new Padding(0, 0, 0, 12)
            };
            try { _preview.Image = CardRenderer.RenderBack(settings); }
            catch (Exception ex)
            {
                // A broken design must not hide the popup: printing will report the same error.
                _preview.Image = null;
                Subtitle = Lang.F("Preview error: {0}", ex.Message);
            }
            body.Controls.Add(_preview, 0, 0);

            // ---- Copies ----
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 4), BackColor = Theme.Surface };
            row.Controls.Add(new Label
            {
                Text = "Copies", AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface,
                Margin = new Padding(0, 7, 10, 0)
            });
            // Pick 50 (or another common count) from the list, or type any number 1 … MaxCopies.
            _copies = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown, Width = 90, MaxLength = 3, MaxDropDownItems = CopyChoices.Length,
                Margin = new Padding(0, 4, 10, 3)
            };
            foreach (int n in CopyChoices) _copies.Items.Add(n.ToString());
            _copies.Text = Math.Max(1, Math.Min(MaxCopies, suggested)).ToString();
            _copies.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
            _copies.TextChanged += (s, e) => UpdateLoads();
            _copies.SelectedIndexChanged += (s, e) => UpdateLoads();
            row.Controls.Add(_copies);
            _loads = new Label
            {
                AutoSize = true, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, Margin = new Padding(0, 7, 0, 0)
            };
            row.Controls.Add(_loads);
            body.Controls.Add(row, 0, 1);

            // ---- Cards per tray load (only as many as the tray can take) + the 50 × 2 shortcut ----
            var slotRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 4), BackColor = Theme.Surface };
            slotRow.Controls.Add(new Label
            {
                Text = "Cards per tray load", AutoSize = true, ForeColor = Theme.TextMain, BackColor = Theme.Surface,
                Margin = new Padding(0, 7, 10, 0)
            });
            _perLoadBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130, Margin = new Padding(0, 4, 10, 3) };
            _perLoadBox.Items.Add(Lang.F("Print setup ({0})", _perLoad));   // index 0 = as Print setup, index k = k cards
            for (int k = 1; k <= _perLoad; k++) _perLoadBox.Items.Add(k == 1 ? Lang.T("1 card") : Lang.F("{0} cards", k));
            int saved = settings.PrintBackPerLoad;
            _perLoadBox.SelectedIndex = saved >= 1 && saved <= _perLoad ? saved : 0;
            _perLoadBox.SelectedIndexChanged += (s, e) => UpdateLoads();
            slotRow.Controls.Add(_perLoadBox);
            if (_perLoad >= QuickPerLoad)
            {
                Button quick = ModalUi.ToolButton(Lang.F("{0} cards · {1} per load", QuickCopies, QuickPerLoad), (s, e) =>
                {
                    _copies.Text = QuickCopies.ToString();
                    _perLoadBox.SelectedIndex = QuickPerLoad;
                });
                slotRow.Controls.Add(quick);
            }
            body.Controls.Add(slotRow, 0, 2);

            // ---- Start printing without the tray load messages ----
            _noPrompt = new CheckBox
            {
                Text = "Start printing without messages (no printer check, no tray load messages)", AutoSize = true, Checked = settings.PrintBackNoPrompt,
                MaximumSize = new Size(460, 0),
                ForeColor = Theme.TextMain, BackColor = Theme.Surface, Margin = new Padding(0, 6, 0, 0)
            };
            body.Controls.Add(_noPrompt, 0, 3);

            body.Controls.Add(new Label
            {
                Text = "Uses \"Rotate back 180°\" and the slot positions from Print setup. " +
                       "Blank backs are not added to the print history.",
                AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Theme.TextSoft, BackColor = Theme.Surface,
                Margin = new Padding(0, 6, 0, 0)
            }, 0, 4);

            // ---- Footer ----
            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Print", PillKind.Primary, (s, e) =>
            {
                if (Copies == 0)   // empty, 0 or over MaxCopies: stay open on the Copies box
                {
                    _copies.Focus();
                    _copies.SelectAll();
                    return;
                }
                DialogResult = DialogResult.OK;
            });
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;

            UpdateLoads();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _copies.Focus();
            _copies.SelectAll();
        }

        /// <summary>Tray loads needed for the copies: 1 card per load for a single copy, else <see cref="_perLoad"/>.</summary>
        public static int LoadsFor(int copies, int perLoad)
        {
            int per = copies < 2 ? 1 : Math.Max(1, perLoad);
            return (copies + per - 1) / per;
        }

        private void UpdateLoads()
        {
            if (_loads == null || _perLoadBox == null) return;   // still building the popup
            if (Copies == 0)
            {
                _loads.ForeColor = Theme.Danger;
                _loads.Text = Lang.F("Type 1 to {0}", MaxCopies);
                return;
            }
            _loads.ForeColor = Theme.TextSoft;
            int loads = PerLoad > 0 ? (Copies + PerLoad - 1) / PerLoad : LoadsFor(Copies, _perLoad);
            _loads.Text = loads == 1 ? Lang.T("1 tray load") : Lang.F("{0} tray loads", loads);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _preview != null && _preview.Image != null)
            {
                Image img = _preview.Image;
                _preview.Image = null;
                img.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
