<div align="center">

<img src="assets/Icons/powerhub-preview.png" width="120" alt="PowerHUB"/>

# PowerHUB

**Windows 托盘电源计划与外设电量工具**

切换 Windows 电源计划，并查看受支持的无线外设电量。

[![Latest Release](https://img.shields.io/github/v/release/XingheXia11/PowerHUB?label=latest%20release)](https://github.com/XingheXia11/PowerHUB/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/XingheXia11/PowerHUB/total)](https://github.com/XingheXia11/PowerHUB/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

[**下载最新版 PowerHUB.exe**](https://github.com/XingheXia11/PowerHUB/releases/latest/download/PowerHUB.exe)
· [所有版本](https://github.com/XingheXia11/PowerHUB/releases)

<img src="assets/screenshots/powerhub-overview.png" width="360" alt="PowerHUB 控制面板"/>

</div>

---

## ✨ 特性

- **电源计划**：托盘面板快速切换计划；外部重命名、切换或增删后自动同步，支持自定义计划分类关键词。
- **设备电量**：轮询受支持的 2.4 GHz 接收器，显示电量、充电和连接状态；休眠或暂时无法读取时保留最后有效读数。
- **快速控制面板**：设备状态、低电量提醒、主题、语言和开机自启动均可在面板内管理。
- **自适应界面**：天蓝主色与多色状态设计，支持浅色、深色和跟随系统；适配 DPI 与屏幕工作区。
- **便携运行**：单个 Windows 可执行文件，无第三方 UI 框架或后台服务；使用 Windows 自带 .NET Framework。

## 🚀 快速开始

1. 从 [GitHub Releases](https://github.com/XingheXia11/PowerHUB/releases/latest) 下载 `PowerHUB.exe`。
2. 运行程序。首次启动会在 exe 同目录生成 `PowerHUB.ini`；如检测到旧版 `PowerPlanTray.ini`，会迁移配置并保留旧文件。
3. 程序启动后常驻系统托盘：右键图标打开面板，双击图标打开 Windows 电源选项。

> Windows 11 可能会将新图标收在任务栏右下角的 `^` 溢出区。首次运行时请确认程序文件夹可写，以便保存配置。

### 自行编译

克隆仓库后在 Windows 上运行 `build.bat`，使用系统自带的 .NET Framework 编译器生成 `PowerHUB.exe`，无需安装 SDK。`build.cmd` 是兼容入口。

## 🔋 支持的设备

目前支持以下接收器协议；不匹配的设备不会被查询：

| 品牌 / 设备 | 连接方式 | 说明 |
| --- | --- | --- |
| MCHOSE 鼠标（已验证 A7 Pro） | 2.4 GHz 接收器 | 其他型号需暴露兼容的 HID 集合和电量报告 |
| ATK N9 V2 系列耳机 | 2.4 GHz 接收器 | 支持产品 ID `1262`、`12D4`、`12D6` |

设备支持依赖接收器协议；蓝牙 BLE 电量和其他品牌接收器目前不支持。设备休眠、关机、断开或接收器拔出时，界面会显示对应状态并按设置保留上次读数。

## ⚡ 可选：配置示例电源计划

仓库提供 `setup_plans.bat` / `setup_plans.ps1`，可创建或更新「电影模式」「AI模式」「游戏模式」三个计划。**运行前请先查看脚本内容**：它会调整 Windows 电源计划参数。脚本仅修改交流电（AC）设置，保留直流电（DC）值，不会主动切换当前活动计划。

这些参数是特定设备上的评估起点，并非所有电脑的通用最佳值。处理器、BIOS、散热和 Windows 配置都会影响结果；运行后请自行检查计划设置和设备表现。

```powershell
powershell -ExecutionPolicy Bypass -File .\setup_plans.ps1
```

## 🔧 配置文件

exe 同目录的 `PowerHUB.ini`（首次运行会从旧版 `PowerPlanTray.ini` 迁移）：

```ini
[General]
StartWithWindows=1
Theme=System
Language=zh
DebugLog=0

[Power]
RefreshIntervalMs=3000
WeakWords=Movie,电影,办公,节能,省电,低热,低耗,低功耗
MidWords=AI,平衡
StrongWords=Game,游戏,卓越,高性能,极致

[DeviceBattery]
Enabled=1
RefreshInterval=20
ShowDisconnected=1
KeepLastReading=1
LowBatteryAlert=1
LowBatteryThreshold=20

[UI]
ShowDeviceBattery=1
ShowPowerPlan=1
```

计划名称命中哪组关键词，就归入对应档位（决定菜单顺序与图标颜色）；默认关键词包含 `Movie`、`AI`、`Game` 及常见中文计划名称。`Theme=System/Light/Dark` 控制主题，`Language=zh/en` 控制语言。设置页中的选项会自动写入此文件；`LowBatteryAlert` 与 `LowBatteryThreshold`（5~50）控制低电量提醒和状态色。需要诊断时可将 `DebugLog` 设为 `1`，日志保存在 `%LocalAppData%\PowerHUB\PowerHUB.log`。

## 🧩 设备读取细节

只有协议匹配的 HID 集合会交给对应的 Provider 查询；读取失败不会覆盖最后一次有效电量。轮询默认每 20 秒一次，可在设置页调整。

<details>
<summary>支持协议与状态处理</summary>

所有读取都由 `IBatteryProvider` 处理，不需要启动厂商软件：

| 设备 | 识别方式 | 协议 |
| --- | --- | --- |
| MCHOSE 鼠标 | 接收器 VID `5253`（已验证 A7 Pro） | 厂商集合 `FF01:0001`，feature report `0x12` / `0x11` |
| ATK N9 V2 系列耳机 | VID/PID `373B:1262`、`373B:12D4`、`373B:12D6` | 厂商集合 `FF90:0001`，通过报告读取电量与充电状态 |

- 默认后台轮询不阻塞界面；休眠、关机、断开或接收器拔出会显示对应状态，并可保留最后一次有效读数。
- 不支持 BLE 电量读取，也不会查询未匹配上述协议的接收器。

</details>

## ❓ 常见问题

<details>
<summary><b>托盘里找不到图标？</b></summary>
Win11 默认把新图标收进任务栏右下角的 ^ 溢出区。想常驻显示：任务栏设置 → 其他系统托盘图标 → PowerHUB → 开。
</details>

<details>
<summary><b>切换了计划但感觉没效果？</b></summary>
工具只负责"激活"计划，计划参数本身需要配置过才有意义——运行 <code>setup_plans.ps1</code> 一键配置，或在控制面板手动调整。
</details>

<details>
<summary><b>外设电量不显示或显示“已休眠”？</b></summary>
只有接收器插着、设备配对且开机时才能读到实时值；设备休眠/关机时沿用上次读数并标注「已休眠」。开机后从未读到过的设备不会显示，唤醒设备后一个轮询周期（默认 20 秒）内出现。若型号不在上面的支持列表，需要在 <code>Devices/</code> 里新增一个 Provider 并实现对应协议。
</details>

<details>
<summary><b>笔记本玩游戏帧数不稳？</b></summary>
插电 + 厂商控制中心风扇拉满 + Windows 设置 → 屏幕 → 显示卡 里把游戏指定为"高性能 GPU"（双显卡机型默认可能走核显）。
</details>

## 📦 目录结构

```
PowerHUB/                     （仓库与本地目录同名）
├── PowerHUB.cs                主程序入口与托盘逻辑：电源计划切换、自启动、配置、预览入口
├── Core/
│   ├── AppModels.cs           电源计划 / 设备 / 电量数据模型
│   ├── AppConfig.cs           新版 INI + 旧版兼容迁移
│   ├── DeviceManager.cs       后台轮询、状态合并、重名处理
│   └── Migration.cs           旧版进程 / 自启动迁移
├── Devices/
│   ├── NativeHid.cs           Win32 HID / SetupAPI P/Invoke
│   ├── HidDevice.cs           SafeHandle + Overlapped 读写
│   ├── HidEnumerator.cs       HID 集合枚举与身份识别
│   ├── BatteryProvider.cs     Provider 接口
│   ├── MchoseBatteryProvider.cs
│   └── AtkBatteryProvider.cs
├── UI/
│   ├── ThemeManager.cs        深浅色主题与调色板
│   ├── UiKit.cs               DPI 度量、字体、调色与通用绘制（卡片 / 开关 / 排版）
│   ├── IconPainter.cs         统一线性图标：24 网格、圆头描边（设备 / 状态 / 设置 / 底栏）
│   ├── AppIcons.cs            应用与托盘图标绘制、/export-icons 导出
│   ├── TrayPopupForm.cs       悬浮面板：主界面 / 设置页布局与交互
│   └── PopupControls.cs       自绘控件：模式磁贴、设备卡片、设置行、滚动视口等
├── Utils/                     Logger / IniHelper
├── Tests/                     设备冒烟测试、UI 预览与图标生成脚本
├── build.bat                  一键编译（输出 PowerHUB.exe）
├── assets/Icons/powerhub.ico  PowerHUB 图标
└── setup_plans.ps1            可选：一键创建三档电源计划
```

## 🔁 迁移与回滚

- 首次运行 `PowerHUB.exe` 会迁移旧版 `PowerPlanTray.ini` 到 `PowerHUB.ini`，旧文件不删除
- 若注册表里有旧版 `PowerPlanTray` 自启动项，会改写为 `PowerHUB` 并在确认成功后删除旧值
- 同目录发现旧版 `PowerPlanTray.exe` 进程时会先尝试优雅关闭，2 秒后仍存活才结束进程
- 如需回滚，可从 [历史 Releases](https://github.com/XingheXia11/PowerHUB/releases) 下载旧版；旧版配置文件会保留。

## 🧪 开发与测试

- `build.bat`：在 Windows 上编译主程序。
- `Tests/build-preview.cmd`：编译用于 UI 预览截图的版本。
- `Tests/run-tests.cmd`：运行设备冒烟测试；测试会枚举并查询本机匹配的 HID 设备，结果会因连接的硬件而异。
- 新增设备支持时，在 `Devices/` 中实现 `IBatteryProvider`，并在 `DeviceManager` 注册；仅对已验证的协议发送查询。

## 卸载

右键托盘图标 → 快速菜单「退出」；勾选过"开机自启动"先关闭；删除文件夹即可。

## License

[MIT](LICENSE)

## English

PowerHUB is a portable Windows tray utility for switching power plans and checking battery status from supported MCHOSE and ATK 2.4 GHz receivers. It includes a compact control panel, configurable themes and startup behavior, and does not require third-party UI frameworks.

Download the latest [`PowerHUB.exe`](https://github.com/XingheXia11/PowerHUB/releases/latest/download/PowerHUB.exe) from [GitHub Releases](https://github.com/XingheXia11/PowerHUB/releases). BLE battery reporting and unlisted receiver protocols are not supported.
