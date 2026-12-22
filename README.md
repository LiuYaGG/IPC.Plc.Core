# <img src="https://raw.githubusercontent.com/LiuYaGG/IPC.Plc.Core/main/logo.png" width="80" alt="IPC Gateway" /> IPC.Plc.Core

在 C# 程序中注册设备、点位和采集周期，由采集引擎维护连接、批读、故障隔离、缓存及恢复探测。无需部署网关网站、数据库、Windows 服务或仲裁成员。当前源码从 IPC Gateway 独立提取，两个项目各自维护。

## 如何引用

支持 .NET 8 和 .NET 10。采集任务在应用进程内后台运行，多台设备可共用一个管理器。

- **NuGet 安装**。在 Visual Studio 的“工具 → 选项 → NuGet 包管理器 → 程序包源”中添加本项目的 `artifacts/packages` 目录。将三个包放在同一目录，在应用项目中安装 `IPC.Plc.Core`。NuGet 会自动引入 `IPC.Plc.Drivers` 和 `IPC.Plc.Runtime`，其余依赖通过 nuget.org 或本地缓存还原。
- **源码引用**。在应用项目中引用 `src/IPC.Plc.Core/IPC.Plc.Core.csproj`。从旧版迁移时，将主包引用和入口命名空间都改为 `IPC.Plc.Core`。
- **运行示例**。安装 .NET 10 SDK，在 Visual Studio 打开 `IPC.Plc.Core.slnx`，将 QuickStart 设为启动项目，选择已安装运行时对应的目标框架后运行。示例使用本地虚拟 PLC。

## 快速接入

```csharp
using IPC.Plc.Core;

var manager = new PlcManager();
var plc = manager.AddSiemensS7("一号机", "192.168.1.10", port: 102, rack: 0, slot: 1);
plc.ScanRateMs = 1000;
var fast = plc.AddGroup("快速", 500);
var running = fast.AddTag<bool>("运行状态", "DB1.DBX0.0", scanRateMs: 200);
var temperature = fast.AddTag<float>("温度", "DB1.DBD4");
plc.AddTag<short>("数量", "DB1.DBW2");

manager.TagValueChanged += (_, e) =>
    Console.WriteLine($"{e.DeviceName} {e.GroupName} {e.TagName} = {e.Value} [{e.Quality}]");
manager.DeviceStatusChanged += (_, e) => Console.WriteLine($"{e.DeviceName} {e.Status}");
manager.ErrorOccurred += ex => Console.Error.WriteLine(ex.Message);
await manager.StartAsync();
```

管理器需要在整个采集期间存活。WinForms 或 WPF 可把管理器保存在窗体字段，加载时启动，关闭时先 `await manager.StopAsync()` 再 `manager.Dispose()`。控制台应用见 `samples/QuickStart/Program.cs`。启动完成代表调度已启用，设备的首次采样在后台执行。

```csharp
if (temperature.TryGetValue<float>(out var value))
    Console.WriteLine(value);

var snapshot = temperature.Snapshot;
Console.WriteLine($"{snapshot.Timestamp:O} {snapshot.Quality} {snapshot.LastError}");

var extra = fast.AddTag<short[]>("数据块", "DB1.DBW100", length: 20);
await manager.ApplyAsync();

extra.ScanRateMs = 1000;
await manager.ApplyAsync();

// 仅在设备允许写入时执行。结果为失败或通信异常时需先核实设备实际值。
var result = await plc.WriteAsync("数量", (short)25);
if (!result.Success) Console.Error.WriteLine(result.Error);
```

## 驱动选择与参数

