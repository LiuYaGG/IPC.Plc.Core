using System.Collections.Concurrent;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Core;

/// <summary>管理设备、点位和后台采集。注册点位后调用 StartAsync，每个实例独立启停。 Manages devices, tags and background polling. Call StartAsync after registering tags. Each instance starts and stops independently.</summary>
public sealed partial class PlcManager : IDisposable, IAsyncDisposable
{
    /// <summary>创建已注册内置驱动的独立运行引擎。 Creates a standalone runtime engine with the built-in drivers registered.</summary>
    /// <param name="options">调度选项。传入 null 时使用默认值。 Scheduler settings, or null to use the defaults.</param>
    /// <returns>由调用方负责启动、停止和释放的引擎。 An engine that the caller must start, stop and dispose.</returns>
    public static IPC.Runtime.Engine.RuntimeEngine CreateRuntimeEngine(IPC.Runtime.Engine.RuntimeSchedulerOptions? options = null)
    {
        NativeBackend.EnsureRegistered();
        return new IPC.Runtime.Engine.RuntimeEngine(options ?? new IPC.Runtime.Engine.RuntimeSchedulerOptions());
    }

    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly Dictionary<string, PlcDevice> _devices = new(StringComparer.OrdinalIgnoreCase);
    internal object Gate { get; } = new();
    private volatile Session? _session;
    private bool _disposed;
    private long _dropped;

    /// <summary>点位的值、质量或隔离状态变化时在后台线程触发。 Raised on a background thread when a tag’s value, quality or isolation state changes.</summary>
    public event EventHandler<PlcSampleEventArgs>? TagValueChanged;
    /// <summary>点位采样时在后台线程触发，包括数值未变化的采样。 Raised on a background thread for tag samples, including unchanged values.</summary>
    public event EventHandler<PlcSampleEventArgs>? TagSampled;
    /// <summary>设备运行状态或连接状态发生变化时在后台线程触发。 Raised on a background thread when the device state or connection status changes.</summary>
    public event EventHandler<PlcStatus>? DeviceStatusChanged;
    /// <summary>报告设备状态监控或事件处理程序抛出的异常。 Reports exceptions from device status monitoring or event handlers.</summary>
    public event Action<Exception>? ErrorOccurred;

    /// <summary>因通知队列已满而丢弃的累计通知数。缓存仍会更新。 Total notifications dropped because the queue was full. The cache still updates.</summary>
    public long DroppedNotifications => Interlocked.Read(ref _dropped);
    /// <summary>当前实例是否已启动采集。各设备的连接情况见其 Status。 Whether polling has started on this instance. Check each device’s Status for connectivity.</summary>
    public bool IsRunning => _session is { Running: true };
    /// <summary>按名称获取已注册的设备。 Gets a registered device by name.</summary>
    /// <param name="name">设备注册名称，忽略大小写。 The case-insensitive registered device name.</param>
    /// <exception cref="KeyNotFoundException">未注册该设备。 No device is registered with this name.</exception>
    public PlcDevice this[string name]
    {
        get { lock (Gate) return _devices[name]; }
    }

