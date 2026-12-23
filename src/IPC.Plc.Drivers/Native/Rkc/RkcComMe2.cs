using System.Globalization;
using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Rkc;

/// <summary>RKC COM-ME-2 SRZ EtherNet/IP 协议驱动，提供客户端工厂和标签校验。 Driver for RKC COM-ME-2 SRZ EtherNet/IP with client creation and tag validation.</summary>
public sealed class RkcComMe2Driver() : NativeProtocolDriver("native.rkc-com-me2", "RKC COM-ME-2 SRZ EtherNet/IP", 44818)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="o">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions o) => new RkcClient(o);
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.Int16] = "DATA/0/1",
        [PlcDataType.UInt16] = "MAP/0",
        [PlcDataType.UInt8] = "INCOUNT/0",
        [PlcDataType.ByteArray] = "INPUT",
        [PlcDataType.String] = "ProductName",
        [PlcDataType.UInt32] = "SerialNumber"
    };
    internal readonly record struct Point(ushort Class, ushort Instance, ushort Attribute);
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="o">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions o, string address, PlcDataType type, int count, int offset)
    {
        try { Parse(address, type, count, offset); return PlcTagValidationResult.Valid(address.ToUpperInvariant()); }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address, e.Message); }
    }
    internal static Point Parse(string a, PlcDataType type, int count, int offset)
    {
        string[] p = (a ?? "").Trim().ToUpperInvariant().Split('/');
        if (p.Length == 1 && count == 1 && offset == 0)
        {
            ushort identity = CipIdentity.Attribute(p[0], type);
            if (identity != 0) return new(1, 1, identity);
            (ushort Class, ushort Attr, PlcDataType Type) id = p[0] switch
            {
                "DLRTOPOLOGY" => (0x47, 1, PlcDataType.UInt8),
                "DLRSTATUS" => (0x47, 2, PlcDataType.UInt8),
                _ => (0, 0, default)
            };
            if (id.Class != 0 && id.Type == type) return new(id.Class, 1, id.Attr);
        }
        if (p.Length == 1 && p[0] is "INPUT" or "OUTPUT" && type == PlcDataType.ByteArray && count > 0 && offset >= 0 && (long)count + offset <= 256)
            return new(4, p[0] == "INPUT" ? (ushort)100 : (ushort)101, 3);
        if (count == 1 && offset == 0 && p.Length >= 2 && ushort.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out ushort slot) && slot < 50)
        {
            ushort attr = (ushort)(100 + slot);
            if (p.Length == 3 && p[0] == "DATA" && type is PlcDataType.Int16 or PlcDataType.UInt16 &&
               ushort.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out ushort ch) && ch is >= 1 and <= 255) return new(0x64, ch, attr);
            if (p.Length == 2 && p[0] == "MAP" && type == PlcDataType.UInt16) return new(0xC5, 1, attr);
            if (p.Length == 2 && type == PlcDataType.UInt8 && p[0] is "INCOUNT" or "OUTCOUNT") return new(p[0] == "INCOUNT" ? (ushort)0xC6 : (ushort)0xC7, 1, attr);
        }
        throw new PlcTagException("RKC 地址可用 DATA/槽(0–49)/实例(1–255)、MAP/槽、INCOUNT/槽、OUTCOUNT/槽、INPUT 或 OUTPUT。");
    }
}
internal sealed class RkcClient(PlcConnectionOptions o) : CipAttributeClient(o)
{
    public override async ValueTask<PlcReadResult> ReadAsync(string a, PlcDataType t, int n, int offset, CancellationToken ct)
    {
        var point = RkcComMe2Driver.Parse(a, t, n, offset);
        var raw = await ExchangeAttribute(point.Class, point.Instance, point.Attribute, null, ct);
        if (point.Class == 1) return new(0, t.ToString(), CipIdentity.Decode(point.Attribute, raw));
        if (t == PlcDataType.ByteArray)
        {
            if ((long)offset + n > raw.Length) throw new PlcTagException("超出实际 RKC Assembly 长度。");
            return new(0, t.ToString(), raw.AsSpan(offset, n).ToArray());
        }
        if (raw.Length != PlcDataTypeHelper.GetElementSize(t)) throw new InvalidDataException("Invalid RKC attribute width.");
        if (t == PlcDataType.UInt8) return new(0, t.ToString(), raw[0]);
        return LittleEndianPlcValue.Decode(t, 1, raw);
    }
    public override async ValueTask WriteAsync(string a, PlcDataType t, string text, int offset, CancellationToken ct)
    {
        var point = RkcComMe2Driver.Parse(a, t, 1, offset);
        if (point.Class is 1 or 0x47) throw new PlcTagException("RKC 设备标识和环网诊断为只读。");
        if (point.Class == 4) throw new PlcTagException("RKC Assembly 快照只读；请通过 DATA 对象写入指定通道。");
        byte[] value;
        if (t == PlcDataType.UInt8)
        {
            if (!byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out byte size) || size > (point.Class == 0xC6 ? 128 : 127))
                throw new PlcTagException("RKC INCOUNT 为 0–128，OUTCOUNT 为 0–127。");
            value = [size];
        }
        else value = LittleEndianPlcValue.Encode(t, [text]);
        byte[] result = await ExchangeAttribute(point.Class, point.Instance, point.Attribute, value, ct);
        if (result.Length != 0) throw new InvalidDataException("Unexpected RKC Set_Attribute_Single acknowledgement.");
    }
}
