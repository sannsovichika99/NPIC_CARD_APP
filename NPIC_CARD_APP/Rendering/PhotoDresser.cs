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
            CoverCollarOpening(photo, clothes, x, y, w / clothes.Width);
            using (Graphics g = Graphics.FromImage(photo))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(clothes, new RectangleF(x, y, w, h));
            }
        }

        // ===================== Inside the collar =====================
        /// <summary>The see-through V between the collar sides of a clothes picture, row by row, in downscaled pixels.</summary>
        private sealed class CollarOpening
        {
            public int Top;          // first row of the opening
            public int[] L, R;       // see-through span on each row from Top (L &gt; R: no opening on that row)
            public float K;          // clothes pixels per downscaled pixel
            public Color Shirt;      // colour of the shirt collar beside the opening
        }

        /// <summary>
        /// Finds the neck opening of the clothes: from the collar top down to the tie knot (or where the collar sides meet),
        /// the see-through gap around the middle with cloth on both sides. Null when the clothes have none.
        /// </summary>
        private static CollarOpening FindCollarOpening(Bitmap clothes)
        {
            using (Bitmap small = BackgroundRemover.Downscale(clothes, 400))
            {
                int w = small.Width, h = small.Height;
                byte[] px;
                int stride;
                ReadPixels(small, out px, out stride);
                Func<int, int, bool> solid = (x, y) => px[y * stride + x * 4 + 3] >= 128;

                ClothesShape shape = AnalyzeClothes(clothes);
                if (shape == null) return null;
                float k = (float)clothes.Width / w;
                int c = Math.Max(0, Math.Min(w - 1, (int)Math.Round(shape.Cx / k)));
                int top = (int)(shape.CollarTop / k);
                int maxSpan = (int)(shape.ShoulderWidth / k * 0.8f);

                var ls = new List<int>(); var rs = new List<int>();
                var shirt = new List<int>();   // packed RGB of the collar cloth beside the opening
                int first = -1;
                for (int y = top; y < h; y++)
                {
                    if (solid(c, y))
                    {
                        if (first >= 0) break;   // the knot, or the collar sides meeting: the opening ends
                        continue;                // still above the opening (collar top rows)
                    }
                    int l = c, r = c;
                    while (l > 0 && !solid(l - 1, y)) l--;
                    while (r < w - 1 && !solid(r + 1, y)) r++;
                    bool closed = l > 0 && r < w - 1 && r - l < maxSpan;   // cloth on both sides
                    if (!closed) { if (first >= 0) break; continue; }
                    if (first < 0) first = y;
                    ls.Add(l); rs.Add(r);
                    for (int d = 2; d <= 4; d++)
                    {
                        if (l - d >= 0) shirt.Add(Rgb(px, y * stride + (l - d) * 4));
                        if (r + d < w) shirt.Add(Rgb(px, y * stride + (r + d) * 4));
                    }
                }
                if (first < 0 || ls.Count < 3) return null;

                // The collar's lit cloth: shadows, folds and the jacket edge are darker, so take one of the brightest samples.
                shirt.Sort((a, b) => Luma(a).CompareTo(Luma(b)));
                int pick = shirt[Math.Min(shirt.Count - 1, (int)(shirt.Count * 0.92f))];
                return new CollarOpening
                {
                    Top = first, L = ls.ToArray(), R = rs.ToArray(), K = k,
                    Shirt = Color.FromArgb((pick >> 16) & 255, (pick >> 8) & 255, pick & 255)
                };
            }
        }

        private static int Rgb(byte[] px, int i) { return (px[i + 2] << 16) | (px[i + 1] << 8) | px[i]; }
        private static int Luma(int rgb) { return ((rgb >> 16) & 255) * 3 + ((rgb >> 8) & 255) * 6 + (rgb & 255); }

        /// <summary>
        /// Paints the shirt colour inside the collar opening of clothes drawn at <paramref name="left"/>, <paramref name="top"/>
        /// (<paramref name="scale"/> photo pixels per clothes pixel), so a T-shirt or other top under the chin does not show
        /// through. Each column is painted from the bottom of the opening up to where the neck's skin (or the backdrop beside
        /// the neck) starts; the neck stays.
        /// </summary>
        private static void CoverCollarOpening(Bitmap photo, Bitmap clothes, float left, float top, float scale)
        {
            Color wall = BackdropColour(photo);
            CollarOpening o;
            try { o = FindCollarOpening(clothes); }
            catch (ArgumentException) { return; }
            if (o == null) return;

            float k = o.K * scale;   // photo pixels per downscaled clothes pixel
            int pw = photo.Width, ph = photo.Height;
            int y0 = Math.Max(0, (int)Math.Floor(top + o.Top * k));
            int y1 = Math.Min(ph, (int)Math.Ceiling(top + (o.Top + o.L.Length) * k));
            int minL = int.MaxValue, maxR = int.MinValue;
            for (int i = 0; i < o.L.Length; i++) { minL = Math.Min(minL, o.L[i]); maxR = Math.Max(maxR, o.R[i]); }
            int x0 = Math.Max(0, (int)Math.Floor(left + minL * k)), x1 = Math.Min(pw, (int)Math.Ceiling(left + (maxR + 1) * k));
            if (y1 - y0 < 3 || x1 - x0 < 3) return;

            // The opening's span on each photo row, a little wider: the collar's edge is drawn over the border anyway, and
            // nothing of the T-shirt may be left between the two.
            int rows = y1 - y0, m = Math.Max(2, (int)Math.Ceiling(k));
            var spanL = new int[rows]; var spanR = new int[rows];
            for (int r = 0; r < rows; r++)
            {
                int i = (int)((y0 + r + 0.5f - top) / k) - o.Top;
                if (i < 0 || i >= o.L.Length) { spanL[r] = 1; spanR[r] = 0; continue; }
                spanL[r] = (int)Math.Floor(left + o.L[i] * k) - m;
                spanR[r] = (int)Math.Ceiling(left + (o.R[i] + 1) * k) + m - 1;
            }

            var area = new Rectangle(x0, y0, x1 - x0, rows);
            BitmapData data = photo.LockBits(area, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                var px = new byte[stride * area.Height];
                Marshal.Copy(data.Scan0, px, 0, px.Length);

                // The neck's own skin colour: skin-like pixels in the top fifth of the opening, around the middle.
                var rs = new List<int>(); var gs = new List<int>(); var bs = new List<int>();
                for (int r = 0; r < Math.Max(1, rows / 5); r++)
                {
                    if (spanL[r] > spanR[r]) continue;
                    int mid = (spanL[r] + spanR[r]) / 2, half = Math.Max(1, (spanR[r] - spanL[r]) / 6);
                    for (int x = Math.Max(x0, mid - half); x <= Math.Min(x1 - 1, mid + half); x++)
                    {
                        int j = r * stride + (x - x0) * 4;
                        if (!SkinLike(px[j + 2], px[j + 1], px[j])) continue;
                        rs.Add(px[j + 2]); gs.Add(px[j + 1]); bs.Add(px[j]);
                    }
                }
                bool haveSkin = rs.Count >= 10;
                int sr = haveSkin ? Median(rs) : 0, sg = haveSkin ? Median(gs) : 0, sb = haveSkin ? Median(bs) : 0;
                int skinLuma = sr * 3 + sg * 6 + sb;   // ×10 brightness, as Luma
                Func<int, bool> skin = j =>
                {
                    int r = px[j + 2], g = px[j + 1], b = px[j];
                    if (!haveSkin) return SkinLike(r, g, b);
                    int dr = r - sr, dg = g - sg, db = b - sb, d2 = dr * dr + dg * dg + db * db;
                    // Skin-like and not far from this neck's colour (not a beige T-shirt of quite another shade), or close to it
                    // and not darker: light spots on the skin fail the skin rule, a dark T-shirt band must not pass.
                    if (d2 <= 100 * 100 && SkinLike(r, g, b)) return true;
                    return d2 <= 55 * 55 && r * 3 + g * 6 + b >= skinLuma - 10 * 25;
                };

                Func<int, bool> backdrop = j =>
                {
                    int dr = px[j + 2] - wall.R, dg = px[j + 1] - wall.G, db = px[j] - wall.B;
                    return dr * dr + dg * dg + db * db <= 36 * 36;
                };

                // 1. Each column, from the bottom of the opening up: the top row to paint (stop), up to where the neck's skin or
                //    the wall starts: most of the last `run` rows are skin / wall. A few such rows alone are a print on the
                //    T-shirt and are painted over; a few odd rows in the neck (a light spot, a crease) do not go on.
                int run = Math.Max(4, ph / 150), need = (int)Math.Ceiling(run * 0.7f);
                var window = new Queue<bool>();
                int cols = x1 - x0;
                var bottom = new int[cols]; var spanTop = new int[cols]; var stop = new int[cols]; var neck = new bool[cols];
                for (int c = 0; c < cols; c++)
                {
                    int x = x0 + c;
                    bottom[c] = -1;
                    for (int r = rows - 1; r >= 0; r--) if (x >= spanL[r] && x <= spanR[r]) { bottom[c] = r; break; }
                    if (bottom[c] < 0) continue;
                    int r0 = bottom[c];
                    while (r0 > 0 && x >= spanL[r0 - 1] && x <= spanR[r0 - 1]) r0--;
                    spanTop[c] = r0;
                    window.Clear();
                    int hits = 0, skins = 0, lastFilled = bottom[c] + 1;
                    for (int r = bottom[c]; r >= r0; r--)
                    {
                        int j = r * stride + c * 4;
                        bool isSkin = skin(j), hit = isSkin || backdrop(j);
                        window.Enqueue(hit);
                        if (hit) hits++;
                        if (isSkin) skins++;
                        if (window.Count > run && window.Dequeue()) hits--;
                        if (hits >= need)
                        {
                            // The neck / wall starts at the lowest such row of the window: paint up to just below it.
                            int lowest = r + window.Count - 1;
                            int k2 = 0;
                            foreach (bool w2 in window) { if (w2) { lowest = r + window.Count - 1 - k2; break; } k2++; }
                            lastFilled = Math.Min(lastFilled, lowest + 1);
                            neck[c] = skins * 2 >= hits;
                            break;
                        }
                        if (!hit) lastFilled = r;
                    }
                    stop[c] = lastFilled;
                }

                // 2. A smooth line under the neck: the median of the neighbouring columns, so it is not jagged.
                int rad = Math.Max(3, pw / 100);
                var smooth = new int[cols];
                var win = new List<int>();
                for (int c = 0; c < cols; c++)
                {
                    if (bottom[c] < 0) continue;
                    win.Clear();
                    for (int d = Math.Max(0, c - rad); d <= Math.Min(cols - 1, c + rad); d++) if (bottom[d] >= 0) win.Add(stop[d]);
                    smooth[c] = Math.Max(spanTop[c], Median(win));
                }

                // 3. Paint: the shirt up to the line, half over the row above it, and a soft shadow of the neck just under it.
                Color shirt = o.Shirt;
                Color shade = Color.FromArgb((int)(shirt.R * 0.82f), (int)(shirt.G * 0.82f), (int)(shirt.B * 0.84f));
                int shadow = Math.Max(2, ph / 220);
                for (int c = 0; c < cols; c++)
                {
                    if (bottom[c] < 0 || smooth[c] > bottom[c]) continue;
                    for (int r = bottom[c]; r >= smooth[c]; r--)
                    {
                        int j = r * stride + c * 4;
                        Paint(px, j, shirt, 1f);
                        int under = r - smooth[c];
                        if (neck[c] && under < shadow) Paint(px, j, shade, 0.6f * (1f - (float)under / shadow));
                    }
                    if (smooth[c] > spanTop[c]) Paint(px, (smooth[c] - 1) * stride + c * 4, neck[c] ? shade : shirt, 0.5f);
                }
                Marshal.Copy(px, 0, data.Scan0, px.Length);
            }
            finally { photo.UnlockBits(data); }
        }

        /// <summary>Median colour of the photo's top edge and the top of its sides: the wall behind the student.</summary>
        private static Color BackdropColour(Bitmap photo)
        {
            using (Bitmap small = BackgroundRemover.Downscale(photo, 160))
            {
                byte[] px;
                int stride;
                ReadPixels(small, out px, out stride);
                var rs = new List<int>(); var gs = new List<int>(); var bs = new List<int>();
                Action<int, int> add = (x, y) => { int i = y * stride + x * 4; rs.Add(px[i + 2]); gs.Add(px[i + 1]); bs.Add(px[i]); };
                for (int x = 0; x < small.Width; x++) add(x, 0);
                for (int y = 0; y < small.Height / 4; y++) { add(0, y); add(small.Width - 1, y); }
                return Color.FromArgb(Median(rs), Median(gs), Median(bs));
            }
        }

        /// <summary>A common skin rule for photos in daylight / room light (works for light to dark skin, not for red or black cloth).</summary>
        private static bool SkinLike(int r, int g, int b)
        {
            int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            return r > 95 && g > 40 && b > 20 && max - min > 15 && Math.Abs(r - g) > 15 && r > g && r > b;
        }

        private static void Paint(byte[] px, int j, Color c, float a)
        {
            px[j] = (byte)(px[j] + (c.B - px[j]) * a);
            px[j + 1] = (byte)(px[j + 1] + (c.G - px[j + 1]) * a);
            px[j + 2] = (byte)(px[j + 2] + (c.R - px[j + 2]) * a);
            px[j + 3] = 255;
        }

        // ===================== Finding the student =====================
        /// <summary>Head and neck of the student, in pixels of the photo.</summary>
        public sealed class Person
        {
            public float HeadTop, HeadWidth, HeadCx, ChinY, NeckCx, NeckWidth;
            /// <summary>
            /// Top of the student on each column, in photo pixels (the photo height where there is nobody). Column i covers
            /// photo x from i·<see cref="ColumnWidth"/>. Beside the head it is the top of the shoulders.
            /// </summary>
            public float[] Top;
            public float ColumnWidth;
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
                    NeckWidth = neckWidth * k,
                    Top = TopProfile(w, h, (x, y) => !isBg[y * w + x], (float)photo.Height / h),
                    ColumnWidth = k
                };
            }
        }

        // ===================== Reading the clothes =====================
        /// <summary>Where the neck goes on the clothes picture, in its pixels.</summary>
        public sealed class ClothesShape
        {
            public float Cx, ShoulderWidth, CollarTop, GapWidth;
            /// <summary>Top of the cloth on each column, in clothes pixels (the height where there is none); see <see cref="ColumnWidth"/>.</summary>
            public float[] Top;
            public float ColumnWidth;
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
                return new ClothesShape
                {
                    Cx = cx * k, ShoulderWidth = shoulder * k, CollarTop = collarTop * k, GapWidth = gap * k,
                    Top = TopProfile(w, h, solid, (float)clothes.Height / h), ColumnWidth = k
                };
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

            // Shoulders higher than the clothes' shoulders (a phone photo from further away, a tall hairstyle that puts the
            // estimated chin too low): lift the clothes until they cover them, so no T-shirt shows above the jacket.
            float baseS = s, lift = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                s = below > 0 ? Math.Max(baseS, (H - (collarY - lift)) / below) : baseS;
                float more = ShoulderGap(p, c, s, p.NeckCx - c.Cx * s, collarY - lift - c.CollarTop * s);
                if (more <= 0.5f) break;
                lift = Math.Min(MaxLift * p.HeadWidth, lift + more);
            }
            collarY -= lift;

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

        private const float MaxLift = 0.3f;   // at most this part of the head width: the collar stays under the chin

        /// <summary>
        /// How far the clothes drawn at <paramref name="left"/>, <paramref name="top"/> and scale <paramref name="s"/> must go up
        /// so their top covers the student's shoulders beside the head; 0 when they already do. Hair beside the face and
        /// raised hands are left out, and a few odd columns do not count (the 75th percentile is used).
        /// </summary>
        private static float ShoulderGap(Person p, ClothesShape c, float s, float left, float top)
        {
            if (p.Top == null || c.Top == null) return 0;
            float headL = p.HeadCx - p.HeadWidth * 0.65f, headR = p.HeadCx + p.HeadWidth * 0.65f;
            float highest = p.ChinY - 0.25f * p.HeadWidth;   // higher than this beside the head is hair or a hand
            float margin = 0.03f * p.HeadWidth;              // a little cloth over the shoulder line
            var needs = new List<float>();
            for (int i = 0; i < p.Top.Length; i++)
            {
                float px = (i + 0.5f) * p.ColumnWidth;
                if (px > headL && px < headR) continue;
                float body = p.Top[i];
                if (body < highest) continue;
                int ci = (int)((px - left) / s / c.ColumnWidth);
                if (ci < 0 || ci >= c.Top.Length) continue;
                float cloth = c.Top[ci];
                if (float.IsInfinity(cloth) || float.IsInfinity(body)) continue;   // no cloth / nobody on this column
                needs.Add(top + cloth * s - body + margin);
            }
            if (needs.Count < 4) return 0;
            needs.Sort();
            return Math.Max(0, needs[(int)(needs.Count * 0.75f)]);
        }

        /// <summary>First row (×<paramref name="k"/>) of each column where <paramref name="filled"/> holds on two rows in a row; infinity when never.</summary>
        private static float[] TopProfile(int w, int h, Func<int, int, bool> filled, float k)
        {
            var top = new float[w];
            for (int x = 0; x < w; x++)
            {
                top[x] = float.PositiveInfinity;
                for (int y = 0; y < h - 1; y++)
                    if (filled(x, y) && filled(x, y + 1)) { top[x] = y * k; break; }
            }
            return top;
        }

        // ===================== Far photos =====================
        private const float ZoomBelow = 0.38f;   // head narrower than this part of the card photo: taken from too far away
        private const float HeadShare = 0.48f;   // head width / photo width on studio ID photos
        private const float TopShare = 0.05f;    // space above the hair / photo height on studio ID photos

        /// <summary>
        /// For a photo taken from further away (a phone photo of the whole upper body or more, the head small): the card-shaped
        /// area around the head that a studio ID photo would show. Null when the head is already big enough, or cannot be found
        /// (busy background).
        /// </summary>
        public static Rectangle? HeadCrop(Bitmap photo)
        {
            Person p = FindPerson(photo);
            if (p == null) return null;
            float W = photo.Width, H = photo.Height;
            float cardW = W / H > CardShape ? H * CardShape : W;   // the part CropToCard would keep
            if (p.HeadWidth >= ZoomBelow * cardW) return null;

            float cw = p.HeadWidth / HeadShare, ch = cw / CardShape;
            if (ch > H) { ch = H; cw = ch * CardShape; }
            if (cw > W) { cw = W; ch = cw / CardShape; }
            if (cw >= cardW * 0.92f) return null;   // hardly any closer than the photo as it is

            float x = Math.Max(0, Math.Min(W - cw, p.HeadCx - cw / 2f));
            float y = Math.Max(0, Math.Min(H - ch, p.HeadTop - TopShare * ch));
            Rectangle r = Rectangle.Round(new RectangleF(x, y, cw, ch));
            r.Intersect(new Rectangle(0, 0, photo.Width, photo.Height));
            return r.Width >= 120 && r.Height >= 120 ? r : (Rectangle?)null;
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
