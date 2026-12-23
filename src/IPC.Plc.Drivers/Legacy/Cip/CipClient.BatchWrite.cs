using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Cip;

/// <summary>通过 EtherNet/IP 访问 Rockwell 控制器的 CIP 符号标签。 Accesses CIP symbolic tags on Rockwell controllers over EtherNet/IP.</summary>
public sealed partial class CipClient
{
    /// <summary>从指定索引开始计算可按原顺序合并到同一批次的写请求数。 Counts consecutive write requests that can share a batch starting at the given index.</summary>
    /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
    /// <param name="start">本次批次中首个请求的索引，从 0 开始。 Zero-based index of the first request in this batch.</param>
    /// <returns>可作为一批处理的连续请求数量。 Number of consecutive requests that can be processed together.</returns>
    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        if (start == requests.Count - 1 || !_allowMultipleWrites || _maxServicesPerPacket < 2) return 1;
        return Math.Max(1, PlanMultipleWrites(requests, start).Count);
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
