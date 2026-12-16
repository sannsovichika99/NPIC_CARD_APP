using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Auto Load Data on Start (Settings &amp; Help, <see cref="AppSettings.AutoLoadOnStartup"/>): the student list loaded
    /// last is loaded again when Card Studio starts, from the same place (<see cref="AppSettings.LastSource"/>).
    /// <list type="bullet">
    /// <item>CSV / Excel file(s): read in the constructor, so the window opens with the list already in it;</item>
    /// <item>Web API, SQL Server, Google Sheets: read in the background once the window shows. A failure only shows in the
    /// status bar (no popup), and nothing is replaced if the user loads another list in the meantime.</item>
    /// </list>
    /// </summary>
    public partial class MainForm
    {
        /// <summary>The background load of an online source (at start-up, or Refresh All Data), cancelled when the window closes.</summary>
        private CancellationTokenSource _autoLoadCts;

        /// <summary>Settings &amp; Help → Auto Load Data on Start switch: saved at once, used at the next start.</summary>
        private void SetAutoLoadOnStartup(bool on)
        {
            _settings.AutoLoadOnStartup = on;
            SaveSettings(false);
        }

        /// <summary>Constructor: the last CSV / Excel file, or the files of the last Load All Students.</summary>
        private void AutoLoadFiles()
        {
            if (_settings.AutoLoadOnStartup) ReloadLastFiles();
        }

        /// <summary>True when the list was loaded last from a CSV / Excel file (or files), so <see cref="ReloadLastFiles"/> reads it.</summary>
        private bool LastSourceIsFile
        {
            get
            {
                string source = _settings.LastSource ?? "";
                return source.Length == 0 || source == AppSettings.SourceFile || source == AppSettings.SourceFiles;
            }
        }

        /// <summary>
        /// Loads again the CSV / Excel file, or the files of the last Load All Students. A missing file is said in the status
        /// bar; nothing happens when the list came from elsewhere.
        /// </summary>
        private void ReloadLastFiles()
        {
            switch (_settings.LastSource ?? "")
            {
                case "":                          // settings from before Auto Load: a single file, as then
                case AppSettings.SourceFile:
                    string path = _settings.LastCsvPath;
                    if (File.Exists(path)) LoadStudents(path);
                    else if (!string.IsNullOrEmpty(path))
                        SetStatus(string.Format("Missing student file: {0} was not found, so no students were loaded", path));
                    break;

                case AppSettings.SourceFiles:
                    List<string> all = (_settings.LastFilePaths ?? new List<string>()).ToList();
                    List<string> found = all.Where(File.Exists).ToList();
                    if (found.Count == 0)
                    {
                        if (all.Count > 0) SetStatus("Missing student files: none of the files loaded last were found");
                        return;
                    }
                    LoadStudents(found);
                    if (found.Count < all.Count)
                    {
                        // Keep the full list: a file on a network drive that is offline now comes back at the next start.
                        _settings.SetLastSource(AppSettings.SourceFiles, all);
                        SaveSettings(false);
                        SetStatus(string.Format("Missing student files: loaded {0} of the {1} files loaded last ({2} not found)",
                            found.Count, all.Count, all.Count - found.Count));
                    }
                    break;
            }
        }

        /// <summary>Window shown: the list from the web API, SQL Server or Google Sheets, read in the background.</summary>
        private async void AutoLoadOnlineQuietly()
        {
            if (!_settings.AutoLoadOnStartup || _autoLoadCts != null) return;
            await ReloadLastOnline();
        }

        /// <summary>
        /// Loads again the list from the web API, SQL Server or Google Sheets, in the background. A failure only shows in the
        /// status bar (no popup), and nothing is replaced if another list is loaded in the meantime. True when the list was
        /// replaced; false when it was not, or the list came from elsewhere (a file, or nothing loaded yet).
        /// </summary>
        private async Task<bool> ReloadLastOnline()
        {
            if (_autoLoadCts != null) return false;   // a load is already running

            string source = _settings.LastSource ?? "", name;
            Func<CancellationToken, Task<List<Student>>> load;
            switch (source)
            {
                case AppSettings.SourceApi:
                {
                    string url = (_settings.ApiUrl ?? "").Trim(), token = _settings.ApiToken;
                    if (url.Length == 0) return false;
                    name = ApiSourceName(url);
                    load = ct => ApiStudentLoader.LoadAsync(url, token, ct);
                    break;
                }
                case AppSettings.SourceGoogleSheet:
                {
                    string link = (_settings.GoogleSheetUrl ?? "").Trim();
                    if (link.Length == 0) return false;
                    name = "Google Sheets";
                    load = ct => GoogleSheetStudentLoader.LoadAsync(link, ct);
                    break;
                }
                case AppSettings.SourceSql:
                {
                    string server = (_settings.SqlServer ?? "").Trim(), database = (_settings.SqlDatabase ?? "").Trim();
                    name = server + (database.Length > 0 ? " / " + database : "");
                    string password = _settings.SqlPassword;
                    if (!_settings.SqlWindowsAuth && password.Length == 0)
                    {
                        SetStatus(string.Format("Missing SQL password: the students of {0} were not loaded. Connect SQL Server… to load them, " +
                                         "or tick Remember password there to load them at every start", name));
                        return false;
                    }
                    string connection, query = _settings.SqlQuery;
                    try
                    {
                        connection = SqlStudentLoader.BuildConnectionString(server, database, _settings.SqlWindowsAuth,
                            _settings.SqlUser, password, _settings.SqlEncrypt, _settings.SqlTrustServerCertificate);
                        SqlStudentLoader.ToSql(query);   // check the query before connecting
                    }
                    catch (ArgumentException ex)
                    {
                        SetStatus(string.Format("Could not load the students from SQL Server {0}: {1}", name, ex.Message));
                        return false;
                    }
                    load = ct => SqlStudentLoader.LoadAsync(connection, query, ct);
                    break;
                }
                default:
                    return false;   // a file (see ReloadLastFiles) or nothing loaded yet
            }

            List<Student> before = _loaded;
            var cts = new CancellationTokenSource();
            _autoLoadCts = cts;
            SetStatus(string.Format("Loading the students from {0}…", name));

            List<Student> loaded;
            try
            {
                loaded = await load(cts.Token);
            }
            catch (OperationCanceledException)
            {
                return false;   // the window closed, or a list was dropped on it
            }
            catch (Exception ex)
            {
                if (!IsDisposed && ReferenceEquals(_loaded, before))
                    SetStatus(string.Format("Could not load the students from {0}: {1}", name, ex.Message));
                return false;
            }
            finally
            {
                if (ReferenceEquals(_autoLoadCts, cts)) _autoLoadCts = null;
                cts.Dispose();
            }

            // Closed, or another list was loaded while this one downloaded: keep that one.
            if (IsDisposed || !ReferenceEquals(_loaded, before)) return false;

            switch (source)
            {
                case AppSettings.SourceApi: ShowApiStudents(loaded, name); break;
                case AppSettings.SourceGoogleSheet: ShowGoogleSheetStudents(loaded); break;
                case AppSettings.SourceSql: ShowSqlStudents(loaded, name); break;
            }
            return true;
        }

        /// <summary>Window closing: stop the background load (at start-up, or Refresh All Data).</summary>
        private void CancelAutoLoad()
        {
            if (_autoLoadCts != null) _autoLoadCts.Cancel();
        }
    }
}
