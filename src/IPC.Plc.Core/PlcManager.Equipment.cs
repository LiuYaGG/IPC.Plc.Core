using IPC.Plc.Communication.Core;

namespace IPC.Plc.Core;

public sealed partial class PlcManager
{
    /// <summary>注册 IPC-HERMES-9852 监控接口，订阅设备事件。 Registers an IPC-HERMES-9852 supervisory connection for equipment events.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 1248。 TCP port, defaulting to 1248.</param>
    /// <param name="systemId">握手时声明的监控系统标识。 Supervisory system ID sent during the handshake.</param>
    /// <param name="timeoutMilliseconds">连接和通信超时，单位为毫秒。 Connection and communication timeout in milliseconds.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddHermesSupervisory(string name, string ip, int port = 1248,
        string systemId = "IPC-Gateway", int timeoutMilliseconds = 5000) =>
        AddPlugin(name, "equipment.hermes-supervisory", ip, port,
            driverOptionsJson: DriverJson(new { systemId }), timeoutMilliseconds: timeoutMilliseconds);

    /// <summary>通过 AMQP 1.0 代理订阅 IPC-CFX 专用队列。 Subscribes to a dedicated IPC-CFX queue on an AMQP 1.0 broker.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">消息代理的 IP 地址或主机名。 Broker IP address or host name.</param>
    /// <param name="queue">必填的专用订阅队列名。 Required name of the dedicated subscription queue.</param>
    /// <param name="port">代理端口，默认 AMQPS 使用 5671，明文 AMQP 通常使用 5672。 Broker port, defaulting to 5671 for AMQPS. Plain AMQP typically uses 5672.</param>
    /// <param name="useTls">默认通过 TLS 连接，关闭时请同时指定明文端口。 TLS is enabled by default. Specify the plain AMQP port when disabling TLS.</param>
    /// <param name="username">代理用户名，留空时不提供账户。 Broker username, empty to omit credentials.</param>
    /// <param name="password">代理账户密码。 Broker account password.</param>
    /// <param name="source">筛选来源设备的 CFX Handle，留空接收全部来源。 Source CFX Handle, empty to accept all sources.</param>
    /// <param name="timeoutMilliseconds">代理连接超时，单位为毫秒。 Broker connection timeout in milliseconds.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddIpcCfx(string name, string ip, string queue, int port = 5671, bool useTls = true,
        string username = "", string password = "", string source = "", int timeoutMilliseconds = 5000) =>
        AddPlugin(name, "equipment.ipc-cfx", ip, port,
            driverOptionsJson: DriverJson(new { queue, cfxTransport = useTls ? "amqps" : "amqp", source }),
            username: username, password: password, timeoutMilliseconds: timeoutMilliseconds);

    /// <summary>注册通过 LAN Socket 接收 SCPI 查询的仪器。 Registers a LAN instrument for SCPI queries over a TCP socket.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 5025。 TCP port, defaulting to 5025.</param>
    /// <param name="timeoutMilliseconds">连接和查询超时，单位为毫秒。 Connection and query timeout in milliseconds.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddScpiSocket(string name, string ip, int port = 5025, int timeoutMilliseconds = 5000) =>
        AddPlugin(name, "equipment.scpi-socket", ip, port, timeoutMilliseconds: timeoutMilliseconds);

    /// <summary>注册使用 HSMS-SS 的 SECS-II / GEM 主机连接。 Registers a SECS-II / GEM host connection over HSMS-SS.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">主动连接时为设备地址，被动连接时为本机监听地址。 Remote equipment address for active mode or local bind address for passive mode.</param>
    /// <param name="port">TCP 端口，默认为 5000。 TCP port, defaulting to 5000.</param>
    /// <param name="deviceId">SECS 设备编号，范围 0 到 32767。 SECS device ID from 0 to 32767.</param>
    /// <param name="passive">设为 true 时监听设备连接，默认主动连接。 Listen for incoming connections if true. Active mode is the default.</param>
    /// <param name="idType">变量编号格式，可选 U1、U2、U4、U8、I1、I2、I4、I8 或 A。 Variable ID format, one of U1, U2, U4, U8, I1, I2, I4, I8 or A.</param>
    /// <param name="timeoutMilliseconds">HSMS 超时，单位为毫秒，供 T3 和 T6 使用。 HSMS timeout in milliseconds for T3 and T6.</param>
    /// <param name="writableEcids">允许写入的设备常量编号，逗号分隔，留空禁用。 Comma-separated writable ECIDs, empty to disable writes.</param>
    /// <param name="managedRptids">允许管理的报告编号，逗号分隔。 Comma-separated report IDs permitted for management.</param>
    /// <param name="managedCeids">允许管理的事件编号，逗号分隔。 Comma-separated collection event IDs permitted for management.</param>
    /// <param name="managedVids">允许添加到报告中的变量编号，逗号分隔。 Comma-separated variable IDs allowed in reports.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddSecsGem(string name, string ip, int port = 5000, int deviceId = 0, bool passive = false,
        string idType = "U4", int timeoutMilliseconds = 5000, string writableEcids = "",
        string managedRptids = "", string managedCeids = "", string managedVids = "") =>
        AddPlugin(name, "equipment.secs-gem", ip, port, station: deviceId,
            driverOptionsJson: DriverJson(new
            {
                hsmsMode = passive ? "Passive" : "Active", idType, writableEcids, managedRptids, managedCeids, managedVids
            }),
            timeoutMilliseconds: timeoutMilliseconds);

    /// <summary>通过 HTTP 注册 ABB IRC5 控制器的 RWS 1 接口。 Registers ABB IRC5 RWS 1 over HTTP.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="username">控制器用户名。 Controller username.</param>
    /// <param name="password">控制器账户密码。 Controller account password.</param>
    /// <param name="port">TCP 端口，默认为 80。 TCP port, defaulting to 80.</param>
    /// <param name="subscriptions">以逗号分隔的 I/O 信号或 RAPID 持久变量地址，留空不订阅。 Comma-separated I/O or persistent RAPID addresses, empty to disable subscriptions.</param>
    /// <param name="logLanguage">控制器事件文本的两位语言代码，例如 en 或 zh。 Two-letter language code for controller events, such as en or zh.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddAbbRws1(string name, string ip, string username, string password, int port = 80,
        string subscriptions = "", string logLanguage = "en") =>
        AddPlugin(name, "native.abb-rws1", ip, port,
            driverOptionsJson: DriverJson(new { rwsSubscriptions = subscriptions, rwsLogLanguage = logLanguage }),
            username: username, password: password);

    /// <summary>通过 HTTPS 注册 ABB OmniCore 控制器的 RWS 2 接口。 Registers ABB OmniCore RWS 2 over HTTPS.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="username">控制器用户名。 Controller username.</param>
    /// <param name="password">控制器账户密码。 Controller account password.</param>
    /// <param name="port">TCP 端口，默认为 443。 TCP port, defaulting to 443.</param>
    /// <param name="subscriptions">以逗号分隔的 I/O 信号或 RAPID 持久变量地址，留空不订阅。 Comma-separated I/O or persistent RAPID addresses, empty to disable subscriptions.</param>
    /// <param name="logLanguage">控制器事件文本的两位语言代码，例如 en 或 zh。 Two-letter language code for controller events, such as en or zh.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddAbbRws2(string name, string ip, string username, string password, int port = 443,
        string subscriptions = "", string logLanguage = "en") =>
        AddPlugin(name, "native.abb-rws2", ip, port,
            driverOptionsJson: DriverJson(new { rwsSubscriptions = subscriptions, rwsLogLanguage = logLanguage }),
            username: username, password: password);

    /// <summary>注册 Atlas Copco Open Protocol 拧紧结果和可选报警、曲线订阅。 Registers Atlas Copco Open Protocol tightening results with optional alarms and traces.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 4545。 TCP port, defaulting to 4545.</param>
    /// <param name="alarms">是否订阅控制器报警。 Whether to subscribe to controller alarms.</param>
    /// <param name="traceTypes">以逗号分隔的曲线类型编号 1 到 6，留空关闭。 Comma-separated trace IDs from 1 to 6, empty to disable traces.</param>
    /// <param name="traceFormat">曲线采样编码，可选 RawOnly、Int16LE、Int16BE、UInt16LE 或 UInt16BE。 Trace encoding, one of RawOnly, Int16LE, Int16BE, UInt16LE or UInt16BE.</param>
    /// <param name="traceRevision">MID 0900 版本，可选 001、002 或 003。 MID 0900 revision, one of 001, 002 or 003.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddAtlasOpenProtocol(string name, string ip, int port = 4545, bool alarms = false,
        string traceTypes = "", string traceFormat = "RawOnly", string traceRevision = "001") =>
        AddDevice(name, "native.atlas-openprotocol", ip, port,
            driverOptionsJson: DriverJson(new { alarms = alarms ? "On" : "Off", traceTypes, traceFormat, traceRevision }));

    /// <summary>注册越疆 CR V4 Dashboard 接口。 Registers the Dobot CR V4 Dashboard interface.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 29999。 TCP port, defaulting to 29999.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddDobotDashboard(string name, string ip, int port = 29999) =>
        AddDevice(name, "native.dobot-dashboard", ip, port);

    /// <summary>注册越疆 V4 实时反馈流。 Registers a Dobot V4 real-time feedback stream.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 30004。 TCP port, defaulting to 30004.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddDobotFeedback(string name, string ip, int port = 30004) =>
        AddDevice(name, "native.dobot-feedback", ip, port);

    /// <summary>注册越疆 CR 或 Nova V3 实时反馈流。 Registers a Dobot CR or Nova V3 real-time feedback stream.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 30004。 TCP port, defaulting to 30004.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddDobotFeedbackV3(string name, string ip, int port = 30004) =>
        AddDevice(name, "native.dobot-feedback-v3", ip, port);

    /// <summary>注册使用 SNPX 映射和 SRTP 通信的 FANUC R-30i HMI。 Registers a FANUC R-30i HMI using SNPX mappings over SRTP.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 18245。 TCP port, defaulting to 18245.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddFanucHmi(string name, string ip, int port = 18245) =>
        AddDevice(name, "native.fanuc-hmi", ip, port);

    /// <summary>注册节卡 V3 机器人的 TCP 状态流。 Registers a JAKA V3 robot status stream over TCP.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 10000。 TCP port, defaulting to 10000.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddJakaStatus(string name, string ip, int port = 10000) =>
        AddDevice(name, "native.jaka-status", ip, port);

    /// <summary>注册 KUKA C3 Bridge 1.2 或更高版本的 KRL 变量接口。 Registers KUKA KRL variables through C3 Bridge 1.2 or later.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 7000。 TCP port, defaulting to 7000.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddKukaC3(string name, string ip, int port = 7000) =>
        AddDevice(name, "native.kuka-c3", ip, port);

    /// <summary>通过 KukavarProxy 注册 KUKA KRL 变量接口。 Registers KUKA KRL variables through KukavarProxy.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 7000。 TCP port, defaulting to 7000.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddKukaVarProxy(string name, string ip, int port = 7000) =>
        AddDevice(name, "native.kuka-varproxy", ip, port);

    /// <summary>注册使用 TCP 传输周期 XML 报文的 KUKA EthernetKRL 接口。 Registers a KUKA EthernetKRL stream of cyclic XML messages over TCP.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 54600。 TCP port, defaulting to 54600.</param>
    /// <param name="root">周期 XML 报文的根元素名称，标签路径应以此元素开头。 Root XML element of cyclic messages and first segment of tag paths.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddKukaEthernetKrl(string name, string ip, int port = 54600, string root = "Robot") =>
        AddDevice(name, "native.kuka-ethernetkrl", ip, port,
            driverOptionsJson: DriverJson(new { ekiRoot = root }));

    /// <summary>注册优傲机器人 RTDE v2 实时数据接口。 Registers a Universal Robots RTDE v2 connection.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 30004。 TCP port, defaulting to 30004.</param>
    /// <param name="frequencyHz">输出频率，范围为 1 到 125 Hz。 Output frequency from 1 to 125 Hz.</param>
    /// <param name="fields">逗号分隔的输出字段名，传 null 时使用驱动默认字段。 Comma-separated output fields, or null for the driver defaults.</param>
    /// <param name="inputs">允许写入的通用输入寄存器名，逗号分隔，留空禁用写入。 Comma-separated writable input register names, empty to disable writes.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddUrRtde(string name, string ip, int port = 30004, int frequencyHz = 10,
        string? fields = null, string inputs = "") =>
        AddDevice(name, "native.ur-rtde", ip, port,
            driverOptionsJson: DriverJson(new { rtdeHz = frequencyHz, rtdeFields = fields, rtdeInputs = inputs }));

    /// <summary>通过 UDP 注册安川 Motoman HSES 机器人接口。 Registers a Yaskawa Motoman HSES robot over UDP.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">HSES 的 UDP 端口，默认为 10040。 HSES UDP port, defaulting to 10040.</param>
    /// <param name="textEncoding">作业名和报警文本的字符编码。 Character encoding of job names and alarm messages.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddYaskawaHses(string name, string ip, int port = 10040, string textEncoding = "us-ascii") =>
        AddDevice(name, "native.yaskawa-hses", ip, port, NetworkTransport.Udp,
            DriverJson(new { hsesTextEncoding = textEncoding }));

    /// <summary>注册 MTConnect Agent，可查询当前值或订阅观测样本。 Registers an MTConnect Agent for current values or sample subscriptions.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">Agent 的 IP 地址或主机名。 Agent IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 5000。 TCP port, defaulting to 5000.</param>
    /// <param name="agentPath">Agent 的相对路径，可包含代理前缀或设备名。 Relative agent path, optionally including a proxy prefix or device name.</param>
    /// <param name="useHttps">设为 true 时使用 HTTPS。 Use HTTPS when true.</param>
    /// <param name="sample">设为 true 时订阅 Sample，默认读取 Current。 Subscribe to Sample when true. Defaults to Current polling.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddMtConnect(string name, string ip, int port = 5000, string agentPath = "",
        bool useHttps = false, bool sample = false) =>
        AddDevice(name, "native.mtconnect", ip, port,
            driverOptionsJson: DriverJson(new
            {
                scheme = useHttps ? "https" : "http", agentPath, readMode = sample ? "Sample" : "Current"
            }));

    /// <summary>通过 EtherNet/IP 注册 RKC COM-ME-2 温控模块。 Registers an RKC COM-ME-2 temperature control module over EtherNet/IP.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 44818。 TCP port, defaulting to 44818.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddRkcComMe2(string name, string ip, int port = 44818) =>
        AddDevice(name, "native.rkc-com-me2", ip, port);

    /// <summary>通过 EtherNet/IP 显式消息读取英威腾 GD350 EC-TX510 输入数据。 Registers INVT GD350 EC-TX510 input reads via EtherNet/IP explicit messaging.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 44818。 TCP port, defaulting to 44818.</param>
    /// <param name="inputAssembly">输入 Assembly 实例号，范围为 70 到 77。 Input assembly instance number from 70 to 77.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddInvtGd350Explicit(string name, string ip, int port = 44818, int inputAssembly = 70) =>
        AddDevice(name, "native.invt-gd350-explicit", ip, port,
            driverOptionsJson: DriverJson(new { inputAssembly }));

    /// <summary>监听英威腾 GD350 EC-TX510 已有的 T→O 组播输入。 Monitors an existing INVT GD350 EC-TX510 T→O multicast input stream.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">发送组播的变频器 IPv4 地址。 Source IPv4 address of the drive.</param>
    /// <param name="group">设备的 T→O 组播组 IPv4 地址。 T→O multicast group IPv4 address.</param>
    /// <param name="connectionId">非零的 T→O 连接编号，须与现场报文匹配。 Nonzero T→O connection ID matching the transmitted packets.</param>
    /// <param name="port">本机 UDP 监听端口，默认 2222。 Local UDP listening port, defaulting to 2222.</param>
    /// <param name="inputAssembly">输入 Assembly 实例号，范围为 70 到 77。 Input assembly instance number from 70 to 77.</param>
    /// <param name="nic">加入组播的本地网卡 IPv4 地址。 IPv4 address of the local multicast interface.</param>
    /// <param name="runIdle">报文是否包含 32 位 Run/Idle 头。 Whether packets include a 32-bit Run/Idle header.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddInvtGd350Input(string name, string ip, string group, uint connectionId,
        int port = 2222, int inputAssembly = 70, string nic = "0.0.0.0", bool runIdle = false) =>
        AddDevice(name, "native.invt-gd350-input", ip, port, NetworkTransport.Udp,
            DriverJson(new { group, connectionId, inputAssembly, nic, runIdle }));

    /// <summary>注册 FANUC CNC FOCAS2 以太网接口，需要匹配的 ipc_focas 本机库和厂商 SDK。 Registers a FANUC CNC FOCAS2 Ethernet connection requiring the matching ipc_focas native library and vendor SDK.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="ip">设备 IP 地址或主机名。 Device IP address or host name.</param>
    /// <param name="port">TCP 端口，默认为 8193。 TCP port, defaulting to 8193.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddFanucFocas2(string name, string ip, int port = 8193) =>
        AddDevice(name, "native.fanuc-focas2", ip, port);

    /// <summary>通过 Linux 本机 IgH EtherLab 主站注册 EtherCAT CoE 从站，默认只读。 Registers an EtherCAT CoE slave on a local Linux IgH EtherLab master with read-only access by default.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="masterIndex">本机 IgH 主站编号。 Local IgH master index.</param>
    /// <param name="slavePosition">从站物理位置，从 0 开始。 Zero-based physical slave position.</param>
    /// <param name="vendorId">期望的厂商编号，写入时必填。 Expected vendor ID, required for writes.</param>
    /// <param name="productCode">期望的产品代码，写入时必填。 Expected product code, required for writes.</param>
    /// <param name="writableEntries">允许写入的对象及类型，例如 2000:01=UInt16，多项用逗号分隔。 Comma-separated writable entries and types, for example 2000:01=UInt16.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddEtherCatCoe(string name, ushort masterIndex = 0, ushort slavePosition = 0,
        uint? vendorId = null, uint? productCode = null, string writableEntries = "") =>
        AddDevice(name, "native.ethercat-coe", string.Empty, 0,
            driverOptionsJson: DriverJson(new
            {
                masterIndex, slavePosition, vendorId = vendorId?.ToString("X8"),
                productCode = productCode?.ToString("X8"), writableEntries
            }));

    /// <summary>读取 Windows 本机的 PROFINET cifX 输入映像，需要 Hilscher IO Controller 和 NXDRV-WIN。 Registers a local PROFINET cifX input image on Windows with Hilscher IO Controller and NXDRV-WIN.</summary>
    /// <param name="name">设备名，在当前管理器内唯一。 Unique device name in this manager.</param>
    /// <param name="inputLength">读取区间字节数，按工程配置为 1 到 65536。 Input length in bytes, from 1 to 65536, as configured in the project.</param>
    /// <param name="board">本机板卡名或别名，最多 15 个 ASCII 字符。 Local board name or alias, at most 15 ASCII characters.</param>
    /// <param name="channel">板卡通道号，范围为 0 到 5。 Board channel number from 0 to 5.</param>
    /// <param name="inputArea">输入区编号，从 0 开始。 Zero-based input area number.</param>
    /// <param name="inputStart">读取区间相对于输入映像的起始字节，范围为 0 到 1048575。 Starting byte in the input image from 0 to 1048575.</param>
    /// <param name="littleEndian">是否按小端序解析输入映像，默认大端序。 Decode the image in little-endian order if true. Defaults to big-endian.</param>
    /// <param name="timeoutMilliseconds">读取输入映像的超时，单位为毫秒。 Input image read timeout in milliseconds.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 Registered device to which groups and tags can be added.</returns>
    public PlcDevice AddProfinetCifxInput(string name, int inputLength, string board = "cifX0",
        int channel = 0, byte inputArea = 0, int inputStart = 0, bool littleEndian = false, int timeoutMilliseconds = 1000) =>
        AddPlugin(name, "native.profinet-cifx-input", board, 0,
            driverOptionsJson: DriverJson(new
            {
                channel, inputArea, inputStart, inputLength, imageByteOrder = littleEndian ? "LittleEndian" : "BigEndian"
            }),
            timeoutMilliseconds: timeoutMilliseconds);
}
