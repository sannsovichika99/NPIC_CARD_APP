using System;
using System.Collections.Generic;
using System.Linq;
using NPIC_CARD_APP.Models;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "Refresh All Data" button of the top bar (also Data › Refresh All Data, F5): loads the student list again from where it
    /// was loaded last (CSV / Excel file(s), web API, Google Sheets or SQL Server, as Auto Load Data on Start does), then
    /// reads the photos, print history and student tags again. The previewed and selected students and a Gallery pick are
    /// kept (by NPIC-ID) when they are still in the list.
    /// </summary>
    public partial class MainForm
    {
        private PillButton _btnRefreshAll;
        private bool _refreshing;

        private async void RefreshAllData()
        {
            if (_refreshing) return;
            if (_autoLoadCts != null)
            {
                SetStatus("The students are still loading. Refresh All Data again when they are loaded");
                return;
            }

            _refreshing = true;
            if (_btnRefreshAll != null) _btnRefreshAll.Enabled = false;
            UseWaitCursor = true;
            try
            {
                // Kept by ID: the students read again are new objects, and loading a list ends a Gallery pick.
                string currentId = _current == null ? null : _current.StudentId;
                List<string> selectedIds = _selection.Select(s => s.StudentId).ToList();
                HashSet<string> picked = _picked;
                List<Student> before = _loaded;
                string statusBefore = _lblStatus.Text;

                bool reloaded;
                if (LastSourceIsFile)
                {
                    ReloadLastFiles();
                    reloaded = !ReferenceEquals(_loaded, before);
                }
                else reloaded = await ReloadLastOnline();
                if (IsDisposed) return;

                await SyncSystemTags();   // "today" of earlier days off, "rfid" on every student with a card
                if (IsDisposed) return;
                UpdatePrintedStat();      // print history, student tags, RFID panel
                _dataFilter.Refresh();    // HasPhoto / Printed as they are now
                _students = _dataFilter.Apply(_loaded);
                if (reloaded && picked != null)
                {
                    _picked = picked;
                    _pickedFrom = _students;
                }
                RefreshDashboard();
                ApplyFilter();
                if (reloaded) KeepSelection(currentId, selectedIds);
                UpdateStudentInfo();
                UpdatePreview();          // new photos

                if (reloaded)
                    SetStatus(string.Format("Refreshed {0} student(s) from {1}, with their photos, print history and tags",
                        _loaded.Count, _source));
                else if (_lblStatus.Text == statusBefore)   // else the reason the list was not loaded again stays in view
                    SetStatus(_loaded.Count == 0
                        ? "Refreshed the photos, print history and tags. There is no student list to load again: use Import Students… (Ctrl+L)"
                        : "Refreshed the photos, print history and tags");
            }
            finally
            {
                _refreshing = false;
                if (!IsDisposed)
                {
                    if (_btnRefreshAll != null) _btnRefreshAll.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        /// <summary>Selects again, in the list read again, the students that were selected (by NPIC-ID).</summary>
        private void KeepSelection(string currentId, List<string> selectedIds)
        {
            var byId = new Dictionary<string, Student>(StringComparer.OrdinalIgnoreCase);
            foreach (Student s in _students)
            {
                string id = (s.StudentId ?? "").Trim();
                if (id.Length > 0 && !byId.ContainsKey(id)) byId[id] = s;
            }
            Func<string, Student> find = id =>
            {
                Student s;
                return id != null && byId.TryGetValue(id.Trim(), out s) ? s : null;
            };

            List<Student> selected = selectedIds.Select(find).Where(s => s != null).ToList();
            Student current = find(currentId) ?? selected.FirstOrDefault();
            if (current != null) SetSelection(current, selected);
        }
    }
}
