# <img src="https://raw.githubusercontent.com/LiuYaGG/IPC.Plc.Core/main/logo.png" width="80" alt="IPC Gateway" /> IPC.Plc.Core

在 C# 程序中注册设备、点位和采集周期，由采集引擎维护连接、批读、故障隔离、缓存及恢复探测。无需部署网关网站、数据库、Windows 服务或仲裁成员。当前源码从 IPC Gateway 独立提取，两个项目各自维护。

## 如何引用

支持 .NET 8 和 .NET 10。采集任务在应用进程内后台运行，多台设备可共用一个管理器。

- **NuGet 安装**。在 Visual Studio 的“工具 → 选项 → NuGet 包管理器 → 程序包源”中添加本项目的 `artifacts/packages` 目录。将三个包放在同一目录，在应用项目中安装 `IPC.Plc.Core`。NuGet 会自动引入 `IPC.Plc.Drivers` 和 `IPC.Plc.Runtime`，其余依赖通过 nuget.org 或本地缓存还原。
- **源码引用**。在应用项目中引用 `src/IPC.Plc.Core/IPC.Plc.Core.csproj`。从旧版迁移时，将主包引用和入口命名空间都改为 `IPC.Plc.Core`。
- **运行示例**。安装 .NET 10 SDK，在 Visual Studio 打开 `IPC.Plc.Core.slnx`，将 QuickStart 设为启动项目，选择已安装运行时对应的目标框架后运行。示例使用本地虚拟 PLC。

## 六种常用操作

| 需求 | 调用方式 | 结果如何判断 |
| --- | --- | --- |
| 测试连接 | `PlcClientFactory.Create` → `PlcClientInvoker.ConnectAsync` → 读已知点位 | 收到可用的协议响应才判定验证通过。UDP 尤其需要实读 |
| 自动读取 | 注册设备和标签，订阅 `manager.TagSampled`，调用 `await manager.StartAsync()` | 后台按周期更新。只关注变化可订阅 `TagValueChanged` |
| 获取指定点位缓存 | `plc.TryGetValue<short>("计数", out value)` 或 `count.Snapshot` | 不访问 PLC。前者要求质量为 Good 且类型匹配，后者包含时间、质量和错误 |
| 获取指定点位当前值 | 在已连接客户端上调用 `PlcClientInvoker.ReadAsync` | `Value` 是驱动解码的原值，另查 `IsUncertain` 和可选的 `SourceTimestampUtc` |
| 单点写入 | `await count.WriteAsync((short)12)` 或 `await plc.WriteAsync("计数", (short)12)` | 两种写法任选其一，分别查看 `Success` 和 `ReadBackSucceeded` |
| 批量写入 | `await manager.WriteManyAsync((count, (short)20), (target, (short)30))` | 每项独立返回 `WriteResult`，允许部分成功 |

### 可直接运行的示例

将下面的代码放到控制台项目的 `Program.cs` 中。示例在进程内运行虚拟 PLC，采集和写入后自动退出。接入实际设备时，按后面的型号表替换设备与两个标签的注册代码，并同步修改缓存查询所用的名称和类型。示例会跳过实体设备的写入。

`TestConnectionAsync` 和 `ReadNowAsync` 是本示例定义的辅助方法。前者会创建独立连接并调用后者实读一次。失败时请查看失败阶段，连接后读取失败还需排查地址、站号、权限和类型。

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Core;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.Infrastructure;

internal static class Program
{
    // 直接向驱动请求一次读取。调用方可用同一个已连接的 client 连续读取多个点。
    private static async Task<PlcReadResult> ReadNowAsync(
        IPlcClient client, PlcTag tag, CancellationToken token)
    {
        return await PlcClientInvoker.ReadAsync(client, tag.Address, tag.DataType,
            tag.Length, tag.Offset, token);
    }

