using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Fuji;

/// <summary>Fuji MICREX-SX SPH Ethernet 协议驱动，提供客户端工厂和标签校验。 Driver for Fuji MICREX-SX SPH Ethernet with client creation and tag validation.</summary>
public sealed class FujiSphDriver() : NativeProtocolDriver("native.fuji-sph", "Fuji MICREX-SX SPH Ethernet", 507)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new FujiSphClient(options);

    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        var items = base.GetConnectionParameters();
        items.Add(new() { Key = "rack", Label = "CPU", ParameterType = "number", Required = true, Min = 0, Max = 7, DefaultValue = "0" });
        return items;
    }

    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.SupportsBatchRead = true;
        caps.PreferredReadMode = PlcPreferredReadMode.Batch;
        caps.MaxBatchItems = 64;
        return caps;
    }

    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
    {
        try
        {
            var range = Parse(address, dataType, elementCount, elementOffset);
            return PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant(), range.Area, range.Start);
        }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address, e.Message); }
    }

    internal static NativeReadRange Parse(string address, PlcDataType type, int count, int offset)
    {
        var raw = (address ?? "").Trim().ToUpperInvariant();
        int dot = raw.IndexOf('.');
        if (dot < 1 || !int.TryParse(raw.AsSpan(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int start))
            throw new PlcTagException("富士 SPH 地址格式应为 M1.1000、M3.1 或 M10.0。");
        var area = raw[..dot];
        if (area.StartsWith("%MW", StringComparison.Ordinal)) area = "M" + area[3..];
        if (area is not ("M1" or "M3" or "M10"))
            throw new PlcTagException("富士 SPH 支持标准、保持和系统字存储区。");
        if (type is not (PlcDataType.Int16 or PlcDataType.UInt16 or PlcDataType.Int32 or PlcDataType.UInt32 or
            PlcDataType.Int64 or PlcDataType.UInt64 or PlcDataType.Float or PlcDataType.Double or
            PlcDataType.Int16Array or PlcDataType.UInt16Array or PlcDataType.Int32Array or PlcDataType.UInt32Array or
            PlcDataType.Int64Array or PlcDataType.UInt64Array or PlcDataType.FloatArray or PlcDataType.DoubleArray))
            throw new PlcTagException("富士 SPH 字存储区支持 16/32/64 位数值及其数组。");
        int width = PlcDataTypeHelper.GetElementSize(type) / 2;
        if (offset < 0 || count < 1 || (!PlcDataTypeHelper.IsArray(type) && count != 1) || start + ((long)offset + count) * width > 0x1000000)
            throw new PlcTagException("富士 SPH 地址、元素数量或偏移超出范围。");
        return new(area, start + offset * width, count * width, 2, FujiSphClient.MaxWords);
    }
}
