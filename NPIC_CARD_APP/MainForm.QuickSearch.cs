using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// "/" anywhere in the main window (but in a text box, where it is just typed) opens the Find Student popup
    /// (<see cref="StudentSearchForm"/>) over every loaded student. The student picked there is shown on the card page and
    /// selected to print, as picking a match under the card-page search does.
    /// </summary>
    public partial class MainForm
    {
        private StudentSearchForm _searchForm;   // the Find Student popup while it is open: the next phone scan goes to it

        /// <summary>True while the keyboard focus is in a place that takes typed text (text box, editable combo, grid cell editor…).</summary>
        private static bool IsTypingInText()
        {
            // GetFocus: MainForm.PhotoPaste.cs. FromChildHandle also finds the ComboBox of its inner edit box.
            Control c = Control.FromChildHandle(GetFocus());
            if (c == null) return false;
            if (c is TextBoxBase || c is UpDownBase) return true;
            var combo = c as ComboBox;
            if (combo != null) return combo.DropDownStyle != ComboBoxStyle.DropDownList;
            var grid = c as DataGridView;
            return grid != null && grid.IsCurrentCellInEditMode;
        }

        /// <summary>Opens the Find Student popup (with <paramref name="query"/> typed in); the student picked is previewed on the card page.</summary>
        private void ShowQuickSearch(string query = null)
        {
            ShowQuickSearch(query, null);
        }

        /// <param name="opened">Run on the popup before it is shown (a card scanned on the phone); null = nothing to add.</param>
        private void ShowQuickSearch(string query, Action<StudentSearchForm> opened)
        {
            if (!Visible || WindowState == FormWindowState.Minimized) return;

            IReadOnlyDictionary<string, string> cards = RfidSearch.Cards(_settings);
            Func<string, IList<Student>> search = q =>
            {
                if (string.IsNullOrEmpty(q)) return _students;
                string card = RfidSearch.QueryKey(q);
                return _students.Where(s => Matches(s, q) || SameName(s, q) || RfidSearch.Matches(cards, s.StudentId, card)).ToList();
            };

            Student picked;
            using (var form = new StudentSearchForm(search, _selection.ToList(), _students.Count, query))
            {
                if (opened != null) opened(form);
                // The Mobile App page may be left open (its QR code): the popup of a phone scan goes on top of it.
                Form owner = Application.OpenForms.OfType<MobileLinkForm>().FirstOrDefault(f => f.Visible);
                _searchForm = form;
                try
                {
                    if (form.ShowDialog(owner ?? this) != DialogResult.OK) return;
                }
                finally { _searchForm = null; }
                picked = form.Picked;
            }
            ShowFoundStudent(picked);
        }

        /// <summary>
        /// Group Message Reader → Find Student ›: the student with this name (from a Telegram message) on the card page. One
        /// student with that name is shown at once; none or several open Find Student with the name typed in, to pick one.
        /// </summary>
        private void FindStudentByName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return;
            List<Student> found = _students.Where(s => SameName(s, name)).ToList();
            if (found.Count == 1) ShowFoundStudent(found[0]);
            else ShowQuickSearch(name);
        }

        /// <summary>
        /// Group Message Reader → Copy SQL Script: for each name, the students with it, of every loaded record (the script
        /// replaces the SQL filter in use). Those whose whole name it is come alone; else those whose name holds it.
        /// </summary>
        private List<List<Student>> StudentsNamed(IList<string> names)
        {
            // The keys of the student list once, not once for every name: the message list holds many.
            var keys = _loaded.Select(s => new
            {
                Student = s, Kh = TelegramNameFinder.NameKey(s.NameKh), En = TelegramNameFinder.NameKey(s.NameEn)
            }).ToList();
            return names.Select(name =>
            {
                string q = TelegramNameFinder.NameKey(name);
                if (q.Length == 0) return new List<Student>();
                var found = keys.Where(k => k.Kh == q || k.En == q).ToList();
                if (found.Count == 0)
                    found = keys.Where(k => k.Kh.IndexOf(q, StringComparison.Ordinal) >= 0
                                         || k.En.IndexOf(q, StringComparison.Ordinal) >= 0).ToList();
                return found.Select(k => k.Student).ToList();
            }).ToList();
        }

        /// <summary>
        /// The Khmer or English name holds <paramref name="name"/>, spaces and zero-width spaces left out (a name typed in
        /// Telegram rarely has the same spacing as the student list), case ignored.
        /// </summary>
        private static bool SameName(Student s, string name)
        {
            string q = TelegramNameFinder.NameKey(name);
            if (q.Length == 0) return false;
            return TelegramNameFinder.NameKey(s.NameKh).IndexOf(q, StringComparison.Ordinal) >= 0
                || TelegramNameFinder.NameKey(s.NameEn).IndexOf(q, StringComparison.Ordinal) >= 0;
        }

        /// <summary>Shows <paramref name="picked"/> on the card page and selects it to print.</summary>
        private void ShowFoundStudent(Student picked)
        {
            if (picked == null || !_students.Contains(picked)) return;   // the list was reloaded meanwhile

            if (ListShown || DashboardShown || TelegramShown || CheckShown) _viewTabs.SelectedIndex = (int)MainView.Cards;

            // The card-page search or a Gallery pick may hide this student: show every student again, as Ctrl+F would find them.
            if (!_view.Contains(picked))
            {
                _picked = null;
                if (_txtSearch.TextLength > 0) _txtSearch.Clear();   // re-filters (ApplyFilter)
                else ApplyFilter();
            }

            // All tray slots taken: the student takes the place of the one shown now, instead of being refused.
            if (!_selection.Contains(picked) && _selection.Count >= MaxSelected) MoveTo(picked);
            else AddStudent(picked);
        }
    }
}
