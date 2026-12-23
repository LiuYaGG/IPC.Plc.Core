using IPC.Plc.Communication.Core;
using Opc.Ua;

namespace IPC.Plc.Communication.OpcUa;

/// <summary>通过 OPC UA 会话读写节点并订阅数据变化。 Reads and writes nodes and subscribes to data changes in an OPC UA session.</summary>
public sealed partial class OpcUaClient
{
    private int _maxNodesPerWrite = 128;

    /// <summary>从指定索引开始计算可按原顺序合并到同一批次的写请求数。 Counts consecutive write requests that can share a batch starting at the given index.</summary>
    /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
    /// <param name="start">本次批次中首个请求的索引，从 0 开始。 Zero-based index of the first request in this batch.</param>
    /// <returns>可作为一批处理的连续请求数量。 Number of consecutive requests that can be processed together.</returns>
    public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
    {
        var seen = new HashSet<NodeId>();
        int count = 0;
        for (int i = start; i < requests.Count && count < _maxNodesPerWrite; i++)
        {
            try
            {
                var item = requests[i];
                // ByteString requires a separate metadata read. Repeated nodes must keep their write order.
                if (item.DataType is PlcDataType.ByteArray or PlcDataType.UInt8Array ||
                    !seen.Add(ResolveNodeId(item.Address))) break;
                CreateBatchValue(item);
                count++;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException
                or ServiceResultException or NotSupportedException or PlcTagException)
            {
                break;
            }
        }
        return Math.Max(1, count);
    }

    private WriteValue CreateBatchValue(PlcBatchWriteRequest request)
    {
        var type = request.DataType;
        var value = ParseValue(type, request.ValueText);
        int count = value is Array array ? array.Length : value is string text ? text.Length : 1;
        if (request.ElementCount <= 0 || (count <= 0 && !IsScalarString(type, request.ElementOffset)) || count > request.ElementCount)
            throw new PlcTagException("OPC UA 写入长度超过配置范围或为空。");
        return new WriteValue
        {
            NodeId = ResolveNodeId(request.Address),
            AttributeId = Attributes.Value,
            IndexRange = GetIndexRange(type, count, request.ElementOffset),
            Value = new DataValue(CreateWriteVariant(type, value, request.ElementOffset))
        };
    }

    /// <summary>异步执行一批写请求，按原顺序报告每项错误。 Executes a batch of writes asynchronously and reports errors in request order.</summary>
    /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>与请求顺序一致的异常列表，成功项为 null。 Exceptions in request order, with null for each successful item.</returns>
    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
        IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureConnected();
        if (requests.Count < 2 || requests.Count > _maxNodesPerWrite)
            throw new ArgumentOutOfRangeException(nameof(requests));
        var nodes = new WriteValueCollection();
        var seen = new HashSet<NodeId>();
        foreach (var item in requests)
        {
            var node = CreateBatchValue(item);
            if (item.DataType is PlcDataType.ByteArray or PlcDataType.UInt8Array || !seen.Add(node.NodeId))
                throw new ArgumentException("该 OPC UA 节点需要单独写入。", nameof(requests));
            nodes.Add(node);
        }
        var response = await SendWriteAsync(nodes, cancellationToken).ConfigureAwait(false);
        var errors = new Exception?[requests.Count];
        for (int i = 0; i < errors.Length; i++)
            errors[i] = WriteError(requests[i].Address, response.Results[i]);
        return errors;
    }
}
