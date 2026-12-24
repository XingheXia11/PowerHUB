using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;

namespace PowerHUB.UI
{
    // 应用 / 托盘图标：渐变圆角方块 + 白色电池（内含闪电），颜色随档位变化
    internal static class AppIcons
    {
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        // Plan-rank colors are shared by the tray icon and popup UI.
        private static void ThemePalette(int rank, out Color top, out Color mid, out Color bottom, out Color inner)
        {
            if (rank == 0)      { top = C(0x6E, 0xE9, 0x97); mid = C(0x34, 0xC7, 0x59); bottom = C(0x1F, 0xA8, 0x45); inner = C(0x1B, 0x9A, 0x3E); }
            else if (rank == 2) { top = C(0xFF, 0x8A, 0x78); mid = C(0xFF, 0x3B, 0x30); bottom = C(0xDE, 0x2C, 0x22); inner = C(0xC8, 0x28, 0x1F); }
            else                { top = C(0x6E, 0xAA, 0xFF); mid = C(0x34, 0x82, 0xFF); bottom = C(0x25, 0x68, 0xE0); inner = C(0x1D, 0x57, 0xC4); }
        }

        // 托盘图标按托盘真实显示尺寸出图：超采样绘制后高质量缩到目标尺寸，系统零缩放显示
        public static Icon CreateTrayIcon(int rank)
        {
            int target = (int)Math.Round(16f * UiKit.Dpi / 96f);
            if (target < 16) target = 16;
            if (target > 64) target = 64;

            using (Bitmap bmp = RenderIconBitmap(rank, target))
            {
                IntPtr hIcon = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
                finally { DestroyIcon(hIcon); }
            }
        }

        // 2x（小尺寸 4x）超采样画布绘制（画法使用 64 逻辑坐标），再双三次缩到 size
        public static Bitmap RenderIconBitmap(int rank, int size)
        {
            bool small = size <= 28; // 托盘 16~20px：细节会被插值抹平，改走简化画法
            int ss = Math.Max(2, size * (small ? 4 : 2));
            using (var design = new Bitmap(ss, ss))
            using (Graphics gd = Graphics.FromImage(design))
            {
                gd.SmoothingMode = SmoothingMode.AntiAlias;
                gd.ScaleTransform(ss / 64f, ss / 64f);
                DrawIconArtwork(gd, rank, small);

                var bmp = new Bitmap(size, size);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.DrawImage(design, new Rectangle(0, 0, size, size), new Rectangle(0, 0, ss, ss), GraphicsUnit.Pixel);
                }
                return bmp;
            }
        }

        private static void DrawIconArtwork(Graphics gd, int rank, bool small)
        {
            Color top, mid, bottom, inner;
            ThemePalette(rank, out top, out mid, out bottom, out inner);

            using (GraphicsPath tile = Squircle(new RectangleF(0.5f, 0.5f, 63f, 63f)))
            {
                using (var gradient = new LinearGradientBrush(new Rectangle(0, 0, 64, 64), top, bottom, 90f))
                {
                    var blend = new ColorBlend(3);
                    blend.Colors = new[] { top, mid, bottom };
                    blend.Positions = new[] { 0f, 0.55f, 1f };
                    gradient.InterpolationColors = blend;
                    gd.FillPath(gradient, tile);
                }
                // 顶部受光 + 底部轻微压暗 + 内圈高光描边，让圆角方块更有体积感；小尺寸上这些细节会被插值抹平，故省略
                if (!small)
                {
                    gd.SetClip(tile);
                    using (var sheen = new LinearGradientBrush(new RectangleF(0f, 0f, 64f, 30f),
                        Color.FromArgb(34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                        gd.FillRectangle(sheen, new RectangleF(0f, 0f, 64f, 30f));
                    using (var shade = new LinearGradientBrush(new RectangleF(0f, 40f, 64f, 24f),
                        Color.FromArgb(0, 0, 0, 0), Color.FromArgb(22, 0, 0, 0), 90f))
                        gd.FillRectangle(shade, new RectangleF(0f, 40f, 64f, 24f));
                    gd.ResetClip();
                    using (GraphicsPath rim = Squircle(new RectangleF(1.5f, 1.5f, 61f, 61f)))
                    using (var rimPen = new Pen(Color.FromArgb(38, 255, 255, 255), 1.2f))
                        gd.DrawPath(rimPen, rim);
                }
            }

            if (small)
            {
                // 托盘 16~20px：实心白电池 + 档位色实心闪电，小尺寸也清晰可辨
                using (var white = new SolidBrush(Color.White))
                {
                    using (GraphicsPath body = UiKit.RoundedRect(new RectangleF(11f, 21.5f, 36f, 21f), 5.5f))
                        gd.FillPath(white, body);
                    using (GraphicsPath cap = UiKit.RoundedRect(new RectangleF(49.5f, 27f, 6f, 11f), 2.4f))
                        gd.FillPath(white, cap);
                }
                PointF[] bolt = IconPainter.BoltPoints(29.5f, 32f, 0.86f);
                using (var fill = new SolidBrush(inner)) gd.FillPolygon(fill, bolt);
                using (var rounder = new Pen(inner, 2.8f) { LineJoin = LineJoin.Round }) gd.DrawPolygon(rounder, bolt);
                return;
            }

            // 大尺寸：和界面图标同一套线性语言——白色圆头描边的电池 + 线稿闪电，电池内填一层淡玻璃高光
            RectangleF bodyRect = new RectangleF(11.5f, 20.5f, 33.5f, 23f);
            using (GraphicsPath body = UiKit.RoundedRect(bodyRect, 7f))
            using (var glass = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                gd.FillPath(glass, body);
            using (var white = new SolidBrush(Color.White))
            using (var cap = UiKit.RoundedRect(new RectangleF(49.5f, 26.8f, 5.2f, 10.4f), 2.6f))
                gd.FillPath(white, cap);
            using (var pen = new Pen(Color.White, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                using (GraphicsPath body = UiKit.RoundedRect(bodyRect, 7f))
                    gd.DrawPath(pen, body);
                gd.DrawPolygon(pen, IconPainter.BoltPoints(28.25f, 32f, 0.66f));
            }
        }

        // iOS 风格连续圆角：超椭圆 |x/a|^n + |y/b|^n = 1（n≈5），采样成多边形
        private static GraphicsPath Squircle(RectangleF r)
        {
            var path = new GraphicsPath();
            const int steps = 192;
            const double n = 5.0;
            double p = 2.0 / n;
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float a = r.Width / 2f;
            float b = r.Height / 2f;
            PointF[] pts = new PointF[steps];
            for (int i = 0; i < steps; i++)
            {
                double t = 2.0 * Math.PI * i / steps;
                double ct = Math.Cos(t);
                double st = Math.Sin(t);
                pts[i] = new PointF(
                    (float)(cx + a * Math.Sign(ct) * Math.Pow(Math.Abs(ct), p)),
                    (float)(cy + b * Math.Sign(st) * Math.Pow(Math.Abs(st), p)));
            }
            path.AddPolygon(pts);
            return path;
        }

        // /export-icons：导出三档图标 PNG（256px）到 assets/，供 README 配图
        public static void ExportIcons(string dir)
        {
            string[] names = { "green", "blue", "red" };
            string outDir = Path.Combine(dir, "assets");
            Directory.CreateDirectory(outDir);
            for (int rank = 0; rank < 3; rank++)
            {
                string file = Path.Combine(outDir, "icon-" + names[rank] + ".png");
                using (Bitmap bmp = RenderIconBitmap(rank, 256))
                    bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
    }
}
