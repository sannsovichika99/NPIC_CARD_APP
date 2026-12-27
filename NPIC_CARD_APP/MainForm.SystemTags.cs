using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Printing;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>The default tags (<see cref="SystemTags"/>) of the main window: after a print, at start, and when the day changes.</summary>
    public partial class MainForm
    {
        private System.Windows.Forms.Timer _tagTimer;
        private DateTime _tagsSyncedOn;   // the day of the last update that worked
        private bool _syncingTags;

        /// <summary>Updates the default tags now, then again when a new day starts (Card Studio may stay open overnight).</summary>
        private void StartSystemTags()
        {
            _tagTimer = new System.Windows.Forms.Timer { Interval = 60000 };
            _tagTimer.Tick += async (s, e) =>
            {
                // Also tries again when a file was open in Excel the last time.
                if (_tagsSyncedOn != DateTime.Today && await SyncSystemTags()) ShowChangedTags();
            };
            _tagTimer.Start();
            FirstTagSync();
        }

        private async void FirstTagSync()
        {
            if (await SyncSystemTags()) ShowChangedTags();
        }

        private void StopSystemTags()
        {
            if (_tagTimer != null) _tagTimer.Dispose();
            _tagTimer = null;
        }

        /// <summary>
        /// "today" off the cards of earlier days, "rfid" on every student with a card. Never throws: a file that cannot be read
        /// now is tried again a minute later. True when a student's tags changed.
        /// </summary>
        private async Task<bool> SyncSystemTags()
        {
            if (_syncingTags) return false;
            _syncingTags = true;
            try
            {
                DateTime day = DateTime.Today;
                string rfidPath = RfidCardWriter.FilePath(_settings);
                bool changed = await Task.Run(() => SystemTags.Sync(rfidPath));
                _tagsSyncedOn = day;
                return changed;
            }
            catch (Exception)
            {
                _tagsSyncedOn = DateTime.MinValue;
                return false;
            }
            finally
            {
                _syncingTags = false;
            }
        }

        private void ShowChangedTags()
        {
            if (IsDisposed) return;
            LoadStudentTags();
            UpdateStudentInfo();
        }

        /// <summary>
        /// One tray load was sent (and is in the print history): tags its students "printed" and "today", and "success" once the
        /// job has finished in the printer. Returns the error message, or null when saved; it never stops the cards printing.
        /// </summary>
        private string TagPrinted(IEnumerable<Student> batch, string document, DateTime sentAt)
        {
            List<StudentTagTarget> students = batch
                .Select(s => new StudentTagTarget { StudentId = s.StudentId, NameKh = s.NameKh, NameEn = s.NameEn }).ToList();
            TagWhenFinished(students, _settings.PrinterName, document, sentAt);
            try
            {
                SystemTags.Add(students, SystemTags.Printed, SystemTags.Today);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message.Split('\n')[0].Trim();
            }
        }

        private async void TagWhenFinished(List<StudentTagTarget> students, string printerName, string document, DateTime sentAt)
        {
            try
            {
                bool tagged = await Task.Run(async () =>
                {
                    if (!await PrintJobWatcher.FinishedAsync(printerName, document, sentAt)) return false;
                    SystemTags.Add(students, SystemTags.Success);
                    return true;
                });
                if (tagged) ShowChangedTags();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    SetStatus(Lang.F("The tag “{0}” could not be saved: {1}", SystemTags.Success, ex.Message.Split('\n')[0].Trim()));
            }
        }
    }
}
