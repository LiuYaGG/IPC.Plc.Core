using System.Text;
using System.Text.Json;

namespace IPC.Plc.Communication.Core;

/// <summary>管理寄存器字符串的负载编码，独立于帧编码和数值字序。 Manages register string encoding independently of frame encoding and numeric word order.</summary>
public static class PlcStringEncoding
{
    /// <summary>从驱动选项 stringEncoding 解析 ASCII、Latin1、UTF-8 或 GB18030，未指定时使用默认编码。 Resolves ASCII, Latin1, UTF-8 or GB18030 from the stringEncoding driver option and uses the fallback when unspecified.</summary>
    /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
    /// <param name="fallback">未配置字符串编码时使用的编码。 Encoding used when the string encoding is unspecified.</param>
    public static Encoding Resolve(PlcConnectionOptions? options, Encoding fallback)
    {
        return ResolveJson(options?.DriverOptionsJson, fallback);
    }

    internal static Encoding ResolveJson(string? json, Encoding fallback)
    {
        if (fallback == null) throw new ArgumentNullException(nameof(fallback));
        if (string.IsNullOrWhiteSpace(json)) return fallback;
        using var document = JsonDocument.Parse(json!);
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException("驱动配置需要 JSON 对象。");
        string? name = null;
        foreach (var property in document.RootElement.EnumerateObject())
            if (property.Name.Equals("stringEncoding", StringComparison.OrdinalIgnoreCase))
                name = property.Value.GetString()?.Trim();

        return name?.ToUpperInvariant() switch
        {
            null or "" or "DEFAULT" => fallback,
            "ASCII" => Encoding.GetEncoding(20127, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback),
            "UTF8" or "UTF-8" => new UTF8Encoding(false, true),
            "LATIN1" or "LATIN-1" or "ISO88591" or "ISO-8859-1" => Encoding.GetEncoding(28591, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback),
#if NETFRAMEWORK
            "GB18030" => Encoding.GetEncoding(54936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback),
#else
            "GB18030" => CodePagesEncodingProvider.Instance.GetEncoding(54936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)
                ?? throw new NotSupportedException("此环境缺少 GB18030 编码。"),
#endif
            _ => throw new ArgumentException("不支持的 PLC 字符串编码 " + name)
        };
    }

    /// <summary>拒绝内嵌空字符和编码后超出容量的文本，将剩余字节补零并对齐到完整寄存器。 Rejects embedded nulls and encoded text exceeding capacity, then zero-pads to a whole number of registers.</summary>
    /// <param name="text">需要编码的文本。 Text to encode.</param>
    /// <param name="capacity">有效负载的字节容量，不含协议头。 Payload capacity in bytes, excluding protocol headers.</param>
    /// <param name="encoding">用于转换字符和字节的编码。 Encoding for converting between text and bytes.</param>
    /// <returns>长度为偶数的寄存器缓冲区，奇数容量的末尾另有一个对齐字节。 Even-length register buffer with one alignment byte for odd capacities.</returns>
    /// <exception cref="ArgumentException">文本包含空字符或编码结果超过容量。 The text contains a null character or the encoded size exceeds capacity.</exception>
    public static byte[] EncodeRegisterString(string text, int capacity, Encoding encoding)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        text ??= string.Empty;
        if (text.IndexOf('\0') >= 0) throw new ArgumentException("字符串不能包含空字符。", nameof(text));
        if (encoding.GetByteCount(text) > capacity)
            throw new ArgumentException("字符串编码后的字节数超过配置长度，已取消写入。");
        var result = new byte[checked(capacity + capacity % 2)];
        encoding.GetBytes(text, 0, text.Length, result, 0);
        return result;
    }

    /// <summary>仅解码容量内首个零字节之前的内容，忽略寄存器对齐字节。 Decodes up to the first zero byte within capacity and ignores register alignment padding.</summary>
    /// <param name="data">包含字符串的字节缓冲区。 Byte buffer containing the string.</param>
    /// <param name="capacity">有效负载的字节容量，不含协议头。 Payload capacity in bytes, excluding protocol headers.</param>
    /// <param name="encoding">用于转换字符和字节的编码。 Encoding for converting between text and bytes.</param>
    public static string DecodeRegisterString(byte[] data, int capacity, Encoding encoding)
    {
        if (capacity <= 0 || capacity > data.Length)
            throw new ArgumentOutOfRangeException(nameof(capacity), "读取的寄存器数据不足。");
        int end = Array.IndexOf(data, (byte)0, 0, capacity);
        return encoding.GetString(data, 0, end < 0 ? capacity : end);
    }
}
