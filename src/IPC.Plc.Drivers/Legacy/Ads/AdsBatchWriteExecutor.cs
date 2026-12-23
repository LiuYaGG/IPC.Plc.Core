using IPC.Plc.Communication.Core;
using TwinCAT.Ads;
using TwinCAT.Ads.SumCommand;

namespace IPC.Plc.Communication.Ads;

internal static class AdsBatchWriteExecutor
{
    public static int Plan(IReadOnlyList<PlcBatchWriteRequest> requests, int start, int limit)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        while (count < limit && count < requests.Count - start)
        {
            var item = requests[start + count];
            if (item == null || item.ElementCount != 1 || item.ElementOffset < 0 ||
                item.DataType is PlcDataType.Byte or PlcDataType.String || PlcDataTypeHelper.IsArray(item.DataType)) break;
            try
            {
                if (!paths.Add(AdsAddress.WithElementOffset(item.Address, item.ElementOffset))) break;
                AdsDataCodec.ParseWriteValue(item.DataType, item.ValueText);
            }
            catch (Exception e) when (e is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                break;
            }
            count++;
        }
        return Math.Max(1, count);
    }

    internal static async ValueTask<IReadOnlyList<Exception?>> WriteAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, int limit, IAdsConnection client,
        Func<string, CancellationToken, ValueTask<uint>> getHandle, Func<bool> invalidated, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int count = Plan(requests, 0, limit);
        if (count < 2 || count != requests.Count)
            throw new ArgumentException("ADS 批写需要同一帧内的有效标量。", nameof(requests));

        var errors = new Exception?[requests.Count];
        var handles = new List<uint>(requests.Count);
        var payloads = new List<ReadOnlyMemory<byte>>(requests.Count);
        var indexes = new List<int>(requests.Count);
        for (int i = 0; i < requests.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var item = requests[i];
            string path = AdsAddress.WithElementOffset(item.Address, item.ElementOffset);
            try
            {
                uint handle = await getHandle(path, token).ConfigureAwait(false);
                handles.Add(handle);
                payloads.Add(AdsDataCodec.EncodeWriteValue(AdsDataCodec.ParseWriteValue(item.DataType, item.ValueText)));
                indexes.Add(i);
            }
            catch (AdsTagException ex) { errors[i] = ex; }
        }

        if (handles.Count == 0) return errors;
        token.ThrowIfCancellationRequested();
        if (invalidated()) throw new InvalidOperationException("ADS 符号表或连接已变化，未执行批写。");
        // Never replay a failed Sum Write as discrete writes.
        var command = new SumHandleWriteRaw(client, handles, SumFallbackMode.Sum);
        await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        ResultSumCommand result;
        try
        {
            result = await command.WriteAsync(payloads, token).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            // The ADS stack can throw while parsing a truncated list of sub-statuses.
            throw new PlcProtocolException(PlcReadFailureScope.Transport,
                "ADS 批写已提交，未取得完整确认。" + error.Message, "WRITE_UNKNOWN", error);
        }
        if (result.ErrorCode != AdsErrorCode.NoError)
        {
            var error = AdsFailureClassifier.Create(result.ErrorCode, "执行 ADS Sum Write");
            if (token.IsCancellationRequested || error is PlcProtocolException { FailureScope: PlcReadFailureScope.Transport })
                throw new PlcProtocolException(PlcReadFailureScope.Transport, error.Message, "WRITE_UNKNOWN", error);
            throw error;
        }
        if (result.SubErrors == null || result.SubErrors.Length != handles.Count)
            throw new PlcProtocolException(PlcReadFailureScope.Transport, "ADS 批写响应缺少逐项结果。", "WRITE_UNKNOWN");
        for (int i = 0; i < handles.Count; i++)
        {
            int index = indexes[i];
            if (result.SubErrors[i] != AdsErrorCode.NoError)
                errors[index] = AdsFailureClassifier.Create(result.SubErrors[i], "写入 ADS 标签 " + requests[index].Address);
        }
        return errors;
    }
}
