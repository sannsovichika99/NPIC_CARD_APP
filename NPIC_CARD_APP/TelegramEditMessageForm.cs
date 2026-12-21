using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Edit Message… in the Group Message Reader: changes the text of one message as saved in messages.json (to fix a
    /// misspelt name, say), never the message in Telegram. Shows the student name found after the Name after phrases as
    /// the text is typed. Put Back Original brings back the text Telegram sent.
    /// </summary>
    internal sealed class TelegramEditMessageForm : ModalForm
    {
        private const int BodyWidth = 560;
        private static readonly Font FieldFont = new Font(CardFonts.UI, 10.5f);
        private static readonly Font CaptionFont = new Font(CardFonts.UI, 8.25f, FontStyle.Bold);

        private readonly TextBox _txt;
        private readonly Label _lblName;
        private readonly List<string> _markers;
        private readonly string _original;

        /// <param name="markers">The Name after phrases, to show the student name found in the text.</param>
        public TelegramEditMessageForm(TelegramMessage message, List<string> markers)
        {
            _markers = markers;
            _original = message.OriginalText;
            Text = "Edit Message";
            string when = message.ReceivedDateLocal == DateTimeOffset.MinValue
                ? "" : "  ·  " + message.ReceivedDateLocal.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            Subtitle = message.SenderDisplay + (string.IsNullOrEmpty(message.GroupTitle) ? "" : "  ·  " + message.GroupTitle) + when;
            Glyph = Theme.IcoEdit;
            MinimumSize = new Size(480, 360);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Theme.Surface, Padding = new Padding(24, 16, 24, 8)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            body.Controls.Add(new Label
            {
                Text = Lang.T("MESSAGE"), AutoSize = true, Font = CaptionFont, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 4)
            }, 0, 0);
            _txt = new TextBox
            {
                Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Font = FieldFont,
                Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8), BackColor = Theme.Surface, ForeColor = Theme.TextMain,
                Text = (message.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            _txt.TextChanged += (s, e) => ShowName();
            body.Controls.Add(_txt, 0, 1);
            _lblName = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), Font = Theme.Nav, Margin = new Padding(0, 0, 0, 6), UseMnemonic = false
            };
            body.Controls.Add(_lblName, 0, 2);
            body.Controls.Add(new Label
            {
                Text = Lang.T("Only the copy saved in messages.json changes: the message in Telegram stays as it is."),
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), Font = Theme.Small, ForeColor = Theme.TextSoft,
                Margin = new Padding(0, 0, 0, 0), UseMnemonic = false
            }, 0, 3);

            var footer = ModalUi.Footer();
            Button save = ModalUi.Button("Save", PillKind.Primary, (s, e) => DialogResult = DialogResult.OK);
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            if (_original != null)
            {
                Button revert = ModalUi.Button("Put Back Original", PillKind.Secondary, (s, e) =>
                {
                    _txt.Text = _original.Replace("\r\n", "\n").Replace("\n", "\r\n");
                    _txt.Focus();
                });
                footer.Controls.Add(revert);
            }
            CancelButton = cancel;   // no AcceptButton: Enter makes a new line in the text

            Controls.Add(body);
            Controls.Add(footer);
            ClientSize = new Size(BodyWidth + 48, HeaderHeight + 330 + ModalUi.FooterHeight);
            ShowName();
        }

        /// <summary>The text to save, with the line breaks Telegram uses ("\n").</summary>
        public string MessageText
        {
            get { return _txt.Text.Replace("\r\n", "\n"); }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txt.Focus();
            _txt.SelectionStart = _txt.TextLength;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter) || keyData == (Keys.Control | Keys.S))
            {
                DialogResult = DialogResult.OK;
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ShowName()
        {
            string name = TelegramNameFinder.Find(MessageText, _markers);
            _lblName.Text = name != null
                ? Lang.F("Student name found: {0}", name)
                : Lang.T("No student name found after the Name after phrases.");
            _lblName.ForeColor = name != null ? Theme.Success : Theme.Warning;
        }
    }
}
