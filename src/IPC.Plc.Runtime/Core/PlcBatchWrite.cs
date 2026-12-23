namespace IPC.Plc.Communication.Core;

/// <summary>一项已校验的写入。数组局部写入使用绝对元素偏移和本次长度，字符串保留配置容量。 One validated write. Array ranges use the absolute element offset and range length. Strings retain their configured capacity.</summary>
/// <param name="Address">写入目标的标签地址或符号名。 Target tag address or symbol name.</param>
/// <param name="DataType">驱动用于解释写入值的标签类型。 Tag type used by the driver to interpret the value.</param>
/// <param name="ValueText">待写入的文本值，数组按本次写入范围提供。 Value text containing only the requested range for array writes.</param>
/// <param name="ElementCount">本次写入的元素数量，字符串使用标签配置容量。 Number of elements to write, or the configured capacity for a string.</param>
/// <param name="ElementOffset">本次写入相对于标签基地址的绝对元素偏移。 Absolute element offset for this write from the tag base address.</param>
public sealed record PlcBatchWriteRequest(
    string Address, PlcDataType DataType, string ValueText, int ElementCount, int ElementOffset);

/// <summary>允许驱动按原顺序将多个写入合并到一个请求中。 Allows a driver to combine ordered writes into one request.</summary>
public interface IAsyncPlcBatchWriteClient
{
    /// <summary>从指定位置计算可合并的连续写入数，无需通信。 Calculates how many consecutive writes can be combined at the given position without performing I/O.</summary>
    /// <param name="requests">按执行顺序排列的写入请求。 Write requests in execution order.</param>
    /// <param name="start">范围起始索引，包含该项。 Inclusive starting index.</param>
    /// <returns>可合并的连续请求数量，返回 1 表示回退到单项写入。 Length of the mergeable prefix, or 1 for single-write fallback.</returns>
    int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start);

    /// <summary>发送一个已规划的批次。传输异常影响整组，禁止拆成单项重试。 Sends one planned batch. A transport exception applies to the entire group and must never trigger individual retries.</summary>
    /// <param name="requests">按执行顺序排列的写入请求。 Write requests in execution order.</param>
    /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
    /// <returns>与请求顺序一致的异常列表，空条目表示对应项成功。 Exceptions in request order. A null entry indicates success for the corresponding write.</returns>
    ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken);
}
