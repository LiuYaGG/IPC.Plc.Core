using System.Runtime.InteropServices;
using Tally = IPC.Runtime.Engine.AcquisitionTagWindow.Tally;
using GapKind = IPC.Runtime.Engine.AcquisitionTagWindow.GapKind;

namespace IPC.Runtime.Engine;

/// <summary>一批设备读取的范围、结果与耗时。 Address range, outcomes and duration of a read batch.</summary>
/// <param name="TimestampUtc">记录时间，采用 UTC。 Time of the observation in UTC.</param>
/// <param name="FirstAddress">本批次首个地址。 First address in the batch.</param>
/// <param name="LastAddress">本批次最后一个地址。 Last address in the batch.</param>
/// <param name="TagCount">涉及的标签数。 Number of tags in the batch.</param>
/// <param name="RequestCount">本批次的读取请求数。 Read requests in this batch.</param>
/// <param name="SuccessCount">成功读取的数量。 Number of successful reads.</param>
/// <param name="FailedCount">失败的读取数量。 Number of failed reads.</param>
/// <param name="DeferredCount">延后处理的数量。 Number of deferred reads.</param>
/// <param name="ElapsedMs">批次耗时，单位为毫秒。 Batch duration in milliseconds.</param>
/// <param name="Mode">本批次的读取方式。 Read mode used for the batch.</param>
public sealed record AcquisitionBatch(DateTime TimestampUtc, string FirstAddress, string LastAddress,
    int TagCount, int RequestCount, int SuccessCount, int FailedCount, int DeferredCount, double? ElapsedMs, string Mode);

/// <summary>设备采集过程中记录的诊断事件。 Diagnostic event captured during device polling.</summary>
/// <param name="TimestampUtc">记录时间，采用 UTC。 Time of the observation in UTC.</param>
/// <param name="Kind">事件类别。 Event category.</param>
/// <param name="TagId">标签标识。 Tag identifier.</param>
/// <param name="Address">相关设备地址，设备级事件可为空。 Associated address, optional for device events.</param>
/// <param name="Message">采集事件的说明。 Description of the acquisition event.</param>
public sealed record AcquisitionEvent(DateTime TimestampUtc, string Kind, string? TagId, string? Address, string Message);

/// <summary>单个标签的限时采集跟踪记录。 Time-limited acquisition trace for a single tag.</summary>
/// <param name="TagId">标签标识。 Tag identifier.</param>
/// <param name="ExpiresUtc">跟踪到期时间，采用 UTC。 UTC time when the trace expires.</param>
/// <param name="SampleUtc">最近一次跟踪的采样时间，采用 UTC。 UTC time of the latest traced sample.</param>
/// <param name="QueueMs">读取前的排队时间，单位为毫秒。 Queue delay before reading in milliseconds.</param>
/// <param name="ReadMs">设备读取耗时，单位为毫秒。 Device read duration in milliseconds.</param>
public sealed record AcquisitionTrace(string TagId, DateTime ExpiresUtc, DateTime? SampleUtc = null,
    double? QueueMs = null, double? ReadMs = null);

