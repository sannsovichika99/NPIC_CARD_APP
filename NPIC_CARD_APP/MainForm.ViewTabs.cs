using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Customize Tabs, the button beside Cards | Students | Dashboard | Telegram | Card Check | Settings: a menu to choose
    /// which of these tabs show (<see cref="AppSettings.HiddenTabs"/>). Cards always shows. A hidden view still opens from its
    /// menu command or shortcut, and its tab then shows until another view is opened.
    /// </summary>
    public partial class MainForm
    {
        private const string IcoCustomize = "\uE9E9";   // Equalizer (sliders), in Segoe Fluent Icons and MDL2 Assets

        /// <summary>Tab captions (English), in the order of <see cref="MainView"/>.</summary>
        private static readonly string[] ViewTabNames = { "Cards", "Students", "Dashboard", "Telegram", "Card Check", "Settings" };

        /// <summary>Icons of the tabs, in the same order.</summary>
        private static readonly string[] ViewTabGlyphs =
        {
            "\uE779", Theme.IcoPeople, Theme.IcoChart, Theme.IcoSend, Theme.IcoPhone, Theme.IcoSettings   // E779: ContactInfo (an ID card)
        };

        private Control BuildCustomizeTabsButton()
        {
            var button = (PillButton)MakeButton("Customize Tabs", PillKind.Ghost, (s, e) => ShowTabsMenu((Control)s),
                "Customize Tabs: choose which tabs show here. A hidden view still opens from its menu or shortcut");
            button.Glyph = IcoCustomize;
            button.ShowText = false;   // icon only: the caption stays its accessible name
            button.Padding = new Padding(7, 0, 7, 0);
            button.MinimumSize = new Size(36, 36);
            button.Margin = new Padding(6, 0, 0, 0);
            button.Anchor = AnchorStyles.Right;
            return button;
        }

        /// <summary>The tabs with a check mark on those shown. It stays open while tabs are ticked; Esc or a click outside closes it.</summary>
        private void ShowTabsMenu(Control button)
        {
            ContextMenuStrip menu = ThemedMenu.Create();
            menu.ShowCheckMargin = true;
            menu.Items.Add(ThemedMenu.Header(Lang.T("Show these tabs")));

            var items = new Dictionary<MainView, ToolStripMenuItem>();
            Action refresh = () =>
            {
                HashSet<MainView> hidden = HiddenTabs();
                foreach (KeyValuePair<MainView, ToolStripMenuItem> p in items) p.Value.Checked = !hidden.Contains(p.Key);
            };
            foreach (MainView view in Enum.GetValues(typeof(MainView)))
            {
                MainView chosen = view;
                items[view] = ThemedMenu.Item(Lang.T(ViewTabNames[(int)view]), () =>
                {
                    HashSet<MainView> hidden = HiddenTabs();
                    if (!hidden.Remove(chosen)) hidden.Add(chosen);
                    SetHiddenTabs(hidden);
                    refresh();
                }, view != MainView.Cards);   // Cards is where every view goes back to: always shown
                menu.Items.Add(items[view]);
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(ThemedMenu.Item(Lang.T("Show All Tabs"), () => { SetHiddenTabs(new HashSet<MainView>()); refresh(); }));
            refresh();

            menu.Closing += (s, e) => { if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true; };
            menu.Closed += (s, e) => BeginInvoke((Action)menu.Dispose);
            menu.Show(button, new Point(button.Width, button.Height + 2), ToolStripDropDownDirection.BelowLeft);
        }

        /// <summary>The tabs hidden in the settings; names it does not know are skipped, and Cards is never hidden.</summary>
        private HashSet<MainView> HiddenTabs()
        {
            var hidden = new HashSet<MainView>();
            foreach (string name in (_settings.HiddenTabs ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                MainView view;
                if (Enum.TryParse(name.Trim(), out view) && Enum.IsDefined(typeof(MainView), view) && view != MainView.Cards) hidden.Add(view);
            }
            return hidden;
        }

        /// <summary>Hides these tabs and saves the choice. When the view shown now is one of them, the cards are shown instead.</summary>
        private void SetHiddenTabs(HashSet<MainView> hidden)
        {
            _settings.HiddenTabs = string.Join(";", hidden.OrderBy(v => (int)v).Select(v => v.ToString()));
            if (hidden.Contains(CurrentView)) _viewTabs.SelectedIndex = (int)MainView.Cards;
            ApplyHiddenTabs();
            SaveSettings(false);
        }

        /// <summary>Shows or hides the tabs as set in the settings (at start, after a change and after Import Settings…).</summary>
        private void ApplyHiddenTabs()
        {
            _viewTabs.SetHidden(HiddenTabs().Select(v => (int)v));
        }
    }
}
