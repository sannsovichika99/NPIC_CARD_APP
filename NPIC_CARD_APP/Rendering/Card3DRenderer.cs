using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace NPIC_CARD_APP.Rendering
{
    /// <summary>
    /// Draws a card turned in space: the front and back are the two faces of one real card (CR80, 0.76 mm thick, 3.18 mm
    /// corners). A small software ray caster, so it needs no 3D library. Used by the 3D card preview
    /// (<see cref="CardPreview3DForm"/>) and for the card video of the Telegram bot (<see cref="SaveVideo"/>).
    /// It needs no window: one instance can be used from any one thread at a time.
    /// </summary>
    internal sealed class Card3DRenderer : IDisposable
    {
        public static readonly Color Backdrop = Color.FromArgb(30, 30, 34);
        private static readonly Color Spotlight = Color.FromArgb(58, 58, 68);

        // ---- Card geometry (mm) and camera ----
        private const double ThicknessMm = 0.76;
        private const double CornerMm = 3.18;
        private const double CameraDistance = 2.8;        // × card width: mild, natural perspective
        private const double MaxRenderWidth = 1150;       // card width in rendered pixels; larger screens scale the frame up

        // ---- Video: one seamless loop of a full turn ----
        public const double VideoYaw = -16;               // degrees at the first frame; + 180 starts on the back
        private const double VideoPitch = 9;

        // Light from the upper left, in front of the card (world space: x right, y up, z toward the viewer).
        private static readonly double LightX, LightY, LightZ;

        static Card3DRenderer()
        {
            double lx = -0.35, ly = 0.5, lz = 0.8, len = Math.Sqrt(lx * lx + ly * ly + lz * lz);
            LightX = lx / len; LightY = ly / len; LightZ = lz / len;
        }

        private Bitmap _front, _back;            // full-resolution card images
        private Texture _texFront, _texBack;     // scaled copies the ray caster samples
        private double[] _outlineX, _outlineY;   // rounded-rectangle outline (mm), counter-clockwise
        private Bitmap _frame;                   // rendered stage: shadow, card rim and face
        private int[] _buf = new int[0];

        public Card3DRenderer()
        {
            WidthMm = CardRenderer.CardWidthMm;
            HeightMm = CardRenderer.CardHeightMm;
            FrontFacing = true;
        }

        /// <summary>The front image, owned by the renderer: setting another one (or null) disposes it.</summary>
        public Bitmap Front
        {
            get { return _front; }
            set
            {
                if (_front != null && _front != value) _front.Dispose();
                _front = value;
                _texFront = null;
            }
        }

        /// <summary>The back image, owned by the renderer like <see cref="Front"/>.</summary>
        public Bitmap Back
        {
            get { return _back; }
            set
            {
                if (_back != null && _back != value) _back.Dispose();
                _back = value;
                _texBack = null;
            }
        }

        public double WidthMm { get; private set; }
        public double HeightMm { get; private set; }

        /// <summary>Which face the last frame showed.</summary>
        public bool FrontFacing { get; private set; }

        /// <summary>What <see cref="RenderFrame"/> drew last, on a transparent background.</summary>
        public Bitmap Frame { get { return _frame; } }

        /// <summary>Frees the memory of a large frame, and with <paramref name="buffer"/> of the pixel buffer too.</summary>
        public void ReleaseFrame(bool buffer)
        {
            if (_frame != null) { _frame.Dispose(); _frame = null; }
            if (buffer) _buf = new int[0];
        }

        public void Dispose()
        {
            Front = null;
            Back = null;
            ReleaseFrame(true);
        }

        /// <summary>Card size follows the images: a vertical design gives a standing card. Call it once they are set.</summary>
        public void UpdateGeometry()
        {
            Bitmap reference = _back ?? _front;
            bool portrait = reference != null && reference.Height > reference.Width;
            WidthMm = portrait ? CardRenderer.CardHeightMm : CardRenderer.CardWidthMm;
            HeightMm = portrait ? CardRenderer.CardWidthMm : CardRenderer.CardHeightMm;

            const int perCorner = 10;
            double hx = WidthMm / 2 - CornerMm, hy = HeightMm / 2 - CornerMm;
            double[] cx = { hx, -hx, -hx, hx }, cy = { hy, hy, -hy, -hy };
            var xs = new List<double>();
            var ys = new List<double>();
            for (int c = 0; c < 4; c++)
            {
                for (int k = 0; k <= perCorner; k++)
                {
                    double a = (c * 90 + 90.0 * k / perCorner) * Math.PI / 180;
                    xs.Add(cx[c] + CornerMm * Math.Cos(a));
                    ys.Add(cy[c] + CornerMm * Math.Sin(a));
                }
            }
            _outlineX = xs.ToArray();
            _outlineY = ys.ToArray();
        }

        // ===================== Video =====================

        /// <summary>
        /// Draws the frame at <paramref name="u"/> (0 … 1) of one full turn that slows down while each face is toward the
        /// viewer and loops seamlessly: yaw speed ∝ 1 − 0.8·cos 4πu, so it is slowest at the front (u = 0, 1) and the back
        /// (u = ½). <paramref name="backdrop"/>: from <see cref="CreateBackdrop"/>, of the size of the frame.
        /// </summary>
        public void DrawVideoFrame(Bitmap frame, Bitmap backdrop, double u, double startYaw)
        {
            double yaw = startYaw + 360 * (u - 0.8 * Math.Sin(4 * Math.PI * u) / (4 * Math.PI));
            double pitch = VideoPitch + 4 * Math.Sin(2 * Math.PI * u);

            var stage = new Rectangle(0, 0, frame.Width, frame.Height);
            double scale = RenderFrame(stage, yaw, pitch, 1);
            using (Graphics g = Graphics.FromImage(frame))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(backdrop, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                DrawStageFrame(g, stage, scale);
            }
        }

        /// <summary>
        /// Writes an .mp4 of the card turning once, starting on the front. Takes some seconds: call it on a worker thread.
        /// When it is cancelled or fails, the unfinished file is deleted. Needs Windows Media Foundation, as
        /// <see cref="Mp4VideoWriter"/> does.
        /// </summary>
        public void SaveVideo(string path, Size size, int framesPerSecond, double seconds, int bitsPerSecond, CancellationToken ct)
        {
            bool done = false;
            try
            {
                using (var writer = new Mp4VideoWriter(path, size.Width, size.Height, framesPerSecond, bitsPerSecond))
                using (var frame = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb))
                using (Bitmap backdrop = CreateBackdrop(size, new Rectangle(Point.Empty, size)))
                {
                    int total = (int)Math.Round(seconds * framesPerSecond);
                    for (int i = 0; i < total; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        DrawVideoFrame(frame, backdrop, (double)i / total, VideoYaw);
                        writer.WriteFrame(frame);
                    }
                    writer.Finish();
                    done = true;
                }
            }
            finally
            {
                if (!done)
                {
                    try { File.Delete(path); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        // ===================== Drawing =====================

        /// <summary>The rendered stage (<see cref="RenderFrame"/>) drawn into <paramref name="stage"/>.</summary>
        public void DrawStageFrame(Graphics g, Rectangle stage, double scale)
        {
            g.CompositingQuality = CompositingQuality.HighSpeed;
            if (scale >= 0.999)
            {
                g.DrawImageUnscaled(_frame, stage.Location);
            }
            else
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_frame, stage);
            }
        }

        /// <summary>Dark background of <paramref name="size"/> with a soft spotlight behind the card in <paramref name="stage"/>.</summary>
        public static Bitmap CreateBackdrop(Size size, Rectangle stage)
        {
            var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (Graphics bg = Graphics.FromImage(bmp))
            {
                bg.Clear(Backdrop);
                var glow = new RectangleF(stage.X + stage.Width * 0.12f, stage.Y - stage.Height * 0.15f,
                                          stage.Width * 0.76f, stage.Height * 1.2f);
                if (glow.Width > 1 && glow.Height > 1)
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddEllipse(glow);
                        using (var brush = new PathGradientBrush(path))
                        {
                            brush.CenterColor = Spotlight;
                            brush.SurroundColors = new[] { Backdrop };
                            bg.FillPath(brush, path);
                        }
                    }
                }
            }
            return bmp;
        }

        /// <summary>
        /// Renders shadow, rim and the visible face into <see cref="_frame"/>; returns the frame's scale to the stage.
        /// The card lies in its own x/y plane (mm, centred, y up); R = Ry(yaw)·Rx(pitch) turns it into the world,
        /// where the camera sits at (0, 0, D) looking down −z.
        /// <paramref name="maxCardPixels"/> caps the card's width in the frame (the frame is then scaled up to the stage).
        /// </summary>
        public double RenderFrame(Rectangle stage, double yawDegrees, double pitchDegrees, double zoom, double maxCardPixels = MaxRenderWidth)
        {
            double cw = WidthMm, ch = HeightMm;
            double fit = Math.Min(stage.Width * 0.62 / cw, stage.Height * 0.64 / ch);
            double screenScale = fit * zoom;
            double renderScale = Math.Min(1.0, maxCardPixels / (cw * screenScale));
            int fw = Math.Max(1, (int)Math.Ceiling(stage.Width * renderScale));
            int fh = Math.Max(1, (int)Math.Ceiling(stage.Height * renderScale));
            if (_frame == null || _frame.Width != fw || _frame.Height != fh)
            {
                if (_frame != null) _frame.Dispose();
                _frame = new Bitmap(fw, fh, PixelFormat.Format32bppPArgb);
            }

            double s = screenScale * renderScale;              // frame pixels per mm at the card's centre
            double camD = CameraDistance * Math.Max(cw, ch);
            double f = s * camD;                               // focal length in frame pixels
            double fcx = fw / 2.0, fcy = fh * 0.46;

            double yaw = yawDegrees * Math.PI / 180, pitch = pitchDegrees * Math.PI / 180;
            double cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pitch), sp = Math.Sin(pitch);
            double r00 = cy, r01 = sy * sp, r02 = sy * cp;
            double r10 = 0, r11 = cp, r12 = -sp;
            double r20 = -sy, r21 = cy * sp, r22 = cy * cp;

            bool front = r22 > 0;                              // camera on the card's +z side
            FrontFacing = front;
            Texture tex = EnsureTexture(front, cw * s);
            double h = ThicknessMm / 2;

            // ---- projected bounds of the 8 box corners ----
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int i = 0; i < 8; i++)
            {
                double x = (i & 1) == 0 ? -cw / 2 : cw / 2, y = (i & 2) == 0 ? -ch / 2 : ch / 2, z = (i & 4) == 0 ? -h : h;
                PointF p = Project(x, y, z, r00, r01, r02, r10, r11, r12, r20, r21, r22, camD, f, fcx, fcy);
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            }

            using (Graphics g = Graphics.FromImage(_frame))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawShadow(g, fcx, fcy + ch * s * 0.66, Math.Max(maxX - minX, cw * s * 0.18), ch * s);
                DrawRim(g, h, r00, r01, r02, r10, r11, r12, r20, r21, r22, camD, f, fcx, fcy);
            }

            if (tex == null) return renderScale;

            var box = Rectangle.FromLTRB((int)Math.Floor(minX) - 2, (int)Math.Floor(minY) - 2,
                                         (int)Math.Ceiling(maxX) + 2, (int)Math.Ceiling(maxY) + 2);
            box.Intersect(new Rectangle(0, 0, fw, fh));
            if (box.Width <= 0 || box.Height <= 0) return renderScale;

            // ---- ray cast the visible face ----
            double zf = front ? h : -h;
            // camera in card space: Rᵀ·(0, 0, D)
            double ccx = r20 * camD, ccy = r21 * camD, ccz = r22 * camD;
            // ray direction in card space for screen offset (sx, sy): d = Rᵀ·(sx, −sy, −f) = A·sx + B·sy + C
            double ax = r00, bx = -r10, cxk = -r20 * f;
            double ay = r01, by = -r11, cyk = -r21 * f;
            double az = r02, bz = -r12, czk = -r22 * f;

            // face normal in the world, toward the camera side that is shown
            double sign = front ? 1 : -1;
            double nx = r02 * sign, ny = r12 * sign, nz = r22 * sign;
            double diffuse = 0.80 + 0.22 * Math.Max(0, nx * LightX + ny * LightY + nz * LightZ);

            // edge anti-aliasing: card millimetres covered by one pixel (wider when the card is seen at an angle)
            double fp = 1 / s / Math.Sqrt(Math.Max(Math.Abs(r22), 0.06));
            double halfFp = fp / 2;

            double halfW = cw / 2, halfH = ch / 2;
            double hx = halfW - CornerMm, hy = halfH - CornerMm, rad = CornerMm;
            int tw = tex.Width, th = tex.Height;
            int[] tp = tex.Pixels;
            double f2 = f * f;

            int bw = box.Width, bh = box.Height;
            if (_buf.Length < bw * bh) _buf = new int[bw * bh];
            int[] buf = _buf;

            BitmapData data = _frame.LockBits(box, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                for (int y = 0; y < bh; y++)
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), buf, y * bw, bw);

                for (int y = 0; y < bh; y++)
                {
                    double syv = box.Y + y + 0.5 - fcy;
                    double rowX = bx * syv + cxk, rowY = by * syv + cyk, rowZ = bz * syv + czk;
                    int row = y * bw;
                    for (int x = 0; x < bw; x++)
                    {
                        double sxv = box.X + x + 0.5 - fcx;
                        double dz = az * sxv + rowZ;
                        if (dz > -1e-9 && dz < 1e-9) continue;
                        double t = (zf - ccz) / dz;
                        if (t <= 0) continue;
                        double px = ccx + t * (ax * sxv + rowX);
                        double py = ccy + t * (ay * sxv + rowY);

                        // signed distance (mm) to the rounded-rectangle edge
                        double qx = (px < 0 ? -px : px) - hx, qy = (py < 0 ? -py : py) - hy;
                        double sd = qx > 0 && qy > 0 ? Math.Sqrt(qx * qx + qy * qy) - rad : Math.Max(qx, qy) - rad;
                        if (sd >= halfFp) continue;
                        double cov = sd <= -halfFp ? 1 : 0.5 - sd / fp;

                        // texture coordinates; the back is seen from behind, so its x runs the other way
                        double u = front ? (px + halfW) / cw : (halfW - px) / cw;
                        double v = (halfH - py) / ch;
                        double fx = u * tw - 0.5, fy = v * th - 0.5;
                        if (fx < 0) fx = 0; else if (fx > tw - 1) fx = tw - 1;
                        if (fy < 0) fy = 0; else if (fy > th - 1) fy = th - 1;
                        int x0 = (int)fx, y0 = (int)fy;
                        int x1 = x0 + 1 < tw ? x0 + 1 : x0, y1 = y0 + 1 < th ? y0 + 1 : y0;
                        int wx = (int)((fx - x0) * 256), wy = (int)((fy - y0) * 256);
                        int c00 = tp[y0 * tw + x0], c10 = tp[y0 * tw + x1], c01 = tp[y1 * tw + x0], c11 = tp[y1 * tw + x1];

                        int ta = Lerp4(c00, c10, c01, c11, wx, wy, 24);
                        double alpha = cov * ta / 255.0;
                        if (alpha <= 0.002) continue;
                        int tr = Lerp4(c00, c10, c01, c11, wx, wy, 16);
                        int tg = Lerp4(c00, c10, c01, c11, wx, wy, 8);
                        int tb = Lerp4(c00, c10, c01, c11, wx, wy, 0);

                        // glossy laminate: Blinn-Phong highlight; view vector = −ray direction
                        double inv = 1 / Math.Sqrt(sxv * sxv + syv * syv + f2);
                        double hvx = LightX - sxv * inv, hvy = LightY + syv * inv, hvz = LightZ + f * inv;
                        double ndh = (nx * hvx + ny * hvy + nz * hvz) / Math.Sqrt(hvx * hvx + hvy * hvy + hvz * hvz);
                        double spec = 0;
                        if (ndh > 0)
                        {
                            double p2 = ndh * ndh, p4 = p2 * p2, p8 = p4 * p4, p16 = p8 * p8, p64 = p16 * p16 * p16 * p16;
                            spec = (0.42 * p64 + 0.06 * p8) * 255;
                        }

                        double rr = tr * diffuse + spec, gg = tg * diffuse + spec, bb = tb * diffuse + spec;
                        if (rr > 255) rr = 255;
                        if (gg > 255) gg = 255;
                        if (bb > 255) bb = 255;

                        int oa = (int)(alpha * 255 + 0.5);
                        int pr = (int)(rr * alpha + 0.5), og = (int)(gg * alpha + 0.5), ob = (int)(bb * alpha + 0.5);
                        int i = row + x;
                        if (oa < 255)
                        {
                            int d = buf[i];
                            double rest = 1 - alpha;
                            oa = Math.Min(255, oa + (int)(((d >> 24) & 255) * rest));
                            pr = Math.Min(255, pr + (int)(((d >> 16) & 255) * rest));
                            og = Math.Min(255, og + (int)(((d >> 8) & 255) * rest));
                            ob = Math.Min(255, ob + (int)((d & 255) * rest));
                        }
                        buf[i] = (oa << 24) | (pr << 16) | (og << 8) | ob;
                    }
                }

                for (int y = 0; y < bh; y++)
                    Marshal.Copy(buf, y * bw, IntPtr.Add(data.Scan0, y * data.Stride), bw);
            }
            finally
            {
                _frame.UnlockBits(data);
            }
            return renderScale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Lerp4(int c00, int c10, int c01, int c11, int wx, int wy, int shift)
        {
            int top = ((c00 >> shift) & 255) * (256 - wx) + ((c10 >> shift) & 255) * wx;
            int bottom = ((c01 >> shift) & 255) * (256 - wx) + ((c11 >> shift) & 255) * wx;
            return (top * (256 - wy) + bottom * wy) >> 16;
        }

        private static PointF Project(double x, double y, double z,
                                      double r00, double r01, double r02, double r10, double r11, double r12,
                                      double r20, double r21, double r22, double camD, double f, double fcx, double fcy)
        {
            double wx = r00 * x + r01 * y + r02 * z;
            double wy = r10 * x + r11 * y + r12 * z;
            double wz = r20 * x + r21 * y + r22 * z;
            double depth = Math.Max(1e-3, camD - wz);
            return new PointF((float)(fcx + f * wx / depth), (float)(fcy - f * wy / depth));
        }

        /// <summary>Soft contact shadow on an imaginary floor below the card; narrows as the card turns edge-on.</summary>
        private static void DrawShadow(Graphics g, double cx, double cy, double width, double cardHeightPx)
        {
            float w = (float)(width * 0.92), hgt = (float)Math.Max(8, cardHeightPx * 0.13);
            var rect = new RectangleF((float)cx - w / 2, (float)cy - hgt / 2, w, hgt);
            if (rect.Width < 2 || rect.Height < 2) return;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using (var brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = Color.FromArgb(120, 0, 0, 0);
                    brush.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                    g.FillPath(brush, path);
                }
            }
        }

        /// <summary>The card's 0.76 mm edge: one shaded quad per outline segment that faces the camera.</summary>
        private void DrawRim(Graphics g, double h,
                             double r00, double r01, double r02, double r10, double r11, double r12,
                             double r20, double r21, double r22, double camD, double f, double fcx, double fcy)
        {
            int n = _outlineX.Length;
            var quad = new PointF[4];
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                double x0 = _outlineX[i], y0 = _outlineY[i], x1 = _outlineX[j], y1 = _outlineY[j];
                double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-9) continue;
                double nlx = dy / len, nly = -dx / len;                       // outward (outline is counter-clockwise)

                double nwx = r00 * nlx + r01 * nly, nwy = r10 * nlx + r11 * nly, nwz = r20 * nlx + r21 * nly;
                double mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
                double mwx = r00 * mx + r01 * my, mwy = r10 * mx + r11 * my, mwz = r20 * mx + r21 * my;
                if (nwx * -mwx + nwy * -mwy + nwz * (camD - mwz) <= 0) continue;   // faces away

                double light = 0.50 + 0.50 * Math.Max(0, nwx * LightX + nwy * LightY + nwz * LightZ);
                int c = (int)Math.Min(255, 236 * light);
                using (var brush = new SolidBrush(Color.FromArgb(255, c, c, Math.Min(255, c + 4))))
                using (var pen = new Pen(brush.Color, 1f))
                {
                    quad[0] = Project(x0, y0, h, r00, r01, r02, r10, r11, r12, r20, r21, r22, camD, f, fcx, fcy);
                    quad[1] = Project(x1, y1, h, r00, r01, r02, r10, r11, r12, r20, r21, r22, camD, f, fcx, fcy);
                    quad[2] = Project(x1, y1, -h, r00, r01, r02, r10, r11, r12, r20, r21, r22, camD, f, fcx, fcy);
                    quad[3] = Project(x0, y0, -h, r00, r01, r02, r10, r11, r12, r20, r21, r22, camD, f, fcx, fcy);
                    g.FillPolygon(brush, quad);
                    g.DrawPolygon(pen, quad);   // closes the hairline seams between neighbouring quads
                }
            }
        }

        /// <summary>Scaled copy of the face image, rebuilt only when the on-screen size changes a lot.</summary>
        private Texture EnsureTexture(bool front, double cardPixels)
        {
            Bitmap source = front ? _front : _back;
            if (source == null) return null;
            int target = (int)Math.Min(source.Width, Math.Max(64, Math.Ceiling(cardPixels * 1.3)));
            Texture tex = front ? _texFront : _texBack;
            if (tex == null || tex.Width < target * 0.8 || tex.Width > target * 1.6)
            {
                tex = new Texture(source, target);
                if (front) _texFront = tex; else _texBack = tex;
            }
            return tex;
        }

        /// <summary>ARGB pixels of a card face, high-quality scaled to about the size it is drawn at.</summary>
        private sealed class Texture
        {
            public readonly int Width, Height;
            public readonly int[] Pixels;

            public Texture(Bitmap source, int width)
            {
                width = Math.Max(16, Math.Min(width, source.Width));
                int height = Math.Max(1, (int)Math.Round(width * (double)source.Height / source.Width));
                Width = width;
                Height = height;
                Pixels = new int[width * height];

                using (var scaled = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(scaled))
                    using (var attributes = new ImageAttributes())
                    {
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        attributes.SetWrapMode(WrapMode.TileFlipXY);   // no dark fringe along the edges
                        g.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0, source.Width, source.Height,
                                    GraphicsUnit.Pixel, attributes);
                    }
                    BitmapData data = scaled.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly,
                                                      PixelFormat.Format32bppArgb);
                    try
                    {
                        for (int y = 0; y < height; y++)
                            Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), Pixels, y * width, width);
                    }
                    finally
                    {
                        scaled.UnlockBits(data);
                    }
                }
            }
        }
    }
}
