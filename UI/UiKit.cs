using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerHUB.UI
{
    // 设置页里一行的分组位置：决定圆角落在哪几个角，以及行底是否画分隔线
    internal enum RowGroupPosition { Single, First, Middle, Last }

    internal static class UiSpace
    {
        public const int XSmall = 4;
        public const int Small = 8;
        public const int Medium = 12;
        public const int Large = 16;
        public const int ExtraLarge = 24;
    }

    // 界面度量、字体与通用绘制工具：托盘弹出面板与各控件共用
    internal static class UiKit
    {
        // ---- DPI ----

        // 度量基准：设计稿在 120 DPI（125%）机器上定稿，故以 120 为锚点等比缩放。
        // 120 DPI 时 S() 恒等，100%/150% 机器上留白与色点跟着字号一起缩。
        public static readonly float Dpi = GetDeviceDpi();

        private static float GetDeviceDpi()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX;
        }

        public static int S(int designPx)
        {
            return (int)Math.Round(designPx * Dpi / 120f);
        }

        public static float S(float designPx)
        {
            return designPx * Dpi / 120f;
        }

        public const string TextFamily = "Microsoft YaHei UI";

        private static Font F(float designPt, FontStyle style)
        {
            float pt = designPt * Dpi / 120f;
            return new Font(TextFamily, pt, style);
        }

        // 面板全局字体（进程生命周期内复用，不随控件销毁）
        public static readonly Font FontBrand = F(10.5f, FontStyle.Bold);
        public static readonly Font FontSection = F(8.75f, FontStyle.Bold);
        public static readonly Font FontName = F(9.5f, FontStyle.Regular);
        public static readonly Font FontStrong = F(9.5f, FontStyle.Bold);
        public static readonly Font FontCaption = F(8.25f, FontStyle.Regular);
        public static readonly Font FontPercent = F(14.5f, FontStyle.Bold);
        public static readonly Font FontChip = F(8.25f, FontStyle.Regular);
        public static readonly Font FontChipBold = F(8.25f, FontStyle.Bold);

        // ---- 路径 ----

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            return RoundedRect(r, radius, radius, radius, radius);
        }

        // 四角独立圆角的圆角矩形：设置页分组行只在组的首/尾圆角
        public static GraphicsPath RoundedRect(RectangleF r, float topLeft, float topRight, float bottomRight, float bottomLeft)
        {
            var path = new GraphicsPath();
            float max = Math.Min(r.Width, r.Height) / 2f;
            topLeft = Math.Max(0f, Math.Min(topLeft, max));
            topRight = Math.Max(0f, Math.Min(topRight, max));
            bottomRight = Math.Max(0f, Math.Min(bottomRight, max));
            bottomLeft = Math.Max(0f, Math.Min(bottomLeft, max));
            float d;
            if (topLeft > 0f) { d = topLeft * 2f; path.AddArc(r.X, r.Y, d, d, 180f, 90f); } else path.AddLine(r.X, r.Y, r.X + 0.01f, r.Y);
            if (topRight > 0f) { d = topRight * 2f; path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f); } else path.AddLine(r.Right, r.Y, r.Right, r.Y + 0.01f);
            if (bottomRight > 0f) { d = bottomRight * 2f; path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f); } else path.AddLine(r.Right, r.Bottom, r.Right - 0.01f, r.Bottom);
            if (bottomLeft > 0f) { d = bottomLeft * 2f; path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f); } else path.AddLine(r.X, r.Bottom, r.X, r.Bottom - 0.01f);
            path.CloseFigure();
            return path;
        }

        // 六段式闪电（圆角拐点），中心 + 缩放可调
        public static GraphicsPath BoltPath(float cx, float cy, float s)
        {
            PointF[] pts =
            {
                new PointF(cx + 2.5f * s, cy - 6f * s),
                new PointF(cx - 4.5f * s, cy + 1.5f * s),
                new PointF(cx - 0.5f * s, cy + 1.5f * s),
                new PointF(cx - 2.5f * s, cy + 6f * s),
                new PointF(cx + 4.5f * s, cy - 2f * s),
                new PointF(cx + 0.5f * s, cy - 2f * s)
            };
            var path = new GraphicsPath();
            path.AddPolygon(pts);
            return path;
        }

        // ---- 配色工具 ----

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        // Plan ranks use tertiary and primary; the error role stays reserved for faults and low battery.
        public static Color Accent(int rank)
        {
            if (rank == 0) return UiColors.Normal;
            if (rank == 2) return UiColors.Tertiary;
            return UiColors.Balanced;
        }

        public static Color AccentLight(int rank)
        {
            return Mix(Accent(rank), Color.White, 0.22f);
        }

        public static Color Tint(int rank)
        {
            return ThemeManager.IsDark
                ? Mix(Accent(rank), UiColors.Card, 0.74f)
                : Mix(Accent(rank), Color.White, 0.86f);
        }

        // Exit action color with enough contrast in both themes.
        public static Color DangerInk()
        {
            return UiColors.Low;
        }

        // Danger-button hover surface.
        public static Color DangerFill()
        {
            return UiColors.ErrorContainer;
        }

        // Cards are filled by default; pass a border color when an outline is needed.
        public static void PaintCard(Graphics g, RectangleF r, float radius, Color fill, Color border = default(Color))
        {
            using (GraphicsPath path = RoundedRect(r, radius))
            using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
            if (border.A == 0) return;
            RectangleF inset = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            using (GraphicsPath path = RoundedRect(inset, Math.Max(1f, radius - 0.5f)))
            using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
        }

        // 设置页分组行的卡片底：首行圆上角、末行圆下角，中间行直角；单行即完整圆角卡片
        public static void PaintRowSurface(Graphics g, RectangleF r, Color fill, RowGroupPosition group)
        {
            float radius = S(12f);
            bool top = group == RowGroupPosition.Single || group == RowGroupPosition.First;
            bool bottom = group == RowGroupPosition.Single || group == RowGroupPosition.Last;
            using (GraphicsPath path = RoundedRect(r, top ? radius : 0f, top ? radius : 0f, bottom ? radius : 0f, bottom ? radius : 0f))
            using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
        }

        public static void PaintRowOutline(Graphics g, RectangleF r, RowGroupPosition group)
        {
            float radius = S(12f);
            bool top = group == RowGroupPosition.Single || group == RowGroupPosition.First;
            bool bottom = group == RowGroupPosition.Single || group == RowGroupPosition.Last;
            RectangleF inset = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            using (GraphicsPath path = RoundedRect(inset, top ? radius : 0f, top ? radius : 0f, bottom ? radius : 0f, bottom ? radius : 0f))
            using (Pen pen = new Pen(UiColors.Primary, 1f)) g.DrawPath(pen, path);
        }

        // 分组行之间的细分隔线：左右各缩进 16，像素对齐
        public static void PaintRowDivider(Graphics g, int width, int height)
        {
            int inset = S(16);
            int thickness = Math.Max(1, S(1));
            using (SolidBrush brush = new SolidBrush(UiColors.Line))
                g.FillRectangle(brush, inset, height - thickness, Math.Max(1, width - inset * 2), thickness);
        }

        public static bool RowHasDivider(RowGroupPosition group)
        {
            return group == RowGroupPosition.First || group == RowGroupPosition.Middle;
        }

        // Text is aligned by baseline so the mixed Chinese/Latin fallback glyphs don't appear vertically uneven.

        public static int AscentPx(Graphics g, Font font)
        {
            FontFamily family = font.FontFamily;
            float em = family.GetEmHeight(font.Style);
            if (em <= 0f) em = 1f;
            return (int)Math.Round(family.GetCellAscent(font.Style) / em * font.SizeInPoints * g.DpiY / 72f);
        }

        public static int DescentPx(Graphics g, Font font)
        {
            FontFamily family = font.FontFamily;
            float em = family.GetEmHeight(font.Style);
            if (em <= 0f) em = 1f;
            return (int)Math.Round(family.GetCellDescent(font.Style) / em * font.SizeInPoints * g.DpiY / 72f);
        }

        // 让该字体的行框在 [top, top+height] 内垂直居中，返回此时基线所在的 y
        public static int BaselineForCenteredLine(Graphics g, Font font, int top, int height)
        {
            int ascent = AscentPx(g, font);
            int line = ascent + DescentPx(g, font);
            return top + (height - line) / 2 + ascent;
        }

        public static void DrawOnBaseline(Graphics g, string text, Font font, int x, int width, int baselineY, Color color, TextFormatFlags horizontal)
        {
            int ascent = AscentPx(g, font);
            int descent = DescentPx(g, font);
            Rectangle rect = new Rectangle(x, baselineY - ascent, width, ascent + descent + S(4));
            TextRenderer.DrawText(g, text, font, rect, color,
                horizontal | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        // 与 TextRenderer 实际出字一致的文字宽度（不加内边距），用于胶囊、分段控件等需要精确居中的地方
        public static int MeasureTextWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
        }

        // 设置页通用：标题 + 说明；enabled=false 时标题与说明用禁用色
        public static void DrawRowText(Graphics g, string title, string caption, int left, int width, bool enabled = true)
        {
            int baselineY = BaselineForCenteredLine(g, FontStrong, S(8), S(22));
            DrawOnBaseline(g, title, FontStrong, left, width, baselineY, enabled ? UiColors.TextMain : UiColors.DisabledText, TextFormatFlags.Left);
            if (!string.IsNullOrEmpty(caption))
                TextRenderer.DrawText(g, caption, FontCaption,
                    new Rectangle(left, S(30), width, S(18)), enabled ? UiColors.TextSub : UiColors.DisabledText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        // ---- Toggle switch ----
        // Track and thumb colors adapt to enabled and disabled states.

        public static void DrawToggle(Graphics g, int x, int y, bool on, bool enabled = true)
        {
            int trackW = S(49), trackH = S(28), knob = S(20);
            int inset = (trackH - knob) / 2;
            Rectangle track = new Rectangle(x, y, trackW, trackH);
            Color trackColor = enabled
                ? (on ? UiColors.SwitchOnTrack : UiColors.SwitchOffTrack)
                : (on ? UiColors.SwitchDisabledOnTrack : UiColors.SwitchDisabledOffTrack);
            using (GraphicsPath path = RoundedRect(track, trackH / 2f))
            using (SolidBrush b = new SolidBrush(trackColor)) g.FillPath(b, path);
            int knobX = on ? track.Right - inset - knob : track.X + inset;
            int knobY = track.Y + inset;
            if (enabled)
            {
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(36, 20, 30, 50)))
                    g.FillEllipse(shadow, knobX, knobY + S(1), knob, knob);
            }
            Color thumb = enabled
                ? (on ? UiColors.SwitchOnThumb : UiColors.SwitchOffThumb)
                : (on ? UiColors.SwitchDisabledOnThumb : UiColors.SwitchDisabledOffThumb);
            using (SolidBrush b = new SolidBrush(thumb)) g.FillEllipse(b, knobX, knobY, knob, knob);
        }

    }
}