/// <summary>设备在观测窗口内的采集质量和延迟统计。 Acquisition quality and timing statistics for a device during the observation window.</summary>
/// <param name="DeviceId">设备唯一标识。 Device identifier.</param>
/// <param name="WindowSeconds">统计窗口长度，单位为秒。 Observation window length in seconds.</param>
/// <param name="ToleranceMs">计算准时率使用的容差，单位为毫秒。 Tolerance for on-time samples in milliseconds.</param>
/// <param name="ObservedSinceUtc">统计起始时间，采用 UTC。 Start of the observation interval in UTC.</param>
/// <param name="Periods">设备配置的有效采集周期列表，单位为毫秒。 Configured effective scan periods in milliseconds.</param>
/// <param name="Expected">观测窗口内应采集的次数。 Number of samples due in the observation window.</param>
/// <param name="OnTime">在容差内按时完成的次数。 Samples completed within the allowed tolerance.</param>
/// <param name="Late">超出准时容差的采样次数。 Samples completed beyond the timing tolerance.</param>
/// <param name="Failed">读取失败的次数。 Number of failed reads.</param>
/// <param name="Missed">错过的采样次数。 Number of missed sampling slots.</param>
/// <param name="OnTimePercent">准时采样占应采样次数的百分比。 Percentage of expected samples completed on time.</param>
/// <param name="MaxGapMs">最长采样间隔，单位为毫秒，缺少观测时为空。 Longest sampling gap in milliseconds, absent if unobserved.</param>
/// <param name="P95GapMs">采样间隔的第 95 百分位数，单位为毫秒。 95th percentile of sampling gaps in milliseconds.</param>
/// <param name="IsolatedCount">当前隔离的标签数。 Number of currently isolated tags.</param>
/// <param name="Batches">近期批读记录。 Recent read batches.</param>
/// <param name="Events">近期采集诊断事件。 Recent acquisition events.</param>
/// <param name="Trace">当前有效的标签跟踪，无跟踪时为空。 Active tag trace, if any.</param>
/// <param name="SlowTags">按所选规则排列的慢标签统计。 Slow tag statistics in the selected sort order.</param>
/// <param name="ObservedAtUtc">生成统计结果的时间，采用 UTC。 Time the report was captured in UTC.</param>
/// <param name="ConnectionIncidents">观测到的连接中断及恢复记录。 Observed connection outages and recoveries.</param>
public sealed record DeviceAcquisitionReport(string DeviceId, int WindowSeconds, int ToleranceMs, DateTime ObservedSinceUtc,
    int[] Periods, long Expected, long OnTime, long Late, long Failed, long Missed, double? OnTimePercent,
    double? MaxGapMs, double? P95GapMs, int IsolatedCount, AcquisitionBatch[] Batches, AcquisitionEvent[] Events,
    AcquisitionTrace? Trace, AcquisitionSlowTag[] SlowTags, DateTime ObservedAtUtc,
    AcquisitionConnectionIncident[] ConnectionIncidents);

// Slot counters are bounded by the window, regardless of sample volume. Only tags actively on
// periodic polling have a deadline; first reads, quarantined tags and change subscriptions do not.
internal sealed class DeviceAcquisitionDiagnostics
{
    private const int WindowSeconds = 300;
    private const int ToleranceMs = 100;
    private const int HistoryLimit = 40;
    private const long Second = TimeSpan.TicksPerSecond;
    private const long Millisecond = TimeSpan.TicksPerMillisecond;
    private readonly DateTime _startedUtc = DateTime.UtcNow;
    private readonly object _gate = new();
    private readonly Dictionary<string, Deadline> _deadlines = new(StringComparer.OrdinalIgnoreCase);
    private readonly Bucket?[] _window = new Bucket[WindowSeconds];
    private readonly AcquisitionTagWindow _tagWindow = new(WindowSeconds);
    private readonly Queue<AcquisitionBatch> _batches = new();
    private readonly Queue<AcquisitionEvent> _events = new();
    private readonly AcquisitionConnectionIncidents _connectionIncidents = new();

    private readonly record struct Deadline(int PeriodMs, DateTime DueUtc, DateTime LastGoodUtc);

    private sealed class Counters
    {
        public long OnTime, Late, Failed, Missed;
        public double? MaxGap;
        public Dictionary<int, int>? GapHistogram;
    }

    private sealed class Bucket(long second)
    {
        public long Second = second;
        public readonly Dictionary<int, Counters> ByPeriod = new();
    }

    public void Reconcile(Func<string, int, bool> keep, bool connectionDisabled = false)
    {
        lock (_gate)
        {
            foreach (var pair in _deadlines)
                if (!keep(pair.Key, pair.Value.PeriodMs)) _deadlines.Remove(pair.Key);
            if (connectionDisabled) _connectionIncidents.ResetActive();
        }
    }

    public void Suspend(string tagId)
    {
        lock (_gate) _deadlines.Remove(tagId);
    }

    public void RecordPeriodic(string tagId, int periodMs, DateTime completedUtc, DateTime nextDueUtc, bool valid)
    {
        lock (_gate)
        {
            DateTime lastGood = default;
            if (_deadlines.TryGetValue(tagId, out var prior) && prior.PeriodMs == periodMs)
            {
                CompleteSlot(tagId, prior, completedUtc, valid);
                lastGood = prior.LastGoodUtc;
                if (valid && lastGood != default)
                {
                    double gap = (completedUtc - lastGood).TotalMilliseconds;
                    if (gap >= 0)
                    {
                        Counters counters = Record(completedUtc.Ticks, periodMs, tagId, new Tally
                        {
                            GapStart = lastGood, GapEnd = completedUtc, Gap = GapKind.Sample
                        });
                        // The histogram retains every gap. Bins are 1 ms below 1 s, 10 ms
                        // below 10 s, and 100 ms thereafter. Return the upper bin edge.
                        int step = gap < 1000 ? 1 : gap < 10000 ? 10 : 100;
                        int bin = (int)Math.Min(int.MaxValue, Math.Ceiling(gap / step) * step);
                        var histogram = counters.GapHistogram ??= new();
                        histogram[bin] = histogram.GetValueOrDefault(bin) + 1;
                    }
                }
            }
            else if (!valid) return;
            if (valid) lastGood = completedUtc;
            _deadlines[tagId] = new(periodMs, nextDueUtc, lastGood);
        }
    }

