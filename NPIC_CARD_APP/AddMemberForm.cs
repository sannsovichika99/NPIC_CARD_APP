using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// App › Add Member… (<see cref="Permission.CreateMembers"/>): a new Member account on this PC: full name, user name and
    /// password. Always a Member, never an Admin, so the permission cannot be used to give anyone more rights than Members
    /// have. Roles, disabling and deleting stay in Card Studio Admin › Users &amp; Permissions….
    /// </summary>
    internal sealed class AddMemberForm : ModalForm
    {
        private const int BodyWidth = 360;
        private static readonly Font FieldFont = new Font(CardFonts.UI, 10.5f);
        private static readonly Font CaptionFont = new Font(CardFonts.UI, 8.25f, FontStyle.Bold);

        private readonly UserDatabase _users;
        private readonly TextBox _txtName, _txtUser, _txtPassword, _txtConfirm;
        private readonly Label _lblError;

        /// <summary>The account added (and saved); null until then.</summary>
        public UserAccount Added { get; private set; }

        public AddMemberForm(UserDatabase users)
        {
            _users = users;
            Text = "Add Member";
            Subtitle = "A new Member who can sign in to Card Studio on this PC";
            Glyph = Theme.IcoAddPerson;
            Resizable = false;

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface, Padding = new Padding(24, 16, 24, 8), AutoSize = true
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _txtName = Field(body, "FULL NAME", false);
            _txtName.MaxLength = 60;
            _txtUser = Field(body, "USER NAME", false);
            _txtUser.MaxLength = UserDatabase.MaxUsernameLength;
            _txtPassword = Field(body, "PASSWORD", true);
            _txtConfirm = Field(body, "CONFIRM PASSWORD", true);
            body.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 6),
                Text = "The new user is a Member: they can do what Member Permissions allow."
            });
            _lblError = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.Danger, Margin = new Padding(0, 2, 0, 0),
                Visible = false, UseMnemonic = false
            };
            body.Controls.Add(_lblError);
            foreach (Control c in body.Controls)
                if (c is TextBox) c.TextChanged += (s, e) => ShowError(null);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Add Member", PillKind.Primary, (s, e) => TryAccept());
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

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txtName.Focus();
        }

        private static TextBox Field(TableLayoutPanel body, string caption, bool password)
        {
            body.Controls.Add(new Label
            {
                Text = caption, AutoSize = true, Font = CaptionFont, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 4)
            });
            var box = new TextBox
            {
                Font = FieldFont, Width = BodyWidth, Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 0, 0, 12), UseSystemPasswordChar = password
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
            // Checked again here: the administrator may have taken the permission away while the window was open.
            if (!Session.Can(Permission.CreateMembers))
            {
                ShowError(Lang.F("You do not have permission for {0}.", Lang.T(PermissionInfo.Title(Permission.CreateMembers))));
                return;
            }
            string error = _users.ValidateUsername(_txtUser.Text) ??
                           UserDatabase.ValidatePassword(_txtPassword.Text, _txtConfirm.Text);
            if (error != null)
            {
                ShowError(error);
                return;
            }
            UserAccount account = _users.Add(_txtUser.Text, _txtName.Text, UserRole.Member, _txtPassword.Text);
            try
            {
                _users.Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _users.Accounts.Remove(account);
                ShowError(Lang.T("The new user could not be saved:") + " " + ex.Message);
                return;
            }
            Added = account;
            DialogResult = DialogResult.OK;
        }
    }
}
