using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Delta;

// Delta EtherNet/IP Operation Manual, chapter 8.12. Each device class and
// instance has its own atomic type; a bit write must address the bit instance.
/// <summary>Delta AH/AS EtherNet/IP Register Objects 协议驱动，提供客户端工厂和标签校验。 Driver for Delta AH/AS EtherNet/IP Register Objects with client creation and tag validation.</summary>
public sealed class DeltaRegisterDriver() : NativeProtocolDriver("native.delta-cip-registers", "Delta AH/AS EtherNet/IP Register Objects", 44818)
{
    internal readonly record struct Point(ushort Class, byte Instance, ushort Attribute, int WireWidth, bool ReadOnly);
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new DeltaRegisterClient(options);
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var capabilities = base.GetCapabilities();
        capabilities.SupportsBatchRead = true;
        capabilities.MaxBatchItems = 24;
        capabilities.PreferredReadMode = PlcPreferredReadMode.Batch;
        return capabilities;
    }
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.Bool]="M0", [PlcDataType.BoolArray]="M0", [PlcDataType.UInt16]="D0", [PlcDataType.Int16]="D0",
        [PlcDataType.UInt16Array]="D0", [PlcDataType.Int16Array]="D0", [PlcDataType.Int32]="HC0", [PlcDataType.Int32Array]="HC0"
    };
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
            var point = Parse(address, type, count, offset);
            return PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant(), $"{point.Class}/{point.Instance}", point.Attribute);
        }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address, e.Message); }
    }
    internal static Point Parse(string address, PlcDataType type, int count, int offset)
    {
        string text = (address ?? "").Trim().ToUpperInvariant();
        int pos = 0;
        while (pos < text.Length && char.IsAsciiLetter(text[pos])) ++pos;
        string area = text[..pos];
        ushort cls = area switch
        {
            "X" => 0x350, "Y" => 0x351, "D" => 0x352, "M" => 0x353, "S" => 0x354, "T" => 0x355,
            "C" => 0x356, "HC" => 0x357, "SM" => 0x358, "SR" => 0x359,
            _ => throw new PlcTagException("未知的台达寄存器区域。")
        };
        string[] parts = text[pos..].Split('.');
        if (parts.Length > 2 || !ushort.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out ushort index))
            throw new PlcTagException("台达元件地址应使用十进制，例如 D100、X0.3、M20。");
        bool bit = type is PlcDataType.Bool or PlcDataType.BoolArray;
        long attr = index;
        if (parts.Length == 2)
        {
            if (!bit || area is not ("X" or "Y" or "D") || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int b) || b is < 0 or > 15)
                throw new PlcTagException("位后缀适用于 X、Y、D，范围为 .0～.15。");
            attr = (long)index * 16 + b;
        }
        else if (bit && area is "X" or "Y" or "D") throw new PlcTagException("X、Y、D 的 Bool 点须指定 .0～.15 位号。");
        if (bit && area == "SR" || !bit && area is "M" or "SM" or "S")
            throw new PlcTagException("此元件区不支持所选宽度。");
        int width = bit ? (area == "D" ? 2 : 1) : area == "HC" ? 4 : 2;
        if (!bit && (width == 4 ? type is not (PlcDataType.Int32 or PlcDataType.Int32Array)
            : type is not (PlcDataType.Int16 or PlcDataType.UInt16 or PlcDataType.Int16Array or PlcDataType.UInt16Array)))
            throw new PlcTagException("普通字对象使用 Int16/UInt16，高速计数器使用 Int32。");
        if (count is < 1 or > 256 || offset < 0 || !PlcDataTypeHelper.IsArray(type) && count != 1 || attr + offset + count > 65536)
            throw new PlcTagException("台达元件数量或偏移超出范围。");
        return new(cls, (byte)(bit || area == "SR" ? 1 : 2), (ushort)(attr + offset), width, area is "X" or "SM" or "SR");
    }
}
