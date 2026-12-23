using System.Text.RegularExpressions;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Kuka;

/// <summary>KUKA KRL / KukavarProxy 协议驱动，提供客户端工厂和标签校验。 Driver for KUKA KRL / KukavarProxy with client creation and tag validation.</summary>
public sealed class KukaVarProxyDriver() : KrlVariableDriver("native.kuka-varproxy", "KUKA KRL / KukavarProxy", false);
/// <summary>KUKA KRL / C3 Bridge 1.2+ 协议驱动，提供客户端工厂和标签校验。 Driver for KUKA KRL / C3 Bridge 1.2+ with client creation and tag validation.</summary>
public sealed class C3BridgeDriver() : KrlVariableDriver("native.kuka-c3", "KUKA KRL / C3 Bridge 1.2+", true);

/// <summary>通过 TCP 端口 7000 访问 KUKA 机器人的 KRL 变量。 Provides access to KUKA robot KRL variables over TCP port 7000.</summary>
/// <param name="id">用于匹配连接配置的驱动标识。 Driver identifier used to match connection settings.</param>
/// <param name="label">在设备配置中显示的驱动名称。 Driver name shown during device configuration.</param>
/// <param name="unicode">是否采用 Unicode 传输 KRL 变量。 Whether to use Unicode for KRL variables.</param>
public abstract partial class KrlVariableDriver(string id, string label, bool unicode) : NativeProtocolDriver(id, label, 7000)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new KrlVariableClient(options, unicode);
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.Bool] = "$IN[1]", [PlcDataType.Int32] = "PART_COUNT",
        [PlcDataType.Float] = "$AXIS_ACT.A1", [PlcDataType.String] = "$POS_ACT"
    };
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var result = base.GetCapabilities();
        result.SupportsBatchRead = unicode;
        result.MaxBatchItems = unicode ? 32 : 1;
        result.PreferredReadMode = unicode ? PlcPreferredReadMode.Batch : PlcPreferredReadMode.Single;
        return result;
    }
    [GeneratedRegex(@"^[$@]?[A-Za-z_][A-Za-z0-9_]*(?:\[[0-9]+(?:,[0-9]+)*\]|\.[A-Za-z_][A-Za-z0-9_]*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
    internal static bool Valid(string? address, PlcDataType type, int count, int offset) =>
        address is { Length: > 0 and <= 256 } && NamePattern().IsMatch(address) && offset == 0 &&
        (type == PlcDataType.String ? count >= 1 : count == 1 && type is PlcDataType.Bool or PlcDataType.Int32 or PlcDataType.Float);
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset) =>
        Valid(address, type, count, offset) ? PlcTagValidationResult.Valid(address) :
        PlcTagValidationResult.Invalid(address, "请填写 KRL 变量、常量索引数组元素或结构成员，并选择对应标量类型。");
}
