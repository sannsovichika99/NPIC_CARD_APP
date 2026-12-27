using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NPIC_CARD_APP.Printing
{
    /// <summary>
    /// Follows one job in the Windows print queue until it leaves it. Windows does not say why a job left, so the job counts as
    /// printed unless it was cancelled in Card Studio or was in error, paused, offline or being deleted when last seen.
    /// </summary>
    internal static class PrintJobWatcher
    {
        private const int PollMs = 2000;
        private const int PollsToAppear = 3;                                   // a very short job may never be seen in the queue
        private static readonly TimeSpan GiveUp = TimeSpan.FromHours(1);       // e.g. the card tray was never inserted

        // Win32_PrintJob.StatusMask. "Paper out" and "user intervention" are left out: that is the printer waiting for the tray.
        private const int Paused = 1, Error = 2, Deleting = 4, Offline = 32, PrintedMask = 128, Deleted = 256, Blocked = 512;
        private const int Failed = Paused | Error | Deleting | Offline | Deleted | Blocked;

        /// <summary>
        /// True when the job <paramref name="document"/>, sent at <paramref name="sentAt"/>, finished; false when it was
        /// cancelled, failed, or is still waiting after an hour, or when the queue cannot be read.
        /// </summary>
        public static async Task<bool> FinishedAsync(string printerName, string document, DateTime sentAt)
        {
            PrintJobInfo last = null;
            int polls = 0;
            while (DateTime.Now - sentAt < GiveUp)
            {
                List<PrintJobInfo> jobs;
                try { jobs = PrinterStatus.GetJobs(printerName); }
                catch (Exception) { return false; }   // WMI not available: unknown is not a success
                polls++;

                PrintJobInfo job = last != null
                    ? jobs.FirstOrDefault(j => j.JobId == last.JobId)
                    : jobs.LastOrDefault(j => j.Document == document &&
                                              (!j.Submitted.HasValue || j.Submitted.Value >= sentAt.AddSeconds(-2)));
                if (job != null)
                {
                    last = job;
                    if ((job.StatusMask & PrintedMask) != 0) return true;   // "Keep printed documents": it stays in the queue
                }
                else if (last != null)
                {
                    return (last.StatusMask & Failed) == 0 && !PrinterStatus.WasCancelled(printerName, last.JobId);
                }
                else if (polls >= PollsToAppear)
                {
                    return true;   // printed before the queue was read
                }
                await Task.Delay(PollMs).ConfigureAwait(false);
            }
            return false;
        }
    }
}
