using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.Infrastructure;
using IPC.Plc.Drivers;
using IPC.Runtime.Api;
using IPC.Runtime.Configuration;
using IPC.Runtime.Engine;
using IPC.Runtime.Values;

namespace IPC.Plc.Core;

// A driver is a stateless descriptor. Every manager owns its own engine and device clients.
internal sealed class NativeBackend
{
    private static readonly Lazy<Dictionary<string, PlcProtocol>> Protocols = new(Register);
    private readonly string _projectId = Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _stopping = new();
    private RuntimeEngine? _engine;
    private Task? _monitor;
    private volatile Dictionary<string, TagConfig> _tags = new();

    public event Action<Sample> Sampled = delegate { };
    public event Action<PlcStatus> StatusChanged = delegate { };
    public event Action<Exception> Faulted = delegate { };

    private static Dictionary<string, PlcProtocol> Register()
    {
        foreach (var driver in DriverCatalog.CreateAll())
            PlcDriverPluginRegistry.RegisterBuiltIn(driver);
        return PlcDriverPluginRegistry.GetRegisteredDrivers().ToDictionary(
            d => d.DriverId, d => Enum.Parse<PlcProtocol>(d.Protocol), StringComparer.OrdinalIgnoreCase);
    }

    private static PlcProtocol ResolveProtocol(PlcConnectionOptions connection)
    {
        var protocols = Protocols.Value;
        if (!string.IsNullOrEmpty(connection.DriverId))
        {
            if (protocols.TryGetValue(connection.DriverId, out var protocol)) return protocol;
            throw new ArgumentException("未注册的驱动 " + connection.DriverId);
        }
        if (connection.Protocol == PlcProtocol.Plugin || !protocols.ContainsValue(connection.Protocol))
            throw new ArgumentException("请为插件指定有效的 DriverId。");
        return connection.Protocol;
    }

    private ProjectConfig BuildProject(DeviceDefinition[] devices, out Dictionary<string, TagConfig> tags)
    {
        var project = new ProjectConfig { ProjectId = _projectId };
        tags = new Dictionary<string, TagConfig>();
        foreach (var source in devices)
        {
            var protocol = ResolveProtocol(source.Connection);
            var channel = new ChannelConfig
            {
                Id = "ch-" + source.Id, Name = source.Name, Protocol = protocol,
                DriverId = source.Connection.DriverId
            };
            project.Channels.Add(channel);
            var device = new DeviceConfig
            {
                Id = source.Id, Name = source.Name, ChannelId = channel.Id, Protocol = protocol,
                Connection = source.Connection, DefaultScanRateMs = source.ScanRateMs,
                Enabled = source.Enabled, FailureRetryDelayMs = source.RetryMs,
                MaxFailureRetryDelayMs = source.MaxRetryMs
            };
            project.Devices.Add(device);
            var groups = new Dictionary<string, GroupConfig>();
            foreach (var item in source.Tags)
            {
                var tag = new TagConfig
                {
                    Id = item.Id, DeviceId = device.Id, GroupId = item.GroupId, Name = item.Name,
                    Address = item.Address, DataType = item.DataType, ElementCount = item.Count,
                    ElementOffset = item.Offset, Enabled = item.Enabled, ScanRateMs = item.ScanRateMs,
                    AccessMode = item.Access
                };
                tags.Add(tag.Id, tag);
                if (item.GroupId.Length == 0)
                {
                    device.Tags.Add(tag);
                    continue;
                }
                if (!groups.TryGetValue(item.GroupId, out var group))
                {
                    group = new GroupConfig
                    {
                        Id = item.GroupId, Name = item.GroupName, DeviceId = device.Id,
                        ScanRateMs = item.GroupScanRateMs
                    };
                    groups.Add(group.Id, group);
                    device.Groups.Add(group);
                }
                group.Tags.Add(tag);
            }
        }
        return project;
    }

    public Task StartAsync(DeviceDefinition[] devices) => Task.Run(() =>
    {
        var project = BuildProject(devices, out var tags);
        var engine = _engine = new RuntimeEngine();
        _tags = tags;
        engine.TagValueSampled += OnSample;
        engine.Start(project);
        PublishInitialStates(engine);
        _monitor = MonitorAsync(engine, _stopping.Token);
    });

    public Task ApplyAsync(DeviceDefinition[] devices) => Task.Run(() =>
    {
        var engine = _engine ?? throw new InvalidOperationException("采集未启动。");
        var project = BuildProject(devices, out var tags);
        engine.ApplyProject(project);
        _tags = tags;
        PublishInitialStates(engine);
    });

    private void PublishInitialStates(RuntimeEngine engine)
    {
        // A disabled or statically invalid tag has no scheduled read.
        foreach (var snapshot in engine.GetSnapshots())
            if (snapshot.Quality is TagQuality.Disabled or TagQuality.NotConnected or TagQuality.AccessDenied ||
                snapshot.IsStaticValidationError)
                Publish(snapshot);
    }

    private void OnSample(object? sender, TagValueChangedEventArgs args) => Publish(args.Snapshot);

    private void Publish(TagValueSnapshot snapshot) => Sampled(new Sample
    {
        TagId = snapshot.TagId, Quality = snapshot.Quality,
        Timestamp = snapshot.Timestamp, IsIsolated = snapshot.IsTagIsolated,
        Value = snapshot.Quality is TagQuality.Good or TagQuality.Uncertain ? snapshot.Value : null,
        Error = snapshot.ErrorMessage
    });

    private async Task MonitorAsync(RuntimeEngine engine, CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250));
        try
        {
            do
            {
                foreach (var status in engine.GetDeviceStatuses())
                {
                    StatusChanged(new PlcStatus
                    {
                        DeviceName = status.DeviceName, Status = status.Status,
                        IsConnected = status.IsConnected, LastError = status.LastError,
                        LastSuccessTime = status.LastSuccessTime, TotalReads = status.TotalReads,
                        FailedReads = status.FailedReads, ConsecutiveFailures = status.ConsecutiveFailures
                    });
                }
            }
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception) { Faulted(exception); }
    }

    public async Task<WriteResult> WriteAsync(string tagId, string valueText)
    {
        var engine = _engine ?? throw new InvalidOperationException("采集未启动。");
        if (!_tags.TryGetValue(tagId, out var tag))
            throw new InvalidOperationException("点位已移除或尚未应用。");
        var result = await engine.WriteTagAsync(new WriteTagRequest
        {
            ChannelId = "ch-" + tag.DeviceId, DeviceId = tag.DeviceId,
            GroupId = tag.GroupId, TagId = tag.Id, DataType = tag.DataType.ToString(),
            ValueText = valueText, Origin = "IPC.Plc.Core"
        }).ConfigureAwait(false);
        return new WriteResult
        {
            Success = result.Success,
            Error = result.ErrorMessage,
            Outcome = result.OutcomeUnknown ? WriteOutcome.Unknown : result.Success ? WriteOutcome.Accepted : WriteOutcome.Failed,
            ReadBackSucceeded = result.ReadBackSucceeded,
            ReadBackValue = !result.ReadBackSucceeded ? null :
                result.CurrentValue.Value is Array array ? array.Clone() : result.CurrentValue.Value
        };
    }

    public async Task StopAsync()
    {
        var engine = Interlocked.Exchange(ref _engine, null);
        if (engine == null) return;
        _stopping.Cancel();
        if (_monitor != null) await _monitor.ConfigureAwait(false);
        engine.TagValueSampled -= OnSample;
        try { await engine.DisposeAsync().ConfigureAwait(false); }
        finally { _stopping.Dispose(); }
    }
}
