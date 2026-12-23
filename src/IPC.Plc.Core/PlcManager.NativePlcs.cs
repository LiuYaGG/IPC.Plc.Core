using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.ModbusTcp;

namespace IPC.Plc.Core;

public sealed partial class PlcManager
{
    /// <summary>通过 CPL/TCP 注册阿自倍尔 NX 控制器。 Registers an Azbil NX controller over CPL/TCP.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 1252。 TCP port, defaulting to 1252.</param>
    /// <param name="station">站号，范围为 0 至 127，默认为 1。 Station number from 0 to 127, defaulting to 1.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddAzbilCpl(string name, string ip, int port = 1252, int station = 1) =>
        AddPlugin(name, "native.azbil-cpl", ip, port, station: station);

    /// <summary>通过 Ethernet HMI 协议注册 CIMON PLC。 Registers a CIMON PLC over the Ethernet HMI protocol.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">省略时 TCP 使用 10260，UDP 使用 10262。 Defaults to 10260 for TCP or 10262 for UDP.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddCimonHmi(string name, string ip, int? port = null, NetworkTransport transport = NetworkTransport.Tcp) =>
        AddDevice(name, "native.cimon-hmi", ip, port ?? (transport == NetworkTransport.Udp ? 10262 : 10260), transport);

    /// <summary>通过 EtherNet/IP 寄存器对象注册台达 AH 或 AS 系列控制器。 Registers a Delta AH or AS controller using EtherNet/IP register objects.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 44818。 TCP port, defaulting to 44818.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddDeltaCipRegisters(string name, string ip, int port = 44818) =>
        AddDevice(name, "native.delta-cip-registers", ip, port);

