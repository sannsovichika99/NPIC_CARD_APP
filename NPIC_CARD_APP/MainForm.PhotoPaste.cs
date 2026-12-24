using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using NPIC_CARD_APP.Models;
using NPIC_CARD_APP.Services;
using ComTypes = System.Runtime.InteropServices.ComTypes;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Photos with no file behind them, and Ctrl+V:
    /// <list type="bullet">
    /// <item>a picture dragged from a browser, a screenshot tool, Word… onto the window (MainForm.PhotoDrop.cs);</item>
    /// <item>Ctrl+V (or Upload Photos › Paste Photo) with a copied picture (Win+Shift+S, "Copy image" in a browser) or photo
    /// files copied in Explorer on the clipboard: uploaded as a dropped photo would be.</item>
    /// </list>
    /// A picture is first saved to a file in %TEMP% (<see cref="PastedFolder"/>), then uploaded like any photo file.
    /// </summary>
    public partial class MainForm
    {
        private const string IcoPaste = "";   // Paste (Segoe Fluent Icons / MDL2 Assets)

        /// <summary>Pictures a browser hands over as a file that GDI+ can read; .jpg/.png/.bmp are kept as they are.</summary>
        private static readonly string[] ReadablePictureExtensions =
            { ".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".gif", ".tif", ".tiff" };

        private const long MaxPictureBytes = 64L * 1024 * 1024;   // larger is not a photo

        private static string PastedFolder
        {
            get { return Path.Combine(Path.GetTempPath(), "NPIC_CARD_APP", "Pasted photos"); }
        }

        // ---------------------------------------------------------------------------------------------------- Ctrl+V

        /// <summary>
        /// Ctrl+V on the main window. False (Ctrl+V goes on as usual) when a text box has the focus or the clipboard holds no
        /// photo; <paramref name="fromMenu"/> (Upload Photos › Paste Photo): always handled, and says so when there is none.
        /// </summary>
        private bool PastePhotoFromClipboard(bool fromMenu)
        {
            if (!fromMenu && TypingFocused()) return false;
            // Without Upload & Edit Photos, Ctrl+V pastes as usual and nothing is said; the menu command tells why not.
            if (!Session.Can(Permission.EditPhotos)) return fromMenu && !Allow(Permission.EditPhotos);

            IDataObject data;
            try { data = Clipboard.GetDataObject(); }
            catch (ExternalException)
            {
                SetStatus(Lang.T("The clipboard is in use by another app; try again"));
                return true;
            }

            PhotoDropPlan plan = null;
            string[] files = ReadFileDrop(data);
            string name;
            if (files != null && files.Length > 0) plan = MakeDropPlan(files, false, false);
            else if (HasPictureData(data, out name)) plan = MakePictureDataPlan(name, false);

            if (plan == null || plan.NoPhotos)
            {
                if (!fromMenu && plan == null) return false;   // text on the clipboard: nothing to do here
                AppDialog.Show(this, Lang.T("There is no photo on the clipboard.\n\nCopy a picture (or .jpg, .png, .bmp files) first."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            if (!plan.Ok)
            {
                if (_photoUploadBusy) SetStatus(plan.Title);
                else AppDialog.Show(this, plan.Title, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            if (plan.FromData)
            {
                string file = SavePictureData(data, plan.DataName);
                if (file == null)
                {
                    AppDialog.Show(this, Lang.T("The picture on the clipboard could not be read."), Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return true;
                }
                plan.Files = new[] { file };
            }
            RunPhotoPlan(plan);
            return true;
        }

        /// <summary>
        /// "Paste Photo" under a card tile (and in its right-click menu): the copied picture, or the first copied photo file,
        /// becomes the photo of <paramref name="s"/>, the student on that card, whatever the file is named. Saved as it is;
        /// asks before replacing a photo (the old one is kept in _replaced). The selection is left as it is.
        /// </summary>
        private void PastePhotoForStudent(Student s)
        {
            if (s == null || !Allow(Permission.EditPhotos)) return;   // MainForm.Roles.cs
            if (_photoUploadBusy)
            {
                SetStatus(Lang.T("Photos are still being uploaded"));
                return;
            }

            IDataObject data;
            try { data = Clipboard.GetDataObject(); }
            catch (ExternalException)
            {
                SetStatus(Lang.T("The clipboard is in use by another app; try again"));
                return;
            }

            string file = null, name;
            string[] files = ReadFileDrop(data);
            if (files != null && files.Length > 0)
                file = files.FirstOrDefault(f => UploadExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()) && File.Exists(f));
            else if (HasPictureData(data, out name))
            {
                file = SavePictureData(data, name);
                if (file == null)
                {
                    AppDialog.Show(this, Lang.T("The picture on the clipboard could not be read."), Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (file == null)
            {
                AppDialog.Show(this, Lang.T("There is no photo on the clipboard.\n\nCopy a picture (or .jpg, .png, .bmp files) first."),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            UploadPhotoFile(s, file, true);   // MainForm.PhotoUpload.cs
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);

        /// <summary>
        /// A text box has the focus (the search box, a grid cell being edited, the SQL editor, a combo box…): Ctrl+V is theirs.
        /// Checked by window class, so every Edit / RichEdit counts, also ones inside other controls.
        /// </summary>
        private static bool TypingFocused()
        {
            IntPtr focus = GetFocus();
            if (focus == IntPtr.Zero) return false;
            var cls = new StringBuilder(256);
            GetClassName(focus, cls, cls.Capacity);
            if (cls.ToString().IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            Control c = Control.FromChildHandle(focus);
            return c is TextBoxBase || c is UpDownBase;
        }

        // ---------------------------------------------------------------------------------------------- picture data

        /// <summary>
        /// True when <paramref name="data"/> holds a picture but no file: a file a browser or Outlook hands over without a
        /// path (<paramref name="name"/> = its name), or a plain picture (PNG / bitmap; <paramref name="name"/> = null).
        /// </summary>
        private static bool HasPictureData(IDataObject data, out string name)
        {
            name = null;
            if (data == null) return false;
            try
            {
                name = VirtualFileName(data);
                if (name != null && ReadablePictureExtensions.Contains(Path.GetExtension(name).ToLowerInvariant())) return true;
                return data.GetDataPresent("PNG", false) || data.GetDataPresent(DataFormats.Bitmap, false) ||
                       data.GetDataPresent(DataFormats.Dib, false);
            }
            catch (ExternalException) { return false; }   // the source went away mid-drag
        }

        /// <summary>
        /// Saves the picture in <paramref name="data"/> to a new file in <see cref="PastedFolder"/>; null when it cannot be
        /// read. A .jpg / .png / .bmp file from a browser is saved byte for byte; any other picture as .png (keeps transparency).
        /// </summary>
        private static string SavePictureData(IDataObject data, string name)
        {
            try
            {
                string dir = PastedFolder;
                Directory.CreateDirectory(dir);
                DeleteOldPastedFiles(dir);
                string stem = "pasted-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
                string ext = name == null ? "" : Path.GetExtension(name).ToLowerInvariant();

                Bitmap picture = null;
                if (ReadablePictureExtensions.Contains(ext))
                {
                    byte[] bytes = ReadVirtualFile(data);
                    if (bytes != null && bytes.Length > 0)
                    {
                        if (UploadExtensions.Contains(ext))
                        {
                            string file = Path.Combine(dir, stem + ext);
                            File.WriteAllBytes(file, bytes);
                            return file;
                        }
                        using (var ms = new MemoryStream(bytes)) picture = DecodePicture(ms);
                    }
                }
                if (picture == null) picture = ReadPicture(data);
                if (picture == null) return null;
                using (picture)
                {
                    string file = Path.Combine(dir, stem + ".png");
                    picture.Save(file, ImageFormat.Png);
                    return file;
                }
            }
            catch (Exception ex) when (ex is ExternalException || ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is InvalidCastException)
            {
                return null;
            }
        }

        /// <summary>Pictures saved for an earlier paste or drop: they have been copied into the photo folder long since.</summary>
        private static void DeleteOldPastedFiles(string dir)
        {
            DateTime before = DateTime.Now.AddDays(-1);
            foreach (string f in Directory.GetFiles(dir))
            {
                try { if (File.GetLastWriteTime(f) < before) File.Delete(f); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>The plain picture in <paramref name="data"/>: PNG first (keeps transparency), then a bitmap; null if none.</summary>
        private static Bitmap ReadPicture(IDataObject data)
        {
            if (data.GetDataPresent("PNG", false))
            {
                var png = data.GetData("PNG", false) as Stream;
                Bitmap b = png == null ? null : DecodePicture(png);
                if (b != null) return b;
            }
            if (data.GetDataPresent(DataFormats.Bitmap, false))
            {
                var image = data.GetData(DataFormats.Bitmap, false) as Image;
                if (image != null) return new Bitmap(image);
            }
            if (data.GetDataPresent(DataFormats.Dib, false))
            {
                object dib = data.GetData(DataFormats.Dib, false);
                if (dib is Image) return new Bitmap((Image)dib);
                var stream = dib as MemoryStream;
                if (stream != null) return DibToBitmap(stream.ToArray());
            }
            return null;
        }

        /// <summary>A picture file's bytes as a bitmap that does not need the stream any more; null when it is no picture.</summary>
        private static Bitmap DecodePicture(Stream stream)
        {
            try
            {
                using (Image image = Image.FromStream(stream)) return new Bitmap(image);
            }
            catch (ArgumentException) { return null; }
        }

        /// <summary>
        /// A CF_DIB (BITMAPINFOHEADER + colours + pixels) as a bitmap: a .bmp file header is put in front and GDI+ reads that.
        /// In a drag nobody turns a DIB into a bitmap the way the clipboard does, so a screenshot tool's drag needs this.
        /// </summary>
        private static Bitmap DibToBitmap(byte[] dib)
        {
            if (dib.Length < 40) return null;
            int headerSize = BitConverter.ToInt32(dib, 0);
            int bitCount = BitConverter.ToInt16(dib, 14);
            int compression = BitConverter.ToInt32(dib, 16);
            int colorsUsed = BitConverter.ToInt32(dib, 32);
            int colors = colorsUsed > 0 ? colorsUsed : bitCount <= 8 ? 1 << bitCount : 0;
            int masks = headerSize == 40 ? (compression == 3 ? 12 : compression == 6 ? 16 : 0) : 0;   // BI_BITFIELDS / BI_ALPHABITFIELDS
            int pixels = 14 + headerSize + masks + colors * 4;

            var file = new byte[14 + dib.Length];
            file[0] = (byte)'B';
            file[1] = (byte)'M';
            BitConverter.GetBytes(file.Length).CopyTo(file, 2);
            BitConverter.GetBytes(pixels).CopyTo(file, 10);
            Buffer.BlockCopy(dib, 0, file, 14, dib.Length);
            using (var ms = new MemoryStream(file)) return DecodePicture(ms);
        }

        // ------------------------------------------------------------------------------- files without a path (browsers)

        /// <summary>
        /// The name of the first file in a FileGroupDescriptorW: how a browser drags an image, or Outlook an attachment,
        /// without a file on disk. Null when there is none.
        /// </summary>
        private static string VirtualFileName(IDataObject data)
        {
            if (!data.GetDataPresent("FileGroupDescriptorW", false)) return null;
            var stream = data.GetData("FileGroupDescriptorW", false) as MemoryStream;
            if (stream == null) return null;
            byte[] b = stream.ToArray();
            // UINT cItems, then FILEDESCRIPTORW items of 592 bytes: cFileName (WCHAR[260]) starts 72 bytes into one.
            const int nameOffset = 4 + 72, nameBytes = 260 * 2;
            if (b.Length < nameOffset + nameBytes || BitConverter.ToInt32(b, 0) < 1) return null;
            string name = Encoding.Unicode.GetString(b, nameOffset, nameBytes);
            int end = name.IndexOf('\0');
            if (end >= 0) name = name.Substring(0, end);
            name = name.Substring(name.LastIndexOfAny(new[] { '\\', '/' }) + 1).Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c.ToString(), "");
            return name.Length == 0 ? null : name;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr hMem);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalUnlock(IntPtr hMem);

        [DllImport("kernel32.dll")]
        private static extern UIntPtr GlobalSize(IntPtr hMem);

        [DllImport("ole32.dll")]
        private static extern void ReleaseStgMedium(ref ComTypes.STGMEDIUM medium);

        /// <summary>
        /// The bytes of the first file in a FileContents entry (see <see cref="VirtualFileName"/>); null when it cannot be read.
        /// Asked for through COM: the WinForms data object asks for every file at once (lindex -1), which browsers refuse.
        /// </summary>
        private static byte[] ReadVirtualFile(IDataObject data)
        {
            var com = data as ComTypes.IDataObject;
            if (com == null) return null;
            var format = new ComTypes.FORMATETC
            {
                cfFormat = unchecked((short)DataFormats.GetFormat("FileContents").Id),
                dwAspect = ComTypes.DVASPECT.DVASPECT_CONTENT,
                lindex = 0,
                ptd = IntPtr.Zero,
                tymed = ComTypes.TYMED.TYMED_ISTREAM | ComTypes.TYMED.TYMED_HGLOBAL
            };
            ComTypes.STGMEDIUM medium;
            com.GetData(ref format, out medium);   // throws COMException when it is not there
            try
            {
                if (medium.tymed == ComTypes.TYMED.TYMED_ISTREAM) return ReadComStream(medium.unionmember);
                if (medium.tymed == ComTypes.TYMED.TYMED_HGLOBAL)
                {
                    long size = (long)GlobalSize(medium.unionmember).ToUInt64();
                    if (size <= 0 || size > MaxPictureBytes) return null;
                    IntPtr p = GlobalLock(medium.unionmember);
                    if (p == IntPtr.Zero) return null;
                    try
                    {
                        var bytes = new byte[size];
                        Marshal.Copy(p, bytes, 0, (int)size);
                        return bytes;
                    }
                    finally { GlobalUnlock(medium.unionmember); }
                }
                return null;
            }
            finally { ReleaseStgMedium(ref medium); }
        }

        private static byte[] ReadComStream(IntPtr unknown)
        {
            var stream = (ComTypes.IStream)Marshal.GetObjectForIUnknown(unknown);
            IntPtr read = Marshal.AllocCoTaskMem(sizeof(int));
            try
            {
                try { stream.Seek(0, 0 /* STREAM_SEEK_SET */, IntPtr.Zero); }
                catch (COMException) { }   // a stream that cannot seek starts at the beginning anyway
                using (var ms = new MemoryStream())
                {
                    var buffer = new byte[81920];
                    while (true)
                    {
                        stream.Read(buffer, buffer.Length, read);
                        int n = Marshal.ReadInt32(read);
                        if (n <= 0) break;
                        ms.Write(buffer, 0, n);
                        if (ms.Length > MaxPictureBytes) return null;
                    }
                    return ms.ToArray();
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(read);
                Marshal.ReleaseComObject(stream);
            }
        }
    }
}
