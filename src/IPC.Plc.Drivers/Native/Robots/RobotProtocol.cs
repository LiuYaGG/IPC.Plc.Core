using System.Globalization;
using System.Net.Sockets;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Robots;

/// <summary>机器人控制器驱动基类，描述传输方式、写入能力和快照采集。 Base driver for robot controllers with transport, write and snapshot capabilities.</summary>
/// <param name="id">用于匹配连接配置的驱动标识。 Driver identifier used to match connection settings.</param>
/// <param name="name">在设备配置中显示的驱动名称。 Driver name shown during device configuration.</param>
/// <param name="port">默认通信端口。 Default communication port.</param>
/// <param name="transport">机器人控制器使用的传输方式。 Transport used by the robot controller.</param>
/// <param name="writable">驱动是否支持写入命令。 Whether the driver supports write commands.</param>
/// <param name="snapshots">是否支持从同一快照批量读取多个标签。 Whether multiple tags can be read from a single snapshot.</param>
public abstract class RobotDriver(string id, string name, int port, NetworkTransport transport, bool writable = false, bool snapshots = false)
    : IProtocolDriver, IProtocolDriverMetadata, IPlcTagDefinitionValidator, IPlcClientCapabilityProvider
{
    /// <summary>获取连接配置用于选择驱动的标识。 Gets the identifier used to select the driver in connection settings.</summary>
    public string DriverId => id;
    /// <summary>获取界面中显示的驱动名称。 Gets the driver name displayed in the user interface.</summary>
    public string DisplayName => name;
    internal NetworkTransport Transport => transport;
    /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    /// <summary>检查连接配置中的协议和驱动标识是否匹配。 Checks that the protocol and driver identifier match the connection settings.</summary>
    /// <param name="o">设备连接参数。 Device connection settings.</param>
    /// <returns>可以处理此连接配置时为 true。 True if the driver handles the connection settings.</returns>
    public bool Supports(PlcConnectionOptions o) => o.Protocol == Protocol && string.Equals(o.DriverId, id, StringComparison.OrdinalIgnoreCase);
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public abstract IPlcClient CreateClient(PlcConnectionOptions options);
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public abstract IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples();
    internal abstract void Check(PlcConnectionOptions o, string address, PlcDataType type, int count, int offset);
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="o">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public PlcTagValidationResult ValidateTag(PlcConnectionOptions o, string address, PlcDataType type, int count, int offset)
    {
        if (string.IsNullOrWhiteSpace(address)) return PlcTagValidationResult.Invalid("", "地址不能为空。");
        try { Check(o, address, type, count, offset); return PlcTagValidationResult.Valid(address); }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address, e.Message); }
    }
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public PlcClientCapabilities GetCapabilities() => new()
    {
        SupportsRead = true,
        SupportsWrite = writable,
        SupportsNativeAsync = true,
        AsyncKind = PlcClientAsyncKind.NativeIo,
        RequiresSerializedAccess = true,
        SupportsAddressValidation = true,
        SupportsBatchRead = snapshots,
        MaxBatchItems = snapshots ? 512 : 1,
        PreferredReadMode = snapshots ? PlcPreferredReadMode.Batch : PlcPreferredReadMode.Single
    };
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public virtual IList<PlcConnectionParameterDefinition> GetConnectionParameters() =>
    [
        new() { Key = "host", Label = "控制器地址", ParameterType = "text", Required = true },
        new() { Key = "port", Label = "端口", ParameterType = "number", Min = 1, Max = 65535, DefaultValue = port.ToString(CultureInfo.InvariantCulture) },
        new() { Key = "transport", Label = "传输", ParameterType = "select", Options = [transport.ToString()], DefaultValue = transport.ToString(), ReadOnly = true },
        new() { Key = "timeoutMilliseconds", Label = "超时", Unit = "ms", ParameterType = "number", Min = 100, Max = 60000, DefaultValue = "3000" }
    ];
    internal static string Option(PlcConnectionOptions options, string key, string fallback)
    {
        if (string.IsNullOrWhiteSpace(options.DriverOptionsJson)) return fallback;
        try
        {
            using var doc = JsonDocument.Parse(options.DriverOptionsJson);
            return doc.RootElement.TryGetProperty(key, out var v) ? v.ToString() : fallback;
        }
        catch (JsonException e) { throw new ArgumentException("Invalid robot driver configuration.", e); }
    }
}