    /// <summary>使用连接参数的副本注册设备。运行中添加后需调用 ApplyAsync。 Registers a device using a copy of the connection settings. Call ApplyAsync after adding it during polling.</summary>
    /// <param name="name">设备名称，在当前管理器中唯一，忽略大小写。 The device name, unique within this manager ignoring case.</param>
    /// <param name="connection">协议、地址及驱动配置。 Protocol, address and driver settings.</param>
    /// <returns>已注册的设备，可继续添加分组和点位。 The registered device to which groups and tags can be added.</returns>
    /// <exception cref="ArgumentException">设备名称为空或与现有名称重复。 The device name is blank or already registered.</exception>
    /// <exception cref="ArgumentNullException">连接参数为 null。 The connection settings are null.</exception>
    public PlcDevice AddDevice(string name, PlcConnectionOptions connection)
    {
        if (connection == null) throw new ArgumentNullException(nameof(connection));
        var device = new PlcDevice(this, PlcTagCollection.CheckedName(name), connection);
        lock (Gate)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(PlcManager));
            _devices.Add(device.DeviceName, device);
        }
        return device;
    }

    /// <summary>从配置移除设备及其所有点位。运行中需调用 ApplyAsync 使更改生效。 Removes the device and its tags from the configuration. Call ApplyAsync during polling to apply the change.</summary>
    /// <param name="name">设备注册名称，忽略大小写。 The case-insensitive registered device name.</param>
    /// <returns>找到并移除设备时为 true。 True if the device was found and removed.</returns>
    public bool RemoveDevice(string name)
    {
        lock (Gate) return _devices.Remove(name);
    }

    private sealed class Plan
    {
        public Dictionary<string, PlcTag> Tags { get; } = new();
        public Dictionary<string, PlcDevice> Devices { get; }
        public DeviceDefinition[] Configuration { get; }

        public Plan(PlcManager manager, CancellationToken cancellationToken)
        {
            lock (manager.Gate)
            {
                Devices = new Dictionary<string, PlcDevice>(manager._devices, StringComparer.OrdinalIgnoreCase);
                Configuration = Devices.Values.Select(device => device.Export(Tags, cancellationToken)).ToArray();
            }
        }

        public void ResetRemoved(Plan? next)
        {
            foreach (var tag in Tags.Values)
                if (next == null || !next.Tags.ContainsKey(tag.Id)) tag.Reset();
            foreach (var device in Devices.Values)
                if (next == null || !next.Devices.TryGetValue(device.DeviceName, out var other) || other != device)
                    device.Update(new PlcStatus { DeviceName = device.DeviceName, Status = "Stopped" });
        }
    }

    /// <summary>启动后台采集，无需等待设备上线。重复调用不会启动额外的轮询器。 Starts background polling without waiting for devices to come online. Repeated calls reuse the running session.</summary>
    /// <returns>调度启动后完成的任务。 A task that completes once scheduling has started.</returns>
    /// <exception cref="ObjectDisposedException">管理器已释放。 The manager has been disposed.</exception>
    public Task StartAsync() => StartAsync(CancellationToken.None);

    /// <summary>启动后台采集，无需等待设备上线。重复调用不会启动额外的轮询器。 Starts background polling without waiting for devices to come online. Repeated calls reuse the running session.</summary>
    /// <param name="cancellationToken">可在等待或准备配置时取消。 Cancels the wait or configuration preparation.</param>
    /// <returns>调度启动后完成的任务。 A task that completes once scheduling has started.</returns>
    /// <exception cref="OperationCanceledException">操作在等待或准备配置时被取消。 The operation was canceled while waiting or preparing the configuration.</exception>
    /// <exception cref="ObjectDisposedException">管理器已释放。 The manager has been disposed.</exception>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_disposed) throw new ObjectDisposedException(nameof(PlcManager));
            if (IsRunning) return;
            var plan = await Task.Run(() => new Plan(this, cancellationToken), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var session = new Session(this, plan);
            _session = session;
            try
            {
                await session.Backend.StartAsync(plan.Configuration, cancellationToken).ConfigureAwait(false);
                session.MarkStarted();
            }
            catch
            {
                await EndSessionAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally { _lifecycle.Release(); }
    }

    /// <summary>批量应用增删、启停和周期变更。配置未变的设备保持现有连接。 Applies additions, removals, enablement and polling interval changes together. Devices with unchanged settings keep their connections.</summary>
    /// <returns>新配置应用后完成的任务。 A task that completes when the new configuration has been applied.</returns>
    /// <exception cref="InvalidOperationException">采集尚未启动或已停止。 Polling has not started or has stopped.</exception>
    public Task ApplyAsync() => ApplyAsync(CancellationToken.None);

    /// <summary>批量应用增删、启停和周期变更。配置未变的设备保持现有连接。 Applies additions, removals, enablement and polling interval changes together. Devices with unchanged settings keep their connections.</summary>
    /// <param name="cancellationToken">可在等待或准备配置时取消。 Cancels the wait or configuration preparation.</param>
    /// <returns>新配置应用后完成的任务。 A task that completes when the new configuration has been applied.</returns>
    /// <exception cref="InvalidOperationException">采集尚未启动或已停止。 Polling has not started or has stopped.</exception>
    /// <exception cref="OperationCanceledException">操作在等待或准备配置时被取消。 The operation was canceled while waiting or preparing the configuration.</exception>
    public async Task ApplyAsync(CancellationToken cancellationToken)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var session = RequireSession();
            var next = await Task.Run(() => new Plan(this, cancellationToken), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var previous = session.Active;
            session.Active = next;
            try
            {
                await session.Backend.ApplyAsync(next.Configuration, cancellationToken).ConfigureAwait(false);
                previous.ResetRemoved(next);
            }
            catch
            {
                session.Active = previous;
                next.ResetRemoved(previous);
                throw;
            }
        }
        finally { _lifecycle.Release(); }
    }

    private Session RequireSession() => _session is { Running: true } session ? session :
        throw new InvalidOperationException("请先启动 PLC 采集。");

    internal Task<WriteResult> WriteAsync(PlcTag tag, FormattedWrite write, CancellationToken cancellationToken)
    {
        var session = RequireSession();
        if (!session.Active.Tags.ContainsKey(tag.Id))
            throw new InvalidOperationException("点位已移除或尚未应用。");
        return session.Backend.WriteAsync(tag.Id, write, cancellationToken);
    }

    /// <summary>按输入顺序合并可共用报文的写入，允许部分成功，无自动回滚或重试。 Combines compatible writes in input order. Individual writes can succeed or fail independently. No automatic rollback or retry occurs.</summary>
    /// <param name="writes">点位和值的有序列表。局部写入可使用 <see cref="PlcArrayRange"/>。 Ordered tag and value pairs. Use <see cref="PlcArrayRange"/> for partial writes.</param>
    /// <returns>按输入顺序返回的逐项写入结果。 One write result per item in input order.</returns>
    /// <exception cref="InvalidOperationException">采集尚未启动或已停止。 Polling has not started or has stopped.</exception>
    /// <exception cref="ArgumentNullException">写入列表为 null。 The list of writes is null.</exception>
    public Task<WriteResult[]> WriteManyAsync(params (PlcTag Tag, object Value)[] writes) =>
        WriteManyAsync(CancellationToken.None, writes);

    /// <summary>按输入顺序合并可共用报文的写入，允许部分成功，无自动回滚或重试。 Combines compatible writes in input order. Individual writes can succeed or fail independently. No automatic rollback or retry occurs.</summary>
    /// <param name="items">点位和值的有序列表。局部写入可使用 <see cref="PlcArrayRange"/>。 Ordered tag and value pairs. Use <see cref="PlcArrayRange"/> for partial writes.</param>
    /// <param name="cancellationToken">取消尚未发送的写入，保留已执行项的结果。 Cancels unsent writes and preserves the outcomes of completed items.</param>
    /// <returns>按输入顺序返回的逐项写入结果。 One write result per item in input order.</returns>
    /// <exception cref="InvalidOperationException">采集尚未启动或已停止。 Polling has not started or has stopped.</exception>
    /// <exception cref="ArgumentNullException">写入列表为 null。 The list of writes is null.</exception>
    public Task<WriteResult[]> WriteManyAsync((PlcTag Tag, object Value)[] items, CancellationToken cancellationToken) =>
        WriteManyAsync(cancellationToken, items);

    /// <summary>按输入顺序合并可共用报文的写入，允许部分成功，无自动回滚或重试。 Combines compatible writes in input order. Individual writes can succeed or fail independently. No automatic rollback or retry occurs.</summary>
    /// <param name="cancellationToken">取消尚未发送的写入，保留已执行项的结果。 Cancels unsent writes and preserves the outcomes of completed items.</param>
    /// <param name="writes">点位和值的有序列表。局部写入可使用 <see cref="PlcArrayRange"/>。 Ordered tag and value pairs. Use <see cref="PlcArrayRange"/> for partial writes.</param>
    /// <returns>按输入顺序返回的逐项写入结果。 One write result per item in input order.</returns>
    /// <exception cref="InvalidOperationException">采集尚未启动或已停止。 Polling has not started or has stopped.</exception>
    /// <exception cref="ArgumentNullException">写入列表为 null。 The list of writes is null.</exception>
    public Task<WriteResult[]> WriteManyAsync(CancellationToken cancellationToken, params (PlcTag Tag, object Value)[] writes)
    {
        if (writes == null) throw new ArgumentNullException(nameof(writes));
        if (writes.Length == 0) return Task.FromResult(Array.Empty<WriteResult>());
        var session = RequireSession();
        var plan = session.Active;
        var results = new WriteResult[writes.Length];
        var items = new (string Id, FormattedWrite Write)[writes.Length];
        for (int i = 0; i < writes.Length; i++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                results[i] = new WriteResult { Outcome = WriteOutcome.Canceled, Error = "写入已取消，未发送。" };
                continue;
            }
            var (tag, value) = writes[i];
            if (tag == null || !plan.Tags.TryGetValue(tag.Id, out var registered) || !ReferenceEquals(registered, tag))
            {
                results[i] = new WriteResult { Error = "点位未注册或不属于当前采集实例。" };
                continue;
            }
            try { items[i] = (tag.Id, tag.FormatWrite(value)); }
            catch (Exception ex) { results[i] = new WriteResult { Error = ex.Message }; }
        }
        if (!ReferenceEquals(_session, session) || !session.Running || !ReferenceEquals(session.Active, plan))
        {
            for (int i = 0; i < results.Length; i++)
                results[i] ??= new WriteResult { Error = "采集已停止或配置已变更，未执行该项。" };
            return Task.FromResult(results);
        }
        return session.Backend.WriteManyAsync(items, results, cancellationToken);
    }

    /// <summary>停止采集，释放连接和订阅，保留注册配置以供再次启动。 Stops polling, closes connections and subscriptions, and keeps the registered configuration for the next start.</summary>
    /// <returns>停止和资源清理完成时结束的任务。 A task that completes after shutdown and cleanup.</returns>
    public Task StopAsync() => CloseAsync(false);

    /// <summary>停止采集，释放连接和订阅，保留注册配置以供再次启动。 Stops polling, closes connections and subscriptions, and keeps the registered configuration for the next start.</summary>
    /// <param name="cancellationToken">只可取消等待。停止流程启动后会完成清理。 Cancels only the wait to begin stopping. Cleanup runs to completion once started.</param>
    /// <returns>停止和资源清理完成时结束的任务。 A task that completes after shutdown and cleanup.</returns>
    /// <exception cref="OperationCanceledException">停止流程开始前已取消等待。 The wait was canceled before shutdown began.</exception>
    public Task StopAsync(CancellationToken cancellationToken) => CloseAsync(false, cancellationToken);

    private async Task EndSessionAsync()
    {
        var session = _session;
        if (session == null) return;
        _session = null;
        session.MarkStopped();
        try { await session.Backend.StopAsync().ConfigureAwait(false); }
        finally
        {
            session.Complete();
            session.Active.ResetRemoved(null);
        }
    }

    private async Task CloseAsync(bool dispose, CancellationToken cancellationToken = default)
    {
        await _lifecycle.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (dispose) lock (Gate) _disposed = true;
            await EndSessionAsync().ConfigureAwait(false);
        }
        finally { _lifecycle.Release(); }
    }

    /// <summary>同步停止采集并释放管理器。 Stops polling synchronously and disposes the manager.</summary>
    public void Dispose() => CloseAsync(true).GetAwaiter().GetResult();

    /// <summary>异步停止采集并释放管理器。 Stops polling asynchronously and disposes the manager.</summary>
    /// <returns>清理完成后结束的任务。 A task that completes when cleanup finishes.</returns>
    public ValueTask DisposeAsync() => new(CloseAsync(true));

    // Only cache updates run on the sampling path. A slow UI subscriber cannot block device I/O.
    private sealed class Session
    {
        private readonly PlcManager _owner;
        private readonly BlockingCollection<Action> _notifications = new(16384);
        public volatile Plan Active;
        private volatile bool _running;
        public bool Running => _running;
        public NativeBackend Backend { get; } = new();

        public void MarkStarted()
        {
            _running = true;
            new Thread(Dispatch) { Name = "IPC.Plc.Core notifications", IsBackground = true }.Start();
        }

        public void MarkStopped() => _running = false;

        public Session(PlcManager owner, Plan plan)
        {
            _owner = owner;
            Active = plan;
            Backend.Sampled += OnSample;
            Backend.StatusChanged += OnStatus;
            Backend.Faulted += OnFault;
        }

        private void OnSample(Sample sample)
        {
            if (_owner._session != this || !Active.Tags.TryGetValue(sample.TagId, out var tag)) return;
            var current = new PlcSnapshot(sample);
            var previous = tag.Update(current);
            var sampled = _owner.TagSampled;
            var changed = _owner.TagValueChanged;
            if (changed != null && !current.DiffersFrom(previous)) changed = null;
            if (sampled == null && changed == null) return;
            var args = new PlcSampleEventArgs(tag, previous, current);
            Enqueue(() =>
            {
                if (!Active.Tags.ContainsKey(tag.Id)) return;
                Notify(sampled, args);
                Notify(changed, args);
            });
        }

        private void OnStatus(PlcStatus status)
        {
            if (_owner._session != this || !Active.Devices.TryGetValue(status.DeviceName, out var device)) return;
            var previous = device.Update(status);
            if (previous.Status != status.Status || previous.IsConnected != status.IsConnected)
                Enqueue(() => Notify(_owner.DeviceStatusChanged, status.Copy()));
        }

        private void OnFault(Exception exception)
        {
            if (_owner._session != this) return;
            Enqueue(() => Report(exception));
        }

        private void Notify<T>(EventHandler<T>? handlers, T args) where T : EventArgs
        {
            if (handlers == null) return;
            foreach (EventHandler<T> handler in handlers.GetInvocationList())
            {
                try { handler(_owner, args); }
                catch (Exception exception) { Report(exception); }
            }
        }

        private void Report(Exception exception)
        {
            try { _owner.ErrorOccurred?.Invoke(exception); }
            catch { /* An error handler must not terminate the dispatch thread. */ }
        }

        private void Enqueue(Action notification)
        {
            try
            {
                if (!_notifications.TryAdd(notification)) Interlocked.Increment(ref _owner._dropped);
            }
            catch (InvalidOperationException) when (_owner._session != this) { }
        }

        private void Dispatch()
        {
            foreach (var notify in _notifications.GetConsumingEnumerable())
            {
                if (_owner._session != this) break;
                notify();
            }
        }

        public void Complete()
        {
            Backend.Sampled -= OnSample;
            Backend.StatusChanged -= OnStatus;
            Backend.Faulted -= OnFault;
            _notifications.CompleteAdding();
        }
    }
}
