/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：Parity
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Core
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
namespace IPC.Plc.Communication.Core
{
    /// <summary>串口的校验位模式。 Parity mode for a serial connection.</summary>
    public enum Parity
    {
        /// <summary>不使用校验位。 Disables the parity bit.</summary>
        None,
        /// <summary>使用奇校验。 Uses odd parity.</summary>
        Odd,
        /// <summary>使用偶校验。 Uses even parity.</summary>
        Even,
        /// <summary>校验位始终为 1。 Sets the parity bit to one.</summary>
        Mark,
        /// <summary>校验位始终为 0。 Sets the parity bit to zero.</summary>
        Space
    }

    /// <summary>串口每帧末尾的停止位数。 Number of stop bits at the end of a serial frame.</summary>
    public enum StopBits
    {
        /// <summary>未指定停止位，部分串口驱动不接受此值。 No stop bit specified. Some serial drivers reject this setting.</summary>
        None,
        /// <summary>使用一个停止位。 Uses one stop bit.</summary>
        One,
        /// <summary>使用两个停止位。 Uses two stop bits.</summary>
        Two,
        /// <summary>使用一个半停止位。 Uses one and a half stop bits.</summary>
        OnePointFive
    }

    
    
    
    
    
    
    
    
    
    /// <summary>设备连接、路由、串口及协议专用配置。 Device connection, routing, serial and protocol-specific settings.</summary>
    public sealed class PlcConnectionOptions
    {
        /// <summary>创建一份可独立修改的连接配置副本。 Creates an independently editable copy of the connection settings.</summary>
        public PlcConnectionOptions Copy() => (PlcConnectionOptions)MemberwiseClone();

        /// <summary>创建默认使用 Rockwell CIP、TCP 和 3000 毫秒超时的连接配置。 Creates settings with Rockwell CIP, TCP and a 3000 ms timeout by default.</summary>
        public PlcConnectionOptions()
        {
            Protocol = PlcProtocol.RockwellCip;
            Host = string.Empty;
            TimeoutMilliseconds = 3000;
            WordOrder = PlcWordOrder.HighWordFirst;
            Transport = NetworkTransport.Tcp;
            DataBits = 8;
            SerialParity = Parity.None;
            SerialStopBits = StopBits.One;
            Username = string.Empty;
            Password = string.Empty;
            OpcUaSecurityPolicy = "None";
            OpcUaMessageSecurityMode = "None";
            OpcUaAutoTrustServerCertificate = false;
            OpcDaServerProgId = string.Empty;
            OpcDaGroupName = "IPC";
            DriverId = string.Empty;
            DriverOptionsJson = string.Empty;
        }

        /// <summary>选择设备通信协议，默认为 Rockwell CIP。 Selects the device protocol, defaulting to Rockwell CIP.</summary>
        public PlcProtocol Protocol { get; set; }
        /// <summary>目标主机名或地址，串口驱动填写串口名，OPC UA 可填写端点地址。 Target host or address. Use a port name for serial drivers or an endpoint URL for OPC UA.</summary>
        public string Host { get; set; }
        private int? _port;
        /// <summary>网络端口或串口波特率。本属性未赋值时 ADS 返回 48898，其他协议返回 44818，请按驱动设置。 Network port or serial baud rate. When unset this property returns 48898 for ADS and 44818 otherwise. Set it for the selected driver.</summary>
        public int Port
        {
            get => _port ?? (Protocol == PlcProtocol.BeckhoffAds ||
                string.Equals(DriverId, "legacy.beckhoff-ads", StringComparison.OrdinalIgnoreCase) ? 48898 : 44818);
            set => _port = value;
        }
        // An omitted Modbus station defaults to one. Explicit zero must not silently target station one.
        private int? _rack;
        /// <summary>机架号，Modbus 使用此字段作为站号。Modbus 未指定时取 1，显式设置的 0 会保留。 Rack number, also used as the Modbus station ID. An omitted Modbus ID defaults to 1 and an explicit zero is preserved.</summary>
        public int Rack
        {
            get => _rack ?? (UsesModbusStation() ? 1 : 0);
            set => _rack = value;
        }

