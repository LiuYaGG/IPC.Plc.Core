using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.ModbusTcp;

/// <summary>单个 FC15 或 FC16 请求，保持原顺序，不填补间隔，不合并需要先读后改的目标。 One FC15 or FC16 request. Do not fill gaps, reorder writes or include read-modify-write targets.</summary>
internal sealed class ModbusBatchWrite
{
    private readonly List<byte> _registers = new();
    private readonly List<bool> _coils = new();
    private int _address;
    private int _count;

    public static int GetCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start,
        ModbusDriverOptions options, PlcWordOrder order)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if ((uint)start >= (uint)requests.Count) throw new ArgumentOutOfRangeException(nameof(start));
        if (start == requests.Count - 1) return 1;
        return Math.Max(1, Build(requests, start, options, order)._count);
    }

    public static ModbusBatchWrite Prepare(IReadOnlyList<PlcBatchWriteRequest> requests,
        ModbusDriverOptions options, PlcWordOrder order)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        var batch = Build(requests, 0, options, order);
        if (batch._count < 2 || batch._count != requests.Count)
            throw new ArgumentException("Modbus 批写要求地址连续、同区域且不超过单帧限制。", nameof(requests));
        return batch;
    }

    private static ModbusBatchWrite Build(IReadOnlyList<PlcBatchWriteRequest> requests, int start,
        ModbusDriverOptions options, PlcWordOrder order)
    {
        var batch = new ModbusBatchWrite();
        var format = options.ResolveDataFormat(order);
        for (int i = start; i < requests.Count; i++)
        {
            try
            {
                if (!batch.TryAppend(requests[i], options, format)) break;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                // Keep any valid prefix. The normal single write reports the validation error for this item.
                break;
            }
        }
        return batch;
    }

    private bool TryAppend(PlcBatchWriteRequest item, ModbusDriverOptions options, ModbusDataFormat format)
    {
        if (item == null || item.ElementOffset < 0 || item.ElementCount <= 0) return false;
        var type = item.DataType;
        var address = ModbusAddress.Parse(item.Address, type);
        if (address.IsReadOnly || address.HasBitIndex || type is PlcDataType.DiscreteInput or PlcDataType.DiscreteInputArray)
            return false;

        int offset = PlcDataTypeHelper.IsArray(type) ? item.ElementOffset : 0;
        if (address.IsBitArea)
        {
            if (_registers.Count != 0 || !ModbusDataCodec.IsBitType(type)) return false;
            int first = address.OffsetBits(offset).Address;
            if (_count != 0 && first != _address + _coils.Count) return false;
            var values = ModbusDataCodec.EncodeBits(type, item.ValueText);
            if (values.Length == 0 || values.Length > item.ElementCount ||
                values.Length > options.MaxWriteBits - _coils.Count) return false;
            address.ValidateRange(type, values.Length, item.ElementOffset);
            if (_count == 0) _address = first;
            _coils.AddRange(values);
        }
        else
        {
            if (_coils.Count != 0 || ModbusDataCodec.IsBitOnlyType(type) || type == PlcDataType.BoolArray)
                return false;
            int first = address.OffsetRegisters(ModbusDataCodec.GetRegisterOffset(type, item.ElementOffset)).Address;
            int used = _registers.Count / 2;
            if (_count != 0 && first != _address + used) return false;
            byte[] data;
            if (type == PlcDataType.String)
            {
                // An odd capacity requires a separate read to preserve the neighboring byte.
                if (item.ElementOffset != 0 || (item.ElementCount & 1) != 0 ||
                    item.ElementCount / 2 > options.MaxWriteRegisters - used) return false;
                data = PlcStringEncoding.EncodeRegisterString(item.ValueText, item.ElementCount, options.StringEncoding);
            }
            else
            {
                data = ModbusDataCodec.EncodeRegisters(type, item.ValueText, format);
                // Partial words require the single-write path to preserve adjacent bytes.
                if (PlcWordBytes.IsByteType(type) && PlcWordBytes.NeedsMerge(data.Length, item.ElementOffset))
                    return false;
                if (PlcDataTypeHelper.IsArray(type) && data.Length / PlcDataTypeHelper.GetElementSize(type) > item.ElementCount)
                    return false;
            }
            if (data.Length == 0 || (data.Length & 1) != 0 ||
                data.Length / 2 > options.MaxWriteRegisters - used) return false;
            int count = PlcDataTypeHelper.IsArray(type) ? data.Length / PlcDataTypeHelper.GetElementSize(type) : item.ElementCount;
            address.ValidateRange(type, count, item.ElementOffset);
            if (_count == 0) _address = first;
            _registers.AddRange(data);
        }
        _count++;
        return true;
    }

    public async ValueTask<IReadOnlyList<Exception?>> SendAsync(IModbusMasterAdapter adapter, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_coils.Count != 0)
            await adapter.WriteBitsAsync(_address, _coils.ToArray(), token).ConfigureAwait(false);
        else
            await adapter.WriteRegistersAsync(_address, _registers.ToArray(), token).ConfigureAwait(false);
        return new Exception?[_count];
    }
}
