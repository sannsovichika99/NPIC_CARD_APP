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

            CardCheck card;
            try
            {
                // Looked up among every loaded student, to tell "left out by the SQL data filter" from "not in the list"
                card = CardVerifier.Check(code, nfc ? CardCheckKind.Nfc : CardCheckKind.Qr, _loaded, RfidCardWriter.FilePath(_settings),
                    _lastPrinted, () => new List<PrintRecord>(), DateTime.Now);
            }
            catch (Exception ex) when (CardVerifier.IsReadError(ex))
            {
                return new PcFindResult { Problem = "The PC cannot read its RFID card files, so this card could not be found. Try again." };
            }

            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            string phone = string.IsNullOrWhiteSpace(device) ? Lang.T("the phone") : device.Trim();
            string who = ((card.StudentId ?? "") + " " + (card.NameEn ?? "")).Trim();
            bool oldCard = card.Result == CardCheckResult.Blocked || card.Result == CardCheckResult.Replaced;
            var result = new PcFindResult
            {
                Found = !oldCard && card.Result != CardCheckResult.Unknown,
                StudentId = card.StudentId, NameKh = card.NameKh, NameEn = card.NameEn, RfidUid = card.RfidUid
            };

            if (oldCard)
                result.Message = Lang.F(card.Result == CardCheckResult.Blocked ? "RFID card {0} was reported lost on {1}. Do not accept it."
                                                                               : "RFID card {0} was taken out of use on {1}.",
                    card.RfidUid, AppDate.Reformat(card.OldCardAt));
            else if (!result.Found)
                result.Message = Lang.F("No student found with RFID card or NPIC-ID “{0}”.", code);
            else if (card.Student == null)
                result.Message = who + ": " + Lang.T("The student is not in the list loaded in Card Studio.");
            else if (!_dataFilter.BeforeScan.Contains(card.Student))
                result.Message = Lang.F("The SQL data filter leaves out {0}.", who);
            else
            {
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();   // it would hide the student
                ApplyPhoneScan(card.StudentId);
                SelectStudent(card.Student);
                // On the dashboard the scan is also a Find there, which adds the tag chosen for scans (Add tag)
                if (DashboardShown && Session.Can(Permission.StudentDashboard)) _dashView.FindFromPhone(code, nfc, device);
                result.InList = result.Filtered = true;
                result.Message = Lang.F("Card scanned on {0}: only {1} is shown", phone, who);
                SetStatus(result.Message);
                return result;
            }

            System.Media.SystemSounds.Beep.Play();
            SetStatus(Lang.F("Card scanned on {0}: {1}", phone, result.Message));
            return result;
        }
    }
}
