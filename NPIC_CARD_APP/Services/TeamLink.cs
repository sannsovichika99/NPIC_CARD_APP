using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace NPIC_CARD_APP.Services
{
    public enum TeamRole { None, Host, Member }

    public enum TeamLinkState
    {
        /// <summary>In no team.</summary>
        None,
        /// <summary>Member: connecting for the first time.</summary>
        Connecting,
        /// <summary>Host: waiting for the others. Member: the last sync worked.</summary>
        Online,
        /// <summary>Member: the host PC does not answer. It is tried again.</summary>
        Offline,
        /// <summary>Something the user must do: a file open in Excel, a new team code, the port in use…</summary>
        Problem
    }

    /// <summary>One line of the Team window's activity list.</summary>
    public sealed class TeamEvent
    {
        public DateTime At;
        public string Who, Text;
        public bool Problem;
    }

    /// <summary>
    /// The team of this PC (App › Team…): PCs of one network that share the print history, the student tags and the RFID cards.
    /// One PC, the host, keeps the team; the others join it with the team code and ask it for news every few seconds. Every PC
    /// keeps its own files and goes on working while the host is off; what was changed meanwhile is sent when it is back.
    /// <see cref="TeamProtocol"/> is how they talk, <see cref="TeamSync"/> what they exchange. The members can also download the
    /// student photos of the host (TeamLink.Photos.cs).
    /// <para>The team belongs to the data workspace in use. The events come from worker threads.</para>
    /// </summary>
    public sealed partial class TeamLink : IDisposable
    {
        public const string HostRole = "Host", MemberRole = "Member";
        private const int PageItems = 1000;
        private const int IoTimeoutMs = 20000, ConnectTimeoutMs = 4000;
        private const int MaxConnections = 16, MaxBadCodes = 10;
        /// <summary>A connection that takes longer is cut (a first sync of many thousand prints needs a few seconds).</summary>
        private static readonly TimeSpan MaxConnectionTime = TimeSpan.FromMinutes(3), Lockout = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5), RetryInterval = TimeSpan.FromSeconds(15);
        /// <summary>A PC that was not heard for this long is shown as offline.</summary>
        public static readonly TimeSpan OnlineTime = TimeSpan.FromSeconds(40);
        private static readonly TimeSpan MaxClockDifference = TimeSpan.FromMinutes(5);

        private static readonly List<WeakReference<TeamLink>> Running = new List<WeakReference<TeamLink>>();

        private readonly AppSettings _settings;
        private readonly string _computer;
        /// <summary>Held while the files and the state are compared or written: one sync at a time.</summary>
        private readonly object _syncLock = new object();
        /// <summary>Held for the fields below, and never while waiting for anything.</summary>
        private readonly object _lock = new object();
        private readonly List<TeamEvent> _events = new List<TeamEvent>();
        private readonly Dictionary<string, BadCodes> _bad = new Dictionary<string, BadCodes>();
        private List<TeamMember> _members = new List<TeamMember>();
        private TeamLinkState _state;
        private string _problem = "", _lastWarning = "";
        private DateTime? _lastSync;

        private LinkRun _session;   // null = stopped

        private sealed class BadCodes { public int Count; public DateTime Since; }

        /// <summary>One run between Start and Stop; a worker of an earlier run sees that it is over.</summary>
        private sealed class LinkRun
        {
            public TeamRole Role;
            public Guid TeamId;
            public TeamProtocol.Keys Keys;
            public TeamSync Sync;
            public TcpListener Listener;
            public UdpClient Udp;
            public int Connections;
            /// <summary>Member: the connection in use, closed by Stop so it does not wait for the network.</summary>
            public volatile TcpClient Client;
            public readonly AutoResetEvent Wake = new AutoResetEvent(false);
            public volatile bool Stopped;
        }

        /// <summary>Raised when the state, the members or the activity changed.</summary>
        public event Action Changed;
        /// <summary>Raised after changes of other PCs were written to the files of this PC.</summary>
        public event Action<TeamChanges> DataChanged;
        /// <summary>Raised when the host removed this PC from the team; the settings then have no team any more and must be saved.</summary>
        public event Action RemovedFromTeam;

        /// <param name="computer">Name of this PC in the team; null = the computer name.</param>
        public TeamLink(AppSettings settings, string computer = null)
        {
            _settings = settings;
            _computer = computer ?? Environment.MachineName;
        }

        // ===================== State for the windows =====================

        public TeamRole Role
        {
            get
            {
                Guid id;
                if (!Guid.TryParse(_settings.TeamId, out id)) return TeamRole.None;
                return _settings.TeamRole == HostRole ? TeamRole.Host : _settings.TeamRole == MemberRole ? TeamRole.Member : TeamRole.None;
            }
        }

        public TeamLinkState State { get { lock (_lock) return _state; } }
        /// <summary>What is wrong, for <see cref="TeamLinkState.Offline"/> and <see cref="TeamLinkState.Problem"/>.</summary>
        public string Problem { get { lock (_lock) return _problem; } }
        public DateTime? LastSync { get { lock (_lock) return _lastSync; } }
        public int Port { get { return _settings.TeamPort > 0 ? _settings.TeamPort : TeamProtocol.DefaultPort; } }

        /// <summary>The PCs of the team: the host first, then by name. The host itself is online while it runs.</summary>
        public List<TeamMember> Members()
        {
            lock (_lock)
            {
                DateTime now = DateTime.UtcNow;
                bool connected = _state == TeamLinkState.Online;
                return _members.Select(m => new TeamMember
                {
                    Id = m.Id, Computer = m.Computer, User = m.User, LastSeenUtc = m.LastSeenUtc, IsHost = m.IsHost,
                    Online = m.Id == _settings.TeamMemberId ? _session != null : connected && now - m.LastSeenUtc < OnlineTime
                }).OrderBy(m => m.IsHost ? 0 : 1).ThenBy(m => m.Computer, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
        }

        /// <summary>The latest activity lines, oldest first.</summary>
        public List<TeamEvent> RecentEvents() { lock (_lock) return _events.ToList(); }

        private void Log(string who, string text, bool problem = false)
        {
            lock (_lock)
            {
                _events.Add(new TeamEvent { At = DateTime.Now, Who = who, Text = text, Problem = problem });
                if (_events.Count > 200) _events.RemoveAt(0);
            }
            Raise(Changed);
        }

        private void SetState(TeamLinkState state, string problem = "")
        {
            lock (_lock)
            {
                if (_state == state && _problem == problem) return;
                _state = state;
                _problem = problem;
            }
            if (problem.Length > 0) Log("", problem, true);
            else Raise(Changed);
        }

        private static void Raise(Action handler) { if (handler != null) handler(); }

        private static string UserName()
        {
            UserAccount me = Session.Current;
            return me == null ? Environment.UserName : me.Name;
        }

        // ===================== Start / stop =====================

        /// <summary>Starts sharing when this PC is in a team. Never throws: a problem is in <see cref="Problem"/>.</summary>
        public void Start()
        {
            Stop();
            TeamRole role = Role;
            if (role == TeamRole.None) { SetState(TeamLinkState.None); return; }
            string code = _settings.TeamCode;
            if (string.IsNullOrEmpty(code))   // settings of another Windows user or PC: the code is encrypted for that one
            {
                SetState(TeamLinkState.Problem, Lang.T("The team code cannot be read on this PC. Leave the team, then join it again."));
                return;
            }

            var session = new LinkRun { Role = role, TeamId = Guid.Parse(_settings.TeamId) };
            lock (_lock)
            {
                _session = session;
                _state = role == TeamRole.Host ? TeamLinkState.Online : TeamLinkState.Connecting;
                _problem = "";
                _bad.Clear();
                _members = new List<TeamMember>();
            }
            lock (Running) Running.Add(new WeakReference<TeamLink>(this));
            if (role == TeamRole.Host)
            {
                try
                {
                    session.Listener = new TcpListener(IPAddress.Any, Port);
                    session.Listener.Server.ExclusiveAddressUse = true;
                    session.Listener.Start(32);
                }
                catch (SocketException ex)
                {
                    Stop();
                    SetState(TeamLinkState.Problem, Lang.F("The team could not start on port {0}: {1}", Port, ex.Message));
                    return;
                }
                StartAnswering(session);
            }
            Raise(Changed);
            Task.Factory.StartNew(() => Run(session, code), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        /// <summary>Stops sharing (this PC stays in its team). Waits a moment for a sync that is writing files.</summary>
        public void Stop()
        {
            LinkRun session;
            lock (_lock)
            {
                session = _session;
                _session = null;
            }
            if (session == null) return;
            session.Stopped = true;
            session.Wake.Set();
            if (session.Listener != null) try { session.Listener.Stop(); } catch (SocketException) { }
            if (session.Udp != null) session.Udp.Close();
            TcpClient client = session.Client;
            if (client != null) client.Close();
            if (Monitor.TryEnter(_syncLock, 10000)) Monitor.Exit(_syncLock);
        }

        public void Dispose() { Stop(); }

        /// <summary>
        /// A backup is about to be restored over the files: stops sharing and forgets what the team knows, so the older files are
        /// not taken for changes made here. After the restart this PC gets what the team has since then.
        /// </summary>
        internal static void StopForRestore()
        {
            List<TeamLink> links;
            lock (Running)
            {
                links = Running.Select(w => { TeamLink l; return w.TryGetTarget(out l) ? l : null; }).Where(l => l != null).Distinct().ToList();
                Running.Clear();
            }
            foreach (TeamLink link in links) link.Stop();
            TeamState.Delete();
        }

        /// <summary>Syncs now instead of at the next turn.</summary>
        public void SyncNow()
        {
            LinkRun session;
            lock (_lock) session = _session;
            if (session != null) session.Wake.Set();
        }

        private void Run(LinkRun session, string code)
        {
            try
            {
                session.Keys = new TeamProtocol.Keys(code, session.TeamId);
                lock (_syncLock)
                {
                    if (session.Stopped) return;
                    session.Sync = new TeamSync(session.TeamId, session.Role == TeamRole.Host, _computer, () => RfidCardWriter.FilePath(_settings));
                    if (session.Role == TeamRole.Host) SeeMyself(session);
                }
                if (session.Role == TeamRole.Host)
                {
                    TcpListener listener = session.Listener;
                    Task.Factory.StartNew(() => AcceptLoop(session, listener), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                }
            }
            catch (Exception ex)
            {
                SetState(TeamLinkState.Problem, FirstLine(ex));
                return;
            }

            while (!session.Stopped)
            {
                TimeSpan wait = Interval;
                try
                {
                    if (session.Role == TeamRole.Host)
                    {
                        // The members' requests do the work; this only keeps the list of what changed here up to date and says so
                        // when a file cannot be read.
                        lock (_syncLock) if (!session.Stopped) session.Sync.Scan();
                    }
                    else SyncWithHost(session);
                    if (session.Stopped) return;
                    lock (_lock) _lastSync = DateTime.Now;
                    SetState(TeamLinkState.Online);
                }
                catch (TeamException ex)
                {
                    if (session.Stopped) return;
                    if (ex.Code == TeamException.Removed) { LeaveRemoved(session, ex.Message); return; }
                    SetState(ex.Code == TeamException.Unreachable ? TeamLinkState.Offline : TeamLinkState.Problem, ex.Message);
                    if (ex.Code == TeamException.WrongCode || ex.Code == TeamException.OldVersion) return;   // trying again cannot help
                    wait = RetryInterval;
                }
                catch (Exception ex)   // a file open in Excel, the network drive of the RFID file gone…: tried again
                {
                    if (session.Stopped) return;
                    bool network = ex is SocketException || ex is EndOfStreamException || ex.InnerException is SocketException;
                    SetState(network ? TeamLinkState.Offline : TeamLinkState.Problem,
                        network ? Lang.F("The connection to {0} was lost.", _settings.TeamHostName) : FirstLine(ex));
                    wait = RetryInterval;
                }
                session.Wake.WaitOne(wait);
            }
        }

        private static string FirstLine(Exception ex) { return ex.Message.Split('\n')[0].Trim(); }

        // ===================== Create, join, leave =====================

        /// <summary>Makes a new team with this PC as its host and starts it. The caller saves the settings.</summary>
        public void Create(string teamName)
        {
            Stop();
            TeamState.Delete();
            _settings.ClearTeam();
            _settings.TeamId = Guid.NewGuid().ToString("N");
            _settings.TeamMemberId = Guid.NewGuid().ToString("N");
            _settings.TeamName = teamName.Trim();
            _settings.TeamHostName = _computer;
            _settings.TeamPort = TeamProtocol.DefaultPort;
            _settings.TeamCode = TeamProtocol.NewCode();
            _settings.TeamRole = HostRole;
            ForgetEvents();
            Start();
        }

        /// <summary>
        /// Joins the team at <paramref name="address"/> and starts sharing. Checks the code with the host first and throws
        /// <see cref="TeamException"/> with nothing changed when it does not let this PC in. Call it on a worker thread; the
        /// caller saves the settings.
        /// </summary>
        public void Join(string address, int port, string code)
        {
            code = TeamProtocol.NormalizeCode(code);
            if (code == null) throw new TeamException(TeamException.WrongCode, Lang.T("A team code has 10 letters and digits, like K7QMP-4XWRT."));
            string memberId = Guid.NewGuid().ToString("N");
            Guid teamId;
            Dictionary<string, object> welcome;
            using (TcpClient tcp = Connect(address, port))
            {
                TeamProtocol.Channel channel = TeamProtocol.Channel.Answer(tcp.GetStream());
                teamId = channel.TeamId;
                channel.Keys = new TeamProtocol.Keys(code, teamId);
                welcome = Greet(channel, memberId, true);
            }

            Stop();
            TeamState.Delete();
            _settings.ClearTeam();
            _settings.TeamId = teamId.ToString("N");
            _settings.TeamMemberId = memberId;
            _settings.TeamName = TeamProtocol.Str(welcome, "team") ?? "";
            _settings.TeamHostName = TeamProtocol.Str(welcome, "pc") ?? "";
            _settings.TeamHostAddress = address;
            _settings.TeamPort = port;
            _settings.TeamCode = code;
            _settings.TeamRole = MemberRole;
            ForgetEvents();
            Start();
        }

        /// <summary>Leaves the team (the host: ends it). The data on this PC stays. The caller saves the settings.</summary>
        public void Leave()
        {
            Stop();
            _settings.ClearTeam();
            try { TeamState.Delete(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }   // another team ignores it
            lock (_lock)
            {
                _members = new List<TeamMember>();
                _lastSync = null;
            }
            ForgetEvents();
            SetState(TeamLinkState.None);
        }

        private void LeaveRemoved(LinkRun session, string message)
        {
            lock (_lock)
            {
                if (_session != session) return;   // stopped or joined another team meanwhile
                _session = null;
                session.Stopped = true;
                _members = new List<TeamMember>();
                _lastSync = null;
            }
            _settings.ClearTeam();
            SetState(TeamLinkState.None);
            Log("", message, true);
            Raise(RemovedFromTeam);
        }

        /// <summary>Host: a new team code. Every other PC must join again with it. The caller saves the settings.</summary>
        public void NewCode()
        {
            if (Role != TeamRole.Host) return;
            Stop();
            _settings.TeamCode = TeamProtocol.NewCode();
            Start();
            Log("", Lang.T("New team code: the other PCs must join again with it"));
        }

        /// <summary>Host: takes a PC out of the team. It keeps its data, and can join again as long as it has the code.</summary>
        public void Remove(string memberId)
        {
            LinkRun session;
            lock (_lock) session = _session;
            if (session == null || session.Role != TeamRole.Host || memberId == _settings.TeamMemberId) return;
            string computer = "";
            lock (_syncLock)
            {
                if (session.Sync == null) return;
                TeamMember m;
                if (session.Sync.State.Members.TryGetValue(memberId, out m)) computer = m.Computer;
                session.Sync.State.Members.Remove(memberId);
                session.Sync.State.Removed.Add(memberId);
                session.Sync.State.Save();
                lock (_lock) _members = session.Sync.State.Members.Values.ToList();
            }
            Log(computer, Lang.T("Removed from the team"));
        }

        private void ForgetEvents() { lock (_lock) { _events.Clear(); _lastWarning = ""; } }

        // ===================== Member =====================

        private static TcpClient Connect(string address, int port)
        {
            var tcp = new TcpClient(AddressFamily.InterNetwork);
            try
            {
                Task connect = tcp.ConnectAsync(address, port);
                if (!connect.Wait(ConnectTimeoutMs))
                {
                    connect.ContinueWith(t => { var seen = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    throw new SocketException((int)SocketError.TimedOut);
                }
                tcp.ReceiveTimeout = tcp.SendTimeout = IoTimeoutMs;
                tcp.NoDelay = true;
                return tcp;
            }
            catch (Exception ex) when (ex is AggregateException || ex is SocketException || ex is ArgumentException)
            {
                tcp.Close();
                throw new TeamException(TeamException.Unreachable, Lang.F("The host PC does not answer at {0}. Check that Card Studio is open there " +
                    "and that Windows Firewall allows it.", address + ":" + port), ex);
            }
        }

        /// <summary>Connects to the host where it was last time, or wherever the team answers now (its address may have changed).</summary>
        private TcpClient ConnectToHost(LinkRun session)
        {
            try { return Connect(_settings.TeamHostAddress, Port); }
            catch (TeamException)
            {
                TeamFound host = TeamProtocol.Discover(Port, 1500, session.TeamId).FirstOrDefault();
                if (host == null || session.Stopped || (host.Address == _settings.TeamHostAddress && host.Port == Port)) throw;
                TcpClient tcp = Connect(host.Address, host.Port);
                _settings.TeamHostAddress = host.Address;   // saved with the settings when Card Studio closes
                return tcp;
            }
        }

        /// <summary>Hello and welcome. Throws <see cref="TeamException"/> when the host does not let this PC in.</summary>
        private Dictionary<string, object> Greet(TeamProtocol.Channel channel, string memberId, bool joining)
        {
            channel.Send(new Dictionary<string, object>
            {
                { "v", TeamProtocol.Version }, { "id", memberId }, { "pc", _computer }, { "user", UserName() }, { "join", joining }
            });
            Dictionary<string, object> welcome = channel.Receive(TeamProtocol.MaxFrameBytes);
            if (welcome == null) throw new EndOfStreamException();
            string refused = TeamProtocol.Str(welcome, "refused");
            if (refused == TeamException.Removed)
                throw new TeamException(refused, Lang.F("{0} removed this PC from the team.", TeamProtocol.Str(welcome, "pc")));
            if (refused != null)
                throw new TeamException(TeamException.OldVersion, Lang.T("The PCs of the team have different versions of Card Studio. Update all of them."));
            return welcome;
        }

        /// <summary>Hello and welcome with the host of this PC's team, on a new connection.</summary>
        private TeamProtocol.Channel GreetHost(LinkRun session, TcpClient tcp, out Dictionary<string, object> welcome)
        {
            TeamProtocol.Channel channel = TeamProtocol.Channel.Answer(tcp.GetStream());
            if (channel.TeamId != session.TeamId)
                throw new TeamException(TeamException.OtherTeam, Lang.F("{0} is the host of another team now. Leave this team, then join the new one.",
                    _settings.TeamHostName));
            channel.Keys = session.Keys;
            try { welcome = Greet(channel, _settings.TeamMemberId, false); }
            catch (TeamException ex) when (ex.Code == TeamException.WrongCode)
            {
                throw new TeamException(ex.Code, Lang.T("The host changed the team code. Leave the team, then join it again with the new code."));
            }
            return channel;
        }

        private void SyncWithHost(LinkRun session)
        {
            using (TcpClient tcp = ConnectToHost(session))
            {
                session.Client = tcp;
                if (session.Stopped) return;
                Dictionary<string, object> welcome;
                TeamProtocol.Channel channel = GreetHost(session, tcp, out welcome);
                WarnAboutClock(TeamProtocol.Str(welcome, "time"));

                var total = new TeamChanges();
                try
                {
                    lock (_syncLock)
                    {
                        if (session.Stopped) return;
                        TeamSync sync = session.Sync;
                        sync.Scan();
                        sync.StartWith(TeamProtocol.Str(welcome, "epoch"));
                        while (!session.Stopped)
                        {
                            List<TeamItem> sent = sync.ToSend(PageItems);
                            channel.Send(new Dictionary<string, object> { { "since", sync.State.Seq }, { "items", TeamSync.ToJson(sent) } });
                            Dictionary<string, object> reply = channel.Receive(TeamProtocol.MaxFrameBytes);
                            if (reply == null) throw new EndOfStreamException();
                            string error = TeamProtocol.Str(reply, "error");
                            if (error != null) throw new TeamException(TeamException.Other, Lang.F("{0} could not save the changes: {1}", _settings.TeamHostName, error));
                            TeamChanges changes = sync.TakeReply(sent, TeamSync.FromJson(TeamProtocol.List(reply, "items")), TeamProtocol.Num(reply, "seq"));
                            total.Prints += changes.Prints;
                            total.Cards += changes.Cards;
                            total.Tags += changes.Tags;
                            ShowMembers(TeamProtocol.List(reply, "members"));
                            if (!TeamProtocol.Flag(reply, "more") && sent.Count < PageItems) break;
                        }
                    }
                }
                finally { Announce(_settings.TeamHostName, total); }   // also what was written before a problem
            }
        }

        private void ShowMembers(IEnumerable<Dictionary<string, object>> list)
        {
            DateTime now = DateTime.UtcNow;
            List<TeamMember> members = list.Select(o => new TeamMember
            {
                Id = TeamProtocol.Str(o, "id"), Computer = TeamProtocol.Str(o, "pc") ?? "", User = TeamProtocol.Str(o, "user") ?? "",
                IsHost = TeamProtocol.Flag(o, "host"),
                LastSeenUtc = now.AddSeconds(-Math.Max(0, Math.Min(TeamProtocol.Num(o, "ago"), int.MaxValue)))   // the clocks may differ
            }).ToList();
            lock (_lock) _members = members;
            Raise(Changed);
        }

        /// <summary>Which change is the newest is decided by the clocks of the PCs.</summary>
        private void WarnAboutClock(string hostTime)
        {
            DateTime at;
            if (!DateTime.TryParseExact(hostTime, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) return;
            string warning = (DateTime.Now - at).Duration() < MaxClockDifference ? ""
                : Lang.F("The clock of this PC differs from the clock of {0} by more than 5 minutes. Set the date and time on both PCs.", _settings.TeamHostName);
            WarnOnce("", warning);
        }

        /// <summary>Logs a warning that comes back with every sync only when it is another one ("" = all is well again).</summary>
        private void WarnOnce(string who, string warning)
        {
            lock (_lock)
            {
                if (_lastWarning == warning) return;
                _lastWarning = warning;
            }
            if (warning.Length > 0) Log(who, warning, true);
        }

        private void Announce(string from, TeamChanges changes)
        {
            if (!changes.Any) return;
            Log(from, changes.Describe());
            Action<TeamChanges> handler = DataChanged;
            if (handler != null) handler(changes);
        }

        // ===================== Host =====================

        /// <summary>Answers PCs that look for teams (UDP). Without it a PC can still join by address.</summary>
        private void StartAnswering(LinkRun session)
        {
            UdpClient udp;
            try
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.ExclusiveAddressUse = true;
                try { udp.Client.IOControl(-1744830452, new byte[4], null); } catch (SocketException) { }   // SIO_UDP_CONNRESET off
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
            }
            catch (SocketException) { return; }
            session.Udp = udp;
            byte[] answer = TeamProtocol.FoundPacket(session.TeamId, _settings.TeamName, _computer, Port);
            Task.Run(async () =>
            {
                while (!session.Stopped)
                {
                    try
                    {
                        UdpReceiveResult packet = await udp.ReceiveAsync().ConfigureAwait(false);
                        if (TeamProtocol.IsQuestion(packet.Buffer)) await udp.SendAsync(answer, answer.Length, packet.RemoteEndPoint).ConfigureAwait(false);
                    }
                    catch (ObjectDisposedException) { return; }
                    catch (SocketException) { }
                }
            });
        }

        private void AcceptLoop(LinkRun session, TcpListener listener)
        {
            while (!session.Stopped)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (Exception ex) when (ex is SocketException || ex is InvalidOperationException || ex is ObjectDisposedException)
                {
                    if (session.Stopped) return;
                    Thread.Sleep(200);
                    continue;
                }
                if (Interlocked.Increment(ref session.Connections) > MaxConnections)
                {
                    Interlocked.Decrement(ref session.Connections);
                    client.Close();   // too busy: that PC tries again
                    continue;
                }
                Task.Factory.StartNew(() =>
                {
                    using (new Timer(_ => client.Close(), null, MaxConnectionTime, Timeout.InfiniteTimeSpan))
                    {
                        try { Serve(session, client); }
                        catch (Exception) { /* a broken connection never stops the team; that PC tries again */ }
                        finally
                        {
                            client.Close();
                            Interlocked.Decrement(ref session.Connections);
                        }
                    }
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
        }

        private void Serve(LinkRun session, TcpClient client)
        {
            string address = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
            if (IsLockedOut(address)) return;
            client.ReceiveTimeout = client.SendTimeout = IoTimeoutMs;
            client.NoDelay = true;
            TeamProtocol.Channel channel = TeamProtocol.Channel.Greet(client.GetStream(), session.TeamId, session.Keys);

            Dictionary<string, object> hello;
            try { hello = channel.Receive(TeamProtocol.MaxHelloBytes); }
            catch (TeamException)
            {
                CountBadCode(address);
                channel.Refuse(TeamException.WrongCode);
                return;
            }
            if (hello == null) return;   // only looked whether a team is here

            string id = TeamProtocol.Str(hello, "id");
            Guid guid;
            if (!Guid.TryParseExact(id, "N", out guid)) return;
            string computer = AdminProtocol.Clip(TeamProtocol.Str(hello, "pc") ?? "", 60);
            string refused = TeamProtocol.Num(hello, "v") != TeamProtocol.Version ? TeamException.OldVersion : null;
            bool isNew = false;
            string epoch = "";
            if (refused == null)
                lock (_syncLock)
                {
                    if (session.Stopped) return;
                    TeamState state = session.Sync.State;
                    if (TeamProtocol.Flag(hello, "join")) state.Removed.Remove(id);
                    if (state.Removed.Contains(id)) refused = TeamException.Removed;
                    else
                    {
                        session.Sync.Scan();   // before the epoch is told: it may start a new one
                        epoch = state.Epoch;
                        TeamMember m;
                        isNew = !state.Members.TryGetValue(id, out m);
                        if (isNew)
                        {
                            // A PC that left and joins again has a new id: its old line goes.
                            foreach (TeamMember old in state.Members.Values.Where(x => !x.IsHost &&
                                         string.Equals(x.Computer, computer, StringComparison.OrdinalIgnoreCase)).ToList())
                                state.Members.Remove(old.Id);
                            state.Members[id] = m = new TeamMember { Id = id };
                        }
                        m.Computer = computer;
                        m.User = AdminProtocol.Clip(TeamProtocol.Str(hello, "user") ?? "", 60);
                        m.LastSeenUtc = DateTime.UtcNow;
                        if (isNew) state.Save();
                        lock (_lock) _members = state.Members.Values.ToList();
                    }
                }
            channel.Send(new Dictionary<string, object>
            {
                { "refused", refused }, { "team", _settings.TeamName }, { "pc", _computer }, { "epoch", epoch },
                { "time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }
            });
            if (refused != null) return;
            if (isNew) Log(computer, Lang.T("Joined the team"));
            else Raise(Changed);

            var total = new TeamChanges();
            try
            {
                Dictionary<string, object> request;
                while (!session.Stopped && (request = channel.Receive(TeamProtocol.MaxFrameBytes)) != null)
                {
                    if (AsksForPhotos(request))   // TeamLink.Photos.cs
                    {
                        channel.Send(AnswerPhotos(request));
                        continue;
                    }
                    var reply = new Dictionary<string, object>();
                    lock (_syncLock)
                    {
                        if (session.Stopped) return;
                        try
                        {
                            session.Sync.Scan();
                            if (session.Sync.State.Epoch != epoch) return;   // started again meanwhile: the member connects again
                            var refusedItems = new List<TeamItem>();
                            TeamChanges changes = session.Sync.TakeIn(TeamSync.FromJson(TeamProtocol.List(request, "items")), refusedItems,
                                warning => Log(computer, warning, true));
                            total.Prints += changes.Prints;
                            total.Cards += changes.Cards;
                            total.Tags += changes.Tags;
                            long last;
                            bool more;
                            List<TeamItem> news = session.Sync.After(TeamProtocol.Num(request, "since"), PageItems, out last, out more);
                            reply["items"] = TeamSync.ToJson(refusedItems.Concat(news));
                            reply["seq"] = last;
                            reply["more"] = more;
                            reply["members"] = session.Sync.State.Members.Values.Select(m => new Dictionary<string, object>
                            {
                                { "id", m.Id }, { "pc", m.Computer }, { "user", m.User }, { "host", m.IsHost },
                                { "ago", m.IsHost ? 0 : (long)(DateTime.UtcNow - m.LastSeenUtc).TotalSeconds }
                            }).ToList();
                        }
                        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException ||
                                                   ex is InvalidDataException)
                        {
                            reply["error"] = FirstLine(ex);   // a file open in Excel on this PC
                            WarnOnce(computer, Lang.F("The changes could not be saved: {0}", FirstLine(ex)));
                        }
                    }
                    channel.Send(reply);
                    if (reply.ContainsKey("error")) return;
                    lock (_lock) _lastSync = DateTime.Now;
                }
            }
            finally { Announce(computer, total); }
        }

        private void SeeMyself(LinkRun session)
        {
            Dictionary<string, TeamMember> members = session.Sync.State.Members;
            members[_settings.TeamMemberId] = new TeamMember
            {
                Id = _settings.TeamMemberId, Computer = _computer, User = UserName(), LastSeenUtc = DateTime.UtcNow, IsHost = true
            };
            lock (_lock) _members = members.Values.ToList();
            Raise(Changed);
        }

        private bool IsLockedOut(string address)
        {
            lock (_lock)
            {
                BadCodes bad;
                if (!_bad.TryGetValue(address, out bad)) return false;
                if (DateTime.UtcNow - bad.Since > Lockout) { _bad.Remove(address); return false; }
                return bad.Count >= MaxBadCodes;
            }
        }

        private void CountBadCode(string address)
        {
            int count;
            lock (_lock)
            {
                BadCodes bad;
                if (!_bad.TryGetValue(address, out bad)) _bad[address] = bad = new BadCodes { Since = DateTime.UtcNow };
                count = ++bad.Count;
            }
            if (count == 1) Log(address, Lang.T("Refused: wrong team code"), true);
            else if (count == MaxBadCodes) Log(address, Lang.T("Refused for 1 minute: too many wrong team codes"), true);
        }
    }
}