    private static async Task<bool> TestConnectionAsync(PlcDevice plc, PlcTag probe)
    {
        string stage = "创建客户端";
        try
        {
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            using (var client = PlcClientFactory.Create(plc.Connection.Copy()))
            {
                stage = "连接";
                await PlcClientInvoker.ConnectAsync(client, timeout.Token);
                stage = "读取 " + probe.Address;
                // 4. 获取指定点位当前值，直接读取已连接的设备。
                var current = await ReadNowAsync(client, probe, timeout.Token);
                Console.WriteLine($"实读 {probe.Name} = {current.Value}，质量不确定 {current.IsUncertain}");
                return !current.IsUncertain;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"{plc.DeviceName} {stage}失败，{ex.Message}");
            return false;
        }
    }

    private static void ShowWrite(PlcTag tag, WriteResult result)
    {
        Console.WriteLine($"{tag.Name} {result.Outcome} {result.Error}");
        if (result.ReadBackSucceeded)
            Console.WriteLine($"回读值 {result.ReadBackValue}");
    }

    private static async Task Main()
    {
        // Core 在首次启动采集前单独使用客户端工厂时，先注册随包驱动。
        foreach (var driver in IPC.Plc.Drivers.DriverCatalog.CreateAll())
            PlcDriverPluginRegistry.RegisterBuiltIn(driver);

        using (var manager = new PlcManager())
        {
            var plc = manager.AddVirtualPlc("演示设备");
            var count = plc.AddTag<short>("计数", "D100");
            var target = plc.AddTag<short>("目标", "D101");
            plc.ScanRateMs = 500;

            // 1. 用确定可读的点测试连接。
            if (!await TestConnectionAsync(plc, count)) return;

            // 2. 自动采集。首次有效数据到达后再演示缓存读取。
            var first = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            manager.TagSampled += (sender, e) =>
            {
                if (e.Tag != count) return;
                Console.WriteLine($"{e.Timestamp:HH:mm:ss.fff} {e.TagName} = {e.Value} [{e.Quality}]");
                if (count.TryGetValue<short>(out _)) first.TrySetResult(true);
            };
            manager.ErrorOccurred += ex => Console.Error.WriteLine(ex.Message);
            await manager.StartAsync();
            try
            {
                if (await Task.WhenAny(first.Task, Task.Delay(5000)) != first.Task)
                {
                    Console.Error.WriteLine($"等待采样超时，{plc.Status.Status} {count.Snapshot.LastError}");
                    return;
                }

                // 3. 按名称读取缓存，也可直接用 count.TryGetValue<short>(out value)。
                short value;
                if (plc.TryGetValue<short>("计数", out value))
                    Console.WriteLine($"缓存值 {value}");
                var cached = manager[plc.DeviceName][count.Name].Snapshot;
                Console.WriteLine($"采样时间 {cached.Timestamp:O}，质量 {cached.Quality}");

                // 示例只写进程内的虚拟设备。
                if (plc.Connection.Protocol != PlcProtocol.VirtualPlc) return;

                // 5. 单点写入。
                var one = await count.WriteAsync((short)12);
                ShowWrite(count, one);
                if (!one.Success) return;

                // 6. 批量写入。逐项检查，结果顺序与传入顺序相同。
                var results = await manager.WriteManyAsync((count, (short)20), (target, (short)30));
                ShowWrite(count, results[0]);
                ShowWrite(target, results[1]);
            }
            finally
            {
                await manager.StopAsync();
            }
        }
    }
}
```

### 怎样选择缓存或直接读取

- 显示界面、定时推送和普通查询优先读缓存。直属点可用 `plc["计数"].Snapshot`，分组点可用 `plc.GetGroup("工位一")["温度"].Snapshot`。请核对时间戳，启用缩放的数值按 `double` 或 `double[]` 取值。
- 临时诊断时，可在上面 `ConnectAsync` 之后将 `probe` 换成另一个同设备标签，或将该标签作为参数传给 `ReadNowAsync`。对于轮询型 PLC，这会向设备发起读取，不经过管理器的缩放、清洗或缓存，也不更新缓存。订阅型驱动可能返回最近收到的消息。
- 1.0.3 的管理器没有复用采集连接的强制单点读取接口。串口或只允许单连接的设备，请像示例一样在启动采集前完成诊断并释放客户端，或先停止采集。运行中可通过 `plc.Status.IsConnected` 和 `count.Snapshot.Quality` 查看最近状态。
- 写入前核对目标地址和权限。只有支持写入的驱动和点位才能执行写入。若 `Outcome == WriteOutcome.Unknown`，设备可能已执行，请核实实际值，避免重复下发。批量请求如何合并见文末的“批量写入与通信确认”。

管理器需要在整个采集期间存活。WinForms 或 WPF 可把管理器保存在窗体字段，加载时启动，关闭时先 `await manager.StopAsync()` 再 `manager.Dispose()`。控制台应用见 `samples/QuickStart/Program.cs`。启动完成代表调度已启用，设备的首次采样在后台执行。

例如，运行中添加点位后调用 `await manager.ApplyAsync()`。调整 `tag.ScanRateMs` 等配置后，再调用一次 `ApplyAsync()` 让新配置生效。

## 按 PLC 型号选择驱动

先核对设备工程中启用的协议和端口。同一品牌可能同时提供原生协议和 Modbus，两个协议的地址格式不同。下表端口、站号和点位都是示例，使用前请换成设备实际配置。

以下片段沿用已有的 `manager`，在启动采集前执行。连接参数和枚举来自 `IPC.Plc.Communication.Core`，`TagAccessMode` 来自 `IPC.Runtime.Configuration`。表中的 `ip` 为设备 IP 地址字符串，`D100 → short` 对应 `plc.AddTag<short>("计数", "D100")`。

### 西门子、罗克韦尔、三菱和欧姆龙

| 型号或接口 | 注册方法或 DriverId | 连接参数 | 地址 → C# 类型 |
| --- | --- | --- | --- |
| 西门子 S7-1200 / 1500 | `manager.AddSiemensS7("S7", ip, rack: 0, slot: 1)` | TCP 102，按 CPU 设置 `controllerProfile` | `DB1.DBX0.0 → bool`、`DB1.DBW2 → short`、`DB1.DBD4 → float` |
| 西门子 S7-300 / 400 | `manager.AddSiemensS7("S7", ip, rack: 0, slot: 2)` | TCP 102，机架和槽号按硬件组态填写 | `MW100 → short` |
| 西门子 S7-200 SMART / LOGO! | `legacy.siemens-s7` | TCP 102，指定 TSAP 时设置 `s7TsapMode` 为 `Custom`，填写 `s7LocalTsap` 和 `s7RemoteTsap` | `VW100 → short`，V 区映射到 DB1 |
| AB ControlLogix / CompactLogix | `manager.AddRockwellCip("AB", ip, slot: 0)` | TCP 44818，按背板路由设置槽号 | `ProductionCount → int` 对应 DINT，`Motor.Speed → float` 对应 REAL |
| AB Micro800 | `legacy.rockwell-cip` | TCP 44818，`{"controllerProfile":"Micro800"}` 默认直连 | `RunFlag → bool` |
| AB SLC 500 / MicroLogix / PLC-5 | `legacy.rockwell-pccc` | TCP 44818，目标须支持 EtherNet/IP 上的 PCCC 文件访问 | `N7:0 → short`、`B3:0/1 → bool` |
| 三菱 Q/L、iQ-R、iQ-F/FX5，MC 3E 或 4E | `manager.AddMitsubishiMc("MC", ip)` | 5001，默认 TCP、3E、Binary，可选 UDP、4E、ASCII | `D100 → short`、`M10 → bool` |
| 三菱 A、FX3 等，MC 1E | `legacy.mitsubishi-mc-1e` | TCP/UDP 5001，`mcDataCode` 选 `Binary` 或 `ASCII` | `D100 → short` |
| 三菱 FX / Q/L 串口 | `legacy.mitsubishi-serial` / `legacy.mitsubishi-ql-serial` | 串口 9600，Q/L 用 `Rack` 指定站号 0～31 | `D100 → short` |
| 欧姆龙 CS/CJ/CP、NJ/NX 的 FINS 兼容区 | `manager.AddOmronFins("FINS", ip)` | TCP/UDP 9600，按需指定 `sourceNode`、`destinationNode`，NJ/NX 设 `controllerProfile` 为 `NJ/NX` | `D100 → short`、`CIO10.0 → bool` |

三菱 MC 的帧类型和报文编码分别设置。下面选用 4E ASCII，使用 1E 时改用表中的 1E 驱动并只指定报文编码。

```csharp
var mc4 = manager.AddMitsubishiMc("三菱4E", "192.168.1.20", 5001);
mc4.Connection.DriverOptionsJson = "{\"mcFrameType\":\"4E\",\"mcDataCode\":\"ASCII\"}";
mc4.AddTag<short>("计数", "D100");

