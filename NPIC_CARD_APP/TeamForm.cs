using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// App › Team… (<see cref="Permission.Team"/>): PCs that share the print history, student tags and RFID cards
    /// (<see cref="TeamLink"/>). In no team: create one on this PC, or join one found on the network with its team code. In a
    /// team: its PCs and who works on them, what was synced, the team code (host), and Leave Team / End Team.
    /// </summary>
    public class TeamForm : ModalForm
    {
        private static readonly Font CodeFont = new Font("Consolas", 18f, FontStyle.Bold);
        private static readonly Font HeadFont = new Font(CardFonts.UI, 11f, FontStyle.Bold);
        private static readonly Font FieldFont = new Font(CardFonts.UI, 10.5f);
        private const string FirewallRuleName = "Card Studio Team";
        private const int ColumnText = 330;

        private readonly TeamLink _team;
        private readonly AppSettings _settings;
        private readonly Action _saveSettings;
        private readonly Panel _body;
        private readonly FlowLayoutPanel _footer;
        private readonly Timer _timer;   // "2 min ago", and a PC that went quiet

        /// <summary>Team Photos… was clicked: the window closed for that page, which the main window opens.</summary>
        public bool PhotosChosen { get; private set; }

        private TeamRole _shownRole;
        private bool _built, _busy;
        private bool _refreshQueued;

        // In no team
        private TextBox _txtName, _txtCode, _txtAddress;
        private ListView _found;
        private Label _lblFound, _lblJoinError;
        private PillButton _btnJoin, _btnCreate, _btnSearch;
        // In a team
        private Label _lblState, _lblSync, _lblCode;
        private ListView _members, _log;
        private PillButton _btnRemove;

        /// <param name="saveSettings">Saves <paramref name="settings"/> to disk (the main window's settings object).</param>
        public TeamForm(TeamLink team, AppSettings settings, Action saveSettings)
        {
            _team = team;
            _settings = settings;
            _saveSettings = saveSettings;

            Text = "Team";
            Subtitle = "Share print history, student tags and RFID cards with other PCs on the same network";
            Glyph = Theme.IcoPeople;
            Resizable = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(840, work.Width), Math.Min(720, work.Height));
            MinimumSize = new Size(Math.Min(780, work.Width), Math.Min(700, work.Height));

            _body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            _footer = ModalUi.Footer();
            Controls.Add(_body);
            Controls.Add(_footer);

            _timer = new Timer { Interval = 5000 };
            _timer.Tick += (s, e) => RefreshState();
            _team.Changed += OnChanged;
            RefreshState();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _timer.Start();
            if (_shownRole == TeamRole.None) SearchTeams();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true;   // joining: a few seconds
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _team.Changed -= OnChanged;
            _timer.Dispose();
            base.OnFormClosed(e);
        }

        private void OnChanged()   // worker threads
        {
            if (_refreshQueued || IsDisposed || !IsHandleCreated) return;
            _refreshQueued = true;
            try
            {
                BeginInvoke((Action)(() =>
                {
                    _refreshQueued = false;
                    if (!IsDisposed && !_busy) RefreshState();
                }));
            }
            catch (InvalidOperationException) { }
        }

        private void RefreshState()
        {
            if (_busy) return;
            TeamRole role = _team.Role;
            if (!_built || role != _shownRole)
            {
                _built = true;
                _shownRole = role;
                Build(role);
            }
            if (role != TeamRole.None) ShowTeam(role);
        }

        private void Build(TeamRole role)
        {
            SuspendLayout();
            foreach (Control c in _body.Controls.Cast<Control>().Concat(_footer.Controls.Cast<Control>()).ToList()) c.Dispose();
            CancelButton = null;
            AcceptButton = null;
            Button close = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            _footer.Controls.Add(close);
            CancelButton = close;
            if (role == TeamRole.None) BuildStart();
            else BuildTeam(role);
            ResumeLayout(true);
        }

        // ===================== In no team: create or join =====================

        private void BuildStart()
        {
            var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14, 14, 14, 8) };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // ---- Join ----
            TableLayoutPanel join = Column();
            join.Controls.Add(Head("Join a team"));
            join.Controls.Add(Note("Choose the team, then type the team code shown on the host PC (App › Team…)."));
            _found = new ListView
            {
                View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.SurfaceAlt, ForeColor = Theme.TextMain,
                Dock = DockStyle.Fill, Height = 110, Margin = new Padding(0, 4, 0, 4)
            };
            _found.Columns.Add("Team", 150);
            _found.Columns.Add("Host PC", 150);
            _found.Resize += (s, e) => SplitColumns(_found);
            _found.SelectedIndexChanged += (s, e) =>
            {
                if (_found.SelectedItems.Count == 0) return;
                _txtAddress.Text = ((TeamFound)_found.SelectedItems[0].Tag).Address;
                _txtCode.Focus();
            };
            join.Controls.Add(_found);
            var searchRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8) };
            _btnSearch = ModalUi.ToolButton("Search Again", (s, e) => SearchTeams());
            _lblFound = new Label { AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(4, 8, 0, 0), MaximumSize = new Size(ColumnText - 110, 0) };
            searchRow.Controls.Add(_btnSearch);
            searchRow.Controls.Add(_lblFound);
            join.Controls.Add(searchRow);
            join.Controls.Add(Caption("Address of the host PC"));
            join.Controls.Add(_txtAddress = Field(120));
            join.Controls.Add(Caption("Team code"));
            join.Controls.Add(_txtCode = Field(16));
            _txtCode.CharacterCasing = CharacterCasing.Upper;
            _txtCode.TextChanged += (s, e) => ShowJoinError("");
            _txtCode.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.Handled = e.SuppressKeyPress = true;
                JoinTeam();
            };
            _btnJoin = ModalUi.Button("Join Team", PillKind.Primary, (s, e) => JoinTeam());
            _btnJoin.Margin = new Padding(0, 0, 0, 4);
            join.Controls.Add(_btnJoin);
            _lblJoinError = Note("");
            _lblJoinError.ForeColor = Theme.Danger;
            join.Controls.Add(_lblJoinError);

            // ---- Create ----
            TableLayoutPanel create = Column();
            create.Controls.Add(Head("Create a team"));
            create.Controls.Add(Note("This PC becomes the host. The other PCs join it with the team code, and sync while Card Studio is open here."));
            create.Controls.Add(Caption("Team name"));
            create.Controls.Add(_txtName = Field(40));
            _txtName.Text = Environment.MachineName;
            _btnCreate = ModalUi.Button("Create Team", PillKind.Primary, (s, e) => CreateTeam());
            _btnCreate.Margin = new Padding(0, 0, 0, 18);
            create.Controls.Add(_btnCreate);
            create.Controls.Add(Head("What the team shares"));
            create.Controls.Add(Note("Print history, student tags with the tag list, and RFID cards with their history (lost cards are blocked on every PC)."));
            create.Controls.Add(Note("Student photos: the other PCs download them from the host PC with Team Photos…, when they choose to."));
            create.Controls.Add(Note("Not shared: student lists, card designs, settings and users."));
            create.Controls.Add(Note("When two PCs change the same thing, the newest change is kept. Print history deleted on one PC stays on the others."));

            columns.Controls.Add(join, 0, 0);
            columns.Controls.Add(create, 1, 0);
            _body.Controls.Add(columns);
        }

        private async void SearchTeams()
        {
            _btnSearch.Enabled = false;
            _lblFound.Text = Lang.T("Searching…");
            List<TeamFound> teams = await Task.Run(() => TeamProtocol.Discover(TeamProtocol.DefaultPort, 2000));
            if (IsDisposed || _shownRole != TeamRole.None || _found.IsDisposed) return;
            _btnSearch.Enabled = true;
            _found.Items.Clear();
            foreach (TeamFound t in teams)
                _found.Items.Add(new ListViewItem(new[] { t.TeamName, t.Computer + "  (" + t.Address + ")" }) { Tag = t });
            _lblFound.Text = teams.Count == 0 ? Lang.T("No team found. You can type the address.") : "";
            if (teams.Count == 1 && _txtAddress.TextLength == 0) _found.Items[0].Selected = true;
        }

        private void CreateTeam()
        {
            if (!Allowed()) return;
            string name = _txtName.Text.Trim();
            if (name.Length == 0) { _txtName.Focus(); return; }
            try { _team.Create(name); }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _saveSettings();
            RebuildAfterClick();
        }

        /// <summary>Not at once: the page is built again, and the button clicked must not be gone before its click is over.</summary>
        private void RebuildAfterClick() { BeginInvoke((Action)(() => { if (!IsDisposed) RefreshState(); })); }

        private async void JoinTeam()
        {
            if (_busy || !Allowed()) return;
            string code = TeamProtocol.NormalizeCode(_txtCode.Text), address = _txtAddress.Text.Trim();
            if (address.Length == 0) { ShowJoinError(Lang.T("Choose a team in the list, or type the address of the host PC.")); return; }
            if (code == null)
            {
                ShowJoinError(Lang.T("A team code has 10 letters and digits, like K7QMP-4XWRT."));
                _txtCode.Focus();
                return;
            }
            var found = _found.SelectedItems.Count == 0 ? null : (TeamFound)_found.SelectedItems[0].Tag;
            if (found != null && found.Address != address) found = null;   // another address was typed
            if (AppDialog.Show(this, Lang.F("Join the team \"{0}\"?", found == null ? address : found.TeamName) + "\n\n" +
                                     Lang.T("The print history, student tags and RFID cards of this PC and of the team are put together on every PC. " +
                                            "This cannot be undone: make a backup first if you may need to go back."),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            string error = null;
            SetBusy(true);
            try { await Task.Run(() => _team.Join(address, found == null ? TeamProtocol.DefaultPort : found.Port, code)); }
            catch (TeamException ex) { error = ex.Message; }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is System.Net.Sockets.SocketException ||
                                       ex is InvalidOperationException) { error = ex.Message; }
            SetBusy(false);
            if (error != null)
            {
                ShowJoinError(error);
                _txtCode.Focus();
                return;
            }
            _saveSettings();
            RefreshState();
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _btnJoin.Text = Lang.T(busy ? "Joining…" : "Join Team");
            _btnJoin.Enabled = _btnCreate.Enabled = _txtCode.Enabled = _txtAddress.Enabled = _found.Enabled = !busy;
            UseWaitCursor = busy;
            if (busy) ShowJoinError("");
        }

        private void ShowJoinError(string text) { _lblJoinError.Text = text; }

        // ===================== In a team =====================

        private void BuildTeam(TeamRole role)
        {
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(22, 16, 22, 10) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130f));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            Label name = Value(_settings.TeamName);
            Lang.Keep(name);
            name.Font = HeadFont;
            AddRow(table, "Team", name);
            AddRow(table, "Status", _lblState = Value(""));
            if (role == TeamRole.Host)
            {
                var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                _lblCode = Value("");
                _lblCode.Font = CodeFont;
                _lblCode.ForeColor = Theme.Accent;
                PillButton copy = ModalUi.ToolButton("Copy", (s, e) => CopyCode());
                copy.Margin = new Padding(10, 6, 0, 0);
                row.Controls.Add(_lblCode);
                row.Controls.Add(copy);
                AddRow(table, "Team code", row);
                AddRow(table, "", Soft("On the other PC: App › Team… › Join a team, then type this code. Give it only to staff."));
                AddRow(table, "PC address", Value(string.Join("   ", MobileLinkServer.LocalAddresses())));
            }
            else
            {
                Label host = Value(_settings.TeamHostName);
                Lang.Keep(host);
                AddRow(table, "Host PC", host);
            }
            AddRow(table, "Last sync", _lblSync = Value(""));

            _members = List();
            _members.Columns.Add("PC", 180);
            _members.Columns.Add("User", 180);
            _members.Columns.Add("Status", 220);
            _members.Resize += (s, e) => SplitColumns(_members);
            _members.SelectedIndexChanged += (s, e) => UpdateRemove();
            _log = List();
            _log.Columns.Add("Time", 70);
            _log.Columns.Add("PC", 150);
            _log.Columns.Add("What happened", 400);
            _log.Resize += (s, e) => _log.Columns[2].Width = Math.Max(120, _log.ClientSize.Width - 224);
            AddWide(table, Title("PCs in the team"), 0);
            AddWide(table, _members, 45);
            AddWide(table, Title("Activity"), 0);
            AddWide(table, _log, 55);
            _body.Controls.Add(table);

            if (role == TeamRole.Host)
            {
                _footer.Controls.Add(ModalUi.Button("Allow in Firewall", PillKind.Secondary, (s, e) => AllowInFirewall()));
                _footer.Controls.Add(ModalUi.Button("New Team Code", PillKind.Secondary, (s, e) => NewCode()));
                _footer.Controls.Add(_btnRemove = ModalUi.Button("Remove PC", PillKind.Secondary, (s, e) => RemovePc()));
                _footer.Controls.Add(ModalUi.Button("End Team", PillKind.Ghost, (s, e) => LeaveTeam()));
            }
            else
            {
                _btnRemove = null;
                _footer.Controls.Add(ModalUi.Button("Sync Now", PillKind.Primary, (s, e) => _team.SyncNow()));
                _footer.Controls.Add(ModalUi.Button("Team Photos…", PillKind.Secondary, (s, e) =>
                {
                    PhotosChosen = true;
                    DialogResult = DialogResult.OK;
                }));
                _footer.Controls.Add(ModalUi.Button("Leave Team", PillKind.Ghost, (s, e) => LeaveTeam()));
            }
        }

        private void ShowTeam(TeamRole role)
        {
            List<TeamMember> members = _team.Members();
            string problem = _team.Problem;
            switch (_team.State)
            {
                case TeamLinkState.Online:
                    _lblState.Text = "● " + (role == TeamRole.Host ? Lang.T("This PC is the host") : Lang.T("Connected"));
                    _lblState.ForeColor = Theme.Success;
                    break;
                case TeamLinkState.Connecting:
                    _lblState.Text = "● " + Lang.T("Connecting…");
                    _lblState.ForeColor = Theme.TextMuted;
                    break;
                case TeamLinkState.Offline:
                    _lblState.Text = "● " + problem + " " + Lang.T("This PC goes on working, and syncs when the host is back.");
                    _lblState.ForeColor = Theme.Warning;
                    break;
                default:
                    _lblState.Text = "● " + problem;
                    _lblState.ForeColor = Theme.Danger;
                    break;
            }
            if (role == TeamRole.Host) _lblCode.Text = string.IsNullOrEmpty(_settings.TeamCode) ? "—" : _settings.TeamCode;
            DateTime? sync = _team.LastSync;
            _lblSync.Text = sync.HasValue ? AppDate.FormatWithTime(sync.Value) : Lang.T("Not yet");

            string chosen = SelectedMember();
            _members.BeginUpdate();
            _members.Items.Clear();
            foreach (TeamMember m in members)
            {
                string status = m.Online ? Lang.T("Online") : Lang.F("Offline since {0}", AppDate.FormatWithTime(m.LastSeenUtc.ToLocalTime()));
                bool me = m.Id == _settings.TeamMemberId;
                string note = m.IsHost && me ? Lang.T("Host, this PC") : m.IsHost ? Lang.T("Host") : me ? Lang.T("This PC") : "";
                _members.Items.Add(new ListViewItem(new[] { m.Computer, m.User, status + (note.Length > 0 ? "  ·  " + note : "") })
                {
                    Tag = m, ForeColor = m.Online ? Theme.TextMain : Theme.TextMuted, Selected = m.Id == chosen
                });
            }
            _members.EndUpdate();
            UpdateRemove();

            List<TeamEvent> events = _team.RecentEvents();
            string stamp = events.Count + "|" + (events.Count == 0 ? "" : events[events.Count - 1].At.Ticks.ToString());
            if (!Equals(_log.Tag, stamp))
            {
                _log.Tag = stamp;
                _log.BeginUpdate();
                _log.Items.Clear();
                foreach (TeamEvent e in Enumerable.Reverse(events))
                    _log.Items.Add(new ListViewItem(new[] { e.At.ToString("HH:mm:ss"), e.Who, e.Text })
                        { ForeColor = e.Problem ? Theme.Danger : Theme.TextMain, ToolTipText = e.Text });
                _log.EndUpdate();
            }
        }

        private string SelectedMember()
        {
            return _members.SelectedItems.Count == 0 ? null : ((TeamMember)_members.SelectedItems[0].Tag).Id;
        }

        private void UpdateRemove()
        {
            if (_btnRemove == null) return;
            string id = SelectedMember();
            _btnRemove.Enabled = id != null && id != _settings.TeamMemberId;
        }

        private void CopyCode()
        {
            try { Clipboard.SetText(_settings.TeamCode); }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException || ex is ArgumentNullException) { }
        }

        private void NewCode()
        {
            if (!Allowed()) return;
            if (!Ask("Make a new team code?\n\nEvery other PC must leave the team and join it again with the new code. " +
                     "Use this when the code was shared by mistake.")) return;
            _team.NewCode();
            _saveSettings();
            RefreshState();
        }

        private void RemovePc()
        {
            if (!Allowed() || _members.SelectedItems.Count == 0) return;
            var m = (TeamMember)_members.SelectedItems[0].Tag;
            if (!Ask(Lang.F("Remove {0} from the team?", m.Computer) + "\n\n" +
                     Lang.T("It keeps the data it has, and no longer syncs. To keep it from joining again, also make a new team code."))) return;
            _team.Remove(m.Id);
            RefreshState();
        }

        private void LeaveTeam()
        {
            if (!Allowed()) return;
            if (!Ask(_team.Role == TeamRole.Host
                    ? "End the team?\n\nThe other PCs stop syncing. Every PC keeps the data it has."
                    : "Leave the team?\n\nThis PC stops syncing and keeps the data it has.")) return;
            _team.Leave();
            _saveSettings();
            RebuildAfterClick();
            BeginInvoke((Action)(() => { if (!IsDisposed && _shownRole == TeamRole.None) SearchTeams(); }));
        }

        /// <summary>
        /// Lets other PCs of private and domain networks (never public Wi-Fi) reach this program on the team port, by TCP and UDP.
        /// Needs administrator rights, so Windows asks first.
        /// </summary>
        private void AllowInFirewall()
        {
            string rule = "netsh advfirewall firewall add rule name=\"" + FirewallRuleName + "\" dir=in action=allow protocol={0} localport=" +
                          _team.Port + " profile=private,domain program=\"" + Application.ExecutablePath + "\"";
            string args = "/c netsh advfirewall firewall delete rule name=\"" + FirewallRuleName + "\" >nul & " +
                          string.Format(rule, "TCP") + " && " + string.Format(rule, "UDP");
            try
            {
                using (Process p = Process.Start(new ProcessStartInfo("cmd.exe", args)
                       { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden }))
                {
                    p.WaitForExit(15000);
                    bool ok = p.HasExited && p.ExitCode == 0;
                    AppDialog.Show(this, ok
                            ? Lang.F("Windows Firewall now lets PCs on private networks reach the team on port {0}.", _team.Port)
                            : Lang.T("Windows Firewall did not accept the rule. Ask your IT administrator to allow Card Studio on this port."),
                        Text, MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { /* the user said No to the admin prompt */ }
            catch (Win32Exception ex) { AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        // ===================== Helpers =====================

        /// <summary>Checked again before every change: the administrator may have taken the permission away meanwhile.</summary>
        private bool Allowed() { return PermissionPrompt.Allow(this, Permission.Team); }

        private bool Ask(string question)
        {
            return AppDialog.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                       MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private static TableLayoutPanel Column()
        {
            var column = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10, 0, 10, 0) };
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            return column;
        }

        private static Label Head(string text)
        {
            return new Label { Text = text, AutoSize = true, Font = HeadFont, ForeColor = Theme.TextMain, Margin = new Padding(0, 0, 0, 6) };
        }

        private static Label Note(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, MaximumSize = new Size(ColumnText, 0), ForeColor = Theme.TextSoft, UseMnemonic = false,
                Margin = new Padding(0, 0, 0, 10)
            };
        }

        private static Label Caption(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 0, 0, 3) };
        }

        private static TextBox Field(int maxLength)
        {
            return new TextBox
            {
                Font = FieldFont, MaxLength = maxLength, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 0, 10)
            };
        }

        private static Label Value(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = Theme.TextMain, UseMnemonic = false, Margin = new Padding(0, 5, 0, 5),
                MaximumSize = new Size(600, 0)
            };
        }

        private static Label Soft(string text)
        {
            Label l = Value(text);
            l.ForeColor = Theme.TextSoft;
            l.Margin = new Padding(0, 0, 0, 5);
            return l;
        }

        private Label Title(string text)
        {
            return new Label
            {
                Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), ForeColor = Theme.TextMain, Margin = new Padding(0, 8, 0, 2)
            };
        }

        private static ListView List()
        {
            return new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.TextMain, ShowItemToolTips = true
            };
        }

        private static void SplitColumns(ListView list)
        {
            int left = list.ClientSize.Width - 4;
            for (int i = 0; i < list.Columns.Count - 1; i++) left -= list.Columns[i].Width;
            list.Columns[list.Columns.Count - 1].Width = Math.Max(120, left);
        }

        private static void AddRow(TableLayoutPanel table, string caption, Control value)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = caption, AutoSize = true, ForeColor = Theme.TextSoft, Margin = new Padding(0, 6, 8, 5) }, 0, table.RowCount);
            table.Controls.Add(value, 1, table.RowCount);
            table.RowCount++;
        }

        /// <param name="percent">Share of the height left; 0 = as high as it is.</param>
        private static void AddWide(TableLayoutPanel table, Control control, int percent)
        {
            table.RowStyles.Add(percent == 0 ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Percent, percent));
            table.Controls.Add(control, 0, table.RowCount);
            table.SetColumnSpan(control, 2);
            table.RowCount++;
        }
    }
}
