using System.Globalization;
using System.Text.Json;
using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Profinet;

/// <summary>在 Windows 上通过 cifX 读取 PROFINET IO 输入映像。 Reads the PROFINET IO input image through cifX on Windows.</summary>
public sealed class CifxInputDriver() : FactoryTelemetryDriver("native.profinet-cifx-input", "PROFINET IO Controller · cifX 输入映像（Windows）", 0), IPlcLocalDiagnosticResource
{
    /// <summary>返回用于诊断的 cifX 板卡名和通道号。 Returns the cifX board name and channel number for diagnostics.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    public string GetLocalDiagnosticResourceId(PlcConnectionOptions options)
    {
        var settings = CifxSettings.Parse(options);
        return settings.Board + ":" + settings.Channel.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public override IPlcClient CreateClient(PlcConnectionOptions options) => new CifxInputClient(options, this);
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities() => new()
    {
        SupportsRead = true,
        SupportsWrite = false,
        SupportsBatchRead = true,
        MaxBatchItems = 512,
        PreferredReadMode = PlcPreferredReadMode.Batch,
        AsyncKind = PlcClientAsyncKind.SyncOnly,
        SupportsAddressValidation = true
    };
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters() =>
    [
        new() { Key = "host", Label = "本机 cifX 板卡名或别名", DefaultValue = "cifX0", Required = true },
        new() { Key = "driverOptions.channel", Label = "cifX 通道（从 0 起）", ParameterType = "number", Min = 0, Max = 5, DefaultValue = "0" },
        new() { Key = "driverOptions.inputArea", Label = "输入区编号（从 0 起）", ParameterType = "number", Min = 0, Max = 255, DefaultValue = "0" },
        new() { Key = "driverOptions.inputStart", Label = "映像起始字节", ParameterType = "number", Min = 0, Max = 1048575, DefaultValue = "0" },
        new() { Key = "driverOptions.inputLength", Label = "读取区间字节数（按工程填写）", ParameterType = "number", Min = 1, Max = 65536, Required = true },
        new() { Key = "driverOptions.imageByteOrder", Label = "映像数值字节序", ParameterType = "select", Options = ["BigEndian","LittleEndian"], DefaultValue = "BigEndian" },
        new() { Key = "timeoutMilliseconds", Label = "cifX 映像读取超时", ParameterType = "number", Min = 100, Max = 60000, DefaultValue = "1000", Unit = "ms" }
    ];
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() =>
        Enum.GetValues<PlcDataType>().Where(InputField.Supports).ToDictionary(t => t, t => t == PlcDataType.Bool ? "IN/0.0@8" : "IN/0@8");
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="o">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions o, string address, PlcDataType type, int count, int offset)
    {
        try
        {
            var settings = CifxSettings.Parse(o);
            _ = InputField.Parse(settings, address, type, count, offset);
            return PlcTagValidationResult.Valid(address);
        }
        catch (Exception e) when (e is PlcTagException or ArgumentException or JsonException)
        { return PlcTagValidationResult.Invalid(address, e.Message); }
    }
}

internal sealed record CifxSettings(string Board, uint Channel, uint Area, int Start, int Length, bool BigEndian, uint Timeout)
{
    internal static CifxSettings Parse(PlcConnectionOptions o)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(o.DriverOptionsJson) ? "{}" : o.DriverOptionsJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new ArgumentException("cifX 参数应为对象。");
        string Get(string key, string fallback) => doc.RootElement.TryGetProperty(key, out var v) ? v.ToString() : fallback;
        int Number(string key, int min, int max, string fallback) =>
            int.TryParse(Get(key, fallback), NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value >= min && value <= max
                ? value : throw new ArgumentException($"cifX 参数 {key} 需填写 {min} 到 {max} 之间的整数。");
        if (string.IsNullOrWhiteSpace(o.Host) || o.Host.Length > 15 || o.Host.Any(c => !char.IsAscii(c) || char.IsControl(c))) throw new ArgumentException("请输入有效的本机 cifX 板卡名或别名。");
        bool big = Get("imageByteOrder", "BigEndian") switch { "BigEndian" => true, "LittleEndian" => false, _ => throw new ArgumentException("cifX 映像字节序无效。") };
        return new(o.Host, (uint)Number("channel", 0, 5, "0"), (uint)Number("inputArea", 0, 255, "0"),
            Number("inputStart", 0, 1048575, "0"), Number("inputLength", 1, 65536, ""), big, (uint)Math.Clamp(o.TimeoutMilliseconds, 100, 60000));
    }
}