var fins = manager.AddOmronFins("欧姆龙", "192.168.1.21", transport: NetworkTransport.Udp);
fins.Connection.WordOrder = PlcWordOrder.CDAB;
fins.AddTag<float>("压力", "D100");
```

### Modbus 与厂商地址

| 接口 | 注册方法或 DriverId | 连接参数 | 地址 → C# 类型 |
| --- | --- | --- | --- |
| Modbus TCP / UDP | `manager.AddModbusTcp("仪表", ip, unitId: 1)` 或 `AddModbusUdp` | TCP 或 UDP 502，按设备选择 | `HR0 → ushort`、`HR2.3 → bool`、`C0 → bool` |
| Modbus RTU / ASCII | `legacy.modbus-rtu` / `legacy.modbus-ascii` | 串口 9600，`Rack` 为从站号 | `HR0 → short`、`IR0 → ushort` |
| 台达 DVP、汇川 H5U、信捷 XD/XL 的 Modbus 映射 | 选用以上任一实际启用的 Modbus 接口 | 保留型号前缀，数组范围须在同一映射段内 | `DVP:D100 → short`、`H5U:M0 → bool`、`XINJE:D100 → short` |

串口设备用 `Host` 表示串口名，`Port` 表示波特率。以下为 Modbus RTU 的 8N1 示例。使用 ASCII 设备时改为 `PlcProtocol.ModbusAscii` 并按现场配置数据位、校验和停止位。

```csharp
var rtu = manager.AddDevice("温控表", new PlcConnectionOptions
{
    Protocol = PlcProtocol.ModbusRtu, Host = "COM3", Port = 9600, Rack = 1,
    DataBits = 8, SerialParity = Parity.None, SerialStopBits = StopBits.One,
    WordOrder = PlcWordOrder.ABCD
});
rtu.AddTag<ushort>("测量值", "IR0", access: TagAccessMode.ReadOnly);
```

### 其他 PLC 原生协议

用 `manager.AddDevice(设备名, 驱动标识, 主机, 端口)` 注册网络驱动。需要站号或 CPU 编号的驱动请设置 `Connection.Rack`。例如永宏 FACON 的有效站号从 1 开始。

```csharp
var fatek = manager.AddDevice("永宏", "native.fatek-facon", "192.168.1.22", 500);
fatek.Connection.Rack = 1;
fatek.AddTag<short>("寄存器", "R100");
```

| 品牌与协议 | DriverId | 端口与参数 | 地址 → C# 类型 |
| --- | --- | --- | --- |
| 倍福 TwinCAT ADS | `legacy.beckhoff-ads` | 默认 Router，`adsTransport` 设为 `Direct` 时用 TCP 48898，另配本地和目标 AMS Net ID 及 `adsPort`（默认 851） | `MAIN.Counter → int`，直连缺少符号元数据时只读 |
| 基恩士 KV Host Link | `native.keyence-kv` | TCP/UDP 8501，TCP 可用 `manager.AddKeyenceKv("KV", ip)` | `DM100 → short`、`MR100 → bool` |
| 永宏 FACON | `native.fatek-facon` | TCP/UDP 500，站号 1～254 | `R100 → short`、`M100 → bool` |
| 丰炜 VS Computer Link | `native.vigor-vs` | TCP/UDP 1000，站号 0～254 | `D100 → short` |
| 汇川 Easy | `native.inovance-easy` | TCP 5000 | `D100 → short`、`M10 → bool` |
| 信捷 XD/XL 内部协议 | `native.xinje-internal` | TCP 502，站号 1～255 | `D100 → short`、`M10 → bool` |
| 台达 AH/AS 寄存器对象 | `native.delta-cip-registers` | TCP 44818 | `D0 → ushort`、`HC0 → int` |
| 松下 MEWTOCOL-COM / DAT | `native.panasonic-mewtocol` / `native.panasonic-mewtocol-dat` | TCP/UDP 9094 / 8000，站号示例 1 | `DT100 → short` |
| 松下 FP7 MEWTOCOL7-COM | `native.panasonic-fp7` | TCP/UDP 32769，只读诊断 | `CPU.STATUS → string` |
| LS ELECTRIC XGT FEnet | `native.ls-xgt` | TCP 2004 或 UDP 2005 | `%DW100 → short` |
| 富士 MICREX-SX SPH | `native.fuji-sph` | TCP 507，CPU 编号 0～7 | `M1.100 → short` |
| 横河 FA-M3 PC Link | `native.yokogawa-fam3` | TCP/UDP 12289，CPU 编号 1～4，`wireFormat` 选 `Binary` 或 `ASCII` | `D100 → short` |
| 安川 MP Extended MEMOBUS | `native.yaskawa-memobus` | TCP/UDP 10001，CPU 编号 0～15 | `HR100 → short` |
| JTEKT TOYOPUC Computer Link | `native.toyopuc-computerlink` | TCP/UDP 1025 | `P1-D0100 → short` |
| GE Fanuc / Emerson SRTP | `native.ge-srtp` | TCP 18245 | `%R100 → short` |
| GE EGD | `native.ge-egd` | 本机 UDP 18246，填写生产者 IPv4 和 `exchangeId` | `BIT:0.0 → bool` |
| CIMON HMI | `native.cimon-hmi` | TCP 10260 或 UDP 10262 | `D100 → short` |
| 维控 LX6V / LX6S / A500 | `native.wecon-lx6-identity` | TCP 33818，仅支持 CIP 身份信息读取 | `SerialNumber → uint` |

### OPC 与通用设备接口

| 接口 | DriverId | 连接参数 | 地址 → C# 类型 |
| --- | --- | --- | --- |
| OPC UA | `legacy.opc-ua` | 按服务器端点填写主机和端口，如 TCP 4840，安全策略、消息模式和证书须匹配 | `ns=2;s=Line1.Speed → float`，按服务器 NodeId 和实际类型填写 |
| OPC DA | `legacy.opc-da` | Windows COM，设置 `Connection.OpcDaServerProgId` | `Channel1.Device1.Count → int`，按服务器 ItemId 填写 |
| 通用 EtherNet/IP | `legacy.ethernet-ip` | TCP 44818，默认显式消息。周期 I/O 另配 `eipIoMode` 为 `Implicit` 及 Assembly 参数 | 显式 `@1/1/1 → ushort`，周期输入 `Input:0.0 → bool` |
| CANopen | `legacy.canopen` | 串口适配器 115200，另用 `canBitRate` 配置总线速率 | `1:1018:1 → uint` |
| BACnet/IP | `legacy.bacnet-ip` | UDP 47808 | `AI:1 → float` |

以上驱动两端均提供。Core 另支持 DNP3 主站（Windows x64，`legacy.dnp3`，TCP 20000，`Analog:12 → double`）、Linux IgH EtherCAT CoE（`native.ethercat-coe`，`1018:01 → uint`）、Windows cifX PROFINET 输入映像（`native.profinet-cifx-input`，配置 `inputLength` 后按映像布局取值）和 FANUC FOCAS2（`native.fanuc-focas2`，TCP 8193，`Program → int`）。这四项不包含在 .NET Framework 4.8 包中。

## 同时采集多台设备

支持 `AddSiemensS7`、`AddMitsubishiMc`、`AddOmronFins`、`AddRockwellCip`、`AddModbusTcp`、`AddModbusUdp`、`AddKeyenceKv`、`AddVirtualPlc` 快捷方法。所有随包驱动也可按 DriverId 注册，详见[驱动清单](https://github.com/LiuYaGG/IPC.Plc.Core/blob/main/驱动清单.md)。同一种驱动可以创建多个不同名称的设备。

```csharp
using IPC.Plc.Core;
using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;

