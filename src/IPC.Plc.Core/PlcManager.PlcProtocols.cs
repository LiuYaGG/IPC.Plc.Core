using System.Text.Json;
using System.Text.Json.Serialization;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.ModbusTcp;

namespace IPC.Plc.Core;

/// <summary>协议报文的传输编码，与标签内的字符串编码无关。 Wire encoding for protocol frames, independent of tag string encoding.</summary>
public enum PlcFrameEncoding
{
    /// <summary>以二进制传输报文。 Transfers binary frames.</summary>
    Binary,
    /// <summary>以 ASCII 字符传输报文。 Transfers frames as ASCII characters.</summary>
    Ascii
}

public sealed partial class PlcManager
{
    private static readonly JsonSerializerOptions DriverJsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static string DriverJson<T>(T options) => JsonSerializer.Serialize(options, DriverJsonOptions);

    private static string FrameCode(PlcFrameEncoding encoding) => encoding switch
    {
        PlcFrameEncoding.Binary => "Binary",
        PlcFrameEncoding.Ascii => "ASCII",
        _ => throw new ArgumentOutOfRangeException(nameof(encoding))
    };

    private PlcDevice AddPlugin(string name, string driverId, string host, int port,
        NetworkTransport transport = NetworkTransport.Tcp, int station = 0, string driverOptionsJson = "",
        PlcWordOrder wordOrder = PlcWordOrder.HighWordFirst, string username = "", string password = "",
        int timeoutMilliseconds = 3000) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.Plugin, DriverId = driverId, Host = host, Port = port,
            Transport = transport, Rack = station, WordOrder = wordOrder, DriverOptionsJson = driverOptionsJson,
            Username = username, Password = password, TimeoutMilliseconds = timeoutMilliseconds
        });

    /// <summary>按 CPU 系列注册西门子 S7，支持指定 TSAP 和时间格式。 Registers an S7 CPU by family with optional TSAP and timestamp format.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 的 IP 地址或主机名。 PLC address or host name.</param>
    /// <param name="controllerProfile">CPU 系列，如 S7-1200、S7-1500、S7-300、S7-400、S7-200 SMART 或 LOGO!。 CPU family, for example S7-1500.</param>
    /// <param name="port">ISO-on-TCP 端口，默认 102。 ISO-on-TCP port, default 102.</param>
    /// <param name="rack">机架号 0 至 7。 Rack number from 0 to 7.</param>
    /// <param name="slot">CPU 槽号 0 至 31。 CPU slot from 0 to 31.</param>
    /// <param name="connectionType">由机架和槽号计算 TSAP 时使用 PG、OP 或 Basic。 PG, OP or Basic for rack/slot addressing.</param>
    /// <param name="dateTimeFormat">Auto 按 CPU 选择，或指定 DT、DTL。 Auto selects by CPU, or specify DT or DTL.</param>
    /// <param name="remoteTsap">指定远端 TSAP 后改用自定义地址，例如 0x0101。 A remote TSAP such as 0x0101 overrides rack/slot addressing.</param>
    /// <param name="localTsap">本地 TSAP，默认 0x0100。 Local TSAP, default 0x0100.</param>
    /// <returns>已注册的西门子设备。 The registered Siemens device.</returns>
    public PlcDevice AddSiemensS7(string name, string ip, string controllerProfile, int port = 102,
        int rack = 0, int slot = 1, string connectionType = "PG", string dateTimeFormat = "Auto",
        ushort? remoteTsap = null, ushort localTsap = 0x0100) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.SiemensS7, Host = ip, Port = port, Rack = rack, Slot = slot,
            DriverOptionsJson = DriverJson(new
            {
                controllerProfile, DateTimeFormat = dateTimeFormat, s7ConnectionType = connectionType,
                s7TsapMode = remoteTsap.HasValue ? "Custom" : "RackSlot", s7RemoteTsap = remoteTsap, s7LocalTsap = localTsap
            })
        });

    /// <summary>按控制器类型和路由注册罗克韦尔 CIP 设备。 Registers a Rockwell CIP device with a controller profile and routing.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">控制器或网关地址。 Controller or gateway address.</param>
    /// <param name="controllerProfile">控制器类型，支持 Logix、Micro800 或 Generic。 Controller profile, Logix, Micro800 or Generic.</param>
    /// <param name="port">EtherNet/IP 端口，默认 44818。 EtherNet/IP port, default 44818.</param>
    /// <param name="slot">使用背板路由时的 CPU 槽号。 CPU slot for backplane routing.</param>
    /// <param name="controllerFamily">Logix 系列，如 5580，决定时间类型支持。 Logix family such as 5580, used for time type support.</param>
    /// <param name="firmwareMajor">固件主版本，0 表示未指定。 Major firmware version, or zero if unspecified.</param>
    /// <param name="routeMode">Slot、Direct 或 Custom，提供路径时默认为 Custom，否则由控制器类型决定。 Slot, Direct or Custom. Defaults to Custom with a path or the profile setting otherwise.</param>
    /// <param name="routePath">自定义路由路径，例如 1,0/2,192.168.1.20。 Custom CIP path such as 1,0/2,192.168.1.20.</param>
    /// <param name="byteType">字节对应的 CIP 类型 BYTE、SINT 或 USINT。 Wire type for bytes, BYTE, SINT or USINT.</param>
    /// <returns>已注册的 CIP 设备。 The registered CIP device.</returns>
    public PlcDevice AddRockwellCip(string name, string ip, string controllerProfile, int port = 44818,
        int slot = 0, string controllerFamily = "Auto", byte firmwareMajor = 0,
        string? routeMode = null, string? routePath = null, string byteType = "BYTE") =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.RockwellCip, Host = ip, Port = port, Slot = slot,
            DriverOptionsJson = DriverJson(new
            {
                controllerProfile, ControllerFamily = controllerFamily, FirmwareMajor = firmwareMajor,
                cipRouteMode = routeMode ?? (string.IsNullOrWhiteSpace(routePath) ? null : "Custom"),
                cipRoutePath = routePath, cipByteType = byteType
            })
        });

    /// <summary>按字序和节点路由注册欧姆龙 FINS。 Registers an Omron FINS device with word order and node routing.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 地址。 PLC address.</param>
    /// <param name="wordOrder">寄存器字序，支持 ABCD、BADC、CDAB、DCBA。 Register byte and word order.</param>
    /// <param name="port">FINS 端口，默认 9600。 FINS port, default 9600.</param>
    /// <param name="transport">采用 TCP 或 UDP，默认 TCP。 Transport, TCP by default or UDP.</param>
    /// <param name="sourceNode">源节点号，0 表示自动。 Source node, zero for automatic selection.</param>
    /// <param name="destinationNode">目标节点号，0 表示自动。 Destination node, zero for automatic selection.</param>
    /// <param name="controllerProfile">控制器系列 Auto、CS/CJ/CP 或 NJ/NX。 Controller family, Auto, CS/CJ/CP or NJ/NX.</param>
    /// <param name="stringEncoding">标签字符串编码，例如 UTF-8。 Tag string encoding such as UTF-8.</param>
    /// <param name="network">目标网络号 0 至 127。 Destination network number from 0 to 127.</param>
    /// <param name="destinationUnit">目标单元号 0 至 254。 Destination unit number from 0 to 254.</param>
    /// <returns>已注册的欧姆龙设备。 The registered Omron device.</returns>
    public PlcDevice AddOmronFins(string name, string ip, PlcWordOrder wordOrder, int port = 9600,
        NetworkTransport transport = NetworkTransport.Tcp, byte sourceNode = 0, byte destinationNode = 0,
        string controllerProfile = "Auto", string stringEncoding = "Default", byte network = 0, byte destinationUnit = 0)
    {
        if (sourceNode == 255) throw new ArgumentOutOfRangeException(nameof(sourceNode));
        if (destinationNode == 255) throw new ArgumentOutOfRangeException(nameof(destinationNode));
        if (network > 127) throw new ArgumentOutOfRangeException(nameof(network));
        if (destinationUnit == 255) throw new ArgumentOutOfRangeException(nameof(destinationUnit));
        return AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.OmronFins, Host = ip, Port = port, Transport = transport, WordOrder = wordOrder,
            Rack = network, Slot = destinationUnit,
            DriverOptionsJson = DriverJson(new { controllerProfile, stringEncoding, sourceNode, destinationNode })
        });
    }

    /// <summary>注册三菱 MC 1E 设备。 Registers a Mitsubishi MC 1E device.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 地址。 PLC address.</param>
    /// <param name="port">MC 端口，默认 5001。 MC port, default 5001.</param>
    /// <param name="transport">采用 TCP 或 UDP，默认 TCP。 Transport, TCP by default or UDP.</param>
    /// <param name="encoding">报文格式，默认二进制，支持 ASCII。 Frame format, binary by default or ASCII.</param>
    /// <param name="controllerProfile">控制器系列，A 或 Q兼容1E 使用十六进制 X/Y 地址，其余使用八进制。 CPU family, A and Q兼容1E select hexadecimal X/Y addressing, otherwise octal.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered MC 1E device.</returns>
    public PlcDevice AddMitsubishiMc1E(string name, string ip, int port = 5001,
        NetworkTransport transport = NetworkTransport.Tcp, PlcFrameEncoding encoding = PlcFrameEncoding.Binary,
        string controllerProfile = "A/FX3", string stringEncoding = "Default") =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.MitsubishiMc1E, Host = ip, Port = port, Transport = transport,
            DriverOptionsJson = DriverJson(new { controllerProfile, mcDataCode = FrameCode(encoding), stringEncoding })
        });

    /// <summary>注册三菱 MC 3E 设备并指定报文编码和目标路由。 Registers a Mitsubishi MC 3E device with frame encoding and routing.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 地址。 PLC address.</param>
    /// <param name="port">MC 端口，默认 5001。 MC port, default 5001.</param>
    /// <param name="transport">采用 TCP 或 UDP，默认 TCP。 Transport, TCP by default or UDP.</param>
    /// <param name="encoding">报文格式，默认二进制，支持 ASCII。 Frame format, binary by default or ASCII.</param>
    /// <param name="networkNumber">目标网络号，默认 0。 Destination network number, default 0.</param>
    /// <param name="pcNumber">目标 PC 编号，默认 255。 Destination PC number, default 255.</param>
    /// <param name="moduleIoNumber">目标模块 I/O 编号，默认 1023。 Destination module I/O number, default 1023.</param>
    /// <param name="stationNumber">目标站号，默认 0。 Destination station number, default 0.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered MC 3E device.</returns>
    public PlcDevice AddMitsubishiMc3E(string name, string ip, int port = 5001,
        NetworkTransport transport = NetworkTransport.Tcp, PlcFrameEncoding encoding = PlcFrameEncoding.Binary,
        byte networkNumber = 0, byte pcNumber = 0xFF, ushort moduleIoNumber = 0x03FF,
        byte stationNumber = 0, string stringEncoding = "Default") =>
        AddMcFrame(name, ip, port, transport, "3E", encoding, networkNumber, pcNumber,
            moduleIoNumber, stationNumber, stringEncoding);

    /// <summary>注册三菱 MC 4E 设备并指定报文编码和目标路由。 Registers a Mitsubishi MC 4E device with frame encoding and routing.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 地址。 PLC address.</param>
    /// <param name="port">MC 端口，默认 5001。 MC port, default 5001.</param>
    /// <param name="transport">采用 TCP 或 UDP，默认 TCP。 Transport, TCP by default or UDP.</param>
    /// <param name="encoding">报文格式，默认二进制，支持 ASCII。 Frame format, binary by default or ASCII.</param>
    /// <param name="networkNumber">目标网络号，默认 0。 Destination network number, default 0.</param>
    /// <param name="pcNumber">目标 PC 编号，默认 255。 Destination PC number, default 255.</param>
    /// <param name="moduleIoNumber">目标模块 I/O 编号，默认 1023。 Destination module I/O number, default 1023.</param>
    /// <param name="stationNumber">目标站号，默认 0。 Destination station number, default 0.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered MC 4E device.</returns>
    public PlcDevice AddMitsubishiMc4E(string name, string ip, int port = 5001,
        NetworkTransport transport = NetworkTransport.Tcp, PlcFrameEncoding encoding = PlcFrameEncoding.Binary,
        byte networkNumber = 0, byte pcNumber = 0xFF, ushort moduleIoNumber = 0x03FF,
        byte stationNumber = 0, string stringEncoding = "Default") =>
        AddMcFrame(name, ip, port, transport, "4E", encoding, networkNumber, pcNumber,
            moduleIoNumber, stationNumber, stringEncoding);

    private PlcDevice AddMcFrame(string name, string ip, int port, NetworkTransport transport,
        string mcFrameType, PlcFrameEncoding encoding, byte networkNumber, byte pcNumber,
        ushort moduleIoNumber, byte stationNumber, string stringEncoding) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.MitsubishiMc, Host = ip, Port = port, Transport = transport,
            Rack = networkNumber, Slot = stationNumber,
            DriverOptionsJson = DriverJson(new
            {
                mcFrameType, mcDataCode = FrameCode(encoding), pcNumber, moduleIoNumber, stringEncoding
            })
        });

    /// <summary>按字序和字符串编码注册 Modbus TCP 设备。 Registers a Modbus TCP device with register order and string encoding.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 地址。 PLC address.</param>
    /// <param name="wordOrder">寄存器字序，支持 ABCD、BADC、CDAB、DCBA。 Register byte and word order.</param>
    /// <param name="port">Modbus 端口，默认 502。 Modbus port, default 502.</param>
    /// <param name="unitId">Modbus 单元标识，取值 0 至 255。 Modbus unit identifier from 0 to 255.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered Modbus device.</returns>
    public PlcDevice AddModbusTcp(string name, string ip, PlcWordOrder wordOrder, int port = 502,
        byte unitId = 1, string stringEncoding = "Default") =>
        AddModbus(name, ip, port, unitId, NetworkTransport.Tcp, wordOrder, stringEncoding);

    /// <summary>按字序和字符串编码注册 Modbus UDP 设备。 Registers a Modbus UDP device with register order and string encoding.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="ip">PLC 地址。 PLC address.</param>
    /// <param name="wordOrder">寄存器字序，支持 ABCD、BADC、CDAB、DCBA。 Register byte and word order.</param>
    /// <param name="port">Modbus 端口，默认 502。 Modbus port, default 502.</param>
    /// <param name="unitId">Modbus 单元标识，取值 0 至 255。 Modbus unit identifier from 0 to 255.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered Modbus device.</returns>
    public PlcDevice AddModbusUdp(string name, string ip, PlcWordOrder wordOrder, int port = 502,
        byte unitId = 1, string stringEncoding = "Default") =>
        AddModbus(name, ip, port, unitId, NetworkTransport.Udp, wordOrder, stringEncoding);

    /// <summary>注册 Modbus RTU 串口设备，默认 9600 8N1。 Registers a Modbus RTU serial device, defaulting to 9600 8N1.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="portName">串口名称，如 COM3 或 /dev/ttyUSB0。 Serial port name, for example COM3 or /dev/ttyUSB0.</param>
    /// <param name="baudRate">波特率，默认 9600。 Baud rate, default 9600.</param>
    /// <param name="slaveId">从站地址 1 至 247。 Slave address from 1 to 247.</param>
    /// <param name="dataBits">数据位数。 Number of data bits.</param>
    /// <param name="parity">串口校验方式。 Serial parity.</param>
    /// <param name="stopBits">串口停止位数。 Serial stop bits.</param>
    /// <param name="wordOrder">寄存器字序，支持 ABCD、BADC、CDAB、DCBA。 Register byte and word order.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered Modbus RTU device.</returns>
    public PlcDevice AddModbusRtu(string name, string portName, int baudRate = 9600, byte slaveId = 1,
        int dataBits = 8, Parity parity = Parity.None, StopBits stopBits = StopBits.One,
        PlcWordOrder wordOrder = PlcWordOrder.ABCD, string stringEncoding = "Default") =>
        AddSerial(name, PlcProtocol.ModbusRtu, portName, baudRate, slaveId, dataBits, parity, stopBits,
            wordOrder, stringEncoding);

    /// <summary>注册 Modbus ASCII 串口设备，默认 9600 7E1。 Registers a Modbus ASCII serial device, defaulting to 9600 7E1.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="portName">串口名称，如 COM3 或 /dev/ttyUSB0。 Serial port name, for example COM3 or /dev/ttyUSB0.</param>
    /// <param name="baudRate">波特率，默认 9600。 Baud rate, default 9600.</param>
    /// <param name="slaveId">从站地址 1 至 247。 Slave address from 1 to 247.</param>
    /// <param name="dataBits">数据位数。 Number of data bits.</param>
    /// <param name="parity">串口校验方式。 Serial parity.</param>
    /// <param name="stopBits">串口停止位数。 Serial stop bits.</param>
    /// <param name="wordOrder">寄存器字序，支持 ABCD、BADC、CDAB、DCBA。 Register byte and word order.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered Modbus ASCII device.</returns>
    public PlcDevice AddModbusAscii(string name, string portName, int baudRate = 9600, byte slaveId = 1,
        int dataBits = 7, Parity parity = Parity.Even, StopBits stopBits = StopBits.One,
        PlcWordOrder wordOrder = PlcWordOrder.ABCD, string stringEncoding = "Default") =>
        AddSerial(name, PlcProtocol.ModbusAscii, portName, baudRate, slaveId, dataBits, parity, stopBits,
            wordOrder, stringEncoding);

    /// <summary>注册三菱 FX 串口设备，默认 9600 8N1。 Registers a Mitsubishi FX serial device, defaulting to 9600 8N1.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="portName">串口名称，如 COM3 或 /dev/ttyUSB0。 Serial port name, for example COM3 or /dev/ttyUSB0.</param>
    /// <param name="baudRate">波特率，默认 9600。 Baud rate, default 9600.</param>
    /// <param name="dataBits">数据位数。 Number of data bits.</param>
    /// <param name="parity">串口校验方式。 Serial parity.</param>
    /// <param name="stopBits">串口停止位数。 Serial stop bits.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered Mitsubishi FX device.</returns>
    public PlcDevice AddMitsubishiFxSerial(string name, string portName, int baudRate = 9600,
        int dataBits = 8, Parity parity = Parity.None, StopBits stopBits = StopBits.One,
        string stringEncoding = "Default") =>
        AddSerial(name, PlcProtocol.MitsubishiSerial, portName, baudRate, 0, dataBits, parity, stopBits,
            PlcWordOrder.HighWordFirst, stringEncoding);

    /// <summary>注册三菱 Q/L 串口设备，默认 9600 8N1。 Registers a Mitsubishi Q/L serial device, defaulting to 9600 8N1.</summary>
    /// <param name="name">设备名称。 Device name.</param>
    /// <param name="portName">串口名称，如 COM3 或 /dev/ttyUSB0。 Serial port name, for example COM3 or /dev/ttyUSB0.</param>
    /// <param name="baudRate">波特率，默认 9600。 Baud rate, default 9600.</param>
    /// <param name="station">Q/L 站号 0 至 31。 Q/L station number from 0 to 31.</param>
    /// <param name="dataBits">数据位数。 Number of data bits.</param>
    /// <param name="parity">串口校验方式。 Serial parity.</param>
    /// <param name="stopBits">串口停止位数。 Serial stop bits.</param>
    /// <param name="stringEncoding">寄存器字符串编码，默认 ASCII，也支持 UTF-8、Latin1 或 GB18030。 Register string encoding, ASCII by default, with UTF-8, Latin1 and GB18030 available.</param>
    /// <returns>已注册的设备。 The registered Mitsubishi Q/L device.</returns>
    public PlcDevice AddMitsubishiQlSerial(string name, string portName, int baudRate = 9600, byte station = 0,
        int dataBits = 8, Parity parity = Parity.None, StopBits stopBits = StopBits.One,
        string stringEncoding = "Default") =>
        AddSerial(name, PlcProtocol.MitsubishiQlSerial, portName, baudRate, station, dataBits, parity, stopBits,
            PlcWordOrder.HighWordFirst, stringEncoding);

    private PlcDevice AddSerial(string name, PlcProtocol protocol, string portName, int baudRate,
        int station, int dataBits, Parity parity, StopBits stopBits, PlcWordOrder wordOrder, string stringEncoding)
    {
        if (protocol is PlcProtocol.ModbusRtu or PlcProtocol.ModbusAscii)
            ModbusDriverOptions.ValidateSlaveId(station);
        if (protocol == PlcProtocol.MitsubishiQlSerial && station is < 0 or > 31)
            throw new ArgumentOutOfRangeException(nameof(station));
        return AddDevice(name, new PlcConnectionOptions
        {
            Protocol = protocol, Host = portName, Port = baudRate, Rack = station,
            DataBits = dataBits, SerialParity = parity, SerialStopBits = stopBits, WordOrder = wordOrder,
            DriverOptionsJson = DriverJson(new { stringEncoding })
        });
    }
}