        private bool UsesModbusStation() =>
            Protocol is PlcProtocol.ModbusTcp or PlcProtocol.ModbusUdp or PlcProtocol.ModbusRtu or PlcProtocol.ModbusAscii ||
            string.Equals(DriverId, "builtin.modbus-tcp", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(DriverId, "builtin.modbus-udp", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(DriverId, "legacy.modbus-rtu", System.StringComparison.OrdinalIgnoreCase) ||
            string.Equals(DriverId, "legacy.modbus-ascii", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>控制器所在槽位，用于 S7 寻址或 CIP 背板路由。 Controller slot for S7 addressing or CIP backplane routing.</summary>
        public int Slot { get; set; }
        /// <summary>通信超时，单位为毫秒，默认 3000。 Communication timeout in milliseconds, default 3000.</summary>
        public int TimeoutMilliseconds { get; set; }
        /// <summary>寄存器数值的字序与字节顺序，默认高字在前。 Word and byte order for register values, defaulting to high word first.</summary>
        public PlcWordOrder WordOrder { get; set; }
        /// <summary>网络传输方式，默认为 TCP。 Network transport, defaulting to TCP.</summary>
        public NetworkTransport Transport { get; set; }
        /// <summary>每个串口字符的数据位数，默认 8。 Number of data bits per serial character, default 8.</summary>
        public int DataBits { get; set; }
        /// <summary>串口校验方式，默认无校验。 Serial parity, disabled by default.</summary>
        public Parity SerialParity { get; set; }
        /// <summary>串口停止位数，默认一位。 Serial stop bits, defaulting to one.</summary>
        public StopBits SerialStopBits { get; set; }
        /// <summary>设备或服务器认证使用的用户名。 User name for device or server authentication.</summary>
        public string Username { get; set; }
        /// <summary>与用户名配套的认证密码，请勿写入日志。 Password used with the user name. Keep it out of logs.</summary>
        public string Password { get; set; }
        /// <summary>OPC UA 端点的安全策略，默认为 None。 OPC UA endpoint security policy, defaulting to None.</summary>
        public string OpcUaSecurityPolicy { get; set; }
        /// <summary>OPC UA 消息的签名和加密模式，默认为 None。 OPC UA message signing and encryption mode, defaulting to None.</summary>
        public string OpcUaMessageSecurityMode { get; set; }
        /// <summary>是否自动信任 OPC UA 服务端证书，默认关闭。 Controls automatic trust of OPC UA server certificates, disabled by default.</summary>
        public bool OpcUaAutoTrustServerCertificate { get; set; }
        /// <summary>启用后将零偏移字符串作为标量读写，省略 IndexRange，并允许清空。 Treats zero-offset strings as scalars, omits IndexRange and allows clearing the value.</summary>
        public bool OpcUaScalarStrings { get; set; }
        /// <summary>旧桌面工程的 CertificateStores/Client 绝对路径，留空时沿用 SDK 证书目录及应用身份。 Absolute path to the desktop project's CertificateStores/Client directory. Leave empty for the SDK certificate store and application identity.</summary>
        public string OpcUaDesktopCertificateStore { get; set; } = string.Empty;
        /// <summary>OPC UA 监视项的通知队列容量，默认 16 条，采集引擎将其限制在 1 至 1024 之间。 OPC UA notification queue capacity per monitored item, default 16. The polling engine limits it to 1 through 1024.</summary>
        public int OpcUaQueueSize { get; set; } = 16;
        /// <summary>OPC DA 服务器的 COM 程序标识。 COM programmatic identifier of the OPC DA server.</summary>
        public string OpcDaServerProgId { get; set; }
        /// <summary>OPC DA 客户端组名，默认为 IPC。 OPC DA client group name, defaulting to IPC.</summary>
        public string OpcDaGroupName { get; set; }
        /// <summary>指定驱动的注册标识，用于区分相同协议下的实现。 Registered driver identifier used to select among implementations of the same protocol.</summary>
        public string DriverId { get; set; }
        /// <summary>驱动专用选项的 JSON 对象文本，例如控制器型号、路由或字符串编码。 JSON object containing driver settings such as controller model, routing or string encoding.</summary>
        public string DriverOptionsJson { get; set; }
    }
}
