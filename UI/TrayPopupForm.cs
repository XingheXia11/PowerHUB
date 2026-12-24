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
        private sealed partial class TrayPopupForm : Form, IMessageFilter
        {
            private const int WmMouseWheel = 0x020A;

            private readonly TrayContext owner;
            private List<PlanInfo> plans;
            private bool autoRun;
            private List<BatteryReading> readings;
            private readonly List<PopupDeviceRow> deviceRows = new List<PopupDeviceRow>();
            private readonly List<PopupPlanTile> planTiles = new List<PopupPlanTile>(); // 与 plans 一一对应，激活项变化时原地改
            private PopupHeader header;
            private PopupViewport planViewport, deviceViewport; // 两个可滚动区域；内容放得下时高度正好等于内容高度
            private bool settingsOpen;
            private readonly Timer fadeTimer;

            private const int DesignWidth = 396;
            private const int Pad = UiSpace.Large;
            private const int Gap = UiSpace.Small;

            private static Color Bg { get { return UiColors.Background; } }
            private static Color Card { get { return UiColors.Card; } }
            private static Color Track { get { return UiColors.Track; } }
            private static Color TextMain { get { return UiColors.TextMain; } }
            private static Color TextSub { get { return UiColors.TextSub; } }
            private static Color LowColor { get { return UiColors.Low; } }
            private static Color ChargingColor { get { return UiColors.Charging; } }


            public TrayPopupForm(TrayContext owner, List<PlanInfo> plans, bool autoRun, List<BatteryReading> readings)
            {
                this.owner = owner;
                this.plans = plans ?? new List<PlanInfo>();
                this.autoRun = autoRun;
                this.readings = readings ?? new List<BatteryReading>();
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                BackColor = Bg;
                Padding = Padding.Empty;
                DoubleBuffered = true;
                Opacity = 0D;
                System.ComponentModel.Container container = new System.ComponentModel.Container();
                fadeTimer = new Timer(container) { Interval = 12 };
                fadeTimer.Tick += delegate
                {
                    double value = Opacity + 0.12;
                    if (value >= 1D) { Opacity = 1D; fadeTimer.Stop(); }
                    else Opacity = value;
                };
                Application.AddMessageFilter(this);
                BuildMainView();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) Application.RemoveMessageFilter(this);
                base.Dispose(disposing);
            }

            // 计划集合没变、只是激活项变了（面板开着时外部切换）：原地更新磁贴与标题，不重建任何控件
            public void SyncActivePlan(List<PlanInfo> newPlans)
            {
                plans = newPlans ?? new List<PlanInfo>();
                if (settingsOpen || header == null) return; // 设置页没有磁贴，返回主界面时会重建
                for (int i = 0; i < planTiles.Count && i < plans.Count; i++) planTiles[i].SetActive(plans[i].IsActive);
                header.SetState(GetActiveModeText(), GetActiveRank());
            }

            // 重新打开面板时从顶部看起（设置页打开时列表已随主界面一起销毁，返回时会重建）
            internal void ResetScroll()
            {
                if (planViewport != null && !planViewport.IsDisposed) planViewport.SetOffset(0);
                if (deviceViewport != null && !deviceViewport.IsDisposed) deviceViewport.SetOffset(0);
            }

            // 面板高度上限：所在屏幕工作区的高度再留一点边。首次构建还没有窗口，按光标所在屏幕算（与弹出定位一致）
            private int MaxPopupHeight()
            {
#if POWERHUB_PREVIEW
                if (owner.PreviewMaxPopupHeight > 0) return owner.PreviewMaxPopupHeight; // 预览用：模拟小屏幕
#endif
                Screen screen = IsHandleCreated ? Screen.FromRectangle(Bounds) : Screen.FromPoint(Cursor.Position);
                return screen.WorkingArea.Height - UiKit.S(UiSpace.Large);
            }

            // 光标在哪个可滚动列表上就滚哪个；光标在标题、底栏等位置时滚主列表
            private PopupViewport ScrollTarget(Point clientPoint)
            {
                foreach (PopupViewport v in new[] { planViewport, deviceViewport })
                    if (v != null && v.CanScroll && v.Bounds.Contains(clientPoint)) return v;
                return PrimaryScrollTarget();
            }

            // 主列表：设备列表优先（通常更长），其次电源模式
            private PopupViewport PrimaryScrollTarget()
            {
                if (deviceViewport != null && deviceViewport.CanScroll) return deviceViewport;
                return planViewport != null && planViewport.CanScroll ? planViewport : null;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WmMouseWheel || !Visible) return false;
                bool ours = false;
                for (Control c = Control.FromChildHandle(m.HWnd); c != null; c = c.Parent)
                    if (c == this) { ours = true; break; }
                if (!ours) return false;
                long lp = m.LParam.ToInt64();
                Point at = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF))); // lParam 是光标的屏幕坐标
                PopupViewport target = ScrollTarget(at);
                if (target == null) return false;
                return target.ScrollWheel((short)((ulong)m.WParam.ToInt64() >> 16)); // wParam 高位字是有符号的滚动量
            }

            internal void StartFadeIn()
            {
                Opacity = 0D;
                fadeTimer.Stop();
                fadeTimer.Start();
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                    cp.ExStyle |= 0x00000080;    // WS_EX_TOOLWINDOW
                    return cp;
                }
            }

            public void RefreshData(List<PlanInfo> newPlans, bool currentAutoRun, List<BatteryReading> newReadings)
            {
                plans = newPlans ?? new List<PlanInfo>();
                autoRun = currentAutoRun;
                readings = newReadings ?? new List<BatteryReading>();
                Rebuild();
            }

            private void Rebuild()
            {
                if (settingsOpen) BuildSettingsView();
                else BuildMainView();
            }

            // 电量刷新：设备集合不变时原地更新各行，避免重建控件导致的闪烁
            public void UpdateDeviceReadings(List<BatteryReading> newReadings)
            {
                if (newReadings == null) return;
                if (settingsOpen) { readings = newReadings; return; }
                if (DeviceSignature(newReadings) != DeviceSignature(readings))
                {
                    readings = newReadings;
                    BuildMainView();
                    return;
                }
                readings = newReadings;
                foreach (PopupDeviceRow row in deviceRows)
                {
                    foreach (BatteryReading r in newReadings)
                    {
                        if (r.DeviceId == row.Key) { row.SetReading(r); break; }
                    }
                }
            }

            private static string DeviceSignature(List<BatteryReading> list)
            {
                if (list == null) return "";
                StringBuilder sb = new StringBuilder();
                foreach (BatteryReading r in list) sb.Append(r.DeviceId).Append('|');
                return sb.ToString();
            }

            private void BuildMainView()
            {
                settingsOpen = false;
                bool anchored = IsHandleCreated;
                int anchorBottom = Bottom;
                // 滚动位置跨重建保留（设备增减、进出设置页后还停在原处）；旧视口对象随 ClearControls 销毁，
                // 但偏移量是普通字段，销毁后仍读得到
                int keepPlanScroll = planViewport != null ? planViewport.Offset : 0;
                int keepDeviceScroll = deviceViewport != null ? deviceViewport.Offset : 0;
                planViewport = null;
                deviceViewport = null;
                header = null;
                ClearControls();
                deviceRows.Clear();
                planTiles.Clear();
                int w = UiKit.S(DesignWidth);
                int x = UiKit.S(Pad);
                int gap = UiKit.S(Gap);
                int innerW = w - x * 2;
                int y = UiKit.S(Pad);

                int headerH = UiKit.S(64);
                string themeText = ThemeShortText();
                int chipW = PopupChipButton.MeasureWidth(themeText);
                int rightInset = chipW + UiKit.S(UiSpace.Medium) + UiKit.S(UiSpace.Small);
                header = new PopupHeader(GetActiveModeText(), GetActiveRank(), rightInset);
                header.SetBounds(x, y, innerW, headerH);
                Controls.Add(header);

                PopupChipButton themeChip = new PopupChipButton(themeText,
                    UiText.T("切换主题：", "Switch theme: ") + themeText);
                themeChip.SetBounds(x + innerW - chipW - UiKit.S(UiSpace.Medium), y + (headerH - UiKit.S(24)) / 2, chipW, UiKit.S(24));
                themeChip.Click += delegate { owner.CycleTheme(); };
                Controls.Add(themeChip);
                themeChip.BringToFront(); // WinForms 中先加入的控件在最上层，必须显式提到前面
                y += headerH + UiKit.S(UiSpace.Large);

                bool showPlans = owner.cfg.ShowPowerPlan && plans.Count > 0;
                bool showDevices = owner.cfg.ShowDeviceBattery && readings.Count > 0;
                int planCount = showPlans ? plans.Count : 0;
                int cols = planCount <= 4 ? planCount : 1;
                int rows = planCount > 0 ? (planCount + cols - 1) / cols : 0;
                int tileH = cols == 1 ? UiKit.S(48) : UiKit.S(80); // 多列磁贴：图标 + 名称
                int tileW = cols > 0 ? (innerW - gap * (cols - 1)) / cols : 0;
                int planListH = rows > 0 ? rows * tileH + (rows - 1) * gap : 0;
                int rowH = UiKit.S(80);
                int deviceCount = showDevices ? readings.Count : 0;
                int deviceListH = deviceCount * rowH;

                // 高度上限：整个面板不超过屏幕工作区（再留一点边）。放不下时先压缩设备列表（至少留一行），
                // 再压缩电源模式列表（至少留一排磁贴），被压缩的列表在内部滚动；放得下时两个视口都正好等于内容高度
                int btnH = UiKit.S(40);
                int autoH = UiKit.S(48);
                int labelH = UiKit.S(20) + UiKit.S(UiSpace.Small) + UiKit.S(UiSpace.Large);
                int chrome = UiKit.S(Pad) + headerH + UiKit.S(UiSpace.Large) + autoH + UiKit.S(UiSpace.Large) + btnH + UiKit.S(Pad)
                           + (showPlans ? labelH : 0) + (showDevices ? labelH : 0);
                int room = MaxPopupHeight() - chrome;
                int planViewH = planListH, deviceViewH = deviceListH;
                if (planListH + deviceListH > room)
                {
                    deviceViewH = Math.Min(deviceListH, Math.Max(rowH, room - planListH));
                    planViewH = Math.Min(planListH, Math.Max(tileH, room - deviceViewH));
                }

                if (showPlans)
                {
                    AddSectionLabel(x, ref y, innerW, UiText.T("电源模式", "Power plans"));
                    planViewport = new PopupViewport();
                    planViewport.SetBounds(x, y, innerW, planViewH);
                    Controls.Add(planViewport);
                    for (int i = 0; i < planCount; i++)
                    {
                        PlanInfo plan = plans[i];
                        int r = i / cols, c = i % cols;
                        PopupPlanTile tile = new PopupPlanTile(plan.Name, owner.PlanRank(plan.Name), plan.IsActive, cols == 1);
                        Guid guid = plan.Guid;
                        tile.Click += delegate { owner.ClosePopupMenu(); owner.ActivatePlan(guid); };
                        planViewport.AddItem(tile, c * (tileW + gap), r * (tileH + gap), tileW, tileH);
                        planTiles.Add(tile);
                    }
                    planViewport.Finish(planListH, keepPlanScroll);
                    y += planViewH + UiKit.S(UiSpace.Large);
                }

                if (showDevices)
                {
                    AddSectionLabel(x, ref y, innerW, UiText.T("已连接设备", "Connected devices"), UiText.DeviceCount(readings.Count));
                    deviceViewport = new PopupViewport();
                    deviceViewport.SetBounds(x, y, innerW, deviceViewH);
                    Controls.Add(deviceViewport);
                    for (int i = 0; i < readings.Count; i++)
                    {
                        RowGroupPosition group = deviceCount == 1 ? RowGroupPosition.Single :
                            i == 0 ? RowGroupPosition.First :
                            i == deviceCount - 1 ? RowGroupPosition.Last : RowGroupPosition.Middle;
                        PopupDeviceRow row = new PopupDeviceRow(readings[i], owner.cfg.LowBatteryThreshold, group);
                        deviceViewport.AddItem(row, 0, i * rowH, innerW, rowH);
                        deviceRows.Add(row);
                    }
                    deviceViewport.Finish(deviceListH, keepDeviceScroll);
                    y += deviceViewH + UiKit.S(UiSpace.Large);
                }

                AutoStartRow autoRow = new AutoStartRow(autoRun);
                autoRow.SetBounds(x, y, innerW, autoH);
                autoRow.Click += delegate
                {
                    bool want = !owner.IsAutoRun();
                    bool ok = owner.SetAutoRun(want);
                    autoRun = owner.SafeIsAutoRun();
                    if (!ok || autoRun != want)
                    {
                        try
                        {
                            owner.tray.BalloonTipTitle = UiText.T("设置失败", "Setting failed");
                            owner.tray.BalloonTipText = want
                                ? UiText.T("无法启用开机自启动（注册表写入失败）。", "Couldn't enable launch at startup (registry write failed).")
                                : UiText.T("无法取消开机自启动（注册表写入失败）。", "Couldn't disable launch at startup (registry write failed).");
                            owner.tray.ShowBalloonTip(2000);
                        }
                        catch { }
                    }
                    BuildMainView();
                };
                Controls.Add(autoRow);
                y += autoH + UiKit.S(UiSpace.Large);

                int gearW = UiKit.S(40);
                // 文字按钮按内容分配宽度，避免英文标签顶到边框
                int[] btnWs = FooterWidths(new string[] { UiText.T("刷新", "Refresh"), UiText.T("电源选项", "Options"), UiText.T("退出", "Exit") }, innerW, gearW, gap);
                int btnX = x;
                PopupFooterButton refreshButton = new PopupFooterButton(UiText.T("刷新", "Refresh"), UiIcon.Refresh, false);
                refreshButton.SetBounds(btnX, y, btnWs[0], btnH);
                refreshButton.Click += delegate { owner.ForceRefresh(); };
                Controls.Add(refreshButton);
                btnX += btnWs[0] + gap;

                PopupFooterButton optionsButton = new PopupFooterButton(UiText.T("电源选项", "Options"), UiIcon.Sliders, false);
                optionsButton.SetBounds(btnX, y, btnWs[1], btnH);
                optionsButton.Click += delegate
                {
                    owner.ClosePopupMenu();
                    TrayContext.OpenPowerOptions();
                };
                Controls.Add(optionsButton);
                btnX += btnWs[1] + gap;

                PopupFooterButton exitButton = new PopupFooterButton(UiText.T("退出", "Exit"), UiIcon.LogOut, true);
                exitButton.SetBounds(btnX, y, btnWs[2], btnH);
                exitButton.Click += delegate { owner.ExitApp(); };
                Controls.Add(exitButton);
                btnX += btnWs[2] + gap;

                PopupFooterButton settingsButton = new PopupFooterButton("", UiIcon.Gear, false, true);
                settingsButton.AccessibleName = UiText.T("设置", "Settings");
                settingsButton.SetBounds(btnX, y, btnWs[3], btnH);
                settingsButton.Click += delegate { BuildSettingsView(); };
                Controls.Add(settingsButton);
                y += btnH + UiKit.S(Pad);

                ClientSize = new Size(w, y);
                ApplyPopupRegion();
                KeepBottomEdge(anchored, anchorBottom);
            }

            internal void BuildSettingsView()
            {
                settingsOpen = true;
                bool anchored = IsHandleCreated;
                int anchorBottom = Bottom;
                ClearControls();
                deviceRows.Clear();
                planTiles.Clear();
                planViewport = null;   // 主界面的滚动列表已随 ClearControls 销毁，别再用到旧引用
                deviceViewport = null;
                int w = UiKit.S(DesignWidth);
                int x = UiKit.S(Pad);
                int innerW = w - x * 2;
                int gap = UiKit.S(Gap);
                int y = UiKit.S(Pad);

                int headerH = UiKit.S(64);
                string languageChipText = UiText.IsEnglish ? "中文" : "EN";
                string languageName = UiText.IsEnglish ? UiText.T("简体中文", "Chinese") : "English";
                int languageChipW = PopupChipButton.MeasureWidth(languageChipText);
                int headerRightInset = languageChipW + UiKit.S(UiSpace.Medium) + UiKit.S(UiSpace.Small);
                header = new PopupHeader("", -1, headerRightInset);
                header.AccessibleName = UiText.T("PowerHUB 设置", "PowerHUB settings");
                header.SetBounds(x, y, innerW, headerH);
                Controls.Add(header);
                PopupChipButton languageChip = new PopupChipButton(languageChipText,
                    UiText.T("切换语言到 ", "Switch language to ") + languageName);
                languageChip.SetBounds(x + innerW - languageChipW - UiKit.S(UiSpace.Medium),
                    y + (headerH - UiKit.S(24)) / 2, languageChipW, UiKit.S(24));
                languageChip.Click += delegate
                {
                    owner.SetLanguage(UiText.IsEnglish ? "zh" : "en");
                    BuildSettingsView();
                };
                Controls.Add(languageChip);
                languageChip.BringToFront();
                y += headerH + UiKit.S(UiSpace.Large);

                int rowH = UiKit.S(56);

                AddSectionLabel(x, ref y, innerW, UiText.T("外观", "Appearance"));
                PopupSegmentRow themeRow = new PopupSegmentRow(UiText.T("主题", "Theme"),
                    new string[] { UiText.T("跟随系统", "System"), UiText.T("浅色", "Light"), UiText.T("深色", "Dark") },
                    new UiIcon[] { UiIcon.Monitor, UiIcon.Sun, UiIcon.Moon },
                    ThemeManager.Mode == "Light" ? 1 : ThemeManager.Mode == "Dark" ? 2 : 0,
                    delegate(int i) { owner.SetTheme(i == 0 ? "System" : i == 1 ? "Light" : "Dark"); });
                themeRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(themeRow);
                y += rowH + gap;

                AddSectionLabel(x, ref y, innerW, UiText.T("设备电量", "Device battery"));

                // 依赖项随上级开关置灰：电量监控关闭时其余电量设置不可调，低电量提醒关闭时阈值不可调
                PopupStepperRow intervalRow = null, thresholdRow = null;
                PopupToggleRow keepRow = null, disconnectedRow = null, alertRow = null;
                Action refreshDependent = delegate
                {
                    bool monitor = owner.cfg.DeviceBatteryEnabled;
                    intervalRow.Enabled = monitor;
                    keepRow.Enabled = monitor;
                    disconnectedRow.Enabled = monitor;
                    alertRow.Enabled = monitor;
                    thresholdRow.Enabled = monitor && owner.cfg.LowBatteryAlert;
                };

                // 顺序按依赖关系排：监控本身 → 监控的几个参数 → 低电量提醒及其阈值
                // 同一分区里的行拼成一张分组卡片（首行圆上角、末行圆下角、行间细分隔线），比一排独立卡片更清爽
                PopupToggleRow monitorRow = new PopupToggleRow(UiText.T("电量监控", "Battery monitoring"),
                    UiText.T("轮询 2.4G 接收器读取外设电量", "Poll 2.4 GHz receiver battery"),
                    UiIcon.Battery, UiColors.Primary, owner.cfg.DeviceBatteryEnabled,
                    delegate(bool on)
                    {
                        owner.cfg.DeviceBatteryEnabled = on;
                        owner.SaveConfig();
                        owner.ApplyDeviceSettings();
                        refreshDependent();
                    }, RowGroupPosition.First);
                monitorRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(monitorRow);
                y += rowH;

                intervalRow = new PopupStepperRow(UiText.T("刷新间隔", "Refresh interval"),
                    UiText.T("后台轮询电量的周期", "Battery polling rate"),
                    UiIcon.Timer, UiColors.Normal, UiText.Interval(owner.cfg.RefreshInterval),
                    delegate(int step)
                    {
                        int value = owner.cfg.RefreshInterval + step * 5;
                        if (value < 5) value = 5;
                        if (value > 300) value = 300;
                        owner.cfg.RefreshInterval = value;
                        owner.SaveConfig();
                        owner.ApplyDeviceSettings();
                        intervalRow.SetValueText(UiText.Interval(value));
                    }, RowGroupPosition.Middle);
                intervalRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(intervalRow);
                y += rowH;

                keepRow = new PopupToggleRow(UiText.T("保留上次读数", "Keep last reading"),
                    UiText.T("休眠或关机时仍显示最后电量", "Retain level while off or asleep"),
                    UiIcon.Bookmark, UiColors.Purple, owner.cfg.KeepLastReading,
                    delegate(bool on)
                    {
                        owner.cfg.KeepLastReading = on;
                        owner.SaveConfig();
                        owner.ApplyDeviceSettings();
                    }, RowGroupPosition.Middle);
                keepRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(keepRow);
                y += rowH;

                disconnectedRow = new PopupToggleRow(UiText.T("显示已断开设备", "Show disconnected devices"),
                    UiText.T("接收器拔出后仍保留该设备", "Keep listed after unplugging"),
                    UiIcon.Plug, UiColors.Tertiary, owner.cfg.ShowDisconnected,
                    delegate(bool on)
                    {
                        owner.cfg.ShowDisconnected = on;
                        owner.SaveConfig();
                        owner.ApplyDeviceSettings();
                    }, RowGroupPosition.Middle);
                disconnectedRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(disconnectedRow);
                y += rowH;

                alertRow = new PopupToggleRow(UiText.T("低电量提醒", "Low battery alert"),
                    UiText.T("跌破阈值且未充电时弹一次气泡", "Alert below limit (not charging)"),
                    UiIcon.Bell, UiColors.Warning, owner.cfg.LowBatteryAlert,
                    delegate(bool on)
                    {
                        owner.cfg.LowBatteryAlert = on;
                        owner.SaveConfig();
                        if (owner.deviceManager != null) owner.deviceManager.LowBatteryAlert = on;
                        refreshDependent();
                    }, RowGroupPosition.Middle);
                alertRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(alertRow);
                y += rowH;

                thresholdRow = new PopupStepperRow(UiText.T("低电量阈值", "Low battery limit"),
                    UiText.T("低于该值视为低电量", "Low below this value"),
                    UiIcon.BatteryLow, UiColors.Low, owner.cfg.LowBatteryThreshold + "%",
                    delegate(int step)
                    {
                        int value = owner.cfg.LowBatteryThreshold + step * 5;
                        if (value < 5) value = 5;
                        if (value > 50) value = 50;
                        owner.cfg.LowBatteryThreshold = value;
                        owner.SaveConfig();
                        if (owner.deviceManager != null) owner.deviceManager.LowBatteryThreshold = value;
                        thresholdRow.SetValueText(value + "%");
                    }, RowGroupPosition.Last);
                thresholdRow.SetBounds(x, y, innerW, rowH);
                Controls.Add(thresholdRow);
                y += rowH + gap;

                refreshDependent();

                int btnH = UiKit.S(40);
                int btnW = (innerW - gap) / 2;
                PopupFooterButton backButton = new PopupFooterButton(UiText.T("返回", "Back"), UiIcon.ArrowLeft, false);
                backButton.SetBounds(x, y, btnW, btnH);
                backButton.Click += delegate { BuildMainView(); };
                Controls.Add(backButton);

                PopupFooterButton exitButton = new PopupFooterButton(UiText.T("退出", "Exit"), UiIcon.LogOut, true);
                exitButton.SetBounds(x + btnW + gap, y, btnW, btnH);
                exitButton.Click += delegate { owner.ExitApp(); };
                Controls.Add(exitButton);
                y += btnH + UiKit.S(Pad);

                ClientSize = new Size(w, y);
                ApplyPopupRegion();
                KeepBottomEdge(anchored, anchorBottom);
            }

            // 重建后窗口高度会变（进出设置页、设备增减）。面板平时贴在任务栏上方、底边朝向光标，
            // 顶边不动地向下长高会把底部按钮挤出屏幕：这里保持底边不动、向上生长，再整体贴回工作区
            private void KeepBottomEdge(bool anchored, int anchorBottom)
            {
                if (!anchored) return; // 首次构建还没有窗口，位置由 TrayContext.PositionPopup 决定
                Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
                int left = Left, top = anchorBottom - Height;
                if (left < area.Left) left = area.Left;
                if (left + Width > area.Right) left = area.Right - Width;
                if (top + Height > area.Bottom) top = area.Bottom - Height;
                if (top < area.Top) top = area.Top;
                if (left != Left || top != Top) Location = new Point(left, top);
            }

            // Esc：设置页返回主界面，主界面收起面板；方向键 / PgUp / PgDn 滚动可滚动的列表
            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (keyData == Keys.Escape)
                {
                    if (settingsOpen) BuildMainView();
                    else owner.HidePopup();
                    return true;
                }
                Keys key = keyData & Keys.KeyCode;
                if (key == Keys.Up || key == Keys.Down || key == Keys.Prior || key == Keys.Next)
                {
                    PopupViewport target = PrimaryScrollTarget();
                    if (target != null)
                    {
                        if (key == Keys.Prior || key == Keys.Next)
                            target.ScrollBy(key == Keys.Prior ? -(target.Height - UiKit.S(UiSpace.Large)) : target.Height - UiKit.S(UiSpace.Large));
                        else
                            target.ScrollBy(key == Keys.Up ? -UiKit.S(32) : UiKit.S(32));
                        return true;
                    }
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }

