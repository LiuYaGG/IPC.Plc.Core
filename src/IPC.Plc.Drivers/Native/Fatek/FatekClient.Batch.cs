using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Fatek;

internal sealed partial class FatekClient
{
    private sealed record Item(int Index, PlcBatchReadRequest Request, FatekAddress Address);

    public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests) =>
        ReadManyAsync(requests, CancellationToken.None).GetAwaiter().GetResult();

    public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken cancellationToken)
    {
        var results = new PlcBatchReadResult[requests.Count];
        var items = new List<Item>(requests.Count);
        for (int i = 0; i < requests.Count; i++)
        {
            var q = requests[i];
            try
            {
                var point = FatekAddress.Parse(q.Address, q.DataType, q.ElementCount, q.ElementOffset, registers.RawNumbers);
                items.Add(new Item(i, q, point));
            }
            catch (FormatException e)
            {
                results[i] = PlcBatchReadResult.FromFailure(q, e.Message, PlcReadFailureScope.Tag);
            }
        }

        var recovery = PlcBatchReadRecovery.Start(this, "fatek.48");
        try
        {
            for (int start = 0; start < items.Count;)
            {
                int end = start;
                int words = 0;
                if (items[start].Address.Registers is { } span)
                {
                    // Merge touching/overlapping word ranges using FACON 46, including strings and arrays.
                    var first = items[start].Address;
                    int origin = first.Base + span.Offset;
                    int last = origin + span.Words;
                    end++;
                    while (end < items.Count && items[end].Address is { Registers: { } range } next &&
                        first.Area == next.Area && next.Base + range.Offset >= origin && next.Base + range.Offset <= last &&
                        next.Base + range.Offset + range.Words <= origin + 64 && last <= origin + 64)
                    {
                        last = Math.Max(last, next.Base + range.Offset + range.Words);
                        end++;
                    }
                    await recovery.ReadRangeAsync(items, start, end, item => item.Request, item => item.Index,
                        (a, b) => ReadRegistersAsync(items, a, b, results, cancellationToken), results, "words", cancellationToken).ConfigureAwait(false);
                    start = end;
                    continue;
                }
                // Arrays use consecutive commands. Mixed reads can combine unrelated scalar
                // bits and registers, with a double register consuming two units of the budget.
                while (end < items.Count && items[end].Address.Registers == null && !PlcDataTypeHelper.IsArray(items[end].Request.DataType) &&
                    words + items[end].Address.Words <= 64)
                {
                    words += items[end].Address.Words;
                    end++;
                }
                if (end == start) end++;
                await recovery.ReadRangeAsync(items, start, end, item => item.Request, item => item.Index,
                    (a, b) => ReadItemsAsync(items, a, b, results, cancellationToken), results, "mixed", cancellationToken).ConfigureAwait(false);
                start = end;
            }
        }
        catch (Exception e) when (PlcFailureClassifier.IsConnectionFailure(e) && !cancellationToken.IsCancellationRequested)
        {
            PlcBatchReadResult.DeferPending(requests, results, e.Message);
        }
        cancellationToken.ThrowIfCancellationRequested();
        return results;
    }

    private async ValueTask ReadRegistersAsync(List<Item> items, int start, int end, PlcBatchReadResult[] results, CancellationToken token)
    {
        var first = items[start].Address;
        int origin = int.MaxValue, last = 0;
        for (int i = start; i < end; i++)
        {
            var point = items[i].Address;
            var span = point.Registers!.Value;
            origin = Math.Min(origin, point.Base + span.Offset);
            last = Math.Max(last, point.Base + span.Offset + span.Words);
        }
        var words = await ReadWordsAsync(first, origin - first.Base, last - origin, token).ConfigureAwait(false);
        for (int i = start; i < end; i++)
        {
            var item = items[i];
            var span = item.Address.Registers!.Value;
            var data = words.AsSpan((item.Address.Base + span.Offset - origin) * 2, span.Words * 2).ToArray();
            var request = item.Request;
            try
            {
                var value = registers.Decode(span, request.DataType, request.ElementCount, data);
                results[item.Index] = PlcBatchReadResult.FromSuccess(request, Result(request.DataType, value));
            }
            catch (PlcProtocolException e)
            {
                results[item.Index] = PlcBatchReadResult.FromFailure(request, e.Message, e.FailureScope);
            }
        }
    }

    private async ValueTask ReadItemsAsync(List<Item> items, int start, int end, PlcBatchReadResult[] results, CancellationToken token)
    {
        if (end - start == 1)
        {
            var item = items[start];
            var q = item.Request;
            var value = await ReadAsync(q.Address, q.DataType, q.ElementCount, q.ElementOffset, token).ConfigureAwait(false);
            results[item.Index] = PlcBatchReadResult.FromSuccess(q, value);
            return;
        }

        var body = new StringBuilder(CountHex(end - start));
        int expected = 0;
        for (int i = start; i < end; i++)
        {
            var item = items[i];
            body.Append(item.Address.At(item.Request.ElementOffset));
            expected += item.Address.Width;
        }
        string data = await RequestAsync("48", body.ToString(), expected, false, token).ConfigureAwait(false);
        int pos = 0;
        for (int i = start; i < end; i++)
        {
            var item = items[i];
            object value = Decode(data.AsSpan(pos, item.Address.Width), item.Request.DataType);
            results[item.Index] = PlcBatchReadResult.FromSuccess(item.Request, Result(item.Request.DataType, value));
            pos += item.Address.Width;
        }
    }
}
