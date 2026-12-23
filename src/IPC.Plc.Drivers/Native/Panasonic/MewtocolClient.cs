using System.Buffers;
using System.Globalization;
using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Panasonic;

internal sealed class MewtocolClient : NativeTcpClient, IPlcBatchReadClient, IAsyncPlcBatchReadClient, IAsyncPlcBatchWriteClient
{
    private readonly string _station;

    public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests) =>
        ReadManyAsync(requests, CancellationToken.None).AsTask().GetAwaiter().GetResult();

    public ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken token) =>
        NativeRangeBatch.ReadAsync(this, "MEWTOCOL-COM", requests, request =>
        {
            var point = MewtocolPoint.Parse(request.Address, request.DataType, request.ElementCount, request.ElementOffset);
            return new(point.Area, point.Start, point.Units, point.UnitBytes, point.MaxReadUnits);
        }, (range, ct) => ReadAreaAsync(new(range.Area, range.Start, range.Units), ct), token);

    public MewtocolClient(PlcConnectionOptions options) : base(options, supportsUdp: true)
    {
        if (options.Rack is < 1 or > 99)
            throw new ArgumentOutOfRangeException(nameof(options.Rack), "MEWTOCOL station must be between 1 and 99.");
        _station = options.Rack.ToString("D2", CultureInfo.InvariantCulture);
    }

    public override async ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType dataType, int elementCount,
        int elementOffset, CancellationToken cancellationToken)
    {
        var point = MewtocolPoint.Parse(address, dataType, elementCount, elementOffset);
        var bytes = await ReadAreaAsync(point, cancellationToken).ConfigureAwait(false);
        return LittleEndianPlcValue.Decode(dataType, elementCount, bytes);
    }

    private async ValueTask<byte[]> ReadAreaAsync(MewtocolPoint point, CancellationToken token)
    {
        var buffer = new byte[point.Units * point.UnitBytes];
        for (int start = 0; start < point.Units;)
        {
            int count = Math.Min(point.Units - start, point.MaxReadUnits);
            int position = point.Start + start;
            string command = point.IsContact ? ContactCommand("RC", point.WireCode, position, count, null, 0)
                : RegisterCommand("RD", point.WireCode, position, count);
            string payload = await SendAsync(command, false, token).ConfigureAwait(false);
            if (point.IsContact)
            {
                if (payload.Length != count || payload.AsSpan().ContainsAnyExcept('0', '1'))
                    throw new PlcProtocolException(PlcReadFailureScope.Session, "MEWTOCOL contact payload is invalid.");
                for (int i = 0; i < count; i++)
                    buffer[start + i] = (byte)(payload[i] - '0');
            }
            else
            {
                if (payload.Length != count * 4 || !TryDecodeRegisters(payload, buffer.AsSpan(start * 2, count * 2)))
                    throw new PlcProtocolException(PlcReadFailureScope.Session, "MEWTOCOL register payload is invalid.");
            }
            start += count;
        }
        return buffer;
    }

    private static bool TryDecodeRegisters(string payload, Span<byte> destination)
    {
#if NET9_0_OR_GREATER
        return Convert.FromHexString(payload, destination, out _, out int written) == OperationStatus.Done &&
               written == destination.Length;
#else
        for (int i = 0; i < destination.Length; i++)
            if (!byte.TryParse(payload.AsSpan(i * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out destination[i]))
                return false;
        return true;
#endif
    }

    public override async ValueTask WriteAsync(string address, PlcDataType dataType, string valueText,
        int elementOffset, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (point, bytes) = EncodeWrite(address, dataType, valueText, elementOffset);
        await WriteAreaAsync(point, bytes, cancellationToken).ConfigureAwait(false);
    }

    private static (MewtocolPoint Point, byte[] Bytes) EncodeWrite(string address, PlcDataType dataType,
        string valueText, int elementOffset)
    {
        string[] values = PlcDataTypeHelper.IsArray(dataType)
            ? valueText.Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
            : [valueText.Trim()];
        var point = MewtocolPoint.Parse(address, dataType, values.Length, elementOffset);
        if (point.Area == "X")
            throw new PlcTagException("MEWTOCOL external input X is read-only.");
        return (point, LittleEndianPlcValue.Encode(dataType, values));
    }

    // A '%' frame including CR can carry up to 118 characters. A register write
    // uses 20 fixed characters and four per word; 24 words also align 64-bit values.
    private static int MaxWriteUnits(MewtocolPoint point) => point.IsContact ? 8 : 24;

    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start) =>
        Math.Max(1, PlanWrite(requests, start, null, default).Count);

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var bytes = new List<byte>(48);
        var (point, count) = PlanWrite(requests, 0, bytes, cancellationToken);
        if (count < 2 || count != requests.Count)
            throw new ArgumentException("MEWTOCOL writes must form one contiguous WD or WC frame.", nameof(requests));
        await WriteAreaAsync(point, bytes.ToArray(), cancellationToken).ConfigureAwait(false);
        return new Exception?[count];
    }

    private static (MewtocolPoint Point, int Count) PlanWrite(IReadOnlyList<PlcBatchWriteRequest> requests,
        int start, List<byte>? bytes, CancellationToken token)
    {
        MewtocolPoint span = default;
        int i = start;
        for (; i < requests.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var item = requests[i];
            if (item == null || item.ValueText == null || item.ElementCount <= 0 ||
                item.DataType is PlcDataType.Byte or PlcDataType.ByteArray) break;
            try
            {
                var (point, data) = EncodeWrite(item.Address, item.DataType, item.ValueText, item.ElementOffset);
                // Match actual write extents, never fill gaps in partially written arrays.
                if (data.Length > (long)item.ElementCount * PlcDataTypeHelper.GetElementSize(item.DataType) ||
                    point.Units > MaxWriteUnits(point) - span.Units) break;
                if (i == start) span = point;
                else
                {
                    if (point.Area != span.Area || point.Start != span.EndExclusive) break;
                    span = span with { Units = span.Units + point.Units };
                }
                bytes?.AddRange(data);
            }
            catch (Exception ex) when (ex is PlcTagException or ArgumentException or FormatException or OverflowException)
            {
                // The invalid item is handled by the normal single-write path.
                break;
            }
        }
        return (span, i - start);
    }

    private async ValueTask WriteAreaAsync(MewtocolPoint point, byte[] bytes, CancellationToken cancellationToken)
    {
        int maxUnits = MaxWriteUnits(point);
        for (int start = 0; start < point.Units;)
        {
            int count = Math.Min(point.Units - start, maxUnits);
            string command = point.IsContact
                ? ContactCommand("WC", point.WireCode, point.Start + start, count, bytes, start)
                : RegisterCommand("WD", point.WireCode, point.Start + start, count) +
                    Convert.ToHexString(bytes, start * 2, count * 2);
            string payload = await SendAsync(command, true, cancellationToken).ConfigureAwait(false);
            if (payload.Length != 0)
                throw new PlcProtocolException(PlcReadFailureScope.Session, "MEWTOCOL write acknowledgment contains unexpected data.");
            start += count;
        }
    }

    private static string RegisterCommand(string operation, char code, int start, int count) =>
        FormattableString.Invariant($"{operation}{code}{start:D5}{start + count - 1:D5}");

    private static string ContactCommand(string operation, char code, int start, int count, byte[]? values, int offset)
    {
        var command = new StringBuilder(operation);
        command.Append(count == 1 ? "S" : "P" + count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < count; i++)
        {
            int contact = start + i;
            command.Append(code).Append((contact / 16).ToString("D3", CultureInfo.InvariantCulture))
                .Append((contact % 16).ToString("X1", CultureInfo.InvariantCulture));
            if (values != null)
                command.Append(values[offset + i] == 0 ? '0' : '1');
        }
        return command.ToString();
    }

    private async ValueTask<string> SendAsync(string command, bool writing, CancellationToken cancellationToken)
    {
        string body = "%" + _station + "#" + command;
        byte[] request = Encoding.ASCII.GetBytes(body + Checksum(body).ToString("X2", CultureInfo.InvariantCulture) + "\r");
        byte[] response = await ExchangeAsync(request, 13, writing, cancellationToken).ConfigureAwait(false);
        if (response.Length is < 9 or > 118 || response[^1] != 13 || response.AsSpan().ContainsAnyInRange((byte)128, byte.MaxValue))
            throw new PlcProtocolException(PlcReadFailureScope.Session, "Invalid MEWTOCOL response frame.");
        string reply = Encoding.ASCII.GetString(response, 0, response.Length - 3);
        if (!reply.StartsWith("%" + _station, StringComparison.Ordinal))
            throw new PlcProtocolException(PlcReadFailureScope.Session, "MEWTOCOL response station or header mismatch.");
        if (!byte.TryParse(response.AsSpan(response.Length - 3, 2), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out var received) || Checksum(reply) != received)
            throw new PlcProtocolException(PlcReadFailureScope.Session, "MEWTOCOL response BCC mismatch.");
        if (reply[3] == '!' && reply.Length == 6 &&
            byte.TryParse(reply.AsSpan(4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
        {
            var scope = code is >= 0x60 and <= 0x67 ? PlcReadFailureScope.Tag : PlcReadFailureScope.Device;
            throw new PlcProtocolException(scope, $"MEWTOCOL {command[..2]} returned error 0x{code:X2}.", $"0x{code:X2}");
        }
        if (reply[3] != '$' || !reply.AsSpan(4, 2).SequenceEqual(command.AsSpan(0, 2)))
            throw new PlcProtocolException(PlcReadFailureScope.Session, "Unexpected MEWTOCOL response command.");
        return reply[6..];
    }

    private static byte Checksum(string payload)
    {
        byte bcc = 0;
        foreach (char value in payload)
            bcc ^= (byte)value;
        return bcc;
    }
}