#if POWERHUB_PREVIEW
            // 预览用：模拟在“刷新间隔”的 + 号上按住再单击，返回数值变化（按住应连发多步，单击只走一步）
            internal string ExerciseStepper()
            {
                foreach (Control c in Controls)
                    if (c is PopupStepperRow && c.AccessibleName == UiText.T("刷新间隔", "Refresh interval"))
                        return ((PopupStepperRow)c).ExerciseRepeat();
                return "stepper not found (need settings view)";
            }

            // 预览用：进程内走一遍 Esc 键处理并返回状态。第一次应从设置页回到主界面，第二次应收起面板
            internal string ExerciseEscape()
            {
                StringBuilder report = new StringBuilder();
                for (int i = 1; i <= 2; i++)
                {
                    Message key = new Message();
                    bool handled = ProcessCmdKey(ref key, Keys.Escape);
                    PumpMessages(8);
                    report.AppendLine("esc #" + i + ": handled=" + handled + " settingsOpen=" + settingsOpen + " visible=" + Visible);
                }
                return report.ToString();
            }

            // 预览用：报告面板高度、两个列表的视口高度 / 内容高度 / 滚动位置 / 滑块位置
            internal string DescribeLayout()
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("form " + Width + "x" + Height + " maxPopupHeight=" + MaxPopupHeight() +
                              " settingsOpen=" + settingsOpen + " plans=" + plans.Count + " devices=" + readings.Count);
                if (planViewport != null) sb.AppendLine("  " + planViewport.Describe("plans"));
                else sb.AppendLine("  plans: (not shown)");
                if (deviceViewport != null) sb.AppendLine("  " + deviceViewport.Describe("devices"));
                else sb.AppendLine("  devices: (not shown)");
                return sb.ToString();
            }

            private static string OffsetText(PopupViewport v)
            {
                return v == null ? "(none)" : v.Offset + "/" + v.MaxOffset;
            }

            // 预览用：把某个列表直接滚到指定位置（value < 0 表示滚到底）
            internal string ExerciseScroll(string which, int value)
            {
                PopupViewport v = which == "plans" ? planViewport : which == "devices" ? deviceViewport : PrimaryScrollTarget();
                if (v == null) return "scroll " + which + ": no viewport";
                int target = value < 0 ? v.MaxOffset : Math.Min(value, v.MaxOffset);
                bool moved = v.SetOffset(target);
                PumpMessages(4);
                return "scroll " + which + " -> offset " + v.Offset + "/" + v.MaxOffset + " moved=" + moved;
            }

            // 预览用：向面板发真实的 WM_MOUSEWHEEL（走消息过滤器那条路），光标坐标取目标列表中央
            internal string ExerciseWheel(string which, int notches)
            {
                PopupViewport v = which == "plans" ? planViewport : deviceViewport != null ? deviceViewport : planViewport;
                if (v == null) return "wheel: no viewport to scroll";
                int before = v.Offset;
                Point screen = v.PointToScreen(new Point(v.Width / 2, v.Height / 2));
                // 每发一条消息带一格滚动量（高 16 位是有符号的 ±120），正数向下滚
                IntPtr wParam = (IntPtr)unchecked((int)((uint)(ushort)(short)(notches < 0 ? 120 : -120) << 16));
                IntPtr lParam = (IntPtr)(((screen.Y & 0xFFFF) << 16) | (screen.X & 0xFFFF));
                for (int i = 0; i < Math.Abs(notches); i++)
                {
                    PostMessage(v.CenterChildHandle(), 0x020A, wParam, lParam);
                    PumpMessages(2);
                }
                return "wheel " + (which == "plans" ? "plans" : "devices") + " x" + notches + " at screen " + screen +
                       ": offset " + before + " -> " + v.Offset + "/" + v.MaxOffset;
            }

            internal string ExerciseDrag(string which, int travel)
            {
                PopupViewport v = which == "plans" ? planViewport : deviceViewport;
                if (v == null) return "drag: no " + which + " viewport";
                return v.ExerciseDrag(travel);
            }

            // 预览用：依次走面板自己的 ProcessCmdKey（不发真实按键），报告每一步后两个列表的偏移
            internal string ExerciseKeys(string spec)
            {
                StringBuilder report = new StringBuilder();
                foreach (string raw in spec.Split(','))
                {
                    string name = raw.Trim().ToLowerInvariant();
                    Keys key = name == "pgdn" ? Keys.Next : name == "pgup" ? Keys.Prior :
                               name == "down" ? Keys.Down : name == "up" ? Keys.Up : Keys.None;
                    if (key == Keys.None) { report.AppendLine("key " + name + ": unknown"); continue; }
                    Message msg = new Message();
                    bool handled = ProcessCmdKey(ref msg, key);
                    PumpMessages(2);
                    report.AppendLine("key " + name + ": handled=" + handled +
                                      " plans=" + OffsetText(planViewport) + " devices=" + OffsetText(deviceViewport));
                }
                return report.ToString();
            }

            // 预览用：模拟面板开着时系统里的激活计划被外部切换（走一次轮询路径），
            // 检查磁贴与标题是否原地更新、控件是否被复用
            internal string ExerciseActivate(int index)
            {
                List<PopupPlanTile> tilesBefore = new List<PopupPlanTile>(planTiles);
                PopupHeader headerBefore = header;
                owner.PreviewActivatePlan(index);
                PumpMessages(6);
                int sameTiles = 0;
                for (int i = 0; i < tilesBefore.Count && i < planTiles.Count; i++)
                    if (ReferenceEquals(tilesBefore[i], planTiles[i])) sameTiles++;
                StringBuilder report = new StringBuilder();
                report.AppendLine("activate " + index + ": tiles reused " + sameTiles + "/" + tilesBefore.Count +
                                  " headerReused=" + ReferenceEquals(headerBefore, header));
                report.Append("  tile active flags:");
                foreach (PopupPlanTile t in planTiles) report.Append(t.IsActive ? " 1" : " 0");
                report.AppendLine();
                report.AppendLine("  header: " + (header != null ? header.CurrentSubtitle : "(null)"));
                string active = "";
                for (int i = 0; i < plans.Count; i++) if (plans[i].IsActive) active += i + " ";
                report.AppendLine("  plans active index: " + (active.Length > 0 ? active.Trim() : "none"));
                return report.ToString();
            }
