using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Keyence;

internal sealed partial class KeyenceKvClient(PlcConnectionOptions options) : NativeTcpClient(options, supportsUdp: true),
    IAsyncPlcBatchReadClient, IPlcBatchReadClient, IAsyncPlcBatchWriteClient, IPlcStringWriter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private readonly AsciiRegisters registers = new(options);

    public override async ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType dataType, int elementCount,
        int elementOffset, CancellationToken cancellationToken)
    {
        var spec = KeyenceAddress.Parse(address, dataType, elementCount, elementOffset, registers.RawNumbers);
        var tokens = await ReadTokensAsync(spec, spec.FieldCount, cancellationToken).ConfigureAwait(false);
        return Decode(dataType, tokens, 0, elementCount, spec.Registers);
    }

    private async ValueTask<string[]> ReadTokensAsync(KeyenceAddress spec, int count, CancellationToken token)
    {
        var values = new string[count];
        for (int offset = 0; offset < count;)
        {
            int length = Math.Min(spec.MaxElementsPerCommand, count - offset);
            string address = spec.WireAddress(spec.Position + offset * spec.Width);
            string command = length == 1 ? $"RD {address}" : FormattableString.Invariant($"RDS {address} {length}");
            string reply = await CommandAsync(command, false, token).ConfigureAwait(false);
            string[] fields = reply.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != length)
                throw new PlcProtocolException(PlcReadFailureScope.Batch, "KV response contains an unexpected number of values.");
            fields.CopyTo(values, offset);
            offset += length;
        }
        return values;
    }

    private static string[] SplitInput(PlcDataType dataType, string valueText) =>
        PlcDataTypeHelper.IsArray(dataType)
            ? valueText.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            : [valueText.Trim()];

    public ValueTask WriteStringAsync(string address, string value, int capacity, int elementOffset, CancellationToken cancellationToken) =>
        WriteValueAsync(address, PlcDataType.String, value, capacity, elementOffset, cancellationToken);

    public override ValueTask WriteAsync(string address, PlcDataType dataType, string valueText,
        int elementOffset, CancellationToken cancellationToken)
    {
        if (dataType == PlcDataType.String) throw new ArgumentException("KV 字符串写入需要指定容量。");
        return WriteValueAsync(address, dataType, valueText, null, elementOffset, cancellationToken);
    }

    private async ValueTask WriteValueAsync(string address, PlcDataType type, string text, int? capacity,
        int offset, CancellationToken token)
    {
        var input = SplitInput(type, text);
        int count = capacity ?? input.Length;
        var spec = KeyenceAddress.Parse(address, type, count, offset, registers.RawNumbers);
        if (spec.Area == "CR") throw new ArgumentException("KV CR 区只读。");
        string[] fields;
        if (spec.Registers is { } range)
        {
            byte[] data = registers.Encode(range, type, count, text);
            if (range.Preserve)
            {
                var current = await ReadTokensAsync(spec, range.Words, token).ConfigureAwait(false);
                data = AsciiRegisters.Merge(range, type, count, data, ParseWords(current, 0, range.Words));
            }
            fields = FormatWords(data);
        }
        else fields = Array.ConvertAll(input, value => EncodeValue(type, value));
        await WriteFieldsAsync(spec, fields, token).ConfigureAwait(false);
    }

    private static byte[] ParseWords(string[] fields, int start, int count)
    {
        var data = new byte[count * 2];
        for (int i = 0; i < count; i++)
        {
            if (!ushort.TryParse(fields[start + i], NumberStyles.None, Invariant, out ushort word))
                throw new PlcProtocolException(PlcReadFailureScope.Tag, "KV 返回了无效的寄存器值。");
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(i * 2), word);
        }
        return data;
    }

    private static string[] FormatWords(byte[] data)
    {
        var fields = new string[data.Length / 2];
        for (int i = 0; i < fields.Length; i++)
            fields[i] = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i * 2)).ToString(Invariant);
        return fields;
    }

    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        return Math.Max(1, PlanBatch(requests, start).Count);
    }

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(IReadOnlyList<PlcBatchWriteRequest> requests,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        var (first, fields, count) = PlanBatch(requests, 0);
        if (first == null || count < 2 || count != requests.Count)
            throw new ArgumentException("KV WRS 批写要求同区、同格式、地址连续且不超过单帧上限。", nameof(requests));
        await WriteFieldsAsync(first, fields.ToArray(), cancellationToken).ConfigureAwait(false);
        return new Exception?[count];
    }

    private (KeyenceAddress? First, List<string> Fields, int Count) PlanBatch(
        IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        KeyenceAddress? first = null;
        var fields = new List<string>();
        int count = 0;
        for (int i = start; i < requests.Count; i++)
        {
            var item = requests[i];
            if (item?.ValueText == null) break;
            try
            {
                var spec = KeyenceAddress.Parse(item.Address, item.DataType, item.ElementCount, item.ElementOffset, registers.RawNumbers);
                if (spec.Area == "CR" || spec.Registers is { Preserve: true }) break;
                // Position normalizes R15 -> R100. Only join exactly adjacent ranges, never fill a gap.
                if (first != null && (first.Area != spec.Area || first.Format != spec.Format ||
                    spec.Position != first.Position + fields.Count * first.Width)) break;
                if (spec.FieldCount > spec.MaxElementsPerCommand - fields.Count) break;
                var input = SplitInput(item.DataType, item.ValueText);
                if (item.DataType != PlcDataType.String && input.Length != item.ElementCount) break;
                var encoded = spec.Registers is { } range
                    ? FormatWords(registers.Encode(range, item.DataType, item.ElementCount, item.ValueText))
                    : Array.ConvertAll(input, value => EncodeValue(item.DataType, value));
                first ??= spec;
                fields.AddRange(encoded);
                count++;
            }
            catch (Exception error) when (error is ArgumentException or FormatException or OverflowException)
            {
                // A malformed entry is handled by the existing individual write path.
                break;
            }
        }
        return (first, fields, count);
    }

    private async ValueTask WriteFieldsAsync(KeyenceAddress spec, string[] fields, CancellationToken cancellationToken)
    {
        for (int offset = 0; offset < fields.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int length = Math.Min(spec.MaxElementsPerCommand, fields.Length - offset);
            string device = spec.WireAddress(spec.Position + offset * spec.Width);
            string command = length == 1 ? $"WR {device} {fields[offset]}"
                : FormattableString.Invariant($"WRS {device} {length} {string.Join(" ", fields, offset, length)}");
            string reply = await CommandAsync(command, true, cancellationToken).ConfigureAwait(false);
            if (reply != "OK")
                throw new PlcProtocolException(PlcReadFailureScope.Batch, "KV write acknowledgement is invalid.");
            offset += length;
        }
    }

    private async ValueTask<string> CommandAsync(string command, bool writing, CancellationToken token)
    {
        byte[] response = await ExchangeAsync(Encoding.ASCII.GetBytes(command + "\r"), (byte)'\n', writing, token)
            .ConfigureAwait(false);
        if (response.Length < 3 || response[^2] != '\r')
            throw new PlcProtocolException(PlcReadFailureScope.Batch, "KV response must end with CR LF.");
        string reply = Encoding.ASCII.GetString(response, 0, response.Length - 2);
        if (reply.Length == 2 && reply[0] == 'E' && char.IsAsciiDigit(reply[1]))
        {
            // E0/E1 can apply to a single device address or a consecutive range.
            var scope = reply is "E0" or "E1" or "E4" or "E6" ? PlcReadFailureScope.Tag : PlcReadFailureScope.Device;
            throw new PlcProtocolException(scope, "KV Host Link PLC returned " + reply + ".", reply);
        }
        return reply;
    }

    private PlcReadResult Decode(PlcDataType type, string[] fields, int offset, int count, RegisterSpan? span)
    {
        object value;
        try
        {
            if (span is { } range)
                value = registers.Decode(range, type, count, ParseWords(fields, offset, range.Words));
            else if (PlcDataTypeHelper.IsArray(type))
            {
                var values = PlcDataTypeHelper.CreateArray(type, count);
                for (int i = 0; i < count; i++) values.SetValue(DecodeValue(type, fields[offset + i]), i);
                value = values;
            }
            else value = DecodeValue(type, fields[offset]);
        }
        catch (Exception error) when (error is FormatException or OverflowException)
        {
            throw new PlcProtocolException(PlcReadFailureScope.Tag, "Invalid value in KV response.", innerException: error);
        }
        return new PlcReadResult(0, type.ToString(), value);
    }

    private static object DecodeValue(PlcDataType type, string value) => type switch
    {
        PlcDataType.Bool or PlcDataType.BoolArray => value switch { "0" => false, "1" => true, _ => throw new FormatException() },
        PlcDataType.Int16 or PlcDataType.Int16Array => short.Parse(value, NumberStyles.AllowLeadingSign, Invariant),
        PlcDataType.UInt16 or PlcDataType.UInt16Array => ushort.Parse(value, NumberStyles.None, Invariant),
        PlcDataType.Int32 or PlcDataType.Int32Array => int.Parse(value, NumberStyles.AllowLeadingSign, Invariant),
        PlcDataType.UInt32 or PlcDataType.UInt32Array => uint.Parse(value, NumberStyles.None, Invariant),
        PlcDataType.Float or PlcDataType.FloatArray => BitConverter.UInt32BitsToSingle(uint.Parse(value, NumberStyles.None, Invariant)),
        _ => throw new ArgumentException("Unsupported KV data type.")
    };

    private static string EncodeValue(PlcDataType type, string text)
    {
        if (type is PlcDataType.Bool or PlcDataType.BoolArray && bool.TryParse(text, out bool bit))
            return bit ? "1" : "0";
        if (type is PlcDataType.Float or PlcDataType.FloatArray)
            return BitConverter.SingleToUInt32Bits(float.Parse(text, NumberStyles.Float, Invariant)).ToString(Invariant);
        object value = DecodeValue(type, text);
        return value is bool boolean ? boolean ? "1" : "0" : Convert.ToString(value, Invariant)!;
    }
}
