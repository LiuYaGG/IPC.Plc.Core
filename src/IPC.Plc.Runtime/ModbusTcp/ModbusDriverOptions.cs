using System;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.ModbusTcp
{
    /// <summary>配置 Modbus 字序、站号和批量读写限制。 Configures Modbus register order, unit addressing and batch transfer limits.</summary>
    public sealed class ModbusDriverOptions
    {
        /// <summary>批读合并时允许跨过的最大空闲点数，默认为 2，范围为 0 至 64。 Maximum gap in points when merging reads. Defaults to 2 and is limited to 0 through 64.</summary>
        public int MaxBatchGapPoints { get; private set; } = 2;
        internal System.Text.Encoding StringEncoding { get; private set; } = System.Text.Encoding.ASCII;
        /// <summary>驱动显式指定的寄存器格式。为 null 时按连接字序解析。 Explicit register format, or null to use the connection’s word order.</summary>
        public ModbusDataFormat? DataFormat { get; private set; }
        /// <summary>TCP 或 UDP 的单元标识，范围为 0 至 255。留空时使用原站号。 TCP or UDP unit identifier from 0 to 255. When unset, the legacy station number is used.</summary>
        public byte? UnitId { get; private set; }
        /// <summary>单次请求允许读取的寄存器数上限，默认为 125。 Maximum number of registers read per request, defaulting to 125.</summary>
        public int MaxReadRegisters { get; private set; } = NModbusMasterAdapter.MaxReadRegisters;
        /// <summary>单次请求允许写入的寄存器数上限，默认为 123。 Maximum number of registers written per request, defaulting to 123.</summary>
        public int MaxWriteRegisters { get; private set; } = NModbusMasterAdapter.MaxWriteRegisters;
        /// <summary>单次请求允许读取的位数上限，默认为 2000。 Maximum number of bits read per request, defaulting to 2000.</summary>
        public int MaxReadBits { get; private set; } = NModbusMasterAdapter.MaxReadBits;
        /// <summary>单次请求允许写入的线圈数上限，默认为 1968。 Maximum number of coils written per request, defaulting to 1968.</summary>
        public int MaxWriteBits { get; private set; } = NModbusMasterAdapter.MaxWriteBits;
        /// <summary>是否连单个寄存器也使用多寄存器写入功能码 16。 Whether to use function code 16 even for a single register.</summary>
        public bool UseMultipleRegisterWrite { get; private set; }

        /// <summary>优先使用显式网络单元标识，缺省时校验并采用原站号。 Prefers the explicit network unit ID, otherwise validates and uses the legacy station number.</summary>
        /// <param name="legacyRack">原 Rack 字段中的站号，范围为 1 至 247。 Station number from the legacy Rack field, between 1 and 247.</param>
        /// <returns>请求报文中的单元标识。 The unit ID to include in the request.</returns>
        public byte ResolveNetworkUnitId(int legacyRack) => UnitId ?? ValidateSlaveId(legacyRack);

        /// <summary>校验标准 Modbus 从站号。 Validates a standard Modbus slave address.</summary>
        /// <param name="station">从站号，范围为 1 至 247。 Slave address from 1 to 247.</param>
        /// <returns>校验通过的单字节站号。 The validated one-byte slave address.</returns>
        /// <exception cref="ArgumentOutOfRangeException">站号超出允许范围。 The slave address is out of range.</exception>
        public static byte ValidateSlaveId(int station)
        {
            if (station < 1 || station > 247)
                throw new ArgumentOutOfRangeException(nameof(station), station,
                    "Modbus 站号必须为 1 到 247。TCP/UDP 的扩展 Unit ID 请使用 modbusUnitId 配置。");
            return (byte)station;
        }

        /// <summary>优先使用驱动指定的字序，缺省时从连接配置转换。 Uses the explicit driver format if present, otherwise converts the connection word order.</summary>
        /// <param name="legacyWordOrder">连接参数中的默认字序。 The default word order in the connection settings.</param>
        /// <returns>读写数值时使用的寄存器格式。 The register format for numeric reads and writes.</returns>
        public ModbusDataFormat ResolveDataFormat(PlcWordOrder legacyWordOrder) =>
            DataFormat ?? (legacyWordOrder switch
            {
                PlcWordOrder.ABCD => ModbusDataFormat.ABCD,
                PlcWordOrder.CDAB => ModbusDataFormat.CDAB,
                PlcWordOrder.BADC => ModbusDataFormat.BADC,
                PlcWordOrder.DCBA => ModbusDataFormat.DCBA,
                _ => throw new ArgumentOutOfRangeException(nameof(legacyWordOrder))
            });

        /// <summary>解析通用 Modbus 选项，忽略网络专用参数。 Parses common Modbus options and ignores network-only settings.</summary>
        /// <param name="json">驱动选项 JSON 对象。留空使用默认值。 A JSON object containing driver options. Leave empty to use defaults.</param>
        /// <returns>通用驱动选项。 The common driver options.</returns>
        public static ModbusDriverOptions Parse(string? json) => Parse(json, network: false);
        /// <summary>解析 Modbus TCP 或 UDP 的驱动参数并校验单帧限制。 Parses Modbus TCP or UDP driver options and validates per-frame limits.</summary>
        /// <param name="json">驱动选项 JSON 对象。留空使用默认值。 A JSON object containing driver options. Leave empty to use defaults.</param>
        /// <returns>包含网络参数的驱动配置。 Driver settings including network options.</returns>
        /// <exception cref="ArgumentException">JSON 格式或选项值无效。 The JSON or an option value is invalid.</exception>
        public static ModbusDriverOptions ParseNetwork(string? json) => Parse(json, network: true);

        private static ModbusDriverOptions Parse(string? json, bool network)
        {
            ModbusDriverOptions options = new ModbusDriverOptions();
            if (string.IsNullOrWhiteSpace(json))
                return options;

            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new ArgumentException("Modbus driver options must be a JSON object.");
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    switch (property.Name.ToLowerInvariant())
                    {
                        case "maxbatchgappoints":
                            if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int gap))
                                options.MaxBatchGapPoints = Math.Clamp(gap, 0, 64);
                            break;
                        case "stringencoding":
                            options.StringEncoding = PlcStringEncoding.ResolveJson(json, System.Text.Encoding.ASCII);
                            break;
                        case "modbusdataformat":
                            if (property.Value.ValueKind != JsonValueKind.String ||
                                !Enum.TryParse<ModbusDataFormat>(property.Value.GetString(), true, out var format) || !Enum.IsDefined(format))
                                throw new ArgumentException("Modbus data format must be ABCD, BADC, CDAB, or DCBA.");
                            options.DataFormat = format;
                            break;
                        case "modbusunitid" when network:
                            options.UnitId = property.Value.ValueKind == JsonValueKind.Null
                                ? null
                                : (byte)ReadInRange(property, 0, byte.MaxValue);
                            break;
                        case "modbusmaxreadregisters" when network:
                            options.MaxReadRegisters = ReadInRange(property, 1, NModbusMasterAdapter.MaxReadRegisters);
                            break;
                        case "modbusmaxwriteregisters" when network:
                            options.MaxWriteRegisters = ReadInRange(property, 1, NModbusMasterAdapter.MaxWriteRegisters);
                            break;
                        case "modbusmaxreadbits" when network:
                            options.MaxReadBits = ReadInRange(property, 1, NModbusMasterAdapter.MaxReadBits);
                            break;
                        case "modbusmaxwritebits" when network:
                            options.MaxWriteBits = ReadInRange(property, 1, NModbusMasterAdapter.MaxWriteBits);
                            break;
                        case "modbussingleregisterwritemode" when network:
                            var mode = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                            if (string.Equals(mode, "Multiple", StringComparison.OrdinalIgnoreCase))
                                options.UseMultipleRegisterWrite = true;
                            else if (string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase))
                                options.UseMultipleRegisterWrite = false;
                            else
                                throw new ArgumentException("modbusSingleRegisterWriteMode must be Auto or Multiple.");
                            break;
                    }
                }
            }
            catch (JsonException error)
            {
                if (network)
                    throw new ArgumentException("Modbus driver options must be a valid JSON object.", nameof(json), error);
            }

            return options;
        }

        private static int ReadInRange(JsonProperty property, int min, int max)
        {
            if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out int value) &&
                value >= min && value <= max)
                return value;
            throw new ArgumentException($"{property.Name} must be an integer from {min} to {max}.");
        }
    }
}
