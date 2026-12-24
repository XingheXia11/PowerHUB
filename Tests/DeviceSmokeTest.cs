using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using PowerHUB.Core;
using PowerHUB.Devices;
using PowerHUB.Utils;

internal static class DeviceSmokeTest
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Logger.DebugEnabled = true;

        // VID/PID 粗筛解析（纯字符串逻辑，不依赖硬件）：解析错的后果是支持的设备被直接跳过，
        // 所以只认 USB HID 实例 ID 的严格形态，其它一律返回“解析不出”并交给打开后的完整判断
        if (Array.IndexOf(args, "--vidpid") >= 0)
        {
            int failed = 0;
            failed += VidPidCase(@"HID\VID_5253&PID_1020&MI_02&COL02\7&3795C50F&0&0001", true, 0x5253, 0x1020);
            failed += VidPidCase(@"HID\VID_373B&PID_12D6&MI_00\6&1A2B3C4D&0&0000", true, 0x373B, 0x12D6);
            failed += VidPidCase(@"hid\vid_046d&pid_c52b&mi_01\7&12345678&0&0000", true, 0x046D, 0xC52B); // 小写 + 十六进制字母
            failed += VidPidCase(@"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&00020A0C_PID&0267&Col01\8&2A3B4C5E&0&0000", false, 0, 0); // 蓝牙 HID：不下结论
            failed += VidPidCase(@"HID\VID_5253&PID_10&MI_00", false, 0, 0);       // PID 不足 4 位
            failed += VidPidCase(@"HID\XVID_5253&PID_1020", false, 0, 0);         // VID_ 不在字段开头
            failed += VidPidCase(@"HID\VID_5253PID_1020", false, 0, 0);           // 缺分隔符
            failed += VidPidCase(@"HID\VID_5253&PID_1020X&MI_00", false, 0, 0);   // PID 后面不是分隔符
            failed += VidPidCase("", false, 0, 0);
            Console.WriteLine("vid/pid parser: " + (failed == 0 ? "OK" : "FAILED (" + failed + ")"));
            return failed == 0 ? 0 : 6;
        }

        // 运行中修改设置：轮询线程不重启、立刻补一轮；Stop 在轮询进行中也只等很短时间就返回。
        // 用 60 秒的长间隔启动，这样随后的更新只可能来自 Reconfigure / RequestRefresh 触发
        if (Array.IndexOf(args, "--reconfigure") >= 0)
        {
            DeviceManager manager = new DeviceManager(60, true, true);
            bool reconfigured = false, gotFirst = false;
            int updatesBefore = 0, updatesAfter = 0;
            manager.Updated += delegate(object sender, EventArgs e)
            {
                if (reconfigured) updatesAfter++;
                else { updatesBefore++; gotFirst = true; }
            };
            manager.Start();
            for (int waited = 0; !gotFirst && waited < 8000; waited += 50) System.Threading.Thread.Sleep(50);

            reconfigured = true;
            manager.Reconfigure(60, true, true);
            for (int waited = 0; updatesAfter < 1 && waited < 8000; waited += 50) System.Threading.Thread.Sleep(50);

            // 再触发一轮，趁它还在查询设备时 Stop：原来这里会在调用线程上 Join 最多 5 秒
            manager.RequestRefresh();
            System.Threading.Thread.Sleep(30);
            Stopwatch stopwatch = Stopwatch.StartNew();
            manager.Stop();
            stopwatch.Stop();
            List<BatteryReading> snapshot = manager.Snapshot();
            manager.Dispose();
            manager.Dispose();

            Console.WriteLine("updates: first poll={0}, after reconfigure={1}; devices={2}; Stop() took {3} ms",
                updatesBefore, updatesAfter, snapshot.Count, stopwatch.ElapsedMilliseconds);
            bool ok = updatesBefore >= 1 && updatesAfter >= 1 && stopwatch.ElapsedMilliseconds < 1000;
            Console.WriteLine("reconfigure without restart: " + (ok ? "OK" : "FAILED"));
            return ok ? 0 : 7;
        }

        // 配置读写回环：验证设置页保存后能被重新加载（写完立刻还原现场）
        if (Array.IndexOf(args, "--config") >= 0)
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PowerHUB.ini");
            string backup = File.Exists(path) ? File.ReadAllText(path) : null;
            try
            {
                AppConfig cfg = AppConfig.Load();
                cfg.LowBatteryAlert = false;
                cfg.LowBatteryThreshold = 35;
                cfg.RefreshInterval = 25;
                cfg.Language = "en";
                cfg.Save();

                AppConfig reloaded = AppConfig.Load();
                bool ok = reloaded.LowBatteryAlert == false && reloaded.LowBatteryThreshold == 35 &&
                          reloaded.RefreshInterval == 25 && reloaded.Language == "en" &&
                          File.ReadAllText(path).IndexOf("StandardHidBattery", StringComparison.OrdinalIgnoreCase) < 0;
                Console.WriteLine("config round-trip: " + (ok ? "OK" : "FAILED"));
                Console.WriteLine("  alert={0} threshold={1} interval={2}",
                    reloaded.LowBatteryAlert, reloaded.LowBatteryThreshold, reloaded.RefreshInterval);

                // 坏配置不能崩：数字乱码必须回退默认值，布尔乱码沿用“非假即真”的既有语义
                File.WriteAllText(path, "[DeviceBattery]\r\nLowBatteryThreshold=abc\r\nLowBatteryAlert=\r\n");
                AppConfig broken = AppConfig.Load();
                bool safe = broken.LowBatteryThreshold == 20 && broken.LowBatteryAlert == true && broken.Language == "zh";
                Console.WriteLine("bad config fallback: " + (safe ? "OK" : "FAILED") +
                    " threshold=" + broken.LowBatteryThreshold + " alert=" + broken.LowBatteryAlert +
                    " language=" + broken.Language);
                return ok && safe ? 0 : 5;
            }
            finally
            {
                if (backup != null) File.WriteAllText(path, backup);
                else if (File.Exists(path)) File.Delete(path);
            }
        }
        if (Array.IndexOf(args, "--manager") >= 0)
        {
            DeviceManager manager = new DeviceManager(5, true, true);
            manager.Updated += delegate(object sender, EventArgs e)
            {
                List<BatteryReading> snapshot = manager.Snapshot();
                Console.WriteLine("[manager] devices=" + snapshot.Count);
                foreach (BatteryReading reading in snapshot)
                    Console.WriteLine("  {0} | {1} | {2} | {3}", reading.DeviceId, reading.DeviceName,
                        reading.Status, reading.BatteryPercent.HasValue ? reading.BatteryPercent.Value + "%" : "no-value");
            };
            bool checkLowBattery = Array.IndexOf(args, "--low-battery") >= 0;
            int alerts = 0;
            if (checkLowBattery)
            {
                manager.LowBatteryAlert = true;
                manager.LowBatteryThreshold = 50;
                manager.LowBatteryDetected += delegate(object sender, LowBatteryEventArgs e)
                {
                    alerts++;
                    Console.WriteLine("[alert] {0} {1}%", e.Reading.DeviceName, e.Reading.BatteryPercent);
                };
            }
            manager.Start();
            System.Threading.Thread.Sleep(checkLowBattery ? 13000 : 3500); // 低电量去重要跨两轮以上轮询
            manager.Stop();
            if (checkLowBattery)
            {
                Console.WriteLine("alerts=" + alerts);
                return alerts == 1 ? 0 : 4;
            }
            return 0;
        }
        List<HidCollectionInfo> collections = HidEnumerator.EnumeratePresent();
        Console.WriteLine("HID collections: " + collections.Count);
        int matched = 0;
        int valid = 0;
        List<IBatteryProvider> providers = new List<IBatteryProvider>();
        providers.Add(new MchoseBatteryProvider());
        providers.Add(new AtkBatteryProvider());
        foreach (HidCollectionInfo collection in collections)
        {
            foreach (IBatteryProvider provider in providers)
            {
                if (!provider.CanHandle(collection)) continue;
                matched++;
                BatteryReading reading = provider.Query(collection);
                Console.WriteLine("{0} | {1} | {2} | {3} | {4}", provider.Name,
                    reading.DeviceName, reading.Status,
                    reading.BatteryPercent.HasValue ? reading.BatteryPercent.Value + "%" : "no-value",
                    reading.ErrorMessage);
                if (reading.IsFresh && reading.IsValid) valid++;
            }
        }
        Console.WriteLine("matched={0}, valid={1}", matched, valid);
        bool requireMchose = Array.IndexOf(args, "--require-mchose") >= 0;
        bool requireAtk = Array.IndexOf(args, "--require-atk") >= 0;
        if (requireMchose && !HasProviderResult(collections, providers, "MCHOSE")) return 2;
        if (requireAtk && !HasProviderResult(collections, providers, "ATK")) return 3;
        return matched > 0 && valid > 0 ? 0 : 1;
    }

    private static int VidPidCase(string instanceId, bool expectMatch, ushort expectVid, ushort expectPid)
    {
        ushort vid, pid;
        bool match = HidEnumerator.TryReadVidPid(instanceId, out vid, out pid);
        bool ok = match == expectMatch && (!match || (vid == expectVid && pid == expectPid));
        Console.WriteLine("  " + (ok ? "ok  " : "FAIL") + "  " + instanceId);
        return ok ? 0 : 1;
    }

    private static bool HasProviderResult(List<HidCollectionInfo> collections, List<IBatteryProvider> providers, string providerName)
    {
        foreach (HidCollectionInfo collection in collections)
        {
            foreach (IBatteryProvider provider in providers)
            {
                if (provider.Name != providerName || !provider.CanHandle(collection)) continue;
                BatteryReading reading = provider.Query(collection);
                if (reading.IsFresh && reading.IsValid) return true;
            }
        }
        return false;
    }
}
