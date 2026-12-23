using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Cip;

public sealed partial class CipClient
{
    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        if (start == requests.Count - 1 || !_allowMultipleWrites || _maxServicesPerPacket < 2) return 1;
        return Math.Max(1, PlanMultipleWrites(requests, start).Count);
    }

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        var services = PlanMultipleWrites(requests, 0);
        if (services.Count < 2 || services.Count != requests.Count)
            throw new ArgumentException("CIP 批写需要可合并到同一帧的 Logix 标签。", nameof(requests));

        // Only share the MSP wire format with reads. A write must never be replayed
        // when a reply is missing, malformed or reports an embedded service error.
        byte[] packet = CipBatchReadExecutor.BuildMultipleServiceRequest(services, static request => request);
        cancellationToken.ThrowIfCancellationRequested();
        byte[] response = await SendConnectedMessageAsync(packet, cancellationToken).ConfigureAwait(false);
        try
        {
            return ParseWriteReplies(response, services.Count);
        }
        catch (InvalidOperationException error)
        {
            // An invalid MSP envelope cannot prove that the controller rejected the writes.
            throw new PlcProtocolException(PlcReadFailureScope.Transport,
                "CIP 批写确认不完整。" + error.Message, "WRITE_UNKNOWN", error);
        }
    }

    private static IReadOnlyList<Exception?> ParseWriteReplies(byte[] response, int count)
    {
        byte[][] replies = CipBatchReadExecutor.ParseMultipleServiceResponse(response, count);
        var errors = new Exception?[count];
        bool anyError = false;
        for (int i = 0; i < replies.Length; i++)
        {
            try { ParseCipReply(replies[i], 0xCD); }
            catch (PlcProtocolException error) { errors[i] = error; anyError = true; }
            catch (InvalidOperationException error)
            {
                errors[i] = new PlcProtocolException(PlcReadFailureScope.Tag, error.Message, "WRITE_UNKNOWN", error);
                anyError = true;
            }
        }
        if (response[2] == 0x1E && !anyError)
            throw new InvalidOperationException("CIP 批写响应报告服务失败，但缺少对应的子项错误。");
        return errors;
    }

    private List<byte[]> PlanMultipleWrites(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        var services = new List<byte[]>();
        if (!_allowMultipleWrites || _maxServicesPerPacket < 2) return services;
        int limit = Math.Min(_maxRequestBytes, 400);
        int size = 8; // Message Router service + path + service count.
        var ranges = new List<(string Tag, long First, long Last)>();
        for (int i = start; i < requests.Count && services.Count < _maxServicesPerPacket; i++)
        {
            try
            {
                var item = requests[i];
                if (item == null || item.ElementCount <= 0 || item.ElementOffset < 0 ||
                    CipExplicitAddress.IsExplicit(item.Address)) break;
                var type = item.DataType;
                if (type is PlcDataType.Byte or PlcDataType.ByteArray) break;
                if (!_useNativeBoolArrays &&
                    (type == PlcDataType.BoolArray || (type == PlcDataType.Bool && IsIndexedTag(item.Address)))) break;

                int count = CipDataCodec.GetElementCount(type, item.ValueText, 1);
                if (count <= 0 || count > item.ElementCount || NeedsSegmentation(type, count)) break;
                byte[] data = EncodeTagValue(type, item.ValueText);
                if (data.Length == 0) break;
                string tag = BuildArrayElementTag(item.Address, item.ElementOffset);
                if (!TrySplitTrailingSingleIndex(tag, out string root, out int first))
                {
                    root = tag;
                    first = 0;
                }
                long last = (long)first + count - 1;
                if (first < 0 || last > int.MaxValue || ranges.Any(range =>
                    string.Equals(range.Tag, root, StringComparison.OrdinalIgnoreCase) &&
                    first <= range.Last && last >= range.First)) break;
                ranges.Add((root, first, last));
                byte[] service = BuildWriteTagRequest(tag, type, data, count);
                size += 2 + service.Length; // Offset table entry and Write Tag request.
                if (size > limit) break;
                services.Add(service);
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                // Stop before this request. Its normal single-write path reports any invalid input.
                break;
            }
        }
        return services;
    }
}
