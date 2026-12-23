using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Factory;

/// <summary>MTConnect Agent (XML) 协议驱动，提供客户端工厂和标签校验。 Driver for MTConnect Agent (XML) with client creation and tag validation.</summary>
public sealed class MtConnectDriver() : FactoryTelemetryDriver("native.mtconnect", "MTConnect Agent (XML)", 5000)
{
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public override IPlcClient CreateClient(PlcConnectionOptions options)
    {
        using var settings = JsonDocument.Parse(string.IsNullOrWhiteSpace(options.DriverOptionsJson) ? "{}" : options.DriverOptionsJson);
        string mode = settings.RootElement.TryGetProperty("readMode", out var value) ? value.GetString() ?? "Current" : "Current";
        return mode switch
        {
            "Current" => new MtConnectClient(this, options),
            "Sample" => new MtConnectSampleClient(this, options),
            _ => throw new ArgumentException("MTConnect 读取模式无效。")
        };
    }
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.SupportsSubscription = true;
        caps.PreferredReadMode = PlcPreferredReadMode.Subscription;
        return caps;
    }
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.String] = "execution",
        [PlcDataType.Double] = "spindle_speed",
        [PlcDataType.Int64] = "part_count",
        [PlcDataType.UInt64] = "execution@sequence",
        [PlcDataType.Bool] = "door_closed",
        [PlcDataType.DoubleArray] = "path_position"
    };
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset)
    {
        string[] parts = (address ?? "").Trim().Split('@');
        if (parts.Length > 2 || parts[0].Length is 0 or > 256 || parts[0].Any(char.IsControl) ||
            (parts.Length == 2 && parts[1] is not ("sequence" or "timestamp" or "level" or "nativeCode" or "xml")))
            return PlcTagValidationResult.Invalid(address ?? "", "请输入 probe 中的 dataItemId，可附加 @sequence、@timestamp、@level、@nativeCode 或 @xml。");
        bool validType = parts.Length == 1 ? GetTagAddressExamples().ContainsKey(type) :
            parts[1] == "sequence" ? type == PlcDataType.UInt64 : type == PlcDataType.String;
        if (!validType || count < 1 || offset < 0 || (type == PlcDataType.DoubleArray ? (long)count + offset > 65536 : offset != 0 || (count != 1 && type != PlcDataType.String)))
            return PlcTagValidationResult.Invalid(address!, "数据类型、元素数量或偏移不适用于该 MTConnect 数据项。");
        return PlcTagValidationResult.Valid(string.Join('@', parts));
    }
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        var parameters = base.GetConnectionParameters();
        parameters.Add(new() { Key = "driverOptions.scheme", Label = "HTTP / HTTPS", DefaultValue = "http", ParameterType = "select", Options = ["http", "https"] });
        parameters.Add(new() { Key = "driverOptions.agentPath", Label = "Agent 路径", Placeholder = "/（或反向代理路径/设备名）" });
        parameters.Add(new() { Key = "driverOptions.readMode", Label = "观测读取模式", ParameterType = "select", Options = ["Current", "Sample"], DefaultValue = "Current" });
        return parameters;
    }
}

internal class MtConnectClient : FactoryTelemetryClient, IPlcClientCapabilityProvider
{
    private readonly MtConnectDriver driver;
    private readonly HttpClient http;
    private volatile bool connected;
    public override bool IsConnected => connected;
    PlcClientCapabilities IPlcClientCapabilityProvider.GetCapabilities()
    {
        var caps = driver.GetCapabilities();
        if (this is not IAsyncPlcSubscriptionClient) { caps.SupportsSubscription = false; caps.PreferredReadMode = PlcPreferredReadMode.Batch; }
        return caps;
    }
    public MtConnectClient(MtConnectDriver driver, PlcConnectionOptions options) : base(driver, options)
    {
        this.driver = driver;
        using var config = JsonDocument.Parse(string.IsNullOrWhiteSpace(options.DriverOptionsJson) ? "{}" : options.DriverOptionsJson);
        string scheme = config.RootElement.TryGetProperty("scheme", out var s) ? s.GetString() ?? "http" : "http";
        string path = config.RootElement.TryGetProperty("agentPath", out var p) ? p.GetString() ?? "" : "";
        if (scheme is not ("http" or "https") || Uri.CheckHostName(options.Host) == UriHostNameType.Unknown || options.Port is < 1 or > 65535)
            throw new ArgumentException("MTConnect 主机、端口或 HTTP 协议无效。");
        http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        {
            BaseAddress = new UriBuilder(scheme, options.Host, options.Port, path.Trim('/') + "/").Uri,
            MaxResponseContentBufferSize = 16 * 1024 * 1024,
            Timeout = TimeSpan.FromMilliseconds(TimeoutMs)
        };
    }

    public override async ValueTask ConnectAsync(CancellationToken token)
    {
        connected = false;
        await Fetch("probe", "MTConnectDevices", token).ConfigureAwait(false);
        connected = true;
    }
    public override ValueTask DisconnectAsync(CancellationToken token)
    {
        connected = false;
        return ValueTask.CompletedTask;
    }
    public override void Dispose() { connected = false; http.Dispose(); }