using var manager = new PlcManager();
var mc = manager.AddMitsubishiMc("三菱", "192.168.1.20", 5000);
mc.AddTag<short>("计数", "D0", access: TagAccessMode.ReadOnly);
var mb = manager.AddModbusTcp("电表", "192.168.1.21", 502, unitId: 7);
mb.AddTag<ushort>("电量", "40001");
var kv = manager.AddDevice("基恩士", "native.keyence-kv", "192.168.1.22", 8501);
kv.AddTag<short>("数量", "DM100");

var cpu = manager.AddDevice("二号机", new PlcConnectionOptions
{
    Protocol = PlcProtocol.SiemensS7,
    Host = "192.168.1.23", Port = 102, Rack = 0, Slot = 1,
    TimeoutMilliseconds = 2000,
    DriverOptionsJson = "{\"s7ConnectionType\":\"Basic\"}"
});
cpu.AddTag("原始数据", "DB1.DBB20", PlcDataType.ByteArray, length: 16);
await manager.StartAsync();
// 在应用运行期间保留 manager，退出时调用 await manager.StopAsync()。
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

## 三菱 1E 和西门子字符串

- 三菱 MC 1E 支持 TCP、UDP。默认使用 Binary，ASCII 模式可在启动前设置 `device.Connection.DriverOptionsJson = "{\"mcDataCode\":\"ASCII\"}";`。
- 西门子 S7 的 STRING 单读、批读都只返回配置长度以内的内容。例如 PLC 的容量为 254、当前长度为 31、客户端配置为 30 时，返回前 30 个字节。空头仍返回空串。当前长度超过 PLC 自身容量、有效数据不足等错误仍会被报告。写入规则保持不变。

