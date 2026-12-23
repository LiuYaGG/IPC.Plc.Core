using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.ModbusTcp;

namespace IPC.Plc.Communication.ModbusUdp;

/// <summary>每个 UDP 数据报携带一个完整的 Modbus IP 报文，包括 MBAP 头和 PDU。 Carries one complete Modbus IP frame, including the MBAP header and PDU, per UDP datagram.</summary>
public sealed class ModbusUdpClient : ModbusTcpClient
{
    /// <summary>创建面向指定 UDP 端点的 Modbus 客户端。 Creates a Modbus client for the specified UDP endpoint.</summary>
    /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
    public ModbusUdpClient(PlcConnectionOptions options) : base(options, PlcProtocol.ModbusUdp) { }
}
