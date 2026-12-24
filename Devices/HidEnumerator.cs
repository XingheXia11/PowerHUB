using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using PowerHUB.Core;

namespace PowerHUB.Devices
{
    internal static class HidEnumerator
    {
        // 完整枚举：打开全部集合并读取基本 HID 信息
        public static List<HidCollectionInfo> EnumeratePresent()
        {
            return EnumeratePresent(null);
        }

        // interest：打开句柄之前按实例 ID 里的 VID/PID 粗筛，返回 false 的集合直接跳过——
        // 每轮轮询因此只需打开命中 Provider 的几个集合，而不是系统里全部 HID 接口。
        public static List<HidCollectionInfo> EnumeratePresent(Func<ushort, ushort, bool> interest)
        {
            List<HidCollectionInfo> result = new List<HidCollectionInfo>();
            Guid g = NativeHid.GUID_DEVINTERFACE_HID;
            IntPtr set = NativeHid.SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero,
                NativeHid.DIGCF_PRESENT | NativeHid.DIGCF_DEVICEINTERFACE);
            if (set == NativeHid.INVALID_HANDLE_VALUE) return result;

            try
            {
                NativeHid.SP_DEVICE_INTERFACE_DATA did = new NativeHid.SP_DEVICE_INTERFACE_DATA();
                did.cbSize = Marshal.SizeOf(typeof(NativeHid.SP_DEVICE_INTERFACE_DATA));
                NativeHid.SP_DEVINFO_DATA devInfo = new NativeHid.SP_DEVINFO_DATA();
                devInfo.cbSize = Marshal.SizeOf(typeof(NativeHid.SP_DEVINFO_DATA));

                for (uint index = 0; ; index++)
                {
                    if (!NativeHid.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, index, ref did))
                    {
                        if (Marshal.GetLastWin32Error() == NativeHid.ERROR_NO_MORE_ITEMS) break;
                        break;
                    }

                    int required;
                    NativeHid.SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out required, ref devInfo);
                    if (required <= 0) continue;
                    IntPtr detailBuffer = Marshal.AllocHGlobal(required);
                    try
                    {
                        Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!NativeHid.SetupDiGetDeviceInterfaceDetail(set, ref did, detailBuffer, required, out required, ref devInfo)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(detailBuffer.ToInt64() + 4));
                        StringBuilder instance = new StringBuilder(1024);
                        NativeHid.SetupDiGetDeviceInstanceId(set, ref devInfo, instance, instance.Capacity);
                        string instanceId = instance.ToString();

                        ushort vendorId, productId;
                        // 实例 ID 解析不出 VID/PID（如蓝牙 HID）时不跳过，交给打开后的完整判断
                        if (interest != null && TryReadVidPid(instanceId, out vendorId, out productId) &&
                            !interest(vendorId, productId)) continue;

                        HidCollectionInfo info = ReadCollection(path, instanceId);
                        if (info != null) result.Add(info);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuffer);
                    }
                }
            }
            finally
            {
                NativeHid.SetupDiDestroyDeviceInfoList(set);
            }
            return result;
        }

        private static HidCollectionInfo ReadCollection(string path, string instanceId)
        {
            HidDevice device = HidDevice.Open(path, 0, false);
            if (device == null || device.IsInvalid)
            {
                if (device != null) device.Dispose();
                return null;
            }
            try
            {
                NativeHid.HIDD_ATTRIBUTES attrs = new NativeHid.HIDD_ATTRIBUTES();
                attrs.Size = Marshal.SizeOf(typeof(NativeHid.HIDD_ATTRIBUTES));
                if (!NativeHid.HidD_GetAttributes(device.Handle, ref attrs)) return null;

                IntPtr preparsed;
                if (!NativeHid.HidD_GetPreparsedData(device.Handle, out preparsed)) return null;
                NativeHid.HIDP_CAPS caps;
                try
                {
                    caps = new NativeHid.HIDP_CAPS();
                    caps.Reserved = new ushort[17];
                    if (NativeHid.HidP_GetCaps(preparsed, ref caps) != NativeHid.HIDP_STATUS_SUCCESS) return null;
                }
                finally
                {
                    NativeHid.HidD_FreePreparsedData(preparsed);
                }

                StringBuilder product = new StringBuilder(256);
                NativeHid.HidD_GetProductString(device.Handle, product, product.Capacity);

                HidCollectionInfo info = new HidCollectionInfo();
                info.Path = path;
                info.InstanceId = instanceId;
                info.VendorId = attrs.VendorID;
                info.ProductId = attrs.ProductID;
                info.Version = attrs.VersionNumber;
                info.UsagePage = caps.UsagePage;
                info.Usage = caps.Usage;
                info.InputReportLength = caps.InputReportByteLength;
                info.OutputReportLength = caps.OutputReportByteLength;
                info.FeatureReportLength = caps.FeatureReportByteLength;
                info.ProductName = CleanProductName(product.ToString());
                info.InterfaceNumber = ReadInterfaceNumber(path);
                return info;
            }
            finally
            {
                device.Dispose();
            }
        }

        private static string CleanProductName(string name)
        {
            if (name == null) return "";
            string value = name.Trim();
            string[] suffixes = { " dongle", " Dongle", "接收器", " 接收器" };
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (string suffix in suffixes)
                {
                    if (value.Length > suffix.Length && value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        value = value.Substring(0, value.Length - suffix.Length).TrimEnd();
                        changed = true;
                    }
                }
            }
            return value;
        }

        // USB HID 的实例 ID 形如 HID\VID_5253&PID_1020&MI_04\7&...，VID/PID 均为 4 位十六进制。
        // 只有严格符合这个形态才算解析成功，避免把序列号等字段里的巧合当成 VID。
        internal static bool TryReadVidPid(string instanceId, out ushort vendorId, out ushort productId)
        {
            vendorId = 0;
            productId = 0;
            if (string.IsNullOrEmpty(instanceId)) return false;
            int vidAt = instanceId.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
            if (vidAt < 0) return false;
            // 必须是某个字段的开头（前面是分隔符），而不是别的字段中间的巧合
            if (vidAt > 0 && instanceId[vidAt - 1] != '\\' && instanceId[vidAt - 1] != '&') return false;

            int vidDigits = vidAt + 4;
            int pidDigits = vidDigits + 9; // 跳过 4 位 VID 与 5 个字符的 "&PID_"
            if (pidDigits + 4 > instanceId.Length) return false;
            if (string.Compare(instanceId, vidDigits + 4, "&PID_", 0, 4, StringComparison.OrdinalIgnoreCase) != 0) return false;
            int pidEnd = pidDigits + 4;
            if (pidEnd < instanceId.Length && instanceId[pidEnd] != '\\' && instanceId[pidEnd] != '&') return false;

            return ushort.TryParse(instanceId.Substring(vidDigits, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out vendorId) &&
                   ushort.TryParse(instanceId.Substring(pidDigits, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out productId);
        }

        // 接口号在路径里是十六进制（&mi_04、&mi_0a…），原样返回这串十六进制数字
        private static string ReadInterfaceNumber(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string lower = path.ToLowerInvariant();
            int marker = lower.IndexOf("&mi_", StringComparison.Ordinal);
            if (marker < 0) return "";
            int start = marker + 4;
            int end = start;
            while (end < lower.Length && IsHexDigit(lower[end])) end++;
            return end > start ? lower.Substring(start, end - start) : "";
        }

        private static bool IsHexDigit(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }
    }
}
