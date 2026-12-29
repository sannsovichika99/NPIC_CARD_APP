using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The student photos of the host PC, for Team Photos… on the other PCs (<see cref="TeamPhotoSource"/>). Unlike prints, tags
    /// and cards they are not synced by themselves: a member asks for the list of the photos, then for the ones it wants, over
    /// the same encrypted connection as the rest (<see cref="TeamProtocol"/>), after the same hello and welcome:
    /// {"photos": true} → {"photos": [{n: file name, s: size, m: changed, UTC ticks}]}; {"photo": name} → {"data": base64}.
    /// </summary>
    public sealed partial class TeamLink
    {
        /// <summary>As base64 it must fit in <see cref="TeamProtocol.MaxFrameBytes"/>.</summary>
        private const int MaxPhotoBytes = 20 * 1024 * 1024;
        private const int MaxPhotos = 20000;

        // ===================== Host =====================

        private static bool AsksForPhotos(Dictionary<string, object> request)
        {
            return request.ContainsKey("photos") || request.ContainsKey("photo");
        }

        /// <summary>Only reads the photo folder, so it does not wait for a sync.</summary>
        private Dictionary<string, object> AnswerPhotos(Dictionary<string, object> request)
        {
            try
            {
                string folder = _settings.PhotoFolder;
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    throw new IOException(Lang.F("{0} has no photo folder, or the folder is not available now.", _computer));
                string name = TeamProtocol.Str(request, "photo");
                return name == null
                    ? new Dictionary<string, object> { { "photos", ListPhotos(folder) } }
                    : new Dictionary<string, object> { { "data", Convert.ToBase64String(ReadPhoto(folder, name)) } };
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new Dictionary<string, object> { { "error", FirstLine(ex) } };
            }
        }

        private static bool IsPhoto(string name)
        {
            return GoogleDrivePhotoSync.PhotoExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>The photos the cards use: not _original, _replaced and other sub-folders.</summary>
        private static List<Dictionary<string, object>> ListPhotos(string folder)
        {
            return new DirectoryInfo(folder).EnumerateFiles().Where(f => IsPhoto(f.Name)).Take(MaxPhotos)
                .Select(f => new Dictionary<string, object> { { "n", f.Name }, { "s", f.Length }, { "m", f.LastWriteTimeUtc.Ticks } }).ToList();
        }

        private byte[] ReadPhoto(string folder, string name)
        {
            // A plain file name of a photo: no other file of this PC can be asked for.
            string path = name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && IsPhoto(name) ? Path.Combine(folder, name) : null;
            if (path == null || !File.Exists(path)) throw new IOException(Lang.F("The photo is no longer on {0}. Scan again.", _computer));
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (file.Length > MaxPhotoBytes)
                    throw new IOException(Lang.F("The photo is larger than {0} MB.", MaxPhotoBytes / (1024 * 1024)));
                using (var copy = new MemoryStream((int)file.Length))
                {
                    file.CopyTo(copy);
                    return copy.ToArray();
                }
            }
        }

        // ===================== Member =====================

        /// <summary>Member: reads the photos of the host PC. It connects at the first question.</summary>
        public PhotoReader OpenPhotos() { return new PhotoReader(this); }

        /// <summary>
        /// Reads the photos of the host. Several threads may read at once, each on its own connection; the connections are used
        /// again for the next photos. Every method waits for the network: call them on a worker thread.
        /// </summary>
        public sealed class PhotoReader : IDisposable
        {
            private sealed class Line
            {
                public TcpClient Tcp;
                public TeamProtocol.Channel Channel;
            }

            private readonly TeamLink _team;
            private readonly ConcurrentBag<Line> _free = new ConcurrentBag<Line>();
            private volatile bool _disposed;

            internal PhotoReader(TeamLink team) { _team = team; }

            /// <summary>The photos in the photo folder of the host PC.</summary>
            /// <exception cref="TeamException">The host does not answer or refused, with a message for the user.</exception>
            public List<DriveFile> List(CancellationToken cancel)
            {
                Dictionary<string, object> reply = Ask(new Dictionary<string, object> { { "photos", true } }, cancel);
                if (!reply.ContainsKey("photos"))   // it answered as to a sync: a version from before Team Photos
                    throw new TeamException(TeamException.OldVersion,
                        Lang.F("Card Studio on {0} is too old to share its photos. Update it.", _team._settings.TeamHostName));
                var files = new List<DriveFile>();
                foreach (Dictionary<string, object> o in TeamProtocol.List(reply, "photos"))
                {
                    string name = TeamProtocol.Str(o, "n");
                    long changed = TeamProtocol.Num(o, "m");
                    if (string.IsNullOrEmpty(name)) continue;
                    files.Add(new DriveFile
                    {
                        Id = name, Name = name, Folder = "", Size = TeamProtocol.Num(o, "s"),
                        Modified = changed > 0 && changed <= DateTime.MaxValue.Ticks ? new DateTime(changed, DateTimeKind.Utc).ToLocalTime() : (DateTime?)null
                    });
                }
                return files;
            }

            /// <summary>The bytes of one photo of <see cref="List"/>.</summary>
            /// <exception cref="TeamException">The host does not answer or cannot read the photo, with a message for the user.</exception>
            public byte[] Read(DriveFile photo, CancellationToken cancel)
            {
                string data = TeamProtocol.Str(Ask(new Dictionary<string, object> { { "photo", photo.Id } }, cancel), "data");
                if (data == null) throw new InvalidDataException("Not a team message.");
                return Convert.FromBase64String(data);
            }

            public void Dispose()
            {
                _disposed = true;
                Line line;
                while (_free.TryTake(out line)) line.Tcp.Close();
            }

            private Dictionary<string, object> Ask(Dictionary<string, object> request, CancellationToken cancel)
            {
                cancel.ThrowIfCancellationRequested();
                Line line;
                if (_free.TryTake(out line))
                {
                    try { return Ask(line, request, cancel); }
                    catch (Exception ex) when (IsLost(ex)) { }   // the host closes a connection after a while: a new one
                }
                try { return Ask(Open(), request, cancel); }
                catch (Exception ex) when (IsLost(ex))
                {
                    throw new TeamException(TeamException.Unreachable, Lang.F("The connection to {0} was lost.", _team._settings.TeamHostName), ex);
                }
            }

            private Dictionary<string, object> Ask(Line line, Dictionary<string, object> request, CancellationToken cancel)
            {
                bool ok = false;
                try
                {
                    Dictionary<string, object> reply;
                    using (cancel.Register(() => line.Tcp.Close()))   // does not wait for the network after Stop
                    {
                        line.Channel.Send(request);
                        reply = line.Channel.Receive(TeamProtocol.MaxFrameBytes);
                    }
                    cancel.ThrowIfCancellationRequested();
                    if (reply == null) throw new EndOfStreamException();
                    ok = true;
                    string error = TeamProtocol.Str(reply, "error");
                    if (error != null) throw new TeamException(TeamException.Other, error);
                    return reply;
                }
                catch (Exception ex) when (cancel.IsCancellationRequested && IsLost(ex)) { throw new OperationCanceledException(cancel); }
                finally
                {
                    if (ok) _free.Add(line);
                    else line.Tcp.Close();
                    if (_disposed) Dispose();   // the page was closed meanwhile
                }
            }

            private Line Open()
            {
                LinkRun session;
                lock (_team._lock) session = _team._session;
                if (session == null || session.Role != TeamRole.Member)
                {
                    string problem = _team.Problem;
                    throw new TeamException(TeamException.Other, problem.Length > 0 ? problem : Lang.T("This PC is not connected to a team."));
                }
                if (session.Keys == null)   // just started
                    throw new TeamException(TeamException.Other, Lang.T("The team is still connecting. Try again in a moment."));
                TcpClient tcp = _team.ConnectToHost(session);
                try
                {
                    Dictionary<string, object> welcome;
                    return new Line { Tcp = tcp, Channel = _team.GreetHost(session, tcp, out welcome) };
                }
                catch
                {
                    tcp.Close();
                    throw;
                }
            }

            private static bool IsLost(Exception ex)
            {
                return ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException;
            }
        }
    }
}
