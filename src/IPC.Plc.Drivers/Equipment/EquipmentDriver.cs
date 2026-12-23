using System.Globalization;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Equipment;

/// <summary>设备通信驱动基类，提供连接参数、采集能力和标签验证。 Base driver for equipment connections, acquisition capabilities and tag validation.</summary>
/// <param name="id">用于匹配连接配置的驱动标识。 Driver identifier used to match connection settings.</param>
/// <param name="name">在设备配置中显示的驱动名称。 Driver name shown during device configuration.</param>
/// <param name="port">默认通信端口。 Default communication port.</param>
public abstract class EquipmentDriver(string id, string name, int port) : IProtocolDriver, IProtocolDriverMetadata,
    IPlcClientCapabilityProvider, IPlcTagDefinitionValidator
{
    /// <summary>获取连接配置用于选择驱动的标识。 Gets the identifier used to select the driver in connection settings.</summary>
    public string DriverId => id;
    /// <summary>获取界面中显示的驱动名称。 Gets the driver name displayed in the user interface.</summary>
    public string DisplayName => name;
    /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    /// <summary>检查连接配置中的协议和驱动标识是否匹配。 Checks that the protocol and driver identifier match the connection settings.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>可以处理此连接配置时为 true。 True if the driver handles the connection settings.</returns>
    public bool Supports(PlcConnectionOptions options) => options.Protocol == Protocol &&
        string.Equals(DriverId, options.DriverId, StringComparison.OrdinalIgnoreCase);
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public abstract IPlcClient CreateClient(PlcConnectionOptions options);
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public virtual PlcClientCapabilities GetCapabilities() => new()
    {
        AsyncKind = PlcClientAsyncKind.NativeIo,
        SupportsNativeAsync = true,
        SupportsAddressValidation = true,
        SupportsRead = true,
        SupportsWrite = false,
        SupportsSubscription = true,
        PreferredReadMode = PlcPreferredReadMode.Subscription
    };
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public abstract IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples();
    internal static bool Supported(PlcDataType type) => Enum.IsDefined(type) && type is not
        (PlcDataType.Coil or PlcDataType.CoilArray or PlcDataType.DiscreteInput or PlcDataType.DiscreteInputArray);
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public virtual IList<PlcConnectionParameterDefinition> GetConnectionParameters() =>
    [
        new() { Key = "host", Label = "设备或代理地址", ParameterType = "text", Required = true },
        new() { Key = "port", Label = "端口", ParameterType = "number", DefaultValue = port.ToString(CultureInfo.InvariantCulture), Min = 1, Max = 65535, Required = true },
        new() { Key = "transport", Label = "传输", ParameterType = "select", Options = ["Tcp"], DefaultValue = "Tcp", ReadOnly = true },
        new() { Key = "timeoutMilliseconds", Label = "超时", Unit = "ms", ParameterType = "number", DefaultValue = "5000", Min = 100, Max = 60000 }
    ];
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
    {
        string value = address?.Trim() ?? "";
        if (value.Length > 512 || !Supported(dataType) || elementCount is < 1 or > 65536 || elementOffset < 0 ||
            (!PlcDataTypeHelper.IsArray(dataType) && (elementOffset != 0 || (dataType != PlcDataType.String && elementCount != 1))))
            return PlcTagValidationResult.Invalid(value, "标签类型、长度或偏移无效。");
        return ValidAddress(value, dataType) ? PlcTagValidationResult.Valid(value, "", 0) : PlcTagValidationResult.Invalid(value, "地址或数据类型不适用于此协议。");
    }
    /// <summary>检查设备地址是否可用于指定类型。 Checks whether the equipment address accepts the requested type.</summary>
    /// <param name="value">待检查的设备地址。 Equipment address to check.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <returns>地址支持指定类型时为 true。 True if the address supports the specified type.</returns>
    protected abstract bool ValidAddress(string value, PlcDataType type);
}

internal abstract class EquipmentClient(PlcConnectionOptions options, EquipmentDriver driver) : IPlcClient, IAsyncPlcClient, IPlcClientCapabilityProvider
{
    private readonly JsonElement settings = string.IsNullOrWhiteSpace(options.DriverOptionsJson)
        ? default : JsonSerializer.Deserialize<JsonElement>(options.DriverOptionsJson);
    protected PlcConnectionOptions Options { get; } = options;
    protected int TimeoutMs => Math.Clamp(Options.TimeoutMilliseconds, 100, 60000);
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    public PlcClientCapabilities GetCapabilities() => driver.GetCapabilities();
    public abstract bool IsConnected { get; }
    public void Connect() => ConnectAsync(default).AsTask().GetAwaiter().GetResult();
    public void Disconnect() => DisconnectAsync(default).AsTask().GetAwaiter().GetResult();
    public PlcReadResult Read(string address, PlcDataType type, int count, int offset) => ReadAsync(address, type, count, offset, default).AsTask().GetAwaiter().GetResult();
    public void Write(string address, PlcDataType type, string valueText, int offset) => WriteAsync(address,type,valueText,offset,default).AsTask().GetAwaiter().GetResult();
    public virtual ValueTask WriteAsync(string address, PlcDataType type, string valueText, int offset, CancellationToken token) =>
        ValueTask.FromException(new NotSupportedException("该设备接口仅供采集。"));
    public abstract ValueTask ConnectAsync(CancellationToken token);
    public abstract ValueTask DisconnectAsync(CancellationToken token);
    public abstract ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType type, int count, int offset, CancellationToken token);
    protected void Validate(string address, PlcDataType type, int count, int offset)
    {
        var validation = driver.ValidateTag(Options, address, type, count, offset);
        if (!validation.IsValid) throw new PlcTagException("地址、类型或范围无效。");
    }
    protected string Option(string key, string fallback)
    {
        return settings.ValueKind == JsonValueKind.Object && settings.TryGetProperty(key, out var value) ? value.ToString() : fallback;
    }
    public void Dispose() => Disconnect();
}
