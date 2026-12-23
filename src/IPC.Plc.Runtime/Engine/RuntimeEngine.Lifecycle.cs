using System.Diagnostics;
using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;

namespace IPC.Runtime.Engine;

public sealed partial class RuntimeEngine
{
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private readonly object _operationLock = new();
    private CancellationTokenSource? _runCancellation;
    private int _operations;
    private TaskCompletionSource? _idle;

    /// <summary>使用指定工程配置启动采集。 Starts polling with the supplied project configuration.</summary>
    /// <param name="config">要使用的工程配置。 Project configuration to use.</param>
    public void Start(ProjectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _lifecycle.Wait();
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_writeAuthority is { CanRunBusiness: false }) throw new PlcWriteDeniedException("HA_NOT_ACTIVE");
            if (_timer != null || _deviceStatesById.Count > 0)
                StopCoreAsync().GetAwaiter().GetResult();
            StartCore(config);
        }
        finally { _lifecycle.Release(); }
    }

    /// <summary>停止采集并等待正在执行的工作结束。 Stops polling and waits for outstanding work to finish.</summary>
    public void Stop() => StopAsync().GetAwaiter().GetResult();

    /// <summary>停止接收新任务，异步等待在途读写结束和驱动清理完成。 Stops accepting work and asynchronously waits for pending I/O, writes and driver cleanup.</summary>
    public Task StopAsync() => ShutdownAsync(dispose: false);

    /// <summary>停止采集并同步释放引擎资源。 Stops acquisition and synchronously releases engine resources.</summary>
    public void Dispose() => ShutdownAsync(dispose: true).GetAwaiter().GetResult();

    /// <summary>停止采集并异步释放引擎资源。 Stops acquisition and asynchronously releases engine resources.</summary>
    public ValueTask DisposeAsync() => new(ShutdownAsync(dispose: true));

    private async Task ShutdownAsync(bool dispose)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed) return;
            await StopCoreAsync(dispose).ConfigureAwait(false);
        }
        finally { _lifecycle.Release(); }
    }

    private Task StopCoreAsync(bool dispose = false)
    {
        CancellationTokenSource? cancellation;
        lock (_operationLock)
        {
            cancellation = _runCancellation;
            _runCancellation = null;
        }
        // Reject new work before returning to the caller. Driver cleanup can block,
        // so only the admission barrier runs on the caller's thread.
        return Task.Run(() => FinishShutdownAsync(cancellation, dispose));
    }

    private async Task FinishShutdownAsync(CancellationTokenSource? cancellation, bool dispose)
    {
        Timer? timer;
        DeviceRuntimeState[] devices;
        lock (_syncRoot)
        {
            timer = _timer;
            _timer = null;
            Interlocked.Increment(ref _runtimeGeneration);
            devices = _deviceStatesById.Values.ToArray();
            _deviceStatesById.Clear();
            _nextReadUtcByTagId.Clear();
            _acquisitionTraces.Clear();
        }

        if (cancellation != null)
        {
            try { await cancellation.CancelAsync().ConfigureAwait(false); }
            catch (AggregateException ex) { Trace.TraceError("PLC cancellation callback failed: {0}", ex); }
        }
        if (timer != null) await timer.DisposeAsync().ConfigureAwait(false);
        ClearPollingQueue();
        StopSubscriptionDispatchers();
        await Parallel.ForEachAsync(devices, new ParallelOptions { MaxDegreeOfParallelism = 16 },
            (device, _) => new ValueTask(ReleaseDeviceStateAsync(device))).ConfigureAwait(false);

        // Include removed devices from earlier ApplyProject calls, discarded clients,
        // previous scheduler timers and writers waiting for a channel lease.
        Task idle;
        lock (_operationLock)
        {
            idle = _operations == 0 ? Task.CompletedTask :
                (_idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }
        await idle.ConfigureAwait(false);
        cancellation?.Dispose();
        ClearPollingQueue();
        _eventBus.Drain(TimeSpan.FromSeconds(2));
        ClearTagValueChangedQueue();
        if (dispose)
        {
            _disposed = true;
            StopTagValueChangedDispatcher();
            _recoveryProbeSemaphore.Dispose();
            _devicePollSemaphore.Dispose();
        }
    }

    private bool TryBeginOperation(out CancellationToken stopping)
    {
        lock (_operationLock)
        {
            if (_runCancellation == null)
            {
                stopping = default;
                return false;
            }
            stopping = _runCancellation.Token;
            _operations++;
            return true;
        }
    }

    private void EndOperation()
    {
        lock (_operationLock)
        {
            if (--_operations == 0)
            {
                _idle?.TrySetResult();
                _idle = null;
            }
        }
    }

    private void TrackCleanup(Task cleanup)
    {
        if (cleanup.IsCompletedSuccessfully) return;
        lock (_operationLock) _operations++;
        _ = ObserveCleanupAsync(cleanup);
    }

    private async Task ObserveCleanupAsync(Task cleanup)
    {
        try { await cleanup.ConfigureAwait(false); }
        catch (Exception ex) { Trace.TraceError("PLC cleanup failed: {0}", ex); }
        finally { EndOperation(); }
    }

    private void ReleaseDeviceStateWithoutWaiting(DeviceRuntimeState state)
    {
        InvalidateSubscriptionDispatcher(state);
        TrackCleanup(Task.Run(() => ReleaseDeviceStateAsync(state)));
    }

    private async Task ReleaseDeviceStateAsync(DeviceRuntimeState state)
    {
        await state.Actor.CloseAsync().ConfigureAwait(false);
        InvalidateSubscriptionDispatcher(state);
        state.DisposeSubscription();
        IPlcClient? client = state.Client;
        state.Client = null;
        if (client != null) await DisposeClientAsync(client).ConfigureAwait(false);
    }

    private void ScheduleClientDisposal(IPlcClient? client)
    {
        if (client != null) TrackCleanup(Task.Run(() => DisposeClientAsync(client)));
    }

    private static async Task DisposeClientAsync(IPlcClient client)
    {
        try { await PlcClientInvoker.DisconnectAsync(client).ConfigureAwait(false); }
        catch (Exception ex) { Trace.TraceWarning("PLC disconnect failed: {0}", ex.Message); }
        // This runs on a background cleanup task. Final disposal must still run
        // when the synchronous I/O queue is saturated during a mass disconnect.
        try { client.Dispose(); }
        catch (Exception ex) { Trace.TraceError("PLC driver disposal failed: {0}", ex.Message); }
    }
}
