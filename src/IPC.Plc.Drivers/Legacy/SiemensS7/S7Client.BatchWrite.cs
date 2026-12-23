using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.SiemensS7;

public sealed partial class S7Client
{
    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        if (start == requests.Count - 1) return 1;
        return Math.Max(1, PlanWrite(requests, start).Count);
    }

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        var batch = PlanWrite(requests, 0);
        if (batch.First == null || batch.Count < 2 || batch.Count != requests.Count)
            throw new ArgumentException("S7 批写要求同一区域和 DB 内连续的数据，且不超过单帧限制。", nameof(requests));

        if (!IsConnected) await ConnectAsync(cancellationToken).ConfigureAwait(false);
        if (batch.Data.Count > GetMaxWriteDataBytesPerPacket())
            throw new InvalidOperationException("S7 重新协商的 PDU 容量不足，未发送批写请求。");
        await WriteBytesAsync(batch.First, batch.Data.ToArray(), cancellationToken).ConfigureAwait(false);
        return new Exception?[batch.Count];
    }

    // A single Write Var item, in caller order. Never combine bit, string, or byte writes.
    private (S7Address? First, List<byte> Data, int Count) PlanWrite(
        IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        S7Address? first = null;
        var data = new List<byte>();
        // Setup Communication accepts PDUs of at least 64 bytes, with 28 bytes of write overhead.
        int limit = IsConnected ? GetMaxWriteDataBytesPerPacket() : 64 - 28;
        int count = 0;
        for (int i = start; i < requests.Count; i++)
        {
            try
            {
                var item = requests[i];
                if (item == null || item.ElementCount <= 0) break;
                var type = item.DataType;
                if (type == PlcDataType.String || S7DataCodec.IsBoolType(type) ||
                    (!PlcTemporal.IsTemporal(type) && PlcDataTypeHelper.GetElementSize(type) < 2)) break;

                var address = BuildAddress(item.Address, type, item.ElementOffset);
                if (address.BitOffset != 0 || address.Area == 0x81) break;
                if (first != null && (first.Area != address.Area || first.DbNumber != address.DbNumber ||
                    address.ByteOffset != first.ByteOffset + data.Count)) break;
                var bytes = EncodeValue(type, item.ValueText, item.ElementCount);
                if (bytes.Length == 0 || bytes.Length > limit - data.Count) break;
                if (PlcDataTypeHelper.IsArray(type) && bytes.Length / PlcDataTypeHelper.GetElementSize(type) > item.ElementCount)
                    break;
                address.AddByteOffset(bytes.Length - 1);
                first ??= address;
                data.AddRange(bytes);
                count++;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                // The caller processes the rejected item separately using the single-write path.
                break;
            }
        }
        return (first, data, count);
    }
}