internal abstract class RobotSession(PlcConnectionOptions options, RobotDriver driver) : IPlcClient, IAsyncPlcClient, IPlcClientCapabilityProvider
{
    protected PlcConnectionOptions Options { get; } = options;
    protected void CheckTag(string address, PlcDataType type, int count, int offset) => driver.Check(Options, address, type, count, offset);
    private readonly SemaphoreSlim gate = new(1);
    private volatile bool connected;
    private bool disposed;
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    public bool IsConnected => connected;
    public bool AllowsDiagnosticFrameCapture => driver is YaskawaHsesDriver or DobotDashboardDriver or FanucHmiDriver or UrRtdeDriver or DobotFeedbackProfile;
    public PlcClientCapabilities GetCapabilities() => driver.GetCapabilities();
    public void Connect() => ConnectAsync(default).AsTask().GetAwaiter().GetResult();
    public void Disconnect() => DisconnectAsync(default).AsTask().GetAwaiter().GetResult();
    public PlcReadResult Read(string a, PlcDataType t, int n, int o) => ReadAsync(a, t, n, o, default).AsTask().GetAwaiter().GetResult();
    public void Write(string a, PlcDataType t, string v, int o) => WriteAsync(a, t, v, o, default).AsTask().GetAwaiter().GetResult();

    protected abstract ValueTask Open(CancellationToken token);
    protected abstract void Close();
    protected abstract ValueTask<object> ReadValue(string address, PlcDataType type, int count, int offset, CancellationToken token);
    protected virtual ValueTask SetValue(string address, PlcDataType type, string text, CancellationToken token) =>
        ValueTask.FromException(new PlcTagException("该地址仅支持读取。"));
    protected static async ValueTask<TcpClient> OpenTcp(PlcConnectionOptions o, CancellationToken token)
    {
        var socket = new TcpClient { NoDelay = true };
        try { await socket.ConnectAsync(o.Host, o.Port, token); return socket; }
        catch { socket.Dispose(); throw; }
    }
    public async ValueTask ConnectAsync(CancellationToken token)
    {
        await Execute(async ct =>
        {
            if (connected) return;
            if (Options.Transport != driver.Transport) throw new ArgumentException($"This driver requires {driver.Transport}.");
            if (string.IsNullOrWhiteSpace(Options.Host) || Options.Port is < 1 or > 65535)
                throw new ArgumentException("Invalid robot host or port.");
            try { await Open(ct); connected = true; }
            catch { Reset(); throw; }
        }, token);
    }
    public async ValueTask DisconnectAsync(CancellationToken token)
    {
        await gate.WaitAsync(token);
        try { Reset(); } finally { gate.Release(); }
    }
    public async ValueTask<PlcReadResult> ReadAsync(string a, PlcDataType t, int n, int o, CancellationToken token)
    {
        driver.Check(Options, a, t, n, o);
        object? value = null;
        await Execute(async ct => { EnsureConnected(); value = await ReadValue(a, t, n, o, ct); }, token);
        return new(0, t.ToString(), value!);
    }
    public async ValueTask WriteAsync(string a, PlcDataType t, string v, int o, CancellationToken token)
    {
        driver.Check(Options, a, t, 1, o);
        var address = GetWriteAddress(a, t, o);
        await Execute(async ct => { EnsureConnected(); await SetValue(address, t, v, ct); }, token);
    }
    protected virtual string GetWriteAddress(string address, PlcDataType type, int offset) =>
        offset == 0 ? address : throw new PlcTagException("该驱动的写入偏移必须为 0。");
    protected async ValueTask Execute(Func<CancellationToken, ValueTask> action, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(Math.Clamp(Options.TimeoutMilliseconds, 100, 60000));
            try { await action(deadline.Token); }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { Reset(); throw new TimeoutException("Robot response timed out."); }
            catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or HttpRequestException or InvalidDataException)
            { Reset(); throw; }
        }
        finally { gate.Release(); }
    }
    protected void EnsureConnected() { if (!connected) throw new IOException("Robot session is closed."); }
    private void Reset() { connected = false; Close(); }
    public void Dispose()
    {
        gate.Wait();
        try { disposed = true; Reset(); } finally { gate.Release(); }
    }

    internal static object ParseScalar(string value, PlcDataType t)
    {
        try
        {
            return t switch
            {
                PlcDataType.String => value,
                PlcDataType.Bool => value.Trim().ToUpperInvariant() switch { "1" or "TRUE" => true, "0" or "FALSE" => false, _ => throw new FormatException() },
                PlcDataType.Int32 => int.Parse(value, CultureInfo.InvariantCulture),
                PlcDataType.Float => float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture),
                PlcDataType.Double => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture),
                _ => throw new PlcTagException("不支持该数据类型。")
            };
        }
        catch (Exception e) when (e is FormatException or OverflowException) { throw new PlcTagException($"返回值与 {t} 不匹配。"); }
    }
}
