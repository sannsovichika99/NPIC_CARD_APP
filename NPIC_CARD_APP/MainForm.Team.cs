using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Main window ↔ the team of this PC (App › Team…, <see cref="TeamLink"/>). The team syncs for the whole session, whoever is
    /// signed in; its events arrive on worker threads and only ask the window to read the changed files again.
    /// </summary>
    public partial class MainForm
    {
        private TeamLink _team;
        private Timer _teamTimer;   // a PC that went quiet

        private void StartTeam()
        {
            _team = new TeamLink(_settings);
            _team.Changed += () => OnTeam(UpdateTeamLabel);
            _team.DataChanged += changes => OnTeam(() => ShowTeamChanges(changes));
            _team.RemovedFromTeam += () => OnTeam(() =>
            {
                SaveSettings(false);
                SetStatus(Lang.T("This PC was removed from the team. It keeps the data it has."));
            });
            _teamTimer = new Timer { Interval = 10000 };
            _teamTimer.Tick += (s, e) => UpdateTeamLabel();
            _teamTimer.Start();
            _team.Start();
        }

        private void StopTeam()
        {
            if (_teamTimer != null) _teamTimer.Dispose();
            _teamTimer = null;
            if (_team != null) _team.Dispose();
        }

        /// <summary>Never waits for the window: the team may hold its lock, which closing the window waits for.</summary>
        private void OnTeam(Action work)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => { if (!IsDisposed) work(); })); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        private void ShowTeam()
        {
            if (!Allow(Permission.Team)) return;   // MainForm.Roles.cs
            if (_team == null) return;
            using (var form = new TeamForm(_team, _settings, () => SaveSettings(false)))
                form.ShowDialog(this);
            UpdateTeamLabel();
        }

        /// <summary>Prints, tags or RFID cards of other PCs were written to the files here: shows them.</summary>
        private void ShowTeamChanges(TeamChanges changes)
        {
            UpdatePrintedStat();      // print history, student tags, RFID panel, Student card
            _dataFilter.Refresh();    // Printed and HasRfid of the SQL data filter, for the next list loaded
            if (DashboardShown && changes.Prints > 0) _dashView.ShowStudents(_students);   // it follows saved RFID cards itself
        }

        /// <summary>"● Team: 3 PCs online" at the right of the status bar; hidden in no team.</summary>
        private void UpdateTeamLabel()
        {
            if (IsDisposed || _lblTeam == null || _team == null) return;
            bool inTeam = _team.Role != TeamRole.None;
            _lblTeam.Visible = inTeam;
            if (!inTeam) return;
            TeamLinkState state = _team.State;
            List<TeamMember> online = _team.Members().Where(m => m.Online).ToList();
            _lblTeam.ForeColor = state == TeamLinkState.Online ? Success : state == TeamLinkState.Connecting ? TextMuted : Warning;
            _lblTeam.Text = "● " + (state == TeamLinkState.Online ? Lang.F("Team: {0} PC(s) online", online.Count)
                                    : state == TeamLinkState.Connecting ? Lang.T("Team: connecting…")
                                    : state == TeamLinkState.Offline ? Lang.T("Team: host offline") : Lang.T("Team: not syncing"));
            string tip = state == TeamLinkState.Online ? string.Join(Environment.NewLine, online.Select(m => m.Computer + "  ·  " + m.User)) : _team.Problem;
            _tip.SetTip(_lblTeam, _settings.TeamName + Environment.NewLine + tip + Environment.NewLine + Lang.T("Click to open the Team window"));
        }

        /// <summary>
        /// Before a print: warns when another PC of the team has already printed this side of a selected student's card. True =
        /// print. In no team, or when the history cannot be read, it does not ask.
        /// </summary>
        private bool ConfirmNotPrintedByTeam(IList<Student> students, string side)
        {
            if (_team == null || _team.Role == TeamRole.None) return true;
            var ids = new HashSet<string>(students.Select(s => (s.StudentId ?? "").Trim()).Where(id => id.Length > 0), StringComparer.OrdinalIgnoreCase);
            List<PrintRecord> printed;
            try
            {
                printed = PrintHistory.Load()
                    .Where(r => ids.Contains((r.StudentId ?? "").Trim()) && string.Equals(r.Side, side, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(r => r.StudentId.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.OrderByDescending(r => r.PrintedAt).First())   // printed again here since then = known here
                    .Where(r => !string.Equals(r.Computer, Environment.MachineName, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            catch (Exception) { return true; }
            if (printed.Count == 0) return true;

            const int shown = 8;
            string text = Lang.T("Another PC of the team has already printed this side:") + "\n\n" +
                          string.Join("\n", printed.Take(shown).Select(r => "• " + r.StudentId + "  " + r.NameEn + "  ·  " + r.Computer + "  ·  " +
                                                                           AppDate.FormatWithTime(r.PrintedAt))) +
                          (printed.Count > shown ? "\n" + Lang.F("and {0} more", printed.Count - shown) : "") + "\n\n" + Lang.T("Print anyway?");
            return AppDialog.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }
}