#endif

            // 底部工具条各按钮的宽度：前几个是文字按钮，最后一个是齿轮；available 是含间隙在内的总宽度。
            // 文字按钮至少取“内容 + 两侧各 8px”，剩余宽度均分给它们（齿轮保持正方形）；放不下退回等宽
            private static int[] FooterWidths(string[] labels, int available, int gearW, int gap)
            {
                int[] widths = new int[labels.Length + 1];
                int needed = gearW + gap * labels.Length;
                for (int i = 0; i < labels.Length; i++)
                {
                    widths[i] = PopupFooterButton.PreferredWidth(labels[i]);
                    needed += widths[i];
                }
                widths[labels.Length] = gearW;
                if (needed <= available)
                {
                    int extra = (available - needed) / labels.Length;
                    for (int i = 0; i < labels.Length; i++) widths[i] += extra;
                    widths[labels.Length - 1] += available - needed - extra * labels.Length; // 取整余数补给最后一个
                    return widths;
                }
                int equal = (available - gearW - gap * labels.Length) / labels.Length;
                for (int i = 0; i < labels.Length; i++) widths[i] = equal;
                return widths;
            }

            // Inset section labels slightly from the card edge.
            private void AddSectionLabel(int x, ref int y, int width, string text, string meta = null)
            {
                PopupSectionLabel label = new PopupSectionLabel(text, meta);
                label.SetBounds(x + UiKit.S(UiSpace.Large), y, width - UiKit.S(UiSpace.Large * 2), UiKit.S(20));
                Controls.Add(label);
                y += UiKit.S(20) + UiKit.S(UiSpace.Small);
            }

            private string GetActiveModeText()
            {
                foreach (PlanInfo p in plans)
                    if (p.IsActive) return UiText.T("当前：", "Current: ") + p.Name;
                return UiText.T("当前：未知模式", "Current: unknown power plan");
            }

            private int GetActiveRank()
            {
                foreach (PlanInfo p in plans)
                    if (p.IsActive) return owner.PlanRank(p.Name);
                return 1;
            }

            private static string ThemeShortText()
            {
                if (string.Equals(ThemeManager.Mode, "Light", StringComparison.OrdinalIgnoreCase)) return UiText.T("浅色主题", "Light");
                if (string.Equals(ThemeManager.Mode, "Dark", StringComparison.OrdinalIgnoreCase)) return UiText.T("深色主题", "Dark");
                return UiText.T("跟随系统", "System");
            }

            private void ClearControls()
            {
                for (int i = Controls.Count - 1; i >= 0; i--)
                {
                    Control c = Controls[i];
                    Controls.RemoveAt(i);
                    c.Dispose();
                }
            }

            private void ApplyPopupRegion()
            {
                Region old = Region;
                using (GraphicsPath path = UiKit.RoundedRect(new RectangleF(0, 0, Width, Height), UiKit.S(12)))
                    Region = new Region(path);
                if (old != null) old.Dispose();
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = new Pen(UiColors.CardBorder))
                using (GraphicsPath path = UiKit.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), UiKit.S(12)))
                    e.Graphics.DrawPath(pen, path);
            }
        }
    }
}
