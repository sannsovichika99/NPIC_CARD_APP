using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Data › Data Workspaces… (Ctrl+Shift+W): lists the data prefixes (<see cref="DataWorkspace"/>), creates a new one,
    /// switches to another one or deletes one. Creating or switching closes the page with <see cref="NextWorkspace"/> set;
    /// the main window then restarts the app in that workspace.
    /// </summary>
    public class WorkspaceForm : ModalForm
    {
        private readonly ListBox _list;
        private readonly Label _lblInfo;
        private readonly Button _btnSwitch, _btnDelete;
        private readonly Dictionary<string, string> _details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The workspace to restart in ("" = default), or null to stay.</summary>
        public string NextWorkspace { get; private set; }

        public WorkspaceForm()
        {
            Text = "Data Workspaces";
            Subtitle = "Each prefix keeps its own students, photos, designs, print history and backups";
            Glyph = Theme.IcoDatabase;
            KeyPreview = true;
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size = new Size(Math.Min(720, work.Width), Math.Min(540, work.Height));
            MinimumSize = new Size(Math.Min(560, work.Width), Math.Min(420, work.Height));

            _lblInfo = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = 58, BackColor = Theme.Surface, ForeColor = Theme.TextSoft,
                UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(22, 6, 22, 0), AutoEllipsis = true,
                Text = Lang.F("In use: {0}", Lang.T(DataWorkspace.DisplayName(DataWorkspace.Active))) + "\n" + DataWorkspace.DataFolder
            };

            _list = new ListBox
            {
                Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 52, IntegralHeight = false,
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextMain
            };
            _list.DrawItem += DrawItem;
            _list.SelectedIndexChanged += (s, e) => UpdateButtons();
            _list.DoubleClick += (s, e) => SwitchToSelected();
            var listHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 4, 16, 8), BackColor = Theme.Surface };
            listHost.Controls.Add(_list);

            var footer = ModalUi.Footer();
            Button btnClose = ModalUi.Button("Close", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            _btnSwitch = ModalUi.Button("Switch", PillKind.Primary, (s, e) => SwitchToSelected());
            Button btnNew = ModalUi.Button("New Prefix…", PillKind.Secondary, (s, e) => CreateNew());
            _btnDelete = ModalUi.Button("Delete", PillKind.Secondary, (s, e) => DeleteSelected());
            Button btnOpen = ModalUi.Button("Open Folder", PillKind.Ghost, (s, e) => OpenSelectedFolder());
            footer.Controls.Add(btnClose);    // first added = rightmost
            footer.Controls.Add(_btnSwitch);
            footer.Controls.Add(btnNew);
            footer.Controls.Add(_btnDelete);
            footer.Controls.Add(btnOpen);

            Controls.Add(listHost);
            Controls.Add(_lblInfo);
            Controls.Add(footer);
            CancelButton = btnClose;

            Reload(DataWorkspace.Active);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _list.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.N: CreateNew(); return true;
                case Keys.Enter: if (_list.Focused) { SwitchToSelected(); return true; } break;
                case Keys.Delete: if (_list.Focused) { DeleteSelected(); return true; } break;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private string Selected { get { return _list.SelectedItem as string; } }

        private static bool IsActive(string name)
        {
            return string.Equals(name ?? "", DataWorkspace.Active, StringComparison.OrdinalIgnoreCase);
        }

        private void Reload(string select)
        {
            _details.Clear();
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (string name in DataWorkspace.List())
            {
                _details[name] = DataWorkspace.Describe(name);
                _list.Items.Add(name);
            }
            _list.EndUpdate();
            int index = 0;
            for (int i = 0; i < _list.Items.Count; i++)
                if (string.Equals((string)_list.Items[i], select ?? "", StringComparison.OrdinalIgnoreCase)) index = i;
            if (_list.Items.Count > 0) _list.SelectedIndex = index;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            string name = Selected;
            _btnSwitch.Enabled = name != null && !IsActive(name);
            _btnDelete.Enabled = name != null && !DataWorkspace.IsDefault(name) && !IsActive(name);
        }

        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            string name = (string)_list.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool active = IsActive(name);
            Graphics g = e.Graphics;
            Rectangle r = e.Bounds;

            using (var back = new SolidBrush(selected ? Theme.AccentSoft : Theme.Surface))
                g.FillRectangle(back, r);
            using (var line = new Pen(Theme.GridLine))
                g.DrawLine(line, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);

            int x = r.Left + 12;
            string title = Lang.T(DataWorkspace.DisplayName(name));
            using (var bold = new Font(_list.Font.FontFamily, 10f, FontStyle.Bold))
            {
                var titleRect = new Rectangle(x, r.Top + 6, r.Width - 24, 22);
                const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                              TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, title, bold, titleRect, Theme.TextMain, flags);
                if (active)
                {
                    int w = TextRenderer.MeasureText(g, title, bold, titleRect.Size, flags).Width;
                    string badge = Lang.T("In use");
                    Size bs = TextRenderer.MeasureText(badge, _list.Font);
                    var badgeRect = new Rectangle(x + w + 8, r.Top + 8, bs.Width + 14, 18);
                    using (var path = Theme.RoundRect(badgeRect, 9f))
                    using (var fill = new SolidBrush(Theme.Accent))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        g.FillPath(fill, path);
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
                    }
                    TextRenderer.DrawText(g, badge, _list.Font, badgeRect, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
            }

            string detail;
            _details.TryGetValue(name, out detail);
            TextRenderer.DrawText(g, detail ?? "", _list.Font, new Rectangle(x, r.Top + 28, r.Width - 24, 18), Theme.TextSoft,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis);
        }

        private void SwitchToSelected()
        {
            string name = Selected;
            if (name == null || IsActive(name)) return;
            string text = Lang.F("Switch to the data workspace \"{0}\"?", Lang.T(DataWorkspace.DisplayName(name))) + "\n\n" +
                Lang.T("Card Studio restarts and opens that workspace's students, photos and designs. Your work here is saved and " +
                       "comes back when you switch back.");
            if (AppDialog.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            NextWorkspace = name;
            DialogResult = DialogResult.OK;
        }

        private void CreateNew()
        {
            string name;
            bool copySetup;
            if (!NewWorkspacePrompt.Ask(this, out name, out copySetup)) return;
            try
            {
                DataWorkspace.Create(name, copySetup ? DataWorkspace.Active : null);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is InvalidOperationException || ex is InvalidDataException)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            NextWorkspace = name;   // a new workspace opens Import Students on its first start (DataWorkspace.ConsumeNewFlag)
            DialogResult = DialogResult.OK;
        }

        private void DeleteSelected()
        {
            string name = Selected;
            if (name == null || DataWorkspace.IsDefault(name) || IsActive(name)) return;
            string text = Lang.F("Delete the data workspace \"{0}\" and all its data?", name) + "\n\n" +
                DataWorkspace.FolderOf(name) + "\n\n" +
                Lang.T("Its settings, student list, photos, card designs, print history and backups in this folder are deleted " +
                       "for good. Photo, CSV or Excel folders chosen outside it are not touched.");
            if (AppDialog.Show(this, text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                DataWorkspace.Delete(name);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            Reload(DataWorkspace.Active);
        }

        private void OpenSelectedFolder()
        {
            string folder = DataWorkspace.FolderOf(Selected ?? DataWorkspace.Active);
            try
            {
                Directory.CreateDirectory(folder);
                Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception)
            {
                AppDialog.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    /// <summary>New Prefix…: the prefix name, and whether to copy the printer and card setup of the workspace in use.</summary>
    internal sealed class NewWorkspacePrompt : ModalForm
    {
        private readonly TextBox _txtName;
        private readonly CheckBox _chkCopy;
        private readonly Label _lblError;

        private NewWorkspacePrompt()
        {
            Text = "New Data Prefix";
            Subtitle = "Start a new, empty set of student data";
            Glyph = Theme.IcoDatabase;
            Resizable = false;
            ClientSize = new Size(500, 320);

            var label = new Label
            {
                Dock = DockStyle.Top, Height = 24, Text = "Prefix name (e.g. 2026, Batch-A)", ForeColor = Theme.TextSoft,
                BackColor = Theme.Surface
            };
            _txtName = new TextBox
            {
                Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, MaxLength = DataWorkspace.MaxNameLength,
                Font = new Font(CardFonts.UI, 10.5f)
            };
            _txtName.TextChanged += (s, e) => _lblError.Text = "";
            _lblError = new Label
            {
                Dock = DockStyle.Top, Height = 26, ForeColor = Theme.Danger, BackColor = Theme.Surface, UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _chkCopy = new CheckBox
            {
                Dock = DockStyle.Top, Height = 28, Checked = true, BackColor = Theme.Surface,
                Text = Lang.F("Copy printer and card setup from \"{0}\"", Lang.T(DataWorkspace.DisplayName(DataWorkspace.Active)))
            };
            var note = new Label
            {
                Dock = DockStyle.Top, Height = 58, ForeColor = Theme.TextSoft, BackColor = Theme.Surface, UseMnemonic = false,
                Text = "Card designs, card text, theme and SQL scripts come along. Students, photos, print history and RFID cards " +
                       "do not: Card Studio restarts in the new prefix and opens Import Students so you can load the data again."
            };

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 0), BackColor = Theme.Surface };
            // Docked to the top in reverse add order: the last added sits highest.
            body.Controls.Add(note);
            body.Controls.Add(_chkCopy);
            body.Controls.Add(_lblError);
            body.Controls.Add(_txtName);
            body.Controls.Add(label);

            var footer = ModalUi.Footer();
            Button ok = ModalUi.Button("Create & Restart", PillKind.Primary, (s, e) => TryAccept());
            Button cancel = ModalUi.Button("Cancel", PillKind.Secondary, (s, e) => DialogResult = DialogResult.Cancel);
            footer.Controls.Add(ok);
            footer.Controls.Add(cancel);

            Controls.Add(body);
            Controls.Add(footer);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _txtName.Focus();
        }

        private void TryAccept()
        {
            string name = _txtName.Text.Trim();
            string error = DataWorkspace.Validate(name);
            if (error == null && DataWorkspace.Exists(name)) error = Lang.F("The prefix \"{0}\" exists already.", name);
            if (error != null)
            {
                _lblError.Text = Lang.T(error);
                _txtName.Focus();
                _txtName.SelectAll();
                return;
            }
            _txtName.Text = name;
            DialogResult = DialogResult.OK;
        }

        /// <summary>False when cancelled.</summary>
        public static bool Ask(IWin32Window owner, out string name, out bool copySetup)
        {
            using (var form = new NewWorkspacePrompt())
            {
                bool ok = form.ShowDialog(owner) == DialogResult.OK;
                name = ok ? form._txtName.Text : null;
                copySetup = ok && form._chkCopy.Checked;
                return ok;
            }
        }
    }
}