## 日期和时间

以下类型均为标量。可用 `PlcTemporal.Supports(protocol, type, device.Connection)` 检查设备配置是否支持指定的时间类型。

| 驱动 | 支持的 PlcDataType | 配置和精度 |
| --- | --- | --- |
| Siemens S7 | Date、TimeOfDay、DateTime、Time，S7-1500 还支持 LongTime | DateTime 默认在 S7-300/400 使用 8 字节 DT，在 S7-1200/1500 使用 12 字节 DTL。可用 DateTimeFormat 指定 Auto、DT 或 DTL。 |
| Rockwell Logix | Time、LongTime、DateTime | ControllerFamily 选择 5580、5380、5480 或 5590，FirmwareMajor 填实际固件主版本，至少为 34。TIME 和 DT 使用微秒，LTIME 使用纳秒。 |
| 三菱 MC 3E/4E | Time | 有符号 32 位毫秒 |
| OPC UA、OPC DA | DateTime | 节点须为日期时间类型 |
| Virtual PLC | Date、TimeOfDay、DateTime、Time、LongTime | 支持本地读写验证 |

```csharp
var s7 = manager.AddSiemensS7("S7", "192.168.1.10");
s7.Connection.DriverOptionsJson = "{\"controllerProfile\":\"S7-1500\",\"DateTimeFormat\":\"DTL\"}";
var clock = s7.AddTag("时钟", "DB1.DBB0", PlcDataType.DateTime);
var ab = manager.AddRockwellCip("AB", "192.168.1.11");
ab.Connection.DriverOptionsJson = "{\"controllerProfile\":\"Logix\",\"ControllerFamily\":\"5580\",\"FirmwareMajor\":34}";
var duration = ab.AddTag<TimeSpan>("周期", "CycleTime");
```

