using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NPIC_CARD_APP.Rendering;

namespace NPIC_CARD_APP.Services
{
    /// <summary>
    /// The clothes pictures uploaded on Edit Photo or Add Clothes to Photos, kept in <see cref="AppSettings.ClothesFolder"/>
    /// (inside the data folder, so they are in backups and belong to the data workspace).
    /// </summary>
    internal static class ClothesLibrary
    {
        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif" };

        /// <summary>File names of the clothes, sorted; empty when there are none or the folder cannot be read.</summary>
        public static List<string> List()
        {
            try
            {
                if (!Directory.Exists(AppSettings.ClothesFolder)) return new List<string>();
                return Directory.GetFiles(AppSettings.ClothesFolder)
                    .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .Select(Path.GetFileName)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception) { return new List<string>(); }
        }

        /// <summary>Fills a drop-down with "(No clothes)" and the clothes, and chooses <paramref name="select"/> when it is there.</summary>
        public static void Fill(ComboBox combo, string select)
        {
            List<string> names = List();
            combo.Items.Clear();
            combo.Items.Add(Lang.T("(No clothes)"));
            foreach (string n in names) combo.Items.Add(n);
            int index = select == null ? -1 : names.FindIndex(n => string.Equals(n, select, StringComparison.OrdinalIgnoreCase));
            combo.SelectedIndex = index + 1;
        }

        /// <summary>The file name chosen in a drop-down filled by <see cref="Fill"/>, or null for "(No clothes)".</summary>
        public static string Chosen(ComboBox combo)
        {
            return combo.SelectedIndex > 0 ? combo.SelectedItem as string : null;
        }

        /// <summary>
        /// Upload…: asks for a picture and copies it into the Clothes folder (a new name when another file has its name).
        /// Returns its file name, or null when nothing was added (cancelled, or an error that was shown).
        /// </summary>
        public static string Upload(IWin32Window owner, string caption)
        {
            string source;
            using (var dlg = new OpenFileDialog
            {
                Title = Lang.T("Choose a picture of clothes"),
                Filter = Lang.T("Pictures") + " (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
                RestoreDirectory = true
            })
            {
                if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
                source = dlg.FileName;
            }

            try
            {
                using (BackgroundRemover.Load(source)) { }   // is it a picture at all?

                string folder = AppSettings.ClothesFolder;
                Directory.CreateDirectory(folder);
                string name = Path.GetFileName(source);
                string target = Path.Combine(folder, name);
                if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) return name;

                string stem = Path.GetFileNameWithoutExtension(source), ext = Path.GetExtension(source);
                for (int n = 2; File.Exists(target); n++)
                {
                    name = stem + " (" + n + ")" + ext;
                    target = Path.Combine(folder, name);
                }
                File.Copy(source, target);
                return name;
            }
            catch (Exception ex)
            {
                AppDialog.Show(owner, "Could not add the clothes:\n\n" + ex.Message, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        /// <summary>Asks, then deletes a clothes picture. True when it was deleted.</summary>
        public static bool Delete(IWin32Window owner, string name, string caption)
        {
            if (AppDialog.Show(owner, "Delete " + name + " from the clothes list?", caption,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            try
            {
                File.Delete(Path.Combine(AppSettings.ClothesFolder, name));
                return true;
            }
            catch (Exception ex)
            {
                AppDialog.Show(owner, "Could not delete the clothes:\n\n" + ex.Message, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        /// <summary>True when the picture has see-through pixels (a cut-out PNG), read on a coarse grid.</summary>
        public static bool HasTransparency(string name)
        {
            try
            {
                using (Bitmap bmp = BackgroundRemover.Load(Path.Combine(AppSettings.ClothesFolder, name)))
                {
                    int stepX = Math.Max(1, bmp.Width / 24), stepY = Math.Max(1, bmp.Height / 24);
                    for (int y = 0; y < bmp.Height; y += stepY)
                        for (int x = 0; x < bmp.Width; x += stepX)
                            if (bmp.GetPixel(x, y).A < 250) return true;
                }
            }
            catch (Exception) { }
            return false;
        }
    }
}