internal readonly record struct InputField(int Offset, int Length, int Bit, int Iops, PlcDataType Type, int Count)
{
    internal static bool Supports(PlcDataType t) => Enum.IsDefined(t) && t is not (PlcDataType.Coil or PlcDataType.CoilArray or PlcDataType.DiscreteInput or PlcDataType.DiscreteInputArray or PlcDataType.String or PlcDataType.BoolArray);
    internal static InputField Parse(CifxSettings s, string address, PlcDataType t, int count, int offset)
    {
        static int Index(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int i) ? i : throw new PlcTagException("输入映像字节地址无效。");
        if (string.IsNullOrEmpty(address) || !Supports(t) || count < 1 || offset < 0 || !PlcDataTypeHelper.IsArray(t) && count != 1)
            throw new PlcTagException("映像地址、类型、元素数或偏移无效。");
        if (address.StartsWith("IOPS/", StringComparison.Ordinal))
        {
            int absolute = Index(address[5..]);
            if (t is not (PlcDataType.UInt8 or PlcDataType.Byte) || offset != 0 || absolute < s.Start || absolute >= s.Start + s.Length)
                throw new PlcTagException("IOPS 原始字节需要 Byte/UInt8 和有效的绝对字节地址。");
            return new(absolute - s.Start, 1, -1, -1, t, 1);
        }
        if (!address.StartsWith("IN/", StringComparison.Ordinal)) throw new PlcTagException("输入映像地址示例 IN/4@8、IN/4.2@8 或 IOPS/8。");
        string[] dataAndQuality = address[3..].Split('@');
        if (dataAndQuality.Length != 2) throw new PlcTagException("请在 @ 后填写本子模块 IOPS 的绝对字节地址。");
        string[] parts = dataAndQuality[0].Split('.');
        if (parts.Length != (t == PlcDataType.Bool ? 2 : 1)) throw new PlcTagException("布尔值使用 字节.位号，数值使用字节地址。");
        int bit = t == PlcDataType.Bool ? Index(parts[1]) : -1;
        if (bit >= 8 || bit >= 0 && offset != 0) throw new PlcTagException("布尔位号为 0–7，元素偏移为 0。");
        int width = PlcDataTypeHelper.GetElementSize(t);
        long start = Index(parts[0]) + (long)offset * width, length = (long)count * width;
        int quality = Index(dataAndQuality[1]);
        long end = start + length;
        if (start < s.Start || end > s.Start + s.Length || quality < s.Start || quality >= s.Start + s.Length || quality >= start && quality < end)
            throw new PlcTagException("数据或 IOPS 超出采集区间，或相互重叠。");
        return new((int)start - s.Start, (int)length, bit, quality - s.Start, t, count);
    }

    internal PlcReadResult Decode(ReadOnlySpan<byte> image, bool bigEndian)
    {
        if (Iops >= 0 && (image[Iops] & 0x80) == 0)
            throw new PlcTagException($"PROFINET 子模块提供者状态为 BAD (IOPS 0x{image[Iops]:X2})。");
        var bytes = image.Slice(Offset, Length);
        if (Bit >= 0) return new(0, Type.ToString(), (bytes[0] & (1 << Bit)) != 0);
        int width = PlcDataTypeHelper.GetElementSize(Type);
        if (!bigEndian || width == 1) return LittleEndianPlcValue.Decode(Type, Count, bytes);
        byte[] converted = bytes.ToArray();
        for (int i = 0; i < converted.Length; i += width) converted.AsSpan(i, width).Reverse();
        return LittleEndianPlcValue.Decode(Type, Count, converted);
    }
}
