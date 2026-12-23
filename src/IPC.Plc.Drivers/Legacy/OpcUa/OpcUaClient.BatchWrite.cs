using IPC.Plc.Communication.Core;
using Opc.Ua;

namespace IPC.Plc.Communication.OpcUa;

public sealed partial class OpcUaClient
{
    private int _maxNodesPerWrite = 128;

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
        if (count <= 0 || count > request.ElementCount)
            throw new PlcTagException("OPC UA 写入长度超过配置范围或为空。");
        return new WriteValue
        {
            NodeId = ResolveNodeId(request.Address),
            AttributeId = Attributes.Value,
            IndexRange = GetIndexRange(type, count, request.ElementOffset),
            Value = new DataValue(CreateWriteVariant(type, value, request.ElementOffset))
        };
    }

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
