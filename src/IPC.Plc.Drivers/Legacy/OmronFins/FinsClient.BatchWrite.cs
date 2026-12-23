using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.OmronFins;

public sealed partial class FinsClient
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
                    data = PlcStringCodec.EncodeFixed(item.ValueText, item.ElementCount, Encoding.ASCII, 2);
                }
                else
                {
                    data = bits ? FinsDataCodec.EncodeBits(type, item.ValueText)
                        : FinsDataCodec.EncodeWords(type, item.ValueText, _dataFormat);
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
