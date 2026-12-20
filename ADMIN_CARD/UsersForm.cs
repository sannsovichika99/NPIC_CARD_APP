using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace CardStudio.Admin
{
    /// <summary>
    /// Users &amp; Permissions page: who can sign in to Card Studio on the selected PCs, their role (Admin or Member), and what
    /// Members may do there. Add, edit (name, role, new password, disabled) and delete users, set the Member Permissions every
    /// Member shares, and give one Member permissions of their own (Permissions…).
    /// With several PCs selected, the page shows the users of one of them (PC list at the top) and, while "Apply to all" is
    /// ticked, sends every change to all of them, by user name.
    ///
    /// Every change is one signed <see cref="AdminProtocol.UserSet"/> command (<see cref="UserAdmin"/>); Card Studio runs it on
    /// the PC, keeps at least one active administrator there, and answers with its new user list. Passwords are hashed here
    /// and never sent in plain text.
    /// </summary>
    //  ┌ Users & Permissions ────────────────────────────────────────────────────────┐
    //  │ PC [PC-01 (Room 204) ▾]   ☑ Apply changes to all 3 selected PCs              │
    //  │ 1 administrator · 3 members · Members may: Print Cards, Upload & Edit Photos  │
    //  │ Signed in now: Dara (dara)                                                    │
    //  │ ┌ Sok Dara  [Admin]  [signed in]                                          ┐ │
    //  │ │ dara · last sign-in 19-12-2026 08:12                                     │ │
    //  │ ├ Chan Vanna  [Member]  [Own permissions]                                  ┤ │
    //  │ │ vanna · 4 permissions of their own                                       │ │
    //  │ └──────────────────────────────────────────────────────────────────────────┘ │
    //  │ [Reload] [Member Permissions…]  [Permissions…] [Delete] [Edit…] [Add User…] [Close] │
    //  └──────────────────────────────────────────────────────────────────────────────┘
    internal sealed class UsersForm : ModalForm
    {
        /// <summary>Sends one command to one PC and waits for its reply (null = no answer).</summary>
        public delegate Task<AdminReply> Sender(Device pc, string command, string arg);

        private readonly List<Device> _targets;
        private readonly Sender _send;
        private readonly Action<Device, bool, string> _record;
        private readonly ComboBox _cboPc;      // null with one PC
        private readonly CheckBox _chkAll;     // null with one PC
        private readonly Label _lblInfo;
        private readonly ListBox _list;
        private readonly Button _btnAdd, _btnEdit, _btnDelete, _btnPerms, _btnUserPerms, _btnReload;

        private Device _shown;
        private RemoteUsers _users;   // of _shown; null until it answered
        private int _busy;

        /// <param name="targets">The online PCs to manage.</param>
        /// <param name="send">Sends a signed command (the main window's AdminClient).</param>
        /// <param name="record">Called with every PC's result of a change, for its Last command and the bell.</param>
        public UsersForm(List<Device> targets, Sender send, Action<Device, bool, string> record)
        {
            _targets = targets;
            _send = send;
            _record = record;
            Text = "Users & Permissions";
            Subtitle = targets.Count == 1
                ? "Who can sign in to Card Studio on " + targets[0].DisplayName + ", and what Members may do"
                : "Who can sign in to Card Studio on " + targets.Count + " PCs, and what Members may do";
            Glyph = Theme.IcoPeople;
            KeyPreview = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(860, work.Width), Math.Min(600, work.Height));
            MinimumSize = new Size(Math.Min(680, work.Width), Math.Min(440, work.Height));

            Panel pcBar = null;
            if (targets.Count > 1)
            {
                pcBar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Surface, Padding = new Padding(22, 10, 22, 0) };
                var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Surface };
                flow.Controls.Add(new Label
                {
                    Text = "PC", AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 7, 8, 0)
                });
                _cboPc = new ComboBox
                {
                    DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Font = new Font(CardFonts.UI, 9.75f),
                    Margin = new Padding(0, 2, 20, 0)
                };
                foreach (Device d in targets) _cboPc.Items.Add(d.DisplayName);
                _cboPc.SelectedIndexChanged += (s, e) => { if (_cboPc.SelectedIndex >= 0) LoadUsers(_targets[_cboPc.SelectedIndex]); };
                flow.Controls.Add(_cboPc);
                _chkAll = new CheckBox
                {
                    Text = "Apply changes to all " + targets.Count + " selected PCs", AutoSize = true, Checked = true,
                    BackColor = Theme.Surface, ForeColor = Theme.TextMain, Margin = new Padding(0, 6, 0, 0)
                };
                flow.Controls.Add(_chkAll);
                pcBar.Controls.Add(flow);
            }

            _lblInfo = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 58, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(22, 6, 22, 0), AutoEllipsis = true
            };

            _list = new ListBox
            {
                Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 52, IntegralHeight = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextMain
            };
            _list.DrawItem += DrawItem;
            _list.SelectedIndexChanged += (s, e) => UpdateButtons();
            _list.DoubleClick += (s, e) => EditSelected();
            var listHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 8), BackColor = Theme.Surface };
            listHost.Controls.Add(_list);

            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            _btnAdd = ModalUi.Button("Add User…", PillKind.Primary, (s, e) => AddUser());
            _btnEdit = ModalUi.Button("Edit…", PillKind.Secondary, (s, e) => EditSelected());
            _btnDelete = ModalUi.Button("Delete", PillKind.Secondary, (s, e) => DeleteSelected());
            _btnPerms = ModalUi.Button("Member Permissions…", PillKind.Ghost, (s, e) => EditMemberPermissions());
            _btnUserPerms = ModalUi.Button("Permissions…", PillKind.Secondary, (s, e) => EditUserPermissions());
            _btnReload = ModalUi.Button("Reload", PillKind.Ghost, (s, e) => LoadUsers(_shown));
            footer.Controls.Add(btnClose);    // first added = rightmost
            footer.Controls.Add(_btnAdd);
            footer.Controls.Add(_btnEdit);
            footer.Controls.Add(_btnDelete);
            footer.Controls.Add(_btnUserPerms);
            footer.Controls.Add(_btnPerms);
            footer.Controls.Add(_btnReload);

            Controls.Add(listHost);           // docking runs in reverse add order: Fill first, then the edges
            Controls.Add(_lblInfo);
            if (pcBar != null) Controls.Add(pcBar);
            Controls.Add(footer);
            CancelButton = btnClose;
            UpdateButtons();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_cboPc != null) _cboPc.SelectedIndex = 0;   // loads the first PC
            else LoadUsers(_targets[0]);
            _list.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.N: AddUser(); return true;
                case Keys.Control | Keys.P: EditUserPermissions(); return true;
                case Keys.F5: LoadUsers(_shown); return true;
                case Keys.Enter: if (_list.Focused) { EditSelected(); return true; } break;
                case Keys.Delete: if (_list.Focused) { DeleteSelected(); return true; } break;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private RemoteUser Selected { get { return _list.SelectedItem as RemoteUser; } }

        /// <summary>The PCs a change goes to: all the selected PCs while "Apply to all" is ticked, else the one shown.</summary>
        private List<Device> ChangeTargets
        {
            get { return _chkAll != null && _chkAll.Checked ? _targets : new List<Device> { _shown }; }
        }

        private bool IsSignedIn(RemoteUser u)
        {
            return u != null && _users != null && string.Equals(u.Username, _users.SignedIn, StringComparison.OrdinalIgnoreCase);
        }

        // ===================== Load / show =====================

        private async void LoadUsers(Device pc)
        {
            if (pc == null || _busy > 0) return;
            _shown = pc;
            _users = null;
            Fill(null);
            _lblInfo.Text = "Reading the users of " + pc.DisplayName + "…";
            SetBusy(true);
            AdminReply reply;
            try { reply = await _send(pc, AdminProtocol.Users, ""); }
            finally { if (!IsDisposed) SetBusy(false); }
            if (IsDisposed || _shown != pc) return;

            if (reply == null)
            {
                _lblInfo.Text = "No answer from " + pc.DisplayName + ". Card Studio must be open there, in a version that has " +
                                "Users & Permissions: send it Check for Updates first.";
                return;
            }
            RemoteUsers users = reply.Ok ? UserAdmin.Parse(reply.Data) : null;
            if (users == null)
            {
                _lblInfo.Text = pc.DisplayName + ": " + (string.IsNullOrEmpty(reply.Message) ? "the user list could not be read." : reply.Message);
                return;
            }
            _users = users;
            Fill(null);
        }

        private void Fill(string select)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            if (_users != null)
                foreach (RemoteUser u in _users.Accounts.OrderBy(a => a.Role).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
                    _list.Items.Add(u);
            _list.EndUpdate();
            if (_list.Items.Count > 0)
            {
                int index = select == null ? -1
                    : _list.Items.Cast<RemoteUser>().ToList().FindIndex(u => string.Equals(u.Username, select, StringComparison.OrdinalIgnoreCase));
                _list.SelectedIndex = Math.Max(0, index);
            }

            if (_users != null)
            {
                int admins = _users.Accounts.Count(a => a.IsAdmin), members = _users.Accounts.Count - admins;
                int own = _users.Accounts.Count(a => !a.IsAdmin && a.Permissions != null);
                RemoteUser me = _users.Find(_users.SignedIn);
                _lblInfo.Text = admins + (admins == 1 ? " administrator · " : " administrators · ") +
                                members + (members == 1 ? " member" : " members") +
                                (own > 0 ? " (" + own + " with their own permissions)" : "") +
                                (_users.More > 0 ? " (" + _users.More + " more not listed)" : "") +
                                " · Members may: " + MemberSummary() + "\n" +
                                (me != null ? "Signed in now: " + me.Name + " (" + me.Username + ")"
                                            : "Nobody is signed in now (the Sign In window is open).");
            }
            UpdateButtons();
        }

        private string MemberSummary()
        {
            string[] names = PermissionInfo.Grantable.Where(_users.MemberPermissions.Contains).Select(PermissionInfo.Title).ToArray();
            return names.Length == 0 ? "nothing but look up students and preview cards" : string.Join(", ", names);
        }

        private void SetBusy(bool busy)
        {
            _busy += busy ? 1 : -1;
            UseWaitCursor = _busy > 0;
            if (_cboPc != null) _cboPc.Enabled = _busy == 0;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            bool ready = _busy == 0 && _users != null;
            _btnAdd.Enabled = ready;
            _btnPerms.Enabled = ready;
            _btnEdit.Enabled = ready && Selected != null;
            _btnDelete.Enabled = ready && Selected != null;
            _btnUserPerms.Enabled = ready && Selected != null && !Selected.IsAdmin;   // Admins can do everything
            _btnReload.Enabled = _busy == 0 && _shown != null;
        }

        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var u = (RemoteUser)_list.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Graphics g = e.Graphics;
            Rectangle r = e.Bounds;

            using (var back = new SolidBrush(selected ? Theme.AccentSoft : Theme.Surface))
                g.FillRectangle(back, r);
            using (var line = new Pen(Theme.GridLine))
                g.DrawLine(line, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                          TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int x = r.Left + 12;
            Color titleColor = u.Disabled ? Theme.TextSoft : Theme.TextMain;
            using (var bold = new Font(_list.Font.FontFamily, 10f, FontStyle.Bold))
            {
                var titleRect = new Rectangle(x, r.Top + 6, r.Width - 24, 22);
                TextRenderer.DrawText(g, u.Name, bold, titleRect, titleColor, flags);
                int bx = x + TextRenderer.MeasureText(g, u.Name, bold, titleRect.Size, flags).Width + 8;
                bx = DrawBadge(g, bx, r.Top + 8, u.IsAdmin ? "Admin" : "Member", u.IsAdmin ? Theme.Accent : Theme.TextSoft);
                if (!u.IsAdmin && u.Permissions != null) bx = DrawBadge(g, bx, r.Top + 8, "Own permissions", Theme.Warning);
                if (u.Disabled) bx = DrawBadge(g, bx, r.Top + 8, "Disabled", Theme.Danger);
                if (IsSignedIn(u)) DrawBadge(g, bx, r.Top + 8, "Signed in", Theme.Success);
            }

            string detail = u.Username + "  ·  " + (string.IsNullOrEmpty(u.LastSignIn)
                ? "never signed in"
                : "last sign-in " + AppDate.Reformat(u.LastSignIn)) +
                (u.IsAdmin || u.Permissions == null ? ""
                    : "  ·  " + u.Permissions.Count + (u.Permissions.Count == 1 ? " permission" : " permissions") + " of their own");
            TextRenderer.DrawText(g, detail, _list.Font, new Rectangle(x, r.Top + 28, r.Width - 24, 18), Theme.TextSoft, flags);
        }

        /// <summary>Small filled pill with white text; returns the x after it.</summary>
        private int DrawBadge(Graphics g, int x, int y, string text, Color fill)
        {
            Size size = TextRenderer.MeasureText(text, _list.Font);
            var rect = new Rectangle(x, y, size.Width + 14, 18);
            using (GraphicsPath path = Theme.RoundRect(rect, 9f))
            using (var brush = new SolidBrush(fill))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(brush, path);
                g.SmoothingMode = SmoothingMode.Default;
            }
            TextRenderer.DrawText(g, text, _list.Font, rect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            return rect.Right + 6;
        }

        // ===================== Changes =====================

        /// <summary>Sends the change <paramref name="op"/> to <see cref="ChangeTargets"/> and shows the shown PC's new list.</summary>
        private async Task Change(string op, string what, string select)
        {
            List<Device> pcs = ChangeTargets;
            SetBusy(true);
            Tuple<Device, AdminReply>[] results;
            try
            {
                results = await Task.WhenAll(pcs.Select(async d => Tuple.Create(d, await _send(d, AdminProtocol.UserSet, op))));
            }
            finally
            {
                if (!IsDisposed) SetBusy(false);
            }

            var lines = new List<string>();
            int ok = 0;
            foreach (var r in results)
            {
                bool done = r.Item2 != null && r.Item2.Ok;
                string outcome = r.Item2 == null
                    ? "No answer (Card Studio closed, PC off, or a Card Studio version without Users & Permissions)."
                    : r.Item2.Message;
                if (done) ok++;
                _record(r.Item1, done, what + ": " + outcome);
                lines.Add((done ? "✓  " : "✗  ") + r.Item1.DisplayName + ": " + outcome);
                if (r.Item1 == _shown && r.Item2 != null)
                {
                    RemoteUsers users = UserAdmin.Parse(r.Item2.Data);
                    if (users != null) _users = users;
                }
            }
            if (IsDisposed) return;
            Fill(select);

            bool allOk = ok == results.Length;
            if (!allOk || results.Length > 1)
                AppDialog.Show(this, string.Join("\n\n", lines), what, MessageBoxButtons.OK,
                               allOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private string TargetText()
        {
            List<Device> pcs = ChangeTargets;
            return pcs.Count == 1 ? pcs[0].DisplayName : "all " + pcs.Count + " selected PCs";
        }

        private async void AddUser()
        {
            if (_users == null || _busy > 0) return;
            string op, username;
            using (var form = new UserEditForm(_users, null, TargetText()))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                username = form.Username;
                op = UserAdmin.AddOp(form.Username, form.DisplayName, form.Role, UserAdmin.HashOf(form.Password));
            }
            await Change(op, "Add User " + username, username);
        }

        private async void EditSelected()
        {
            RemoteUser u = Selected;
            if (u == null || _users == null || _busy > 0) return;
            string op;
            using (var form = new UserEditForm(_users, u, TargetText()))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                op = UserAdmin.EditOp(u.Username, form.DisplayName, form.Role, form.Disabled,
                                      form.Password.Length == 0 ? null : UserAdmin.HashOf(form.Password));
            }
            await Change(op, "Edit User " + u.Username, u.Username);
        }

        private async void DeleteSelected()
        {
            RemoteUser u = Selected;
            if (u == null || _users == null || _busy > 0) return;
            string text = "Delete the user \"" + u.Name + "\" (" + u.Username + ") on " + TargetText() + "?\n\n" +
                          "They can no longer sign in to Card Studio there" +
                          (IsSignedIn(u) ? ", and Card Studio signs them out now" : "") + ". " +
                          "To keep the account but stop it signing in, edit it and tick Disabled instead.";
            if (AppDialog.Show(this, text, "Delete User", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                               MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            await Change(UserAdmin.DeleteOp(u.Username), "Delete User " + u.Username, null);
        }

        private async void EditMemberPermissions()
        {
            if (_users == null || _busy > 0) return;
            string op;
            using (var form = new MemberPermissionsForm(_users.MemberPermissions, TargetText()))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                op = UserAdmin.PermissionsOp(form.Chosen);
            }
            string select = Selected == null ? null : Selected.Username;
            await Change(op, "Member Permissions", select);
        }

        /// <summary>Permissions… (Ctrl+P): what the selected Member may do, their own or the shared Member Permissions.</summary>
        private async void EditUserPermissions()
        {
            RemoteUser u = Selected;
            if (u == null || u.IsAdmin || _users == null || _busy > 0) return;
            string op;
            using (var form = new UserPermissionsForm(u, _users.MemberPermissions, TargetText()))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                op = UserAdmin.UserPermissionsOp(u.Username, form.Chosen);
            }
            await Change(op, "Permissions of " + u.Username, u.Username);
        }
    }

    /// <summary>Add User… / Edit…: full name, user name (new users only), role, password, disabled.</summary>
    internal sealed class UserEditForm : ModalForm
    {
        private const int BodyWidth = 400;
        private static readonly Font FieldFont = new Font(CardFonts.UI, 10.5f);
        private static readonly Font CaptionFont = new Font(CardFonts.UI, 8.25f, FontStyle.Bold);

        private readonly RemoteUsers _users;
        private readonly RemoteUser _account;   // null = a new user
        private readonly TextBox _txtName, _txtUser, _txtPassword, _txtConfirm;
        private readonly ComboBox _cboRole;
        private readonly CheckBox _chkDisabled;
        private readonly Label _lblError;

        public string DisplayName { get { return _txtName.Text.Trim(); } }
        public string Username { get { return _txtUser.Text.Trim(); } }
        public UserRole Role { get { return _cboRole.SelectedIndex == 0 ? UserRole.Admin : UserRole.Member; } }
        /// <summary>The new password; empty when editing and the password stays.</summary>
        public string Password { get { return _txtPassword.Text; } }
        public bool Disabled { get { return _chkDisabled != null && _chkDisabled.Checked; } }

        /// <param name="users">The users of the PC shown, to check the name and the last administrator against.</param>
        /// <param name="where">The PC or PCs the change goes to, for the subtitle.</param>
        public UserEditForm(RemoteUsers users, RemoteUser account, string where)
        {
            _users = users;
            _account = account;
            bool isNew = account == null;
            Text = isNew ? "Add User" : "Edit User";
            Subtitle = (isNew ? "A new person who can sign in to Card Studio · " : account.Username + " · ") + where;
            Glyph = isNew ? Theme.IcoAddPerson : Theme.IcoEdit;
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

            AddCaption(body, "ROLE");
            _cboRole = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, Font = FieldFont, Width = BodyWidth, Margin = new Padding(0, 0, 0, 12)
            };
            _cboRole.Items.Add("Admin — can do everything in Card Studio");
            _cboRole.Items.Add("Member — can do what Member Permissions allow");
            _cboRole.SelectedIndex = isNew || !account.IsAdmin ? 1 : 0;
            body.Controls.Add(_cboRole);

            _txtPassword = Field(body, isNew ? "PASSWORD" : "NEW PASSWORD (EMPTY = KEEP THE CURRENT ONE)", true);
            _txtConfirm = Field(body, "CONFIRM PASSWORD", true);

            if (!isNew)
            {
                _txtName.Text = account.DisplayName ?? "";
                _txtUser.Text = account.Username;
                _txtUser.ReadOnly = true;   // the user name is how they sign in: delete and add again to change it
                _txtUser.TabStop = false;
                _chkDisabled = new CheckBox
                {
                    Text = "Disabled — cannot sign in", AutoSize = true, Checked = account.Disabled, Margin = new Padding(0, 0, 0, 8),
                    BackColor = Theme.Surface
                };
                body.Controls.Add(_chkDisabled);
                if (string.Equals(account.Username, users.SignedIn, StringComparison.OrdinalIgnoreCase))
                    body.Controls.Add(new Label
                    {
                        AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 6),
                        Text = "This user is signed in on that PC now. Disabled signs them out there; a new role and " +
                               "its menus apply at once, without signing in again."
                    });
            }

            _lblError = new Label
            {
                AutoSize = true, MaximumSize = new Size(BodyWidth, 0), ForeColor = Theme.Danger, Margin = new Padding(0, 2, 0, 0),
                Visible = false, UseMnemonic = false
            };
            body.Controls.Add(_lblError);
            foreach (Control c in body.Controls)
                if (c is TextBox) c.TextChanged += (s, e) => ShowError(null);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button(isNew ? "Add User" : "Save", PillKind.Primary, (s, e) => TryAccept());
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

        private static void AddCaption(TableLayoutPanel body, string caption)
        {
            body.Controls.Add(new Label
            {
                Text = caption, AutoSize = true, Font = CaptionFont, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 4)
            });
        }

        private static TextBox Field(TableLayoutPanel body, string caption, bool password)
        {
            AddCaption(body, caption);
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
            _lblError.Text = message ?? "";
            _lblError.Visible = message != null;
        }

        private void TryAccept()
        {
            string error = null;
            if (_account == null)
            {
                string name = Username;
                if (name.Length == 0) error = "Enter a user name.";
                else if (!UserDatabase.IsWellFormedUsername(name))
                    error = "A user name has 3 to 32 letters (a–z), digits, dots, dashes or underscores, and starts with a letter or digit.";
                else if (_users.Find(name) != null) error = "The user name \"" + name + "\" is taken already on this PC.";
                if (error == null) error = UserDatabase.ValidatePassword(_txtPassword.Text, _txtConfirm.Text);
            }
            else
            {
                if (_txtPassword.TextLength > 0 || _txtConfirm.TextLength > 0)
                    error = UserDatabase.ValidatePassword(_txtPassword.Text, _txtConfirm.Text);
                // The last active administrator must stay one (Card Studio checks it again on every PC).
                bool losesAdmin = _account.IsAdmin && !_account.Disabled && (Role != UserRole.Admin || Disabled);
                if (error == null && losesAdmin && _users.Accounts.Count(a => a.IsAdmin && !a.Disabled) <= 1)
                    error = "There must always be at least one active administrator. Make another user an Admin first.";
            }
            if (error != null)
            {
                ShowError(error);
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>Users &amp; Permissions › Member Permissions…: tick what every Member may do (Admins can always do everything).</summary>
    internal sealed class MemberPermissionsForm : ModalForm
    {
        private readonly PermissionChecklist _list;
        private readonly Label _lblDetail;

        /// <summary>The ticked permissions, after Save.</summary>
        public IEnumerable<Permission> Chosen
        {
            get { return _list.Checked; }
        }

        public MemberPermissionsForm(ICollection<Permission> current, string where)
        {
            Text = "Member Permissions";
            Subtitle = "What every user with the Member role may do · " + where;
            Glyph = Theme.IcoKey;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(560, work.Width), Math.Min(660, work.Height));
            MinimumSize = new Size(Math.Min(460, work.Width), Math.Min(420, work.Height));

            var intro = new Label
            {
                Dock = DockStyle.Top, Height = 52, BackColor = Theme.Surface, ForeColor = Theme.TextSoft, UseMnemonic = false,
                Padding = new Padding(22, 8, 22, 0),
                Text = "Every Member can find students and preview cards. Tick what else they may do. " +
                       "Administrators can always do everything, and Members with their own permissions (Permissions…) " +
                       "keep theirs. A Member signed in now gets the change at once."
            };

            _list = new PermissionChecklist { Dock = DockStyle.Fill };
            _list.SetChecked(current);

            _lblDetail = new Label
            {
                Dock = DockStyle.Bottom, Height = 52, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextSoft, UseMnemonic = false,
                Padding = new Padding(22, 8, 22, 4), Text = PermissionChecklist.DetailHint
            };
            _list.DetailChanged += text => _lblDetail.Text = text;
            var listHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 4, 20, 8), BackColor = Theme.Surface };
            listHost.Controls.Add(_list);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Save", PillKind.Primary, (s, e) => DialogResult = DialogResult.OK);
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            Button all = ModalUi.Button("Tick All", PillKind.Ghost, (s, e) => TickAll(true));
            Button none = ModalUi.Button("Clear", PillKind.Ghost, (s, e) => TickAll(false));
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);
            footer.Controls.Add(none);
            footer.Controls.Add(all);
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(listHost);
            Controls.Add(_lblDetail);
            Controls.Add(intro);
            Controls.Add(footer);
        }

        private void TickAll(bool on)
        {
            _list.TickAll(on);
        }
    }

    /// <summary>
    /// Users &amp; Permissions › Permissions…: what one Member may do. Either the Member Permissions every Member shares
    /// (shown ticked but locked), or permissions of their own, which Member Permissions… then leaves alone.
    /// </summary>
    internal sealed class UserPermissionsForm : ModalForm
    {
        private readonly ICollection<Permission> _shared;
        private readonly CheckBox _chkShared;
        private readonly PermissionChecklist _list;
        private readonly Label _lblDetail;
        private readonly Button _btnAll, _btnNone;
        private List<Permission> _own;   // the user's own ticks, kept while "use the Member Permissions" is ticked

        /// <summary>After Save: the user's own permissions, or null = the Member Permissions.</summary>
        public IEnumerable<Permission> Chosen
        {
            get { return _chkShared.Checked ? null : _list.Checked.ToList(); }
        }

        public UserPermissionsForm(RemoteUser user, ICollection<Permission> shared, string where)
        {
            _shared = shared;
            _own = user.Permissions != null ? new List<Permission>(user.Permissions) : new List<Permission>(shared);
            Text = "User Permissions";
            Subtitle = user.Name + " (" + user.Username + ") · " + where;
            Glyph = Theme.IcoKey;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(560, work.Width), Math.Min(700, work.Height));
            MinimumSize = new Size(Math.Min(460, work.Width), Math.Min(440, work.Height));

            var top = new Panel { Dock = DockStyle.Top, Height = 86, BackColor = Theme.Surface, Padding = new Padding(22, 8, 22, 0) };
            _chkShared = new CheckBox
            {
                Dock = DockStyle.Top, Height = 26, Text = "Use the Member Permissions (what every Member may do)",
                Checked = user.Permissions == null, BackColor = Theme.Surface, ForeColor = Theme.TextMain
            };
            var intro = new Label
            {
                Dock = DockStyle.Fill, ForeColor = Theme.TextSoft, UseMnemonic = false, BackColor = Theme.Surface,
                Text = "Untick it to give " + user.Name + " permissions of their own: only this user gets them, and " +
                       "Member Permissions… no longer changes what they may do. Signed in now, they get the change at once."
            };
            top.Controls.Add(intro);
            top.Controls.Add(_chkShared);

            _list = new PermissionChecklist { Dock = DockStyle.Fill };

            _lblDetail = new Label
            {
                Dock = DockStyle.Bottom, Height = 52, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextSoft, UseMnemonic = false,
                Padding = new Padding(22, 8, 22, 4), Text = PermissionChecklist.DetailHint
            };
            _list.DetailChanged += text => _lblDetail.Text = text;
            var listHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 4, 20, 8), BackColor = Theme.Surface };
            listHost.Controls.Add(_list);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Save", PillKind.Primary, (s, e) => DialogResult = DialogResult.OK);
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            _btnAll = ModalUi.Button("Tick All", PillKind.Ghost, (s, e) => TickAll(true));
            _btnNone = ModalUi.Button("Clear", PillKind.Ghost, (s, e) => TickAll(false));
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);
            footer.Controls.Add(_btnNone);
            footer.Controls.Add(_btnAll);
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(listHost);
            Controls.Add(_lblDetail);
            Controls.Add(top);
            Controls.Add(footer);

            _chkShared.CheckedChanged += (s, e) =>
            {
                if (_chkShared.Checked) _own = _list.Checked.ToList();   // kept, in case it is unticked again
                ShowTicks();
            };
            ShowTicks();
        }

        /// <summary>Ticks the Member Permissions (locked, grey) or the user's own (editable).</summary>
        private void ShowTicks()
        {
            bool shared = _chkShared.Checked;
            _list.SetChecked(shared ? _shared : _own);
            _list.Locked = shared;
            _btnAll.Enabled = _btnNone.Enabled = !shared;
        }

        private void TickAll(bool on)
        {
            if (_chkShared.Checked) return;
            _list.TickAll(on);
        }
    }

    /// <summary>
    /// The permissions as a scrolling list under their area headings (<see cref="PermissionInfo.Groups"/>), for Member
    /// Permissions… and Permissions…. A heading's box ticks or clears its whole group, and shows a dash when only some of it
    /// is ticked. Pointing at (or moving the keyboard to) a row raises <see cref="DetailChanged"/> with what it allows.
    /// One owner-drawn, double-buffered control (no child check boxes), so it scrolls smoothly: the wheel glides to its
    /// target instead of jumping, and the slim scroll bar (<see cref="SlimScroll"/>) follows it.
    /// Keys: ↑ ↓ Home End PgUp PgDn move, Space ticks.
    /// </summary>
    //  ┌──────────────────────────────────────────┐
    //  │ [■] Students   8 of 8                    │
    //  │      [✓] Student List                    │
    //  │      [✓] Student Card  …                 │
    //  │ ──────────────────────────────────────── │
    //  │ [–] Printing   4 of 8                    │
    //  │      [✓] Print Cards                     │
    //  │      [ ] Print Setup  …                  │
    //  └──────────────────────────────────────────┘
    internal sealed class PermissionChecklist : ScrollableControl
    {
        public const string DetailHint = "Point at a permission to see what it allows. A heading's box ticks or clears its whole group.";

        private const double GlideMs = 70;   // time constant of the wheel glide: about 95 % of the way after 3 × this

        private static readonly Font HeadFont = new Font(CardFonts.UI, 10f, FontStyle.Bold);
        private static readonly Font ItemFont = new Font(CardFonts.UI, 10f);

        private sealed class Row
        {
            public PermissionGroup Group;
            public Permission Perm;     // items only
            public bool IsHead;
            public int Top, Gap, Height;   // Gap: space above a heading (with its divider), part of the row for clicks
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly HashSet<Permission> _on = new HashSet<Permission>();
        private readonly Timer _glide = new Timer { Interval = 10 };
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        private int _contentHeight, _hover = -1, _focus = -1, _detailRow = -2, _setY;
        private double _y, _targetY;   // scroll position (pixels down) while gliding, and where it is going
        private bool _locked, _setting;

        /// <summary>Text for the description line: what the permission (or group) under the pointer allows.</summary>
        public event Action<string> DetailChanged;

        public PermissionChecklist()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AutoScroll = true;
            BackColor = Theme.Surface;
            foreach (PermissionGroup g in PermissionInfo.Groups)
            {
                _rows.Add(new Row { Group = g, IsHead = true });
                foreach (Permission p in g.Items) _rows.Add(new Row { Group = g, Perm = p });
            }
            _glide.Tick += (s, e) => GlideStep();
            Relayout();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _glide.Dispose();
            base.Dispose(disposing);
        }

        // ---------- public API ----------

        /// <summary>The ticked permissions, in <see cref="PermissionInfo.Grantable"/> order.</summary>
        public IEnumerable<Permission> Checked
        {
            get { return PermissionInfo.Grantable.Where(_on.Contains).ToList(); }
        }

        /// <summary>Shown but not changeable (grey), e.g. while a user follows the Member Permissions.</summary>
        public bool Locked
        {
            get { return _locked; }
            set { _locked = value; Invalidate(); }
        }

        /// <summary>Ticks exactly <paramref name="on"/>; works while <see cref="Locked"/>.</summary>
        public void SetChecked(ICollection<Permission> on)
        {
            _on.Clear();
            foreach (Permission p in PermissionInfo.Grantable) if (on.Contains(p)) _on.Add(p);
            Invalidate();
        }

        public void TickAll(bool on)
        {
            if (_locked) return;
            SetChecked(on ? (ICollection<Permission>)PermissionInfo.Grantable : new Permission[0]);
        }

        // ---------- layout ----------

        private int S(int v) { return (int)Math.Round(v * DeviceDpi / 96f); }

        private void Relayout()
        {
            int y = S(2);
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                r.Gap = r.IsHead && i > 0 ? S(14) : 0;
                r.Top = y;
                r.Height = r.Gap + (r.IsHead ? HeadFont.Height + S(12) : ItemFont.Height + S(10));
                y += r.Height;
            }
            _contentHeight = y + S(6);
            AutoScrollMinSize = new Size(0, _contentHeight);
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Relayout();   // DeviceDpi is the monitor's from here on
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            Relayout();
        }

        private int ScrollY { get { return -AutoScrollPosition.Y; } }

        private int MaxY { get { return Math.Max(0, _contentHeight - ClientSize.Height); } }

        private int RowAt(int clientY)
        {
            int y = clientY + ScrollY;
            for (int i = 0; i < _rows.Count; i++)
                if (y >= _rows[i].Top && y < _rows[i].Top + _rows[i].Height) return i;
            return -1;
        }

        // ---------- smooth scrolling ----------

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            var handled = e as HandledMouseEventArgs;
            if (handled != null) handled.Handled = true;   // not passed on to the window behind
            if (MaxY == 0) return;
            int lines = SystemInformation.MouseWheelScrollLines;
            double notch = lines < 0 ? ClientSize.Height - S(40) : Math.Max(1, lines) * (ItemFont.Height + S(10));
            if (!_glide.Enabled) _y = _targetY = ScrollY;
            GlideTo(_targetY - e.Delta * notch / 120.0);   // touchpads send small deltas: they glide by a little
        }

        /// <summary>Scrolls smoothly to <paramref name="y"/> pixels down (clamped).</summary>
        private void GlideTo(double y)
        {
            _targetY = Math.Max(0, Math.Min(MaxY, y));
            if (!_glide.Enabled)
            {
                _y = _setY = ScrollY;
                _clock.Restart();
                _glide.Start();
            }
        }

        private void GlideStep()
        {
            if (ScrollY != _setY) { _glide.Stop(); return; }   // moved by someone else (the slim bar dragged): let go
            double dt = _clock.Elapsed.TotalMilliseconds;
            _clock.Restart();
            _y += (_targetY - _y) * (1 - Math.Exp(-dt / GlideMs));
            if (Math.Abs(_targetY - _y) < 0.5) _y = _targetY;
            SetScrollY((int)Math.Round(_y));
            if (_y == _targetY) _glide.Stop();
            UpdateHover(PointToClient(Cursor.Position));   // the rows move under a still pointer
        }

        private void SetScrollY(int y)
        {
            int old = ScrollY;
            if (y == old) return;
            _setting = true;
            AutoScrollPosition = new Point(0, y);
            _setY = ScrollY;
            // Setting the position raises no Scroll event; the slim bar listens for one to follow at once.
            OnScroll(new ScrollEventArgs(ScrollEventType.ThumbPosition, old, _setY, ScrollOrientation.VerticalScroll));
            _setting = false;
            Invalidate();
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            if (_setting) return;
            _glide.Stop();   // the native bar or keyboard scrolled: follow it
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_glide.Enabled) _targetY = Math.Min(_targetY, MaxY);
        }

        /// <summary>Glides just far enough that row <paramref name="i"/> is fully in view.</summary>
        private void BringIntoView(int i)
        {
            Row r = _rows[i];
            double at = _glide.Enabled ? _targetY : ScrollY;
            int top = r.Top + r.Gap - S(4), bottom = r.Top + r.Height + S(4);
            if (i == 0) top = 0;
            if (top < at) GlideTo(top);
            else if (bottom > at + ClientSize.Height) GlideTo(bottom - ClientSize.Height);
        }

        // ---------- pointer and keys ----------

        private void UpdateHover(Point client)
        {
            int i = ClientRectangle.Contains(client) ? RowAt(client.Y) : -1;
            if (i == _hover) return;
            _hover = i;
            Invalidate();
            if (i >= 0) ShowDetail(i);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHover(e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Focused) Focus();
            int i = RowAt(e.Y);
            if (e.Button != MouseButtons.Left || i < 0) return;
            _focus = i;
            Toggle(i);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (_focus < 0) _focus = 0;
            ShowDetail(_focus);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int page = Math.Max(1, ClientSize.Height / (ItemFont.Height + S(10)) - 1);
            int to = _focus;
            switch (e.KeyCode)
            {
                case Keys.Up: to--; break;
                case Keys.Down: to++; break;
                case Keys.Home: to = 0; break;
                case Keys.End: to = _rows.Count - 1; break;
                case Keys.PageUp: to -= page; break;
                case Keys.PageDown: to += page; break;
                case Keys.Space: if (_focus >= 0) Toggle(_focus); e.Handled = true; return;
                default: return;
            }
            e.Handled = true;
            to = Math.Max(0, Math.Min(_rows.Count - 1, to));
            if (to == _focus) return;
            _focus = to;
            BringIntoView(to);
            ShowDetail(to);
            Invalidate();
        }

        private void Toggle(int i)
        {
            if (_locked) return;
            Row r = _rows[i];
            if (r.IsHead)
            {
                bool on = State(r) != CheckState.Checked;
                foreach (Permission p in r.Group.Items) { if (on) _on.Add(p); else _on.Remove(p); }
            }
            else if (!_on.Remove(r.Perm)) _on.Add(r.Perm);
            Invalidate();
        }

        private void ShowDetail(int i)
        {
            if (i == _detailRow || DetailChanged == null) return;
            _detailRow = i;
            Row r = _rows[i];
            DetailChanged(r.IsHead
                ? r.Group.Title + ": " + string.Join(", ", r.Group.Items.Select(PermissionInfo.Title))
                : PermissionInfo.Describe(r.Perm));
        }

        private CheckState State(Row r)
        {
            if (!r.IsHead) return _on.Contains(r.Perm) ? CheckState.Checked : CheckState.Unchecked;
            int ticked = r.Group.Items.Count(_on.Contains);
            return ticked == 0 ? CheckState.Unchecked : ticked == r.Group.Items.Length ? CheckState.Checked : CheckState.Indeterminate;
        }

        // ---------- painting ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int dy = AutoScrollPosition.Y, width = ClientSize.Width;
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                          TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row r = _rows[i];
                int top = r.Top + dy;
                if (top > e.ClipRectangle.Bottom) break;
                if (top + r.Height < e.ClipRectangle.Top) continue;

                if (r.Gap > 0)
                    using (var pen = new Pen(Theme.GridLine))
                        g.DrawLine(pen, S(4), top + r.Gap / 2, width - S(4), top + r.Gap / 2);

                var band = new Rectangle(0, top + r.Gap, width - 1, r.Height - r.Gap);
                if (i == _hover && !_locked)
                    using (GraphicsPath path = Theme.RoundRect(band, S(6)))
                    using (var fill = new SolidBrush(Theme.SurfaceHover))
                        g.FillPath(fill, path);
                if (i == _focus && Focused && ShowFocusCues)
                    using (GraphicsPath path = Theme.RoundRect(new RectangleF(band.X + 0.5f, band.Y + 0.5f, band.Width - 1, band.Height - 1), S(6)))
                    using (var pen = new Pen(Theme.AccentOutline))
                        g.DrawPath(pen, path);

                int box = S(16);
                var boxRect = new Rectangle((r.IsHead ? S(6) : S(32)), band.Y + (band.Height - box) / 2, box, box);
                DrawBox(g, boxRect, State(r));

                int x = boxRect.Right + S(10);
                Color ink = _locked ? Theme.TextSoft : Theme.TextMain;
                if (r.IsHead)
                {
                    var text = new Rectangle(x, band.Y, Math.Max(0, width - x - S(6)), band.Height);
                    TextRenderer.DrawText(g, r.Group.Title, HeadFont, text, ink, flags);
                    int w = TextRenderer.MeasureText(g, r.Group.Title, HeadFont, text.Size, flags).Width;
                    string count = r.Group.Items.Count(_on.Contains) + " of " + r.Group.Items.Length;
                    var countRect = new Rectangle(x + w + S(10), band.Y, Math.Max(0, width - x - w - S(16)), band.Height);
                    TextRenderer.DrawText(g, count, ItemFont, countRect, Theme.TextMuted, flags);
                }
                else
                    TextRenderer.DrawText(g, PermissionInfo.Title(r.Perm), ItemFont,
                        new Rectangle(x, band.Y, Math.Max(0, width - x - S(6)), band.Height), ink, flags);
            }
        }

        /// <summary>A rounded box: outlined when clear, filled with the accent (grey when locked) and a tick or a dash otherwise.</summary>
        private void DrawBox(Graphics g, Rectangle box, CheckState state)
        {
            var rect = new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1, box.Height - 1);
            using (GraphicsPath path = Theme.RoundRect(rect, S(4)))
            {
                if (state == CheckState.Unchecked)
                {
                    using (var fill = new SolidBrush(Theme.Surface)) g.FillPath(fill, path);
                    using (var pen = new Pen(_locked ? Theme.Border : Theme.TextMuted, S(1) * 1.5f)) g.DrawPath(pen, path);
                    return;
                }
                using (var fill = new SolidBrush(_locked ? Theme.TextMuted : Theme.Accent)) g.FillPath(fill, path);
            }
            if (state == CheckState.Checked)
                using (var pen = new Pen(Color.White, Math.Max(1.6f, S(2) * 0.9f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[]
                    {
                        new PointF(rect.X + rect.Width * 0.24f, rect.Y + rect.Height * 0.52f),
                        new PointF(rect.X + rect.Width * 0.43f, rect.Y + rect.Height * 0.71f),
                        new PointF(rect.X + rect.Width * 0.77f, rect.Y + rect.Height * 0.31f)
                    });
            else
                using (var dash = new SolidBrush(Color.White))
                    g.FillRectangle(dash, box.X + S(4), box.Y + box.Height / 2 - S(1), box.Width - S(8), Math.Max(2, S(2)));
        }
    }
}
