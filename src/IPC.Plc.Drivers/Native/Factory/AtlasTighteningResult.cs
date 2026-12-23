using System.Globalization;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Factory;

/// <summary>Atlas Copco Open Protocol 协议驱动，提供客户端工厂和标签校验。 Driver for Atlas Copco Open Protocol with client creation and tag validation.</summary>
public sealed class AtlasOpenProtocolDriver() : FactoryTelemetryDriver("native.atlas-openprotocol", "Atlas Copco Open Protocol", 4545)
{
    internal static readonly (string Name, int Width, PlcDataType Type)[] Fields =
    [
        ("CellId",4,PlcDataType.UInt32), ("ChannelId",2,PlcDataType.UInt32), ("Controller",25,PlcDataType.String),
        ("Vin",25,PlcDataType.String), ("JobId",2,PlcDataType.UInt32), ("ParameterSetId",3,PlcDataType.UInt32),
        ("BatchSize",4,PlcDataType.UInt32), ("BatchCounter",4,PlcDataType.UInt32), ("Ok",1,PlcDataType.Bool),
        ("TorqueStatus",1,PlcDataType.UInt32), ("AngleStatus",1,PlcDataType.UInt32),
        ("TorqueMin",6,PlcDataType.Double), ("TorqueMax",6,PlcDataType.Double), ("TorqueTarget",6,PlcDataType.Double),
        ("Torque",6,PlcDataType.Double), ("AngleMin",5,PlcDataType.UInt32), ("AngleMax",5,PlcDataType.UInt32),
        ("AngleTarget",5,PlcDataType.UInt32), ("Angle",5,PlcDataType.UInt32), ("Timestamp",19,PlcDataType.String),
        ("ParameterTimestamp",19,PlcDataType.String), ("BatchStatus",1,PlcDataType.UInt32), ("TighteningId",10,PlcDataType.UInt32)
    ];
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public override IPlcClient CreateClient(PlcConnectionOptions options)
    {
        using var settings = JsonDocument.Parse(string.IsNullOrWhiteSpace(options.DriverOptionsJson) ? "{}" : options.DriverOptionsJson);
        string Option(string key, string fallback) => settings.RootElement.TryGetProperty(key, out var v) ? v.GetString() ?? fallback : fallback;
        var alarms = Option("alarms", "Off") switch { "On" => true, "Off" => false, _ => throw new ArgumentException("报警订阅设置无效。") };
        var traces = Option("traceTypes", "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 6
                ? n : throw new ArgumentException("曲线使用逗号分隔的类型编号 1 至 6。")).Distinct().ToArray();
        string format = Option("traceFormat", "RawOnly");
        if (format is not ("RawOnly" or "Int16LE" or "Int16BE" or "UInt16LE" or "UInt16BE")) throw new ArgumentException("曲线编码无效。");
        string revision = Option("traceRevision", "001");
        if (revision is not ("001" or "002" or "003")) throw new ArgumentException("曲线版本无效。");
        return new AtlasOpenProtocolClient(this, options, alarms, traces, format, revision);
    }
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        var fields = base.GetConnectionParameters();
        fields.Add(new() { Key = "driverOptions.alarms", Label = "控制器报警订阅", ParameterType = "select", Options = ["Off", "On"], DefaultValue = "Off" });
        fields.Add(new() { Key = "driverOptions.traceTypes", Label = "曲线类型编号", Placeholder = "留空关闭，1 角度、2 扭矩等，示例 1,2" });
        fields.Add(new() { Key = "driverOptions.traceFormat", Label = "曲线采样编码", ParameterType = "select", Options = ["RawOnly", "Int16LE", "Int16BE", "UInt16LE", "UInt16BE"], DefaultValue = "RawOnly" });
        fields.Add(new() { Key = "driverOptions.traceRevision", Label = "MID 0900 曲线版本", ParameterType = "select", Options = ["001", "002", "003"], DefaultValue = "001" });
        return fields;
    }
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.UInt32] = "TighteningId",
        [PlcDataType.Double] = "Torque",
        [PlcDataType.Bool] = "Ok",
        [PlcDataType.String] = "ResultJson",
        [PlcDataType.ByteArray] = "Trace.Torque.Bytes",
        [PlcDataType.DoubleArray] = "Trace.Torque.Values",
        [PlcDataType.UInt64] = "Trace.Torque.ResultId"
    };
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.SupportsSubscription = true;
        caps.MaxSubscriptionItems = 512;
        caps.PreferredReadMode = PlcPreferredReadMode.Subscription;
        return caps;
    }
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset)
    {
        var name = (address ?? "").Trim();
        var path = name.Split('.');
        if (path.Length > 1)
        {
            bool trace = path.Length == 3 && path[0].Equals("Trace", StringComparison.OrdinalIgnoreCase);
            string? traceName = trace ? AtlasCurve.Names.Skip(1).FirstOrDefault(n => n.Equals(path[1], StringComparison.OrdinalIgnoreCase)) : null;
            bool alarm = path.Length == 2 && path[0].Equals("Alarm", StringComparison.OrdinalIgnoreCase);
            var fields = trace ? AtlasCurve.Fields : AtlasCurve.AlarmFields;
            string? key = fields.Keys.FirstOrDefault(k => k.Equals(path[^1], StringComparison.OrdinalIgnoreCase));
            bool array = type is PlcDataType.ByteArray or PlcDataType.DoubleArray;
            if ((traceName != null || alarm) && key != null && type == fields[key] && count > 0 && offset >= 0 &&
                (array ? (long)offset + count <= 90000 : offset == 0 && (count == 1 || type == PlcDataType.String)))
                return PlcTagValidationResult.Valid((alarm ? "Alarm" : "Trace." + traceName) + "." + key);
        }
        if (offset == 0 && count >= 1 && (count == 1 || type == PlcDataType.String))
        {
            if (name.Equals("ResultJson", StringComparison.OrdinalIgnoreCase) && type == PlcDataType.String)
                return PlcTagValidationResult.Valid("ResultJson");
            foreach (var f in Fields)
                if (name.Equals(f.Name, StringComparison.OrdinalIgnoreCase) && type == f.Type) return PlcTagValidationResult.Valid(f.Name);
        }
        return PlcTagValidationResult.Invalid(name, "请核对拧紧结果、报警或曲线字段名、数据类型及元素范围。");
    }
    internal static Dictionary<string, object> Decode(string frame)
    {
        if (frame.Length != 231 || frame[8..11] is not ("001" or "000" or "   "))
            throw new InvalidDataException("预期 MID 0061 revision 1，长度 231。");
        int pos = 20;
        Dictionary<string, object> fields = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Fields.Length; i++)
        {
            var f = Fields[i];
            if (frame.Substring(pos, 2) != (i + 1).ToString("D2", CultureInfo.InvariantCulture)) throw new InvalidDataException($"MID 0061 字段 {i + 1} 错位。");
            string text = frame.Substring(pos + 2, f.Width);
            pos += f.Width + 2;
            // Some controllers blank unsupported fields. Preserve availability per field.
            if (string.IsNullOrWhiteSpace(text) && f.Type != PlcDataType.String) continue;
            object value = f.Type switch
            {
                PlcDataType.Bool => text switch { "0" => false, "1" => true, _ => throw new InvalidDataException("无效的拧紧结果。") },
                PlcDataType.UInt32 => uint.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture),
                PlcDataType.Double => uint.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture) / 100d,
                _ => text.TrimEnd()
            };
            fields.Add(f.Name, value);
        }
        fields["ResultJson"] = JsonSerializer.Serialize(fields);
        return fields;
    }
}
