using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Printing;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Main window ↔ Card Studio mobile app (Mobile App…, Ctrl+Shift+M). The server runs for the whole session once started,
    /// also while the Mobile App page is closed. Its requests arrive on server threads: everything that touches the student
    /// list, the print history map or the card renderer runs on the UI thread through <see cref="OnUi{T}"/>.
    /// </summary>
    public partial class MainForm : IMobileLinkHost
    {
        private MobileLinkServer _mobile;
        private bool _mobilePrintRunning;   // a print asked from the phone is waiting or running (UI thread only)
        private System.Windows.Forms.Timer _phoneTimer;   // hides the "Phone connected" label once the phone goes quiet

        private MobileLinkServer Mobile
        {
            get
            {
                if (_mobile != null) return _mobile;
                _mobile = new MobileLinkServer(this);
                _mobile.PhonesChanged += OnPhonesChanged;
                _phoneTimer = new System.Windows.Forms.Timer { Interval = 10000 };
                _phoneTimer.Tick += (s, e) => UpdatePhoneLabel();
                _phoneTimer.Start();
                return _mobile;
            }
        }

        private void ShowMobileLink()
        {
            if (!Allow(Permission.MobileApp)) return;   // MainForm.Roles.cs
            using (var form = new MobileLinkForm(Mobile, _settings, () => SaveSettings(false)))
                form.ShowDialog(this);
            UpdatePhoneLabel();   // the link may have been started or stopped
        }

        /// <summary>Starts the link at start-up when it was left on; a problem only shows in the status line and the bell.</summary>
        private void StartMobileLinkQuietly()
        {
            if (!_settings.MobileLinkEnabled) return;
            string token = _settings.MobileLinkToken;
            if (string.IsNullOrEmpty(token)) return;   // settings from another PC / Windows user: pair again on the Mobile App page
            int port = _settings.MobileLinkPort <= 0 ? MobileLinkServer.DefaultPort : _settings.MobileLinkPort;
            try
            {
                Mobile.Start(port, token);
            }
            catch (SocketException ex)
            {
                SetStatus("Could not start the mobile app link on port " + port + ": " + ex.Message);
            }
        }

        private void StopMobileLink()
        {
            if (_phoneTimer != null) _phoneTimer.Dispose();
            _phoneTimer = null;
            if (_mobile != null) _mobile.Dispose();
        }

        // ===================== "Phone connected" label in the status bar =====================
        private void OnPhonesChanged()   // server thread, or the UI thread when the Mobile App page stops the link
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)UpdatePhoneLabel); }
            catch (InvalidOperationException) { }   // the window is closing
        }

        /// <summary>Shows which paired phones were heard from lately; hidden when none (or the link is stopped).</summary>
        private void UpdatePhoneLabel()
        {
            if (IsDisposed || _lblPhone == null) return;
            bool running = _mobile != null && _mobile.Running;
            List<string> phones = running ? _mobile.ConnectedPhones() : new List<string>();
            if (_checkView != null) _checkView.ShowPhones(running, phones);
            if (_dataFilter.ByScan) UpdateDataFilterBar();   // it says so while the link is off
            if (phones.Count == 0)
            {
                _lblPhone.Visible = false;
                return;
            }
            _lblPhone.Text = phones.Count == 1 ? "● Phone connected: " + phones[0] : "● " + phones.Count + " phones connected";
            _tip.SetTip(_lblPhone, string.Join(Environment.NewLine, phones) + Environment.NewLine + "Click to open the Mobile App page");
            _lblPhone.Visible = true;
        }

        // ===================== IMobileLinkHost (server threads) =====================
        List<Student> IMobileLinkHost.Students()
        {
            // Not narrowed by a card scanned for the PC's filter: the phone still checks, opens and prints the other students.
            return OnUi(() => (_dataFilter.ScanId != null ? _dataFilter.BeforeScan : _students).ToList());
        }

        string IMobileLinkHost.Source()
        {
            return OnUi(() => _students.Count == 0 ? "" : _source ?? "");
        }

        AppSettings IMobileLinkHost.Settings()
        {
            return _settings;   // same object for the whole session; the server only reads folder paths and the design
        }

        Dictionary<string, DateTime> IMobileLinkHost.LastPrinted()
        {
            return OnUi(() => new Dictionary<string, DateTime>(_lastPrinted, StringComparer.OrdinalIgnoreCase));
        }

        byte[] IMobileLinkHost.RenderCard(Student s, bool front, int maxWidth)
        {
            // The renderer shares cached fonts and pictures, so it is only ever used from the UI thread.
            return OnUi(() =>
            {
                using (Bitmap bmp = front ? CardRenderer.RenderFront(s, _settings) : CardRenderer.RenderBack(_settings))
                    return MobileLinkServer.ToJpeg(bmp, maxWidth);
            });
        }

        void IMobileLinkHost.PhotoReceived(Student s, string path, string device)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed) return;
                SetStatus("Photo from phone saved for " + Describe(s) + " (" + Path.GetFileName(path) + ")");
                UpdatePreview();   // the card on screen shows the new photo straight away
            }));
        }

        PcSelection IMobileLinkHost.Selection()
        {
            return OnUi(() => new PcSelection { Students = SelectedStudents(), Front = PrintFront, Busy = MobilePrintProblem() });
        }

        string IMobileLinkHost.RequestPrintSelection(IList<string> expectedIds, bool front, string device)
        {
            return OnUi(() =>
            {
                string problem = MobilePrintProblem();
                if (problem != null) return problem;
                List<Student> list = SelectedStudents();
                if (list.Count == 0) return "No student is selected in Card Studio. Select one on the PC, then try again.";
                bool same = list.Select(x => (x.StudentId ?? "").Trim())
                                .SequenceEqual(expectedIds.Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
                if (!same) return "The selection in Card Studio changed. Check the students shown on the phone, then try again.";

                _mobilePrintRunning = true;
                BeginInvoke((Action)(() =>   // after the phone has its answer: Print Selected waits on questions at the PC
                {
                    try
                    {
                        if (IsDisposed) return;
                        _sideTabs.SelectedIndex = front ? 0 : 1;
                        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                        Activate();
                        SetStatus("Print asked from the phone" + (string.IsNullOrEmpty(device) ? "" : " " + device) + ": " +
                                  string.Join(", ", list.Select(Describe)));
                        PrintSelected(string.IsNullOrEmpty(device) ? "the phone" : device);
                    }
                    finally
                    {
                        _mobilePrintRunning = false;
                    }
                }));
                return null;
            });
        }

        /// <summary>Why a print asked from the phone cannot start now, or null (UI thread).</summary>
        /// <param name="mayBeOpen">A window that is not in the way (null = none).</param>
        private string MobilePrintProblem(Form mayBeOpen = null)
        {
            if (_mobilePrintRunning) return "A card is already printing on the PC. Wait until it is finished, then try again.";
            // Changing the selection under an open window (designer, settings, a print question…) would be confusing:
            // only the Mobile App page may stay open, as it is often left showing its QR code.
            bool busy = Application.OpenForms.Cast<Form>().Any(f => f != this && f != mayBeOpen && f.Visible && f.Modal && !(f is MobileLinkForm));
            return busy || SettingsBusy ? "Card Studio is busy: a window is open on the PC. Close it there, then try again." : null;
        }

        string IMobileLinkHost.RequestPrint(Student s, bool front, string device)
        {
            return OnUi(() =>
            {
                string problem = MobilePrintProblem();
                if (problem != null) return problem;
                LeavePhoneScanFor(s.StudentId);
                Student found = _students.FirstOrDefault(x => string.Equals((x.StudentId ?? "").Trim(), (s.StudentId ?? "").Trim(),
                                                                             StringComparison.OrdinalIgnoreCase));
                if (found == null) return "Student " + s.StudentId + " is no longer in the list loaded in Card Studio.";

                _mobilePrintRunning = true;
                BeginInvoke((Action)(() =>   // after the phone has its answer: Print Selected waits on questions at the PC
                {
                    try
                    {
                        if (IsDisposed || !SelectStudentById(found.StudentId)) return;
                        _sideTabs.SelectedIndex = front ? 0 : 1;
                        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                        Activate();
                        SetStatus("Print asked from the phone" + (string.IsNullOrEmpty(device) ? "" : " " + device) + ": " + Describe(found));
                        PrintSelected(string.IsNullOrEmpty(device) ? "the phone" : device);
                    }
                    finally
                    {
                        _mobilePrintRunning = false;
                    }
                }));
                return null;
            });
        }

        string IMobileLinkHost.RequestPrintBackCopies(int copies, string device)
        {
            return OnUi(() =>
            {
                string problem = MobilePrintProblem();
                if (problem != null) return problem;

                _mobilePrintRunning = true;
                BeginInvoke((Action)(() =>   // after the phone has its answer: the tray load question waits at the PC
                {
                    try
                    {
                        if (IsDisposed) return;
                        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                        Activate();
                        PrintBackCopies(copies, string.IsNullOrEmpty(device) ? "the phone" : device);
                    }
                    finally
                    {
                        _mobilePrintRunning = false;
                    }
                }));
                return null;
            });
        }

        PcFindResult IMobileLinkHost.FindOnDashboard(string code, bool nfc, string device)
        {
            return OnUi(() =>
            {
                if (_settings.PhoneScanRfid) return SelectPhoneScanForRfid(code, nfc, device);   // MainForm.PhoneScan.cs
                if (_settings.PhoneScanGlobalSearch) return SearchPhoneScan(code, nfc, device);   // MainForm.PhoneScan.cs
                if (_dataFilter.ByScan && _loaded.Count > 0) return FilterByPhoneScan(code, nfc, device);   // MainForm.PhoneScan.cs
                if (!Session.Can(Permission.StudentDashboard))
                    return new PcFindResult { Problem = "The user signed in to Card Studio on the PC may not open the Student Dashboard." };
                // Switching the view under an open window (a print question, settings…) would go unseen: as for prints.
                bool busy = Application.OpenForms.Cast<Form>().Any(f => f != this && f.Visible && f.Modal && !(f is MobileLinkForm));
                if (busy || SettingsBusy) return new PcFindResult { Problem = "Card Studio is busy: a window is open on the PC. Close it there, then try again." };

                if (!DashboardShown) _viewTabs.SelectedIndex = (int)MainView.Dashboard;   // through the tabs, like every way to a view
                if (!DashboardShown) return new PcFindResult { Problem = "The Student Dashboard could not be opened on the PC." };
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;

                PcFindResult result = _dashView.FindFromPhone(code, nfc, device);
                SetStatus("Card scanned on " + (string.IsNullOrEmpty(device) ? "the phone" : device) + ": " +
                          (result.Found ? (result.StudentId + " " + (result.NameEn ?? "")).Trim() : "no student found for " + code));
                return result;
            });
        }

        void IMobileLinkHost.CardChecked(CardCheck check)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed) return;
                if (CheckShown) _checkView.Add(check);   // else it is read from the file when the view opens
                SetStatus(Lang.F("Card checked on {0}: {1}", check.Phone, Lang.T(CardCheck.Title(check.Result))) +
                          (string.IsNullOrEmpty(check.StudentId) ? "" : "  ·  " + (check.StudentId + " " + check.NameEn).Trim()));
                if (_settings.PhoneScanRfid) SelectCheckedCardForRfid(check);   // MainForm.PhoneScan.cs
                else if (_settings.PhoneScanGlobalSearch) SearchCheckedCard(check);   // MainForm.PhoneScan.cs
            }));
        }

        /// <summary>
        /// <paramref name="copies"/> copies of the card back (the same for every student), in one tray load when the slots
        /// allow it, else fewer per tray load; each tray load confirmed at the PC. The copies belong to no student, so they
        /// are not recorded in the print history. Cancel at any tray load stops.
        /// </summary>
        private void PrintBackCopies(int copies, string requestedBy)
        {
            if (!EnsureCardPrinter()) return;
            SaveSettings(false);
            var printer = new CardPrinter(_settings);
            if (!ConfirmPrinterReady(printer)) return;

            const string side = "BACK";
            string slotReason;
            int perLoad = Math.Max(1, Math.Min(copies, printer.CardsPerLoad(copies, out slotReason)));
            int totalLoads = (copies + perLoad - 1) / perLoad;
            int sent = 0;

            Bitmap back;
            try { back = RenderSide(null, false); }   // turned for the tray once, reused for every slot
            catch (Exception ex) { ShowError(ex); return; }

            using (back)
            {
                for (int load = 1; sent < copies; load++)
                {
                    int count = Math.Min(perLoad, copies - sent);
                    string message =
                        (load == 1 ? string.Format("Card back, asked from the mobile app ({0}): {1} card(s) in {2} tray load(s).\n\n",
                                                   requestedBy, copies, totalLoads) : "") +
                        (load > 1 ? "Wait until the previous card is finished and the tray is ejected.\n\n" : "") +
                        (load == 1 && slotReason != null ? "Auto slots: printing 1 card per tray load.\n" + slotReason + "\n\n" : "") +
                        "Side: " + side + "\n\n" +
                        string.Concat(Enumerable.Range(1, count).Select(k => "Slot " + k + ": card back\n")) +
                        "\nClick OK to send the job, then insert the tray when the printer light turns on.";

                    DialogResult answer = AppDialog.Show(this, message,
                        string.Format("Tray load {0} of {1}", load, totalLoads),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
                    if (answer != DialogResult.OK) break;

                    try
                    {
                        printer.Print(Enumerable.Repeat(back, count).ToList(), "Card Studio " + side);
                        sent += count;
                        SetStatus(string.Format("Sent tray load {0} of {1} ({2}).", load, totalLoads, side));
                    }
                    catch (Exception ex)
                    {
                        ShowError(ex);
                        break;
                    }
                }
            }

            if (sent == copies)
                SetStatus(string.Format("Done: {0} card back(s) printed.", sent));
            else
                SetStatus(sent == 0 ? "Printing cancelled." : string.Format("Printing stopped after {0} of {1} card back(s).", sent, copies));
        }

        /// <summary>Runs <paramref name="work"/> on the UI thread and returns its result (throws while the window is closing).</summary>
        private T OnUi<T>(Func<T> work)
        {
            if (IsDisposed || !IsHandleCreated || Disposing) throw new InvalidOperationException("Card Studio is closing.");
            if (!InvokeRequired) return work();
            return (T)Invoke(work);
        }
    }
}
