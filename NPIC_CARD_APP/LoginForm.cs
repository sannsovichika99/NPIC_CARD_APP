using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Shown before the main window, after the license check: "Sign In" with a user name and password, or on the very first
    /// start (no users yet) "Create Administrator", the first account. Sets <see cref="Session"/>. Exit (or the X) closes the
    /// app. After <see cref="MaxTries"/> wrong passwords in a row, Sign In waits <see cref="LockSeconds"/> seconds.
    /// While it is open, Card Studio Admin (ADMIN_CARD) can already reach this PC (<see cref="SignInAgentHost"/>): the
    /// administrator can reset a forgotten password, enable an account or create the first one from there.
    /// </summary>
    public sealed class LoginForm : ModalForm
    {
        private const int BodyWidth = 380;
        private const int MaxTries = 5, LockSeconds = 30;
        private static readonly Font FieldFont = new Font(CardFonts.UI, 10.5f);
        private static readonly Font CaptionFont = new Font(CardFonts.UI, 8.25f, FontStyle.Bold);

        private readonly UserDatabase _users;
        private readonly bool _setup;
        private readonly TextBox _txtName, _txtUser, _txtPassword, _txtConfirm;
        private readonly CheckBox _chkRemember;
        private readonly Label _lblError;
        private readonly Button _btnOk;
        /// <summary>The password box holds the remembered password (not typed): cleared when another user name is typed.</summary>
        private bool _passwordFilled;
        private readonly Timer _lockTimer = new Timer { Interval = 1000 };
        private int _failures, _lockLeft;
        /// <summary>The administrator created the first account from ADMIN_CARD: show Sign In instead of Create Administrator.</summary>
        private bool _reopen;

        /// <summary>
        /// True when a user has signed in (<see cref="Session.Current"/> is set), false when the user chose Exit or the user
        /// list cannot be read.
        /// </summary>
        public static bool EnsureSignedIn()
        {
            UserDatabase users;
            try
            {
                users = UserDatabase.Load();
            }
            catch (InvalidDataException ex)
            {
                AppDialog.Show(ex.Message + "\n\n" +
                    Lang.T("Card Studio cannot open until the file is fixed or restored from a backup."),
                    Lang.T("Sign In"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            // The admin agent runs while the window is open; it is closed before the main window starts its own.
            var host = new SignInAgentHost(users);
            using (var agent = new AdminAgent(host))
            {
                agent.Start();   // never throws: without the port, only ADMIN_CARD cannot reach the Sign In window
                while (true)
                {
                    using (var form = new LoginForm(users, users.IsEmpty))
                    {
                        host.Form = form;
                        DialogResult result = form.ShowDialog();
                        host.Form = null;
                        if (form._reopen) continue;
                        if (result != DialogResult.OK) return false;
                    }
                    return Session.Current != null;
                }
            }
        }

        /// <summary>A change from ADMIN_CARD (<see cref="SignInAgentHost"/>), on the UI thread.</summary>
        private UserAdminResult RunAdminChange(string op)
        {
            UserAdminResult result = UserAdmin.Run(_users, null, op);
            if (result.Changed && _setup && !_users.IsEmpty)
            {
                _reopen = true;
                BeginInvoke((Action)(() => { if (!IsDisposed) DialogResult = DialogResult.Cancel; }));
            }
            return result;
        }

        /// <summary>
        /// Answers Card Studio Admin while nobody is signed in: the PC shows up as busy "at the Sign In window", messages are
        /// shown, and Users &amp; Permissions work on the list this window has open. Commands that need the main window
        /// (Check for Updates, Disconnect Phones) say that nobody is signed in.
        /// </summary>
        private sealed class SignInAgentHost : IAdminAgentHost
        {
            private const string NobodySignedIn =
                "Nobody is signed in to Card Studio on that PC (the Sign In window is open). Try again once someone has signed in.";

            private readonly UserDatabase _users;

            public SignInAgentHost(UserDatabase users)
            {
                _users = users;
            }

            /// <summary>The window shown now; null between two windows.</summary>
            public volatile LoginForm Form;

            private T OnForm<T>(Func<LoginForm, T> work)
            {
                LoginForm form = Form;
                if (form == null || form.IsDisposed || !form.IsHandleCreated)
                    throw new InvalidOperationException("The Sign In window is closing.");
                return (T)form.Invoke((Func<T>)(() => work(form)));
            }

            public void FillStatus(Dictionary<string, object> status)
            {
                status["busy"] = _users.IsEmpty
                    ? "At the Create Administrator window: nobody has an account yet."
                    : "At the Sign In window: nobody is signed in.";
            }

            public string ShowAdminMessage(string text)
            {
                return OnForm(form =>
                {
                    // Shown after the reply, so the administrator does not wait for OK.
                    form.BeginInvoke((Action)(() =>
                    {
                        if (!form.IsDisposed)
                            AppDialog.Show(form, text, "Message from the administrator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }));
                    return (string)null;
                });
            }

            public string AdminCheckForUpdates() { return NobodySignedIn; }

            public void SerialInstalled() { }

            public string AdminRevokePhones() { return NobodySignedIn; }

            public UserAdminResult AdminUsers(string op)
            {
                return OnForm(form => form.RunAdminChange(op));
            }
        }

        private LoginForm(UserDatabase users, bool setup)
        {
            _users = users;
            _setup = setup;
            Text = setup ? "Create Administrator" : "Sign In";
            Subtitle = setup ? "First start: create the account that manages Card Studio" : "Card Studio · ID Card Printer";
            Glyph = setup ? Theme.IcoKey : Theme.IcoPeople;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;   // the first window of the app: it must be findable on the taskbar
            DimOwner = false;
            Resizable = false;
            KeyPreview = true;

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Surface, Padding = new Padding(24, 18, 24, 8),
                AutoSize = true
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            if (setup)
            {
                body.Controls.Add(new Label
                {
                    AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 12),
                    Text = "This administrator can do everything in Card Studio. More users, their roles and what Members may do " +
                           "are managed in Card Studio Admin (Users & Permissions…), which can also reset a forgotten password."
                });
                _txtName = AddField(body, "FULL NAME", false);
                _txtName.MaxLength = 60;
            }
            _txtUser = AddField(body, "USER NAME", false);
            _txtUser.MaxLength = UserDatabase.MaxUsernameLength;
            _txtPassword = AddField(body, "PASSWORD", true);
            if (setup) _txtConfirm = AddField(body, "CONFIRM PASSWORD", true);

            _chkRemember = new CheckBox
            {
                Text = "Remember password", AutoSize = true, Font = FieldFont, ForeColor = Theme.TextMain, BackColor = Theme.Surface,
                Margin = new Padding(0, 0, 0, 8)
            };
            body.Controls.Add(_chkRemember);

            _lblError = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.Danger, Margin = new Padding(0, 2, 0, 0),
                Visible = false, UseMnemonic = false
            };
            body.Controls.Add(_lblError);

            foreach (Control c in body.Controls)
                if (c is TextBox) c.TextChanged += (s, e) => ShowError(null);

            if (!setup && !string.IsNullOrEmpty(users.LastUsername))
            {
                _txtUser.Text = users.LastUsername;
                string saved = SavedPassword.Read(users);
                if (saved.Length > 0)
                {
                    _txtPassword.Text = saved;
                    _chkRemember.Checked = true;
                    _passwordFilled = true;
                }
            }
            // Another user signs in: the remembered password is not theirs.
            _txtUser.TextChanged += (s, e) =>
            {
                if (!_passwordFilled) return;
                _passwordFilled = false;
                _txtPassword.Clear();
                _chkRemember.Checked = false;
            };
            _txtPassword.TextChanged += (s, e) => _passwordFilled = false;   // typed over: no longer the remembered one

            var footer = ModalUi.Footer();
            _btnOk = ModalUi.Button(setup ? "Create & Sign In" : "Sign In", PillKind.Primary, (s, e) => TryAccept());
            var btnExit = ModalUi.Button("Exit", PillKind.Secondary);
            btnExit.DialogResult = DialogResult.Cancel;
            footer.Controls.Add(_btnOk);   // right-to-left flow: first = rightmost
            footer.Controls.Add(btnExit);
            AcceptButton = _btnOk;
            CancelButton = btnExit;

            Controls.Add(body);
            Controls.Add(footer);

            _lockTimer.Tick += (s, e) => TickLock();

            Size pref = body.GetPreferredSize(new Size(BodyWidth + 48, 0));
            ClientSize = new Size(BodyWidth + 48, HeaderHeight + pref.Height + 16 + ModalUi.FooterHeight);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();   // the first window of the app: in front of Explorer even when started from a shortcut
            TextBox first = _setup ? _txtName : _txtUser.TextLength > 0 ? _txtPassword : _txtUser;
            first.Focus();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _lockTimer.Dispose();
            base.Dispose(disposing);
        }

        private static TextBox AddField(TableLayoutPanel body, string caption, bool password)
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
            if (_lockLeft > 0) return;
            if (_setup) CreateAdministrator();
            else SignIn();
        }

        private void CreateAdministrator()
        {
            string error = _users.ValidateUsername(_txtUser.Text) ??
                           UserDatabase.ValidatePassword(_txtPassword.Text, _txtConfirm.Text);
            if (error != null)
            {
                ShowError(error);
                return;
            }
            UserAccount admin = _users.Add(_txtUser.Text, _txtName.Text, UserRole.Admin, _txtPassword.Text);
            Finish(admin);
        }

        private void SignIn()
        {
            if (_txtUser.Text.Trim().Length == 0)
            {
                ShowError(Lang.T("Enter your user name."));
                _txtUser.Focus();
                return;
            }
            string error;
            UserAccount account = _users.SignIn(_txtUser.Text, _txtPassword.Text, out error);
            if (account == null)
            {
                // The remembered password stopped working (changed or reset by an administrator, account disabled): forget it.
                if (_passwordFilled) ForgetSavedPassword();
                _failures++;
                _txtPassword.Clear();
                _txtPassword.Focus();
                if (_failures >= MaxTries)
                {
                    _failures = 0;
                    _lockLeft = LockSeconds;
                    TickLock();
                    _lockTimer.Start();
                }
                else
                {
                    ShowError(error);
                }
                return;
            }
            Finish(account);
        }

        private void ForgetSavedPassword()
        {
            _passwordFilled = false;
            _chkRemember.Checked = false;
            SavedPassword.Clear(_users);
            try
            {
                _users.Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Not saved now: the next successful sign-in saves it.
            }
        }

        /// <summary>Too many wrong passwords: Sign In counts down, then works again.</summary>
        private void TickLock()
        {
            if (_lockLeft <= 0)
            {
                _lockTimer.Stop();
                _btnOk.Enabled = true;
                ShowError(null);
                return;
            }
            _btnOk.Enabled = false;
            _lblError.Text = Lang.F("Too many wrong passwords. Try again in {0} seconds.", _lockLeft);
            _lblError.Visible = true;
            _lockLeft--;
        }

        private void Finish(UserAccount account)
        {
            account.LastSignIn = DateTime.Now;
            _users.LastUsername = account.Username;
            if (_chkRemember.Checked) SavedPassword.Write(_users, account.Username, _txtPassword.Text);
            else SavedPassword.Clear(_users);
            try
            {
                _users.Save();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // A new administrator that cannot be saved would be lost: stop. A sign-in time that cannot be saved is fine.
                if (_setup)
                {
                    _users.Accounts.Remove(account);
                    ShowError(Lang.T("The account could not be saved:") + " " + ex.Message);
                    return;
                }
            }
            Session.Start(_users, account);
            DialogResult = DialogResult.OK;
        }
    }
}
