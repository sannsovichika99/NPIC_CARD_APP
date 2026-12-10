using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace NPIC_CARD_APP.Services
{
    /// <summary>Why ngrok could not give an internet address, in words for the person at the PC.</summary>
    public class NgrokException : Exception
    {
        public NgrokException(string message) : base(message) { }
    }

    /// <summary>
    /// Internet address for Scan &amp; Send Photo through ngrok (ngrok.com): a phone on 4G / 5G or another Wi-Fi reaches
    /// the link server of this PC at https://….ngrok-free.app. ngrok runs as its own program (ngrok.exe, free account and
    /// authtoken needed); it only makes outgoing connections, so no router or firewall change is needed.
    /// <para>A tunnel ngrok already has open to the port is reused; otherwise "ngrok http 127.0.0.1:PORT" is started hidden
    /// and its JSON log read for the address. <see cref="Dispose"/> stops ngrok again, only when it was started here.</para>
    /// </summary>
    public sealed class NgrokTunnel : IDisposable
    {
        public const string DownloadUrl = "https://ngrok.com/download";
        public const string AuthtokenUrl = "https://dashboard.ngrok.com/get-started/your-authtoken";
        public const string DomainsUrl = "https://dashboard.ngrok.com/domains";

        private const int StartTimeoutMs = 25000;
        private Process _process;
        private string _domain;

        /// <summary>https://….ngrok-free.app once open, else null.</summary>
        public string PublicUrl { get; private set; }

        // ===================== Finding ngrok =====================

        /// <summary>
        /// ngrok.exe: <paramref name="configured"/> when it exists, else the first one on PATH or where winget, the
        /// Microsoft Store, Chocolatey or a download usually put it. Null when there is none.
        /// </summary>
        public static string FindExe(string configured)
        {
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured.Trim().Trim('"'))) return configured.Trim().Trim('"');

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var dirs = new List<string>((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                Path.Combine(local, @"Microsoft\WinGet\Links"),
                Path.Combine(local, @"Microsoft\WindowsApps"),
                Path.Combine(local, "ngrok"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ngrok"),
                @"C:\ProgramData\chocolatey\bin",
                home,
                Path.Combine(home, "Downloads"),
                Path.Combine(home, "Desktop")
            };
            foreach (string dir in dirs)
            {
                try
                {
                    string d = Environment.ExpandEnvironmentVariables(dir.Trim().Trim('"'));
                    if (d.Length == 0) continue;
                    string exe = Path.Combine(d, "ngrok.exe");
                    if (File.Exists(exe)) return exe;
                }
                catch (ArgumentException) { }   // a broken PATH entry
            }
            try   // winget package folder, when its Links shortcut is missing
            {
                string packages = Path.Combine(local, @"Microsoft\WinGet\Packages");
                if (Directory.Exists(packages))
                    foreach (string d in Directory.GetDirectories(packages, "Ngrok.Ngrok*"))
                    {
                        string exe = Path.Combine(d, "ngrok.exe");
                        if (File.Exists(exe)) return exe;
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        /// <summary>"name.ngrok-free.app" from what was typed (with or without https:// and /), "" for empty, null when invalid.</summary>
        public static string NormalizeDomain(string text)
        {
            string d = (text ?? "").Trim().ToLowerInvariant();
            if (d.StartsWith("https://")) d = d.Substring(8);
            else if (d.StartsWith("http://")) d = d.Substring(7);
            d = d.TrimEnd('/');
            if (d.Length == 0) return "";
            return Regex.IsMatch(d, @"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+$") ? d : null;
        }

        /// <summary>
        /// Saves the authtoken in ngrok's own settings ("ngrok config add-authtoken"): needed once per Windows user.
        /// Throws <see cref="NgrokException"/> with ngrok's answer when it fails.
        /// </summary>
        public static void AddAuthtoken(string exe, string token)
        {
            token = (token ?? "").Trim();
            if (!Regex.IsMatch(token, @"^[A-Za-z0-9_\-]{20,200}$"))
                throw new NgrokException("This does not look like an ngrok authtoken. Copy it again from the ngrok dashboard.");
            string output;
            int code = Run(exe, "config add-authtoken " + token, 15000, out output);
            if (code != 0) throw new NgrokException("ngrok did not save the authtoken: " + FirstLines(output));
        }

        // ===================== Opening the tunnel =====================

        /// <summary>
        /// The https address that leads to <paramref name="port"/> on this PC: a tunnel ngrok already has open to it, or
        /// a new one from <paramref name="exe"/> (null = ngrok not found). <paramref name="domain"/> = fixed ngrok domain or empty.
        /// </summary>
        public async Task<string> OpenAsync(string exe, int port, string domain, CancellationToken cancel)
        {
            if (PublicUrl != null) return PublicUrl;
            string running = await Task.Run(() => FindRunning(port), cancel).ConfigureAwait(false);
            if (running != null) return PublicUrl = running;
            if (exe == null)
                throw new NgrokException("ngrok is not installed on this PC. Press ngrok Settings… to download it (free), or to choose ngrok.exe.");

            _domain = domain;
            // 127.0.0.1, not localhost: the link server listens on IPv4 only, and localhost may be tried as ::1 first.
            string args = "http 127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + " --log=stdout --log-format=json" +
                          (string.IsNullOrEmpty(domain) ? "" : " --domain=" + domain);
            var p = new Process
            {
                StartInfo = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
                },
                EnableRaisingEvents = true
            };
            var found = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var log = new StringBuilder();   // errors and plain lines, for the message when ngrok stops
            p.OutputDataReceived += (s, e) => { if (e.Data != null) ReadLogLine(e.Data, found, log); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
            p.Exited += (s, e) =>
            {
                try { ((Process)s).WaitForExit(); } catch { }   // lets the last log lines arrive first
                string text;
                lock (log) text = log.ToString();
                found.TrySetException(new NgrokException(Explain(text)));
            };
            try
            {
                p.Start();
            }
            catch (Win32Exception ex)
            {
                p.Dispose();
                throw new NgrokException("Could not start ngrok (" + exe + "): " + ex.Message);
            }
            _process = p;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            using (cancel.Register(() => found.TrySetCanceled()))
            {
                Task first = await Task.WhenAny(found.Task, Task.Delay(StartTimeoutMs)).ConfigureAwait(false);
                if (first != found.Task)
                {
                    Stop();
                    throw new NgrokException("ngrok did not open the tunnel within 25 seconds. Check that this PC is on the internet.");
                }
                try
                {
                    return PublicUrl = await found.Task.ConfigureAwait(false);
                }
                catch
                {
                    Stop();
                    throw;
                }
            }
        }

        /// <summary>Stops ngrok when it was started here (a tunnel that was already running is left alone).</summary>
        public void Stop()
        {
            Process p = _process;
            _process = null;
            PublicUrl = null;
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (Win32Exception) { }
            p.Dispose();
        }

        public void Dispose()
        {
            Stop();
        }

        /// <summary>One line of ngrok's JSON log: "started tunnel" carries the address; "err" fields are kept for the message.</summary>
        private static void ReadLogLine(string line, TaskCompletionSource<string> found, StringBuilder log)
        {
            Dictionary<string, object> entry = null;
            if (line.StartsWith("{"))
                try { entry = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(line); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            if (entry == null)
            {
                lock (log) log.AppendLine(line);
                return;
            }
            string url = Str(entry, "url");
            if (Str(entry, "msg") == "started tunnel" && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                found.TrySetResult(url.TrimEnd('/'));
                return;
            }
            string err = Str(entry, "err");
            if (err.Length > 0 && err != "<nil>") lock (log) log.AppendLine(err);
        }

        /// <summary>
        /// The https address of a tunnel to <paramref name="port"/> listed by a running ngrok (web API on 4040…4044). The
        /// ports are asked all at once: on Windows a refused connection to this PC takes about a second.
        /// </summary>
        private static string FindRunning(int port)
        {
            string suffix = ":" + port.ToString(CultureInfo.InvariantCulture);
            var probes = new List<Task<string>>();
            for (int api = 4040; api <= 4044; api++)
            {
                int apiPort = api;
                probes.Add(Task.Run(() => AskRunning(apiPort, suffix)));
            }
            Task.WaitAll(probes.ToArray());
            foreach (Task<string> probe in probes)
                if (probe.Result != null) return probe.Result;
            return null;
        }

        private static string AskRunning(int apiPort, string suffix)
        {
            string json;
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + apiPort + "/api/tunnels");
                request.Timeout = 1500;
                request.ReadWriteTimeout = 1500;
                request.Proxy = null;
                using (WebResponse response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    json = reader.ReadToEnd();
            }
            catch (WebException) { return null; }   // nothing listens there
            catch (IOException) { return null; }
            try
            {
                var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                object tunnels;
                if (root == null || !root.TryGetValue("tunnels", out tunnels) || !(tunnels is IEnumerable)) return null;
                foreach (object t in (IEnumerable)tunnels)
                {
                    var tunnel = t as Dictionary<string, object>;
                    if (tunnel == null) continue;
                    object config;
                    string addr = tunnel.TryGetValue("config", out config) && config is Dictionary<string, object>
                        ? Str((Dictionary<string, object>)config, "addr") : "";
                    string url = Str(tunnel, "public_url");
                    if ((addr.EndsWith(suffix) || addr == suffix.Substring(1)) && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        return url.TrimEnd('/');
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return null;
        }

        /// <summary>ngrok's error codes in plain words; anything else as ngrok wrote it.</summary>
        private string Explain(string log)
        {
            if (log.Contains("ERR_NGROK_4018"))
                return "ngrok needs your authtoken (free). Press ngrok Settings…, copy the authtoken from the ngrok dashboard, " +
                       "paste it and press Save Authtoken.";
            if (log.Contains("ERR_NGROK_105") || log.Contains("ERR_NGROK_107"))
                return "ngrok did not accept the authtoken. Copy it again from the ngrok dashboard and save it in ngrok Settings….";
            if (log.Contains("ERR_NGROK_108"))
                return "ngrok is already running with your account (on this PC or another one), and the free plan allows one " +
                       "at a time. Close the other ngrok, then try again.";
            if (!string.IsNullOrEmpty(_domain) && log.IndexOf("domain", StringComparison.OrdinalIgnoreCase) >= 0)
                return Lang.F("ngrok did not accept the fixed domain {0}. Check it in ngrok Settings… (it must be a domain of your ngrok account), or leave it empty.", _domain) +
                       "\n\n" + FirstLines(log);
            string text = FirstLines(log);
            return text.Length == 0 ? "ngrok stopped without saying why." : "ngrok stopped: " + text;
        }

        private static string FirstLines(string text)
        {
            var lines = new List<string>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("http")) continue;   // skip the sign-up / docs links
                lines.Add(line);
                if (lines.Count == 3) break;
            }
            string s = string.Join(" ", lines);
            return s.Length > 400 ? s.Substring(0, 400) + "…" : s;
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
        }

        private static int Run(string exe, string args, int timeoutMs, out string output)
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            try
            {
                using (Process p = Process.Start(psi))
                {
                    Task<string> o = p.StandardOutput.ReadToEndAsync(), e = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        output = "ngrok did not answer.";
                        return -1;
                    }
                    output = o.Result + e.Result;
                    return p.ExitCode;
                }
            }
            catch (Win32Exception ex)
            {
                output = ex.Message;
                return -1;
            }
        }
    }
}
