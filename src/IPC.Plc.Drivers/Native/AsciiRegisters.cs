using System.Text;
using System.Text.Json;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.ModbusTcp;

namespace IPC.Plc.Drivers.Native;

// KV .U and FACON 46/47 both expose consecutive unsigned words. Offsets below
// are in physical words, except for the partial first word (bit or byte index).
internal readonly record struct RegisterSpan(int Offset, int Words, int InnerOffset, bool Preserve)
{
    public static int? SplitBit(ref string address)
    {
        int dot = address.IndexOf('.');
        if (dot < 0) return null;
        string suffix = address.Substring(dot + 1);
        if (suffix.Length is < 1 or > 2 || suffix.Any(c => c is < '0' or > '9') ||
            !int.TryParse(suffix, out int bit) || bit > 15)
            throw new FormatException("寄存器位号应为 0～15。");
        address = address.Substring(0, dot);
        return bit;
    }

    public static RegisterSpan? Parse(PlcDataType type, int count, int offset, int? bit, bool rawNumbers)
    {
        if (type is PlcDataType.Bool or PlcDataType.BoolArray)
        {
            long startBit = (bit ?? 0) + (long)offset;
            int firstBit = (int)(startBit % 16);
            return new((int)(startBit / 16), (int)((firstBit + (long)count + 15) / 16), firstBit, true);
        }
        if (bit.HasValue) throw new FormatException("寄存器位地址仅支持布尔类型。");
        if (type == PlcDataType.String || PlcWordBytes.IsByteType(type))
        {
            if (offset != 0 && type != PlcDataType.ByteArray)
                throw new FormatException("字符串和单字节标签不支持元素偏移。");
            if ((long)offset + count > int.MaxValue) throw new FormatException("字节范围过大。");
            return new(offset / 2, PlcWordBytes.WordCount(count, offset), offset & 1, PlcWordBytes.NeedsMerge(count, offset));
        }

        int width = ModbusDataCodec.GetScalarType(type) switch
        {
            PlcDataType.Int64 or PlcDataType.UInt64 or PlcDataType.Double => 4,
            PlcDataType.Int32 or PlcDataType.UInt32 or PlcDataType.Float when rawNumbers => 2,
            PlcDataType.Int16 or PlcDataType.UInt16 when rawNumbers => 1,
            _ => 0
        };
        if (width == 0) return null;
        if (((long)offset + count) * width > int.MaxValue) throw new FormatException("寄存器范围过大。");
        return new(offset * width, count * width, 0, false);
    }
}

internal sealed class AsciiRegisters
{
    private readonly Encoding encoding;
    private readonly ModbusDataFormat format;
    public bool RawNumbers { get; }

    public AsciiRegisters(PlcConnectionOptions options)
    {
        encoding = PlcStringEncoding.Resolve(options, Encoding.GetEncoding(20127,
            EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback));
        format = new ModbusDriverOptions().ResolveDataFormat(options.WordOrder);
        if (string.IsNullOrWhiteSpace(options.DriverOptionsJson)) return;
        using var document = JsonDocument.Parse(options.DriverOptionsJson);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (!property.Name.Equals("registerDataFormat", StringComparison.OrdinalIgnoreCase)) continue;
            var name = property.Value.GetString()?.Trim().ToUpperInvariant();
            if (name is null or "" or "NATIVE") continue;
            if (name is not ("ABCD" or "BADC" or "CDAB" or "DCBA"))
                throw new FormatException("寄存器字序应为 Native、ABCD、BADC、CDAB 或 DCBA。");
            format = (ModbusDataFormat)Enum.Parse(typeof(ModbusDataFormat), name);
            RawNumbers = true;
        }
    }

    public static IList<PlcConnectionParameterDefinition> AddParameters(IList<PlcConnectionParameterDefinition> parameters)
    {
        parameters.Add(new() { Key = "driverOptions.registerDataFormat", Label = "寄存器字序", ParameterType = "select",
            Options = ["Native", "ABCD", "CDAB", "DCBA", "BADC"], DefaultValue = "Native",
            HelpText = "Native 使用原生 16/32 位命令，64 位按 WordOrder 处理。指定字序后按连续字访问数值。" });
        parameters.Add(new() { Key = "driverOptions.stringEncoding", Label = "字符串编码", ParameterType = "select",
            Options = ["ASCII", "UTF-8", "Latin1", "GB18030"], DefaultValue = "ASCII" });
        return parameters;
    }

    public object Decode(RegisterSpan span, PlcDataType type, int count, byte[] data)
    {
        try
        {
            if (type == PlcDataType.String) return PlcStringEncoding.DecodeRegisterString(data, count, encoding);
            if (type is PlcDataType.Bool or PlcDataType.BoolArray)
                return ModbusDataCodec.DecodeRegisterBits(type, data, span.InnerOffset, count);
            return ModbusDataCodec.DecodeRegisters(type, data, count, format, span.InnerOffset);
        }
        catch (DecoderFallbackException error)
        {
            throw new PlcProtocolException(PlcReadFailureScope.Tag, "寄存器字符串编码无效。", innerException: error);
        }
    }

    // Encode and validate before any read-modify-write. Unaligned writes are
    // deliberately excluded from batch planning so no neighbours are fabricated.
    public byte[] Encode(RegisterSpan span, PlcDataType type, int count, string text)
    {
        if (type is PlcDataType.Bool or PlcDataType.BoolArray)
        {
            var values = ModbusDataCodec.EncodeBits(type, text);
            if (values.Length != count) throw new FormatException("寄存器位写入数量不匹配。");
            return ModbusDataCodec.PackCoils(values, count);
        }
        if (type == PlcDataType.String)
            return PlcStringEncoding.EncodeRegisterString(text, count, encoding);
        var payload = ModbusDataCodec.EncodeRegisters(type, text, format);
        if (PlcWordBytes.IsByteType(type))
        {
            if (payload.Length != count) throw new FormatException("字节写入数量不匹配。");
            return payload;
        }
        if (payload.Length != span.Words * 2) throw new FormatException("寄存器写入数量不匹配。");
        return payload;
    }

    public static byte[] Merge(RegisterSpan span, PlcDataType type, int count, byte[] payload, byte[] existing)
    {
        if (existing.Length != span.Words * 2) throw new InvalidOperationException("无法保留寄存器中的相邻数据。");
        if (type == PlcDataType.String)
        {
            payload[count] = existing[count];
            return payload;
        }
        if (PlcWordBytes.IsByteType(type)) return PlcWordBytes.Merge(existing, payload, span.InnerOffset);
        ModbusDataCodec.SetRegisterBits(existing, span.InnerOffset, ModbusDataCodec.UnpackCoils(payload, count));
        return existing;
    }
}
