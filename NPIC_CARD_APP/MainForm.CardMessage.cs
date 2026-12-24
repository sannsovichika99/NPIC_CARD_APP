using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Copy Card with Message… (Card menu, Ctrl+Alt+M, right-click a card): the student's card picture and a message on the
    /// clipboard together: as one picture with the message under the card (Copy Image with Text, pastes in any app), or as a
    /// picture and text (Copy Card + Message). The message is a template kept in <see cref="AppSettings.CardMessage"/>; its placeholders
    /// ([name kh], [id]…, the syntax of the Card sheet captions) are filled for each student.
    /// For the second, which part is pasted is up to the other app: Word and Outlook take both (RTF), a text box takes the message, and chat
    /// apps usually take only the picture. So the window stays open, and Copy Message copies the text alone for the caption.
    /// </summary>
    public partial class MainForm
    {
        /// <summary>
        /// Opens the window for <paramref name="student"/> (null = the current student). <paramref name="clicked"/> = the side
        /// that was right-clicked, for Select the side automatically; null (menu, Ctrl+Alt+M) = the print side.
        /// </summary>
        private void ShowCardMessage(Student student = null, PreviewSide? clicked = null)
        {
            if (!Allow(Permission.CardPreview)) return;   // MainForm.Roles.cs
            Student s = student ?? CurrentStudent();
            if (s == null)
            {
                SetStatus("Select a student first to copy the card image.");
                return;
            }
            using (var dlg = new CardMessageDialog(s, _settings, clicked ?? (PrintFront ? PreviewSide.Front : PreviewSide.Back),
                       side => RenderCardImage(s, side)))
                dlg.ShowDialog(this);
        }

        /// <summary>
        /// The message for a student. A placeholder the signed-in user may not copy (Copy Name, Copy NPIC-ID, Copy Phone
        /// permissions) is left blank, like a value the student does not have; a line with nothing else on it is left out.
        /// </summary>
        private static string FillCardMessage(string template, Student s)
        {
            var lines = new List<string>();
            foreach (string line in (template ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string filled = SheetPageDesign.Fill(line, key => CardMessageValue(key, s));
                if (filled.Trim().Length == 0 && line.Trim().Length > 0) continue;
                lines.Add(filled.TrimEnd());
            }
            return string.Join("\r\n", lines).Trim();
        }

        /// <summary>Value of a placeholder, "" when blank or not allowed, null when there is no such placeholder.</summary>
        private static string CardMessageValue(string key, Student s)
        {
            string value;
            switch (key)
            {
                case "name kh": value = Session.Can(Permission.CopyName) ? s.NameKh : ""; break;
                case "name en": value = Session.Can(Permission.CopyName) ? s.NameEn : ""; break;
                case "id": value = Session.Can(Permission.CopyNpicId) ? s.StudentId : ""; break;
                case "phone": value = Session.Can(Permission.CopyPhone) ? StudentGroupsForm.PhoneOf(s) : ""; break;
                case "faculty": value = s.Faculty; break;
                case "degree": value = s.Level; break;
                case "valid until": value = s.ValidUntil; break;
                default: return null;
            }
            return (value ?? "").Trim();
        }

        /// <summary>
        /// One picture: the card with the message written under it on white, long lines wrapped to the card's width.
        /// Caller disposes.
        /// </summary>
        private static Bitmap CardImageWithText(Image card, string message)
        {
            int margin = card.Height / 20;
            float fontPx = card.Height / 13f;   // about 12 pt beside a card at its real size
            using (var font = new Font(CardFonts.UI, fontPx, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags &= ~StringFormatFlags.LineLimit;
                string text = string.Join("\n", Array.ConvertAll(message.Replace("\r\n", "\n").Split('\n'), KhmerBreaks.Insert));
                int width = card.Width - 2 * margin, height;
                using (var probe = new Bitmap(1, 1))
                using (Graphics g = Graphics.FromImage(probe))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    height = (int)Math.Ceiling(g.MeasureString(text, font, width, format).Height);
                }

                var image = new Bitmap(card.Width, card.Height + margin + height + margin);
                image.SetResolution(card.HorizontalResolution, card.VerticalResolution);
                using (Graphics g = Graphics.FromImage(image))
                {
                    g.Clear(Color.White);
                    g.DrawImage(card, new Rectangle(0, 0, card.Width, card.Height));
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    g.DrawString(text, font, Brushes.Black, new RectangleF(margin, card.Height + margin, width, height + margin), format);
                }
                return image;
            }
        }

        /// <summary>The picture with the message under it as RTF (plain ASCII), for Word, Outlook and WordPad.</summary>
        private static string CardMessageRtf(byte[] png, Size pixels, float dpi, string message)
        {
            const int maxTwips = 8640;   // 6 in: front + back fits between the margins of an A4 page
            if (dpi <= 0) dpi = 96f;
            double width = pixels.Width * 1440.0 / dpi, height = pixels.Height * 1440.0 / dpi;
            double scale = Math.Min(1.0, maxTwips / width);

            var rtf = new StringBuilder(png.Length * 2 + 1024);
            rtf.Append(@"{\rtf1\ansi\deff0\uc1{\fonttbl{\f0\fnil ").Append(CardFonts.UI).Append(";}}\r\n");
            rtf.AppendFormat(CultureInfo.InvariantCulture, @"\pard{{\pict\pngblip\picw{0}\pich{1}\picwgoal{2}\pichgoal{3}" + "\r\n",
                pixels.Width, pixels.Height, (int)(width * scale), (int)(height * scale));
            foreach (byte b in png) rtf.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            rtf.Append(@"}\par").Append("\r\n").Append(@"\rtlch\af0\afs22\ltrch\f0\fs22 ");
            foreach (char c in message.Replace("\r\n", "\n"))
            {
                if (c == '\n') rtf.Append(@"\par").Append("\r\n");
                else if (c == '\\' || c == '{' || c == '}') rtf.Append('\\').Append(c);
                else if (c < 128) rtf.Append(c);
                else rtf.Append(@"\u").Append(((short)c).ToString(CultureInfo.InvariantCulture)).Append('?');
            }
            return rtf.Append(@"\par}").ToString();
        }

        /// <summary>The message (with placeholders to insert), what it becomes for this student, and the copy buttons.</summary>
        private sealed class CardMessageDialog : ModalForm
        {
            private const int BodyWidth = 580;
            private const string PasteNote =
                "Copy Image with Text makes one picture with the message under the card: it pastes in any app. Copy Card + Message keeps the message as text, for Word and Outlook.";

            private readonly Student _student;
            private readonly AppSettings _settings;
            private readonly Func<PreviewSide, Bitmap> _render;
            private readonly PreviewSide _autoSide;
            private readonly ComboBox _cboSide;
            private readonly CheckBox _chkAuto;
            private int _chosenSide;   // the side chosen by hand, back when Select the side automatically is unticked
            private readonly TextBox _txt, _preview;
            private readonly Label _note;
            private readonly Button _btnImage, _btnBoth, _btnText;

            /// <param name="autoSide">The side Select the side automatically takes.</param>
            public CardMessageDialog(Student student, AppSettings settings, PreviewSide autoSide, Func<PreviewSide, Bitmap> render)
            {
                _student = student;
                _settings = settings;
                _autoSide = autoSide;
                _render = render;
                Text = "Copy Card with Message";
                Subtitle = Describe(student);
                Glyph = Theme.IcoCopy;
                MinimumSize = new Size(520, 480);

                var body = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, BackColor = Theme.Surface, Padding = new Padding(24, 14, 24, 8)
                };
                body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                for (int i = 0; i < 8; i++)
                    body.RowStyles.Add(i == 4 || i == 6 ? new RowStyle(SizeType.Percent, 50f) : new RowStyle(SizeType.AutoSize));

                body.Controls.Add(Caption("CARD"), 0, 0);
                _cboSide = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Margin = new Padding(0, 0, 16, 0) };
                _cboSide.Items.AddRange(new object[] { "Front and back", "Front", "Back" });   // order of PreviewSide
                _cboSide.SelectedIndex = 0;
                _chkAuto = new CheckBox
                {
                    Text = Lang.T("Select the side automatically"), AutoSize = true, Checked = settings.CardMessageAutoSide,
                    ForeColor = Theme.TextMain, Margin = new Padding(0, 4, 0, 0)
                };
                _chkAuto.CheckedChanged += (s, e) =>
                {
                    ApplyAutoSide();
                    _settings.CardMessageAutoSide = _chkAuto.Checked;
                    string error = SaveSettings();
                    if (error != null) Note(error, Theme.Warning);
                };
                var sideRow = new FlowLayoutPanel
                {
                    AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 0, 0, 14)
                };
                sideRow.Controls.Add(_cboSide);
                sideRow.Controls.Add(_chkAuto);
                body.Controls.Add(sideRow, 0, 1);
                new ToolTip().SetTip(_chkAuto, "The side of the card you right-clicked; from the menu or Ctrl+Alt+M, the side that prints (violet outline)");
                ApplyAutoSide();

                body.Controls.Add(Caption("MESSAGE"), 0, 2);
                var fields = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 2) };
                if (Session.Can(Permission.CopyName))
                {
                    AddField(fields, "Name (Khmer)", "[name kh]");
                    AddField(fields, "Name (English)", "[name en]");
                }
                if (Session.Can(Permission.CopyNpicId)) AddField(fields, "NPIC-ID", "[id]");
                if (Session.Can(Permission.CopyPhone)) AddField(fields, "Phone", "[phone]");
                AddField(fields, "Faculty", "[faculty]");
                AddField(fields, "Degree", "[degree]");
                AddField(fields, "Valid until", "[valid until]");
                body.Controls.Add(fields, 0, 3);

                _txt = Box((settings.CardMessage ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"));   // settings.xml keeps "\n"
                _txt.AcceptsReturn = true;
                body.Controls.Add(_txt, 0, 4);

                body.Controls.Add(Caption("PREVIEW"), 0, 5);
                _preview = Box("");
                _preview.ReadOnly = true;
                _preview.TabStop = false;
                _preview.BackColor = Theme.SurfaceAlt;
                body.Controls.Add(_preview, 0, 6);

                _note = new Label
                {
                    AutoSize = true, MaximumSize = new Size(BodyWidth, 0), Font = Theme.Small, ForeColor = Theme.TextSoft,
                    Margin = new Padding(0), UseMnemonic = false, Text = Lang.T(PasteNote)
                };
                body.Controls.Add(_note, 0, 7);

                var footer = ModalUi.Footer();
                _btnImage = ModalUi.Button("Copy Image with Text", PillKind.Primary, (s, e) => CopyCard(true));
                _btnBoth = ModalUi.Button("Copy Card + Message", PillKind.Secondary, (s, e) => CopyCard(false));
                _btnText = ModalUi.Button("Copy Message", PillKind.Secondary, (s, e) => CopyText());
                Button close = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
                footer.Controls.Add(_btnImage);
                footer.Controls.Add(_btnBoth);
                footer.Controls.Add(_btnText);
                footer.Controls.Add(close);
                CancelButton = close;   // no AcceptButton: Enter makes a new line in the message

                Controls.Add(body);
                Controls.Add(footer);
                ClientSize = new Size(BodyWidth + 48, HeaderHeight + 460 + ModalUi.FooterHeight);

                _txt.TextChanged += (s, e) => ShowPreview();
                ShowPreview();
            }

            private static Label Caption(string text)
            {
                return new Label
                {
                    Text = Lang.T(text), AutoSize = true, Font = new Font(CardFonts.UI, 8.25f, FontStyle.Bold),
                    ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 4)
                };
            }

            private static TextBox Box(string text)
            {
                return new TextBox
                {
                    Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Dock = DockStyle.Fill,
                    Font = new Font(CardFonts.UI, 10.5f), BackColor = Theme.Surface, ForeColor = Theme.TextMain,
                    Margin = new Padding(0, 0, 0, 10), Text = text
                };
            }

            /// <summary>A button that puts <paramref name="placeholder"/> where the cursor is in the message.</summary>
            private void AddField(FlowLayoutPanel bar, string text, string placeholder)
            {
                PillButton b = ModalUi.ToolButton(text, (s, e) =>
                {
                    _txt.SelectedText = placeholder;
                    _txt.Focus();
                });
                b.Margin = new Padding(0, 0, 6, 6);
                bar.Controls.Add(b);
            }

            /// <summary>Ticked: the automatic side, shown greyed out. Unticked: the side chosen by hand.</summary>
            private void ApplyAutoSide()
            {
                if (_chkAuto.Checked) _chosenSide = _cboSide.SelectedIndex;
                _cboSide.SelectedIndex = _chkAuto.Checked ? (int)_autoSide : _chosenSide;
                _cboSide.Enabled = !_chkAuto.Checked;
            }

            private void ShowPreview()
            {
                _preview.Text = FillCardMessage(_txt.Text, _student);
                _btnImage.Enabled = _btnBoth.Enabled = _btnText.Enabled = _preview.TextLength > 0;
            }

            /// <summary>True: one picture with the message written under the card. False: the picture and the message as text.</summary>
            private void CopyCard(bool textInImage)
            {
                try
                {
                    using (Bitmap image = _render((PreviewSide)_cboSide.SelectedIndex))
                    {
                        if (!textInImage) CopyImageToClipboard(image, _preview.Text);
                        else
                            using (Bitmap withText = CardImageWithText(image, _preview.Text))
                                CopyImageToClipboard(withText);
                    }
                    Copied(textInImage ? "Image with text copied: paste it with Ctrl+V." : "Card and message copied: paste them with Ctrl+V.");
                }
                catch (ExternalException)
                {
                    Note("Could not copy: the clipboard is in use. Try again.", Theme.Danger);
                }
                catch (Exception ex)
                {
                    Note("Could not copy the card image: " + ex.Message, Theme.Danger);
                }
            }

            private void CopyText()
            {
                if (TrySetClipboard(_preview.Text)) Copied("Message copied: paste it with Ctrl+V.");
                else Note("Could not copy: the clipboard is in use. Try again.", Theme.Danger);
            }

            /// <summary>Says what was copied, and keeps the message for the next student.</summary>
            private void Copied(string text)
            {
                Note(text, Theme.Success);
                string old = _settings.CardMessage, message = _txt.Text.Replace("\r\n", "\n");
                if (message == (old ?? "").Replace("\r\n", "\n")) return;
                _settings.CardMessage = message;
                string error = SaveSettings();   // copied all the same; the message is still kept until the app closes
                if (error != null) Note(Lang.T(text) + "\n" + error, Theme.Warning);
            }

            /// <summary>Null when saved, else what to tell the user.</summary>
            private string SaveSettings()
            {
                try
                {
                    _settings.Save();
                    return null;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return Lang.T("Your choices could not be saved for next time.") + " " + ex.Message;
                }
            }

            private void Note(string text, Color color)
            {
                _note.Text = Lang.T(text) + "\n" + Lang.T(PasteNote);
                _note.ForeColor = color;
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                _txt.Focus();
                _txt.SelectionStart = _txt.TextLength;
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (keyData == (Keys.Control | Keys.Enter))
                {
                    if (_btnImage.Enabled) CopyCard(true);
                    return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }
    }
}
