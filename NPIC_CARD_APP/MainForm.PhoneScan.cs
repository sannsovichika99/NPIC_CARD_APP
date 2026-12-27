using System;
using System.Collections.Generic;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Filter by phone scan" (a tick in Data › SQL Data Filter… and on the bar above the card preview): a card scanned in the
    /// phone app (Scan › Find on PC) narrows the student list of the whole app to that student, on top of the SQL data filter
    /// (<see cref="GlobalDataFilter.ScanId"/>). The next scan replaces the student; Show all ends it. While it is not ticked,
    /// the same scan opens the Student Dashboard as before.
    /// </summary>
    public partial class MainForm
    {
        /// <summary>The tick on the bar (the one in the SQL Data Filter window goes through <see cref="EditDataFilter()"/>).</summary>
        private void SetFilterByScan(bool on)
        {
            if (on && !Allow(Permission.ImportData))   // MainForm.Roles.cs
            {
                UpdateDataFilterBar();   // unticks it again
                return;
            }
            bool scanned = _dataFilter.ScanId != null;
            _dataFilter.ByScan = on;   // off also ends the scan
            SaveSettings(false);
            if (scanned) ApplyPhoneScan(null);
            else UpdateDataFilterBar();
            ShowFilterByScanStatus();
        }

        private void ShowFilterByScanStatus()
        {
            SetStatus(_dataFilter.ByScan ? ScanWaitingText()
                                         : Lang.T("Filter by phone scan is off: scanned cards open the Student Dashboard."));
        }

        /// <summary>What to do next while no card has been scanned: scan one, or start the phone link first.</summary>
        private string ScanWaitingText()
        {
            return _mobile != null && _mobile.Running
                ? Lang.T("Scan a card on the phone (Scan › Find on PC) to show only that student")
                : Lang.T("○ The phone link is off. Open Mobile App… and press Start.");
        }

        /// <summary>Shows only the student with this NPIC-ID in the whole app; null = every student the SQL data filter keeps.</summary>
        private void ApplyPhoneScan(string studentId)
        {
            _students = _dataFilter.Scan(studentId);
            RefreshDashboard();
            ApplyFilter();
            UpdateStudentInfo();
            UpdatePreview();
        }

        /// <summary>Bar › Show all: ends the scan; the next card scanned filters again.</summary>
        private void ClearPhoneScan()
        {
            if (_dataFilter.ScanId == null) return;
            ApplyPhoneScan(null);
            SetStatus(Lang.F("All {0} students are shown again.", _students.Count));
        }

        /// <summary>Ends the scan when another student is asked for by name (a print from the phone, Open Student of Card Check).</summary>
        private void LeavePhoneScanFor(string studentId)
        {
            if (_dataFilter.ScanId == null) return;
            if (!string.Equals(_dataFilter.ScanId, (studentId ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ApplyPhoneScan(null);
        }

        /// <summary>
        /// A card scanned on the phone with the filter ticked (UI thread). A card of nobody in the list, or one reported lost or
        /// replaced, leaves the list as it is; the phone and the status line say why.
        /// </summary>
        private PcFindResult FilterByPhoneScan(string code, bool nfc, string device)
        {
            string problem = MobilePrintProblem();   // a window is open or a card is printing: the list must not change under it
            if (problem != null) return new PcFindResult { Problem = problem };

            CardCheck card = CheckScannedCard(code, nfc);
            if (card == null) return new PcFindResult { Problem = CardFilesProblem };

            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            string phone = string.IsNullOrWhiteSpace(device) ? Lang.T("the phone") : device.Trim();
            PcFindResult result = ScannedCardResult(card, code);
            if (result.Message == null)
            {
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();   // it would hide the student
                ApplyPhoneScan(card.StudentId);
                SelectStudent(card.Student);
                // On the dashboard the scan is also a Find there, which adds the tag chosen for scans (Add tag)
                if (DashboardShown && Session.Can(Permission.StudentDashboard)) _dashView.FindFromPhone(code, nfc, device);
                result.InList = result.Filtered = true;
                result.Message = Lang.F("Card scanned on {0}: only {1} is shown", phone, Who(card));
                SetStatus(result.Message);
                return result;
            }

            System.Media.SystemSounds.Beep.Play();
            SetStatus(Lang.F("Card scanned on {0}: {1}", phone, result.Message));
            return result;
        }

        // ===================== Whose card was scanned =====================
        private const string CardFilesProblem = "The PC cannot read its RFID card files, so this card could not be found. Try again.";

        /// <summary>
        /// The card scanned, looked up among every loaded student, to tell "left out by the SQL data filter" from "not in the
        /// list". Null when the RFID card files cannot be read (<see cref="CardFilesProblem"/>).
        /// </summary>
        private CardCheck CheckScannedCard(string code, bool nfc)
        {
            try
            {
                return CardVerifier.Check(code, nfc ? CardCheckKind.Nfc : CardCheckKind.Qr, _loaded, RfidCardWriter.FilePath(_settings),
                    _lastPrinted, () => new List<PrintRecord>(), DateTime.Now);
            }
            catch (Exception ex) when (CardVerifier.IsReadError(ex))
            {
                return null;
            }
        }

        /// <summary>The student of the card; <see cref="PcFindResult.Message"/> says why the app cannot show them, null when it can.</summary>
        private PcFindResult ScannedCardResult(CardCheck card, string code)
        {
            var result = new PcFindResult
            {
                Found = !IsOldCard(card) && card.Result != CardCheckResult.Unknown,
                StudentId = card.StudentId, NameKh = card.NameKh, NameEn = card.NameEn, RfidUid = card.RfidUid
            };
            if (IsOldCard(card))
                result.Message = Lang.F(card.Result == CardCheckResult.Blocked ? "RFID card {0} was reported lost on {1}. Do not accept it."
                                                                               : "RFID card {0} was taken out of use on {1}.",
                    card.RfidUid, AppDate.Reformat(card.OldCardAt));
            else if (!result.Found)
                result.Message = Lang.F("No student found with RFID card or NPIC-ID “{0}”.", code);
            else if (card.Student == null)
                result.Message = Who(card) + ": " + Lang.T("The student is not in the list loaded in Card Studio.");
            else if (!_dataFilter.BeforeScan.Contains(card.Student))
                result.Message = Lang.F("The SQL data filter leaves out {0}.", Who(card));
            return result;
        }

        /// <summary>Reported lost or replaced: the card says nothing about who holds it now.</summary>
        private static bool IsOldCard(CardCheck card)
        {
            return card.Result == CardCheckResult.Blocked || card.Result == CardCheckResult.Replaced;
        }

        private static string Who(CardCheck card)
        {
            return ((card.StudentId ?? "") + " " + (card.NameEn ?? "")).Trim();
        }

        // ===================== Global Search by Phone Scan (Settings & Help) =====================

        /// <summary>
        /// Settings &amp; Help → Global Search by Phone Scan switch: a card scanned in the phone app (Check card or Find on PC)
        /// opens Find Student with that student. It takes the place of "Filter by phone scan", which is turned off. Saved at once.
        /// </summary>
        private void SetPhoneScanGlobalSearch(bool on)
        {
            if (on && _dataFilter.ByScan) SetFilterByScan(false);
            _settings.PhoneScanGlobalSearch = on;
            SaveSettings(false);
            SetStatus(Lang.T(on ? "Global search by phone scan is on: scanned cards open Find Student."
                                : "Global search by phone scan is off: scanned cards open the Student Dashboard."));
        }

        /// <summary>Find on PC with the switch on (UI thread): the phone gets its answer, then Find Student opens.</summary>
        private PcFindResult SearchPhoneScan(string code, bool nfc, string device)
        {
            string problem = MobilePrintProblem(_searchForm);   // the popup of the last scan takes the next one
            if (problem != null) return new PcFindResult { Problem = problem };
            CardCheck card = CheckScannedCard(code, nfc);
            if (card == null) return new PcFindResult { Problem = CardFilesProblem };

            string phone = string.IsNullOrWhiteSpace(device) ? Lang.T("the phone") : device.Trim();
            PcFindResult result = ScannedCardResult(card, code);
            result.InList = result.Message == null;
            SetStatus(Lang.F("Card scanned on {0}: {1}", phone, result.Message ?? Who(card)));
            if (result.Message == null) result.Message = Who(card);
            else System.Media.SystemSounds.Beep.Play();
            if (!IsOldCard(card))
            {
                result.Searched = true;
                OpenScanSearch(card);
            }
            return result;
        }

        /// <summary>Check card with the switch on (UI thread). The phone shows the verdict by itself, whatever the PC does.</summary>
        private void SearchCheckedCard(CardCheck card)
        {
            if (IsOldCard(card)) System.Media.SystemSounds.Beep.Play();   // the status line says it is a lost or an old card
            else OpenScanSearch(card);
        }

        /// <summary>
        /// Finds the student of the card in the Find Student popup: the one already open, or a new one. Does nothing while
        /// another window is open or a card is printing.
        /// </summary>
        private void OpenScanSearch(CardCheck card)
        {
            // The NPIC-ID, not the code: a QR code may hold a link, and a phone reads a chip number in another form than the USB reader.
            string query = string.IsNullOrEmpty(card.StudentId) ? card.Code : card.StudentId;
            BeginInvoke((Action)(() =>   // the popup waits for the user: not while the phone waits for its answer
            {
                if (IsDisposed || MobilePrintProblem(_searchForm) != null) return;
                Student student = card.Student != null && _students.Contains(card.Student) ? card.Student : null;
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                if (_searchForm != null)
                {
                    _searchForm.Activate();
                    _searchForm.ShowScanned(query, student);
                    return;
                }
                Activate();
                ShowQuickSearch(null, form => form.ShowScanned(query, student));
            }));
        }
    }
}
