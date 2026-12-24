using PowerHUB.Core;

namespace PowerHUB.Devices
{
    internal interface IBatteryProvider
    {
        string Name { get; }

        // 打开设备之前的粗筛：只凭实例 ID 里的 VID/PID 判断该集合是否可能归本 Provider 处理。
        // 返回 false 的集合不会被打开；拿不准就返回 true，交给 CanHandle 做完整判断。
        bool MayHandle(ushort vendorId, ushort productId);

        bool CanHandle(HidCollectionInfo collection);
        BatteryReading Query(HidCollectionInfo collection);
    }
}
