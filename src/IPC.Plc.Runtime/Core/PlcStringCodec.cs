using System.Text;

namespace IPC.Plc.Communication.Core;

/// <summary>按固定字节容量编解码字符串，容量不包含协议头和终止符。 Encodes and decodes fixed-size strings. Byte capacities exclude protocol headers and terminators.</summary>
public static class PlcStringCodec
{
    /// <summary>按字节容量截断并补零至对齐长度，UTF-8 仅保留完整字符。 Truncates to byte capacity and zero-pads to the aligned length, preserving whole UTF-8 characters.</summary>
    /// <param name="text">需要编码的文本。 Text to encode.</param>
    /// <param name="capacity">有效负载的字节容量，不含协议头。 Payload capacity in bytes, excluding protocol headers.</param>
    /// <param name="encoding">用于转换字符和字节的编码。 Encoding for converting between text and bytes.</param>
    /// <param name="alignment">输出字节数的对齐单位，默认为 1。 Output alignment in bytes, default 1.</param>
    public static byte[] EncodeFixed(string? text, int capacity, Encoding encoding, int alignment = 1)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (alignment <= 0) throw new ArgumentOutOfRangeException(nameof(alignment));
        byte[] result = new byte[checked((checked(capacity + alignment - 1) / alignment) * alignment)];
        byte[] encoded = encoding.GetBytes(text ?? string.Empty);
        int length = Math.Min(capacity, encoded.Length);
        // Do not split a UTF-8 character at the configured byte boundary.
        if (encoding.CodePage == Encoding.UTF8.CodePage && length < encoded.Length)
            while (length > 0 && (encoded[length] & 0xc0) == 0x80) length--;
        encoded.AsSpan(0, length).CopyTo(result);
        return result;
    }

    /// <summary>从给定字节偏移读取字符串，遇到零字节或达到容量时停止。 Decodes from the byte offset up to the first zero byte or the capacity limit.</summary>
    /// <param name="data">包含字符串的字节缓冲区。 Byte buffer containing the string.</param>
    /// <param name="offset">起始字节的零基索引。 Zero-based index of the first byte.</param>
    /// <param name="capacity">有效负载的字节容量，不含协议头。 Payload capacity in bytes, excluding protocol headers.</param>
    /// <param name="encoding">用于转换字符和字节的编码。 Encoding for converting between text and bytes.</param>
    public static string DecodeFixed(byte[] data, int offset, int capacity, Encoding encoding)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (offset < 0 || offset > data.Length || capacity > data.Length - offset)
            throw new InvalidOperationException("字符串读取响应长度不足。");
        int length = 0;
        while (length < capacity && data[offset + length] != 0) length++;
        return encoding.GetString(data, offset, length);
    }

    /// <summary>容量为奇数时，将最后一个寄存器中相邻的原字节写回缓冲区。 For an odd capacity, restores the adjacent byte of the final register in the output buffer.</summary>
    /// <param name="encoded">按完整寄存器对齐的待写缓冲区。 Write buffer aligned to whole registers.</param>
    /// <param name="capacity">有效负载的字节容量，不含协议头。 Payload capacity in bytes, excluding protocol headers.</param>
    /// <param name="lastRegister">末尾寄存器原有的两个字节。 Two original bytes of the last register.</param>
    public static void PreserveRegisterTail(byte[] encoded, int capacity, byte[] lastRegister)
    {
        if ((capacity & 1) == 0) return;
        if (lastRegister.Length != 2 || encoded.Length != capacity + 1)
            throw new InvalidOperationException("保留字符串末尾相邻字节时，寄存器响应长度无效。");
        encoded[capacity] = lastRegister[1];
    }
}
