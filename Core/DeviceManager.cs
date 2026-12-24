using System;
using System.Collections.Generic;
using System.Threading;
using PowerHUB.Core;
using PowerHUB.Devices;
using PowerHUB.Utils;

namespace PowerHUB.Core
{
    public sealed class DeviceManager : IDisposable
    {
        private const int StopJoinMs = 200; // 等轮询线程收尾的上限；超时就放手，它是后台线程，随进程一起退出

        private readonly object sync = new object();
        private readonly object lifecycle = new object();
        // providers 整体替换引用，轮询线程不会读到改了一半的列表
        private volatile List<IBatteryProvider> providers;
        private readonly Dictionary<string, BatteryReading> lastKnown = new Dictionary<string, BatteryReading>();
        private readonly Dictionary<string, bool> lowNotified = new Dictionary<string, bool>();
        private volatile int intervalMs;
        private volatile bool keepLastReading;
        private volatile bool showDisconnected;
        private volatile bool lowBatteryAlert;
        private volatile int lowBatteryThreshold = 20;
        // AutoResetEvent：等待与复位是原子操作，轮询刚结束、尚未再次等待时到达的唤醒请求不会丢
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private Thread worker;
        private volatile bool stopping;
        private bool disposed;
        private List<BatteryReading> snapshot = new List<BatteryReading>();

        public DeviceManager(int refreshSeconds, bool keepLastReading, bool showDisconnected)
        {
            intervalMs = Math.Max(5, refreshSeconds) * 1000;
            this.keepLastReading = keepLastReading;
            this.showDisconnected = showDisconnected;
            providers = BuildProviders();
        }

        public event EventHandler Updated;
        public event EventHandler<LowBatteryEventArgs> LowBatteryDetected;

        public bool LowBatteryAlert
        {
            get { return lowBatteryAlert; }
            set { lowBatteryAlert = value; }
        }

        public int LowBatteryThreshold
        {
            get { return lowBatteryThreshold; }
            set { lowBatteryThreshold = Math.Max(5, Math.Min(50, value)); }
        }

        public List<BatteryReading> Snapshot()
        {
            lock (sync)
            {
                List<BatteryReading> copy = new List<BatteryReading>(snapshot.Count);
                foreach (BatteryReading reading in snapshot) copy.Add(reading.Copy());
                return copy;
            }
        }

        public void Start()
        {
            lock (lifecycle)
            {
                if (disposed) throw new ObjectDisposedException("DeviceManager");
                if (worker != null) return;
                stopping = false;
                worker = new Thread(Loop);
                worker.IsBackground = true;
                worker.Name = "PowerHUB.DeviceManager";
                worker.Start();
            }
            Logger.Info("设备监控已启动，轮询间隔 " + intervalMs + " ms");
        }

        // 运行中修改设置：只换参数并立刻补一轮轮询。不重启线程——重启要在调用方（UI）线程上 Join，
        // 而轮询线程正卡在设备查询里时 Join 会让面板冻结；顺带保留了上次读数等状态。
        public void Reconfigure(int refreshSeconds, bool keepLastReading, bool showDisconnected)
        {
            intervalMs = Math.Max(5, refreshSeconds) * 1000;
            this.keepLastReading = keepLastReading;
            this.showDisconnected = showDisconnected;
            wake.Set();
        }

        public void RequestRefresh()
        {
            wake.Set();
        }

        public void Stop()
        {
            Thread thread;
            lock (lifecycle)
            {
                stopping = true;
                thread = worker;
                if (thread == null) return;
                wake.Set();
            }
            if (thread != null && thread != Thread.CurrentThread)
            {
                try { thread.Join(StopJoinMs); } catch { }
            }
            Logger.Info("设备监控已停止");
        }

        public void Dispose()
        {
            Thread thread;
            lock (lifecycle)
            {
                if (disposed) return;
                disposed = true;
                stopping = true;
                thread = worker;
                if (thread == null)
                {
                    wake.Dispose();
                    return;
                }
                wake.Set();
            }
            if (thread != Thread.CurrentThread) thread.Join(StopJoinMs);
        }

        private static List<IBatteryProvider> BuildProviders()
        {
            List<IBatteryProvider> list = new List<IBatteryProvider>();
            list.Add(new MchoseBatteryProvider());
            list.Add(new AtkBatteryProvider());
            return list;
        }

        private static bool MayHandle(List<IBatteryProvider> list, ushort vendorId, ushort productId)
        {
            foreach (IBatteryProvider provider in list)
                if (provider.MayHandle(vendorId, productId)) return true;
            return false;
        }

        private void Loop()
        {
            try
            {
                while (!stopping)
                {
                    try
                    {
                        PollOnce();
                    }
                    catch (Exception ex)
                    {
                        Logger.Error("设备轮询异常：" + ex.GetType().Name + " " + ex.Message);
                    }
                    if (stopping) break;
                    RaiseUpdated();
                    wake.WaitOne(intervalMs);
                }
            }
            finally
            {
                lock (lifecycle)
                {
                    if (worker == Thread.CurrentThread) worker = null;
                    if (disposed) wake.Dispose();
                }
            }
        }