    /// <summary>注册永宏 FACON 设备，可选寄存器字序和字符串编码。 Registers a FATEK FACON device with optional register ordering and string encoding.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">通信端口，默认为 500。 Communication port, defaulting to 500.</param>
    /// <param name="station">站号，范围为 1 至 254，默认为 1。 Station number from 1 to 254, defaulting to 1.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <param name="wordOrder">留空使用原生数值命令，显式指定 ABCD、BADC、CDAB 或 DCBA 时按连续字访问。 Leave null for native numeric commands or specify ABCD, BADC, CDAB or DCBA for consecutive word access.</param>
    /// <param name="stringEncoding">字符串编码，默认 ASCII，也可选 UTF-8、Latin1 或 GB18030。 String encoding. Defaults to ASCII and also supports UTF-8, Latin1 and GB18030.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddFatekFacon(string name, string ip, int port = 500, int station = 1,
        NetworkTransport transport = NetworkTransport.Tcp, PlcWordOrder? wordOrder = null, string stringEncoding = "ASCII") =>
        AddPlugin(name, "native.fatek-facon", ip, port, transport, station,
            RegisterOptions(wordOrder, stringEncoding), wordOrder ?? PlcWordOrder.HighWordFirst);

    /// <summary>通过 SPH 以太网协议注册富士 MICREX-SX。 Registers a Fuji MICREX-SX over SPH Ethernet.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 507。 TCP port, defaulting to 507.</param>
    /// <param name="cpu">目标 CPU 编号，范围为 0 至 7，默认为 0。 Target CPU number from 0 to 7, defaulting to 0.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddFujiSph(string name, string ip, int port = 507, int cpu = 0) =>
        AddPlugin(name, "native.fuji-sph", ip, port, station: cpu);

    /// <summary>注册 GE EGD 接收端，使用 UDP 接收指定生产者的数据交换。 Registers a GE EGD consumer to receive a producer's exchange over UDP.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">EGD 生产者 ID，使用点分十进制 IPv4。 EGD producer ID as a dotted-decimal IPv4 address.</param>
    /// <param name="port">本机 UDP 监听端口，默认为 18246。 Local UDP listening port, defaulting to 18246.</param>
    /// <param name="exchangeId">生产者配置的交换 ID，默认为 1。 Exchange ID configured on the producer, defaulting to 1.</param>
    /// <param name="signature">预期配置签名，省略时不检查。 Expected configuration signature, unchecked when omitted.</param>
    /// <param name="sourceIp">可选的实际发送方 IPv4 地址。 Optional IPv4 address of the actual sender.</param>
    /// <param name="multicastGroup">接收组播地址，单播时留空。 Multicast group to join. Leave empty for unicast.</param>
    /// <param name="multicastInterface">用于加入组播的本地网卡 IPv4 地址，仅组播时设置。 Local interface IPv4 address to use when joining the multicast group, for multicast only.</param>
    /// <returns>已注册的只读 EGD 设备。 The registered read-only EGD device.</returns>
    public PlcDevice AddGeEgd(string name, string ip, int port = 18246, uint exchangeId = 1, uint? signature = null,
        string? sourceIp = null, string? multicastGroup = null, string? multicastInterface = null) =>
        AddDevice(name, "native.ge-egd", ip, port, NetworkTransport.Udp,
            DriverJson(new { exchangeId, signature, sourceIp, multicastGroup, multicastInterface }));

    /// <summary>通过 SRTP 注册 GE Fanuc 或 Emerson 控制器。 Registers a GE Fanuc or Emerson controller over SRTP.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 18245。 TCP port, defaulting to 18245.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddGeSrtp(string name, string ip, int port = 18245) =>
        AddDevice(name, "native.ge-srtp", ip, port);

    /// <summary>通过 Easy 以太网协议注册汇川 PLC。 Registers an Inovance PLC using the Easy Ethernet protocol.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 5000。 TCP port, defaulting to 5000.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddInovanceEasy(string name, string ip, int port = 5000) =>
        AddDevice(name, "native.inovance-easy", ip, port);

    /// <summary>按传输方式注册基恩士 KV Host Link 设备，可选寄存器字序和字符串编码。 Registers a Keyence KV Host Link device with a selected transport and optional register order and string encoding.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="transport">选择 TCP 或 UDP 传输。 Selects TCP or UDP transport.</param>
    /// <param name="port">通信端口，默认为 8501。 Communication port, defaulting to 8501.</param>
    /// <param name="wordOrder">留空使用原生数值命令，显式指定 ABCD、BADC、CDAB 或 DCBA 时按连续字访问。 Leave null for native numeric commands or specify ABCD, BADC, CDAB or DCBA for consecutive word access.</param>
    /// <param name="stringEncoding">字符串编码，默认 ASCII，也可选 UTF-8、Latin1 或 GB18030。 String encoding. Defaults to ASCII and also supports UTF-8, Latin1 and GB18030.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddKeyenceKv(string name, string ip, NetworkTransport transport, int port = 8501,
        PlcWordOrder? wordOrder = null, string stringEncoding = "ASCII") =>
        AddPlugin(name, "native.keyence-kv", ip, port, transport,
            driverOptionsJson: RegisterOptions(wordOrder, stringEncoding), wordOrder: wordOrder ?? PlcWordOrder.HighWordFirst);

    private static string RegisterOptions(PlcWordOrder? wordOrder, string stringEncoding) =>
        DriverJson(new
        {
            registerDataFormat = wordOrder.HasValue
                ? new ModbusDriverOptions().ResolveDataFormat(wordOrder.Value).ToString()
                : "Native",
            stringEncoding
        });

    /// <summary>注册 LS ELECTRIC XGT FEnet 设备。 Registers an LS ELECTRIC XGT FEnet device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">省略时 TCP 使用 2004，UDP 使用 2005。 Defaults to 2004 for TCP or 2005 for UDP.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <param name="cpu">CPU 系列，默认为 XGK，可选 XGI、XGR、XGB-MK、XGB-IEC 或 Legacy。 CPU family. Defaults to XGK and also accepts XGI, XGR, XGB-MK, XGB-IEC or Legacy.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddLsXgt(string name, string ip, int? port = null,
        NetworkTransport transport = NetworkTransport.Tcp, string cpu = "XGK") =>
        AddDevice(name, "native.ls-xgt", ip, port ?? (transport == NetworkTransport.Udp ? 2005 : 2004),
            transport, DriverJson(new { xgtCpu = cpu }));

    /// <summary>通过 MEWTOCOL7-COM 注册松下 FP7 只读诊断设备。 Registers a Panasonic FP7 for read-only diagnostics over MEWTOCOL7-COM.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">通信端口，默认为 32769。 Communication port, defaulting to 32769.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <param name="station">单站地址为 EEE 或 001 至 999，默认为 EEE。 Single-station address, either EEE or 001 through 999. Defaults to EEE.</param>
    /// <returns>已注册的只读诊断设备。 The registered read-only diagnostics device.</returns>
    public PlcDevice AddPanasonicFp7(string name, string ip, int port = 32769,
        NetworkTransport transport = NetworkTransport.Tcp, string station = "EEE") =>
        AddDevice(name, "native.panasonic-fp7", ip, port, transport, DriverJson(new { fp7Station = station }));

    /// <summary>通过 MEWTOCOL-COM 注册松下 PLC。 Registers a Panasonic PLC using MEWTOCOL-COM.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">通信端口，默认为 9094。 Communication port, defaulting to 9094.</param>
    /// <param name="station">站号，范围为 1 至 99，默认为 1。 Station number from 1 to 99, defaulting to 1.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddPanasonicMewtocol(string name, string ip, int port = 9094, int station = 1,
        NetworkTransport transport = NetworkTransport.Tcp) =>
        AddPlugin(name, "native.panasonic-mewtocol", ip, port, transport, station);

    /// <summary>通过 MEWTOCOL-DAT 注册松下 FP 系列设备。 Registers a Panasonic FP device over MEWTOCOL-DAT.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">通信端口，默认为 8000。 Communication port, defaulting to 8000.</param>
    /// <param name="station">目标站号，FP7 固定为 1，FP2 允许 1 至 64。 Destination station. FP7 requires 1 and FP2 allows 1 through 64.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <param name="mode">通信模式，默认 FP7，兼容模式填 FP2-ET-LAN。 Communication mode, either FP7 (default) or FP2-ET-LAN for compatibility.</param>
    /// <param name="source">源站号，默认为 2。FP7 使用 1 至 16，FP2 使用与目标站不同的 1 至 64。 Source station, defaulting to 2. Use 1 through 16 for FP7 or 1 through 64 distinct from the FP2 destination.</param>
    /// <param name="localPort">本地端口，默认 0 表示自动分配。 Local port, defaulting to 0 for automatic assignment.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddPanasonicMewtocolDat(string name, string ip, int port = 8000, int station = 1,
        NetworkTransport transport = NetworkTransport.Tcp, string mode = "FP7", int source = 2, int localPort = 0) =>
        AddPlugin(name, "native.panasonic-mewtocol-dat", ip, port, transport, station,
            DriverJson(new { datMode = mode, datSource = source, datLocalPort = localPort }));

    /// <summary>通过 Computer Link 注册捷太格特 TOYOPUC 控制器。 Registers a JTEKT TOYOPUC controller over Computer Link.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">通信端口，默认为 1025。 Communication port, defaulting to 1025.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddToyopucComputerLink(string name, string ip, int port = 1025,
        NetworkTransport transport = NetworkTransport.Tcp) =>
        AddDevice(name, "native.toyopuc-computerlink", ip, port, transport);

    /// <summary>通过 Computer Link 注册丰炜 VS 系列 PLC。 Registers a Vigor VS PLC over Computer Link.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">通信端口，默认为 1000。 Communication port, defaulting to 1000.</param>
    /// <param name="station">站号，范围为 0 至 254，默认为 0。 Station number from 0 to 254, defaulting to 0.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddVigorVs(string name, string ip, int port = 1000, int station = 0,
        NetworkTransport transport = NetworkTransport.Tcp) =>
        AddPlugin(name, "native.vigor-vs", ip, port, transport, station);

    /// <summary>注册维控 LX6V、LX6S 或 A500，仅支持读取 EtherNet/IP 身份信息。 Registers a WECON LX6V, LX6S or A500 for read-only EtherNet/IP identity access.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 33818。 TCP port, defaulting to 33818.</param>
    /// <returns>已注册的只读身份信息设备。 The registered device for read-only identity queries.</returns>
    public PlcDevice AddWeconLx6Identity(string name, string ip, int port = 33818) =>
        AddDevice(name, "native.wecon-lx6-identity", ip, port);

    /// <summary>通过 24 位内部地址协议注册信捷 XD 或 XL 系列 PLC。 Registers a Xinje XD or XL PLC over the 24-bit internal addressing protocol.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 502。 TCP port, defaulting to 502.</param>
    /// <param name="station">站号，范围为 1 至 255，默认为 1。 Station number from 1 to 255, defaulting to 1.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddXinjeInternal(string name, string ip, int port = 502, int station = 1) =>
        AddPlugin(name, "native.xinje-internal", ip, port, station: station);

    /// <summary>通过 Extended MEMOBUS 注册安川 MP 系列控制器。 Registers a Yaskawa MP controller over Extended MEMOBUS.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">通信端口，默认为 10001。 Communication port, defaulting to 10001.</param>
    /// <param name="cpu">目标 CPU 编号，范围为 0 至 15，默认为 1。 Target CPU number from 0 to 15, defaulting to 1.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddYaskawaMemobus(string name, string ip, int port = 10001, int cpu = 1,
        NetworkTransport transport = NetworkTransport.Tcp) =>
        AddPlugin(name, "native.yaskawa-memobus", ip, port, transport, station: cpu);

    /// <summary>通过 PC Link 注册横河 FA-M3 控制器，可选二进制或 ASCII 报文。 Registers a Yokogawa FA-M3 over PC Link with binary or ASCII frames.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一。 Unique device name within this manager.</param>
    /// <param name="ip">控制器 IP 地址或主机名。 Controller IP address or host name.</param>
    /// <param name="port">通信端口，默认为 12289。 Communication port, defaulting to 12289.</param>
    /// <param name="cpu">目标 CPU 编号，范围为 1 至 4，默认为 1。 Target CPU number from 1 to 4, defaulting to 1.</param>
    /// <param name="transport">传输方式，可选 TCP 或 UDP，默认 TCP。 Transport, either TCP or UDP. Defaults to TCP.</param>
    /// <param name="wireFormat">报文编码，默认 Binary，可选 Ascii。 Frame encoding, either Binary (default) or Ascii.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device, ready for groups and tags.</returns>
    public PlcDevice AddYokogawaFaM3(string name, string ip, int port = 12289, int cpu = 1,
        NetworkTransport transport = NetworkTransport.Tcp, PlcFrameEncoding wireFormat = PlcFrameEncoding.Binary) =>
        AddPlugin(name, "native.yokogawa-fam3", ip, port, transport, station: cpu,
            driverOptionsJson: DriverJson(new { wireFormat = FrameCode(wireFormat) }));
}
