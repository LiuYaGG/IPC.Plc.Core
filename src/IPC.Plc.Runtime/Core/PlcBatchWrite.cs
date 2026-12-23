namespace IPC.Plc.Communication.Core;

/// <summary>One validated tag write. ElementCount is the configured length, including for strings.</summary>
public sealed record PlcBatchWriteRequest(
    string Address, PlcDataType DataType, string ValueText, int ElementCount, int ElementOffset);

/// <summary>Optional transport capability for ordered writes which can share a single request.</summary>
public interface IAsyncPlcBatchWriteClient
{
    /// <summary>Return the length of the mergeable prefix at start, or 1 for single-write fallback. No I/O.</summary>
    int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start);

    /// <summary>
    /// Send one previously planned batch. Null entries indicate success in request order.
    /// A transport exception applies to the entire group and must never trigger a retry as individual writes.
    /// </summary>
    ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken);
}
