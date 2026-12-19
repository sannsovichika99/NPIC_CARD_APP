using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Rendering;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Card › Upload Photos: copies photos from anywhere on the PC (a USB stick, Downloads, a camera card) into the Photo
    /// Folder as {StudentId}.jpg / .png, for the selected student or for many students at once. A photo that is replaced is
    /// moved to "_replaced\" with the time in its name (as the phone app does), so nothing is lost; the clothes are added to
    /// new photos when that is turned on.
    /// </summary>
    public partial class MainForm
    {
        private static readonly string[] UploadExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };

        /// <summary>
        /// A photo is being checked or copied on a worker thread (the window stays responsive meanwhile); a second upload
        /// waits until it is done.
        /// </summary>
        private bool _photoUploadBusy;

        /// <summary>False (and says so in the status bar) while another upload is running; otherwise marks one as running.</summary>
        private bool BeginPhotoUpload()
        {
            if (_photoUploadBusy)
            {
                SetStatus(Lang.T("Photos are still being uploaded"));
                return false;
            }
            _photoUploadBusy = true;
            return true;
        }

        private static string UploadFilter
        {
            get { return Lang.T("Photos") + " (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"; }
        }

        /// <summary>Card menu › Upload Photos: one photo for the selected student, or many named by StudentId.</summary>
        private ToolStripMenuItem BuildUploadPhotosMenu()
        {
            ToolStripMenuItem menu = ThemedMenu.SubMenu("Upload Photos");
            menu.Padding = new Padding(0, 3, 0, 3);
            menu.ToolTipText = "Copy photos from this PC (USB stick, Downloads, camera card) into the photo folder";
            Image icon = MenuIcon(Theme.IcoUpload);
            if (icon != null)
            {
                menu.Image = icon;
                menu.ImageScaling = ToolStripItemImageScaling.None;
            }
            var drop = (ToolStripDropDownMenu)menu.DropDown;
            drop.ShowImageMargin = true;
            drop.ShowItemToolTips = true;
            drop.Renderer = ThemedMenu.BarRenderer();
            drop.Padding = new Padding(2, 6, 2, 6);

            AddCommand(menu, "Photo for Selected Student…", Theme.IcoPhoto, UploadStudentPhoto, "Ctrl+Shift+U",
                "Choose a picture file and save it as the selected student's photo; the card shows it straight away. " +
                "A photo it replaces is kept in _replaced. You can also drop a photo on the window (Ctrl+Shift+U)");
            AddCommand(menu, "Paste Photo", IcoPaste, () => PastePhotoFromClipboard(true), "Ctrl+V",
                "Use the copied picture (a screenshot, Copy image in a browser) or copied photo files as the selected " +
                "student's photo, saved as it is. A photo it replaces is kept in _replaced (Ctrl+V)");
            AddCommand(menu, "Many Photos…", Theme.IcoMultiSelect, UploadManyPhotos, null,
                "Choose many picture files named {StudentId}.jpg / .png and copy them all into the photo folder. " +
                "Photos they replace are kept in _replaced");
            menu.DropDownItems.Add(new ToolStripSeparator());
            AddCommand(menu, "Original Photo for Selected Student…", Theme.IcoHistory, UploadOriginalPhoto, null,
                "Replace the untouched photo in _original that Edit Photo, Remove Background, Add Clothes and Restore Original " +
                "start from. The edited card photo is kept; you can redo the edit from the new original");
            return menu;
        }

        /// <summary>Upload Photos › Photo for Selected Student: a picture file becomes the current student's photo.</summary>
        private void UploadStudentPhoto()
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            Student s = CurrentStudent();
            string file = PickPhotoFile(s, "Upload photo for {0}");
            if (file != null) UploadPhotoFile(s, file, false);
        }

        /// <summary>Upload Photos › Original Photo for Selected Student (see <see cref="UploadOriginalFile"/>).</summary>
        private void UploadOriginalPhoto()
        {
            Student s = CurrentStudent();
            string file = PickPhotoFile(s, "Upload original photo for {0}");
            if (file != null) UploadOriginalFile(s, file, false);
        }

        /// <summary>
        /// <paramref name="file"/> becomes the card photo of <paramref name="s"/> (asking before replacing one; the old photo
        /// moves to "_replaced\"). Used by the menu and by a photo dropped on the window. <paramref name="asIs"/> (a dropped
        /// photo): saved exactly as it is, without the clothes added automatically.
        /// </summary>
        private async void UploadPhotoFile(Student s, string file, bool asIs)
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            string id, folder;
            if (!PrepareUpload(s, out id, out folder) || !BeginPhotoUpload()) return;
            try
            {
                if (!await IsReadablePhotoAsync(file)) return;
                if (CardRenderer.FindPhoto(folder, id) != null &&
                    AppDialog.Show(this, Lang.F("{0} has a photo already. Replace it with the new one?\n\nThe old photo is kept in {1}.",
                            Describe(s), MobileLinkServer.ReplacedFolderName),
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                bool replaced = false;
                string saved = await Task.Run(() => SaveUploadedPhoto(file, folder, id, true, !asIs, out replaced));
                UpdatePreview();
                SetStatus(Lang.F("Photo uploaded for {0}: {1}", Describe(s), Path.GetFileName(saved)) +
                          (replaced ? "  " + Lang.F("(old photo kept in {0})", MobileLinkServer.ReplacedFolderName) : "") +
                          (asIs ? "" : "  " + Lang.T("Ctrl+R edits it.")));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowError(ex);
            }
            finally { _photoUploadBusy = false; }
        }

        /// <summary>
        /// <paramref name="file"/> becomes the untouched photo of <paramref name="s"/> in "_original\" that Edit Photo, Remove
        /// Background, Add Clothes and Restore Original start from; the old original moves to "_replaced\". The card photo is
        /// kept (it may be an edit), and Edit Photo is offered to redo it from the new original; a student with no card photo
        /// yet gets the file as card photo too. <paramref name="asIs"/> (a dropped photo): no clothes added and Edit Photo is
        /// not offered.
        /// </summary>
        private async void UploadOriginalFile(Student s, string file, bool asIs)
        {
            string id, folder;
            if (!PrepareUpload(s, out id, out folder) || !BeginPhotoUpload()) return;
            bool hasCard;
            string saved = null;
            bool replaced = false;
            try
            {
                if (!await IsReadablePhotoAsync(file)) return;
                hasCard = CardRenderer.FindPhoto(folder, id) != null;
                if (BackgroundRemovalForm.FindOriginal(folder, id) != null &&
                    AppDialog.Show(this, Lang.F("{0} has an original photo already. Replace it with the new one?\n\nThe old original is kept in {1}; " +
                                                "the photo on the card is not changed.", Describe(s), MobileLinkServer.ReplacedFolderName),
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;

                await Task.Run(() =>
                {
                    replaced = SaveOriginalPhoto(file, folder, id, out saved);
                    if (!hasCard)
                    {
                        // Nothing on the card yet: the photo is the card photo too (the clothes, when on, start from the original).
                        bool unused;
                        saved = SaveUploadedPhoto(file, folder, id, false, !asIs, out unused);
                    }
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShowError(ex);
                return;
            }
            finally { _photoUploadBusy = false; }

            UpdatePreview();
            SetStatus(Lang.F("Original photo uploaded for {0}: {1}", Describe(s), Path.GetFileName(saved)) +
                      (replaced ? "  " + Lang.F("(old photo kept in {0})", MobileLinkServer.ReplacedFolderName) : ""));
            if (hasCard && !asIs &&
                AppDialog.Show(this, Lang.F("The original photo of {0} is uploaded. The card still shows the old photo.\n\n" +
                                            "Open Edit Photo now to make the card photo from the new original?", Describe(s)),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                EditPhoto();
        }

        /// <summary>
        /// A student to upload for, their file-name-safe StudentId and the photo folder; false (after saying why) when any is
        /// missing. Asks nothing once the folder exists, so calling it again is cheap.
        /// </summary>
        private bool PrepareUpload(Student s, out string id, out string folder)
        {
            id = folder = null;
            if (s == null)
            {
                AppDialog.Show(this, "Search for a student first (Ctrl+F).", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            id = (s.StudentId ?? "").Trim();
            if (id.Length == 0 || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                AppDialog.Show(this, Lang.F("The StudentId \"{0}\" cannot be used as a file name, so no photo can be saved for it.", id),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            folder = PhotoFolderForUpload();
            return folder != null;
        }

        /// <summary>The picture file chosen for <paramref name="s"/>; null when cancelled. <paramref name="title"/>: {0} = the student.</summary>
        private string PickPhotoFile(Student s, string title)
        {
            string id, folder;
            if (!PrepareUpload(s, out id, out folder)) return null;
            using (var dlg = new OpenFileDialog { Title = Lang.F(title, Describe(s)), Filter = UploadFilter })
                return dlg.ShowDialog(this) == DialogResult.OK ? dlg.FileName : null;
        }

        /// <summary>
        /// True when <paramref name="file"/> opens as a picture; otherwise says why and returns false. The picture is read on
        /// a worker thread (a large camera photo takes a moment), so the window keeps painting.
        /// </summary>
        private async Task<bool> IsReadablePhotoAsync(string file)
        {
            string error = await Task.Run(() => UnreadablePhoto(file));
            if (error == null) return true;
            AppDialog.Show(this, Lang.T("This file is not a photo that can be read:") + " " + Path.GetFileName(file) + "\n\n" + error,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        /// <summary>
        /// Upload Photos › Many Photos: picture files named {StudentId}.jpg / .png copied into the photo folder. Files not
        /// named after a loaded student, and students who have a photo already, are asked about once each.
        /// </summary>
        private void UploadManyPhotos()
        {
            if (PhotoFolderForUpload() == null) return;
            using (var dlg = new OpenFileDialog
            {
                Title = Lang.T("Upload photos named {StudentId}.jpg / .png"), Filter = UploadFilter, Multiselect = true
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) UploadPhotoFiles(dlg.FileNames, false);
            }
        }

        /// <summary>
        /// Picture files named {StudentId}.jpg / .png copied into the photo folder (Many Photos…, or several photos dropped on
        /// the window). Files not named after a loaded student, and students who have a photo already, are asked about once.
        /// </summary>
        /// <param name="asIs">Dropped photos: saved exactly as they are, without the clothes added automatically.</param>
        private async void UploadPhotoFiles(string[] files, bool asIs)
        {
            if (!Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            string folder = PhotoFolderForUpload();
            if (folder == null || !BeginPhotoUpload()) return;
            try { await UploadPhotoFilesCore(files, asIs, folder); }
            finally { _photoUploadBusy = false; }
        }

        private async Task UploadPhotoFilesCore(string[] files, bool asIs, string folder)
        {
            // One file per StudentId: the first one picked wins, the others are skipped.
            var byId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var skipped = new List<string>();
            foreach (string file in files)
            {
                string id = Path.GetFileNameWithoutExtension(file).Trim();
                if (!UploadExtensions.Contains(Path.GetExtension(file).ToLowerInvariant()) || id.Length == 0)
                    skipped.Add(Path.GetFileName(file) + " — " + Lang.T("not a .jpg / .png / .bmp photo"));
                else if (byId.ContainsKey(id))
                    skipped.Add(Path.GetFileName(file) + " — " + Lang.T("another file has the same StudentId"));
                else
                    byId.Add(id, file);
            }

            var known = new HashSet<string>(_loaded.Select(st => (st.StudentId ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
            List<string> unknown = byId.Keys.Where(id => !known.Contains(id)).ToList();
            if (unknown.Count > 0)
            {
                string list = string.Join(", ", unknown.Take(8)) + (unknown.Count > 8 ? ", …" : "");
                DialogResult answer = AppDialog.Show(this,
                    Lang.F("{0} file(s) are not named after a loaded student:\n{1}\n\nCopy them anyway?", unknown.Count, list),
                    Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.No)
                    foreach (string id in unknown)
                    {
                        skipped.Add(Path.GetFileName(byId[id]) + " — " + Lang.T("no loaded student has this StudentId"));
                        byId.Remove(id);
                    }
            }

            List<string> existing = byId.Keys.Where(id => CardRenderer.FindPhoto(folder, id) != null).ToList();
            if (existing.Count > 0)
            {
                DialogResult answer = AppDialog.Show(this,
                    Lang.F("{0} student(s) have a photo already. Replace their photos with the new ones?\n\n" +
                           "Yes: replace them (the old photos are kept in {1}).\nNo: keep the old photos and skip those files.",
                        existing.Count, MobileLinkServer.ReplacedFolderName),
                    Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.No)
                    foreach (string id in existing)
                    {
                        skipped.Add(Path.GetFileName(byId[id]) + " — " + Lang.T("has a photo already"));
                        byId.Remove(id);
                    }
            }
            if (byId.Count == 0 && skipped.Count == 0) return;

            // Copied on a worker thread: the window stays responsive and the status bar counts the photos.
            int saved = 0, replaced = 0, total = byId.Count;
            List<KeyValuePair<string, string>> work = byId.ToList();
            var failed = new List<string>();
            IProgress<int> progress = new Progress<int>(done =>
                SetStatus(Lang.F("Uploading photos… {0} / {1}", done, total)));
            progress.Report(0);
            await Task.Run(() =>
            {
                for (int i = 0; i < work.Count; i++)
                {
                    KeyValuePair<string, string> pair = work[i];
                    if (UnreadablePhoto(pair.Value) != null)
                        failed.Add(Path.GetFileName(pair.Value) + " — " + Lang.T("not a photo that can be read"));
                    else
                    {
                        try
                        {
                            bool wasReplaced;
                            SaveUploadedPhoto(pair.Value, folder, pair.Key, true, !asIs, out wasReplaced);
                            saved++;
                            if (wasReplaced) replaced++;
                        }
                        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                        {
                            failed.Add(Path.GetFileName(pair.Value) + " — " + ex.Message);
                        }
                    }
                    progress.Report(i + 1);
                }
            });
            skipped.AddRange(failed);

            if (saved > 0) UpdatePreview();
            string summary = Lang.F("{0} photo(s) uploaded to {1}.", saved, folder);
            if (replaced > 0) summary += "\n" + Lang.F("{0} old photo(s) kept in {1}.", replaced, MobileLinkServer.ReplacedFolderName);
            SetStatus(summary.Replace("\n", "  "));
            if (skipped.Count > 0)
            {
                summary += "\n\n" + Lang.F("{0} file(s) skipped:", skipped.Count) + "\n" + string.Join("\n", skipped.Take(15)) +
                           (skipped.Count > 15 ? "\n…" : "");
                AppDialog.Show(this, summary, Text, MessageBoxButtons.OK,
                    saved > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// The photo folder to upload into: the default one is created when it is missing; a chosen folder that is gone
        /// asks for another one. Null when there is none.
        /// </summary>
        private string PhotoFolderForUpload()
        {
            string folder = string.IsNullOrWhiteSpace(_settings.PhotoFolder) ? AppSettings.DefaultPhotoFolder : _settings.PhotoFolder;
            if (Directory.Exists(folder)) return folder;
            if (AppSettings.IsDefaultPhotoFolder(folder) && AppSettings.TryCreate(folder)) return folder;

            if (AppDialog.Show(this, Lang.F("The photo folder is missing:\n{0}\n\nChoose another one now?", folder), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return null;
            ChoosePhotoFolder();
            folder = _settings.PhotoFolder;
            return !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder) ? folder : null;
        }

        /// <summary>Null when <paramref name="path"/> opens as a picture; otherwise why not. The file is not locked.</summary>
        private static string UnreadablePhoto(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image img = Image.FromStream(fs, false, true))
                    return img.Width > 0 && img.Height > 0 ? null : Lang.T("The picture is empty.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                                       ex is OutOfMemoryException)   // GDI+ says OutOfMemory for a file that is no picture
            {
                return ex is OutOfMemoryException ? Lang.T("The file is damaged or not a picture.") : ex.Message;
            }
        }

        /// <summary>
        /// Copies <paramref name="source"/> to {id}.jpg / .png / .bmp in <paramref name="folder"/>. The student's current photo
        /// (and with <paramref name="replaceOriginal"/> its Remove Background original) is moved to "_replaced\" first.
        /// Returns the saved file, the dressed one when the clothes were added (only with <paramref name="autoDress"/>).
        /// </summary>
        private static string SaveUploadedPhoto(string source, string folder, string id, bool replaceOriginal, bool autoDress,
                                                out bool replaced)
        {
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext == ".jpeg") ext = ".jpg";
            string target = Path.Combine(folder, id + ext);
            string temp = target + ".uploading";
            File.Copy(source, temp, true);   // first: the source may be the very photo that is moved away below
            try
            {
                replaced = MoveToReplaced(folder, id, true, replaceOriginal) > 0;
                File.Move(temp, target);
            }
            catch
            {
                try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
            if (!autoDress) return target;
            return PhotoDresser.TryAutoDress(folder, id) ?? target;   // clothes on new photos, when turned on
        }

        /// <summary>
        /// Copies <paramref name="source"/> to "_original\{id}.jpg / .png / .bmp"; the old original moves to "_replaced\" first.
        /// The card photo is not touched. Returns true when an old original was replaced; <paramref name="target"/> is the new file.
        /// </summary>
        private static bool SaveOriginalPhoto(string source, string folder, string id, out string target)
        {
            string dir = Path.Combine(folder, BackgroundRemovalForm.BackupFolderName);
            Directory.CreateDirectory(dir);
            string ext = Path.GetExtension(source).ToLowerInvariant();
            if (ext == ".jpeg") ext = ".jpg";
            target = Path.Combine(dir, id + ext);
            string temp = target + ".uploading";
            File.Copy(source, temp, true);   // first: the source may be the very original that is moved away below
            try
            {
                bool replaced = MoveToReplaced(folder, id, false, true) > 0;
                File.Move(temp, target);
                return replaced;
            }
            catch
            {
                try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        /// <summary>
        /// Moves {id}.* of the photo folder (<paramref name="cardPhoto"/>) and of "_original\" (<paramref name="originalPhoto"/>)
        /// to "_replaced\" with the time in the name; returns how many.
        /// </summary>
        private static int MoveToReplaced(string folder, string id, bool cardPhoto, bool originalPhoto)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string replaced = Path.Combine(folder, MobileLinkServer.ReplacedFolderName);
            string original = Path.Combine(folder, BackgroundRemovalForm.BackupFolderName);
            int moved = 0;
            var dirs = new List<string>();
            if (cardPhoto) dirs.Add(folder);
            if (originalPhoto) dirs.Add(original);
            foreach (string dir in dirs)
            {
                foreach (string e in UploadExtensions)
                {
                    string old = Path.Combine(dir, id + e);
                    if (!File.Exists(old)) continue;
                    Directory.CreateDirectory(replaced);
                    string tag = dir == original ? "-original" : "";
                    string target = Path.Combine(replaced, id + "-" + stamp + tag + e);
                    for (int n = 2; File.Exists(target); n++) target = Path.Combine(replaced, id + "-" + stamp + tag + "-" + n + e);
                    File.Move(old, target);
                    moved++;
                }
            }
            return moved;
        }
    }
}
