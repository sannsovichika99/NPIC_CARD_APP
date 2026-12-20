using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>App › Change Password…: the signed-in user's own password (the current one is asked first).</summary>
    internal sealed class ChangePasswordForm : ModalForm
    {
        private const int BodyWidth = 360;
        private static readonly Font FieldFont = new Font(CardFonts.UI, 10.5f);
        private static readonly Font CaptionFont = new Font(CardFonts.UI, 8.25f, FontStyle.Bold);

        private readonly UserDatabase _users;
        private readonly UserAccount _account;
        private readonly TextBox _txtCurrent, _txtNew, _txtConfirm;
        private readonly Label _lblError;

        public ChangePasswordForm(UserDatabase users, UserAccount account)
        {
            _users = users;
            _account = account;
            Text = "Change Password";
            Subtitle = account.Name + " (" + account.Username + ")";
            Glyph = Theme.IcoKey;
            Resizable = false;

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface, Padding = new Padding(24, 16, 24, 8), AutoSize = true
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _txtCurrent = Field(body, "CURRENT PASSWORD");
            _txtNew = Field(body, "NEW PASSWORD");
            _txtConfirm = Field(body, "CONFIRM NEW PASSWORD");
            _lblError = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.Danger, Margin = new Padding(0, 2, 0, 0),
                Visible = false, UseMnemonic = false
            };
            body.Controls.Add(_lblError);
            foreach (Control c in body.Controls)
                if (c is TextBox) c.TextChanged += (s, e) => ShowError(null);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Change Password", PillKind.Primary, (s, e) => TryAccept());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(body);
            Controls.Add(footer);

            Size pref = body.GetPreferredSize(new Size(BodyWidth + 48, 0));
            ClientSize = new Size(BodyWidth + 48, HeaderHeight + pref.Height + 16 + ModalUi.FooterHeight);
        }

        private static TextBox Field(TableLayoutPanel body, string caption)
        {
            body.Controls.Add(new Label
            {
                Text = caption, AutoSize = true, Font = CaptionFont, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 4)
            });
            var box = new TextBox
            {
                Font = FieldFont, Width = BodyWidth, Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 0, 0, 12), UseSystemPasswordChar = true
            };
            body.Controls.Add(box);
            return box;
        }

        private void ShowError(string message)
        {
            _lblError.Text = message ?? "";   // already in the app's language
            _lblError.Visible = message != null;
        }

        private void TryAccept()
        {
            if (!UserDatabase.CheckPassword(_account, _txtCurrent.Text))
            {
                ShowError(Lang.T("The current password is wrong."));
                _txtCurrent.Focus();
                _txtCurrent.SelectAll();
                return;
            }
            string error = UserDatabase.ValidatePassword(_txtNew.Text, _txtConfirm.Text);
            if (error != null)
            {
                ShowError(error);
                return;
            }
            string oldHash = _account.PasswordHash, oldSalt = _account.PasswordSalt;
            int oldIterations = _account.PasswordIterations;
            string oldRemembered = _users.RememberedPassword;
            UserDatabase.SetPassword(_account, _txtNew.Text);
            // "Remember password" was ticked for this user: remember the new password instead of the old one.
            if (SavedPassword.IsRememberedFor(_users, _account)) SavedPassword.Write(_users, _account.Username, _txtNew.Text);
            try
            {
                _users.Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _users.RememberedPassword = oldRemembered;
                _account.PasswordHash = oldHash;
                _account.PasswordSalt = oldSalt;
                _account.PasswordIterations = oldIterations;
                ShowError(Lang.T("The new password could not be saved:") + " " + ex.Message);
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }
}
