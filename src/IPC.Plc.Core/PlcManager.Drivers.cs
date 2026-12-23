using IPC.Plc.Communication.Core;

namespace IPC.Plc.Core;

public sealed partial class PlcManager
{
    /// <summary>注册西门子 S7 设备。 Registers a Siemens S7 device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 102。 The device port, defaulting to 102.</param>
    /// <param name="rack">机架号，默认为 0。 The rack number, defaulting to 0.</param>
    /// <param name="slot">CPU 槽号，默认为 1。 The CPU slot number, defaulting to 1.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddSiemensS7(string name, string ip, int port = 102, int rack = 0, int slot = 1) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.SiemensS7, Host = ip, Port = port, Rack = rack, Slot = slot
        });

    /// <summary>注册三菱 MC 设备。 Registers a Mitsubishi MC device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 5001。 The device port, defaulting to 5001.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddMitsubishiMc(string name, string ip, int port = 5001) =>
        AddNetwork(name, PlcProtocol.MitsubishiMc, ip, port);

    /// <summary>注册欧姆龙 FINS 设备。 Registers an Omron FINS device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 9600。 The device port, defaulting to 9600.</param>
    /// <param name="transport">传输协议，可选 TCP 或 UDP，默认为 TCP。 The transport, either TCP or UDP. Defaults to TCP.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddOmronFins(string name, string ip, int port = 9600, NetworkTransport transport = NetworkTransport.Tcp) =>
        AddNetwork(name, PlcProtocol.OmronFins, ip, port, transport);

    /// <summary>注册罗克韦尔 CIP 设备。 Registers a Rockwell CIP device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 44818。 The device port, defaulting to 44818.</param>
    /// <param name="slot">目标控制器的槽号，默认为 0。 The destination controller slot, defaulting to 0.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddRockwellCip(string name, string ip, int port = 44818, int slot = 0) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.RockwellCip, Host = ip, Port = port, Slot = slot
        });

    /// <summary>注册 Modbus TCP 设备。 Registers a Modbus TCP device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 502。 The device port, defaulting to 502.</param>
    /// <param name="unitId">Modbus 单元标识，默认为 1。 The Modbus unit identifier, defaulting to 1.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddModbusTcp(string name, string ip, int port = 502, byte unitId = 1) =>
        AddModbus(name, ip, port, unitId, NetworkTransport.Tcp);

    /// <summary>注册 Modbus UDP 设备。 Registers a Modbus UDP device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 502。 The device port, defaulting to 502.</param>
    /// <param name="unitId">Modbus 单元标识，默认为 1。 The Modbus unit identifier, defaulting to 1.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddModbusUdp(string name, string ip, int port = 502, byte unitId = 1) =>
        AddModbus(name, ip, port, unitId, NetworkTransport.Udp);

    /// <summary>注册基恩士 KV 设备。 Registers a Keyence KV device.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="ip">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">设备通信端口，默认为 8501。 The device port, defaulting to 8501.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddKeyenceKv(string name, string ip, int port = 8501) =>
        AddDevice(name, "native.keyence-kv", ip, port);

    /// <summary>注册本地虚拟 PLC，便于离线验证点位读写。 Registers a local virtual PLC for offline tag read and write tests.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    public PlcDevice AddVirtualPlc(string name) => AddNetwork(name, PlcProtocol.VirtualPlc, name, 0);

    /// <summary>按驱动标识和网络参数注册设备。 Registers a device by driver ID and network settings.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="driverId">已注册的驱动标识，例如 native.keyence-kv。 The registered driver ID, such as native.keyence-kv.</param>
    /// <param name="host">设备的 IP 地址或主机名。 The device IP address or host name.</param>
    /// <param name="port">目标设备的通信端口。 The port on the target device.</param>
    /// <param name="transport">传输协议，可选 TCP 或 UDP，默认为 TCP。 The transport, either TCP or UDP. Defaults to TCP.</param>
    /// <param name="driverOptionsJson">驱动专用的 JSON 配置。留空使用驱动默认值。 Driver-specific JSON options. Leave empty to use driver defaults.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称或驱动标识为空，或设备名称已存在。 The device name or driver ID is blank, or the device name is already registered.</exception>
    public PlcDevice AddDevice(string name, string driverId, string host, int port,
        NetworkTransport transport = NetworkTransport.Tcp, string driverOptionsJson = "") =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.Plugin, DriverId = PlcTagCollection.CheckedName(driverId),
            Host = host, Port = port, Transport = transport, DriverOptionsJson = driverOptionsJson
        });

    private PlcDevice AddNetwork(string name, PlcProtocol protocol, string host, int port,
        NetworkTransport transport = NetworkTransport.Tcp) =>
        AddDevice(name, new PlcConnectionOptions { Protocol = protocol, Host = host, Port = port, Transport = transport });

    private PlcDevice AddModbus(string name, string host, int port, byte unitId, NetworkTransport transport,
        PlcWordOrder wordOrder = PlcWordOrder.ABCD, string? stringEncoding = null) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = transport == NetworkTransport.Tcp ? PlcProtocol.ModbusTcp : PlcProtocol.ModbusUdp,
            Host = host, Port = port, Transport = transport, Rack = unitId,
            WordOrder = wordOrder, DriverOptionsJson = DriverJson(new { modbusUnitId = unitId, stringEncoding })
        });
}
