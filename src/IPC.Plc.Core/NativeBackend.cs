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
    private volatile Dictionary<string, (string ChannelId, TagConfig Tag)> _tags = new();

    public event Action<Sample> Sampled = delegate { };
    public event Action<PlcStatus> StatusChanged = delegate { };
    public event Action<Exception> Faulted = delegate { };

    internal static void EnsureRegistered() => _ = Protocols.Value;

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

    private ProjectConfig BuildProject(DeviceDefinition[] devices, out Dictionary<string, (string ChannelId, TagConfig Tag)> tags, CancellationToken cancellationToken)
    {
        var project = new ProjectConfig { ProjectId = _projectId };
        tags = new Dictionary<string, (string ChannelId, TagConfig Tag)>();
        var channels = new Dictionary<string, ChannelConfig>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in devices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var protocol = ResolveProtocol(source.Connection);
            var channel = source.Channel ?? new ChannelConfig { Id = "ch-" + source.Id, Name = source.Name };
            if (string.IsNullOrWhiteSpace(channel.Id))
                throw new ArgumentException("共享通道需要有效的 Id。");
            channel.Protocol = protocol;
            channel.DriverId = source.Connection.DriverId;
            if (!channels.TryGetValue(channel.Id, out var existing))
            {
                channels.Add(channel.Id, channel);
                project.Channels.Add(channel);
            }
            else if (existing.Protocol != protocol ||
                !string.Equals(existing.DriverId, channel.DriverId, StringComparison.OrdinalIgnoreCase) ||
                existing.Enabled != channel.Enabled || existing.Name != channel.Name ||
                existing.MaxConcurrentDevicePolls != channel.MaxConcurrentDevicePolls ||
                existing.SchedulingWeight != channel.SchedulingWeight)
            {
                throw new ArgumentException($"通道 {channel.Id} 内的驱动或调度配置不一致。");
            }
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
                cancellationToken.ThrowIfCancellationRequested();
                var tag = new TagConfig
                {
                    Id = item.Id, DeviceId = device.Id, GroupId = item.GroupId, Name = item.Name,
                    Address = item.Address, DataType = item.DataType, ElementCount = item.Count,
                    ElementOffset = item.Offset, Enabled = item.Enabled, ScanRateMs = item.ScanRateMs,
                    AccessMode = item.Access, Scaling = item.Scaling, Alarm = item.Alarm
                };
                tags.Add(tag.Id, (channel.Id, tag));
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
                        Enabled = item.GroupEnabled, ScanRateMs = item.GroupScanRateMs
                    };
                    groups.Add(group.Id, group);
                    device.Groups.Add(group);
                }
                group.Tags.Add(tag);
            }
        }
        return project;
    }

    public Task StartAsync(DeviceDefinition[] devices, CancellationToken cancellationToken) => Task.Run(() =>
    {
        var project = BuildProject(devices, out var tags, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var engine = _engine = new RuntimeEngine();
        _tags = tags;
        engine.TagValueSampled += OnSample;
        engine.Start(project);
        PublishInitialStates(engine);
        _monitor = MonitorAsync(engine, _stopping.Token);
    }, cancellationToken);

    public Task ApplyAsync(DeviceDefinition[] devices, CancellationToken cancellationToken) => Task.Run(() =>
    {
        var engine = _engine ?? throw new InvalidOperationException("采集未启动。");
        var project = BuildProject(devices, out var tags, cancellationToken);
        // After the handoff, finish publishing the same configuration as the engine.
        cancellationToken.ThrowIfCancellationRequested();
        engine.ApplyProject(project);
        _tags = tags;
        PublishInitialStates(engine);
    }, cancellationToken);

    private void PublishInitialStates(RuntimeEngine engine)
    {
        // A disabled or statically invalid tag has no scheduled read.
        foreach (var snapshot in engine.GetSnapshots())
            if (snapshot.Quality is TagQuality.Disabled or TagQuality.NotConnected or TagQuality.AccessDenied ||
                snapshot.IsStaticValidationError)
                Publish(snapshot);
    }

    private void OnSample(object? sender, TagValueChangedEventArgs args) => Publish(args.Snapshot);

    // The runtime exposes scaled arrays as object[]. Keep numeric samples usable
    // via GetValue<double[]>() and return the same type on write read-back.
    private static object? SampleValue(object? value) =>
        value is object[] items && items.Length != 0 && items.All(x => x is double)
            ? Array.ConvertAll(items, x => (double)x) : value;

    private void Publish(TagValueSnapshot snapshot) => Sampled(new Sample
    {
        TagId = snapshot.TagId, Quality = snapshot.Quality,
        Timestamp = snapshot.Timestamp, IsIsolated = snapshot.IsTagIsolated,
        Value = snapshot.Quality is TagQuality.Good or TagQuality.Uncertain ? SampleValue(snapshot.Value) : null,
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

    private static WriteTagRequest CreateRequest((string ChannelId, TagConfig Tag) target, FormattedWrite write) => new()
    {
        ChannelId = target.ChannelId, DeviceId = target.Tag.DeviceId,
        GroupId = target.Tag.GroupId, TagId = target.Tag.Id, DataType = target.Tag.DataType.ToString(),
        ElementOffset = write.ElementOffset, ElementCount = write.ElementCount,
        RawValueText = write.IsRaw ? write.Text : null,
        ValueText = write.IsRaw ? string.Empty : write.Text, Origin = "IPC.Plc.Core"
    };

    private static WriteResult ToWriteResult(WriteTagResponse result) => new()
    {
        Success = result.Success && !result.OutcomeUnknown && !result.Canceled,
        Error = result.ErrorMessage,
        Outcome = result.OutcomeUnknown ? WriteOutcome.Unknown : result.Canceled ? WriteOutcome.Canceled :
            result.Success ? WriteOutcome.Accepted : WriteOutcome.Failed,
        ReadBackSucceeded = result.ReadBackSucceeded,
        ReadBackValue = !result.ReadBackSucceeded ? null :
            SampleValue(result.CurrentValue.Value is Array array ? array.Clone() : result.CurrentValue.Value)
    };

    public async Task<WriteResult> WriteAsync(string tagId, FormattedWrite write, CancellationToken cancellationToken)
    {
        var engine = _engine ?? throw new InvalidOperationException("采集未启动。");
        if (!_tags.TryGetValue(tagId, out var tag))
            throw new InvalidOperationException("点位已移除或尚未应用。");
        return ToWriteResult(await engine.WriteTagAsync(CreateRequest(tag, write), cancellationToken).ConfigureAwait(false));
    }

    public async Task<WriteResult[]> WriteManyAsync((string Id, FormattedWrite Write)[] items, WriteResult[] results,
        CancellationToken cancellationToken)
    {
        var engine = _engine;
        var tags = _tags;
        var requests = new WriteTagRequest[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            if (results[i] != null) continue;
            if (engine == null || !tags.TryGetValue(items[i].Id, out var tag))
                results[i] = new WriteResult { Error = "采集已停止或点位已移除。" };
            else
                requests[i] = CreateRequest(tag, items[i].Write);
        }
        if (engine == null) return results;
        var responses = await engine.WriteTagsAsync(requests, cancellationToken).ConfigureAwait(false);
        for (int i = 0; i < results.Length; i++)
            results[i] ??= ToWriteResult(responses[i]);
        return results;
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
