using IPC.Plc.Communication.Core;
using System.Globalization;

namespace IPC.Plc.Drivers.Native;

/// <summary>提供网络驱动的连接参数、客户端工厂和标签校验接口。 Defines connection settings, a client factory and tag validation for network drivers.</summary>
/// <param name="driverId">用于匹配连接配置的驱动标识。 Driver identifier used to match connection settings.</param>
/// <param name="displayName">在设备配置中显示的驱动名称。 Driver name shown during device configuration.</param>
/// <param name="defaultPort">默认通信端口。 Default communication port.</param>
/// <param name="hasStation">是否在连接配置中显示站号参数。 Whether to include a station number in connection settings.</param>
/// <param name="maxStation">允许配置的最大站号。 Highest allowed station number.</param>
/// <param name="stationLabel">站号参数的显示名称。 Display label for the station number.</param>
/// <param name="supportsUdp">是否支持 UDP 传输。 Whether UDP transport is supported.</param>
public abstract class NativeProtocolDriver(string driverId, string displayName, int defaultPort, bool hasStation = false,
    int maxStation = 99, string stationLabel = "站号", bool supportsUdp = false) : IProtocolDriver, IProtocolDriverMetadata, IPlcTagDefinitionValidator, IPlcClientCapabilityProvider
{
    /// <summary>获取连接配置用于选择驱动的标识。 Gets the identifier used to select the driver in connection settings.</summary>
    public string DriverId => driverId;
    /// <summary>获取界面中显示的驱动名称。 Gets the driver name displayed in the user interface.</summary>
    public string DisplayName => displayName;
    /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    /// <summary>检查连接配置中的协议和驱动标识是否匹配。 Checks that the protocol and driver identifier match the connection settings.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>可以处理此连接配置时为 true。 True if the driver handles the connection settings.</returns>
    public bool Supports(PlcConnectionOptions options) => options.Protocol == Protocol &&
        string.Equals(options.DriverId, DriverId, StringComparison.OrdinalIgnoreCase);
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public IPlcClient CreateClient(PlcConnectionOptions options)
    {
        var client = CreateTcpClient(options);
        client.DriverCapabilities = GetCapabilities();
        return client;
    }
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected abstract NativeTcpClient CreateTcpClient(PlcConnectionOptions options);
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public abstract PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address,
        PlcDataType dataType, int elementCount, int elementOffset);

    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public virtual IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples()
    {
        // Use the same validators as point creation; an accepted address is also a usable type hint.
        string[] addresses = DriverId switch
        {
            "native.keyence-kv" => ["DM100", "MR100"],
            "native.panasonic-mewtocol" => ["DT100", "R10F"],
            "native.fatek-facon" => ["R100", "M100"],
            "native.yokogawa-fam3" => ["D100", "I1"],
            "native.cimon-hmi" => ["D100", "M0F"],
            "native.toyopuc-computerlink" => ["P1-D0100", "P2-M0010"],
            "native.ge-srtp" => ["%R1"],
            "native.yaskawa-memobus" => ["HR0", "COIL0"],
            "native.fuji-sph" => ["M1.1000"],
            _ => []
        };
        var options = new PlcConnectionOptions { Protocol = Protocol, DriverId = DriverId };
        var examples = new Dictionary<PlcDataType, string>();
        foreach (var type in Enum.GetValues<PlcDataType>())
        {
            string? address = Array.Find(addresses, sample => ValidateTag(options, sample, type, 1, 0).IsValid);
            if (address != null) examples.Add(type, address);
        }
        return examples;
    }

    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public virtual PlcClientCapabilities GetCapabilities() => new()
    {
        SupportsRead = true, SupportsWrite = true, SupportsAddressValidation = true,
        AsyncKind = PlcClientAsyncKind.NativeIo, SupportsNativeAsync = true, PreferredReadMode = PlcPreferredReadMode.Single,
        RequiresSerializedAccess = true, SupportsConcurrentRequests = false
    };

    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public virtual IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        List<PlcConnectionParameterDefinition> parameters =
        [
            new() { Key = "host", Label = "主机 / 地址", ParameterType = "text", Required = true, Placeholder = "192.168.1.10" },
            Number("port", "端口", defaultPort, 1, 65535),
            new() { Key = "transport", Label = "传输", ParameterType = "select", Options = supportsUdp ? ["Tcp", "Udp"] : ["Tcp"], DefaultValue = "Tcp", ReadOnly = !supportsUdp },
            Number("timeoutMilliseconds", "超时", 3000, 100, 60000)
        ];
        parameters[^1].Unit = "ms";
        if (hasStation) parameters.Add(Number("rack", stationLabel, 1, 1, maxStation));
        return parameters;
    }

    private static PlcConnectionParameterDefinition Number(string key, string label, int value, int min, int max) =>
        new() { Key = key, Label = label, DefaultValue = value.ToString(CultureInfo.InvariantCulture), Min = min,
            Max = max, Required = true, ParameterType = "number" };
}
