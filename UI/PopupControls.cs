using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;
using PowerHUB.Core;
using PowerHUB.UI;

namespace PowerHUB
{
    internal sealed partial class TrayContext
    {
        private sealed partial class TrayPopupForm
        {
            private abstract class PopupActionControl : Control
            {
                protected PopupActionControl()
                {
                    SetStyle(ControlStyles.Selectable, true);
                    TabStop = true;
                }

                protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
                protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            }

            private sealed class PopupSectionLabel : Control
            {
                private readonly string meta;

                public PopupSectionLabel(string text, string meta = null)
                {
                    Text = text;
                    this.meta = meta;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                    BackColor = Bg;
                    Font = UiKit.FontSection;
                }
                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    // Quiet section label with optional right-aligned metadata.
                    TextRenderer.DrawText(e.Graphics, Text, UiKit.FontSection, ClientRectangle, UiColors.SectionText,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                    if (!string.IsNullOrEmpty(meta))
                        TextRenderer.DrawText(e.Graphics, meta, UiKit.FontChip, ClientRectangle, TextSub,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }

            // 头部卡片：应用图标 + 标题 + 当前模式胶囊；主界面头部随当前档位着色
            private sealed class PopupHeader : Control
            {
                private const int IconSize = 44;
                private string subtitle;
                private int rank;
                private readonly int rightInset;
                private Bitmap icon;

                public string CurrentSubtitle { get { return subtitle; } }

                public PopupHeader(string subtitle, int rank, int rightInset = -1)
                {
                    this.subtitle = subtitle;
                    this.rank = rank;
                    this.rightInset = rightInset;
                    icon = AppIcons.RenderIconBitmap(rank, Math.Max(16, UiKit.S(IconSize)));
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                    BackColor = Bg;
                    Font = UiKit.FontName;
                    AccessibleName = UiText.T("PowerHUB，", "PowerHUB, ") + subtitle;
                }

                // 当前模式变了（外部切换）：只换文字，档位变了才重新出图
                public void SetState(string newSubtitle, int newRank)
                {
                    if (rank != newRank)
                    {
                        Bitmap old = icon;
                        icon = AppIcons.RenderIconBitmap(newRank, Math.Max(16, UiKit.S(IconSize)));
                        if (old != null) old.Dispose();
                        rank = newRank;
                    }
                    subtitle = newSubtitle;
                    AccessibleName = UiText.T("PowerHUB，", "PowerHUB, ") + subtitle;
                    Invalidate();
                }

                protected override void Dispose(bool disposing)
                {
                    if (disposing && icon != null) icon.Dispose();
                    base.Dispose(disposing);
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    RectangleF rect = new RectangleF(0, 0, Width, Height);
                    float radius = UiKit.S(14f);
                    UiKit.PaintCard(g, rect, radius, Card, UiColors.CardBorder);

                    int d = UiKit.S(IconSize), left = UiKit.S(UiSpace.Medium), top = (Height - d) / 2;
                    g.DrawImage(icon, new Rectangle(left, top, d, d));

                    int textX = left + d + UiKit.S(12);
                    int reservedRight = rightInset >= 0 ? rightInset : UiKit.S(104);
                    int textW = Math.Max(0, Width - textX - reservedRight);
                    int titleBaseline = rank < 0
                        ? UiKit.BaselineForCenteredLine(g, UiKit.FontBrand, 0, Height)
                        : UiKit.BaselineForCenteredLine(g, UiKit.FontBrand, UiKit.S(10), UiKit.S(22));
                    UiKit.DrawOnBaseline(g, "PowerHUB", UiKit.FontBrand, textX, textW,
                        titleBaseline, TextMain,
                        rank < 0 ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);

                    if (rank >= 0)
                    {
                        Color ink = TextMain;
                        Color pillFill = UiColors.SecondaryFill;
                        int pillH = UiKit.S(22), pillY = UiKit.S(36);
                        int dotD = UiKit.S(6), padX = UiKit.S(9), gap = UiKit.S(5);
                        int measured = UiKit.MeasureTextWidth(subtitle, UiKit.FontChipBold);
                        int pillW = Math.Min(textW, padX + dotD + gap + measured + padX);
                        using (GraphicsPath path = UiKit.RoundedRect(new RectangleF(textX, pillY, pillW, pillH), pillH / 2f))
                        using (SolidBrush b = new SolidBrush(pillFill)) g.FillPath(b, path);
                        int dotX = textX + padX, dotY = pillY + (pillH - dotD) / 2;
                        using (SolidBrush b = new SolidBrush(UiColors.Brand)) g.FillEllipse(b, dotX, dotY, dotD, dotD);
                        int labelX = dotX + dotD + gap;
                        TextRenderer.DrawText(g, subtitle, UiKit.FontChipBold,
                            new Rectangle(labelX, pillY, Math.Max(0, textX + pillW - padX - labelX), pillH), ink,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                        return;
                    }

                    // rank < 0：设置页没有档位含义，只画普通副标题
                    if (string.IsNullOrEmpty(subtitle)) return;
                    TextRenderer.DrawText(g, subtitle, UiKit.FontCaption,
                        new Rectangle(textX, UiKit.S(35), textW, UiKit.S(18)), TextSub,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }
            }

            // 主题与语言胶囊：文字在整个按钮区域内居中
            private sealed class PopupChipButton : PopupActionControl
            {
                private const int SidePad = UiSpace.Medium;
                private bool hovered;

                public PopupChipButton(string text, string accessibleName)
                {
                    Text = text;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Card; // 胶囊叠在头部卡片上，底色必须与卡片一致，否则矩形底会在圆角外露出来
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontChip;
                    AccessibleName = accessibleName;
                    AccessibleRole = AccessibleRole.PushButton;
                    TabStop = true;
                }

                internal static int MeasureWidth(string text)
                {
                    return UiKit.S(SidePad) + UiKit.MeasureTextWidth(text, UiKit.FontChip) + UiKit.S(SidePad);
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    // Neutral secondary-button surface.
                    UiKit.PaintCard(g, new RectangleF(0, 0, Width, Height), Height / 2f,
                        hovered ? UiColors.SecondaryHover : UiColors.SecondaryFill, Focused ? UiColors.Primary : Color.Empty);
                    Color ink = hovered || Focused ? UiColors.TextMain : UiColors.TextSub;
                    TextRenderer.DrawText(g, Text, UiKit.FontChip,
                        ClientRectangle, ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        OnClick(EventArgs.Empty);
                        e.Handled = true;
                    }
                }
            }

            // 电源模式磁贴：多列时竖排（图标在上），计划过多时退化为单列横排
            private sealed class PopupPlanTile : PopupActionControl
            {
                private readonly string name;
                private readonly int rank;
                private bool active; // 可变：面板开着时外部切换了计划，SetActive 原地改色而不重建控件
                private readonly bool wide;
                private bool hovered;

                public bool IsActive { get { return active; } }

                public void SetActive(bool value)
                {
                    if (active == value) return;
                    active = value;
                    AccessibleDescription = active ? UiText.T("当前电源模式", "Current power plan") : UiText.T("电源模式", "Power plan");
                    Invalidate();
                }

                public PopupPlanTile(string name, int rank, bool active, bool wide)
                {
                    this.name = name;
                    this.rank = rank;
                    this.active = active;
                    this.wide = wide;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Bg;
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontName;
                    AccessibleName = name;
                    AccessibleDescription = active ? UiText.T("当前电源模式", "Current power plan") : UiText.T("电源模式", "Power plan");
                    AccessibleRole = AccessibleRole.PushButton;
                    TabStop = true;
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    RectangleF rect = new RectangleF(0, 0, Width, Height);
                    float radius = UiKit.S(12f);
                    Color accent = UiKit.Accent(rank);
                    Color surface = active ? UiColors.PrimaryContainer : hovered ? UiColors.Hover : Card;
                    Color outline = Focused ? UiColors.Primary : active ? Color.Empty : UiColors.CardBorder;
                    UiKit.PaintCard(g, rect, radius, surface, outline);

                    Color ink = active ? UiColors.OnPrimaryContainer : TextMain;
                    Color chipFill = active ? UiColors.Primary : UiColors.SurfaceContainer;
                    Color chipInk = active ? UiColors.OnPrimary : accent;

                    if (wide)
                    {
                        int d = UiKit.S(30), left = UiKit.S(12), top = (Height - d) / 2;
                        Rectangle chip = new Rectangle(left, top, d, d);
                        using (SolidBrush b = new SolidBrush(chipFill)) g.FillEllipse(b, chip);
                        IconPainter.DrawCentered(g, chip, UiKit.S(17), UiIcon.Bolt, chipInk, 2.1f);
                        TextRenderer.DrawText(g, name, UiKit.FontStrong,
                            new Rectangle(left + d + UiKit.S(12), 0, Width - left - d - UiKit.S(52), Height), ink,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                        if (active)
                        {
                            int badge = UiKit.S(18);
                            Rectangle badgeRect = new Rectangle(Width - UiKit.S(12) - badge, (Height - badge) / 2, badge, badge);
                            using (SolidBrush b = new SolidBrush(UiColors.Brand)) g.FillEllipse(b, badgeRect);
                            IconPainter.Draw(g, badgeRect, UiIcon.Check, UiColors.OnPrimary, 2.2f);
                        }
                        return;
                    }

                    // 竖排：图标圆 34 顶 12，名称在下方居中（不再加副标题，保持简洁）
                    int size = UiKit.S(34);
                    Rectangle iconRect = new Rectangle((Width - size) / 2, UiKit.S(12), size, size);
                    using (SolidBrush b = new SolidBrush(chipFill)) g.FillEllipse(b, iconRect);
                    IconPainter.DrawCentered(g, iconRect, UiKit.S(20), UiIcon.Bolt, chipInk, 2.1f);
                    TextRenderer.DrawText(g, name, UiKit.FontStrong,
                        new Rectangle(UiKit.S(6), UiKit.S(49), Width - UiKit.S(12), UiKit.S(20)), ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                    // 四列窄磁贴与图标圆重叠，因此只用档位色强调，不额外叠加状态徽标
                    if (active && Width >= UiKit.S(96))
                    {
                        Rectangle badge = new Rectangle(Width - UiKit.S(8) - UiKit.S(18), UiKit.S(8), UiKit.S(18), UiKit.S(18));
                        using (SolidBrush b = new SolidBrush(UiColors.Brand)) g.FillEllipse(b, badge);
                        IconPainter.Draw(g, new RectangleF(badge.X, badge.Y, badge.Width, badge.Height), UiIcon.Check,
                            UiColors.OnPrimary, 2.2f);
                    }
                }

                protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        OnClick(EventArgs.Empty);
                        e.Handled = true;
                    }
                }
            }

            // 可滚动区域：装着一列子控件（磁贴或设备卡片），只露出 [Offset, Offset+Height) 这一段，其余被子窗口裁剪掉。
            // 内容放得下时 Height 正好等于内容高度、没有滑块，外观与普通容器无异
            private sealed class PopupViewport : Control
            {
                private const int WheelStep = 48; // 滚轮一格（120 单位）滚过的设计像素；触控板的细小增量按比例累加
                private readonly List<Control> items = new List<Control>();
                private readonly List<int> slots = new List<int>(); // 未滚动时各条目的顶边
                private PopupScrollBar bar;
                private int contentHeight;
                private int offset;
                private float wheelRemainder;

                public int Offset { get { return offset; } }
                public int MaxOffset { get { return Math.Max(0, contentHeight - Height); } }
                public bool CanScroll { get { return MaxOffset > 0; } }

                public PopupViewport()
                {
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                             ControlStyles.OptimizedDoubleBuffer, true);
                    SetStyle(ControlStyles.Selectable, false);
                    BackColor = Bg;
                }

                // 坐标都是视口内的；slotTop 是未滚动时该控件的顶边
                public void AddItem(Control item, int left, int slotTop, int width, int height)
                {
                    item.SetBounds(left, slotTop, width, height);
                    items.Add(item);
                    slots.Add(slotTop);
                    Controls.Add(item);
                }

                // 条目全部加完、视口高度已定后调用：登记内容高度、恢复（并夹进新范围的）滚动位置、按需挂滑块
                public void Finish(int newContentHeight, int keepOffset)
                {
                    contentHeight = newContentHeight;
                    wheelRemainder = 0;
                    if (CanScroll && bar == null)
                    {
                        bar = new PopupScrollBar(this);
                        bar.UpdateThumb(); // 先定好位置和形状再挂上去，避免以默认尺寸闪一下
                        Controls.Add(bar);
                        bar.BringToFront(); // 后加入的控件在底层，滑块必须叠在卡片之上
                    }
                    else if (!CanScroll && bar != null)
                    {
                        Controls.Remove(bar);
                        bar.Dispose();
                        bar = null;
                    }
                    offset = Math.Max(0, Math.Min(keepOffset, MaxOffset));
                    ApplyLayout(); // 视口刚建好，即使偏移为 0 也要排一次版
                }

                public bool SetOffset(int value)
                {
                    if (value < 0) value = 0;
                    int max = MaxOffset;
                    if (value > max) value = max;
                    if (value == offset) return false;
                    offset = value;
                    ApplyLayout();
                    return true;
                }

                public bool ScrollBy(int delta)
                {
                    return SetOffset(offset + delta);
                }

                // 滚轮：每格 120 单位对应 WheelStep 设计像素；不足 1px 的部分留在累加器里，细触控板滚动不会丢步
                public bool ScrollWheel(int wheelDelta)
                {
                    wheelRemainder += wheelDelta * UiKit.S(WheelStep) / 120f;
                    int whole = (int)wheelRemainder; // 向零截断，余数留在累加器里
                    wheelRemainder -= whole;
                    return whole != 0 && ScrollBy(-whole);
                }

                private void ApplyLayout()
                {
                    for (int i = 0; i < items.Count; i++) items[i].Top = slots[i] - offset;
                    if (bar != null) bar.UpdateThumb();
                }

                // 滑块轨道：贴视口右缘内缩几像素；滑块长度按可视比例，最短 MinThumb
                private static int ThumbWidth { get { return UiKit.S(6); } }
                private static int MinThumb { get { return UiKit.S(36); } }

                internal Rectangle TrackRect()
                {
                    int inset = UiKit.S(4);
                    return new Rectangle(Width - ThumbWidth - UiKit.S(3), inset, ThumbWidth, Math.Max(1, Height - inset * 2));
                }

                // 滑块位置（视口坐标）：按“已滚过的比例”在轨道上等比移动
                public Rectangle ThumbRect()
                {
                    Rectangle track = TrackRect();
                    int max = MaxOffset;
                    int length = (int)Math.Round(track.Height * (double)Height / Math.Max(1, contentHeight));
                    if (length < MinThumb) length = MinThumb;
                    if (length > track.Height) length = track.Height;
                    if (max > 0 && length >= track.Height) length = Math.Max(1, track.Height - 1); // 还能滚就得给滑块留出行程
                    int top = track.Top + (max > 0 ? (int)Math.Round((track.Height - length) * (double)offset / max) : 0);
                    return new Rectangle(track.Left, top, track.Width, length);
                }

                // 中心点处的子控件句柄（磁贴/卡片），没有就退回视口自己：模拟真实滚轮消息发给有焦点的子控件
                internal IntPtr CenterChildHandle()
                {
                    Control c = GetChildAtPoint(new Point(Width / 2, Height / 2));
                    return c != null ? c.Handle : Handle;
                }

#if POWERHUB_PREVIEW
                // 预览用：报告尺寸、内容高度、当前滚动位置与滑块位置
                internal string Describe(string name)
                {
                    string text = name + ": view " + Width + "x" + Height + " content h=" + contentHeight +
                                  " offset=" + offset + "/" + MaxOffset + " scrollable=" + CanScroll;
                    return bar != null ? text + " thumb=" + ThumbRect() : text;
                }

                internal string ExerciseDrag(int travel)
                {
                    return bar == null ? "drag: no scrollbar (content fits)" : bar.ExerciseDrag(travel);
                }
#endif
            }

            // 细滑块：叠在视口右缘的悬浮滑块，只画滑块本身、没有轨道。窗口范围就是滑块本身，形状用 Region 裁成胶囊，
            // 滑块以外的点落到下面的卡片上；按住拖动即滚动
            private sealed class PopupScrollBar : Control
            {
                private const int WmNcHitTest = 0x0084;
                private const int HtTransparent = -1;
                private readonly PopupViewport owner;
                private bool dragging;
                private int grabOffset; // 按下点相对滑块顶边的距离

                public PopupScrollBar(PopupViewport owner)
                {
                    this.owner = owner;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                             ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                    SetStyle(ControlStyles.Selectable, false);
                    BackColor = Bg;
                    Cursor = Cursors.SizeNS;
                }

                // 滑块移动 = 挪窗口；长度变了才换形状
                public void UpdateThumb()
                {
                    Rectangle thumb = owner.ThumbRect();
                    bool resized = thumb.Width != Width || thumb.Height != Height;
                    if (resized || thumb.X != Left || thumb.Y != Top)
                        SetBounds(thumb.X, thumb.Y, thumb.Width, thumb.Height);
                    if (!resized) return;
                    Region old = Region;
                    using (GraphicsPath path = UiKit.RoundedRect(new RectangleF(0f, 0f, Width, Height), Width / 2f))
                        Region = new Region(path);
                    if (old != null) old.Dispose();
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    // 画得比窗口大一圈：边缘的抗锯齿过渡色被 Region 裁掉，滑块在卡片上是实心的。
                    // Use a neutral thumb because child controls cannot render true transparency.
                    using (GraphicsPath path = UiKit.RoundedRect(new RectangleF(-1f, -1f, Width + 2f, Height + 2f), Width / 2f + 1f))
                    using (SolidBrush b = new SolidBrush(UiColors.DisabledText))
                        e.Graphics.FillPath(b, path);
                }

                protected override void WndProc(ref Message m)
                {
                    // 胶囊四角在窗口范围内、在形状之外：还给下面的卡片（Region 已让这些点不可见，这里是保险）
                    if (m.Msg == WmNcHitTest)
                    {
                        long lp = m.LParam.ToInt64();
                        Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                        if (!InsidePill(p.X + 0.5f, p.Y + 0.5f)) { m.Result = new IntPtr(HtTransparent); return; }
                    }
                    base.WndProc(ref m);
                }

                private bool InsidePill(float x, float y)
                {
                    float r = Width / 2f;
                    if (y < r) return Dist2(x, y, r, r) <= r * r;                          // 上圆头
                    if (y > Height - r) return Dist2(x, y, r, Height - r) <= r * r;         // 下圆头
                    return true;
                }

                private static float Dist2(float ax, float ay, float bx, float by)
                {
                    return (ax - bx) * (ax - bx) + (ay - by) * (ay - by);
                }

                protected override void OnMouseDown(MouseEventArgs e)
                {
                    base.OnMouseDown(e);
                    if (e.Button != MouseButtons.Left) return;
                    dragging = true;
                    grabOffset = e.Y;
                }

                protected override void OnMouseMove(MouseEventArgs e)
                {
                    base.OnMouseMove(e);
                    if (!dragging) return;
                    // 按下点相对滑块的位置不变：先把指针换算成滑块顶边，再按行程等比换成滚动位置
                    Rectangle track = owner.TrackRect();
                    int travel = track.Height - Height;
                    int max = owner.MaxOffset;
                    if (travel <= 0 || max <= 0) return;
                    int top = Top + e.Y - grabOffset;
                    owner.SetOffset((int)Math.Round((double)(top - track.Top) * max / travel));
                }

                protected override void OnMouseUp(MouseEventArgs e)
                {
                    base.OnMouseUp(e);
                    dragging = false;
                }

                // 失去捕获（切走窗口）也要结束拖动
                protected override void OnMouseCaptureChanged(EventArgs e)
                {
                    base.OnMouseCaptureChanged(e);
                    if (!Capture) dragging = false;
                }

#if POWERHUB_PREVIEW
                // 预览用：在滑块上按下、竖直拖动 travel 像素、松开，返回拖动前后的滚动位置
                internal string ExerciseDrag(int travel)
                {
                    int before = owner.Offset;
                    int x = Width / 2, y = Height / 2;
                    OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, x, y, 0));
                    OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, x, y + travel, 0));
                    OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, x, y + travel, 0));
                    PumpMessages(4);
                    return "drag " + travel + "px of " + (owner.TrackRect().Height - Height) + "px travel: offset " +
                           before + " -> " + owner.Offset;
                }
#endif
            }

            // Device list item: shared surface, aligned status text, and a compact battery chart.
            private sealed class PopupDeviceRow : Control
            {
                private BatteryReading reading;
                private readonly string key;
                private readonly int lowThreshold; // 低电量变色阈值，与提醒阈值同源
                private readonly RowGroupPosition group;
                private readonly System.Windows.Forms.Timer animTimer;
                private float displayedPercent;
                private float targetPercent;

                public string Key { get { return key; } }

                public PopupDeviceRow(BatteryReading reading, int lowThreshold, RowGroupPosition group)
                {
                    this.reading = reading;
                    this.lowThreshold = lowThreshold;
                    this.group = group;
                    key = reading.DeviceId;
                    displayedPercent = targetPercent = ValueOf(reading);
                    animTimer = new System.Windows.Forms.Timer();
                    animTimer.Interval = 16;
                    animTimer.Tick += delegate { StepAnimation(); };
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                    BackColor = Bg;
                    Font = UiKit.FontName;
                    AccessibleName = reading.DeviceName;
                    AccessibleRole = AccessibleRole.ListItem;
                    UpdateAccessibilityText();
                }

                private static float ValueOf(BatteryReading r)
                {
                    if (!r.BatteryPercent.HasValue) return 0f;
                    return Math.Max(0f, Math.Min(100f, r.BatteryPercent.Value));
                }

                public void SetReading(BatteryReading r)
                {
                    reading = r;
                    AccessibleName = r.DeviceName;
                    UpdateAccessibilityText();
                    float value = ValueOf(r);
                    if (Math.Abs(value - targetPercent) > 0.01f)
                    {
                        targetPercent = value;
                        if (!animTimer.Enabled) animTimer.Start();
                    }
                    else
                    {
                        targetPercent = value;
                        displayedPercent = value;
                    }
                    Invalidate();
                }

                private void UpdateAccessibilityText()
                {
                    string percent = reading.BatteryPercent.HasValue ? reading.BatteryPercent.Value + "%" : UiText.T("电量未知", "Battery unknown");
                    AccessibleDescription = percent + (UiText.IsEnglish ? ", " : "，") + Describe(reading);
                }

                // 电量变化时条宽缓动过去，百分比数字立即更新
                private void StepAnimation()
                {
                    float delta = targetPercent - displayedPercent;
                    if (Math.Abs(delta) < 0.4f)
                    {
                        displayedPercent = targetPercent;
                        animTimer.Stop();
                    }
                    else
                    {
                        displayedPercent += delta * 0.22f;
                    }
                    Invalidate();
                }

                protected override void Dispose(bool disposing)
                {
                    if (disposing)
                    {
                        animTimer.Stop();
                        animTimer.Dispose();
                    }
                    base.Dispose(disposing);
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    int shown = reading.BatteryPercent.HasValue ? reading.BatteryPercent.Value : -1;
                    bool stale = !reading.IsFresh && shown >= 0;
                    Color stateColor = StatusColor(shown);
                    Color valueColor = shown < 0 || stale ? TextSub : stateColor;
                    bool low = !stale && stateColor == LowColor;
                    UiKit.PaintRowSurface(g, new RectangleF(0, 0, Width, Height),
                        low ? UiColors.ErrorContainer : Card, group);

                    int d = UiKit.S(40), left = UiKit.S(UiSpace.Large), top = UiKit.S(12);
                    RectangleF iconRect = new RectangleF(left, top, d, d);
                    Color deviceAccent, deviceContainer;
                    DevicePalette(reading.DeviceType, out deviceAccent, out deviceContainer);
                    using (GraphicsPath path = UiKit.RoundedRect(iconRect, UiKit.S(12f)))
                    using (SolidBrush brush = new SolidBrush(deviceContainer)) g.FillPath(brush, path);
                    IconPainter.DrawCentered(g, new Rectangle(left, top, d, d), UiKit.S(22),
                        DeviceIcon(reading.DeviceType), deviceAccent, 1.9f);

                    int tx = left + d + UiKit.S(UiSpace.Medium);
                    int pctW = Math.Max(UiKit.S(66),
                        UiKit.MeasureTextWidth("100%", UiKit.FontPercent) + UiKit.S(UiSpace.Small));
                    int textW = Width - tx - pctW - UiKit.S(UiSpace.Medium);
                    int baselineY = UiKit.BaselineForCenteredLine(g, UiKit.FontStrong, UiKit.S(9), UiKit.S(24));
                    UiKit.DrawOnBaseline(g, reading.DeviceName, UiKit.FontStrong, tx, textW, baselineY, TextMain, TextFormatFlags.Left);
                    UiKit.DrawOnBaseline(g, shown >= 0 ? shown + "%" : "—", UiKit.FontPercent,
                        Width - pctW - UiKit.S(UiSpace.Medium), pctW, baselineY, valueColor, TextFormatFlags.Right);
                    // 低电量时说明文字保持次要色：红色只留给百分比和电量条，
                    // 否则“蓝牙”“2.4GHz 无线”这类连接方式也会变红，读起来像是连接出了问题
                    Color captionColor = reading.Status == DeviceStatus.Active && valueColor == LowColor ? TextSub : valueColor;
                    int capTop = UiKit.S(34), capH = UiKit.S(18);
                    int capX = tx, capW = textW;
                    UiIcon icon = DeviceCaptionIconFor(reading);
                    if (icon != UiIcon.None)
                    {
                        int glyph = UiKit.S(13);
                        IconPainter.Draw(g, new RectangleF(capX, capTop + (capH - glyph) / 2f, glyph, glyph), icon, captionColor, 2.35f);
                        capX += glyph + UiKit.S(5);
                        capW -= glyph + UiKit.S(5);
                    }
                    TextRenderer.DrawText(g, Describe(reading), UiKit.FontCaption,
                        new Rectangle(capX, capTop, capW, capH), captionColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

                    float barH = UiKit.S(UiSpace.XSmall);
                    RectangleF trackRect = new RectangleF(left, Height - UiKit.S(UiSpace.Medium) - barH, Width - left * 2, barH);
                    using (GraphicsPath path = UiKit.RoundedRect(trackRect, barH / 2f))
                    using (SolidBrush b = new SolidBrush(Track)) g.FillPath(b, path);
                    if (displayedPercent > 0f)
                    {
                        float fillW = trackRect.Width * displayedPercent / 100f;
                        if (fillW < barH) fillW = barH;
                        RectangleF fillRect = new RectangleF(trackRect.X, trackRect.Y, Math.Min(trackRect.Width, fillW), barH);
                        using (GraphicsPath path = UiKit.RoundedRect(fillRect, barH / 2f))
                        {
                            if (stale)
                            {
                                using (SolidBrush b = new SolidBrush(UiColors.DisabledText)) g.FillPath(b, path);
                            }
                            else
                            {
                                using (SolidBrush brush = new SolidBrush(stateColor)) g.FillPath(brush, path);
                            }
                        }
                    }
                    if (UiKit.RowHasDivider(group)) UiKit.PaintRowDivider(g, Width, Height);
                }

                private Color StatusColor(int shown)
                {
                    if (reading.Status == DeviceStatus.Charging) return ChargingColor;
                    if (reading.Status == DeviceStatus.Unreachable) return UiColors.Warning;
                    if (reading.Status == DeviceStatus.Asleep || reading.Status == DeviceStatus.PoweredOff ||
                        reading.Status == DeviceStatus.Disconnected || reading.Status == DeviceStatus.DongleMissing) return TextSub;
                    // 与低电量提醒用同一个阈值：会弹提醒的区间里，数字和电量条同步变红
                    if (shown >= 0 && shown <= lowThreshold) return LowColor;
                    return UiColors.Normal;
                }

                private string Describe(BatteryReading r)
                {
                    if (r.Status == DeviceStatus.Asleep) return UiText.T("已休眠 · 上次读数 ", "Sleeping · Last reading ") + r.LastUpdated.ToString("HH:mm");
                    if (r.Status == DeviceStatus.PoweredOff) return UiText.T("设备已关机", "Device is powered off");
                    if (r.Status == DeviceStatus.Disconnected) return UiText.T("设备已断开", "Device disconnected");
                    if (r.Status == DeviceStatus.DongleMissing) return UiText.T("接收器已拔出", "Receiver unplugged");
                    if (r.Status == DeviceStatus.Unreachable)
                        return string.IsNullOrEmpty(r.ErrorMessage) ? UiText.T("读取异常", "Read error") :
                               UiText.IsEnglish ? "Read error" : r.ErrorMessage;
                    string via = ConnectionText(r.Connection);
                    if (r.Status == DeviceStatus.Full) return UiText.T("已充满 · ", "Full · ") + via;
                    if (r.Status == DeviceStatus.Charging) return UiText.T("充电中 · ", "Charging · ") + via;
                    return via;
                }

                private static string ConnectionText(ConnectionType connection)
                {
                    if (connection == ConnectionType.UsbCable) return UiText.T("USB 有线", "USB cable");
                    if (connection == ConnectionType.Bluetooth) return UiText.T("蓝牙", "Bluetooth");
                    if (connection == ConnectionType.Wireless24GHz) return UiText.T("2.4GHz 无线", "2.4 GHz wireless");
                    return UiText.T("连接方式未知", "Connection unknown");
                }

                // 说明文字前的小图标：状态优先（充电 / 休眠 / 拔出 / 异常），其次按连接方式
                private static UiIcon DeviceCaptionIconFor(BatteryReading r)
                {
                    if (r.Status == DeviceStatus.Charging) return UiIcon.Bolt;
                    if (r.Status == DeviceStatus.Full) return UiIcon.Check;
                    if (r.Status == DeviceStatus.Asleep) return UiIcon.Moon;
                    if (r.Status == DeviceStatus.PoweredOff) return UiIcon.Power;
                    if (r.Status == DeviceStatus.Disconnected || r.Status == DeviceStatus.DongleMissing) return UiIcon.Unplug;
                    if (r.Status == DeviceStatus.Unreachable) return UiIcon.Warn;
                    if (r.Connection == ConnectionType.Wireless24GHz) return UiIcon.Wifi;
                    if (r.Connection == ConnectionType.Bluetooth) return UiIcon.Bluetooth;
                    if (r.Connection == ConnectionType.UsbCable) return UiIcon.Plug;
                    return UiIcon.None;
                }

                private static UiIcon DeviceIcon(DeviceKind kind)
                {
                    if (kind == DeviceKind.Headset) return UiIcon.Headset;
                    if (kind == DeviceKind.Keyboard) return UiIcon.Keyboard;
                    if (kind == DeviceKind.Controller) return UiIcon.Controller;
                    return UiIcon.Mouse;
                }

                private static void DevicePalette(DeviceKind kind, out Color accent, out Color container)
                {
                    if (kind == DeviceKind.Headset)
                    {
                        accent = UiColors.Tertiary;
                        container = UiColors.TertiaryContainer;
                    }
                    else if (kind == DeviceKind.Keyboard)
                    {
                        accent = UiColors.Warning;
                        container = UiColors.WarningContainer;
                    }
                    else if (kind == DeviceKind.Controller)
                    {
                        accent = UiColors.Purple;
                        container = UiColors.PurpleContainer;
                    }
                    else
                    {
                        accent = UiColors.Primary;
                        container = UiColors.PrimaryContainer;
                    }
                }
            }

            // 开机自启动卡片
            private sealed class AutoStartRow : PopupActionControl
            {
                private readonly bool enabled;
                private bool hovered;

                public AutoStartRow(bool enabled)
                {
                    this.enabled = enabled;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Bg;
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontName;
                    AccessibleName = UiText.T("开机自启动", "Launch at startup");
                    AccessibleRole = AccessibleRole.CheckButton;
                    AccessibleDescription = enabled ? UiText.T("已开启", "On") : UiText.T("已关闭", "Off");
                    TabStop = true;
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    UiKit.PaintCard(g, new RectangleF(0, 0, Width, Height), UiKit.S(12f),
                        hovered ? UiColors.Hover : Card, Focused ? UiColors.Primary : UiColors.CardBorder);

                    int tile = UiKit.S(28), left = UiKit.S(14), top = (Height - tile) / 2;
                    using (GraphicsPath path = UiKit.RoundedRect(new RectangleF(left, top, tile, tile), UiKit.S(9f)))
                    using (SolidBrush b = new SolidBrush(UiColors.PrimaryContainer)) g.FillPath(b, path);
                    IconPainter.DrawCentered(g, new Rectangle(left, top, tile, tile), UiKit.S(19), UiIcon.Power, UiColors.Primary, 2.25f);
                    int textLeft = left + tile + UiKit.S(11);
                    TextRenderer.DrawText(g, UiText.T("开机自启动", "Launch at startup"), UiKit.FontStrong,
                        new Rectangle(textLeft, 0, Width - textLeft - UiKit.S(16) - UiKit.S(49) - UiKit.S(12), Height), TextMain,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

                    UiKit.DrawToggle(g, Width - UiKit.S(16) - UiKit.S(49), (Height - UiKit.S(28)) / 2, enabled);
                }

                protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        OnClick(EventArgs.Empty);
                        e.Handled = true;
                    }
                }
            }

            private static class SettingVisuals
            {
                public static void Palette(Color baseColor, bool enabled, out Color tint, out Color accent)
                {
                    if (!enabled) { tint = UiColors.Track; accent = UiColors.DisabledText; return; }
                    if (baseColor.ToArgb() == UiColors.Low.ToArgb())
                    {
                        accent = UiColors.Low;
                        tint = UiColors.ErrorContainer;
                    }
                    else if (baseColor.ToArgb() == UiColors.Tertiary.ToArgb())
                    {
                        accent = UiColors.Tertiary;
                        tint = UiColors.TertiaryContainer;
                    }
                    else if (baseColor.ToArgb() == UiColors.Purple.ToArgb())
                    {
                        accent = UiColors.Purple;
                        tint = UiColors.PurpleContainer;
                    }
                    else if (baseColor.ToArgb() == UiColors.Warning.ToArgb())
                    {
                        accent = UiColors.Warning;
                        tint = UiColors.WarningContainer;
                    }
                    else if (baseColor.ToArgb() == UiColors.Normal.ToArgb())
                    {
                        accent = UiColors.Normal;
                        tint = UiColors.NormalContainer;
                    }
                    else
                    {
                        accent = UiColors.Primary;
                        tint = UiColors.PrimaryContainer;
                    }
                }

                public static void PaintTile(Graphics g, Rectangle tile, Color baseColor, bool enabled, UiIcon glyph)
                {
                    Color tint, accent;
                    Palette(baseColor, enabled, out tint, out accent);
                    using (GraphicsPath path = UiKit.RoundedRect(tile, UiKit.S(10f)))
                    using (SolidBrush b = new SolidBrush(tint)) g.FillPath(b, path);
                    IconPainter.DrawCentered(g, tile, UiKit.S(20), glyph, accent, 2f);
                }

            }

            private sealed class PopupToggleRow : PopupActionControl
            {
                private readonly string title;
                private readonly string caption;
                private readonly UiIcon glyph;
                private readonly Color baseColor;
                private bool state;
                private readonly Action<bool> onChanged;
                private readonly RowGroupPosition group;
                private bool hovered;

                public PopupToggleRow(string title, string caption, UiIcon glyph, Color baseColor, bool state, Action<bool> onChanged, RowGroupPosition group = RowGroupPosition.Single)
                {
                    this.title = title;
                    this.caption = caption;
                    this.glyph = glyph;
                    this.baseColor = baseColor;
                    this.state = state;
                    this.onChanged = onChanged;
                    this.group = group;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Bg;
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontName;
                    AccessibleName = title;
                    AccessibleRole = AccessibleRole.CheckButton;
                    AccessibleDescription = caption + (state ? UiText.T("，已开启", ", On") : UiText.T("，已关闭", ", Off"));
                    TabStop = true;
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Color fill = hovered && Enabled ? UiColors.Hover : Card;
                    UiKit.PaintRowSurface(g, new RectangleF(0, 0, Width, Height), fill, group);
                    if (Focused) UiKit.PaintRowOutline(g, new RectangleF(0, 0, Width, Height), group);
                    int left = UiKit.S(16), tile = UiKit.S(34);
                    SettingVisuals.PaintTile(g, new Rectangle(left, (Height - tile) / 2, tile, tile), baseColor, Enabled, glyph);
                    int textLeft = left + tile + UiKit.S(12);
                    UiKit.DrawRowText(g, title, caption, textLeft, Width - textLeft - UiKit.S(16) - UiKit.S(49) - UiKit.S(12), Enabled);
                    UiKit.DrawToggle(g, Width - UiKit.S(16) - UiKit.S(49), (Height - UiKit.S(28)) / 2, state, Enabled);
                    if (UiKit.RowHasDivider(group)) UiKit.PaintRowDivider(g, Width, Height);
                }

                protected override void OnClick(EventArgs e)
                {
                    state = !state;
                    AccessibleDescription = caption + (state ? UiText.T("，已开启", ", On") : UiText.T("，已关闭", ", Off"));
                    Invalidate();
                    if (onChanged != null) onChanged(state); // 回调可能重建面板，放在 Invalidate 之后
                    base.OnClick(e);
                }

                protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        OnClick(EventArgs.Empty);
                        e.Handled = true;
                    }
                }
            }

            private sealed class PopupStepperRow : PopupActionControl
            {
                private readonly string title;
                private readonly string caption;
                private readonly UiIcon glyph;
                private readonly Color baseColor;
                private string valueText;
                private readonly Action<int> onStep;
                private readonly RowGroupPosition group;
                private int hoverZone;

                // 按住不放连续加减：先等 RepeatDelayMs（单击只加减一格），之后先慢后快——
                // 刚连发时慢一些便于小范围微调（低电量阈值整段只有 9 步），按住久了加速便于跨越大范围（刷新间隔有 60 步）
                private const int RepeatDelayMs = 450;
                private const int RepeatSlowMs = 180;
                private const int RepeatFastMs = 90;
                private const int RepeatFastAfterMs = 1500;
                private readonly System.Windows.Forms.Timer repeatTimer;
                private int heldZone;
                private int holdStart;

                public PopupStepperRow(string title, string caption, UiIcon glyph, Color baseColor, string valueText, Action<int> onStep, RowGroupPosition group = RowGroupPosition.Single)
                {
                    this.title = title;
                    this.caption = caption;
                    this.glyph = glyph;
                    this.baseColor = baseColor;
                    this.valueText = valueText;
                    this.onStep = onStep;
                    this.group = group;
                    repeatTimer = new System.Windows.Forms.Timer();
                    repeatTimer.Tick += delegate
                    {
                        repeatTimer.Interval = Environment.TickCount - holdStart < RepeatFastAfterMs ? RepeatSlowMs : RepeatFastMs;
                        Step(heldZone);
                    };
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Bg;
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontName;
                    AccessibleName = title;
                    AccessibleRole = AccessibleRole.SpinButton;
                    AccessibleDescription = caption + UiText.T("，当前 ", ", currently ") + valueText;
                    TabStop = true;
                }

                public void SetValueText(string text)
                {
                    valueText = text;
                    AccessibleDescription = caption + UiText.T("，当前 ", ", currently ") + valueText;
                    Invalidate();
                }

                private int StepSize { get { return UiKit.S(26); } }

                private Rectangle MinusRect()
                {
                    return new Rectangle(Width - UiKit.S(16) - StepSize * 2 - UiKit.S(64),
                        (Height - StepSize) / 2, StepSize, StepSize);
                }

                private Rectangle PlusRect()
                {
                    return new Rectangle(Width - UiKit.S(16) - StepSize,
                        (Height - StepSize) / 2, StepSize, StepSize);
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    UiKit.PaintRowSurface(g, new RectangleF(0, 0, Width, Height), hoverZone != 0 && Enabled ? UiColors.Hover : Card, group);
                    if (Focused) UiKit.PaintRowOutline(g, new RectangleF(0, 0, Width, Height), group);
                    int left = UiKit.S(16), tile = UiKit.S(34);
                    SettingVisuals.PaintTile(g, new Rectangle(left, (Height - tile) / 2, tile, tile), baseColor, Enabled, glyph);
                    int textLeft = left + tile + UiKit.S(12);
                    UiKit.DrawRowText(g, title, caption, textLeft, Width - textLeft - UiKit.S(16) - (StepSize * 2 + UiKit.S(64)) - UiKit.S(12), Enabled);

                    DrawStepButton(g, MinusRect(), hoverZone == 1 && Enabled, true, Enabled);
                    DrawStepButton(g, PlusRect(), hoverZone == 2 && Enabled, false, Enabled);
                    TextRenderer.DrawText(g, valueText, UiKit.FontName,
                        new Rectangle(MinusRect().Right, 0, UiKit.S(64), Height), Enabled ? TextMain : UiColors.DisabledText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                    if (UiKit.RowHasDivider(group)) UiKit.PaintRowDivider(g, Width, Height);
                }

                // Stepper buttons use a neutral surface and a clear disabled state.
                private static void DrawStepButton(Graphics g, Rectangle r, bool hovered, bool minus, bool enabled)
                {
                    using (GraphicsPath path = UiKit.RoundedRect(r, UiKit.S(10f)))
                    using (SolidBrush b = new SolidBrush(!enabled ? UiColors.Track : hovered ? UiColors.SecondaryHover : UiColors.SecondaryFill)) g.FillPath(b, path);
                    using (Pen pen = new Pen(enabled ? UiColors.TextMain : UiColors.DisabledText, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                        int d = UiKit.S(5);
                        g.DrawLine(pen, cx - d, cy, cx + d, cy);
                        if (!minus) g.DrawLine(pen, cx, cy - d, cx, cy + d);
                    }
                }

                private void Step(int zone)
                {
                    if (zone != 0 && onStep != null) onStep(zone == 1 ? -1 : 1); // 回调可能重建面板
                }

                protected override void OnMouseDown(MouseEventArgs e)
                {
                    base.OnMouseDown(e);
                    if (!Enabled) return;
                    int zone = MinusRect().Contains(e.Location) ? 1 : PlusRect().Contains(e.Location) ? 2 : 0;
                    if (zone == 0) return;
                    heldZone = zone;
                    holdStart = Environment.TickCount;
                    hoverZone = zone;
                    Invalidate();
                    Step(zone);
                    repeatTimer.Interval = RepeatDelayMs;
                    repeatTimer.Start();
                }

                protected override void OnMouseUp(MouseEventArgs e)
                {
                    base.OnMouseUp(e);
                    EndRepeat();
                }

                // 失去捕获（拖出控件、切走焦点）也要停，否则会一直连发
                protected override void OnMouseCaptureChanged(EventArgs e)
                {
                    base.OnMouseCaptureChanged(e);
                    if (!Capture) EndRepeat();
                }

                private void EndRepeat()
                {
                    heldZone = 0;
                    repeatTimer.Stop();
                }

                protected override void OnMouseMove(MouseEventArgs e)
                {
                    base.OnMouseMove(e);
                    int zone = MinusRect().Contains(e.Location) ? 1 : PlusRect().Contains(e.Location) ? 2 : 0;
                    if (heldZone != 0 && zone != heldZone) EndRepeat(); // 按住期间拖离按钮就停止连发
                    if (zone != hoverZone) { hoverZone = zone; Invalidate(); }
                }

                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverZone = 0; Invalidate(); }
                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Step(1);
                    else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Step(2);
                    else return;
                    e.Handled = true;
                }

                protected override void Dispose(bool disposing)
                {
                    if (disposing)
                    {
                        repeatTimer.Stop();
                        repeatTimer.Dispose();
                    }
                    base.Dispose(disposing);
                }

#if POWERHUB_PREVIEW
                // 预览用：在 + 号上模拟“按住约 1.1 秒 → 松开 → 等一会 → 单击”，返回每一步之后的数值。
                // 按住应连发多步；松开后必须停止单击只走一步
                internal string ExerciseRepeat()
                {
                    Rectangle plus = PlusRect();
                    MouseEventArgs press = new MouseEventArgs(MouseButtons.Left, 1, plus.X + plus.Width / 2, plus.Y + plus.Height / 2, 0);
                    StringBuilder report = new StringBuilder();
                    report.AppendLine("start: " + valueText);
                    OnMouseDown(press);
                    PumpMessages(70);
                    report.AppendLine("after holding ~1.1s (still pressed): " + valueText);
                    PumpMessages(90);
                    report.AppendLine("after holding ~2.5s total (should have sped up): " + valueText);
                    OnMouseUp(press);
                    PumpMessages(40);
                    report.AppendLine("~0.6s after release (must not keep repeating): " + valueText);
                    OnMouseDown(press);
                    OnMouseUp(press);
                    PumpMessages(8);
                    report.AppendLine("after a single click: " + valueText);
                    return report.ToString();
                }
#endif
            }

            // Settings segmented row: equal-width choices with a primary selected state and keyboard navigation.
            private sealed class PopupSegmentRow : PopupActionControl
            {
                private readonly string title;
                private readonly string[] options;
                private readonly UiIcon[] glyphs;
                private int index;
                private readonly Action<int> onSelect;
                private int hoverIndex = -1;

                public PopupSegmentRow(string title, string[] options, UiIcon[] glyphs, int index, Action<int> onSelect)
                {
                    this.title = title;
                    this.options = options;
                    this.glyphs = glyphs;
                    this.index = index;
                    this.onSelect = onSelect;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Bg;
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontName;
                    AccessibleName = title;
                    AccessibleRole = AccessibleRole.ToolBar;
                    AccessibleDescription = UiText.T("当前选项：", "Selected option: ") + options[index];
                    TabStop = true;
                }

                private Rectangle TrackRect()
                {
                    int left = UiKit.S(16);
                    int titleW = UiKit.MeasureTextWidth(title, UiKit.FontName);
                    int x = left + titleW + UiKit.S(12);
                    int h = UiKit.S(38);
                    return new Rectangle(x, (Height - h) / 2, Math.Max(UiKit.S(120), Width - UiKit.S(16) - x), h);
                }

                private Rectangle[] SegmentRects()
                {
                    Rectangle[] rects = new Rectangle[options.Length];
                    Rectangle track = TrackRect();
                    int pad = UiKit.S(3), gap = UiKit.S(2);
                    int innerW = track.Width - pad * 2;
                    int segW = (innerW - gap * (options.Length - 1)) / options.Length;
                    for (int i = 0; i < options.Length; i++)
                        rects[i] = new Rectangle(track.X + pad + i * (segW + gap), track.Y + pad, segW, track.Height - pad * 2);
                    return rects;
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    UiKit.PaintCard(g, new RectangleF(0, 0, Width, Height), UiKit.S(12f), Card,
                        Focused ? UiColors.Primary : UiColors.CardBorder);
                    int left = UiKit.S(16);
                    // 标题在整行内垂直居中（这一行没有说明文字，不能再沿用“标题+说明”的顶对齐模板）
                    int baselineY = UiKit.BaselineForCenteredLine(g, UiKit.FontName, 0, Height);
                    UiKit.DrawOnBaseline(g, title, UiKit.FontName, left, TrackRect().X - left - UiKit.S(8), baselineY, TextMain, TextFormatFlags.Left);

                    Rectangle track = TrackRect();
                    using (GraphicsPath path = UiKit.RoundedRect(track, UiKit.S(12f)))
                    using (SolidBrush b = new SolidBrush(UiColors.SurfaceContainer)) g.FillPath(b, path);

                    Rectangle[] rects = SegmentRects();
                    int iconSize = UiKit.S(13), iconGap = UiKit.S(5);
                    for (int i = 0; i < options.Length; i++)
                    {
                        bool selected = i == index;
                        Rectangle r = rects[i];
                        using (GraphicsPath path = UiKit.RoundedRect(r, UiKit.S(10f)))
                        {
                            if (selected)
                            {
                                using (SolidBrush b = new SolidBrush(UiColors.Brand)) g.FillPath(b, path);
                            }
                            else if (hoverIndex == i)
                            {
                                using (SolidBrush b = new SolidBrush(UiColors.SurfaceContainerHigh)) g.FillPath(b, path);
                            }
                        }
                        Font font = selected ? UiKit.FontChipBold : UiKit.FontChip;
                        Color ink = selected ? UiColors.OnPrimary : (hoverIndex == i ? TextMain : TextSub);
                        int textW = UiKit.MeasureTextWidth(options[i], font);
                        bool hasIcon = glyphs != null && i < glyphs.Length;
                        int total = (hasIcon ? iconSize + iconGap : 0) + textW;
                        int startX = r.X + Math.Max(UiKit.S(4), (r.Width - total) / 2);
                        if (hasIcon)
                        {
                            IconPainter.Draw(g, new RectangleF(startX, r.Y + (r.Height - iconSize) / 2f, iconSize, iconSize), glyphs[i], ink, 2.3f);
                            startX += iconSize + iconGap;
                        }
                        TextRenderer.DrawText(g, options[i], font,
                            new Rectangle(startX, r.Y, textW + UiKit.S(4), r.Height), ink,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }

                protected override void OnMouseDown(MouseEventArgs e)
                {
                    base.OnMouseDown(e);
                    Rectangle[] rects = SegmentRects();
                    for (int i = 0; i < rects.Length; i++)
                    {
                        if (!rects[i].Contains(e.Location)) continue;
                        SelectIndex(i);
                        return;
                    }
                }

                protected override void OnMouseMove(MouseEventArgs e)
                {
                    base.OnMouseMove(e);
                    Rectangle[] rects = SegmentRects();
                    int hover = -1;
                    for (int i = 0; i < rects.Length; i++) if (rects[i].Contains(e.Location)) hover = i;
                    if (hover != hoverIndex) { hoverIndex = hover; Invalidate(); }
                }

                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hoverIndex = -1; Invalidate(); }

                private void SelectIndex(int next)
                {
                    if (next < 0 || next >= options.Length || next == index) return;
                    index = next;
                    AccessibleDescription = UiText.T("当前选项：", "Selected option: ") + options[index];
                    Invalidate();
                    if (onSelect != null) onSelect(index);
                }

                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Left) SelectIndex(Math.Max(0, index - 1));
                    else if (e.KeyCode == Keys.Right) SelectIndex(Math.Min(options.Length - 1, index + 1));
                    else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        if (onSelect != null) onSelect(index);
                    }
                    else return;
                    e.Handled = true;
                }
            }

            // 底部工具条按钮：图标 + 文字居中；文字为空时只画图标（如设置齿轮）
            private sealed class PopupFooterButton : PopupActionControl
            {
                private readonly UiIcon glyph;
                private readonly bool danger;
                private readonly bool accent;
                private bool hovered;

                public PopupFooterButton(string text, UiIcon glyph, bool danger, bool accent = false)
                {
                    Text = text;
                    this.glyph = glyph;
                    this.danger = danger;
                    this.accent = accent;
                    SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                           ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                    BackColor = Bg;
                    Cursor = Cursors.Hand;
                    Font = UiKit.FontName;
                    AccessibleName = text;
                    AccessibleRole = AccessibleRole.PushButton;
                    TabStop = true;
                }

                // Typographic GDI+ measurement avoids the extra horizontal padding in footer label layout.
                private static int MeasureTextWidth(Graphics g, string text)
                {
                    if (string.IsNullOrEmpty(text)) return 0;
                    return (int)Math.Ceiling(g.MeasureString(text, UiKit.FontName, new PointF(0, 0), StringFormat.GenericTypographic).Width);
                }

                // 图标 + 间距 + 文字 + 两侧各 8px 的最小留白（剩余空间由 FooterWidths 再分配）
                internal static int PreferredWidth(string text)
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) // 屏幕 DC：此时按钮还没创建，字号按它的 DPI 换算
                        return PreferredWidth(g, text);
                }

                private static int PreferredWidth(Graphics g, string text)
                {
                    int content = UiKit.S(18);
                    int textW = MeasureTextWidth(g, text);
                    if (textW > 0) content += UiKit.S(8) + textW;
                    return content + UiKit.S(16);
                }

                protected override void OnPaint(PaintEventArgs e)
                {
                    base.OnPaint(e);
                    Graphics g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    // Neutral button surface with a subtle hover state.
                    // accent 用于底部设置入口：品牌色淡底 + 品牌色图标，和普通次级按钮区分开
                    Color fill, ink, iconInk;
                    if (accent)
                    {
                        fill = hovered ? UiColors.PrimaryContainer : UiColors.SurfaceContainer;
                        ink = UiColors.Primary;
                        iconInk = ink;
                    }
                    else
                    {
                        fill = hovered ? (danger ? UiKit.DangerFill() : UiColors.SecondaryHover) : UiColors.SecondaryFill;
                        ink = danger ? UiKit.DangerInk() : UiColors.TextSub;
                        iconInk = danger ? ink :
                            glyph == UiIcon.Refresh ? UiColors.Tertiary :
                            glyph == UiIcon.Sliders ? UiColors.Primary : ink;
                    }
                    UiKit.PaintCard(g, new RectangleF(0, 0, Width, Height), UiKit.S(12f), fill,
                        Focused ? UiColors.Primary : UiColors.CardBorder);
                    int iconSize = UiKit.S(18);
                    int gap = UiKit.S(8);
                    int textW = MeasureTextWidth(g, Text);
                    int total = iconSize + (textW > 0 ? gap + textW : 0);
                    int startX = Math.Max(UiKit.S(6), (Width - total) / 2);
                    IconPainter.Draw(g, new RectangleF(startX, (Height - iconSize) / 2f, iconSize, iconSize), glyph, iconInk, 2.25f);
                    if (textW > 0)
                    {
                        TextRenderer.DrawText(g, Text, UiKit.FontName,
                            new Rectangle(startX + iconSize + gap, 0, textW + UiKit.S(4), Height), ink,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    }
                }

                protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
                protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
                protected override void OnKeyDown(KeyEventArgs e)
                {
                    base.OnKeyDown(e);
                    if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                    {
                        OnClick(EventArgs.Empty);
                        e.Handled = true;
                    }
                }
            }
        }
    }
}
