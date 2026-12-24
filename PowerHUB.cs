// PowerHUB —— Windows 托盘电源计划与外设电量中心
// 右键点击托盘图标弹出快速菜单；双击图标直达 Windows 电源选项。
// 直接调用 powrprof.dll（PowerEnumerate / PowerGetActiveScheme / PowerSetActiveScheme），
// 不依赖 powercfg.exe，不会闪黑窗。
// 编译：双击运行 build.cmd（使用 Windows 自带的 .NET Framework csc.exe）

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using PowerHUB.Core;
using PowerHUB.UI;
using PowerHUB.Utils;

[assembly: AssemblyTitle("PowerHUB")]
[assembly: AssemblyDescription("Windows System & Device Hub")]
[assembly: AssemblyProduct("PowerHUB")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]

namespace PowerHUB
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // 隐藏参数：导出三档图标 PNG（256px，README 素材/预览用）后退出
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && string.Equals(args[1], "/export-icons", StringComparison.OrdinalIgnoreCase))
            {
                AppIcons.ExportIcons(Application.StartupPath);
                return;
            }

#if POWERHUB_PREVIEW
            if (args.Length > 2 && string.Equals(args[1], "/preview", StringComparison.OrdinalIgnoreCase))
            {
                Application.EnableVisualStyles();
                AppConfig previewConfig = AppConfig.Load();
                ThemeManager.Apply(args.Length > 3 ? args[3] : previewConfig.Theme);
                TrayContext context = new TrayContext(previewConfig);
                context.PreviewToFile(args[2], args.Length > 4 ? args[4] : "");
                return;
            }
#endif

            // 先抢单实例互斥：第二个实例不再加载配置、不做迁移，直接退出
            bool createdNew;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, @"Local\PowerHUB.SingleInstance", out createdNew))
            {
                if (!createdNew) return; // 已有实例在运行
                AppConfig config = AppConfig.Load();
                UiText.SetLanguage(config.Language);
                Logger.DebugEnabled = config.DebugLog;
                ThemeManager.Apply(config.Theme);
                Migration.HandleLegacyProcess();

                Application.EnableVisualStyles();
                try
                {
                    Application.Run(new TrayContext(config));
                }
                catch (Exception ex)
                {
                    Logger.Error("主循环异常：" + ex.GetType().Name + " " + ex.Message);
                    MessageBox.Show(UiText.T("PowerHUB 发生错误，即将退出。\n\n", "PowerHUB encountered an error and will exit.\n\n") +
                        ex.GetType().Name + ": " + ex.Message,
                        "PowerHUB", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    internal sealed partial class TrayContext : ApplicationContext
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "PowerHUB";
        private const string LegacyRunValueName = "PowerPlanTray";
        private const string AppKeyPath = @"Software\PowerHUB";
        private const string LegacyAppKeyPath = @"Software\PowerPlanTray";
        private const string WelcomeValueName = "WelcomeShown";
        private const uint AccessScheme = 16; // powrprof.h: ACCESS_SCHEME
        private const uint ERROR_NO_MORE_ITEMS = 259; // PowerEnumerate 正常枚举结束

        private readonly OwnerForm ownerForm;
        private readonly IntPtr ownerHandle;
        private readonly NotifyIcon tray;
        private readonly Timer refreshTimer; // 定期检查电源计划是否有外部变化
        private readonly Icon[] iconCache = new Icon[3]; // 托盘图标按档位缓存，同档位内不重复出图
        private TrayPopupForm popupForm;
        private readonly AppConfig cfg;
        private string popupSignature = "";
        private bool popupAutoRun;
        private int switching;
        private bool menuOpen;
        private int refreshInProgress;
        private List<PlanInfo> lastPlans = new List<PlanInfo>();
        private DeviceManager deviceManager;
        private List<BatteryReading> batteryReadings = new List<BatteryReading>();
        private uint lastPlanError;      // 最近一次 GetPlans 遇到的真实 API 错误码（0 = 无）
        private uint reportedPlanError;  // 已提示过的错误码，避免重复弹窗
#if POWERHUB_PREVIEW
        private List<PlanInfo> previewPlans; // 预览用：plans:N 时替代真实电源计划（只在内存里，不调用也不修改系统计划）
        internal int PreviewMaxPopupHeight;  // 预览用：maxh:NNN 时模拟较小的屏幕工作区高度
#endif

        [DllImport("powrprof.dll")]
        private static extern uint PowerEnumerate(IntPtr RootPowerKey, IntPtr SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, uint AccessFlags, uint Index, byte[] Buffer, ref uint BufferSize);

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr UserRootPowerKey, ref Guid SchemeGuid);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadFriendlyName(IntPtr RootPowerKey, ref Guid SchemeGuid, IntPtr SubGroupOfPowerSettings, IntPtr PowerSettingGuid, byte[] Buffer, ref uint BufferSize);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string message);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point p);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

#if POWERHUB_PREVIEW
        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
