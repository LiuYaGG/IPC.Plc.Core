using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native;

// Drivers describe their native address units. The shared loop never widens a write
// and calls the protocol exchange separately for each bounded transfer.
internal abstract class NativeBlockClient(PlcConnectionOptions options, string profile, bool supportsUdp = false) :
    NativeRangeWriteClient(options, supportsUdp), IPlcBatchReadClient, IAsyncPlcBatchReadClient
{
    protected override NativeReadRange GetWriteRange(string address, PlcDataType type, int count, int offset) =>
        Parse(address, type, count, offset);

    protected abstract NativeReadRange Parse(string address, PlcDataType type, int count, int offset);
    protected abstract ValueTask<byte[]> ReadBlockAsync(NativeReadRange range, CancellationToken token);
    protected abstract ValueTask WriteBlockAsync(NativeReadRange range, ReadOnlyMemory<byte> data, CancellationToken token);

    public override async ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType dataType, int elementCount,
        int elementOffset, CancellationToken cancellationToken)
    {
        var range = Parse(address, dataType, elementCount, elementOffset);
        return LittleEndianPlcValue.Decode(dataType, elementCount, await ReadRangeAsync(range, cancellationToken).ConfigureAwait(false));
    }

    public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests) =>
        ReadManyAsync(requests, default).AsTask().GetAwaiter().GetResult();

    public ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken token) =>
        NativeRangeBatch.ReadAsync(this, profile, requests, r => Parse(r.Address, r.DataType, r.ElementCount, r.ElementOffset), ReadRangeAsync, token);

    private async ValueTask<byte[]> ReadRangeAsync(NativeReadRange range, CancellationToken token)
    {
        byte[] result = new byte[checked(range.Units * range.UnitBytes)];
        foreach (var block in Blocks(range))
        {
            var data = await ReadBlockAsync(block, token).ConfigureAwait(false);
            if (data.Length != block.Units * block.UnitBytes)
                throw new PlcProtocolException(PlcReadFailureScope.Session, $"{profile} response length mismatch.");
            data.CopyTo(result, (block.Start - range.Start) * range.UnitBytes);
        }
        return result;
    }

    public override async ValueTask WriteAsync(string address, PlcDataType dataType, string valueText, int elementOffset, CancellationToken cancellationToken)
    {
        string[] values = PlcDataTypeHelper.IsArray(dataType)
            ? valueText.Split([',', ';', ' ', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries) : [valueText.Trim()];
        var range = Parse(address, dataType, values.Length, elementOffset);
        byte[] bytes = LittleEndianPlcValue.Encode(dataType, values);
        foreach (var block in Blocks(range))
            await WriteBlockAsync(block, bytes.AsMemory((block.Start - range.Start) * range.UnitBytes,
                block.Units * block.UnitBytes), cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<NativeReadRange> Blocks(NativeReadRange range)
    {
        for (int offset = 0; offset < range.Units;)
        {
            int units = Math.Min(range.MaxReadUnits, range.Units - offset);
            yield return range with { Start = range.Start + offset, Units = units };
            offset += units;
        }
    }

    internal static NativeReadRange ValidateRange(string area, int address, PlcDataType type, int count, int offset,
        int unitsPerElement, int unitBytes, int blockSize, long limit)
    {
        if (count < 1 || offset < 0 || (!PlcDataTypeHelper.IsArray(type) && (count != 1 || offset != 0)))
            throw new PlcTagException("标签的元素数量或偏移无效。");
        long start = address + (long)offset * unitsPerElement;
        long units = (long)count * unitsPerElement;
        if (start < 0 || start + units > limit || units * unitBytes > 8 * 1024 * 1024)
            throw new PlcTagException("标签超出存储区或单点传输长度限制。");
        return new(area, (int)start, (int)units, unitBytes, blockSize);
    }
}

/// <summary>支持连续存储区批量读取的驱动基类。 Base driver for reading contiguous blocks of device memory in batches.</summary>
/// <param name="id">用于匹配连接配置的驱动标识。 Driver identifier used to match connection settings.</param>
/// <param name="name">在设备配置中显示的驱动名称。 Driver name shown during device configuration.</param>
/// <param name="port">默认通信端口。 Default communication port.</param>
/// <param name="station">是否在连接配置中显示站号参数。 Whether to include a station number in connection settings.</param>
/// <param name="maxStation">允许配置的最大站号。 Highest allowed station number.</param>
/// <param name="supportsUdp">是否支持 UDP 传输。 Whether UDP transport is supported.</param>
public abstract class NativeBlockDriver(string id, string name, int port, bool station = false, int maxStation = 99, bool supportsUdp = false) :
    NativeProtocolDriver(id, name, port, station, maxStation, supportsUdp: supportsUdp)
{
    private protected abstract NativeReadRange Parse(string address, PlcDataType type, int count, int offset);
    /// <summary>获取用于筛选各类型地址示例的候选地址。 Gets candidate addresses used to select examples for each data type.</summary>
    protected abstract string[] AddressExamples { get; }

    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples()
    {
        var examples = new Dictionary<PlcDataType, string>();
        foreach (var type in Enum.GetValues<PlcDataType>())
        {
            var example = Array.Find(AddressExamples, value => ValidateTag(new(), value, type, 1, 0).IsValid);
            if (example != null) examples.Add(type, example);
        }
        return examples;
    }

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address,
        PlcDataType dataType, int elementCount, int elementOffset)
    {
        string normalized = (address ?? "").Trim().ToUpperInvariant();
        try
        {
            var range = Parse(normalized, dataType, elementCount, elementOffset);
            return PlcTagValidationResult.Valid(normalized, range.Area, range.Start);
        }
        catch (PlcTagException error) { return PlcTagValidationResult.Invalid(normalized, error.Message); }
    }

    /// <summary>返回连续存储区批量读取能力，每批最多 128 项。 Returns contiguous block read capabilities with up to 128 items per batch.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.SupportsBatchRead = true;
        caps.PreferredReadMode = PlcPreferredReadMode.Batch;
        caps.MaxBatchItems = 128;
        return caps;
    }
}
