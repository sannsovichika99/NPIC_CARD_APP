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

        /// <summary>Opens the Find Student popup; the student picked is previewed on the card page.</summary>
        private void ShowQuickSearch()
        {
            if (!Visible || WindowState == FormWindowState.Minimized) return;

            IReadOnlyDictionary<string, string> cards = RfidSearch.Cards(_settings);
            Func<string, IList<Student>> search = q =>
            {
                if (string.IsNullOrEmpty(q)) return _students;
                string card = RfidSearch.QueryKey(q);
                return _students.Where(s => Matches(s, q) || RfidSearch.Matches(cards, s.StudentId, card)).ToList();
            };

            Student picked;
            using (var form = new StudentSearchForm(search, _selection.ToList(), _students.Count))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                picked = form.Picked;
            }
            if (picked == null || !_students.Contains(picked)) return;   // the list was reloaded meanwhile

            if (ListShown || DashboardShown || TelegramShown) _viewTabs.SelectedIndex = (int)MainView.Cards;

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
