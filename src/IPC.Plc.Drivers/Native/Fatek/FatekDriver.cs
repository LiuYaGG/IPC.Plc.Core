using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Fatek;

/// <summary>FATEK FACON TCP/UDP 协议驱动，提供客户端工厂和标签校验。 Driver for FATEK FACON TCP/UDP with client creation and tag validation.</summary>
public sealed class FatekDriver() : NativeProtocolDriver("native.fatek-facon", "FATEK FACON TCP/UDP", 500, true, 254, supportsUdp: true)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new FatekClient(options);

    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters() =>
        AsciiRegisters.AddParameters(base.GetConnectionParameters());

    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var capabilities = base.GetCapabilities();
        capabilities.PreferredReadMode = PlcPreferredReadMode.Batch;
        capabilities.SupportsBatchRead = true;
        capabilities.MaxBatchItems = 64;
        return capabilities;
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
            var point = FatekAddress.Parse(address, dataType, elementCount, elementOffset);
            if (point.Registers is { } span)
                return PlcTagValidationResult.Valid(address.Trim().ToUpperInvariant(), point.Area, point.Base + span.Offset);
            return PlcTagValidationResult.Valid(point.At(0), point.Area, point.Base + elementOffset * point.Words);
        }
        catch (FormatException error)
        {
            return PlcTagValidationResult.Invalid(address, error.Message);
        }
    }
}
