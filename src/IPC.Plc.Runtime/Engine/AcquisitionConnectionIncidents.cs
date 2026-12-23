namespace IPC.Runtime.Engine;

/// <summary>一次设备连接中断及其恢复时间。 A device connection outage and its recovery time.</summary>
/// <param name="StartedUtc">连接中断开始时间，采用 UTC。 UTC time when the outage started.</param>
/// <param name="RecoveredUtc">连接恢复时间，采用 UTC，尚未恢复时为空。 UTC recovery time, absent while disconnected.</param>
/// <param name="Message">中断原因或诊断消息。 Outage reason or diagnostic message.</param>
public sealed record AcquisitionConnectionIncident(DateTime StartedUtc, DateTime? RecoveredUtc, string Message);

// Owned by a device's diagnostics lock. Retry events extend the existing incident;
// bursts of per-tag failures cannot evict the first connection failure.
internal sealed class AcquisitionConnectionIncidents
{
    private const int Limit = 80;
    private readonly Queue<AcquisitionConnectionIncident> _completed = new();
    private AcquisitionConnectionIncident? _active;

    public void Record(AcquisitionEvent observation)
    {
        switch (observation.Kind)
        {
            case "DeviceConnectionFailure":
                _active ??= new(observation.TimestampUtc, null, observation.Message);
                break;
            case "DeviceConnectionRecovered" when _active != null:
                if (_completed.Count == Limit) _completed.Dequeue();
                _completed.Enqueue(_active with { RecoveredUtc = observation.TimestampUtc });
                _active = null;
                break;
        }
    }

    public AcquisitionConnectionIncident[] Capture(DateTime cutoffUtc)
    {
        while (_completed.TryPeek(out var oldest) && oldest.RecoveredUtc < cutoffUtc)
            _completed.Dequeue();
        return _active == null ? _completed.Reverse().ToArray() : [_active, .. _completed.Reverse()];
    }

    public void ResetActive() => _active = null;
}