支持 `AddSiemensS7`、`AddMitsubishiMc`、`AddOmronFins`、`AddRockwellCip`、`AddModbusTcp`、`AddModbusUdp`、`AddKeyenceKv`、`AddVirtualPlc` 快捷方法。所有随包驱动也可按 DriverId 注册，详见[驱动清单](https://github.com/LiuYaGG/IPC.Plc.Core/blob/main/驱动清单.md)。同一种驱动可以创建多个不同名称的设备。

```csharp
using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;

var mc = manager.AddMitsubishiMc("三菱", "192.168.1.20", 5000);
mc.AddTag<short>("计数", "D0", access: TagAccessMode.ReadOnly);
var mb = manager.AddModbusTcp("电表", "192.168.1.21", 502, unitId: 7);
mb.AddTag<ushort>("电量", "40001");
var kv = manager.AddDevice("基恩士", "native.keyence-kv", "192.168.1.22", 8501);

var cpu = manager.AddDevice("二号机", new PlcConnectionOptions
{
    Protocol = PlcProtocol.SiemensS7,
    Host = "192.168.1.23", Port = 102, Rack = 0, Slot = 1,
    TimeoutMilliseconds = 2000,
    DriverOptionsJson = "{\"s7ConnectionType\":\"Basic\"}"
});
cpu.AddTag("原始数据", "DB1.DBB20", PlcDataType.ByteArray, length: 16);
```

- `AddTag<T>` 支持 bool、sbyte、byte、short、ushort、int、uint、long、ulong、float、double、string 和数值/布尔一维数组。byte 映射到 Byte，USINT 用显式 `PlcDataType.UInt8`，SINT 用 Int8。字符串和数组请设置 length，数组偏移用 offset。具体类型、地址和读写范围由驱动决定。
- 直接挂在设备下的标签可通过 `plc["数量"]` 访问，分组下使用 `fast["温度"]`。名称在同级唯一。不同组允许同名点，也可以直接保留 AddTag 返回的句柄。
- 采集周期按点位、分组、设备优先级继承。点位和分组填 0 表示继承，设备默认 1000 ms。有效周期为 100 到 86400000 ms。超时时跳过错过的周期，避免补读积压。事件型设备按其订阅源更新。周期是目标间隔，实际速度还受设备吞吐量及网络影响。
- 动态增删用 `AddTag`、`RemoveTag`、`AddGroup`、`RemoveGroup`、`RemoveDevice` 等方法，设置 `Enabled` 可暂停设备或点位。修改后集中调用一次 `ApplyAsync()`。按顺序修改和提交配置，避免在提交时并发修改配置对象。切换协议时重新注册设备。
- 默认配置为可读写，只读点可指定 `TagAccessMode.ReadOnly`。不支持写入的设备仍受驱动限制。写入按设备排队，可读点写后回读。发生掉线、超时或进程终止时，已发出的写入可能已生效，调用方应先核实。
- `TryGetValue<T>` 仅返回质量为 Good 且类型匹配的缓存。设备掉线后检查 `plc.Status`，点位异常检查 `Snapshot.Quality`、`Snapshot.IsIsolated` 和 `Snapshot.LastError`。地址格式错误时修改该点位配置，运行时异常由引擎独立探测恢复。
- `TagSampled` 提供采样及质量更新，`TagValueChanged` 提供值、质量或隔离状态变化。通知在后台线程执行，UI 更新使用 BeginInvoke 或 Dispatcher。慢订阅者只影响通知，队列满时缓存继续更新，`DroppedNotifications` 记录本地丢弃数。可通过 `ErrorOccurred` 接收回调异常。
- 平台专用驱动仍需对应操作系统、板卡、SDK 或厂商运行库，例如 OPC DA、DNP3、FOCAS、IgH 和 cifX。注册成功只代表驱动类型可识别。

## 构建发行包

在 Windows 上运行根目录的 `打包.ps1`，生成 `artifacts/packages` 下的三个 NuGet 包。发布新版本前请修改 Directory.Build.props 内的 Version，避免 NuGet 使用旧版本缓存。

## 批量写入与通信确认

在同一个已启动的 PlcManager 实例中注册可写点位后，可以一次提交多个点位。

    var results = await manager.WriteManyAsync((speed, (short)120), (running, true));
    foreach (var result in results)
    {
        Console.WriteLine($"{result.Outcome} {result.Error}");
        if (result.ReadBackSucceeded) Console.WriteLine(result.ReadBackValue);
    }

- 按传入顺序逐点执行并返回结果，每项复用原有设备队列。允许部分成功，不保证使用同一个协议报文，也没有跨点事务或自动回滚。
- WriteAsync 与 WriteManyAsync 都返回写入结果。Accepted 表示驱动接受了写入，ReadBackSucceeded 表示取得了有效回读值。需要确认实际控制效果时，请核对 ReadBackValue。请求已发出但未收到确认时，默认 Success=true、Outcome=Unknown，未回读，不能据此确认已执行。明确拒绝、未发出和无法判明是否已发出的失败不会按成功处理。请核对现场状态，避免重复执行。
- OPC UA 点位必须匹配实际数据类型。String 的 length 为范围上限，偏移从 0 开始，写入仅修改输入字符覆盖的范围，拒绝空值和超长输入。服务器需要支持 IndexRange。ByteArray 写入前读取节点数据类型以区分 ByteString 和 Byte 数组。
- OPC UA 通过设备连接参数 OpcUaQueueSize 设置每个监控项的请求队列长度，默认 16，范围 1 至 1024。服务器可调整实际队列和采样间隔。短于采样间隔的脉冲应在设备端锁存或计数。
- MQTT 周期上报默认 60 秒过期。仅变化上报的场景，可在 DriverOptionsJson 中显式设置 mqttMaxValueAgeSeconds 为 0 以关闭过期检查。
- 使用数值标量时请直接填写最终地址。Modbus RTU、ASCII 从站号为 1 至 247，TCP、UDP 若需使用其他有效单元标识，请显式设置 modbusUnitId。
