using System.Globalization;

namespace IPC.Plc.Communication.Core;

/// <summary>字设备的字节偏移按协议载荷中的实际顺序计算，与数值字序无关。 Byte offsets within word devices follow the protocol payload order, independent of numeric word order.</summary>
internal static class PlcWordBytes
{
    public static bool IsByteType(PlcDataType type) => type is PlcDataType.Byte or PlcDataType.ByteArray;

    public static int WordCount(int count, int elementOffset)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (elementOffset < 0) throw new ArgumentOutOfRangeException(nameof(elementOffset));
        return (int)(((long)count + (elementOffset & 1) + 1) / 2);
    }

    public static byte[] Encode(PlcDataType type, string[] values)
    {
        if (values.Length == 0 || type == PlcDataType.Byte && values.Length != 1)
            throw new ArgumentException("Byte 需要一个字节，ByteArray 需要至少一个字节。", nameof(values));
        var data = new byte[values.Length];
        for (int i = 0; i < data.Length; i++)
            data[i] = byte.Parse(values[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
        return data;
    }

    public static object Decode(PlcDataType type, byte[] data, int count, int elementOffset)
    {
        if (type == PlcDataType.Byte) count = 1;
        int start = elementOffset & 1;
        if (elementOffset < 0 || count <= 0 || count > data.Length - start)
            throw new InvalidOperationException("PLC 返回的字节数量不足。");
        if (type == PlcDataType.Byte) return data[start];
        var result = new byte[count];
        Buffer.BlockCopy(data, start, result, 0, count);
        return result;
    }

    public static bool NeedsMerge(int count, int elementOffset) => ((count | elementOffset) & 1) != 0;

    // Only the head and/or tail of the first and last words may lie outside the requested byte range.
    public static byte[] Merge(byte[] current, byte[] values, int elementOffset)
    {
        if (!NeedsMerge(values.Length, elementOffset)) return values;
        int length = checked(WordCount(values.Length, elementOffset) * 2);
        if (current == null || current.Length != length)
            throw new InvalidOperationException("无法保留相邻字节，PLC 返回的字长度无效。");
        Buffer.BlockCopy(values, 0, current, elementOffset & 1, values.Length);
        return current;
    }
}
