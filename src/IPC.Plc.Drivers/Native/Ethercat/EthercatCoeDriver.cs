using System.Globalization;
using System.Text.Json;
using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Ethercat;

/// <summary>在 Linux 上通过 IgH EtherLab 读写 EtherCAT CoE 服务数据对象。 Reads and writes EtherCAT CoE service data objects through IgH EtherLab on Linux.</summary>
public sealed class EthercatCoeDriver() : FactoryTelemetryDriver("native.ethercat-coe", "EtherCAT CoE SDO (IgH EtherLab / Linux)", 0), IPlcLocalDiagnosticResource
{
    /// <summary>返回用于诊断的本地 EtherCAT 主站编号。 Returns the local EtherCAT master index for diagnostics.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    public string GetLocalDiagnosticResourceId(PlcConnectionOptions options) =>
        CoeSettings.Parse(options.DriverOptionsJson).Master.ToString(CultureInfo.InvariantCulture);

    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public override IPlcClient CreateClient(PlcConnectionOptions options) =>
        new EthercatCoeClient(this, options, CoeSettings.Parse(options.DriverOptionsJson), new IghSdoTransport());

    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities() => new()
    {
        SupportsWrite = true,
        SupportsRead = true,
        SupportsBatchRead = true,
        MaxBatchItems = 64,
        SupportsAddressValidation = true,
        RequiresSerializedAccess = true,
        PreferredReadMode = PlcPreferredReadMode.Batch,
        AsyncKind = PlcClientAsyncKind.SyncOnly
    };

    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters() =>
    [
        new() { Key="driverOptions.masterIndex", Label="IgH 主站编号", ParameterType="number", DefaultValue="0", Min=0, Max=65535 },
        new() { Key="driverOptions.slavePosition", Label="从站物理位置（从 0 开始）", ParameterType="number", DefaultValue="0", Min=0, Max=65535 },
        new() { Key="driverOptions.vendorId", Label="预期 Vendor ID（十六进制）", Placeholder="例如 0x00000563" },
        new() { Key="driverOptions.productCode", Label="预期 Product Code（十六进制）", Placeholder="例如 0x0000000F" },
        new() { Key="driverOptions.writableEntries", Label="可写对象及类型", Placeholder="默认只读；格式为 2000:01=UInt16，多个对象用逗号分隔" }
    ];

    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => Enum.GetValues<PlcDataType>()
        .Where(SupportsType).ToDictionary(t => t, t => t switch
        {
            PlcDataType.UInt32 => "1018:01",
            PlcDataType.String => "1008:00",
            PlcDataType.UInt16 => "2104:01",
            _ => "2000:01"
        });

    internal static bool SupportsType(PlcDataType type) => Enum.IsDefined(type) && type is not
        (PlcDataType.Coil or PlcDataType.CoilArray or PlcDataType.DiscreteInput or PlcDataType.DiscreteInputArray);

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset)
    {
        if (!CoeEntry.TryParse(address, out var entry))
            return PlcTagValidationResult.Invalid(address, "请输入十六进制对象索引和子索引，例如 1018:01。");
        if (!SupportsType(type) || offset < 0 || count < 1 ||
            (!PlcDataTypeHelper.IsArray(type) && (offset != 0 || (type != PlcDataType.String && count != 1))) ||
            ((long)offset + count) * (type == PlcDataType.String ? 1 : PlcDataTypeHelper.GetElementSize(type)) > IghSdoTransport.MaxEntryBytes)
            return PlcTagValidationResult.Invalid(address, "SDO 类型、元素数量或偏移超出单个对象范围。");
        return PlcTagValidationResult.Valid(entry.ToString());
    }
}

internal readonly record struct CoeEntry(ushort Index, byte Subindex)
{
    internal static bool TryParse(string? text, out CoeEntry entry)
    {
        entry = default;
        var parts = (text ?? "").Trim().Split(':');
        if (parts.Length != 2) return false;
        static string Hex(string part) => part.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? part[2..] : part;
        string index = Hex(parts[0]), sub = Hex(parts[1]);
        if (index.Length is < 1 or > 4 || sub.Length is < 1 or > 2 ||
            !ushort.TryParse(index, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var i) ||
            !byte.TryParse(sub, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var s)) return false;
        entry = new(i, s);
        return true;
    }
    public override string ToString() => $"{Index:X4}:{Subindex:X2}";
}

internal sealed record CoeSettings(ushort Master, ushort Position, uint? Vendor, uint? Product, Dictionary<CoeEntry, PlcDataType> Writable)
{
    internal static CoeSettings Parse(string? json)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        string Option(string key, string fallback) => doc.RootElement.TryGetProperty(key, out var v) ? v.ToString().Trim() : fallback;
        ushort Number(string name) => ushort.TryParse(Option(name, "0"), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            ? n : throw new ArgumentException($"无效的 EtherCAT {name}。");
        uint? Hex(string name)
        {
            var value = Option(name, "");
            if (value.Length == 0) return null;
            if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) value = value[2..];
            return uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var n) ? n : throw new ArgumentException($"无效的 EtherCAT {name}。");
        }
        Dictionary<CoeEntry, PlcDataType> entries = [];
        foreach (string setting in Option("writableEntries", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = setting.Split('=', StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !CoeEntry.TryParse(pair[0], out var key) || !Enum.TryParse<PlcDataType>(pair[1], true, out var type) ||
               !EthercatCoeDriver.SupportsType(type) || !entries.TryAdd(key, type))
                throw new ArgumentException("可写对象应填写不重复的 索引:子索引=类型。");
        }
        var vendor = Hex("vendorId");
        var product = Hex("productCode");
        if (entries.Count > 0 && (!vendor.HasValue || !product.HasValue)) throw new ArgumentException("启用写入需填写从站的 Vendor ID 和 Product Code。");
        return new(Number("masterIndex"), Number("slavePosition"), vendor, product, entries);
    }
}