        private void PollOnce()
        {
            List<IBatteryProvider> providerList = providers;
            List<HidCollectionInfo> collections = HidEnumerator.EnumeratePresent(
                delegate(ushort vendorId, ushort productId) { return MayHandle(providerList, vendorId, productId); });
            Dictionary<string, BatteryReading> fresh = new Dictionary<string, BatteryReading>();
            Dictionary<string, BatteryReading> statusUpdates = new Dictionary<string, BatteryReading>();
            HashSet<string> seen = new HashSet<string>();
            List<BatteryReading> alerts = new List<BatteryReading>();

            foreach (HidCollectionInfo collection in collections)
            {
                IBatteryProvider provider = FindProvider(providerList, collection);
                if (provider == null) continue;
                BatteryReading reading;
                try
                {
                    reading = provider.Query(collection);
                }
                catch (Exception ex)
                {
                    Logger.Error(provider.Name + " 查询异常：" + ex.GetType().Name + " " + ex.Message);
                    continue;
                }
                seen.Add(reading.DeviceId);
                statusUpdates[reading.DeviceId] = reading;
                Logger.Debug(provider.Name + " 查询 " + collection.ProductName + " -> " + reading.Status +
                    (reading.BatteryPercent.HasValue ? " " + reading.BatteryPercent.Value + "%" : ""));
                if (reading.IsFresh && reading.IsValid)
                {
                    reading.LastUpdated = DateTime.Now;
                    fresh[reading.DeviceId] = reading;
                }
            }

            lock (sync)
            {
                foreach (KeyValuePair<string, BatteryReading> pair in fresh)
                {
                    lastKnown[pair.Key] = pair.Value;
                }

                if (lowBatteryAlert)
                {
                    foreach (KeyValuePair<string, BatteryReading> pair in fresh)
                    {
                        BatteryReading reading = pair.Value;
                        bool low = reading.Status == DeviceStatus.Active && reading.BatteryPercent.HasValue &&
                                   reading.BatteryPercent.Value <= lowBatteryThreshold;
                        bool notified = lowNotified.ContainsKey(pair.Key);
                        if (low && !notified)
                        {
                            lowNotified[pair.Key] = true;
                            alerts.Add(reading.Copy());
                        }
                        else if (!low && notified)
                        {
                            lowNotified.Remove(pair.Key); // 充电或回升后复位，下次再低电量会重新提醒
                        }
                    }
                    List<string> stale = new List<string>();
                    foreach (string id in lowNotified.Keys)
                    {
                        if (!seen.Contains(id)) stale.Add(id);
                    }
                    foreach (string id in stale) lowNotified.Remove(id);
                }

                List<string> remove = new List<string>();
                List<BatteryReading> current = new List<BatteryReading>();
                foreach (KeyValuePair<string, BatteryReading> pair in lastKnown)
                {
                    string id = pair.Key;
                    BatteryReading reading = pair.Value.Copy();
                    if (!seen.Contains(id))
                    {
                        if (!showDisconnected) { remove.Add(id); continue; }
                        reading.Status = DeviceStatus.DongleMissing;
                        reading.IsFresh = false;
                    }
                    else if (!fresh.ContainsKey(id))
                    {
                        reading.IsFresh = false;
                        BatteryReading update;
                        if (statusUpdates.TryGetValue(id, out update))
                        {
                            reading.Status = update.Status;
                            reading.ErrorMessage = update.ErrorMessage;
                            if (update.Connection != ConnectionType.Unknown) reading.Connection = update.Connection;
                        }
                    }
                    if (!keepLastReading) reading.BatteryPercent = null;
                    current.Add(reading);
                }
                foreach (string id in remove) lastKnown.Remove(id);

                ApplyDuplicateNames(current);
                current.Sort(delegate(BatteryReading a, BatteryReading b)
                {
                    return Rank(a.DeviceType).CompareTo(Rank(b.DeviceType));
                });
                snapshot = current;
            }

            foreach (BatteryReading alert in alerts)
            {
                EventHandler<LowBatteryEventArgs> handler = LowBatteryDetected;
                if (handler == null) break;
                try { handler(this, new LowBatteryEventArgs(alert)); }
                catch (Exception ex) { Logger.Error("低电量提醒异常：" + ex.Message); }
            }
        }

        private static IBatteryProvider FindProvider(List<IBatteryProvider> list, HidCollectionInfo collection)
        {
            foreach (IBatteryProvider provider in list)
            {
                if (provider.CanHandle(collection)) return provider;
            }
            return null;
        }

        private static int Rank(DeviceKind kind)
        {
            if (kind == DeviceKind.Mouse) return 0;
            if (kind == DeviceKind.Headset) return 1;
            if (kind == DeviceKind.Keyboard) return 2;
            if (kind == DeviceKind.Controller) return 3;
            return 4;
        }

        private static void ApplyDuplicateNames(List<BatteryReading> readings)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (BatteryReading reading in readings)
            {
                int count;
                counts.TryGetValue(reading.DeviceName, out count);
                count++;
                counts[reading.DeviceName] = count;
                if (count > 1) reading.DeviceName = reading.DeviceName + " #" + count;
            }
        }

        private void RaiseUpdated()
        {
            EventHandler handler = Updated;
            if (handler == null) return;
            try { handler(this, EventArgs.Empty); }
            catch (Exception ex) { Logger.Error("设备更新事件异常：" + ex.Message); }
        }
    }
}