`AddTag<DateTime>` 和 `AddTag<TimeSpan>` 分别映射到 DateTime 和 Time。DateOnly 和 TimeOnly 分别映射到 Date 和 TimeOfDay。日期文本可写为 `2024-02-29`，时长可写为 `-00:00:00.125`。使用数字时，Time 和 TimeOfDay 的单位为毫秒，LongTime 的单位为纳秒。无法精确转换为 .NET 时间类型时，可用 `GetValue<string>()` 保留纳秒精度。

## 中英文 API 注释 / Bilingual API documentation

NuGet 包在每个目标框架的程序集旁附带 XML 文档。安装包后，在 Visual Studio 中悬停方法或属性即可查看中英文说明。

Each NuGet package includes XML documentation next to its assemblies. After installation, hover over a method or property in Visual Studio to see both Chinese and English descriptions.

## 1.0.3 桌面项目接入

`PlcManager.CreateRuntimeEngine()` 会注册内置驱动并创建独立的运行时。使用已有工程时可按通道、设备、分组、标签的 Id 调用 `ReadCached`。也支持提供完整的 ChannelName、DeviceName、TagName 和可选的 GroupName。存在同名歧义时查询失败。按采集周期推送请订阅 `TagValueSampled`，高层管理器对应 `TagSampled`。