    public void RecordFailure(string tagId, DateTime completedUtc, string? message = null)
    {
        lock (_gate)
        {
            if (!_deadlines.Remove(tagId, out var prior)) return;
            CompleteSlot(tagId, prior, completedUtc, false);
            if (prior.LastGoodUtc != default && completedUtc >= prior.LastGoodUtc)
            {
                // Periodic accounting stops here, even if the tag remains isolated for longer.
                Record(completedUtc.Ticks, prior.PeriodMs, tagId, new Tally
                {
                    GapStart = prior.LastGoodUtc,
                    GapEnd = completedUtc,
                    Gap = GapKind.ReadFailure,
                    GapError = string.IsNullOrWhiteSpace(message) ? null : message.Length > 512 ? message[..512] : message
                });
            }
        }
    }

    private void CompleteSlot(string tagId, Deadline prior, DateTime completedUtc, bool valid)
    {
        if (completedUtc < prior.DueUtc) return;
        long step = prior.PeriodMs * Millisecond;
        long skipped = (completedUtc.Ticks - prior.DueUtc.Ticks) / step;
        long lastDue = prior.DueUtc.Ticks + skipped * step;
        long cutoff = (completedUtc.Ticks / Second - WindowSeconds + 1) * Second;
        // An outage can span days. Jump to the visible window, then credit skipped
        // slots in bulk per second, rather than replaying a tag's missed reads.
        long due = FirstDueAtOrAfter(prior.DueUtc.Ticks, cutoff, step);
        _tagWindow.AddMissed(due, lastDue, prior.PeriodMs, tagId);
        while (due < lastDue)
        {
            long end = Math.Min(lastDue, (due / Second + 1) * Second);
            long count = (end - due + step - 1) / step;
            GetCounters(due, prior.PeriodMs).Missed += count;
            due += count * step;
        }
        if (lastDue < cutoff) return;
        Tally slot = default;
        if (!valid) slot.Failed = 1;
        else if (completedUtc.Ticks - lastDue <= ToleranceMs * Millisecond) slot.OnTime = 1;
        else slot.Late = 1;
        Record(lastDue, prior.PeriodMs, tagId, slot);
    }

    private static long FirstDueAtOrAfter(long due, long cutoff, long step) =>
        due >= cutoff ? due : due + (cutoff - due + step - 1) / step * step;

    private Counters Record(long ticks, int periodMs, string tagId, in Tally delta)
    {
        var counters = GetCounters(ticks, periodMs);
        counters.OnTime += delta.OnTime;
        counters.Late += delta.Late;
        counters.Failed += delta.Failed;
        counters.Missed += delta.Missed;
        if (delta.GapEnd != default)
            counters.MaxGap = Math.Max(counters.MaxGap ?? 0, TimeSpan.FromTicks(delta.GapTicks).TotalMilliseconds);
        _tagWindow.Add(ticks, periodMs, tagId, delta);
        return counters;
    }

    private Counters GetCounters(long ticks, int periodMs)
    {
        long second = ticks / Second;
        ref Bucket? bucket = ref _window[second % WindowSeconds];
        if (bucket == null || bucket.Second != second) bucket = new Bucket(second);
        if (!bucket.ByPeriod.TryGetValue(periodMs, out var counters))
            bucket.ByPeriod.Add(periodMs, counters = new Counters());
        return counters;
    }

    public void RecordBatch(AcquisitionBatch batch)
    {
        lock (_gate) Append(_batches, batch);
    }

    public void RecordEvent(string kind, string? tagId, string? address, string? message)
    {
        string detail = message ?? string.Empty;
        if (detail.Length > 512) detail = detail[..512];
        lock (_gate)
        {
            var observation = new AcquisitionEvent(DateTime.UtcNow, kind, tagId, address, detail);
            Append(_events, observation);
            _connectionIncidents.Record(observation);
        }
    }

