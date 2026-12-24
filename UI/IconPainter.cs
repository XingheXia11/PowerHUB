using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PowerHUB.UI
{
    // 界面里所有图标的统一名称
    internal enum UiIcon
    {
        None,
        Power, Refresh, Sliders, LogOut, Gear, ArrowLeft,
        Sun, Moon, Monitor,
        Bolt, Wifi, Bluetooth, Plug, Unplug, Check, Warn,
        Battery, BatteryLow, Timer, Bookmark, Bell, Flask,
        Mouse, Headset, Keyboard, Controller
    }

    // 统一图标绘制器：全部图标画在同一张 24×24 网格上，统一线宽、圆头端点、圆角连接，只描边不填充；
    // 尺寸由调用方给的槽位决定（等比缩放），同一套画法在 12~22px 下保持一致的视觉重量。
    internal static class IconPainter
    {
        private const float Grid = 24f;

        // 统一闪电形状（24 网格归一化坐标），界面线稿与应用图标共用同一轮廓
        private static readonly PointF[] BoltTemplate =
        {
            new PointF(13.2f, 2.5f), new PointF(4.5f, 13.5f), new PointF(10.8f, 13.5f),
            new PointF(10.2f, 21.5f), new PointF(19.5f, 10.5f), new PointF(13f, 10.5f)
        };

        // 把 24 网格闪电缩放到任意坐标系（cx/cy 为 24 网格中心 (12,12) 的目标位置，scale 为目标网格/24）
        public static PointF[] BoltPoints(float cx, float cy, float scale)
        {
            PointF[] pts = new PointF[BoltTemplate.Length];
            for (int i = 0; i < pts.Length; i++)
                pts[i] = new PointF(cx + (BoltTemplate[i].X - 12f) * scale, cy + (BoltTemplate[i].Y - 12f) * scale);
            return pts;
        }

        public static void Draw(Graphics g, RectangleF slot, UiIcon icon, Color color, float weight = 2f)
        {
            if (icon == UiIcon.None) return;
            float size = Math.Min(slot.Width, slot.Height);
            if (size <= 0f) return;
            float left = slot.X + (slot.Width - size) / 2f;
            float top = slot.Y + (slot.Height - size) / 2f;
            GraphicsState state = g.Save();
            g.TranslateTransform(left, top);
            g.ScaleTransform(size / Grid, size / Grid);
            using (Pen pen = new Pen(color, weight) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (SolidBrush solid = new SolidBrush(color))
            {
                DrawIcon(g, pen, solid, icon);
            }
            g.Restore(state);
        }

        // 在 outer 中央画一个 boxSize 大小（设计像素已缩放好）的图标
        public static void DrawCentered(Graphics g, Rectangle outer, int boxSize, UiIcon icon, Color color, float weight = 2f)
        {
            int x = outer.X + (outer.Width - boxSize) / 2;
            int y = outer.Y + (outer.Height - boxSize) / 2;
            Draw(g, new RectangleF(x, y, boxSize, boxSize), icon, color, weight);
        }

        private static void DrawIcon(Graphics g, Pen pen, SolidBrush solid, UiIcon icon)
        {
            switch (icon)
            {
                case UiIcon.Power:
                    g.DrawLine(pen, 12f, 3f, 12f, 12f);
                    g.DrawArc(pen, 4f, 5f, 16f, 16f, 300f, 300f);
                    break;

                case UiIcon.Refresh:
                    g.DrawArc(pen, 3f, 3f, 18f, 18f, 180f, 135f);
                    g.DrawLine(pen, 18.36f, 5.64f, 21f, 8f);
                    g.DrawLines(pen, new PointF[] { new PointF(21f, 3f), new PointF(21f, 8f), new PointF(16f, 8f) });
                    g.DrawArc(pen, 3f, 3f, 18f, 18f, 0f, 135f);
                    g.DrawLine(pen, 5.64f, 18.36f, 3f, 16f);
                    g.DrawLines(pen, new PointF[] { new PointF(8f, 16f), new PointF(3f, 16f), new PointF(3f, 21f) });
                    break;

                case UiIcon.Sliders:
                    g.DrawLine(pen, 3f, 6f, 7f, 6f);
                    g.DrawLine(pen, 11f, 6f, 21f, 6f);
                    g.DrawEllipse(pen, 7f, 4f, 4f, 4f);
                    g.DrawLine(pen, 3f, 12f, 13f, 12f);
                    g.DrawLine(pen, 17f, 12f, 21f, 12f);
                    g.DrawEllipse(pen, 13f, 10f, 4f, 4f);
                    g.DrawLine(pen, 3f, 18f, 6f, 18f);
                    g.DrawLine(pen, 10f, 18f, 21f, 18f);
                    g.DrawEllipse(pen, 6f, 16f, 4f, 4f);
                    break;

                case UiIcon.LogOut:
                    g.DrawLine(pen, 9f, 21f, 5f, 21f);
                    g.DrawArc(pen, 3f, 17f, 4f, 4f, 90f, 90f);
                    g.DrawLine(pen, 3f, 19f, 3f, 5f);
                    g.DrawArc(pen, 3f, 3f, 4f, 4f, 180f, 90f);
                    g.DrawLine(pen, 5f, 3f, 9f, 3f);
                    g.DrawLines(pen, new PointF[] { new PointF(15f, 17f), new PointF(20f, 12f), new PointF(15f, 7f) });
                    g.DrawLine(pen, 20f, 12f, 9f, 12f);
                    break;

                case UiIcon.Gear:
                    // 8 齿齿轮：齿顶两段 + 齿根两段交替，圆角连接，中心留一个圆孔
                    PointF[] gear = new PointF[32];
                    for (int k = 0; k < 8; k++)
                    {
                        double b = k * Math.PI / 4.0;
                        gear[k * 4] = Polar(12f, 12f, 8.8f, b - 0.19);
                        gear[k * 4 + 1] = Polar(12f, 12f, 8.8f, b + 0.19);
                        gear[k * 4 + 2] = Polar(12f, 12f, 6.7f, b + 0.30);
                        gear[k * 4 + 3] = Polar(12f, 12f, 6.7f, b + 0.485);
                    }
                    g.DrawPolygon(pen, gear);
                    g.DrawEllipse(pen, 8.9f, 8.9f, 6.2f, 6.2f);
                    break;

                case UiIcon.ArrowLeft:
                    g.DrawLine(pen, 19f, 12f, 5f, 12f);
                    g.DrawLines(pen, new PointF[] { new PointF(11f, 18f), new PointF(5f, 12f), new PointF(11f, 6f) });
                    break;

                case UiIcon.Sun:
                    g.DrawEllipse(pen, 8f, 8f, 8f, 8f);
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        g.DrawLine(pen,
                            12f + (float)Math.Cos(a) * 7.3f, 12f + (float)Math.Sin(a) * 7.3f,
                            12f + (float)Math.Cos(a) * 10.4f, 12f + (float)Math.Sin(a) * 10.4f);
                    }
                    break;

                case UiIcon.Moon:
                    using (GraphicsPath moon = new GraphicsPath())
                    {
                        moon.AddArc(3f, 4f, 17f, 17f, -70f, -275f);
                        moon.AddArc(13f, 2.15f, 12.6f, 12.6f, 86.3f, 132.6f);
                        moon.CloseFigure();
                        g.DrawPath(pen, moon);
                    }
                    break;

                case UiIcon.Monitor:
                    using (GraphicsPath screen = UiKit.RoundedRect(new RectangleF(2.5f, 3.5f, 19f, 13f), 2.2f))
                        g.DrawPath(pen, screen);
                    g.DrawLine(pen, 12f, 16.5f, 12f, 20.5f);
                    g.DrawLine(pen, 8f, 20.5f, 16f, 20.5f);
                    break;

                case UiIcon.Bolt:
                    g.DrawPolygon(pen, BoltTemplate);
                    break;

                case UiIcon.Wifi:
                    g.DrawArc(pen, 2f, 8.5f, 20f, 20f, 225f, 90f);
                    g.DrawArc(pen, 5.4f, 11.9f, 13.2f, 13.2f, 225f, 90f);
                    g.DrawArc(pen, 8.8f, 15.3f, 6.4f, 6.4f, 225f, 90f);
                    Dot(g, solid, 12f, 18.9f, 0.95f);
                    break;

                case UiIcon.Bluetooth:
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(7f, 7f), new PointF(17f, 17f), new PointF(12f, 22f),
                        new PointF(12f, 2f), new PointF(17f, 7f), new PointF(7f, 17f)
                    });
                    break;

                case UiIcon.Plug:
                    DrawPlug(g, pen);
                    break;

                case UiIcon.Unplug:
                    DrawPlug(g, pen);
                    g.DrawLine(pen, 3f, 21f, 21f, 3f);
                    break;

                case UiIcon.Check:
                    g.DrawLines(pen, new PointF[] { new PointF(20f, 6.5f), new PointF(9f, 17.5f), new PointF(4f, 12.5f) });
                    break;

                case UiIcon.Warn:
                    g.DrawPolygon(pen, new PointF[] { new PointF(12f, 3.8f), new PointF(21f, 19.5f), new PointF(3f, 19.5f) });
                    g.DrawLine(pen, 12f, 9.5f, 12f, 13.8f);
                    Dot(g, solid, 12f, 17f, 0.95f);
                    break;

                case UiIcon.Battery:
                case UiIcon.BatteryLow:
                    using (GraphicsPath body = UiKit.RoundedRect(new RectangleF(2f, 7f, 16f, 10f), 2.5f))
                        g.DrawPath(pen, body);
                    g.DrawLine(pen, 21.5f, 10.5f, 21.5f, 13.5f);
                    g.DrawLine(pen, 6f, 11f, 6f, 13f);
                    if (icon == UiIcon.Battery) g.DrawLine(pen, 10f, 11f, 10f, 13f);
                    break;

                case UiIcon.Timer:
                    g.DrawLine(pen, 10f, 2f, 14f, 2f);
                    g.DrawLine(pen, 12f, 2f, 12f, 6f);
                    g.DrawEllipse(pen, 4f, 6f, 16f, 16f);
                    g.DrawLine(pen, 12f, 14f, 12f, 10.5f);
                    g.DrawLine(pen, 12f, 14f, 15f, 11.5f);
                    break;

                case UiIcon.Bookmark:
                    using (GraphicsPath bookmark = new GraphicsPath())
                    {
                        bookmark.AddLines(new PointF[]
                        {
                            new PointF(5f, 21f), new PointF(5f, 4.5f), new PointF(6.5f, 3f), new PointF(17.5f, 3f),
                            new PointF(19f, 4.5f), new PointF(19f, 21f), new PointF(12f, 17f)
                        });
                        bookmark.CloseFigure();
                        g.DrawPath(pen, bookmark);
                    }
                    break;

                case UiIcon.Bell:
                    using (GraphicsPath bell = new GraphicsPath())
                    {
                        bell.AddArc(6f, 2f, 12f, 12f, 180f, 180f);
                        bell.AddLine(18f, 8f, 18f, 13f);
                        bell.AddLine(18f, 13f, 21f, 17f);
                        bell.AddLine(21f, 17f, 3f, 17f);
                        bell.AddLine(3f, 17f, 6f, 13f);
                        bell.AddLine(6f, 13f, 6f, 8f);
                        g.DrawPath(pen, bell);
                    }
                    g.DrawArc(pen, 9.8f, 16.4f, 4.4f, 4.4f, 20f, 140f);
                    break;

                case UiIcon.Flask:
                    g.DrawLine(pen, 8.5f, 2f, 15.5f, 2f);
                    using (GraphicsPath flask = new GraphicsPath())
                    {
                        flask.AddLine(10f, 2f, 10f, 9.2f);
                        flask.AddLine(10f, 9.2f, 4.6f, 19.4f);
                        flask.AddLine(4.6f, 19.4f, 5.6f, 21f);
                        flask.AddLine(5.6f, 21f, 18.4f, 21f);
                        flask.AddLine(18.4f, 21f, 19.4f, 19.4f);
                        flask.AddLine(19.4f, 19.4f, 14f, 9.2f);
                        flask.AddLine(14f, 9.2f, 14f, 2f);
                        g.DrawPath(pen, flask);
                    }
                    g.DrawLine(pen, 7.2f, 16f, 16.8f, 16f);
                    break;

                case UiIcon.Mouse:
                    using (GraphicsPath mouse = UiKit.RoundedRect(new RectangleF(5f, 2f, 14f, 20f), 7f))
                        g.DrawPath(pen, mouse);
                    g.DrawLine(pen, 12f, 6.5f, 12f, 10.5f);
                    break;

                case UiIcon.Headset:
                    g.DrawArc(pen, 3.5f, 3.5f, 17f, 17f, 180f, 180f);
                    using (GraphicsPath cupL = UiKit.RoundedRect(new RectangleF(3.2f, 12.8f, 4.6f, 8f), 2.3f)) g.DrawPath(pen, cupL);
                    using (GraphicsPath cupR = UiKit.RoundedRect(new RectangleF(16.2f, 12.8f, 4.6f, 8f), 2.3f)) g.DrawPath(pen, cupR);
                    break;

                case UiIcon.Keyboard:
                    using (GraphicsPath keyboard = UiKit.RoundedRect(new RectangleF(2.5f, 6.5f, 19f, 11f), 2.5f))
                        g.DrawPath(pen, keyboard);
                    Dot(g, solid, 7.2f, 10.4f, 0.85f);
                    Dot(g, solid, 10.7f, 10.4f, 0.85f);
                    Dot(g, solid, 14.2f, 10.4f, 0.85f);
                    Dot(g, solid, 17.5f, 10.4f, 0.85f);
                    g.DrawLine(pen, 8f, 14.2f, 16f, 14.2f);
                    break;

                case UiIcon.Controller:
                    using (GraphicsPath pad = UiKit.RoundedRect(new RectangleF(2f, 6.5f, 20f, 11.5f), 5.5f))
                        g.DrawPath(pen, pad);
                    g.DrawLine(pen, 5.8f, 12.25f, 10.2f, 12.25f);
                    g.DrawLine(pen, 8f, 10.05f, 8f, 14.45f);
                    Dot(g, solid, 15.6f, 11.1f, 1.05f);
                    Dot(g, solid, 18.1f, 13.4f, 1.05f);
                    break;
            }
        }

        private static void DrawPlug(Graphics g, Pen pen)
        {
            g.DrawLine(pen, 9f, 2f, 9f, 8f);
            g.DrawLine(pen, 15f, 2f, 15f, 8f);
            using (GraphicsPath body = new GraphicsPath())
            {
                body.AddLine(6f, 8f, 6f, 13f);
                body.AddArc(6f, 9f, 8f, 8f, 180f, -90f);
                body.AddLine(10f, 17f, 14f, 17f);
                body.AddArc(10f, 9f, 8f, 8f, 90f, -90f);
                body.AddLine(18f, 13f, 18f, 8f);
                body.CloseFigure();
                g.DrawPath(pen, body);
            }
            g.DrawLine(pen, 12f, 17f, 12f, 22f);
        }

        private static PointF Polar(float cx, float cy, float r, double angle)
        {
            return new PointF(cx + (float)Math.Cos(angle) * r, cy + (float)Math.Sin(angle) * r);
        }

        private static void Dot(Graphics g, SolidBrush brush, float cx, float cy, float r)
        {
            g.FillEllipse(brush, cx - r, cy - r, r * 2f, r * 2f);
        }
    }
}
