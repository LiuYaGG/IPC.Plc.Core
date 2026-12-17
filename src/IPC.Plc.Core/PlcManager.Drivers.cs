using IPC.Plc.Communication.Core;

namespace IPC.Plc.Core;

public sealed partial class PlcManager
{
    public PlcDevice AddSiemensS7(string name, string ip, int port = 102, int rack = 0, int slot = 1) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.SiemensS7, Host = ip, Port = port, Rack = rack, Slot = slot
        });

    public PlcDevice AddMitsubishiMc(string name, string ip, int port = 5001) =>
        AddNetwork(name, PlcProtocol.MitsubishiMc, ip, port);

    public PlcDevice AddOmronFins(string name, string ip, int port = 9600, NetworkTransport transport = NetworkTransport.Tcp) =>
        AddNetwork(name, PlcProtocol.OmronFins, ip, port, transport);

    public PlcDevice AddRockwellCip(string name, string ip, int port = 44818, int slot = 0) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = PlcProtocol.RockwellCip, Host = ip, Port = port, Slot = slot
        });

    public PlcDevice AddModbusTcp(string name, string ip, int port = 502, byte unitId = 1) =>
        AddModbus(name, ip, port, unitId, NetworkTransport.Tcp);

    public PlcDevice AddModbusUdp(string name, string ip, int port = 502, byte unitId = 1) =>
        AddModbus(name, ip, port, unitId, NetworkTransport.Udp);

    public PlcDevice AddKeyenceKv(string name, string ip, int port = 8501) =>
        AddDevice(name, "native.keyence-kv", ip, port);

    public PlcDevice AddVirtualPlc(string name) => AddNetwork(name, PlcProtocol.VirtualPlc, name, 0);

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

    private PlcDevice AddModbus(string name, string host, int port, byte unitId, NetworkTransport transport) =>
        AddDevice(name, new PlcConnectionOptions
        {
            Protocol = transport == NetworkTransport.Tcp ? PlcProtocol.ModbusTcp : PlcProtocol.ModbusUdp,
            Host = host, Port = port, Transport = transport, Rack = unitId,
            DriverOptionsJson = "{\"modbusUnitId\":" + unitId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}"
        });
}
