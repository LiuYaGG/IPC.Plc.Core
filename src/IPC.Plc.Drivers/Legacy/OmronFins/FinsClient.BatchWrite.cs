using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.OmronFins;

/// <summary>通过 Omron FINS 读写设备数据。 Reads and writes device data over Omron FINS.</summary>
public sealed partial class FinsClient
{
    /// <summary>从指定索引开始计算可按原顺序合并到同一批次的写请求数。 Counts consecutive write requests that can share a batch starting at the given index.</summary>
    /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
    /// <param name="start">本次批次中首个请求的索引，从 0 开始。 Zero-based index of the first request in this batch.</param>
    /// <returns>可作为一批处理的连续请求数量。 Number of consecutive requests that can be processed together.</returns>
    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        if (start == requests.Count - 1) return 1;
        return Math.Max(1, PlanWrite(requests, start).Count);
    }

    /// <summary>异步执行一批写请求，按原顺序报告每项错误。 Executes a batch of writes asynchronously and reports errors in request order.</summary>
    /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>与请求顺序一致的异常列表，成功项为 null。 Exceptions in request order, with null for each successful item.</returns>
    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        var batch = PlanWrite(requests, 0);
        if (batch.First == null || batch.Count < 2 || batch.Count != requests.Count)
            throw new ArgumentException("FINS 批写要求同区域连续地址且不超过单帧限制。", nameof(requests));

        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        var first = batch.First;
        await WriteMemoryAsync(batch.Bits ? first.Area.BitCode : first.Area.WordCode, first.WireWordAddress,
            batch.Bits ? first.BitIndex : 0, batch.Data.ToArray(), batch.Points,
            batch.Bits ? _driverOptions.MaxBitCount : _driverOptions.MaxWordCount, cancellationToken).ConfigureAwait(false);
        return new Exception?[batch.Count];
    }

    private sealed class WritePlan
    {
        public FinsAddress? First;
        public bool Bits;
        public int Count;
        public int Points;
        public readonly List<byte> Data = new();
    }

    private WritePlan PlanWrite(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        var batch = new WritePlan();
        for (int i = start; i < requests.Count; i++)
        {
            try
            {
                var item = requests[i];
                if (item == null || item.ElementCount <= 0) break;
                var type = item.DataType;
                FinsDataCodec.EnsureSupportedType(type, item.ElementOffset);
                var address = FinsAddress.Parse(item.Address, type, _driverOptions);
                bool bits = FinsDataCodec.IsBitType(type);
                if (!bits && address.HasBitIndex) break;
                address = bits
                    ? address.OffsetBits(item.ElementOffset)
                    : address.OffsetWords(FinsDataCodec.GetWordOffset(type, item.ElementOffset));

                // OffsetBits handles both normal word boundaries and timer/counter flags.
                if (batch.First != null)
                {
                    if (bits != batch.Bits || address.Area.Name != batch.First.Area.Name) break;
                    var expected = bits ? batch.First.OffsetBits(batch.Points) : batch.First.OffsetWords(batch.Points);
                    if (address.WordAddress != expected.WordAddress || address.BitIndex != expected.BitIndex) break;
                }

                int remaining = (bits ? _driverOptions.MaxBitCount : _driverOptions.MaxWordCount) - batch.Points;
                byte[] data;
                if (type == PlcDataType.String)
                {
                    // Odd capacities need the existing read-modify-write path for the last word.
                    if ((item.ElementCount & 1) != 0 || item.ElementCount / 2 > remaining) break;
                    data = PlcStringEncoding.EncodeRegisterString(item.ValueText, item.ElementCount, _driverOptions.StringEncoding);
                }
                else
                {
                    data = bits ? FinsDataCodec.EncodeBits(type, item.ValueText)
                        : FinsDataCodec.EncodeWords(type, item.ValueText, _dataFormat);
                    // Partial words require the single-write path to preserve adjacent bytes.
                    if (PlcWordBytes.IsByteType(type) && PlcWordBytes.NeedsMerge(data.Length, item.ElementOffset))
                        break;
                    if (PlcDataTypeHelper.IsArray(type) && data.Length / PlcDataTypeHelper.GetElementSize(type) > item.ElementCount)
                        break;
                }
                int points = bits ? data.Length : data.Length / 2;
                if (points == 0 || points > remaining) break;
                address.EnsureRange(points, bits);
                batch.First ??= address;
                batch.Bits = bits;
                batch.Data.AddRange(data);
                batch.Points += points;
                batch.Count++;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                // An invalid item is reported by the normal single write, never sent as part of a batch.
                break;
            }
        }
        return batch;
    }
}
