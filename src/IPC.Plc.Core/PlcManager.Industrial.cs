using IPC.Plc.Communication.Core;

namespace IPC.Plc.Core;

public sealed partial class PlcManager
{
    /// <summary>通过 EtherNet/IP 注册支持 PCCC 文件访问的罗克韦尔控制器，默认直连。 Registers a Rockwell controller supporting PCCC data files over EtherNet/IP, using a direct route by default.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">控制器或网关地址。 Address of the controller or gateway.</param>
    /// <param name="port">EtherNet/IP TCP 端口，默认 44818。 EtherNet/IP TCP port, defaulting to 44818.</param>
    /// <param name="slot">指定背板槽号 0 至 255，留空时直连。 Backplane slot from 0 to 255, or null for a direct route.</param>
    /// <param name="routePath">自定义 CIP 路由，如 1,0/2,192.168.1.20，优先于槽号。 Custom CIP route such as 1,0/2,192.168.1.20, taking precedence over the slot.</param>
    /// <param name="controllerProfile">控制器系列，可选 SLC/MicroLogix 或 PLC-5。 Controller family, either SLC/MicroLogix or PLC-5.</param>
    /// <exception cref="ArgumentOutOfRangeException">背板路由的槽号超出 0 至 255。 The backplane slot is outside 0 through 255.</exception>
    /// <returns>可继续添加 PCCC 文件地址的设备。 A registered device for PCCC data file tags.</returns>
    public PlcDevice AddRockwellPccc(string name, string ip, int port = 44818, int? slot = null,
        string routePath = "", string controllerProfile = "SLC/MicroLogix") =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.RockwellPccc, Host = ip, Port = port, Slot = slot ?? 0,
            DriverOptionsJson = DriverJson(new
            {
                controllerProfile, cipRouteMode = IndustrialRoute(slot, routePath), cipRoutePath = routePath
            })
        });

    /// <summary>注册通用 EtherNet/IP 设备，默认使用显式 CIP 消息。 Registers a generic EtherNet/IP device using explicit CIP messaging by default.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">目标设备或网关地址。 Target device or gateway address.</param>
    /// <param name="port">会话 TCP 端口，默认 44818。 Session TCP port, defaulting to 44818.</param>
    /// <param name="slot">显式消息的背板槽号 0 至 255，留空时直连。 Backplane slot from 0 to 255 for explicit messages, or null for direct access.</param>
    /// <param name="routePath">显式消息的自定义 CIP 路由，优先于槽号。 Custom CIP route for explicit messages, taking precedence over the slot.</param>
    /// <param name="implicitIo">启用 Class 1 周期 I/O。仅在设备支持且已配置相应组件时开启。 Enables cyclic Class 1 I/O for devices with matching assembly settings.</param>
    /// <param name="inputAssembly">设备到主机的输入组件实例号，默认为 101。 Target-to-originator assembly instance, defaulting to 101.</param>
    /// <param name="outputAssembly">主机到设备的输出组件实例号，默认为 100。 Originator-to-target assembly instance, defaulting to 100.</param>
    /// <param name="configurationAssembly">配置组件实例号，默认为 1。 Configuration assembly instance, defaulting to 1.</param>
    /// <param name="inputLength">输入数据字节数，0 表示自动探测。 Input size in bytes, or zero to auto-detect.</param>
    /// <param name="outputLength">输出数据字节数，0 表示自动探测。 Output size in bytes, or zero to auto-detect.</param>
    /// <param name="rpiMilliseconds">周期 I/O 请求的报文间隔，单位为毫秒。 Requested packet interval for cyclic I/O in milliseconds.</param>
    /// <param name="inputDataOffset">输入缓冲区有效数据的起始字节，默认跳过 8 字节头部。 Start of input data in bytes, skipping an 8-byte header by default.</param>
    /// <param name="outputDataOffset">输出缓冲区有效数据的起始字节。 Byte offset of the payload in the output buffer.</param>
    /// <exception cref="ArgumentOutOfRangeException">槽号或周期 I/O 参数超出有效范围。 The slot or cyclic I/O settings are out of range.</exception>
    /// <returns>已注册的 EtherNet/IP 设备。 The registered EtherNet/IP device.</returns>
    public PlcDevice AddEtherNetIp(string name, string ip, int port = 44818, int? slot = null,
        string routePath = "", bool implicitIo = false, byte inputAssembly = 101, byte outputAssembly = 100,
        byte configurationAssembly = 1, ushort inputLength = 0, ushort outputLength = 0,
        int rpiMilliseconds = 100, int inputDataOffset = 8, int outputDataOffset = 0)
    {
        if (inputAssembly == 0) throw new ArgumentOutOfRangeException(nameof(inputAssembly));
        if (outputAssembly == 0) throw new ArgumentOutOfRangeException(nameof(outputAssembly));
        if (configurationAssembly == 0) throw new ArgumentOutOfRangeException(nameof(configurationAssembly));
        if (rpiMilliseconds is < 1 or > 10000) throw new ArgumentOutOfRangeException(nameof(rpiMilliseconds));
        if (inputDataOffset is < 0 or > 64) throw new ArgumentOutOfRangeException(nameof(inputDataOffset));
        if (outputDataOffset is < 0 or > 64) throw new ArgumentOutOfRangeException(nameof(outputDataOffset));
        return AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.EtherNetIp, Host = ip, Port = port, Slot = slot ?? 0,
            DriverOptionsJson = DriverJson(new
            {
                controllerProfile = "Generic", cipRouteMode = IndustrialRoute(slot, routePath), cipRoutePath = routePath,
                eipIoMode = implicitIo ? "Implicit" : "Explicit",
                eipInputAssembly = inputAssembly, eipOutputAssembly = outputAssembly,
                eipConfigurationAssembly = configurationAssembly,
                eipInputLength = inputLength, eipOutputLength = outputLength,
                eipRpiMilliseconds = rpiMilliseconds,
                eipInputDataOffset = inputDataOffset, eipOutputDataOffset = outputDataOffset
            })
        });
    }

    private static string IndustrialRoute(int? slot, string routePath)
    {
        if (!string.IsNullOrWhiteSpace(routePath)) return "Custom";
        if (slot is < 0 or > 255) throw new ArgumentOutOfRangeException(nameof(slot));
        return slot.HasValue ? "Slot" : "Direct";
    }

    /// <summary>注册倍福 TwinCAT ADS 设备，支持本机 Router 或 AMS/TCP 直连。 Registers a Beckhoff TwinCAT ADS device using a local router or a direct AMS/TCP connection.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">目标主机名或 IPv4 地址。 Target host name or IPv4 address.</param>
    /// <param name="port">直连时使用的 TCP 端口，默认 48898。 TCP port for direct connections, defaulting to 48898.</param>
    /// <param name="amsNetId">目标 AMS Net ID，省略时可由目标 IPv4 地址追加 .1.1 推断。 Target AMS Net ID, inferred by appending .1.1 to the target IPv4 address if omitted.</param>
    /// <param name="adsPort">目标 ADS 运行时端口，默认为 851。 Target ADS runtime port, defaulting to 851.</param>
    /// <param name="direct">设为 true 时直接使用 AMS/TCP，默认通过已配置路由的 ADS Router。 Set to true for direct AMS/TCP. By default a configured ADS Router is used.</param>
    /// <param name="localAmsNetId">直连时的本地 AMS Net ID，留空时从本地 IPv4 地址推断。 Local AMS Net ID for direct access, derived from the local IPv4 address if empty.</param>
    /// <param name="stringEncoding">直连字符串编码，可选 Default、ASCII、Latin1、UTF-8 或 GB18030。 String encoding for direct access, one of Default, ASCII, Latin1, UTF-8 or GB18030.</param>
    /// <param name="stringLength">ADS 字符串默认长度，取值 1 至 4096。 Default ADS string length from 1 to 4096.</param>
    /// <param name="maxBatchItems">单批处理的最大标签数，取值 1 至 500。 Maximum tags per batch, from 1 to 500.</param>
    /// <returns>可使用 TwinCAT 符号名添加点位的设备。 A registered device for TwinCAT symbol tags.</returns>
    public PlcDevice AddBeckhoffAds(string name, string ip, int port = 48898, string amsNetId = "",
        int adsPort = 851, bool direct = false, string localAmsNetId = "", string stringEncoding = "Default",
        int stringLength = 80, int maxBatchItems = 100) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.BeckhoffAds, Host = ip, Port = port,
            DriverOptionsJson = DriverJson(new
            {
                amsNetId, adsPort, adsTransport = direct ? "Direct" : "Router", localAmsNetId, stringEncoding,
                adsStringLength = stringLength, adsMaxBatchItems = maxBatchItems
            })
        });

    /// <summary>注册 OPC UA 服务器，按节点标识添加标签。 Registers an OPC UA server for tags addressed by NodeId.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="endpoint">主机名或完整端点地址，例如 opc.tcp://192.168.1.10:4840/UA。 Host name or full endpoint URL such as opc.tcp://192.168.1.10:4840/UA.</param>
    /// <param name="port">端点未显式指定端口时采用的端口，默认 49320。 Fallback port for endpoints without an explicit port, defaulting to 49320.</param>
    /// <param name="username">登录用户名，空字符串表示匿名登录。 User name, or an empty string for anonymous access.</param>
    /// <param name="password">用户名登录时使用的密码。 Password for user name authentication.</param>
    /// <param name="securityPolicy">服务器支持的安全策略，如 Basic256Sha256。 Server security policy, for example Basic256Sha256.</param>
    /// <param name="messageSecurityMode">可选 None、Sign 或 SignAndEncrypt，必须与安全策略匹配。 None, Sign or SignAndEncrypt, matching the selected security policy.</param>
    /// <param name="autoTrustServerCertificate">是否自动信任服务器证书，默认关闭。 Whether to trust server certificates automatically, disabled by default.</param>
    /// <param name="queueSize">每个监视项的通知队列容量，采集引擎限制为 1 至 1024。 Notification queue capacity per monitored item, limited to 1 through 1024 by the polling engine.</param>
    /// <param name="scalarStrings">偏移为零时是否整值读写字符串。 Whether to read and write strings as whole values when the offset is zero.</param>
    /// <param name="certificateStore">证书库绝对路径，留空使用驱动默认目录。 Absolute path of the certificate store, or empty for the default directory.</param>
    /// <returns>已注册的 OPC UA 设备。 The registered OPC UA device.</returns>
    public PlcDevice AddOpcUa(string name, string endpoint, int port = 49320, string username = "",
        string password = "", string securityPolicy = "None", string messageSecurityMode = "None",
        bool autoTrustServerCertificate = false, int queueSize = 16, bool scalarStrings = false,
        string certificateStore = "") =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.OpcUa, Host = endpoint, Port = port, Username = username, Password = password,
            OpcUaSecurityPolicy = securityPolicy, OpcUaMessageSecurityMode = messageSecurityMode,
            OpcUaAutoTrustServerCertificate = autoTrustServerCertificate, OpcUaQueueSize = queueSize,
            OpcUaScalarStrings = scalarStrings, OpcUaDesktopCertificateStore = certificateStore
        });

    /// <summary>在 Windows 上注册基于 COM 的 OPC DA 服务器。 Registers a COM-based OPC DA server on Windows.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="serverProgId">已安装的 OPC DA 服务器 ProgID。 ProgID of the installed OPC DA server.</param>
    /// <param name="host">服务器主机，默认为本机。 Server host, defaulting to the local machine.</param>
    /// <param name="groupName">在服务器上创建的 OPC 组名。 Name of the OPC group created on the server.</param>
    /// <param name="updateRateMilliseconds">请求的组刷新周期，单位为毫秒，取值 50 至 60000。 Requested group update interval in milliseconds, from 50 to 60000.</param>
    /// <param name="readFromDevice">设为 true 时请求从现场设备读取，默认读服务器组缓存。 Set to true to request device reads. The default reads the server group cache.</param>
    /// <returns>可使用 OPC ItemId 添加点位的设备。 A registered device for OPC ItemId tags.</returns>
    public PlcDevice AddOpcDa(string name, string serverProgId, string host = "localhost", string groupName = "IPC",
        int updateRateMilliseconds = 1000, bool readFromDevice = false) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.OpcDa, Host = host, Port = 0,
            OpcDaServerProgId = serverProgId, OpcDaGroupName = groupName,
            DriverOptionsJson = DriverJson(new
            {
                opcDaUpdateRateMilliseconds = updateRateMilliseconds,
                opcDaReadSource = readFromDevice ? "Device" : "Cache"
            })
        });

    /// <summary>注册 BACnet/IP 设备，通过 UDP 读写对象属性。 Registers a BACnet/IP device for object property access over UDP.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">目标设备的 IPv4 地址。 IPv4 address of the target device.</param>
    /// <param name="port">目标 UDP 端口，默认 47808。 Remote UDP port, defaulting to 47808.</param>
    /// <param name="deviceInstance">通过 Who-Is 发现的设备实例号，-1 表示直接使用目标地址。 Device instance to discover using Who-Is, or -1 to use the configured address directly.</param>
    /// <param name="localPort">本地 UDP 端口，0 表示自动分配。 Local UDP port, or zero for automatic allocation.</param>
    /// <param name="localEndpointIp">多网卡主机上要使用的本机 IPv4 地址，留空自动选择。 Local IPv4 address on a multi-interface host, or empty for automatic selection.</param>
    /// <param name="bbmdAddress">跨子网时使用的 BBMD 地址，留空禁用。 BBMD address for cross-subnet access, or empty to disable it.</param>
    /// <param name="bbmdPort">BBMD 的 UDP 端口。 UDP port of the BBMD.</param>
    /// <param name="bbmdTtlSeconds">外部设备注册有效期为 30 至 32767 秒。 Foreign device registration lifetime in seconds, from 30 to 32767.</param>
    /// <param name="writePriority">写入优先级，1 为最高，16 为最低。 Write priority from 1 (highest) to 16 (lowest).</param>
    /// <exception cref="ArgumentOutOfRangeException">设备实例号、端口、注册时间或优先级超出范围。 The device instance, port, registration lifetime or priority is out of range.</exception>
    /// <returns>已注册的 BACnet/IP 设备。 The registered BACnet/IP device.</returns>
    public PlcDevice AddBacnetIp(string name, string ip, int port = 47808, int deviceInstance = -1,
        int localPort = 0, string localEndpointIp = "", string bbmdAddress = "", int bbmdPort = 47808,
        int bbmdTtlSeconds = 600, int writePriority = 16)
    {
        if (deviceInstance is < -1 or > 4194303) throw new ArgumentOutOfRangeException(nameof(deviceInstance));
        if (localPort is < 0 or > 65535) throw new ArgumentOutOfRangeException(nameof(localPort));
        if (bbmdPort is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(bbmdPort));
        if (bbmdTtlSeconds is < 30 or > short.MaxValue) throw new ArgumentOutOfRangeException(nameof(bbmdTtlSeconds));
        if (writePriority is < 1 or > 16) throw new ArgumentOutOfRangeException(nameof(writePriority));
        return AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.BacnetIp, Host = ip, Port = port, Transport = NetworkTransport.Udp,
            DriverOptionsJson = DriverJson(new
            {
                deviceInstance, localPort, localEndpointIp, bbmdAddress, bbmdPort, bbmdTtlSeconds, writePriority
            })
        });
    }

    /// <summary>通过 SLCAN 串口适配器注册 CANopen 节点，默认仅探测节点。 Registers a CANopen node via an SLCAN serial adapter, probing the node without starting it by default.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="portName">适配器串口名，如 COM3 或 /dev/ttyUSB0。 Serial adapter port such as COM3 or /dev/ttyUSB0.</param>
    /// <param name="baudRate">主机与适配器之间的串口波特率，默认 115200。 Host-to-adapter serial baud rate, defaulting to 115200.</param>
    /// <param name="canBitRate">CAN 总线速率，默认 500000 bit/s。 Supported values in bit/s are 10000, 20000, 50000, 100000, 125000, 250000, 500000 (default), 800000 and 1000000.</param>
    /// <param name="defaultNodeId">地址未指定节点时使用的节点号，取值 1 至 127。 Node ID used when absent from the tag address, from 1 to 127.</param>
    /// <param name="dataBits">串口数据位数。 Number of serial data bits.</param>
    /// <param name="parity">串口校验方式。 Serial parity mode.</param>
    /// <param name="stopBits">串口停止位。 Serial stop bits.</param>
    /// <param name="probeNodeOnConnect">连接时是否探测节点。 Whether to probe the node on connect.</param>
    /// <param name="startNodeOnConnect">是否在连接时发送 NMT Start，默认关闭。 Whether to send NMT Start on connect, disabled by default.</param>
    /// <exception cref="ArgumentOutOfRangeException">默认节点号不在 1 至 127 之间或 SLCAN 不支持该速率。 The default node ID is outside 1 through 127 or SLCAN does not support the requested bit rate.</exception>
    /// <returns>已注册的 CANopen 设备。 The registered CANopen device.</returns>
    public PlcDevice AddCanOpen(string name, string portName, int baudRate = 115200, int canBitRate = 500000,
        int defaultNodeId = 1, int dataBits = 8, Parity parity = Parity.None, StopBits stopBits = StopBits.One,
        bool probeNodeOnConnect = true, bool startNodeOnConnect = false)
    {
        if (canBitRate is not (10000 or 20000 or 50000 or 100000 or 125000 or 250000 or 500000 or 800000 or 1000000))
            throw new ArgumentOutOfRangeException(nameof(canBitRate));
        if (defaultNodeId is < 1 or > 127) throw new ArgumentOutOfRangeException(nameof(defaultNodeId));
        return AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.CanOpen, Host = portName, Port = baudRate,
            DataBits = dataBits, SerialParity = parity, SerialStopBits = stopBits,
            DriverOptionsJson = DriverJson(new { canBitRate, defaultNodeId, probeNodeOnConnect, startNodeOnConnect })
        });
    }

    /// <summary>注册通过 UDP 访问的 SNMP 代理。 Registers an SNMP agent accessed over UDP.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">代理地址或主机名。 Agent address or host name.</param>
    /// <param name="port">代理 UDP 端口，默认 161。 Agent UDP port, defaulting to 161.</param>
    /// <param name="version">协议版本，可选 V1、V2c 或 V3。 Protocol version, either V1, V2c or V3.</param>
    /// <param name="community">V1 或 V2c 的团体名。 Community string for V1 or V2c.</param>
    /// <param name="username">V3 用户名。 User name for V3.</param>
    /// <param name="authProtocol">V3 认证算法，如 SHA256，默认 None。 V3 authentication algorithm such as SHA256, defaulting to None.</param>
    /// <param name="authPassword">V3 认证密码。 Authentication password for V3.</param>
    /// <param name="privacyProtocol">V3 隐私算法，如 AES128，默认 None。 V3 privacy algorithm such as AES128, defaulting to None.</param>
    /// <param name="privacyPassword">V3 隐私密码。 Privacy password for V3.</param>
    /// <param name="contextName">V3 上下文名称。 Context name for V3.</param>
    /// <param name="maxOidsPerRequest">单个请求中的 OID 数量上限，取值 1 至 100。 Maximum OIDs per request, from 1 to 100.</param>
    /// <returns>可使用 OID 添加点位的设备。 A registered device for OID tags.</returns>
    public PlcDevice AddSnmp(string name, string ip, int port = 161, string version = "V2c",
        string community = "public", string username = "", string authProtocol = "None", string authPassword = "",
        string privacyProtocol = "None", string privacyPassword = "", string contextName = "", int maxOidsPerRequest = 40) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.Snmp, Host = ip, Port = port, Transport = NetworkTransport.Udp,
            DriverOptionsJson = DriverJson(new
            {
                snmpVersion = version, snmpCommunity = community, snmpUserName = username,
                snmpAuthProtocol = authProtocol, snmpAuthPassword = authPassword,
                snmpPrivacyProtocol = privacyProtocol, snmpPrivacyPassword = privacyPassword,
                snmpContextName = contextName, snmpMaxOidsPerRequest = maxOidsPerRequest
            })
        });

    /// <summary>注册订阅 MQTT 或 Sparkplug B 消息的南向客户端。 Registers a southbound client that subscribes to MQTT or Sparkplug B messages.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="host">MQTT 代理主机名或 IP 地址。 Host name or IP address of the MQTT broker.</param>
    /// <param name="port">代理 TCP 端口，省略时明文用 1883，TLS 用 8883。 Broker TCP port, defaulting to 1883 for plaintext and 8883 for TLS.</param>
    /// <param name="subscribeFilter">订阅主题过滤器，例如 factory/+/data。 Subscription topic filter such as factory/+/data.</param>
    /// <param name="payloadMode">载荷解析方式，可选 Text、Json 或 SparkplugB。 Payload decoding mode, one of Text, Json or SparkplugB.</param>
    /// <param name="clientId">MQTT 客户端标识，留空时自动生成。 MQTT client ID, generated automatically when empty.</param>
    /// <param name="username">代理登录用户名。 Broker user name.</param>
    /// <param name="password">代理登录密码。 Broker password.</param>
    /// <param name="useTls">是否启用 TLS 并校验服务器证书。 Whether to use TLS with server certificate validation.</param>
    /// <param name="qos">写入发布的 QoS 等级，取值 0、1 或 2。 Publish QoS for writes, either 0, 1 or 2.</param>
    /// <param name="maxValueAgeSeconds">缓存值最大有效秒数，0 表示不过期。 Maximum cached value age in seconds, or zero to disable expiration.</param>
    /// <returns>已注册的 MQTT 采集设备。 The registered MQTT acquisition device.</returns>
    public PlcDevice AddMqttSouthbound(string name, string host, int? port = null, string subscribeFilter = "#",
        string payloadMode = "Text", string clientId = "", string username = "", string password = "",
        bool useTls = false, int qos = 0, int maxValueAgeSeconds = 60) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.MqttClient, Host = host, Port = port ?? (useTls ? 8883 : 1883),
            Username = username, Password = password,
            DriverOptionsJson = DriverJson(new
            {
                mqttSubscribeFilter = subscribeFilter, mqttPayloadMode = payloadMode, mqttClientId = clientId,
                mqttUseTls = useTls, mqttQos = qos, mqttMaxValueAgeSeconds = maxValueAgeSeconds
            })
        });

    /// <summary>在 Windows x64 上注册 DNP3 TCP 主站及其目标从站。 Registers a DNP3 TCP master and its target outstation on Windows x64.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">目标从站地址。 Target outstation address.</param>
    /// <param name="port">目标 TCP 端口，默认 20000。 Target TCP port, defaulting to 20000.</param>
    /// <param name="localAddress">主站链路地址，默认为 1。 Master link address, defaulting to 1.</param>
    /// <param name="remoteAddress">从站链路地址，默认为 1024。 Outstation link address, defaulting to 1024.</param>
    /// <param name="selectBeforeOperate">控制命令是否先选择后执行，默认开启。 Whether to select before operating a control, enabled by default.</param>
    /// <param name="enableUnsolicited">是否接收非请求事件。 Whether to enable unsolicited events.</param>
    /// <param name="eventScanIntervalSeconds">事件扫描周期，单位为秒。 Event scan interval in seconds.</param>
    /// <param name="integrityScanIntervalSeconds">完整性扫描周期，单位为秒。 Integrity scan interval in seconds.</param>
    /// <param name="timeSyncMode">对时模式，可选 None、LAN 或 NonLAN。 Time synchronization mode, one of None, LAN or NonLAN.</param>
    /// <returns>已注册的 DNP3 设备。 The registered DNP3 device.</returns>
    public PlcDevice AddDnp3(string name, string ip, int port = 20000, ushort localAddress = 1,
        ushort remoteAddress = 1024, bool selectBeforeOperate = true, bool enableUnsolicited = true,
        int eventScanIntervalSeconds = 5, int integrityScanIntervalSeconds = 900, string timeSyncMode = "None") =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.Dnp3, Host = ip, Port = port,
            DriverOptionsJson = DriverJson(new
            {
                dnp3LocalAddress = localAddress, dnp3RemoteAddress = remoteAddress,
                dnp3SelectBeforeOperate = selectBeforeOperate, dnp3EnableUnsolicited = enableUnsolicited,
                dnp3EventScanIntervalSeconds = eventScanIntervalSeconds,
                dnp3IntegrityScanIntervalSeconds = integrityScanIntervalSeconds, dnp3TimeSyncMode = timeSyncMode
            })
        });

    /// <summary>通过透明 TCP 网关注册 DL/T 645-2007 仪表，表号和数据标识在标签地址中指定。 Registers a DL/T 645-2007 meter through a transparent TCP gateway. Tag addresses include the meter and data identifiers.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">仪表网关的主机名或 IP 地址。 Meter gateway host name or IP address.</param>
    /// <param name="port">网关 TCP 端口，默认 4001。 Gateway TCP port, defaulting to 4001.</param>
    /// <returns>已注册的仪表，标签地址示例为 DLT645:000000000001:00010000。 The registered meter, accepting tag addresses such as DLT645:000000000001:00010000.</returns>
    public PlcDevice AddDlt6452007(string name, string ip, int port = 4001) =>
        AddNetwork(name, PlcProtocol.Dlt6452007, ip, port);

    /// <summary>通过透明 TCP 网关注册 CJ/T 188-2004 仪表，表号和数据标识在标签地址中指定。 Registers a CJ/T 188-2004 meter through a transparent TCP gateway. Tag addresses include the meter and data identifiers.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">仪表网关的主机名或 IP 地址。 Meter gateway host name or IP address.</param>
    /// <param name="port">网关 TCP 端口，默认 4001。 Gateway TCP port, defaulting to 4001.</param>
    /// <returns>已注册的仪表，标签地址示例为 CJ188:10:12345678901234:901F。 The registered meter, accepting tag addresses such as CJ188:10:12345678901234:901F.</returns>
    public PlcDevice AddCjt1882004(string name, string ip, int port = 4001) =>
        AddNetwork(name, PlcProtocol.Cjt1882004, ip, port);

    /// <summary>通过透明 TCP 网关注册 CJ/T 188-2018 仪表，表号和数据标识在标签地址中指定。 Registers a CJ/T 188-2018 meter through a transparent TCP gateway. Tag addresses include the meter and data identifiers.</summary>
    /// <param name="name">当前管理器内唯一的设备名称。 Unique device name within this manager.</param>
    /// <param name="ip">仪表网关的主机名或 IP 地址。 Meter gateway host name or IP address.</param>
    /// <param name="port">网关 TCP 端口，默认 4001。 Gateway TCP port, defaulting to 4001.</param>
    /// <returns>已注册的仪表，标签地址示例为 CJ188-2018:10:12345678901234:901F。 The registered meter, accepting tag addresses such as CJ188-2018:10:12345678901234:901F.</returns>
    public PlcDevice AddCjt1882018(string name, string ip, int port = 4001) =>
        AddNetwork(name, PlcProtocol.Cjt1882018, ip, port);
}