#endif

        public TrayContext(AppConfig config)
        {
            // 隐藏窗体：接收 TaskbarCreated 广播，资源管理器重启后自动补回托盘图标。
            cfg = config;
            UiText.SetLanguage(cfg.Language);
            ownerForm = new OwnerForm(OnTaskbarCreated);
            ownerHandle = ownerForm.Handle;

            List<PlanInfo> plans = GetPlans();
            // 不使用系统默认 ContextMenuStrip；使用自绘悬浮菜单。
            tray = new NotifyIcon { Text = ComposeTooltip(plans) };
            tray.MouseClick += OnTrayClick;
            tray.MouseDoubleClick += OnTrayDoubleClick;
            ApplyIconForActive(plans);
            tray.Visible = true; // 图标与事件都就绪后再显示，启动瞬间不会出现空图标
            ReportPlanError();

            // 定期检查电源计划是否有外部变化（比如在控制面板里改了）
            refreshTimer = new Timer { Interval = cfg.PowerRefreshMs };
            refreshTimer.Tick += delegate { RefreshIfChangedAsync(); };
            refreshTimer.Start();

            // 预览构建只用于截图，不得改写用户的开机自启动项（它会把 Run 键指向预览 exe）
#if !POWERHUB_PREVIEW
            FixAutoRunPath();
            MigrateLegacyAutoRun();
#endif
            StartDeviceMonitor();
            ThemeManager.Changed += OnThemeChanged;

            // 启动时预热弹出菜单的字体和绘图资源，避免首次打开菜单才加载
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(TrayPopupForm).TypeHandle);

            // 欢迎气球仅首次运行弹一次（注册表标记），之后启动保持安静
            if (ShouldShowWelcome())
            {
                tray.BalloonTipTitle = UiText.T("PowerHUB 已在托盘运行", "PowerHUB is running in the system tray");
                tray.BalloonTipText = UiText.T(
                    "右键点击托盘图标打开快速菜单；双击打开 Windows 电源选项。",
                    "Right-click the tray icon for controls; double-click to open Windows Power Options.");
                tray.ShowBalloonTip(3000);
            }
        }

        private void OnTaskbarCreated()
        {
            try { tray.Visible = false; tray.Visible = true; } catch { }
        }

        private void OnTrayClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return; // 仅右键唤出面板
            TogglePopupMenu();
        }

        // 只显示托盘悬浮菜单，不显示独立主窗口。
        private void TogglePopupMenu()
        {
            try
            {
                if (popupForm != null && !popupForm.IsDisposed && popupForm.Visible)
                {
                    HidePopup();
                    return;
                }

                // 后台切换进行中：电源 API 会系统级阻塞，改用缓存列表保证菜单秒开
                List<PlanInfo> plans = switching == 1 ? lastPlans : RefreshPlans();
                if (popupForm == null || popupForm.IsDisposed)
                {
                    popupForm = new TrayPopupForm(this, plans, SafeIsAutoRun(), batteryReadings);
                    popupSignature = Signature(plans);
                    popupAutoRun = SafeIsAutoRun();
                    popupForm.Deactivate += delegate
                    {
                        if (popupForm == null || popupForm.IsDisposed || !popupForm.Visible) return;
                        // 点击任务栏/托盘引起的失焦不自动收起，交给托盘右键显式切换
                        if (CursorOverTaskbar()) return;
                        HidePopup();
                    };
                }
                else
                {
                    SyncPopup(plans, false); // 签名没变就只原地同步激活项，跳过全量重建
                    popupForm.ResetScroll(); // 重新打开从顶部看起
                }

                PositionPopup(popupForm);
                menuOpen = true;
                popupForm.Show(ownerForm);
                popupForm.StartFadeIn();
                popupForm.Activate();
                SetForegroundWindow(popupForm.Handle);
            }
            catch (Exception ex)
            {
                tray.BalloonTipTitle = UiText.T("无法打开快速菜单", "Couldn't open the quick menu");
                tray.BalloonTipText = ex.Message;
                tray.ShowBalloonTip(2500);
            }
        }

        private static void PositionPopup(Form form)
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int x = Cursor.Position.X - form.Width + UiKit.S(18);
            int y = Cursor.Position.Y - form.Height - UiKit.S(8);
            if (y < area.Top) y = Cursor.Position.Y + UiKit.S(8);
            if (x < area.Left) x = area.Left;
            if (x + form.Width > area.Right) x = area.Right - form.Width;
            if (y < area.Top) y = area.Top;
            if (y + form.Height > area.Bottom) y = area.Bottom - form.Height;
            form.Location = new Point(x, y);
        }

        private void HidePopup()
        {
            if (popupForm != null && !popupForm.IsDisposed) popupForm.Hide();
            menuOpen = false;
        }

        // 桌面工作区之外即任务栏，托盘溢出面板单独按窗口类名识别
        private static bool CursorOverTaskbar()
        {
            try
            {
                Point p = Cursor.Position;
                if (!Screen.FromPoint(p).WorkingArea.Contains(p)) return true;

                IntPtr h = WindowFromPoint(p);
                for (int i = 0; i < 8 && h != IntPtr.Zero; i++)
                {
                    StringBuilder sb = new StringBuilder(128);
                    if (GetClassName(h, sb, sb.Capacity) > 0)
                    {
                        string cls = sb.ToString();
                        if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                            cls.IndexOf("Overflow", StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                    h = GetParent(h);
                }
                return false;
            }
            catch { return false; }
        }

        private void ClosePopupMenu()
        {
            menuOpen = false;
            TrayPopupForm old = popupForm;
            popupForm = null;
            if (old != null && !old.IsDisposed)
            {
                try { old.Hide(); old.Dispose(); } catch { }
            }
        }

        private bool SafeIsAutoRun()
        {
            try { return IsAutoRun(); }
            catch { return false; }
        }

        // 双击直达 Windows 电源选项；先收起托盘悬浮菜单
        private void OnTrayDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ClosePopupMenu();
            OpenPowerOptions();
        }

        private static void OpenPowerOptions()
        {
            try { Process.Start("control.exe", "/name Microsoft.PowerOptions"); }
            catch { }
        }

        // 欢迎气球只弹一次：HKCU\Software\PowerHUB\WelcomeShown 存在即不再弹；删该值可恢复。
        // 旧版在 HKCU\Software\PowerPlanTray 下留有同名标记时视为已弹过，并补写到新键。
        private static bool ShouldShowWelcome()
        {
            try
            {
                using (RegistryKey legacy = Registry.CurrentUser.OpenSubKey(LegacyAppKeyPath, false))
                {
                    if (legacy != null && legacy.GetValue(WelcomeValueName) != null)
                    {
                        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppKeyPath))
                            if (key != null && key.GetValue(WelcomeValueName) == null) key.SetValue(WelcomeValueName, 1, RegistryValueKind.DWord);
                        return false;
                    }
                }
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppKeyPath))
                {
                    if (key == null || key.GetValue(WelcomeValueName) != null) return false;
                    key.SetValue(WelcomeValueName, 1, RegistryValueKind.DWord);
                    return true;
                }
            }
            catch { return false; }
        }

        // PowerSetActiveScheme 实测单次约 1~2 秒，必须离开 UI 线程，否则切换期间托盘与菜单整体冻结
        private void ActivatePlan(Guid guid)
        {
            if (System.Threading.Interlocked.CompareExchange(ref switching, 1, 0) != 0) return; // 前一次切换未完成，忽略连点
            try { tray.Text = UiText.T("电源计划：正在切换…", "Power plan: switching…"); } catch { }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Guid g = guid;
                uint err = PowerSetActiveScheme(IntPtr.Zero, ref g);
                try { ownerForm.BeginInvoke(new Action<uint>(FinishActivate), err); }
                catch { System.Threading.Interlocked.Exchange(ref switching, 0); } // 窗口已销毁（退出中）
            });
        }

        private void FinishActivate(uint err)
        {
            System.Threading.Interlocked.Exchange(ref switching, 0);
            if (err != 0)
            {
                tray.Text = ComposeTooltip(lastPlans); // 恢复被“正在切换…”占用的提示
                tray.BalloonTipTitle = UiText.T("切换失败", "Switch failed");
                tray.BalloonTipText = UiText.T("PowerSetActiveScheme 返回错误码 ", "PowerSetActiveScheme returned error ") + err;
                tray.ShowBalloonTip(2500);
                return;
            }
            List<PlanInfo> plans = RefreshPlans();
            if (popupForm != null && !popupForm.IsDisposed && popupForm.Visible)
                SyncPopup(plans, false);
        }

        // 数据或自启动状态没变时不重建控件；隐藏期间不刷新，下次打开按签名补刷
        private void SyncPopup(List<PlanInfo> plans, bool force)
        {
            if (popupForm == null || popupForm.IsDisposed) return;
            string sig = Signature(plans);
            bool autoRun = SafeIsAutoRun();
            if (force || sig != popupSignature || autoRun != popupAutoRun)
            {
                popupForm.RefreshData(plans, autoRun, batteryReadings);
                popupSignature = sig;
                popupAutoRun = autoRun;
            }
            else
                popupForm.SyncActivePlan(plans); // 计划集合没变：激活项有变就原地改磁贴与标题
        }

        private void ForceRefresh()
        {
            if (switching == 1) return; // 切换中电源 API 会阻塞，跳过手动刷新
            if (deviceManager != null) deviceManager.RequestRefresh();
            try
            {
                SyncPopup(RefreshPlans(), true);
            }
            catch (Exception ex)
            {
                tray.BalloonTipTitle = UiText.T("刷新失败", "Refresh failed");
                tray.BalloonTipText = ex.Message;
                tray.ShowBalloonTip(2000);
            }
        }

        // 面板打开期间照常轮询：在控制面板、用快捷键或别的工具切换了计划，几秒内就会同步到磁贴与标题。
        // 只有计划集合变了才重建控件，单纯换了激活项走原地刷新
        private void RefreshIfChanged()
        {
            try
            {
                if (switching == 1) return; // 切换中轮询会被电源 API 阻塞，跳过本轮
                List<PlanInfo> plans = RefreshPlans();
                if (menuOpen) SyncPopup(plans, false);
            }
            catch { }
        }

        // 电源计划枚举放在后台线程，定时刷新不会冻结托盘或打开中的面板。
        // 只把已完成的数据切回 UI 线程，避免工作线程碰 WinForms/托盘控件。
        private void RefreshIfChangedAsync()
        {
            if (switching == 1) return;
            if (System.Threading.Interlocked.CompareExchange(ref refreshInProgress, 1, 0) != 0) return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
#if POWERHUB_PREVIEW
                    if (previewPlans != null)
                    {
                        ownerForm.BeginInvoke(new Action(delegate
                        {
                            System.Threading.Interlocked.Exchange(ref refreshInProgress, 0);
                            RefreshIfChanged();
                        }));
                        return;
                    }
#endif
                    List<PlanInfo> plans = GetPlans();
                    try { ownerForm.BeginInvoke(new Action<List<PlanInfo>>(FinishAsyncRefresh), plans); }
                    catch { System.Threading.Interlocked.Exchange(ref refreshInProgress, 0); }
                }
                catch
                {
                    System.Threading.Interlocked.Exchange(ref refreshInProgress, 0);
                }
            });
        }

        private void FinishAsyncRefresh(List<PlanInfo> plans)
        {
            System.Threading.Interlocked.Exchange(ref refreshInProgress, 0);
            try
            {
                if (switching == 1) return;
                ReportPlanError();
                ApplyIconForActive(plans);
                string text = ComposeTooltip(plans);
                if (text != tray.Text) tray.Text = text;
                if (menuOpen) SyncPopup(plans, false);
            }
            catch { }
        }

        // 读取电源计划并同步托盘图标与提示，返回最新列表。
        // 图标按档位缓存、提示内容不变时不写，状态没变就不会去打扰托盘
        private List<PlanInfo> RefreshPlans()
        {
#if POWERHUB_PREVIEW
            // 预览用：模拟外部切换（只改内存里的预览计划，不碰系统的电源计划）
            if (previewPlans != null)
            {
                List<PlanInfo> preview = GetPlans();
                ApplyIconForActive(preview);
                string previewTip = ComposeTooltip(preview);
                if (previewTip != tray.Text) tray.Text = previewTip;
                return preview;
            }
#endif
            List<PlanInfo> plans = GetPlans();
            ReportPlanError();
            ApplyIconForActive(plans);
            string text = ComposeTooltip(plans);
            if (text != tray.Text) tray.Text = text;
            return plans;
        }

        // 电源 API 真正报错时给出一次适度提示（同一错误码只弹一次）
        private void ReportPlanError()
        {
            if (lastPlanError == 0 || lastPlanError == reportedPlanError) return;
            reportedPlanError = lastPlanError;
            try
            {
                tray.BalloonTipTitle = UiText.T("读取电源计划出错", "Couldn't read power plans");
                tray.BalloonTipText = UiText.T(
                    "PowerEnumerate 返回错误码 " + lastPlanError + "，计划列表可能不完整。",
                    "PowerEnumerate returned error " + lastPlanError + "; the plan list may be incomplete.");
                tray.ShowBalloonTip(3000);
            }
            catch { }
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            try { ownerForm.BeginInvoke(new Action(ApplyThemeChanges)); } catch { }
        }

        private void ApplyThemeChanges()
        {
            try
            {
                if (popupForm != null && !popupForm.IsDisposed)
                {
                    popupForm.BackColor = UiColors.Background;
                    SyncPopup(lastPlans, true);
                }
            }
            catch { }
        }

        private void CycleTheme()
        {
            string next = ThemeManager.Mode == "System" ? "Light" :
                          ThemeManager.Mode == "Light" ? "Dark" : "System";
            SetTheme(next);
        }

        private void SetTheme(string mode)
        {
            cfg.Theme = mode;
            SaveConfig();
            bool wasDark = ThemeManager.IsDark;
            ThemeManager.Apply(mode);
            // 明暗变化会经 Changed 排队一次面板重建；没变时（如“跟随系统”→“浅色”而系统正是浅色）不会触发，需手动刷新胶囊文字
            if (wasDark == ThemeManager.IsDark) ApplyThemeChanges();
            Logger.Info("主题已切换为 " + mode);
        }

        internal void SetLanguage(string language)
        {
            cfg.Language = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "zh";
            UiText.SetLanguage(cfg.Language);
            SaveConfig();
            tray.Text = ComposeTooltip(lastPlans);
        }

        private void SaveConfig()
        {
            try { cfg.Save(); }
            catch (Exception ex) { Logger.Error("配置保存失败：" + ex.Message); }
        }

        // 设置页改动后应用：监控运行中只更新参数并立刻补一轮轮询（不重启线程，避免卡住面板）；
        // 只有关闭监控、或监控尚未启动时才真正停止/启动
        private void ApplyDeviceSettings()
        {
            if (!cfg.DeviceBatteryEnabled)
            {
                try { if (deviceManager != null) deviceManager.Dispose(); } catch { }
                deviceManager = null;
                batteryReadings = new List<BatteryReading>();
                if (popupForm != null && !popupForm.IsDisposed && popupForm.Visible)
                    popupForm.UpdateDeviceReadings(batteryReadings);
                return;
            }
            if (deviceManager == null) StartDeviceMonitor();
            else deviceManager.Reconfigure(cfg.RefreshInterval, cfg.KeepLastReading, cfg.ShowDisconnected);
        }

        private void ExitApp()
        {
            try { ThemeManager.Changed -= OnThemeChanged; } catch { }
            try { if (deviceManager != null) deviceManager.Dispose(); } catch { }
            try { refreshTimer.Stop(); } catch { }
            try { ClosePopupMenu(); } catch { }
            try { tray.Visible = false; tray.Dispose(); } catch { }
            foreach (Icon icon in iconCache) if (icon != null) icon.Dispose();
            try { ownerForm.Close(); } catch { }
            Application.Exit();
        }

        // 面板是否需要重建，只看计划集合本身（增删、改名、排序）。激活项变化不算：那走 SyncActivePlan 原地改磁贴，
        // 面板开着时外部切换不会让整个面板重建闪一下
        private static string Signature(List<PlanInfo> plans)
        {
            var sb = new StringBuilder();
            foreach (PlanInfo p in plans)
                sb.Append(p.Guid.ToString("D")).Append('|').Append(p.Name).Append('\n');
            return sb.ToString();
        }

        // 托盘提示：电源计划 + 外设电量（NotifyIcon.Text 上限 63 字符，放不下就按顺序截断）
        private string ComposeTooltip(List<PlanInfo> plans)
        {
            PlanInfo active = null;
            foreach (PlanInfo p in plans) { if (p.IsActive) { active = p; break; } }
            StringBuilder sb = new StringBuilder(UiText.T("电源计划：", "Power plan: "));
            sb.Append(active != null ? active.Name : UiText.T("未知", "Unknown"));
            foreach (BatteryReading r in batteryReadings)
            {
                if (!r.BatteryPercent.HasValue) continue;
                string label = r.DeviceType == DeviceKind.Mouse ? UiText.T("鼠标", "Mouse") :
                               r.DeviceType == DeviceKind.Headset ? UiText.T("耳机", "Headset") :
                               r.DeviceType == DeviceKind.Keyboard ? UiText.T("键盘", "Keyboard") : UiText.T("外设", "Device");
                string status = r.Status == DeviceStatus.Charging ? UiText.T("充电", "charging") :
                                r.Status == DeviceStatus.Asleep ? UiText.T("休眠", "sleeping") :
                                r.Status == DeviceStatus.Full ? UiText.T("满电", "full") : "";
                string suffix = string.IsNullOrEmpty(status) ? "" : UiText.IsEnglish ? " (" + status + ")" : status;
                string piece = " · " + label + " " + r.BatteryPercent.Value + "%" + suffix;
                if (sb.Length + piece.Length > 63) break;
                sb.Append(piece);
            }
            string text = sb.ToString();
            return text.Length <= 63 ? text : text.Substring(0, 63);
        }

        // ---- 外设电量（迈从鼠标 / ATK 耳机） ----

        private void StartDeviceMonitor()
        {
            if (!cfg.DeviceBatteryEnabled) return;
            deviceManager = new DeviceManager(cfg.RefreshInterval, cfg.KeepLastReading, cfg.ShowDisconnected);
            deviceManager.LowBatteryAlert = cfg.LowBatteryAlert;
            deviceManager.LowBatteryThreshold = cfg.LowBatteryThreshold;
            deviceManager.Updated += delegate { PostBatteryUpdate(); };
            deviceManager.LowBatteryDetected += OnLowBatteryDetected;
            deviceManager.Start();
        }

        private void OnLowBatteryDetected(object sender, LowBatteryEventArgs e)
        {
            try { ownerForm.BeginInvoke(new Action(delegate { ShowLowBatteryBalloon(e.Reading); })); }
            catch { } // 退出过程中窗口已销毁
        }

        private void ShowLowBatteryBalloon(BatteryReading reading)
        {
            try
            {
                tray.BalloonTipIcon = ToolTipIcon.Warning;
                tray.BalloonTipTitle = UiText.T("外设电量偏低", "Low device battery");
                tray.BalloonTipText = UiText.T(
                    reading.DeviceName + " 仅剩 " + reading.BatteryPercent.Value + "%，请及时充电。",
                    reading.DeviceName + " is at " + reading.BatteryPercent.Value + "%. Please charge it.");
                tray.ShowBalloonTip(4000);
                Logger.Info("低电量提醒：" + reading.DeviceName + " " + reading.BatteryPercent.Value + "%");
            }
            catch { }
        }

        private void PostBatteryUpdate()
        {
            try { ownerForm.BeginInvoke(new Action(OnBatteriesUpdated)); }
            catch { } // 退出过程中窗口已销毁
        }

        private void OnBatteriesUpdated()
        {
            if (deviceManager == null) return;
            batteryReadings = deviceManager.Snapshot();
            try
            {
                string text = ComposeTooltip(lastPlans);
                if (text != tray.Text) tray.Text = text; // 切换过程中提示是“正在切换…”，电量更新不去覆盖它
            }
            catch { } // 退出过程中托盘可能已销毁
            if (popupForm != null && !popupForm.IsDisposed && popupForm.Visible)
                popupForm.UpdateDeviceReadings(batteryReadings);
        }

        // ---- 电源计划 API ----

        private List<PlanInfo> GetPlans()
        {
#if POWERHUB_PREVIEW
            if (previewPlans != null)
            {
                // 每次返回一份拷贝：调用方改 IsActive 不会影响预览脚本手里的“系统状态”
                var copy = new List<PlanInfo>();
                foreach (PlanInfo p in previewPlans) copy.Add(new PlanInfo { Guid = p.Guid, Name = p.Name, IsActive = p.IsActive });
                lastPlans = copy;
                return copy;
            }
#endif
            lastPlanError = 0;
            var plans = new List<PlanInfo>();
            for (uint index = 0; ; index++)
            {
                uint size = 16;
                byte[] buf = new byte[16];
                uint err = PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, AccessScheme, index, buf, ref size);
                if (err == ERROR_NO_MORE_ITEMS) break; // 正常枚举结束
                if (err != 0)
                {
                    // 真正的 API 错误：记录，不假装列表已完整
                    lastPlanError = err;
                    break;
                }
                if (size < 16) break; // 返回数据不足以容纳一个 GUID
                var guid = new Guid(buf);
                plans.Add(new PlanInfo { Guid = guid, Name = GetFriendlyName(guid) });
            }

            IntPtr activePtr;
            if (PowerGetActiveScheme(IntPtr.Zero, out activePtr) == 0 && activePtr != IntPtr.Zero)
            {
                try
                {
                    Guid active = (Guid)Marshal.PtrToStructure(activePtr, typeof(Guid));
                    foreach (PlanInfo p in plans) p.IsActive = (p.Guid == active);
                }
                finally { LocalFree(activePtr); } // 按 API 契约用 LocalFree 释放，异常路径同样安全
            }

            // 排序：性能从弱到强 —— 弱档 → 中间档 → 强档（关键词组可在 ini 里配置）；同级按名称
            plans.Sort((a, b) =>
            {
                int r = PlanRank(a.Name).CompareTo(PlanRank(b.Name));
                return r != 0 ? r : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            lastPlans = plans;
            return plans;
        }

        private int PlanRank(string name)
        {
            if (ContainsAny(name, cfg.StrongWords)) return 2;
            if (ContainsAny(name, cfg.MidWords)) return 1;
            if (ContainsAny(name, cfg.WeakWords)) return 0;
            return 1; // 未识别的计划按中间档处理
        }

        private static bool ContainsAny(string name, string[] words)
        {
            foreach (string w in words)
            {
                if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static string GetFriendlyName(Guid schemeGuid)
        {
            uint size = 0;
            Guid scheme = schemeGuid;
            uint err = PowerReadFriendlyName(IntPtr.Zero, ref scheme, IntPtr.Zero, IntPtr.Zero, null, ref size);
            if (err != 0 || size == 0) return schemeGuid.ToString("B").ToUpperInvariant();

            byte[] buf = new byte[size];
            Guid scheme2 = schemeGuid;
            err = PowerReadFriendlyName(IntPtr.Zero, ref scheme2, IntPtr.Zero, IntPtr.Zero, buf, ref size);
            if (err != 0 || size < 2) return schemeGuid.ToString("B").ToUpperInvariant();

            string name = Encoding.Unicode.GetString(buf).TrimEnd('\0');
            return string.IsNullOrEmpty(name) ? schemeGuid.ToString("B").ToUpperInvariant() : name;
        }

        // ---- 开机自启动（HKCU Run 键，不需要管理员权限） ----

        private bool IsAutoRun()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(RunValueName) != null;
                }
            }
            catch { return false; }
        }

        // 返回是否写入成功；失败由调用方提示，不影响程序继续运行
        private bool SetAutoRun(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (enable) key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(RunValueName, false);
                }
                cfg.StartWithWindows = enable;
                try { cfg.Save(); } catch { }
                return true;
            }
            catch { return false; }
        }

        // exe 被移动后自动修正自启动注册表里的路径；失败仅局部处理
        private void FixAutoRunPath()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    string value = key.GetValue(RunValueName) as string;
                    string expected = "\"" + Application.ExecutablePath + "\"";
                    if (value != null && value != expected) key.SetValue(RunValueName, expected);
                }
            }
            catch { }
        }

        // 旧版 Run 值只在新值写入成功后删除，保留回滚能力
        private void MigrateLegacyAutoRun()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    object legacy = key.GetValue(LegacyRunValueName);
                    if (legacy == null) return;
                    string expected = "\"" + Application.ExecutablePath + "\"";
                    object current = key.GetValue(RunValueName);
                    if (current == null || (current as string) != expected)
                    {
                        key.SetValue(RunValueName, legacy as string ?? expected);
                    }
                    current = key.GetValue(RunValueName);
                    if ((current as string) == expected) key.DeleteValue(LegacyRunValueName, false);
                }
            }
            catch { }
        }

        // ---- 图标：渐变圆角方块 + 白色电池（内含闪电），颜色随档位变化 ----

        // 档位语义：绿=弱档（电影/安静），蓝=中档（AI/日常），红=强档（游戏/高性能）
        // 同档位内切换、改名都复用缓存，不重新出图，托盘图标不会无谓闪烁
        private void ApplyIconForActive(List<PlanInfo> plans)
        {
            PlanInfo active = null;
            foreach (PlanInfo p in plans) { if (p.IsActive) { active = p; break; } }
            int rank = active != null ? PlanRank(active.Name) : 1;

            if (iconCache[rank] == null) iconCache[rank] = AppIcons.CreateTrayIcon(rank);
            if (!ReferenceEquals(tray.Icon, iconCache[rank])) tray.Icon = iconCache[rank];
        }

