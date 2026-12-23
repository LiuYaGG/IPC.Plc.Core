using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Invt;

/// <summary>INVT Goodrive350 EC-TX510 explicit read 协议驱动，提供客户端工厂和标签校验。 Driver for INVT Goodrive350 EC-TX510 explicit read with client creation and tag validation.</summary>
public sealed class InvtGoodriveExplicitDriver() : NativeProtocolDriver("native.invt-gd350-explicit", "INVT Goodrive350 EC-TX510 explicit read", 44818)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new InvtExplicitClient(options);
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        var parameters = base.GetConnectionParameters();
        parameters.Add(new() { Key = "driverOptions.inputAssembly", Label = "GD350 输入 Assembly", ParameterType = "select", Options = ["70", "71", "72", "73", "74", "75", "76", "77"], DefaultValue = "70" });
        return parameters;
    }
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.String] = "ProductName",
        [PlcDataType.UInt32] = "SerialNumber",
        [PlcDataType.UInt16] = "VendorId",
        [PlcDataType.Bool] = "Fault",
        [PlcDataType.Int16] = "ActualSpeed"
    };
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.SupportsWrite = false; caps.SupportsBatchRead = true; caps.MaxBatchItems = 512; caps.PreferredReadMode = PlcPreferredReadMode.Batch;
        return caps;
    }
    internal static ushort Identify(string a, PlcDataType t, int count, int offset, int assembly)
    {
        if (string.IsNullOrWhiteSpace(a) || count != 1 || offset != 0) throw new PlcTagException("GD350 显式读取字段要求元素数 1，偏移 0。");
        ushort attr = CipIdentity.Attribute(a, t);
        if (attr == 0) InvtGoodriveInputDriver.Parse(a, t, assembly);
        return attr;
    }
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="o">设备连接参数。 Device connection settings.</param>
    /// <param name="a">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="t">标签的数据类型。 Tag data type.</param>
    /// <param name="n">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions o, string a, PlcDataType t, int n, int offset)
    {
        try { Identify(a, t, n, offset, InvtGoodriveInputDriver.Assembly(o)); return PlcTagValidationResult.Valid(a); }
        catch (Exception e) when (e is PlcTagException or ArgumentException or System.Text.Json.JsonException) { return PlcTagValidationResult.Invalid(a, e.Message); }
    }
}
internal sealed class InvtExplicitClient(PlcConnectionOptions o) : CipAttributeClient(o), IPlcBatchReadClient, IAsyncPlcBatchReadClient
{
    private readonly ushort assembly = (ushort)InvtGoodriveInputDriver.Assembly(o);
    public override ValueTask WriteAsync(string a, PlcDataType t, string v, int offset, CancellationToken ct) =>
        ValueTask.FromException(new PlcTagException("GD350 显式监测仅发送 Get_Attribute_Single 读请求。"));
    public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests) => ReadManyAsync(requests, default).AsTask().GetAwaiter().GetResult();
    public override async ValueTask<PlcReadResult> ReadAsync(string a, PlcDataType t, int n, int offset, CancellationToken ct)
    {
        var res = (await ReadManyAsync([new(a, t, n, offset)], ct))[0];
        return res.Result ?? throw new PlcProtocolException(res.FailureScope, res.ErrorMessage);
    }
    public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken ct)
    {
        var results = new List<PlcBatchReadResult>(requests.Count);
        // All process fields are in one image. Read (or reject) that image just once in this scan.
        var seen = new Dictionary<ushort, (byte[] Bytes, string? Error)>();
        foreach (var r in requests)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var attr = InvtGoodriveExplicitDriver.Identify(r.Address, r.DataType, r.ElementCount, r.ElementOffset, assembly);
                if (!seen.TryGetValue(attr, out var item))
                {
                    try
                    {
                        var raw = attr == 0 ? await ExchangeAttribute(4, assembly, 3, null, ct) : await ExchangeAttribute(1, 1, attr, null, ct);
                        item = attr == 0 && raw.Length != InvtGoodriveInputDriver.ImageLength(assembly)
                            ? ([], $"Assembly {assembly} 返回 {raw.Length} 字节，与所选 GD350 模式不符。") : (raw, null);
                    }
                    catch (PlcProtocolException ex) when (ex.FailureScope == PlcReadFailureScope.Tag) { item = ([], ex.Message); }
                    seen.Add(attr, item);
                }
                if (item.Error != null) throw new PlcTagException(item.Error);
                object value = attr == 0 ? InvtGoodriveInputDriver.DecodeImage(r.Address, r.DataType, assembly, item.Bytes) : CipIdentity.Decode(attr, item.Bytes);
                results.Add(PlcBatchReadResult.FromSuccess(r, new(0, r.DataType.ToString(), value)));
            }
            catch (PlcTagException ex) { results.Add(PlcBatchReadResult.FromFailure(r, ex.Message, PlcReadFailureScope.Tag)); }
        }
        return results;
    }
}
