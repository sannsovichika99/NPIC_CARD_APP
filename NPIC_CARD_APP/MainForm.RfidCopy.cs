using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// After an RFID card is saved on the RFID tab: the student's row for the card register sheet, tab-separated so it pastes
    /// into Excel / Google Sheets one value per cell. It is put on the clipboard and shown in a small window to copy again:
    /// <code>
    /// UID  NPIC-ID  "name_kh"  name_en  ភេទ  dob  phone  faculty  degree  gen_no  start_date  end_date  Done  Done  Done  20,000  R  printed  Student Paid
    /// </code>
    /// </summary>
    public partial class MainForm
    {
        private const string RfidRowFee = "20,000  R";
        private const string RfidRowPaid = "Student Paid";

        /// <summary>
        /// The register row of <paramref name="s"/> with card <paramref name="uid"/> (see the class summary).
        /// Also used by <see cref="RfidListForm"/> when a card is scanned there.
        /// </summary>
        internal static string RfidCopyRow(Student s, string uid, string gen, DateTime? printedAt)
        {
            DateTime printed = (printedAt ?? DateTime.Now).Date;
            string printedText = printed.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            string start = RfidCell(s.StartDate);
            string nameKh = RfidCell(s.NameKh);

            var cells = new List<string>
            {
                uid,
                RfidCell(s.StudentId),
                nameKh.Length > 0 ? "\"" + nameKh.Replace("\"", "") + "\"" : "",
                RfidCell(s.NameEn),
                RfidCell(KhmerText.Gender(s.Gender)),
                RfidCell(s.DateOfBirth),
                RfidCell(StudentGroupsForm.PhoneOf(s)),
                RfidCell(s.Faculty),
                RfidCell(s.Level),
                RfidCell(gen.Length > 0 ? gen : s.Generation),
                start.Length > 0 ? start : printedText,
                RfidCell(s.ValidUntil),
                "Done", "Done", "Done",
                RfidRowFee,
                printedText,
                RfidRowPaid
            };
            return string.Join("\t", cells);
        }

        /// <summary>A value on one line without tabs, so it stays in its own cell when pasted.</summary>
        private static string RfidCell(string value)
        {
            string text = (value ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            return string.Join(" ", text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Puts the register row on the clipboard and shows it to copy again.</summary>
        private void ShowRfidCopyRow(Student s, string row)
        {
            bool copied = TrySetClipboard(row);
            using (var dlg = new RfidCopyDialog(Describe(s), row, copied))
                dlg.ShowDialog(this);
        }

        private static bool TrySetClipboard(string text)
        {
            try { Clipboard.SetText(text); return true; }
            catch (ExternalException) { return false; }   // clipboard busy in another app: Copy in the window tries again
        }

        /// <summary>The window that shows the register row: Copy (Enter) copies it again and closes, Esc closes.</summary>
        private sealed class RfidCopyDialog : ModalForm
        {
            private readonly string _row;
            private readonly TextBox _box;
            private readonly Label _note;

            public RfidCopyDialog(string student, string row, bool copied)
            {
                _row = row;
                Text = "RFID card saved";
                Subtitle = student;
                Glyph = Theme.IcoCheck;
                Resizable = false;
                KeyPreview = true;

                _note = new Label
                {
                    Dock = DockStyle.Top, Height = 28, ForeColor = copied ? Theme.Success : Theme.TextMuted, UseMnemonic = false,
                    Text = Lang.T(copied ? "Copied to the clipboard. Paste it in the sheet (Ctrl+V)." : "Copy the row and paste it in the sheet.")
                };
                _box = new TextBox
                {
                    Dock = DockStyle.Top, ReadOnly = true, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain,
                    Font = new Font(CardFonts.UI, 10f), Text = row.Replace("\t", "    "), TabStop = false
                };

                var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(24, 18, 24, 12) };
                body.Controls.Add(_box);
                body.Controls.Add(_note);   // docked last = on top

                var footer = ModalUi.Footer();
                var btnClose = ModalUi.Button(Lang.T("Close"), PillKind.Secondary);
                btnClose.DialogResult = DialogResult.Cancel;
                var btnCopy = ModalUi.Button(Lang.T("Copy"), PillKind.Primary, (s, e) =>
                {
                    if (TrySetClipboard(_row)) { DialogResult = DialogResult.OK; return; }
                    _note.Text = Lang.T("Could not copy: the clipboard is in use. Try again.");
                    _note.ForeColor = Theme.Danger;
                });
                footer.Controls.Add(btnClose);   // right-to-left flow: Copy left of Close
                footer.Controls.Add(btnCopy);
                AcceptButton = btnCopy;
                CancelButton = btnClose;

                Controls.Add(body);
                Controls.Add(footer);
                ClientSize = new Size(620, HeaderHeight + 18 + 28 + _box.PreferredHeight + 12 + ModalUi.FooterHeight);
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                _box.Select(0, 0);
                AcceptButton.NotifyDefault(true);
                ((Control)AcceptButton).Focus();
            }
        }
    }
}