`IPC.Runtime.Configuration.DesktopProjectMapping` 用于旧版 WinForm 和 Avalonia 的 project.pb。由调用方读取原工程，将连接字段复制到 SDK 的 `PlcConnectionOptions`，调用 `Connection(旧协议编号, options, 旧MC编码编号)`，将其返回的协议、驱动和连接配置一并应用。标签类型用 `DataType(旧类型编号)` 转换。旧编号与 SDK 枚举值不同，未识别的编号会被拒绝。原文件无需重写。自定义插件仍需安装对应驱动。

使用高层 API 时可让同一协议的多台设备共用一个 `ChannelConfig`，赋给各自的 `device.Channel`。同一通道 Id 的驱动与调度参数应一致。分组支持 `Enabled`，标签支持 `Scaling` 和 `Alarm`。运行中的配置修改通过 `ApplyAsync()` 生效。

```csharp
using var manager = new PlcManager();
var device = manager.AddModbusTcp("PLC1", "127.0.0.1", 502, 1);
var speed = device.AddTag<short>("速度", "HR0");
speed.Scaling.Enabled = true;
speed.Scaling.Multiplier = 0.1;
var values = device.AddTag<short[]>("数组", "HR10", length: 5);
await manager.StartAsync();

// 以下仅在确认测试设备允许写入时执行。每次写入后检查返回结果。
var engineering = await speed.WriteAsync(10.0);             // PLC 原始值 100
var raw = await speed.WriteAsync(new PlcRawValue(10));     // PLC 原始值 10
var part = await values.WriteRangeAsync(1, new short[] { 7, 8 }); // 第 2、3 个元素
var batch = await manager.WriteManyAsync((values, new PlcArrayRange(4, 9)), (speed, 12.0));
```

- 开启缩放后，`WriteTagRequest.Value` 和 `ValueText` 按工程值反算。旧接口的原始数值文本请单独传给 `RawValueText`，与其他写入字段互斥。反算结果不符合整数或类型范围时拒绝写入。开启缩放的数值和数组可分别通过高层 API 的 `GetValue<double>()` 和 `GetValue<double[]>()` 读取。
- `ElementOffset` 相对标签起点，`ElementCount` 缺省时按本次传入的元素数计算。局部写入越界、数量不符或对标量指定范围会失败。回读刷新整个标签。
- Modbus、FINS、三菱 MC 及 FX/Q/L 串口支持 Byte 和 ByteArray。字节数组以字节为单位偏移。Modbus 与 FINS 默认先取高字节，三菱先取低字节。未对齐写入会先读再合并，同一寄存器若有多个写入方请在业务侧协调。
- Modbus 和 FINS 的 `WordOrder` 支持 ABCD、CDAB、BADC、DCBA。驱动 JSON 中明确指定的 `modbusDataFormat` 或 `finsDataFormat` 优先。台达 DVP、汇川 H5U、信捷 XD/XL 的 Modbus 地址可用 `DVP:D100`、`H5U:M0`、`XINJE:Y10` 等显式前缀，跨映射区间会被拒绝。
- AB 符号标签可用 `cipByteType` 指定 BYTE、SINT 或 USINT。普通连接默认 BYTE，桌面映射默认 SINT，Byte 始终保留 0～255 的位模式。PLC5、SLC500、MicroLogix 映射为 PCCC。
- 基恩士 KV 与永宏 FACON 支持扩展寄存器类型、位、字节、64 位数值和字符串。`registerDataFormat` 可指定四种字序。Modbus、FINS、三菱、KV、FACON 和 ADS 直连可用 `stringEncoding` 配置 ASCII、Latin1、UTF-8、GB18030，寄存器字符串容量按编码后字节数校验。
- 倍福 ADS 默认使用 Router。直连设置 `adsTransport` 为 `Direct`，使用 AMS/TCP 端口 48898，按实际设备配置 `amsNetId`、`localAmsNetId` 和 `adsPort`。直连目标不提供符号元数据时只允许读取。
- OPC UA 设置 `OpcUaScalarStrings = true` 后，零偏移字符串整值读取，整值写入仍校验长度上限，允许写空串。默认沿用范围模式。可通过 `OpcUaDesktopCertificateStore` 指定原桌面 CertificateStores/Client 的绝对路径，保留原应用身份和信任配置。常规连接仍严格检查策略和安全模式组合。

