using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Yaskawa;

/// <summary>Yaskawa MP Extended MEMOBUS TCP/UDP 协议驱动，提供客户端工厂和标签校验。 Driver for Yaskawa MP Extended MEMOBUS TCP/UDP with client creation and tag validation.</summary>
public sealed class YaskawaMemobusDriver() : NativeProtocolDriver("native.yaskawa-memobus",
    "Yaskawa MP Extended MEMOBUS TCP/UDP", 10001, true, 15, "目标 CPU 号", supportsUdp: true)
{
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        var fields = base.GetConnectionParameters();
        fields.Single(field => field.Key == "rack").Min = 0;
        return fields;
    }

    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new MemobusClient(options);

    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var capabilities = base.GetCapabilities();
        capabilities.PreferredReadMode = PlcPreferredReadMode.Batch;
        capabilities.SupportsBatchRead = true;
        capabilities.MaxBatchItems = 128;
        return capabilities;
    }

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType,
        int elementCount, int elementOffset)
    {
        try
        {
            var range = Parse(address, dataType, elementCount, elementOffset);
            return PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant(), range.Area, range.Start);
        }
        catch (PlcTagException error)
        {
            return PlcTagValidationResult.Invalid(address, error.Message);
        }
    }

    internal static NativeReadRange Parse(string address, PlcDataType type, int count, int offset)
    {
        string text = (address ?? "").Trim().ToUpperInvariant();
        int i = 0;
        while (i < text.Length && char.IsAsciiLetter(text[i])) i++;
        string area = text[..i];
        bool bits = area is "COIL" or "INPUT";
        if (!bits && area is not ("HR" or "IR"))
            throw new PlcTagException("Use an Extended MEMOBUS mapped reference, e.g. HR0, IR0, COIL0 or INPUT0.");
        var digits = text.AsSpan(i);
        if (digits.Length == 0 || digits.ContainsAnyExceptInRange('0','9') ||
            !ushort.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out ushort position))
            throw new PlcTagException("MEMOBUS reference address must be a decimal value from 0 to 65535.");
        if (count < 1 || offset < 0 || (!PlcDataTypeHelper.IsArray(type) && (count != 1 || offset != 0)))
            throw new PlcTagException("Scalar points require count 1 and offset 0. Arrays require positive count and nonnegative offset.");
        int width = type switch
        {
            PlcDataType.Bool or PlcDataType.BoolArray when bits => 1,
            PlcDataType.UInt16 or PlcDataType.UInt16Array or PlcDataType.Int16 or PlcDataType.Int16Array when !bits => 1,
            PlcDataType.UInt32 or PlcDataType.UInt32Array or PlcDataType.Int32 or PlcDataType.Int32Array or
                PlcDataType.Float or PlcDataType.FloatArray when !bits => 2,
            PlcDataType.Int64 or PlcDataType.Int64Array or PlcDataType.UInt64 or PlcDataType.UInt64Array or
                PlcDataType.Double or PlcDataType.DoubleArray when !bits => 4,
            _ => throw new PlcTagException($"Type {type} cannot be used with MEMOBUS area {area}.")
        };
        long start = position + (long)offset * width;
        long units = (long)count * width;
        if (start + units > 65536)
            throw new PlcTagException("MEMOBUS reference range exceeds address 65535.");
        return new(area, (int)start, (int)units, bits ? 1 : 2, bits ? 2000 : 508);
    }
}