    private static void Append<T>(Queue<T> queue, T item)
    {
        if (queue.Count >= HistoryLimit) queue.Dequeue();
        queue.Enqueue(item);
    }

    public DeviceAcquisitionReport Capture(string deviceId, int[] periods, int? periodFilter, int isolatedCount, AcquisitionTrace? trace,
        string? slowSort = null)
    {
        var histogram = new Dictionary<int, long>();
        long onTime = 0, late = 0, failed = 0, missed = 0, gapCount = 0;
        double? maxGap = null;
        DateTime now;
        AcquisitionConnectionIncident[] incidents;
        AcquisitionBatch[] batches;
        AcquisitionEvent[] events;
        Dictionary<int, Dictionary<string, Tally>>? tagTotals;
        DateTime since;
        lock (_gate)
        {
            now = DateTime.UtcNow;
            long cutoff = Math.Max(_startedUtc.Ticks, (now.Ticks / Second - WindowSeconds + 1) * Second);
            since = new DateTime(cutoff, DateTimeKind.Utc);
            tagTotals = slowSort is "gap" or "misses" ? _tagWindow.Capture(cutoff / Second, now.Ticks / Second, periodFilter) : null;
            incidents = tagTotals == null ? [] : _connectionIncidents.Capture(since);
            foreach (var bucket in _window)
            {
                if (bucket == null || bucket.Second < cutoff / Second || bucket.Second > now.Ticks / Second) continue;
                foreach (var (period, counters) in bucket.ByPeriod)
                {
                    if (periodFilter.HasValue && period != periodFilter) continue;
                    onTime += counters.OnTime;
                    late += counters.Late;
                    failed += counters.Failed;
                    missed += counters.Missed;
                    if (counters.MaxGap.HasValue) maxGap = Math.Max(maxGap ?? 0, counters.MaxGap.Value);
                    if (counters.GapHistogram == null) continue;
                    foreach (var (gap, count) in counters.GapHistogram)
                    {
                        histogram[gap] = histogram.GetValueOrDefault(gap) + count;
                        gapCount += count;
                    }
                }
            }
            long expiredThrough = now.Ticks - ToleranceMs * Millisecond;
            foreach (var (tagId, deadline) in _deadlines)
            {
                if (periodFilter.HasValue && deadline.PeriodMs != periodFilter) continue;
                long step = deadline.PeriodMs * Millisecond;
                long due = FirstDueAtOrAfter(deadline.DueUtc.Ticks, cutoff, step);
                Tally pending = default;
                if (due <= expiredThrough)
                {
                    pending.Missed = (int)((expiredThrough - due) / step + 1);
                    missed += pending.Missed;
                }
                if (deadline.LastGoodUtc != default && now.Ticks - deadline.LastGoodUtc.Ticks > step + ToleranceMs * Millisecond)
                {
                    maxGap = Math.Max(maxGap ?? 0, (now - deadline.LastGoodUtc).TotalMilliseconds);
                    pending.GapStart = deadline.LastGoodUtc;
                    pending.GapEnd = now;
                    pending.Gap = GapKind.Ongoing;
                }
                if (tagTotals != null && pending.HasObservation)
                {
                    var rows = AcquisitionTagWindow.GetPeriod(tagTotals, deadline.PeriodMs);
                    CollectionsMarshal.GetValueRefOrAddDefault(rows, tagId, out _).Add(pending);
                }
            }
            batches = _batches.Reverse().ToArray();
            events = _events.Reverse().ToArray();
        }
        double? p95 = null;
        long rank = (long)Math.Ceiling(gapCount * 0.95);
        foreach (var (gap, count) in histogram.OrderBy(pair => pair.Key))
        {
            rank -= count;
            if (rank <= 0) { p95 = gap; break; }
        }
        long expected = onTime + late + failed + missed;
        var slowTags = AcquisitionTagWindow.Rank(tagTotals, slowSort);
        var related = incidents.Where(incident => slowTags.Any(tag => tag.GapStartUtc is DateTime start &&
            incident.StartedUtc <= (tag.GapEndUtc ?? now) && (incident.RecoveredUtc ?? now) >= start)).ToArray();
        return new(deviceId, WindowSeconds, ToleranceMs, since, periods, expected, onTime, late, failed, missed,
            expected > 0 ? Math.Round(onTime * 100d / expected, 2) : null, maxGap, p95, isolatedCount, batches, events, trace,
            slowTags, now, related);
    }
}
