using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Toyopuc;

/// <summary>JTEKT TOYOPUC Computer Link TCP/UDP 协议驱动，提供客户端工厂和标签校验。 Driver for JTEKT TOYOPUC Computer Link TCP/UDP with client creation and tag validation.</summary>
public sealed class ToyopucDriver() : NativeProtocolDriver("native.toyopuc-computerlink", "JTEKT TOYOPUC Computer Link TCP/UDP", 1025, supportsUdp: true)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new ToyopucClient(options);
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.PreferredReadMode = PlcPreferredReadMode.Batch;
        caps.SupportsBatchRead = true;
        caps.MaxBatchItems = 64;
        return caps;
    }

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
    {
        try
        {
            var p = Parse(address, dataType, elementCount, elementOffset);
            return PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant(), p.Area, p.Start);
        }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address, e.Message); }
    }

    internal static NativeReadRange Parse(string text, PlcDataType type, int count, int offset)
    {
        var raw = (text ?? "").Trim().ToUpperInvariant();
        bool prefixed = raw.Length >= 5 && raw[0] == 'P' && raw[1] is >= '1' and <= '3' && raw[2] == '-';
        int index = prefixed ? 3 : 0;
        if (raw.Length < index + 2 || (!prefixed && raw[0] != 'B') ||
            raw.Length > index + 5 || !int.TryParse(raw.AsSpan(index + 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int address))
            throw new PlcTagException("TOYOPUC 地址应使用十六进制，例如 P1-D0100、P2-M0010 或 B0000。");

        // PC10G standard-mode program areas. Bit bases are expressed in bits here;
        // CMD 98/99 divides each physical bit into its monitor byte and bit number.
        var (origin, last, bit) = raw[index] switch
        {
            'D' => (0x1000, 0x0fff, false), 'R' => (0x0800, 0x07ff, false),
            'S' => (0x0200, 0x03ff, false), 'N' => (0x0600, 0x01ff, false),
            'B' when !prefixed => (0x6000, 0x1fff, false),
            'P' => (0x0000, 0x01ff, true), 'K' => (0x0200, 0x02ff, true),
            'V' => (0x0500, 0x00ff, true), 'T' or 'C' => (0x0600, 0x01ff, true),
            'L' => (0x0800, 0x07ff, true), 'X' or 'Y' => (0x1000, 0x07ff, true),
            'M' => (0x1800, 0x07ff, true),
            _ => throw new PlcTagException("不支持该 TOYOPUC 区域。")
        };
        if (bit && type is not (PlcDataType.Bool or PlcDataType.BoolArray) ||
            !bit && type is not (PlcDataType.Int16 or PlcDataType.UInt16 or PlcDataType.Int32 or PlcDataType.UInt32 or
                PlcDataType.Int64 or PlcDataType.UInt64 or PlcDataType.Float or PlcDataType.Double or
                PlcDataType.Int16Array or PlcDataType.UInt16Array or PlcDataType.Int32Array or PlcDataType.UInt32Array or
                PlcDataType.Int64Array or PlcDataType.UInt64Array or PlcDataType.FloatArray or PlcDataType.DoubleArray))
            throw new PlcTagException("TOYOPUC 触点应选择 Bool，字寄存器应选择 16/32/64 位数值，均支持数组。");
        int width = bit ? 1 : PlcDataTypeHelper.GetElementSize(type) / 2;
        if (count < 1 || offset < 0 || (!PlcDataTypeHelper.IsArray(type) && count != 1) || address + ((long)count + offset) * width - 1 > last)
            throw new PlcTagException("TOYOPUC 地址、元素数量或偏移超出当前区域。");
        return new(raw[..(index + 1)], origin + address + offset * width, count * width, bit ? 1 : 2, bit ? 128 : 512);
    }
}
