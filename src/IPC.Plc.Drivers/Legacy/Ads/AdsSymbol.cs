using System;
using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Ads;

internal sealed class AdsSymbol
{
    private static readonly Regex ArrayDeclaration = new(@"\AARRAY\s*\[\s*(-?\d+)\s*\.\.\s*(-?\d+)\s*\]\s*OF\s+([A-Z][A-Z0-9_]*)\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    public int Size { get; }
    public string Declaration { get; }
    private readonly uint _type;
    private readonly uint _flags;

    private AdsSymbol(int size, uint type, uint flags, string declaration)
    {
        Size = size;
        _type = type;
        _flags = flags;
        Declaration = declaration;
    }

    public static AdsSymbol ReadEntry(byte[] data)
    {
        const int headerSize = 30;
        if (data.Length < headerSize) throw new PlcCommunicationException("ADS 符号描述长度不足。");
        uint length = AdsDirectConnection.GetUInt(data, 0);
        int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(24));
        int typeLength = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(26));
        int commentLength = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(28));
        int typeStart = headerSize + nameLength + 1;
        if (length > data.Length || length < typeStart + typeLength + commentLength + 2 ||
            data[headerSize + nameLength] != 0 || data[typeStart + typeLength] != 0 || data[typeStart + typeLength + commentLength + 1] != 0)
            throw new PlcCommunicationException("ADS 符号描述长度不正确。");

        uint size = AdsDirectConnection.GetUInt(data, 12);
        if (size == 0 || size > AdsDirectConnection.MaxDataSize) throw new PlcTagException("ADS 符号长度超出驱动支持范围。");
        string declaration = Encoding.GetEncoding(28591).GetString(data, typeStart, typeLength).Trim();
        return new AdsSymbol((int)size,
            AdsDirectConnection.GetUInt(data, 16), AdsDirectConnection.GetUInt(data, 20), declaration);
    }

    public void ValidateWritable()
    {
        const uint readOnly = 1 << 5;
        if ((_flags & readOnly) != 0) throw new PlcTagException("ADS 符号为只读。");
    }

    public void ValidateElement(PlcDataType arrayType)
    {
        ValidateDirectValue();
        var expected = DataTypeCode(arrayType);
        if (_type != expected || PrimitiveTypeCode(Declaration) != expected || Size != PlcDataTypeHelper.GetElementSize(arrayType))
            throw new PlcTagException($"ADS 数组元素与 {arrayType} 的类型或长度不匹配。");
    }

    public void ValidateString()
    {
        ValidateDirectValue();
        if (_type != 30) throw new PlcTagException($"ADS 符号类型 {Declaration} 与 String 不匹配。");
    }

    public int ValidateNumeric(PlcDataType type, int count, int elementOffset)
    {
        ValidateDirectValue();
        uint expected = DataTypeCode(type);
        int width = PlcDataTypeHelper.GetElementSize(type);
        if (!PlcDataTypeHelper.IsArray(type))
        {
            if (_type != expected || PrimitiveTypeCode(Declaration) != expected || Size != width || elementOffset != 0)
                throw new PlcTagException($"ADS 符号类型或长度与 {type} 不匹配。请在符号路径填写单个元素的下标。");
            return 0;
        }

        Match match = ArrayDeclaration.Match(Declaration);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lower) ||
            !int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int upper) ||
            PrimitiveTypeCode(match.Groups[3].Value) != expected || (_type != 65 && _type != expected))
            throw new PlcTagException($"ADS 符号类型 {Declaration} 与 {type} 不匹配，数组需要一维基本类型。");

        long elements = (long)upper - lower + 1;
        if (elements <= 0 || elements * width != Size || count <= 0 || elementOffset < 0 || (long)elementOffset + count > elements)
            throw new PlcTagException("ADS 数组元素数量或偏移超过 PLC 符号的配置范围。");
        return lower;
    }

    private void ValidateDirectValue()
    {
        // Packed bits, references and interface pointers are not ordinary byte-addressable values.
        const uint indirectOrPacked = (1 << 1) | (1 << 2) | (1 << 4);
        if ((_flags & indirectOrPacked) != 0)
            throw new PlcTagException("ADS 不支持压缩位、引用或指针符号。请配置基本类型变量。");
    }

    private static uint DataTypeCode(PlcDataType type) => type switch
    {
        PlcDataType.Bool or PlcDataType.BoolArray => 33,
        PlcDataType.Byte or PlcDataType.ByteArray or PlcDataType.UInt8 or PlcDataType.UInt8Array => 17,
        PlcDataType.Int8 or PlcDataType.Int8Array => 16,
        PlcDataType.Int16 or PlcDataType.Int16Array => 2,
        PlcDataType.UInt16 or PlcDataType.UInt16Array => 18,
        PlcDataType.Int32 or PlcDataType.Int32Array => 3,
        PlcDataType.UInt32 or PlcDataType.UInt32Array => 19,
        PlcDataType.Int64 or PlcDataType.Int64Array => 20,
        PlcDataType.UInt64 or PlcDataType.UInt64Array => 21,
        PlcDataType.Float or PlcDataType.FloatArray => 4,
        PlcDataType.Double or PlcDataType.DoubleArray => 5,
        _ => throw new NotSupportedException($"ADS 不支持数据类型 {type}。")
    };

    private static uint PrimitiveTypeCode(string type) => type.ToUpperInvariant() switch
    {
        "BOOL" => 33,
        "USINT" or "BYTE" => 17,
        "SINT" => 16,
        "INT" => 2,
        "UINT" or "WORD" => 18,
        "DINT" => 3,
        "UDINT" or "DWORD" => 19,
        "LINT" => 20,
        "ULINT" or "LWORD" => 21,
        "REAL" => 4,
        "LREAL" => 5,
        _ => 0
    };
}
