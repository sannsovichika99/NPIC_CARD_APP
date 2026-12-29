using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>A team found on the network by <see cref="TeamProtocol.Discover"/>.</summary>
    public sealed class TeamFound
    {
        public string TeamId, TeamName, Computer, Address;
        public int Port;
    }

    /// <summary>A refusal of the other PC, or something wrong with the connection, with a message for the user.</summary>
    public sealed class TeamException : Exception
    {
        public const string WrongCode = "code", Removed = "removed", OldVersion = "version", OtherTeam = "team", Unreachable = "unreachable",
            Other = "error";

        /// <summary>One of the constants above.</summary>
        public string Code { get; private set; }

        public TeamException(string code, string message, Exception inner = null) : base(message, inner) { Code = code; }
    }

    /// <summary>
    /// What the PCs of a team say to each other (<see cref="TeamLink"/>), over TCP on the local network:
    /// <list type="number">
    /// <item><description>host → member: "CSTEAM1\n", the team id (16 bytes), a random challenge (16 bytes);</description></item>
    /// <item><description>member → host: hello; host → member: welcome or refusal;</description></item>
    /// <item><description>member → host: its changes; host → member: the changes of the others; again until both have everything. Or a member asks for
    /// photos of the host instead (TeamLink.Photos.cs).</description></item>
    /// </list>
    /// Every message is a frame: a type byte ('D' = sealed message, 'E' = refused, not sealed), the length (4 bytes), the content.
    /// Messages are JSON, encrypted (AES-256-CBC) and signed (HMAC-SHA256) with keys made from the team code, so without the code
    /// nobody can read student data on the network, pretend to be the host, or send changes. The challenge and a message number
    /// are signed too: a recorded message is worth nothing later.
    /// <para>A PC that wants to join asks "CSTEAM1?" by UDP broadcast; hosts answer with the team name, computer and port.</para>
    /// </summary>
    public static class TeamProtocol
    {
        public const int DefaultPort = 8767;
        /// <summary>Raised when an older Card Studio could not follow any more.</summary>
        public const int Version = 1;

        private const string Magic = "CSTEAM1\n", Question = "CSTEAM1?";
        private const int KeyIterations = 200000;
        private const int IvBytes = 16, MacBytes = 32;
        /// <summary>The first message comes from someone who has not shown the team code yet.</summary>
        public const int MaxHelloBytes = 64 * 1024;
        public const int MaxFrameBytes = 32 * 1024 * 1024;

        // ===================== Team code =====================

        /// <summary>No 0/O, 1/I/L: the code is read aloud and typed.</summary>
        private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        private const int CodeLength = 10;

        /// <summary>A new random team code, e.g. "K7QMP-4XWRT" (≈ 50 bits, made slow to guess by <see cref="KeyIterations"/>).</summary>
        public static string NewCode()
        {
            var sb = new StringBuilder();
            var one = new byte[1];
            using (var rng = RandomNumberGenerator.Create())
                while (sb.Length < CodeLength)
                {
                    rng.GetBytes(one);
                    if (one[0] < 256 / Alphabet.Length * Alphabet.Length) sb.Append(Alphabet[one[0] % Alphabet.Length]);
                }
            return sb.Insert(CodeLength / 2, '-').ToString();
        }

        /// <summary>A typed code → "K7QMP-4XWRT" (spaces, dashes and small letters allowed), or null when it cannot be one.</summary>
        public static string NormalizeCode(string text)
        {
            string s = new string((text ?? "").ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
            return s.Length == CodeLength && s.All(c => Alphabet.IndexOf(c) >= 0) ? s.Insert(CodeLength / 2, "-") : null;
        }

        // ===================== Sealed messages =====================

        /// <summary>The encryption and signing keys of a team, made from its code. Slow on purpose: keep the object.</summary>
        public sealed class Keys
        {
            internal readonly byte[] Encrypt = new byte[32], Sign = new byte[32];

            public Keys(string code, Guid teamId)
            {
                using (var kdf = new Rfc2898DeriveBytes(Encoding.ASCII.GetBytes(code), teamId.ToByteArray(), KeyIterations, HashAlgorithmName.SHA256))
                {
                    byte[] all = kdf.GetBytes(64);
                    Buffer.BlockCopy(all, 0, Encrypt, 0, 32);
                    Buffer.BlockCopy(all, 32, Sign, 0, 32);
                }
            }
        }

        /// <summary>IV, encrypted text, signature over <paramref name="context"/>, IV and encrypted text.</summary>
        public static byte[] Seal(Keys keys, byte[] plain, string context)
        {
            using (Aes aes = Aes.Create())
            {
                aes.Key = keys.Encrypt;
                aes.GenerateIV();
                byte[] cipher;
                using (ICryptoTransform t = aes.CreateEncryptor()) cipher = t.TransformFinalBlock(plain, 0, plain.Length);
                var sealedBytes = new byte[IvBytes + cipher.Length + MacBytes];
                Buffer.BlockCopy(aes.IV, 0, sealedBytes, 0, IvBytes);
                Buffer.BlockCopy(cipher, 0, sealedBytes, IvBytes, cipher.Length);
                byte[] mac = Mac(keys, context, sealedBytes, IvBytes + cipher.Length);
                Buffer.BlockCopy(mac, 0, sealedBytes, IvBytes + cipher.Length, MacBytes);
                return sealedBytes;
            }
        }

        /// <summary>The text of <see cref="Seal"/>, or null when it was not sealed with these keys for this <paramref name="context"/>.</summary>
        public static byte[] Open(Keys keys, byte[] data, string context)
        {
            int cipherLength = data.Length - IvBytes - MacBytes;
            if (cipherLength <= 0 || cipherLength % 16 != 0) return null;
            byte[] mac = Mac(keys, context, data, IvBytes + cipherLength);
            int difference = 0;   // compared in constant time
            for (int i = 0; i < MacBytes; i++) difference |= mac[i] ^ data[IvBytes + cipherLength + i];
            if (difference != 0) return null;
            using (Aes aes = Aes.Create())
            {
                aes.Key = keys.Encrypt;
                aes.IV = data.Take(IvBytes).ToArray();
                using (ICryptoTransform t = aes.CreateDecryptor()) return t.TransformFinalBlock(data, IvBytes, cipherLength);
            }
        }

        private static byte[] Mac(Keys keys, string context, byte[] data, int count)
        {
            byte[] ctx = Encoding.UTF8.GetBytes(context);
            using (var h = new HMACSHA256(keys.Sign))
            {
                byte[] length = BitConverter.GetBytes(ctx.Length);
                h.TransformBlock(length, 0, length.Length, null, 0);
                h.TransformBlock(ctx, 0, ctx.Length, null, 0);
                h.TransformFinalBlock(data, 0, count);
                return h.Hash;
            }
        }

        // ===================== Connection =====================

        /// <summary>One TCP connection between a member and the host, after the greeting.</summary>
        internal sealed class Channel
        {
            private readonly Stream _stream;
            private readonly bool _host;
            private readonly string _challenge;
            private int _sent, _received;

            public Guid TeamId { get; private set; }
            public Keys Keys { get; set; }

            private Channel(Stream stream, bool host, Guid teamId, byte[] challenge)
            {
                _stream = stream;
                _host = host;
                TeamId = teamId;
                _challenge = Convert.ToBase64String(challenge);
            }

            /// <summary>Host side: sends the greeting.</summary>
            public static Channel Greet(Stream stream, Guid teamId, Keys keys)
            {
                var challenge = new byte[16];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(challenge);
                byte[] hello = Encoding.ASCII.GetBytes(Magic).Concat(teamId.ToByteArray()).Concat(challenge).ToArray();
                stream.Write(hello, 0, hello.Length);
                return new Channel(stream, true, teamId, challenge) { Keys = keys };
            }

            /// <summary>Member side: reads the greeting. Set <see cref="Keys"/> before the first message.</summary>
            public static Channel Answer(Stream stream)
            {
                byte[] magic = ReadExact(stream, Magic.Length);
                if (magic == null || Encoding.ASCII.GetString(magic) != Magic)
                    throw new TeamException(TeamException.OtherTeam, Lang.T("There is no Card Studio team at this address."));
                byte[] id = ReadExact(stream, 16), challenge = ReadExact(stream, 16);
                if (id == null || challenge == null) throw new EndOfStreamException();
                return new Channel(stream, false, new Guid(id), challenge);
            }

            private string Context(bool fromHost, int number)
            {
                return (fromHost ? "host|" : "member|") + _challenge + "|" + number;
            }

            public void Send(Dictionary<string, object> message)
            {
                byte[] plain = Encoding.UTF8.GetBytes(Json().Serialize(message));
                WriteFrame((byte)'D', Seal(Keys, plain, Context(_host, _sent++)));
            }

            /// <summary>Host side: "I do not know you", for a member whose message could not be opened.</summary>
            public void Refuse(string code)
            {
                WriteFrame((byte)'E', Encoding.ASCII.GetBytes(code));
            }

            /// <summary>The next message, or null when the other side closed the connection.</summary>
            /// <exception cref="TeamException">The message was not sealed with this team's code, or the host refused ours.</exception>
            public Dictionary<string, object> Receive(int maxBytes)
            {
                byte[] head = ReadExact(_stream, 5);
                if (head == null) return null;
                int length = BitConverter.ToInt32(head, 1);
                if (length < 0 || length > maxBytes) throw new InvalidDataException("Team message too large.");
                byte[] data = ReadExact(_stream, length);
                if (data == null) throw new EndOfStreamException();
                byte[] plain = head[0] == (byte)'D' ? Open(Keys, data, Context(!_host, _received++)) : null;
                if (plain == null) throw new TeamException(TeamException.WrongCode, Lang.T("The team code is not right."));
                var message = Json().DeserializeObject(Encoding.UTF8.GetString(plain)) as Dictionary<string, object>;
                if (message == null) throw new InvalidDataException("Not a team message.");
                return message;
            }

            private void WriteFrame(byte type, byte[] data)
            {
                var frame = new byte[5 + data.Length];
                frame[0] = type;
                BitConverter.GetBytes(data.Length).CopyTo(frame, 1);
                data.CopyTo(frame, 5);
                _stream.Write(frame, 0, frame.Length);
                _stream.Flush();
            }

            /// <summary>Exactly <paramref name="count"/> bytes; null when the connection ended before the first one.</summary>
            private static byte[] ReadExact(Stream stream, int count)
            {
                var data = new byte[count];
                int have = 0;
                while (have < count)
                {
                    int n = stream.Read(data, have, count - have);
                    if (n == 0)
                    {
                        if (have == 0) return null;
                        throw new EndOfStreamException();
                    }
                    have += n;
                }
                return data;
            }
        }

        internal static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        internal static string Str(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? v as string : null;
        }

        internal static long Num(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) && (v is int || v is long) ? Convert.ToInt64(v) : 0;
        }

        internal static bool Flag(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) && v is bool && (bool)v;
        }

        internal static IEnumerable<Dictionary<string, object>> List(Dictionary<string, object> o, string key)
        {
            object v;
            var array = o.TryGetValue(key, out v) ? v as object[] : null;
            return array == null ? Enumerable.Empty<Dictionary<string, object>>() : array.OfType<Dictionary<string, object>>();
        }

        // ===================== Finding teams =====================

        internal static bool IsQuestion(byte[] packet)
        {
            return packet.Length == Question.Length && Encoding.ASCII.GetString(packet) == Question;
        }

        internal static byte[] FoundPacket(Guid teamId, string teamName, string computer, int port)
        {
            return Encoding.UTF8.GetBytes(Json().Serialize(new Dictionary<string, object>
            {
                { "t", "csteam" }, { "id", teamId.ToString("N") }, { "name", teamName }, { "pc", computer }, { "port", port }
            }));
        }

        /// <summary>
        /// Asks every network of this PC for teams and waits <paramref name="milliseconds"/> for the answers, one per team. With
        /// <paramref name="onlyTeam"/> it returns as soon as that team answers. Never throws: no network = no teams.
        /// </summary>
        public static List<TeamFound> Discover(int port, int milliseconds, Guid? onlyTeam = null)
        {
            var found = new Dictionary<string, TeamFound>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)))
                {
                    udp.EnableBroadcast = true;
                    // An ICMP "port unreachable" must not make the next receive throw.
                    try { udp.Client.IOControl(-1744830452, new byte[4], null); } catch (SocketException) { }
                    byte[] question = Encoding.ASCII.GetBytes(Question);
                    foreach (IPAddress to in BroadcastAddresses())
                    {
                        try { udp.Send(question, question.Length, new IPEndPoint(to, port)); }
                        catch (SocketException) { }
                    }

                    DateTime until = DateTime.UtcNow.AddMilliseconds(milliseconds);
                    while (true)
                    {
                        int left = (int)(until - DateTime.UtcNow).TotalMilliseconds;
                        if (left <= 0 || !udp.Client.Poll(left * 1000, SelectMode.SelectRead)) break;
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data;
                        try { data = udp.Receive(ref from); }
                        catch (SocketException) { continue; }
                        TeamFound team = ReadFound(data, from.Address);
                        if (team == null || (onlyTeam.HasValue && new Guid(team.TeamId) != onlyTeam.Value)) continue;
                        if (!found.ContainsKey(team.TeamId)) found[team.TeamId] = team;
                        if (onlyTeam.HasValue) break;
                    }
                }
            }
            catch (Exception ex) when (ex is SocketException || ex is NetworkInformationException) { }
            return found.Values.OrderBy(t => t.TeamName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static TeamFound ReadFound(byte[] data, IPAddress from)
        {
            if (data.Length > 2048) return null;
            try
            {
                var o = Json().DeserializeObject(Encoding.UTF8.GetString(data)) as Dictionary<string, object>;
                Guid id;
                if (o == null || Str(o, "t") != "csteam" || !Guid.TryParse(Str(o, "id"), out id)) return null;
                long port = Num(o, "port");
                if (port < 1 || port > 65535) return null;
                return new TeamFound
                {
                    TeamId = id.ToString("N"), TeamName = AdminProtocol.Clip(Str(o, "name") ?? "", 60),
                    Computer = AdminProtocol.Clip(Str(o, "pc") ?? "", 60), Address = from.ToString(), Port = (int)port
                };
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException) { return null; }
        }

        /// <summary>255.255.255.255 only leaves through one network card, so each network's own broadcast address is asked too.</summary>
        private static List<IPAddress> BroadcastAddresses()
        {
            var list = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation ip in nic.GetIPProperties().UnicastAddresses)
                {
                    if (ip.Address.AddressFamily != AddressFamily.InterNetwork || ip.IPv4Mask == null) continue;
                    byte[] address = ip.Address.GetAddressBytes(), mask = ip.IPv4Mask.GetAddressBytes();
                    var broadcast = new IPAddress(address.Select((b, i) => (byte)(b | ~mask[i])).ToArray());
                    if (!list.Contains(broadcast)) list.Add(broadcast);
                }
            }
            return list;
        }
    }
}
