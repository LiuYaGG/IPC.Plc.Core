using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.GeEgd;

/// <summary>GE Ethernet Global Data (EGD) 协议驱动，提供客户端工厂和标签校验。 Driver for GE Ethernet Global Data (EGD) with client creation and tag validation.</summary>
public sealed class GeEgdDriver() : FactoryTelemetryDriver("native.ge-egd", "GE Ethernet Global Data (EGD)", 18246)
{
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public override IPlcClient CreateClient(PlcConnectionOptions options) => new GeEgdClient(this, options, EgdSettings.Parse(options));

    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() =>
        Enum.GetValues<PlcDataType>().Where(EgdField.Supports).ToDictionary(type => type,
            type => type is PlcDataType.Bool or PlcDataType.BoolArray ? "BIT:0.0" : "BYTE:0");

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset)
    {
        try
        {
            EgdField.Parse(address, type, count, offset);
            return PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant());
        }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address ?? "", e.Message); }
    }

    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters() =>
    [
        new() { Key = "host", Label = "EGD 生产者 ID（IPv4）", Required = true, Placeholder = "192.168.1.10" },
        new() { Key = "port", Label = "本机数据端口", Required = true, ParameterType = "number", Min = 1, Max = 65535, DefaultValue = "18246" },
        new() { Key = "transport", Label = "传输", ParameterType = "select", Options = ["Udp"], DefaultValue = "Udp", ReadOnly = true },
        new() { Key = "driverOptions.exchangeId", Label = "交换 ID", Required = true, DefaultValue = "1" },
        new() { Key = "driverOptions.signature", Label = "预期配置签名（可选）", Placeholder = "0x00000000" },
        new() { Key = "driverOptions.sourceIp", Label = "实际发送方 IPv4（可选）" },
        new() { Key = "driverOptions.multicastGroup", Label = "接收组播地址（单播留空）" },
        new() { Key = "driverOptions.multicastInterface", Label = "本地组播网卡 IPv4（可选）" },
        new() { Key = "timeoutMilliseconds", Label = "首帧及数据过期时间", ParameterType = "number", Min = 100, Max = 60000, DefaultValue = "3000", Unit = "ms" }
    ];
}

internal sealed record EgdSettings(IPAddress Producer, uint Exchange, uint? Signature, IPAddress? Source,
    IPAddress? Group, IPAddress? Interface)
{
    internal static bool IsMulticast(IPAddress address) => address.AddressFamily == AddressFamily.InterNetwork &&
        address.GetAddressBytes()[0] is >= 224 and <= 239;

    internal static EgdSettings Parse(PlcConnectionOptions options)
    {
        using var config = JsonDocument.Parse(string.IsNullOrWhiteSpace(options.DriverOptionsJson) ? "{}" : options.DriverOptionsJson);
        string? Option(string key) => config.RootElement.TryGetProperty(key, out var value) ? value.ToString().Trim() : null;
        static uint Number(string? input, string name)
        {
            string text = input ?? "";
            bool hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
            return uint.TryParse(hex ? text.AsSpan(2) : text.AsSpan(), hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None,
                CultureInfo.InvariantCulture, out uint number) ? number : throw new ArgumentException($"EGD {name} 需要 32 位无符号整数。");
        }
        static IPAddress? Address(string? text, string label)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (!IPAddress.TryParse(text, out var value) || value.AddressFamily != AddressFamily.InterNetwork || value.ToString() != text.Trim())
                throw new ArgumentException($"EGD {label} 需要点分十进制 IPv4。");
            return value;
        }
        if (options.Port is < 1 or > 65535) throw new ArgumentException("EGD 监听端口无效。");
        var producer = Address(options.Host.Trim(), "生产者 ID") ?? throw new ArgumentException("需要 EGD 生产者 ID。");
        var source = Address(Option("sourceIp"), "实际发送地址");
        var group = Address(Option("multicastGroup"), "组播地址");
        var iface = Address(Option("multicastInterface"), "组播网卡");
        if (group is not null && !IsMulticast(group) || iface is not null && group is null ||
            source is not null && IsMulticast(source) || iface is not null && IsMulticast(iface))
            throw new ArgumentException("EGD 组播组、网卡或发送地址无效。");
        string? signature = Option("signature");
        return new(producer, Number(Option("exchangeId"), "交换 ID"),
            string.IsNullOrEmpty(signature) ? null : Number(signature, "配置签名"), source, group, iface);
    }
}
