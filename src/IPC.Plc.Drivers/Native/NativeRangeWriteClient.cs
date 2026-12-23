using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native;

// A batch must be equivalent to one legal array write, including any area, slot,
// element offset and frame-size restrictions enforced by the original driver.
internal abstract class NativeRangeWriteClient(PlcConnectionOptions options, bool supportsUdp = false) :
    NativeTcpClient(options, supportsUdp), IAsyncPlcBatchWriteClient
{
    protected abstract NativeReadRange GetWriteRange(string address, PlcDataType type, int count, int offset);
    protected virtual int MaxWriteUnits(NativeReadRange range) => range.MaxReadUnits;

    private static PlcDataType? ArrayType(PlcDataType type) => type switch
    {
        PlcDataType.Bool or PlcDataType.BoolArray => PlcDataType.BoolArray,
        PlcDataType.Int16 or PlcDataType.Int16Array => PlcDataType.Int16Array,
        PlcDataType.UInt16 or PlcDataType.UInt16Array => PlcDataType.UInt16Array,
        PlcDataType.Int32 or PlcDataType.Int32Array => PlcDataType.Int32Array,
        PlcDataType.UInt32 or PlcDataType.UInt32Array => PlcDataType.UInt32Array,
        PlcDataType.Int64 or PlcDataType.Int64Array => PlcDataType.Int64Array,
        PlcDataType.UInt64 or PlcDataType.UInt64Array => PlcDataType.UInt64Array,
        PlcDataType.Float or PlcDataType.FloatArray => PlcDataType.FloatArray,
        PlcDataType.Double or PlcDataType.DoubleArray => PlcDataType.DoubleArray,
        _ => null
    };

    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start) =>
        Math.Max(1, Plan(requests, start, out _, out _));

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if (requests.Count < 2 || Plan(requests, 0, out var arrayType, out var values) != requests.Count)
            throw new ArgumentException("批写要求同一存储区的同类型连续点位，且符合单帧限制。", nameof(requests));
        var first = requests[0];
        cancellationToken.ThrowIfCancellationRequested();
        await WriteAsync(first.Address, arrayType, string.Join(",", values), first.ElementOffset, cancellationToken)
            .ConfigureAwait(false);
        return new Exception?[requests.Count];
    }

    private int Plan(IReadOnlyList<PlcBatchWriteRequest> requests, int start,
        out PlcDataType arrayType, out List<string> values)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        values = new List<string>();
        var first = requests[start];
        arrayType = default;
        if (first == null || ArrayType(first.DataType) is not { } type) return 0;
        arrayType = type;
        NativeReadRange range = default;
        int count = 0;
        for (int i = start; i < requests.Count; i++)
        {
            var item = requests[i];
            if (item == null || item.ValueText == null || ArrayType(item.DataType) != type) break;
            try
            {
                string[] parts = item.ValueText.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || parts.Length > item.ElementCount ||
                    (!PlcDataTypeHelper.IsArray(item.DataType) && (parts.Length != 1 || parts[0] != item.ValueText.Trim()))) break;
                var next = GetWriteRange(item.Address, item.DataType, parts.Length, item.ElementOffset);
                if (next.Units <= 0 || next.Units > MaxWriteUnits(next)) break;
                if (count > 0 && (next.Area != range.Area || next.Start != range.EndExclusive ||
                    next.UnitBytes != range.UnitBytes)) break;
                var combined = GetWriteRange(first.Address, type, values.Count + parts.Length, first.ElementOffset);
                if (combined.Area != next.Area || combined.UnitBytes != next.UnitBytes ||
                    combined.Start != (count == 0 ? next.Start : range.Start) ||
                    combined.EndExclusive != next.EndExclusive || combined.Units > MaxWriteUnits(combined)) break;
                // Invalid values delimit the group so a valid prefix can be submitted independently.
                if (LittleEndianPlcValue.Encode(item.DataType, parts).Length != next.Units * next.UnitBytes) break;
                range = combined;
                values.AddRange(parts);
                count++;
            }
            catch (Exception ex) when (ex is PlcTagException or ArgumentException or FormatException or
                OverflowException or NotSupportedException)
            {
                break;
            }
        }
        return count;
    }
}
