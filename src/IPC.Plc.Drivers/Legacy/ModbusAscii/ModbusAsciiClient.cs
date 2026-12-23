#nullable disable warnings
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.ModbusRtu;

namespace IPC.Plc.Communication.ModbusAscii
{
    /// <summary>通过 Modbus ASCII 读写设备数据。 Reads and writes device data over Modbus ASCII.</summary>
    public sealed class ModbusAsciiClient : ModbusRtuClient
    {
        /// <summary>使用指定的连接参数初始化 Modbus ASCII 客户端。 Initializes the Modbus ASCII client with the supplied connection settings.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        public ModbusAsciiClient(PlcConnectionOptions options)
            : base(options, PlcProtocol.ModbusAscii)
        {
        }
    }
}
