using System;
using System.Drawing;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Asks why a student's card leaves the RFID file, with an optional note such as a receipt number:
    /// <see cref="Ask"/> when a card is saved for a student who already has another one (RFID tab, RFID Cards: lost, damaged,
    /// reprinted, a correction…), <see cref="AskDelete"/> when cards are deleted in RFID Cards (lost, damaged, the student
    /// left…). The answer is written to the card history file with the card numbers (see <see cref="RfidCardWriter.HistoryPath"/>);
    /// the reason Lost blocks the card from then on.
    /// </summary>
    internal sealed class RfidReplaceDialog : ModalForm
    {
        private const int BodyWidth = 456;

        private readonly string[] _reasons;
        private readonly ComboBox _cboReason;
        private readonly TextBox _txtNote;
        private readonly Label _lblError;
        private readonly Size _clientSize;
        private RfidReplacement _result;

        /// <summary>What the dialog lists for a reason of <see cref="RfidReplacement"/>.</summary>
        private static string ReasonName(string reason)
        {
            switch (reason)
            {
                case RfidReplacement.Lost: return "Lost (the card is blocked from now on)";
                case RfidReplacement.Damaged: return "Damaged";
                case RfidReplacement.Reprint: return "Reprinted (new design or misprint)";
                case RfidReplacement.Correction: return "Correction (the wrong card was saved)";
                case RfidReplacement.Left: return "The student left or graduated";
                default: return "Other (write a note)";
            }
        }

        private RfidReplaceDialog(string title, string subtitle, string message, string question, string[] reasons,
            string okText, string cancelText)
        {
            _reasons = reasons;
            Text = title;
            Subtitle = subtitle;
            Glyph = Theme.IcoWarning;
            SetGlyphColors(Theme.Warning, Theme.WarningSoft);
            Resizable = false;

            var font = new Font(CardFonts.UI, 10.5f);
            var lblMessage = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), Text = message, Font = new Font(CardFonts.UI, 9.75f),
                ForeColor = Theme.TextMain, BackColor = Theme.Surface, UseMnemonic = false,
                // Khmer wraps between words only with GDI+ (KhmerBreaks), as in AppDialog.
                UseCompatibleTextRendering = Lang.Khmer && KhmerBreaks.Available
            };
            int messageHeight = lblMessage.PreferredSize.Height + 4;
            lblMessage.AutoSize = false;
            lblMessage.Dock = DockStyle.Top;
            lblMessage.Height = messageHeight;

            _cboReason = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, Font = font };
            foreach (string reason in reasons) _cboReason.Items.Add(ReasonName(reason));
            _cboReason.SelectedIndex = -1;   // no default: the reason must be chosen
            _cboReason.SelectedIndexChanged += (s, e) => _lblError.Text = "";

            _txtNote = new TextBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, Font = font, MaxLength = 200 };
            _txtNote.TextChanged += (s, e) => _lblError.Text = "";

            _lblError = new Label
            {
                Dock = DockStyle.Top, Height = 40, ForeColor = Theme.Danger, BackColor = Theme.Surface, UseMnemonic = false,
                TextAlign = ContentAlignment.TopLeft
            };

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 0), BackColor = Theme.Surface };
            // Docked to the top in reverse add order: the last added sits highest.
            body.Controls.Add(_lblError);
            body.Controls.Add(_txtNote);
            body.Controls.Add(Caption("Note (optional), e.g. receipt number"));
            body.Controls.Add(Gap());
            body.Controls.Add(_cboReason);
            body.Controls.Add(Caption(question));
            body.Controls.Add(lblMessage);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button(okText, PillKind.Primary, (s, e) => TryAccept());
            Button cancel = ModalUi.Button(cancelText, PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;

            int height = body.Padding.Top + 8;
            foreach (Control c in body.Controls) height += c.Height;
            _clientSize = new Size(BodyWidth + 44, HeaderHeight + height + ModalUi.FooterHeight);
            ClientSize = _clientSize;
        }

        private static Label Caption(string text)
        {
            return new Label
            {
                Dock = DockStyle.Top, Height = 24, Text = text, ForeColor = Theme.TextSoft, BackColor = Theme.Surface,
                TextAlign = ContentAlignment.BottomLeft
            };
        }

        private static Control Gap() { return new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Theme.Surface }; }

        protected override void OnLoad(EventArgs e)
        {
            ClientSize = _clientSize;   // again now that the real frame is known; before base.OnLoad centres the window
            base.OnLoad(e);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _cboReason.Focus();
        }

        private void TryAccept()
        {
            int index = _cboReason.SelectedIndex;
            string note = _txtNote.Text.Trim();
            if (index < 0)
            {
                _lblError.Text = Lang.T("Choose a reason.");
                _cboReason.Focus();
                return;
            }
            string reason = _reasons[index];
            if (reason == RfidReplacement.Other && note.Length == 0)
            {
                _lblError.Text = Lang.T("Write a note that says why.");
                _txtNote.Focus();
                return;
            }
            _result = new RfidReplacement { Reason = reason, Note = note };
            DialogResult = DialogResult.OK;
        }

        /// <summary>
        /// Asks why <paramref name="who"/>'s card <paramref name="oldUid"/> is replaced by <paramref name="newUid"/>.
        /// Null when the old card is kept (Keep Old Card, Esc, close).
        /// </summary>
        public static RfidReplacement Ask(IWin32Window owner, string who, string oldUid, string newUid)
        {
            string message = Lang.F("{0} already has RFID card {1}.", who, oldUid) + "\n\n" +
                             Lang.F("Replace it with {0}? The old card number is kept in the card history.", newUid);
            using (var form = new RfidReplaceDialog("Replace RFID Card", who, message, "Why is the card replaced?",
                       RfidReplacement.Reasons, "Replace Card", "Keep Old Card"))
                return form.ShowDialog(owner) == DialogResult.OK ? form._result : null;
        }

        /// <summary>
        /// Asks why <paramref name="count"/> selected cards are deleted from the RFID file; <paramref name="what"/> names them
        /// (already in the app's language). Null when nothing is deleted (Cancel, Esc, close).
        /// </summary>
        public static RfidReplacement AskDelete(IWin32Window owner, string what, int count)
        {
            string message = what + "\n\n" + Lang.T("The card numbers are removed from the RFID file and kept in the card history.");
            using (var form = new RfidReplaceDialog(count == 1 ? "Delete RFID Card" : "Delete RFID Cards",
                       Lang.F("{0} card(s) selected", count), message,
                       count == 1 ? "Why is the card deleted?" : "Why are the cards deleted?",
                       RfidReplacement.DeleteReasons, count == 1 ? "Delete Card" : "Delete Cards", "Cancel"))
                return form.ShowDialog(owner) == DialogResult.OK ? form._result : null;
        }
    }

    /// <summary>
    /// A tapped card was reported lost (<see cref="RfidSaveStatus.Lost"/>): it is not saved. Members are told to give the
    /// student a new card; an administrator may save it anyway, for a card marked lost by mistake.
    /// </summary>
    internal static class RfidLostCard
    {
        /// <summary>"Card … was reported lost by … on …" for the status line and the dialog.</summary>
        public static string Describe(string uid, RfidSaveResult result)
        {
            string who = result.OtherStudentId ?? "";
            if (!string.IsNullOrEmpty(result.LostByName)) who += " · " + result.LostByName;
            return Lang.F("RFID card {0} was reported lost by {1} on {2}.", uid, who,
                string.IsNullOrEmpty(result.LostAt) ? "—" : result.LostAt);
        }

        /// <summary>
        /// Tells why the card is not saved. True only when the signed-in user is an administrator and chose to save it anyway
        /// (then save again with allowLost = true).
        /// </summary>
        public static bool AllowAnyway(IWin32Window owner, string caption, string uid, RfidSaveResult result)
        {
            string text = Describe(uid, result) + "\n\n";
            if (!Session.IsAdmin)
            {
                AppDialog.Show(owner, text +
                    Lang.T("A lost card cannot be saved for any student: give the student a new card.") + "\n\n" +
                    Lang.T("If the card was marked lost by mistake, ask an administrator to save it."),
                    caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return AppDialog.Show(owner, text +
                       Lang.T("A lost card should not be used again: whoever found it could use it.") + "\n\n" +
                       Lang.T("Save it anyway? Only do this if the card was marked lost by mistake."),
                       caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }
}
