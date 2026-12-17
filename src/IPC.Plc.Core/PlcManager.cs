using System.Collections.Concurrent;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Core;

/// <summary>注册设备和点位后，调用 StartAsync 即可在后台持续采集。每个实例独立启停。</summary>
public sealed partial class PlcManager : IDisposable, IAsyncDisposable
{
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly Dictionary<string, PlcDevice> _devices = new(StringComparer.OrdinalIgnoreCase);
    internal object Gate { get; } = new();
    private volatile Session? _session;
    private bool _disposed;
    private long _dropped;

    public event EventHandler<PlcSampleEventArgs>? TagValueChanged;
    public event EventHandler<PlcSampleEventArgs>? TagSampled;
    public event EventHandler<PlcStatus>? DeviceStatusChanged;
    public event Action<Exception>? ErrorOccurred;

    public long DroppedNotifications => Interlocked.Read(ref _dropped);
    public bool IsRunning => _session is { Running: true };
    public PlcDevice this[string name]
    {
        get { lock (Gate) return _devices[name]; }
    }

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

    public bool RemoveDevice(string name)
    {
        lock (Gate) return _devices.Remove(name);
    }

    private sealed class Plan
    {
        public Dictionary<string, PlcTag> Tags { get; } = new();
        public Dictionary<string, PlcDevice> Devices { get; }
        public DeviceDefinition[] Configuration { get; }

        public Plan(PlcManager manager)
        {
            lock (manager.Gate)
            {
                Devices = new Dictionary<string, PlcDevice>(manager._devices, StringComparer.OrdinalIgnoreCase);
                Configuration = Devices.Values.Select(device => device.Export(Tags)).ToArray();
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

    /// <summary>初始化调度，不等待每台 PLC 上线。重复启动同一实例不会增加轮询器。</summary>
    public async Task StartAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) throw new ObjectDisposedException(nameof(PlcManager));
            if (IsRunning) return;
            var plan = await Task.Run(() => new Plan(this)).ConfigureAwait(false);
            var session = new Session(this, plan);
            _session = session;
            try
            {
                await session.Backend.StartAsync(plan.Configuration).ConfigureAwait(false);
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

    /// <summary>批量提交新增、删除、启停和周期变更。无需重新连接未更改的设备。</summary>
    public async Task ApplyAsync()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var session = RequireSession();
            var next = await Task.Run(() => new Plan(this)).ConfigureAwait(false);
            var previous = session.Active;
            session.Active = next;
            try
            {
                await session.Backend.ApplyAsync(next.Configuration).ConfigureAwait(false);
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

    internal Task<WriteResult> WriteAsync(PlcTag tag, string text)
    {
        var session = RequireSession();
        if (!session.Active.Tags.ContainsKey(tag.Id))
            throw new InvalidOperationException("点位已移除或尚未应用。");
        return session.Backend.WriteAsync(tag.Id, text);
    }

    public Task StopAsync() => CloseAsync(false);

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

    private async Task CloseAsync(bool dispose)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (dispose) lock (Gate) _disposed = true;
            await EndSessionAsync().ConfigureAwait(false);
        }
        finally { _lifecycle.Release(); }
    }

    public void Dispose() => CloseAsync(true).GetAwaiter().GetResult();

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