## 批量写入与通信确认

在同一个已启动的 PlcManager 实例中注册可写点位后，可以一次提交多个点位。

    var results = await manager.WriteManyAsync((speed, (short)120), (running, true));
    foreach (var result in results)
    {
        Console.WriteLine($"{result.Outcome} {result.Error}");
        if (result.ReadBackSucceeded) Console.WriteLine(result.ReadBackValue);
    }

- 同一设备的相邻请求会在协议允许的范围内合并。Modbus TCP/UDP/RTU/ASCII、三菱 MC 1E/3E/4E 和 FX、Q/L 串口、S7、欧姆龙 FINS、基恩士 KV、永宏 FACON、松下 MEWTOCOL-COM 支持按地址合并。
- 汇川 Easy、信捷 XD/XL 内部协议、丰炜 VS、LS XGT、Azbil CPL、松下 MEWTOCOL-DAT 字区、富士 SPH、GE SRTP、安川 MEMOBUS、TOYOPUC、横河 FA-M3 仅在合并结果等价于一次合法的同类型数组写入时合并。
- Logix CIP 使用 Multiple Service Packet，倍福 ADS 使用 Sum Write，OPC UA 使用多节点 Write。
- 不补写地址间隙。无法合并的请求和需要逐项授权的写入沿用单点流程。结果按输入顺序返回，允许部分成功。发送后不会自动拆分重发，也不提供跨点事务或自动回滚。
- 写入可以传入 `CancellationToken`，例如 `await manager.WriteManyAsync(token, (speed, (short)120), (running, true))` 或 `await speed.WriteAsync((short)120, token)`。取消后未发送的项返回 Canceled，已确认的项保留 Accepted，回读被取消时 ReadBackSucceeded 为 false。同步驱动可能需要等待当前 I/O 返回。
- `StartAsync(token)` 和 `ApplyAsync(token)` 支持在等待及准备配置时取消。配置进入引擎后会完成本次应用。`StopAsync(token)` 支持取消等待，开始停机后会完成资源清理。
- WriteAsync 与 WriteManyAsync 都返回写入结果。Accepted 表示驱动接受了写入，ReadBackSucceeded 表示取得了有效回读值。需要确认实际控制效果时，请核对 ReadBackValue。请求已发出但未收到确认时，1.0.3 返回 Success=false、Outcome=Unknown，底层响应 OutcomeUnknown=true。此时无法确认执行结果，不应直接重试。明确拒绝、未发出和无法判明是否已发出的失败不会按成功处理。请核对现场状态，避免重复执行。
- OPC UA 点位必须匹配实际数据类型。默认范围模式下 String 的 length 为范围上限，偏移从 0 开始，写入仅修改输入字符覆盖的范围，拒绝空值和超长输入。服务器需要支持 IndexRange。ByteArray 写入前读取节点数据类型以区分 ByteString 和 Byte 数组。
- OPC UA 通过设备连接参数 OpcUaQueueSize 设置每个监控项的请求队列长度，默认 16，范围 1 至 1024。服务器可调整实际队列和采样间隔。短于采样间隔的脉冲应在设备端锁存或计数。
- MQTT 周期上报默认 60 秒过期。仅变化上报的场景，可在 DriverOptionsJson 中显式设置 mqttMaxValueAgeSeconds 为 0 以关闭过期检查。
- 使用数值标量时请直接填写最终地址。Modbus RTU、ASCII 从站号为 1 至 247，TCP、UDP 若需使用其他有效单元标识，请显式设置 modbusUnitId。
