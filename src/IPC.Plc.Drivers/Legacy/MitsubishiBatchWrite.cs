using System.Text;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.MitsubishiMc;

namespace IPC.Plc.Drivers.Legacy.Mitsubishi;

// A batch is a single, hole-free span in caller order. No read/modify/write,
// skipped registers, substitutions or retries after dispatch are permitted.
internal static class MitsubishiBatchWrite
{
    internal static int Count<T>(IReadOnlyList<PlcBatchWriteRequest> requests, int start,
        Func<string, PlcDataType, int, T> resolve, int maxWords, int maxBits, Encoding stringEncoding)
        where T : class, IMitsubishiDeviceAddress<T>
        => Math.Max(1, Plan(requests, start, resolve, maxWords, maxBits, stringEncoding, null, default).Count);

    internal static (T Address, byte[] Data, int Points) Build<T>(
        IReadOnlyList<PlcBatchWriteRequest> requests, Func<string, PlcDataType, int, T> resolve,
        int maxWords, int maxBits, Encoding stringEncoding, CancellationToken token)
        where T : class, IMitsubishiDeviceAddress<T>
    {
        token.ThrowIfCancellationRequested();
        var bytes = new List<byte>();
        var batch = Plan(requests, 0, resolve, maxWords, maxBits, stringEncoding, bytes, token);
        if (batch.Count < 2 || batch.Count != requests.Count || batch.Address == null)
            throw new ArgumentException("The Mitsubishi writes must fit one contiguous frame.", nameof(requests));
        return (batch.Address, bytes.ToArray(), batch.Points);
    }

    private static (T? Address, int Points, int Count) Plan<T>(
        IReadOnlyList<PlcBatchWriteRequest> requests, int start, Func<string, PlcDataType, int, T> resolve,
        int maxWords, int maxBits, Encoding stringEncoding, List<byte>? bytes, CancellationToken token)
        where T : class, IMitsubishiDeviceAddress<T>
    {
        T? first = null;
        int points = 0, i = start;
        for (; i < requests.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var item = requests[i];
            if (item == null || item.ElementCount <= 0) break;
            try
            {
                T current = resolve(item.Address, item.DataType, item.ElementOffset);
                bool bits = item.DataType is PlcDataType.Bool or PlcDataType.BoolArray;
                if (current.HasBitOffset || current.IsBitDevice != bits)
                    break;
                if (first != null && (current.DeviceName != first.DeviceName ||
                    current.DeviceNumber != (long)first.DeviceNumber + points))
                    break;
                int count = McDataCodec.GetElementCount(item.DataType, item.ValueText, item.ElementCount);
                if (count < 1 || count > item.ElementCount) break;
                // Partial words need the single-write path to preserve their neighbours.
                if (McDataCodec.NeedsMerge(item.DataType, count, item.ElementOffset))
                    break;
                int length = bits ? count : McDataCodec.GetWordCount(item.DataType, count);
                if (length > (bits ? maxBits : maxWords) - points) break;
                current.EnsureTransferRange(length, bits);
                byte[] encoded = McDataCodec.Encode(item.DataType, item.ValueText, count, stringEncoding);
                if (encoded.Length != (bits ? length : length * 2)) break;
                first ??= current;
                bytes?.AddRange(encoded);
                points += length;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                // Preserve the valid prefix. Single-write validation reports the first bad item.
                break;
            }
        }
        return (first, points, i - start);
    }
}