    protected sealed class CursorOutOfRange : Exception;
    protected async Task<XElement> Fetch(string resource, string rootName, CancellationToken token)
    {
        try
        {
            using var response = await http.GetAsync(resource, token).ConfigureAwait(false);
            using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var xml = XmlReader.Create(stream, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16 * 1024 * 1024 });
            var root = XElement.Load(xml);
            if (resource.StartsWith("sample?", StringComparison.Ordinal) && root.Name.LocalName is "MTConnectError" or "MTConnectErrors" &&
                root.Descendants().Any(x => x.Name.LocalName == "Error" && (string?)x.Attribute("errorCode") == "OUT_OF_RANGE"))
                throw new CursorOutOfRange();
            response.EnsureSuccessStatusCode();
            if (root.Name.LocalName != rootName || !root.Name.NamespaceName.StartsWith("urn:mtconnect.org:" + rootName + ":", StringComparison.Ordinal))
                throw new InvalidDataException($"预期 {rootName}，收到 {root.Name.LocalName}。");
            return root;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or XmlException or IOException)
        {
            connected = false;
            throw new PlcProtocolException(PlcReadFailureScope.Session, $"MTConnect {resource}: {e.Message}", innerException: e);
        }
    }

    public override async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken token)
    {
        if (!connected) throw new IOException("MTConnect Agent 未连接。");
        if (requests.Count == 0) return [];
        var root = await Fetch("current", "MTConnectStreams", token).ConfigureAwait(false);
        var data = Observations(root).ToLookup(x => (string)x.Attribute("dataItemId")!, StringComparer.Ordinal);
        return requests.Select(r => Decode(r, data[r.Address.Split('@')[0].Trim()].ToArray())).ToArray();
    }
    protected static IEnumerable<XElement> Observations(XElement root) => root.Descendants().Where(x => x.Attribute("dataItemId") != null &&
        x.Parent?.Name.LocalName is "Samples" or "Events" or "Condition");
    protected PlcBatchReadResult Decode(PlcBatchReadRequest r, XElement[] observations)
    {
        var validation = driver.ValidateTag(Options, r.Address, r.DataType, r.ElementCount, r.ElementOffset);
        if (!validation.IsValid) return PlcBatchReadResult.FromFailure(r, validation.ErrorMessage, PlcReadFailureScope.Tag);
        var parts = validation.NormalizedAddress.Split('@');
        if (observations.Length == 0) return PlcBatchReadResult.FromFailure(r, "Agent 的 current 中没有该 dataItemId。", PlcReadFailureScope.Tag);
        try
        {
            string? field = parts.ElementAtOrDefault(1);
            var latest = observations.MaxBy(x => (ulong?)x.Attribute("sequence") ?? 0)!;
            string value = field switch
            {
                "xml" => string.Join("\n", observations.Select(x => x.ToString(SaveOptions.DisableFormatting))),
                "level" => string.Join(", ", observations.Select(x => x.Name.LocalName)),
                "nativeCode" => string.Join(", ", observations.Select(x => (string?)x.Attribute("nativeCode") ?? "")),
                "sequence" or "timestamp" => (string?)latest.Attribute(field) ?? throw new FormatException("观测缺少 " + field),
                _ when observations.Any(x => x.Value == "UNAVAILABLE" || x.Name.LocalName == "Unavailable") => throw new FormatException("设备报告 UNAVAILABLE。"),
                _ when latest.HasElements => throw new FormatException("结构化数据请使用 @xml 和 String。"),
                _ => string.Join("\n", observations.Select(x => x.Value))
            };
            const NumberStyles number = NumberStyles.Float;
            var culture = CultureInfo.InvariantCulture;
            object converted = r.DataType switch
            {
                PlcDataType.Double => double.Parse(value, number, culture),
                PlcDataType.Int64 => long.Parse(value, culture),
                PlcDataType.UInt64 => ulong.Parse(value, culture),
                PlcDataType.Bool => value switch { "1" => true, "0" => false, _ => bool.Parse(value) },
                PlcDataType.DoubleArray => ArrayValue(value, r),
                _ => value
            };
            DateTime? timestamp = DateTimeOffset.TryParse((string?)latest.Attribute("timestamp"), culture, DateTimeStyles.AssumeUniversal, out var dt) ? dt.UtcDateTime : null;
            return PlcBatchReadResult.FromSuccess(r, new(0, r.DataType.ToString(), converted) { SourceTimestampUtc = timestamp });
        }
        catch (Exception e) when (e is FormatException or OverflowException or PlcTagException)
        { return PlcBatchReadResult.FromFailure(r, e.Message, PlcReadFailureScope.Tag); }
    }
    private static double[] ArrayValue(string text, PlcBatchReadRequest request)
    {
        var values = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if ((long)request.ElementCount + request.ElementOffset > values.Length) throw new FormatException("观测数组长度不足。");
        return values.AsSpan(request.ElementOffset, request.ElementCount).ToArray().Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
    }
}
