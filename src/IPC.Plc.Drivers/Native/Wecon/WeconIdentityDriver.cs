using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Wecon;

/// <summary>读取维控 LX6V、LX6S 和 A500 设备的 EtherNet/IP 身份信息。 Reads EtherNet/IP identity data from WECON LX6V, LX6S and A500 devices.</summary>
public sealed class WeconIdentityDriver() : NativeProtocolDriver(
    "native.wecon-lx6-identity", "WECON LX6V/LX6S/A500 EtherNet/IP · CIP Identity", 33818)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new WeconIdentityClient(options);

    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.String] = "ProductName", [PlcDataType.UInt16] = "Status", [PlcDataType.UInt32] = "SerialNumber"
    };

    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.SupportsWrite = false;
        caps.SupportsBatchRead = true;
        caps.MaxBatchItems = 7;
        caps.PreferredReadMode = PlcPreferredReadMode.Batch;
        return caps;
    }

    internal static ushort Attribute(string address, PlcDataType type, int count, int offset) =>
        count == 1 && offset == 0 ? CipIdentity.Attribute(address?.Trim() ?? "", type) : (ushort)0;

    internal const string InvalidPoint = "请选择标准 CIP Identity 属性及对应类型，元素个数为 1，偏移为 0。";

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset) =>
        Attribute(address, type, count, offset) == 0 ? PlcTagValidationResult.Invalid(address, InvalidPoint)
            : PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant());
}

internal sealed class WeconIdentityClient(PlcConnectionOptions options) : CipAttributeClient(options), IAsyncPlcBatchReadClient, IPlcBatchReadClient
{
    private bool supportsReadAll = true;

    public override async ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType type, int count, int offset, CancellationToken ct)
    {
        ushort attr = WeconIdentityDriver.Attribute(address, type, count, offset);
        if (attr == 0) throw new PlcTagException(WeconIdentityDriver.InvalidPoint);
        var bytes = await ExchangeAttribute(1, 1, attr, null, ct).ConfigureAwait(false);
        return new(0, type.ToString(), CipIdentity.Decode(attr, bytes));
    }

    public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests) =>
        ReadManyAsync(requests, default).AsTask().GetAwaiter().GetResult();

    public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken ct)
    {
        var results = new List<PlcBatchReadResult>(requests.Count);
        byte[][]? attributes = null;
        if (requests.Count > 1 && supportsReadAll &&
            requests.Any(r => WeconIdentityDriver.Attribute(r.Address, r.DataType, r.ElementCount, r.ElementOffset) != 0))
        {
            try
            {
                // Get_Attributes_All, Identity class 1, instance 1; the seven mandatory attributes precede any extensions.
                var reply = await ExchangeService([0x01, 2, 0x20, 1, 0x24, 1], false, ct).ConfigureAwait(false);
                byte[] data = Data(reply, "Identity");
                if (data.Length < 15 || data.Length < 15 + data[14]) throw new InvalidDataException("CIP Identity 属性集不完整。");
                attributes = [[], data[..2], data[2..4], data[4..6], data[6..8], data[8..10], data[10..14], data[14..(15 + data[14])]];
            }
            catch (PlcProtocolException e) when (e.FailureScope == PlcReadFailureScope.Tag)
            {
                if (e.ErrorCode == "08") supportsReadAll = false;
            }
        }

        foreach (var request in requests)
        {
            ct.ThrowIfCancellationRequested();
            ushort attr = WeconIdentityDriver.Attribute(request.Address, request.DataType, request.ElementCount, request.ElementOffset);
            if (attr == 0)
            {
                results.Add(PlcBatchReadResult.FromFailure(request, WeconIdentityDriver.InvalidPoint, PlcReadFailureScope.Tag));
                continue;
            }
            try
            {
                var raw = attributes == null ? await ExchangeAttribute(1, 1, attr, null, ct).ConfigureAwait(false) : attributes[attr];
                var value = new PlcReadResult(0, request.DataType.ToString(), CipIdentity.Decode(attr, raw));
                results.Add(PlcBatchReadResult.FromSuccess(request, value));
            }
            catch (PlcProtocolException e) when (e.FailureScope == PlcReadFailureScope.Tag)
            {
                results.Add(PlcBatchReadResult.FromFailure(request, e.Message, PlcReadFailureScope.Tag));
            }
        }
        return results;
    }

    public override ValueTask WriteAsync(string address, PlcDataType type, string valueText, int offset, CancellationToken ct) =>
        ValueTask.FromException(new PlcTagException("CIP Identity 身份诊断仅支持读取。"));
}
