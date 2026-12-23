using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Fatek;

internal sealed partial class FatekClient : NativeTcpClient, IPlcBatchReadClient, IAsyncPlcBatchReadClient, IAsyncPlcBatchWriteClient, IPlcStringWriter
{
    private readonly int station;
    private readonly AsciiRegisters registers;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public FatekClient(PlcConnectionOptions options) : base(options, supportsUdp: true)
    {
        if (options.Rack is < 1 or > 254)
            throw new ArgumentOutOfRangeException(nameof(options), "永宏 FACON 站号应为 1～254。");
        station = options.Rack;
        registers = new AsciiRegisters(options);
    }

    public override async ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType dataType, int elementCount, int elementOffset, CancellationToken cancellationToken)
    {
        var point = FatekAddress.Parse(address, dataType, elementCount, elementOffset, registers.RawNumbers);
        if (point.Registers is { } span)
        {
            var data = await ReadWordsAsync(point, span.Offset, span.Words, cancellationToken).ConfigureAwait(false);
            return Result(dataType, registers.Decode(span, dataType, elementCount, data));
        }
        var array = PlcDataTypeHelper.IsArray(dataType) ? PlcDataTypeHelper.CreateArray(dataType, elementCount) : null;
        for (int i = 0; i < elementCount;)
        {
            int length = Math.Min(elementCount - i, point.MaxElementsPerFrame);
            string data = await RequestAsync(point.IsBit ? "44" : "46", CountHex(length) + point.At(elementOffset + i),
                length * point.Width, false, cancellationToken).ConfigureAwait(false);
            if (array == null) return Result(dataType, Decode(data.AsSpan(), dataType));
            for (int j = 0; j < length; j++)
                array.SetValue(Decode(data.AsSpan(j * point.Width, point.Width), dataType), i + j);
            i += length;
        }
        return Result(dataType, array!);
    }

    private async ValueTask<byte[]> ReadWordsAsync(FatekAddress point, int offset, int count, CancellationToken token)
    {
        var bytes = new byte[count * 2];
        for (int i = 0; i < count;)
        {
            int size = Math.Min(count - i, point.MaxElementsPerFrame);
            var data = await RequestAsync("46", CountHex(size) + point.At(offset + i), size * 4, false, token).ConfigureAwait(false);
            for (int j = 0; j < size; j++)
            {
                var word = (ushort)Decode(data.AsSpan(j * 4, 4), PlcDataType.UInt16);
                BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan((i + j) * 2), word);
            }
            i += size;
        }
        return bytes;
    }

    private static void AppendWords(StringBuilder payload, byte[] data)
    {
        for (int i = 0; i < data.Length; i += 2)
            payload.Append(BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i)).ToString("X4", Invariant));
    }

    private static string[] SplitValues(PlcDataType dataType, string valueText) =>
        PlcDataTypeHelper.IsArray(dataType)
            ? valueText.Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : new[] { valueText.Trim() };

    public ValueTask WriteStringAsync(string address, string value, int capacity, int elementOffset, CancellationToken cancellationToken) =>
        WriteValueAsync(address, PlcDataType.String, value, capacity, elementOffset, cancellationToken);

    public override ValueTask WriteAsync(string address, PlcDataType dataType, string valueText, int elementOffset, CancellationToken cancellationToken)
    {
        if (dataType == PlcDataType.String) throw new ArgumentException("永宏字符串写入需要指定容量。");
        return WriteValueAsync(address, dataType, valueText, null, elementOffset, cancellationToken);
    }

    private async ValueTask WriteValueAsync(string address, PlcDataType dataType, string valueText, int? capacity,
        int elementOffset, CancellationToken cancellationToken)
    {
        var values = SplitValues(dataType, valueText);
        int count = capacity ?? values.Length;
        var point = FatekAddress.Parse(address, dataType, count, elementOffset, registers.RawNumbers);
        if (point.Area == "X")
            throw new FormatException("永宏 X 输入触点只读。");

        // Validate the complete value before sending the first chunk of a large write.
        var payload = new StringBuilder(values.Length * point.Width);
        if (point.Registers is { } span)
        {
            byte[] data = registers.Encode(span, dataType, count, valueText);
            if (span.Preserve)
            {
                var current = await ReadWordsAsync(point, span.Offset, span.Words, cancellationToken).ConfigureAwait(false);
                data = AsciiRegisters.Merge(span, dataType, count, data, current);
            }
            AppendWords(payload, data);
            elementOffset = span.Offset;
            count = span.Words;
        }
        else foreach (var value in values) payload.Append(Encode(value, dataType));
        await WritePayloadAsync(point, elementOffset, count, payload, cancellationToken).ConfigureAwait(false);
    }

    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        return Math.Max(1, PlanWrite(requests, start).Count);
    }

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(IReadOnlyList<PlcBatchWriteRequest> requests,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        var (first, elements, payload, count) = PlanWrite(requests, 0);
        if (count < 2 || count != requests.Count)
            throw new ArgumentException("永宏批写要求同区、同宽、地址连续且不超过单帧上限。", nameof(requests));
        await WritePayloadAsync(first, 0, elements, payload, cancellationToken).ConfigureAwait(false);
        return new Exception?[count];
    }

    private (FatekAddress First, int Elements, StringBuilder Payload, int Count) PlanWrite(
        IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        FatekAddress first = default;
        int elements = 0, count = 0;
        var payload = new StringBuilder();
        for (int i = start; i < requests.Count; i++)
        {
            var item = requests[i];
            if (item?.ValueText == null) break;
            try
            {
                var point = FatekAddress.Parse(item.Address, item.DataType, item.ElementCount, item.ElementOffset, registers.RawNumbers);
                int units = point.Registers?.Words ?? item.ElementCount;
                if (point.Area == "X" || units > point.MaxElementsPerFrame - elements || point.Registers is { Preserve: true }) break;
                // The double-register prefix selects a two-word stride. Normalize the offset once.
                int position = point.Base + (point.Registers?.Offset ?? item.ElementOffset * point.Words);
                if (count == 0) first = point with { Base = position };
                else if (point.Area != first.Area || point.Words != first.Words ||
                    position != first.Base + elements * first.Words) break;
                var values = SplitValues(item.DataType, item.ValueText);
                if (item.DataType != PlcDataType.String && values.Length != item.ElementCount) break;
                if (point.Registers is { } span)
                    AppendWords(payload, registers.Encode(span, item.DataType, item.ElementCount, item.ValueText));
                else foreach (var value in values) payload.Append(Encode(value, item.DataType));
                elements += units;
                count++;
            }
            catch (Exception error) when (error is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                // Discard a partially encoded array and let the original single write report the error.
                payload.Length = elements * first.Width;
                break;
            }
        }
        return (first, elements, payload, count);
    }

    private async ValueTask WritePayloadAsync(FatekAddress point, int elementOffset, int count, StringBuilder payload,
        CancellationToken cancellationToken)
    {
        for (int i = 0; i < count;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int length = Math.Min(count - i, point.MaxElementsPerFrame);
            string body = CountHex(length) + point.At(elementOffset + i) + payload.ToString(i * point.Width, length * point.Width);
            await RequestAsync(point.IsBit ? "45" : "47", body, 0, true, cancellationToken).ConfigureAwait(false);
            i += length;
        }
    }

    private static string CountHex(int count) => (count & 255).ToString("X2", Invariant); // 00 encodes 256 bits
    private static PlcReadResult Result(PlcDataType type, object value) => new((ushort)type, type.ToString(), value);

    private static object Decode(ReadOnlySpan<char> text, PlcDataType type)
    {
        if (!uint.TryParse(text, NumberStyles.AllowHexSpecifier, Invariant, out uint raw))
            throw InvalidFrame("数据不是十六进制数字");
        return type switch
        {
            PlcDataType.Bool or PlcDataType.BoolArray => raw switch { 0 => false, 1 => true, _ => throw InvalidFrame("触点值无效") },
            PlcDataType.Int16 or PlcDataType.Int16Array => (short)raw,
            PlcDataType.UInt16 or PlcDataType.UInt16Array => (ushort)raw,
            PlcDataType.Int32 or PlcDataType.Int32Array => (int)raw,
            PlcDataType.UInt32 or PlcDataType.UInt32Array => raw,
            PlcDataType.Float or PlcDataType.FloatArray => BitConverter.UInt32BitsToSingle(raw),
            _ => throw new NotSupportedException(type.ToString())
        };
    }

    private static string Encode(string text, PlcDataType type) => type switch
    {
        PlcDataType.Bool or PlcDataType.BoolArray => text.ToUpperInvariant() switch
        {
            "1" or "TRUE" or "ON" => "1", "0" or "FALSE" or "OFF" => "0",
            _ => throw new FormatException("永宏触点值应为 0、1、true 或 false。")
        },
        PlcDataType.Int16 or PlcDataType.Int16Array => short.Parse(text, Invariant).ToString("X4", Invariant),
        PlcDataType.UInt16 or PlcDataType.UInt16Array => ushort.Parse(text, Invariant).ToString("X4", Invariant),
        PlcDataType.Int32 or PlcDataType.Int32Array => int.Parse(text, Invariant).ToString("X8", Invariant),
        PlcDataType.UInt32 or PlcDataType.UInt32Array => uint.Parse(text, Invariant).ToString("X8", Invariant),
        PlcDataType.Float or PlcDataType.FloatArray => BitConverter.SingleToUInt32Bits(float.Parse(text, NumberStyles.Float, Invariant)).ToString("X8", Invariant),
        _ => throw new NotSupportedException(type.ToString())
    };

    private async ValueTask<string> RequestAsync(string command, string data, int expectedLength, bool writing, CancellationToken token)
    {
        string header = station.ToString("X2", Invariant) + command;
        string body = "\u0002" + header + data;
        var request = Encoding.ASCII.GetBytes(body + Checksum(Encoding.ASCII.GetBytes(body)).ToString("X2", Invariant) + "\u0003");
        var reply = await ExchangeAsync(request, 3, writing, token).ConfigureAwait(false);
        if (reply.Length < 9 || reply[0] != 2 || reply[^1] != 3 || !reply.AsSpan(1, 4).SequenceEqual(request.AsSpan(1, 4)))
            throw InvalidFrame("帧头、站号或命令不匹配");
        if (!byte.TryParse(reply.AsSpan(reply.Length - 3, 2), NumberStyles.AllowHexSpecifier, Invariant, out byte actual) ||
            Checksum(reply.AsSpan(0, reply.Length - 3)) != actual)
            throw InvalidFrame("校验和错误");
        if (reply[5] != '0')
        {
            var code = (char)reply[5];
            var reason = code switch { '2' => "数值无效", '4' => "命令或格式无效", '9' => "不支持的功能", 'A' => "地址无效", _ => "设备拒绝请求" };
            var scope = code is '5' or '6' or '7' ? PlcReadFailureScope.Device : PlcReadFailureScope.Tag;
            throw new PlcProtocolException(scope, $"永宏 FACON 返回 {code}（{reason}）。", code.ToString());
        }
        if (reply.Length != 9 + expectedLength) throw InvalidFrame("数据长度不符");
        return Encoding.ASCII.GetString(reply, 6, expectedLength);
    }

    private static byte Checksum(ReadOnlySpan<byte> bytes)
    {
        int sum = 0;
        foreach (byte value in bytes) sum += value;
        return (byte)sum;
    }

    private static PlcProtocolException InvalidFrame(string detail) =>
        new(PlcReadFailureScope.Session, $"永宏 FACON 响应无效（{detail}）。");
}
