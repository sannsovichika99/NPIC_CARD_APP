using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP.Rendering
{
    /// <summary>Background put behind the student when clothes are added by Add Clothes to Photos or automatically.</summary>
    public enum ClothesBackground { Keep, White, Blue }

    /// <summary>How clothes are put on a photo (Add Clothes to Photos, new photos, and the defaults of Edit Photo).</summary>
    public sealed class DressOptions
    {
        /// <summary>Full path of the clothes picture.</summary>
        public string ClothesFile;
        public bool RemoveWhite = true;
        public int Tolerance = PhotoDresser.DefaultTolerance;
        /// <summary>True = size and place the clothes for each student; false (or no head found) = the fixed size and place below.</summary>
        public bool AutoFit = true;
        public int SizePct = 100, XPct, YPct;
        public ClothesBackground Background = ClothesBackground.Keep;

        /// <summary>The options last used, as kept in the settings; null when no clothes are chosen.</summary>
        public static DressOptions From(AppSettings s)
        {
            if (s == null || string.IsNullOrEmpty(s.PhotoClothes)) return null;
            ClothesBackground bg;
            if (!Enum.TryParse(s.PhotoClothesBackground ?? "", true, out bg)) bg = ClothesBackground.Keep;
            return new DressOptions
            {
                ClothesFile = Path.Combine(AppSettings.ClothesFolder, s.PhotoClothes),
                RemoveWhite = !s.PhotoClothesKeepWhite,
                Tolerance = s.PhotoClothesTolerance > 0 ? s.PhotoClothesTolerance : PhotoDresser.DefaultTolerance,
                AutoFit = !s.PhotoClothesFixedPlace,
                SizePct = s.PhotoClothesSize > 0 ? s.PhotoClothesSize : 100,
                XPct = s.PhotoClothesX,
                YPct = s.PhotoClothesY,
                Background = bg
            };
        }
    }

    /// <summary>Size and place of the clothes in % (see <see cref="PhotoDresser.Draw"/>).</summary>
    public sealed class ClothesFit
    {
        public int SizePct, XPct, YPct;
    }

    /// <summary>
    /// Puts clothes (a suit, a uniform…) on student photos: finds the head and neck, sizes and places the clothes to match,
    /// and saves the result the same way as Edit Photo ({StudentId}.png, the untouched photo kept in "_original").
    /// Used by Edit Photo (auto fit), Add Clothes to Photos (many photos) and new photos from Google Drive, OneDrive
    /// and the phone app (<see cref="TryAutoDress"/>).
    /// <para>The head is found without any face model: the backdrop is flooded in from the top and side edges, and the width of
    /// what is left, row by row, gives the head (widest part near the top), the neck (narrowest part below it) and the
    /// shoulders. That works on the plain walls of ID photos; on a busy background nothing is found and the fixed place is used.</para>
    /// </summary>
    public static class PhotoDresser
    {
        public const int DefaultTolerance = 24;          // low: shirt collars are nearly white too
        public const int BackgroundTolerance = 48;       // as Remove Background starts
        private const int ClothesMaxSide = 2000;         // a card photo is far smaller
        public static readonly Color IdBlue = Color.FromArgb(67, 142, 219);
        public const float CardShape = CardRenderer.PhotoWidthMm / CardRenderer.PhotoHeightMm;

        /// <summary>The settings in use (set by the main window); read when a new photo arrives.</summary>
        public static Func<AppSettings> CurrentSettings;

        // ===================== Clothes picture =====================
        private static readonly object CacheLock = new object();
        private static string _cacheKey;
        private static Bitmap _cache;

        /// <summary>The clothes picture with its white backdrop taken out (a new bitmap the caller disposes). Cached by file and options.</summary>
        public static Bitmap LoadClothes(string path, bool removeWhite, int tolerance)
        {
            string key = path + "|" + removeWhite + "|" + tolerance + "|" + File.GetLastWriteTimeUtc(path).Ticks;
            lock (CacheLock)
            {
                if (_cacheKey != key)
                {
                    Bitmap made;
                    using (Bitmap full = BackgroundRemover.Load(path))
                    using (Bitmap small = BackgroundRemover.Downscale(full, ClothesMaxSide))
                        made = removeWhite
                            ? BackgroundRemover.Remove(small, tolerance, Color.Transparent, Color.White)
                            : new Bitmap(small);
                    if (_cache != null) _cache.Dispose();
                    _cache = made;
                    _cacheKey = key;
                }
                return new Bitmap(_cache);
            }
        }

        /// <summary>
        /// Draws <paramref name="clothes"/> over <paramref name="photo"/>: <paramref name="sizePct"/> % of its width, standing on its
        /// bottom edge in the middle, then moved by <paramref name="xPct"/> / <paramref name="yPct"/> % of its width / height.
        /// </summary>
        public static void Draw(Bitmap photo, Bitmap clothes, float sizePct, float xPct, float yPct)
        {
            float w = photo.Width * sizePct / 100f;
            float h = w * clothes.Height / clothes.Width;
            float x = (photo.Width - w) / 2f + photo.Width * xPct / 100f;
            float y = photo.Height - h + photo.Height * yPct / 100f;
            using (Graphics g = Graphics.FromImage(photo))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(clothes, new RectangleF(x, y, w, h));
            }
        }

        // ===================== Finding the student =====================
        /// <summary>Head and neck of the student, in pixels of the photo.</summary>
        public sealed class Person
        {
            public float HeadTop, HeadWidth, HeadCx, ChinY, NeckCx, NeckWidth;
        }

        /// <summary>Finds the head and neck on a photo with a plain backdrop; null when no head can be told apart.</summary>
        public static Person FindPerson(Bitmap photo)
        {
            using (Bitmap small = BackgroundRemover.Downscale(photo, 240))
            {
                int w = small.Width, h = small.Height;
                if (w < 20 || h < 20) return null;
                byte[] px;
                int stride;
                ReadPixels(small, out px, out stride);

                // Backdrop colour: the median along the top edge and the upper part of the sides.
                var rs = new List<int>(); var gs = new List<int>(); var bs = new List<int>();
                Action<int, int> sample = (x, y) =>
                {
                    int i = y * stride + x * 4;
                    if (px[i + 3] < 128) return;
                    bs.Add(px[i]); gs.Add(px[i + 1]); rs.Add(px[i + 2]);
                };
                for (int x = 0; x < w; x++) sample(x, 0);
                for (int y = 0; y < h * 2 / 5; y++) { sample(0, y); sample(w - 1, y); }
                bool transparentBack = rs.Count < (w + h) / 4;   // mostly see-through edges: the backdrop was taken out already
                int br = Median(rs), bg = Median(gs), bb = Median(bs);
                const int tol2 = 44 * 44;

                Func<int, bool> backdrop = i =>
                {
                    if (px[i + 3] < 128) return true;
                    if (transparentBack) return false;
                    int dr = px[i + 2] - br, dg = px[i + 1] - bg, db = px[i] - bb;
                    return dr * dr + dg * dg + db * db <= tol2;
                };

                // Flood the backdrop in from the top edge and the upper sides (the bottom edge is the body).
                var isBg = new bool[w * h];
                var queue = new Queue<int>();
                Action<int, int> seed = (x, y) =>
                {
                    int p = y * w + x;
                    if (!isBg[p] && backdrop(y * stride + x * 4)) { isBg[p] = true; queue.Enqueue(p); }
                };
                for (int x = 0; x < w; x++) seed(x, 0);
                for (int y = 0; y < h * 3 / 5; y++) { seed(0, y); seed(w - 1, y); }
                while (queue.Count > 0)
                {
                    int p = queue.Dequeue(), x = p % w, y = p / w;
                    if (x > 0) seed(x - 1, y);
                    if (x < w - 1) seed(x + 1, y);
                    if (y > 0) seed(x, y - 1);
                    if (y < h - 1) seed(x, y + 1);
                }

                // Width of the student on every row (ignoring single stray pixels).
                var left = new int[h]; var right = new int[h]; var width = new int[h];
                for (int y = 0; y < h; y++)
                {
                    int l = -1, r = -1;
                    for (int x = 0; x < w - 1; x++)
                        if (!isBg[y * w + x] && !isBg[y * w + x + 1]) { if (l < 0) l = x; r = x + 1; }
                    left[y] = l; right[y] = r; width[y] = l < 0 ? 0 : r - l + 1;
                }
                width = Smooth(width);

                int top = -1;
                for (int y = 0; y < h; y++) if (width[y] >= w * 0.06f) { top = y; break; }
                if (top < 0 || top > h * 0.65f) return null;
                if (width[top] > w * 0.9f) return null;   // nothing stands out of the backdrop at the top: not a plain wall

                // Head: widths grow to the widest part, then drop at the chin. Neck: the narrowest part below.
                int headMax = 0, valley = -1, limit = Math.Min(h - 1, top + (int)(h * 0.6f));
                for (int y = top; y <= limit; y++)
                {
                    if (width[y] > headMax) headMax = width[y];
                    else if (width[y] < headMax * 0.8f && y - top > h * 0.08f) { valley = y; break; }
                }
                if (valley < 0)
                {
                    // Hair down to the shoulders: take the head as the widest part of its usual height.
                    headMax = 0;
                    for (int y = top; y <= Math.Min(h - 1, top + (int)(h * 0.3f)); y++) headMax = Math.Max(headMax, width[y]);
                    valley = Math.Min(h - 1, top + (int)(headMax * 1.3f));
                }
                if (headMax < w * 0.12f || headMax > w * 0.9f) return null;

                float headCx = 0; int n = 0;
                for (int y = top; y < valley; y++) if (left[y] >= 0) { headCx += (left[y] + right[y]) / 2f; n++; }
                headCx = n > 0 ? headCx / n : w / 2f;

                int neckRow = valley, neckWidth = width[valley];
                for (int y = valley; y < h; y++)
                {
                    if (width[y] > 0 && width[y] < neckWidth) { neckWidth = width[y]; neckRow = y; }
                    if (neckWidth > 0 && width[y] > neckWidth * 1.5f) break;   // shoulders
                }
                float neckCx = left[neckRow] >= 0 ? (left[neckRow] + right[neckRow]) / 2f : headCx;
                if (neckWidth < headMax * 0.3f || neckWidth > headMax * 0.95f)
                {
                    neckWidth = (int)(headMax * 0.6f);
                    neckCx = headCx;
                }
                if (Math.Abs(neckCx - headCx) > headMax * 0.35f) neckCx = headCx;   // a hand or hair beside the neck

                float k = (float)photo.Width / w;
                return new Person
                {
                    HeadTop = top * k,
                    HeadWidth = headMax * k,
                    HeadCx = headCx * k,
                    ChinY = Math.Min(h, top + headMax * 1.3f) * k,   // a head is about 1.3 times as tall as it is wide
                    NeckCx = neckCx * k,
                    NeckWidth = neckWidth * k
                };
            }
        }

        // ===================== Reading the clothes =====================
        /// <summary>Where the neck goes on the clothes picture, in its pixels.</summary>
        public sealed class ClothesShape
        {
            public float Cx, ShoulderWidth, CollarTop, GapWidth;
        }

        /// <summary>Reads the shoulders and the neck opening of a cut-out clothes picture; null when it has no visible part.</summary>
        public static ClothesShape AnalyzeClothes(Bitmap clothes)
        {
            using (Bitmap small = BackgroundRemover.Downscale(clothes, 400))
            {
                int w = small.Width, h = small.Height;
                byte[] px;
                int stride;
                ReadPixels(small, out px, out stride);
                Func<int, int, bool> solid = (x, y) => px[y * stride + x * 4 + 3] >= 128;

                // Shoulders: the widest part of the bottom rows.
                float shoulder = 0, cxSum = 0; int rows = 0;
                for (int y = h - 1; y >= h - Math.Max(2, h / 8); y--)
                {
                    int l = -1, r = -1;
                    for (int x = 0; x < w; x++) if (solid(x, y)) { if (l < 0) l = x; r = x; }
                    if (l < 0) continue;
                    shoulder = Math.Max(shoulder, r - l + 1);
                    cxSum += (l + r) / 2f; rows++;
                }
                if (rows == 0 || shoulder < 4) return null;
                float cx = cxSum / rows;
                int c = (int)Math.Round(cx), zone = (int)(shoulder * 0.4f);

                // Collar: the first row with cloth near the middle. The neck opening is the see-through gap there.
                int collarTop = -1;
                for (int y = 0; y < h && collarTop < 0; y++)
                    for (int x = Math.Max(0, c - zone); x <= Math.Min(w - 1, c + zone); x++)
                        if (solid(x, y)) { collarTop = y; break; }
                if (collarTop < 0) return null;

                float gap = shoulder * 0.35f;
                int row = Math.Min(h - 1, collarTop + Math.Max(1, h / 30));
                if (!solid(c, row))
                {
                    int l = c, r = c;
                    while (l > 0 && !solid(l, row)) l--;
                    while (r < w - 1 && !solid(r, row)) r++;
                    if (r - l > 2 && r - l < shoulder * 0.8f) gap = r - l;
                }

                float k = (float)clothes.Width / w;
                return new ClothesShape { Cx = cx * k, ShoulderWidth = shoulder * k, CollarTop = collarTop * k, GapWidth = gap * k };
            }
        }

        /// <summary>
        /// Size and place for <paramref name="clothes"/> on <paramref name="photo"/>: the neck opening over the student's neck, a
        /// little wider than it, with the collar just under the chin. Null when the student or the clothes cannot be read.
        /// </summary>
        public static ClothesFit Fit(Bitmap photo, Bitmap clothes)
        {
            Person p = FindPerson(photo);
            if (p == null) return null;
            ClothesShape c = AnalyzeClothes(clothes);
            if (c == null) return null;

            float s = 1.25f * p.NeckWidth / c.GapWidth;
            float minS = 2.2f * p.HeadWidth / c.ShoulderWidth, maxS = 3.8f * p.HeadWidth / c.ShoulderWidth;
            s = Math.Max(minS, Math.Min(maxS, s));

            float W = photo.Width, H = photo.Height;
            float collarY = p.ChinY + 0.12f * p.HeadWidth;
            // The clothes must reach the bottom of the photo: a student far from the camera gets them bigger.
            float below = clothes.Height - c.CollarTop;
            if (below > 0) s = Math.Max(s, (H - collarY) / below);

            float drawW = clothes.Width * s, drawH = clothes.Height * s;
            float x = p.NeckCx - c.Cx * s;
            float y = collarY - c.CollarTop * s;
            return new ClothesFit
            {
                SizePct = (int)Math.Round(drawW / W * 100f),
                XPct = (int)Math.Round((x - (W - drawW) / 2f) / W * 100f),
                YPct = (int)Math.Round((y - (H - drawH)) / H * 100f)
            };
        }

        // ===================== Whole photos =====================
        /// <summary>The card-shaped part of a photo the card itself would show: centred, a third of the spare height above.</summary>
        public static Bitmap CropToCard(Bitmap src)
        {
            float w = src.Width, h = src.Height;
            RectangleF r = w / h > CardShape
                ? new RectangleF((w - h * CardShape) / 2f, 0, h * CardShape, h)
                : new RectangleF(0, (h - w / CardShape) / 3f, w, w / CardShape);
            Rectangle area = Rectangle.Round(r);
            area.Intersect(new Rectangle(0, 0, src.Width, src.Height));
            var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
                g.DrawImage(src, new Rectangle(0, 0, area.Width, area.Height), area, GraphicsUnit.Pixel);
            return bmp;
        }

        /// <summary>
        /// The dressed photo: cropped to the card shape, the background replaced if asked, the clothes on top.
        /// <paramref name="fitted"/> is false when auto fit found no head and the fixed place was used.
        /// </summary>
        public static Bitmap Render(Bitmap source, DressOptions o, Bitmap clothes, out bool fitted)
        {
            fitted = !o.AutoFit;
            Bitmap result;
            using (Bitmap cropped = CropToCard(source))
                result = o.Background == ClothesBackground.Keep
                    ? new Bitmap(cropped)
                    : BackgroundRemover.Remove(cropped, BackgroundTolerance, o.Background == ClothesBackground.Blue ? IdBlue : Color.White);
            if (clothes == null) return result;

            ClothesFit fit = o.AutoFit ? Fit(result, clothes) : null;
            if (fit != null) fitted = true;
            Draw(result, clothes, fit != null ? fit.SizePct : o.SizePct, fit != null ? fit.XPct : o.XPct, fit != null ? fit.YPct : o.YPct);
            return result;
        }

        /// <summary>Dresses a student's photo (starting from the untouched original) and saves it. Returns the saved path.</summary>
        public static string Dress(string photoFolder, string studentId, DressOptions o, out bool fitted)
        {
            string source = BackgroundRemovalForm.FindOriginal(photoFolder, studentId) ?? CardRenderer.FindPhoto(photoFolder, studentId);
            if (source == null) throw new FileNotFoundException("No photo found for " + studentId + " in " + photoFolder);
            using (Bitmap full = BackgroundRemover.Load(source))
            using (Bitmap clothes = LoadClothes(o.ClothesFile, o.RemoveWhite, o.Tolerance))
            using (Bitmap result = Render(full, o, clothes, out fitted))
                return SaveEdited(photoFolder, studentId, source, result);
        }

        /// <summary>
        /// Writes an edited photo as {StudentId}.png and keeps the untouched one in "_original" (the first time only, so editing
        /// again never loses it). Written to a temp file first, so a failed save never leaves a half-written photo.
        /// </summary>
        public static string SaveEdited(string photoFolder, string studentId, string sourcePath, Bitmap result)
        {
            string target = Path.Combine(photoFolder, studentId + ".png");
            string temp = target + ".tmp";
            try
            {
                result.Save(temp, ImageFormat.Png);
                if (BackgroundRemovalForm.FindOriginal(photoFolder, studentId) == null)
                {
                    string backupDir = Path.Combine(photoFolder, BackgroundRemovalForm.BackupFolderName);
                    Directory.CreateDirectory(backupDir);
                    File.Copy(sourcePath, Path.Combine(backupDir, Path.GetFileName(sourcePath)));
                }
                // FindPhoto prefers .jpg/.jpeg over .png, so no other copy of this photo may stay next to the new one.
                BackgroundRemovalForm.DeleteCurrentPhotos(photoFolder, studentId);
                File.Move(temp, target);
                return target;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { }
            }
        }

        /// <summary>
        /// New photos (Google Drive, OneDrive, the phone app): adds the clothes when "Add the clothes to new photos" is on.
        /// Returns the dressed photo's path, or null when nothing was done. Never throws: the photo is saved either way.
        /// </summary>
        public static string TryAutoDress(string photoFolder, string studentId)
        {
            try
            {
                Func<AppSettings> get = CurrentSettings;
                AppSettings s = get == null ? null : get();
                if (s == null || !s.PhotoClothesAutoNew) return null;
                DressOptions o = DressOptions.From(s);
                if (o == null || !File.Exists(o.ClothesFile)) return null;
                bool fitted;
                return Dress(photoFolder, studentId, o, out fitted);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ===================== Helpers =====================
        private static void ReadPixels(Bitmap bmp, out byte[] px, out int stride)
        {
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                stride = data.Stride;
                px = new byte[stride * bmp.Height];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
            }
            finally { bmp.UnlockBits(data); }
        }

        private static int Median(List<int> values)
        {
            if (values.Count == 0) return 0;
            values.Sort();
            return values[values.Count / 2];
        }

        /// <summary>Median of 5 rows: hair strands and JPEG noise do not make a row look wider or narrower.</summary>
        private static int[] Smooth(int[] v)
        {
            var r = new int[v.Length];
            var win = new int[5];
            for (int i = 0; i < v.Length; i++)
            {
                int n = 0;
                for (int j = i - 2; j <= i + 2; j++) if (j >= 0 && j < v.Length) win[n++] = v[j];
                Array.Sort(win, 0, n);
                r[i] = win[n / 2];
            }
            return r;
        }
    }
}