#if POWERHUB_PREVIEW
        // 预览模式：/preview <png> <theme> <mode>，mode 用 "+" 组合下列开关：
        //   settings      截设置页
        //   language:zh|en  预览时覆盖界面语言（不写入配置）
        //   demo[:N]      用演示设备数据渲染各种电量状态（不依赖真实硬件，也不启动设备监控）；":N" 限定设备数
        //   plans[:N]     用演示电源计划代替真实计划（默认 3 档），":N" 指定计划数；active:N 指定初始激活项（默认第 2 个）
        //   maxh:NNN      模拟较小的屏幕：面板高度上限 NNN（设计像素）
        //   anchor        把面板底边放到工作区底部上方，模拟任务栏在下方的常见布局，并把越界情况写进 <png>.txt
        //   monitor-off   截图时按“电量监控已关闭”渲染设置页（只改内存里的配置，不写 INI）
        //   alert-off     同上，按“低电量提醒已关闭”渲染
        //   scroll:V      截图前把主列表（设备优先）滚到 V 像素或 max；scrollp:V 滚电源模式列表
        //   wheel:N       向设备列表发 N 格真实的滚轮消息（负数向上）；wheelp:N 同理发给电源模式列表
        //   drag:WHICH:N  在设备列表（或 plans 里的 WHICH）的滑块上拖动 N 像素
        //   keys:a,b,c    依次走 ProcessCmdKey：pgdn / pgup / down / up
        //   activate:N    模拟外部把第 N 个计划设为激活，检查磁贴与标题是否原地更新
        //   esc           进程内直接调用面板的 Esc 键处理，结果写进 <png>.esc.txt（不向前台窗口发按键）
        //   anim          追加截电量条缓动的中间帧（需要真实设备）
        // 布局度量写进 <png>.layout.txt；交互类开关的结果写进 <png>.report.txt
        internal void PreviewToFile(string file, string mode)
        {
            string language = PreviewFlagValue(mode, "language");
            if (language != null)
            {
                cfg.Language = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "zh";
                UiText.SetLanguage(cfg.Language);
            }
            bool demo = HasPreviewFlag(mode, "demo");
            if (demo)
            {
                // 停掉真实轮询，免得真实读数冲掉演示数据；配置保持原样，设置页里各开关才是真实状态
                if (deviceManager != null)
                {
                    deviceManager.Dispose();
                    deviceManager = null;
                }
                batteryReadings = SampleReadings(PreviewDeviceCount(mode));
            }
            if (HasPreviewFlag(mode, "plans"))
            {
                int planCount = Math.Max(1, PreviewIntFlag(mode, "plans", 3));
                int active = PreviewIntFlag(mode, "active", planCount > 1 ? 1 : 0);
                if (active < 0) active = 0;
                if (active >= planCount) active = planCount - 1;
                previewPlans = SamplePlans(planCount, active);
                lastPlans = previewPlans;
            }
            int maxh = PreviewIntFlag(mode, "maxh", 0);
            if (maxh > 0) PreviewMaxPopupHeight = UiKit.S(maxh);
            if (HasPreviewFlag(mode, "monitor-off")) cfg.DeviceBatteryEnabled = false;
            if (HasPreviewFlag(mode, "alert-off")) cfg.LowBatteryAlert = false;
            if (!demo) System.Threading.Thread.Sleep(1800); // 等真实设备的第一轮轮询
            TogglePopupMenu();
            if (popupForm == null || popupForm.IsDisposed) Environment.Exit(1);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (HasPreviewFlag(mode, "anchor"))
                popupForm.Location = new Point(wa.Right - UiKit.S(240) - popupForm.Width, wa.Bottom - UiKit.S(32) - popupForm.Height);
            else
                popupForm.Location = new Point(wa.Left + 120, wa.Top + 120);
            PumpMessages(60); // 泵消息直到淡入动画结束，否则截到半透明画面
            if (HasPreviewFlag(mode, "settings"))
            {
                popupForm.BuildSettingsView();
                PumpMessages(20);
            }
            // 交互类开关在截图前执行，截图反映操作后的状态
            StringBuilder report = new StringBuilder();
            string value = PreviewFlagValue(mode, "scroll");
            if (value != null) report.AppendLine(popupForm.ExerciseScroll("devices", ParseScrollValue(value)));
            value = PreviewFlagValue(mode, "scrollp");
            if (value != null) report.AppendLine(popupForm.ExerciseScroll("plans", ParseScrollValue(value)));
            value = PreviewFlagValue(mode, "wheel");
            if (value != null) report.AppendLine(popupForm.ExerciseWheel("devices", int.Parse(value)));
            value = PreviewFlagValue(mode, "wheelp");
            if (value != null) report.AppendLine(popupForm.ExerciseWheel("plans", int.Parse(value)));
            value = PreviewFlagValue(mode, "drag");
            if (value != null)
            {
                int colon = value.IndexOf(':');
                string which = colon > 0 ? value.Substring(0, colon) : "devices";
                int travel = int.Parse(colon > 0 ? value.Substring(colon + 1) : value);
                report.AppendLine("drag " + which + ": " + popupForm.ExerciseDrag(which, travel));
            }
            value = PreviewFlagValue(mode, "keys");
            if (value != null) report.Append(popupForm.ExerciseKeys(value));
            value = PreviewFlagValue(mode, "activate");
            if (value != null) report.Append(popupForm.ExerciseActivate(int.Parse(value)));
            File.WriteAllText(file + ".layout.txt", popupForm.DescribeLayout());
            if (report.Length > 0) File.WriteAllText(file + ".report.txt", report.ToString());
            Capture(file, wa);
            if (HasPreviewFlag(mode, "esc")) File.WriteAllText(file + ".esc.txt", popupForm.ExerciseEscape());
            if (HasPreviewFlag(mode, "stepper")) File.WriteAllText(file + ".stepper.txt", popupForm.ExerciseStepper());
            if (HasPreviewFlag(mode, "anim") && deviceManager != null)
            {
                List<BatteryReading> changed = deviceManager.Snapshot();
                foreach (BatteryReading r in changed)
                {
                    if (r.BatteryPercent.HasValue) r.BatteryPercent = 85;
                }
                popupForm.UpdateDeviceReadings(changed);
                PumpMessages(5); // 截在缓动中途
                Capture(file.Replace(".png", "") + "_anim.png", wa);
                PumpMessages(40); // 等缓动结束
                Capture(file.Replace(".png", "") + "_anim_end.png", wa);
            }
            Environment.Exit(0);
        }

        // 预览用：把内存里的演示计划的激活项换成 index，再走一遍定时轮询的真实路径
        internal void PreviewActivatePlan(int index)
        {
            if (previewPlans == null) return;
            for (int i = 0; i < previewPlans.Count; i++) previewPlans[i].IsActive = (i == index);
            RefreshIfChanged();
        }

        // mode 形如 "demo:1+anchor+settings"；flag 可带 ":N" 后缀
        internal static bool HasPreviewFlag(string mode, string flag)
        {
            if (string.IsNullOrEmpty(mode)) return false;
            foreach (string token in mode.Split('+'))
            {
                string item = token.Trim();
                bool named = string.Equals(item, flag, StringComparison.OrdinalIgnoreCase);
                if (!named && item.Length > flag.Length + 1 && item[flag.Length] == ':')
                    named = string.Equals(item.Substring(0, flag.Length), flag, StringComparison.OrdinalIgnoreCase);
                if (named) return true;
            }
            return false;
        }

        // mode 中 flag:value 的 value（不区分大小写）；没有该开关返回 null
        private static string PreviewFlagValue(string mode, string flag)
        {
            if (string.IsNullOrEmpty(mode)) return null;
            foreach (string token in mode.Split('+'))
            {
                string item = token.Trim();
                if (item.Length > flag.Length + 1 && item[flag.Length] == ':' &&
                    string.Equals(item.Substring(0, flag.Length), flag, StringComparison.OrdinalIgnoreCase))
                    return item.Substring(flag.Length + 1);
            }
            return null;
        }

        private static int PreviewIntFlag(string mode, string flag, int fallback)
        {
            string value = PreviewFlagValue(mode, flag);
            int parsed;
            return value != null && int.TryParse(value, out parsed) ? parsed : fallback;
        }

        private static int ParseScrollValue(string value)
        {
            if (string.Equals(value, "max", StringComparison.OrdinalIgnoreCase)) return -1;
            int parsed;
            return int.TryParse(value, out parsed) ? parsed : 0;
        }

        private static int PreviewDeviceCount(string mode)
        {
            return Math.Max(1, PreviewIntFlag(mode, "demo", int.MaxValue));
        }

        // 演示用电源计划：按关键词分档（绿/蓝/红），超过 8 个时循环补名，用于多计划 / 单列布局与滚动
        private static List<PlanInfo> SamplePlans(int count, int activeIndex)
        {
            string[] names = { "电影模式", "AI模式", "游戏模式", "平衡", "节能", "办公", "高性能", "极致性能" };
            List<PlanInfo> list = new List<PlanInfo>();
            for (int i = 0; i < count; i++)
            {
                PlanInfo p = new PlanInfo();
                p.Guid = new Guid(0x1000 + i, 0, 0, new byte[8]);
                p.Name = names[i % names.Length] + (i >= names.Length ? " " + (i / names.Length + 1) : "");
                p.IsActive = i == activeIndex;
                list.Add(p);
            }
            return list;
        }

        // 演示用读数：覆盖 正常 / 充电 / 低电量 / 休眠保留读数 / 接收器拔出，以及同型号重名
        private static List<BatteryReading> SampleReadings(int count)
        {
            DateTime now = DateTime.Now;
            BatteryReading[] all =
            {
                Sample("mouse", "MCHOSE A7 Pro", DeviceKind.Mouse, 83, DeviceStatus.Active, ConnectionType.Wireless24GHz, true, now),
                Sample("headset", "ATK N9V2 ULTIMATE", DeviceKind.Headset, 42, DeviceStatus.Charging, ConnectionType.UsbCable, true, now),
                Sample("keyboard", "Keychron Q1 Pro", DeviceKind.Keyboard, 15, DeviceStatus.Active, ConnectionType.Bluetooth, true, now),
                Sample("pad", "Xbox Wireless Controller", DeviceKind.Controller, 60, DeviceStatus.Asleep, ConnectionType.Wireless24GHz, false, now.AddMinutes(-12)),
                Sample("dongle", "MCHOSE A7 Pro #2", DeviceKind.Mouse, 70, DeviceStatus.DongleMissing, ConnectionType.Wireless24GHz, false, now.AddHours(-3))
            };
            List<BatteryReading> list = new List<BatteryReading>();
            for (int i = 0; i < all.Length && i < Math.Max(1, count); i++) list.Add(all[i]);
            return list;
        }

        private static BatteryReading Sample(string id, string name, DeviceKind kind, int percent, DeviceStatus status,
            ConnectionType connection, bool fresh, DateTime updated)
        {
            BatteryReading r = new BatteryReading();
            r.DeviceId = "preview:" + id;
            r.DeviceName = name;
            r.DeviceType = kind;
            r.BatteryPercent = percent;
            r.Status = status;
            r.Connection = connection;
            r.IsFresh = fresh;
            r.LastUpdated = updated;
            return r;
        }

        private static void PumpMessages(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(16);
            }
        }

        // 只截面板与工作区相交的部分；超出工作区的尺寸写进 <png>.txt；
        // 贴底模式下据此度量“被屏幕底边裁掉多少”，不必截到桌面上的其它内容
        private void Capture(string file, Rectangle workArea)
        {
            Rectangle bounds = popupForm.Bounds;
            Rectangle visible = Rectangle.Intersect(bounds, workArea);
            using (StreamWriter writer = new StreamWriter(file + ".txt"))
            {
                writer.WriteLine("popup x=" + bounds.X + " y=" + bounds.Y + " w=" + bounds.Width + " h=" + bounds.Height);
                writer.WriteLine("workArea top=" + workArea.Top + " bottom=" + workArea.Bottom + " h=" + workArea.Height);
                writer.WriteLine("overflow top=" + Math.Max(0, workArea.Top - bounds.Top) +
                                 " right=" + Math.Max(0, bounds.Right - workArea.Right) +
                                 " bottom=" + Math.Max(0, bounds.Bottom - workArea.Bottom));
            }
            if (visible.Width <= 0 || visible.Height <= 0) return;
            using (Bitmap bmp = new Bitmap(visible.Width, visible.Height))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(visible.Left, visible.Top, 0, 0, bmp.Size);
                bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
        }
#endif

        // 只收消息、永不显示的窗体
        private sealed class OwnerForm : Form
        {
            private readonly Action onTaskbarCreated;
            private readonly uint taskbarCreatedMessage;

            public OwnerForm(Action onTaskbarCreated)
            {
                this.onTaskbarCreated = onTaskbarCreated;
                taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                Opacity = 0D;
            }

            protected override void WndProc(ref Message m)
            {
                if (taskbarCreatedMessage != 0 && (uint)m.Msg == taskbarCreatedMessage && onTaskbarCreated != null)
                    onTaskbarCreated();
                base.WndProc(ref m);
            }
        }
    }
}
