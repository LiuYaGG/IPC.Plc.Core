/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Values
* 项目描述 ：
* 类 名 称 ：RuntimeSchedulerStatus
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Values
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using System;
using System.Collections.Generic;

namespace IPC.Runtime.Values
{
    /// <summary>设备轮询调度器的健康、队列和任务快照。 Health, queue and task snapshot of the device scheduler.</summary>
    public sealed class RuntimeSchedulerStatus
    {
        /// <summary>创建健康状态未知、统计为空的调度器快照。 Creates a scheduler snapshot with unknown health and empty statistics.</summary>
        public RuntimeSchedulerStatus()
        {
            IsolationStrategy = string.Empty;
            HealthStatus = "Unknown";
            HealthMessage = string.Empty;
            Queue = new RuntimePollingQueueStatus();
            Timeout = new RuntimeTimeoutStats();
            AcquisitionLatency = new RuntimeAcquisitionLatencyStats();
            Tasks = new List<RuntimePollingTaskStatus>();
        }

        /// <summary>设备轮询隔离策略名称。 Name of the device polling isolation strategy.</summary>
        public string IsolationStrategy { get; set; }
        /// <summary>调度器当前健康等级。 Current scheduler health level.</summary>
        public string HealthStatus { get; set; }
        /// <summary>健康评估的说明。 Explanation of the health assessment.</summary>
        public string HealthMessage { get; set; }
        /// <summary>全局可同时轮询的设备数量上限。 Global limit on simultaneous device polls.</summary>
        public int MaxConcurrentDevicePolls { get; set; }
        /// <summary>调度器检查待执行任务的间隔，单位为毫秒。 Interval between scheduler checks in milliseconds.</summary>
        public int SchedulerIntervalMs { get; set; }
        /// <summary>是否在队列压力过高时限制新任务。 Whether to throttle new work under queue pressure.</summary>
        public bool BackpressureEnabled { get; set; }
        /// <summary>当前是否正在限制任务入队。 Whether queue admissions are currently throttled.</summary>
        public bool BackpressureActive { get; set; }
        /// <summary>触发背压的排队任务数。 Pending task count that activates backpressure.</summary>
        public int QueueHighWatermark { get; set; }
        /// <summary>解除背压的排队任务数。 Pending task count that clears backpressure.</summary>
        public int QueueLowWatermark { get; set; }
        /// <summary>触发背压时延后调度的毫秒数。 Scheduling delay under backpressure in milliseconds.</summary>
        public int BackpressureDelayMs { get; set; }
        /// <summary>每轮调度最多可入队的设备轮询数。 Maximum device polls queued per scheduler tick.</summary>
        public int MaxDevicePollsQueuedPerSchedulerTick { get; set; }
        /// <summary>判定轮询过慢的耗时阈值，单位为毫秒。 Duration threshold for a slow poll in milliseconds.</summary>
        public int SlowPollThresholdMs { get; set; }
        /// <summary>单次轮询的超时设置，单位为毫秒。 Timeout for a single poll in milliseconds.</summary>
        public int PollTimeoutMs { get; set; }
        /// <summary>累计进入轮询队列的任务数。 Total polling tasks queued.</summary>
        public long TotalQueued { get; set; }
        /// <summary>累计开始执行的轮询任务数。 Total polling tasks started.</summary>
        public long TotalStarted { get; set; }
        /// <summary>累计完成的轮询任务数。 Total polling tasks completed.</summary>
        public long TotalCompleted { get; set; }
        /// <summary>累计失败的轮询任务数。 Total polling tasks that failed.</summary>
        public long TotalFailed { get; set; }
        /// <summary>累计慢轮询次数。 Total slow polls.</summary>
        public long TotalSlow { get; set; }
        /// <summary>受背压限制的累计次数。 Total throttling events due to backpressure.</summary>
        public long TotalBackpressureThrottled { get; set; }
        /// <summary>受调度速率限制的累计次数。 Total scheduling rate limit events.</summary>
        public long TotalRateLimited { get; set; }
        /// <summary>等待分发的标签变更通知数。 Pending tag change notifications.</summary>
        public int TagValueChangedPendingCount { get; set; }
        /// <summary>标签变更通知在内存中排队的容量上限。 In-memory queue capacity for tag change notifications.</summary>
        public int TagValueChangedQueueLimit { get; set; }
        /// <summary>观测到的标签变更通知最大积压数。 Peak pending tag change notifications.</summary>
        public int TagValueChangedMaxObservedPendingCount { get; set; }
        /// <summary>累计入队的标签变更通知数。 Total tag change notifications queued.</summary>
        public long TotalTagValueChangedQueued { get; set; }
        /// <summary>累计分发的标签变更通知数。 Total tag change notifications dispatched.</summary>
        public long TotalTagValueChangedDispatched { get; set; }
        /// <summary>累计丢弃的标签变更通知数。 Total tag change notifications discarded.</summary>
        public long TotalTagValueChangedDropped { get; set; }
        /// <summary>当前轮询队列的负载和限流统计。 Current poll queue load and throttling statistics.</summary>
        public RuntimePollingQueueStatus Queue { get; set; }
        /// <summary>轮询及单次读取的超时统计。 Timeout statistics for polls and individual reads.</summary>
        public RuntimeTimeoutStats Timeout { get; set; }
        /// <summary>近期采集和恢复探测的延迟分布。 Recent acquisition and recovery probe latency distributions.</summary>
        public RuntimeAcquisitionLatencyStats AcquisitionLatency { get; set; }
        /// <summary>各设备的轮询任务状态。 Polling task status by device.</summary>
        public IList<RuntimePollingTaskStatus> Tasks { get; set; }
    }

    /// <summary>固定容量的近期延迟统计，恢复探测排队时间不含设备物理离线时长。 Recent fixed-size latency windows. Probe delays exclude time spent physically offline.</summary>
    public sealed class RuntimeAcquisitionLatencyStats
    {
        /// <summary>每个观测窗口最多保留的样本数。 Maximum samples retained in each observation window.</summary>
        public int SampleCapacity { get; set; }
        /// <summary>生成统计快照的 UTC 时间。 UTC time when the statistics were captured.</summary>
        public DateTime SampleTimeUtc { get; set; }
        /// <summary>未计入统计的无效样本数。 Invalid samples excluded from the statistics.</summary>
        public long RejectedSampleCount { get; set; }
        /// <summary>首次读取延迟分布，单位为毫秒。 Initial read latency distribution in milliseconds.</summary>
        public RuntimeLatencyDistribution InitialReadLatencyMs { get; set; } = new RuntimeLatencyDistribution();
        /// <summary>正常采集时相邻刷新之间的间隔分布，单位为毫秒。 Distribution of healthy refresh intervals in milliseconds.</summary>
        public RuntimeLatencyDistribution HealthyRefreshGapMs { get; set; } = new RuntimeLatencyDistribution();
        /// <summary>标签恢复探测的排队延迟分布，单位为毫秒。 Queue delay distribution for tag recovery probes in milliseconds.</summary>
        public RuntimeLatencyDistribution TagProbeQueueDelayMs { get; set; } = new RuntimeLatencyDistribution();
        /// <summary>设备恢复探测的排队延迟分布，单位为毫秒。 Queue delay distribution for device recovery probes in milliseconds.</summary>
        public RuntimeLatencyDistribution DeviceProbeQueueDelayMs { get; set; } = new RuntimeLatencyDistribution();
    }

    /// <summary>最近有效观测值的延迟分布。 Latency distribution of recent valid observations.</summary>
    public sealed class RuntimeLatencyDistribution
    {
        /// <summary>计数器上次重置以来的有效观测总数。 Total valid observations since the counter was last reset.</summary>
        public long Count { get; set; }
        /// <summary>近期采样窗口中保留的观测数。 Observations retained in the recent sample window.</summary>
        public int WindowCount { get; set; }
        /// <summary>最近一个有效延迟值，单位为毫秒。 Latest valid latency in milliseconds.</summary>
        public double LastMs { get; set; }
        /// <summary>近期窗口中的平均延迟，单位为毫秒。 Mean latency in the recent window in milliseconds.</summary>
        public double AverageMs { get; set; }
        /// <summary>近期窗口中的第 95 百分位延迟，单位为毫秒。 95th percentile latency in the recent window in milliseconds.</summary>
        public double P95Ms { get; set; }
        /// <summary>近期窗口中的第 99 百分位延迟，单位为毫秒。 99th percentile latency in the recent window in milliseconds.</summary>
        public double P99Ms { get; set; }
        /// <summary>近期窗口内最长延迟，单位为毫秒。 Maximum latency in the recent window in milliseconds.</summary>
        public double MaxMs { get; set; }
    }

    /// <summary>设备轮询队列负载和背压统计。 Device polling queue load and backpressure statistics.</summary>
    public sealed class RuntimePollingQueueStatus
    {
        /// <summary>等待执行的轮询任务数。 Poll tasks awaiting execution.</summary>
        public int PendingCount { get; set; }
        /// <summary>排队等待的设备恢复探测数。 Device recovery probes awaiting execution.</summary>
        public int RecoveryPendingCount { get; set; }
        /// <summary>正在执行的轮询任务数。 Poll tasks currently running.</summary>
        public int RunningCount { get; set; }
        /// <summary>轮询队列允许积压的任务数上限。 Maximum number of pending poll tasks.</summary>
        public int QueueLimit { get; set; }
        /// <summary>启用背压的任务数量阈值。 Task count threshold for enabling backpressure.</summary>
        public int HighWatermark { get; set; }
        /// <summary>停止背压的任务数量阈值。 Task count threshold for disabling backpressure.</summary>
        public int LowWatermark { get; set; }
        /// <summary>等待任务数占队列容量的百分比。 Pending tasks as a percentage of queue capacity.</summary>
        public double UtilizationPercent { get; set; }
        /// <summary>当前是否正在限制任务入队。 Whether queue admissions are currently throttled.</summary>
        public bool BackpressureActive { get; set; }
        /// <summary>可用于普通设备轮询的剩余并发名额。 Remaining worker slots for regular device polls.</summary>
        public int AvailableWorkers { get; set; }
        /// <summary>拒绝入队的轮询任务总数。 Total poll tasks denied admission.</summary>
        public long RejectedCount { get; set; }
        /// <summary>受队列背压限制的累计次数。 Cumulative backpressure throttling events.</summary>
        public long BackpressureThrottledCount { get; set; }
        /// <summary>受轮询调度速率限制的累计次数。 Cumulative poll rate limit events.</summary>
        public long RateLimitedCount { get; set; }
        /// <summary>观测到的最大轮询积压数。 Peak pending poll count.</summary>
        public int MaxObservedPendingCount { get; set; }
        /// <summary>最近一次背压事件的时间。 Time of the last backpressure event.</summary>
        public DateTime LastBackpressureTime { get; set; }
        /// <summary>最近一次背压事件的说明。 Details of the last backpressure event.</summary>
        public string LastBackpressureMessage { get; set; } = string.Empty;
    }

    /// <summary>轮询和读取超时的累计及近期统计。 Cumulative and recent poll and read timeout statistics.</summary>
    public sealed class RuntimeTimeoutStats
    {
        /// <summary>累计轮询超时次数。 Total poll timeouts.</summary>
        public long PollTimeoutCount { get; set; }
        /// <summary>累计读取超时次数。 Total read timeouts.</summary>
        public long ReadTimeoutCount { get; set; }
        /// <summary>最近统计窗口内的轮询超时次数。 Poll timeouts in the recent window.</summary>
        public long RecentPollTimeoutCount { get; set; }
        /// <summary>最近统计窗口内的读取超时次数。 Read timeouts in the recent window.</summary>
        public long RecentReadTimeoutCount { get; set; }
        /// <summary>近期超时统计窗口长度，单位为秒。 Length of the recent timeout window in seconds.</summary>
        public int TimeoutWindowSeconds { get; set; }
        /// <summary>最近一次超时的时间。 Time of the most recent timeout.</summary>
        public DateTime LastTimeoutTime { get; set; }
        /// <summary>最近一次超时涉及的设备名称。 Device involved in the most recent timeout.</summary>
        public string LastTimeoutDeviceName { get; set; } = string.Empty;
        /// <summary>最近一次超时的说明。 Details of the most recent timeout.</summary>
        public string LastTimeoutMessage { get; set; } = string.Empty;
    }

    /// <summary>单台设备的轮询任务状态与耗时。 Polling task state and timing for one device.</summary>
    public sealed class RuntimePollingTaskStatus
    {
        /// <summary>初始化设备轮询任务状态。 Initializes a device polling task status.</summary>
        public RuntimePollingTaskStatus()
        {
            DeviceId = string.Empty;
            DeviceName = string.Empty;
            Status = string.Empty;
            LastError = string.Empty;
        }

        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>设备名称。 Device name.</summary>
        public string DeviceName { get; set; }
        /// <summary>轮询任务标识。 Poll task identifier.</summary>
        public long TaskId { get; set; }
        /// <summary>轮询任务的执行状态。 Execution state of the polling task.</summary>
        public string Status { get; set; }
        /// <summary>是否已有待执行的轮询任务。 Whether a poll is waiting in the queue.</summary>
        public bool IsQueued { get; set; }
        /// <summary>当前任务是否正在执行。 Whether the task is running.</summary>
        public bool IsRunning { get; set; }
        /// <summary>任务进入队列的时间。 Time the task entered the queue.</summary>
        public DateTime QueuedTime { get; set; }
        /// <summary>任务开始执行的时间。 Time execution started.</summary>
        public DateTime StartedTime { get; set; }
        /// <summary>任务执行结束的时间。 Time execution finished.</summary>
        public DateTime FinishedTime { get; set; }
        /// <summary>最近执行耗时，单位为毫秒。 Duration of the last execution in milliseconds.</summary>
        public long LastDurationMs { get; set; }
        /// <summary>超过慢轮询阈值的次数。 Number of polls exceeding the slow threshold.</summary>
        public long SlowPollCount { get; set; }
        /// <summary>轮询超时次数。 Number of poll timeouts.</summary>
        public long TimeoutCount { get; set; }
        /// <summary>最近一次错误的说明。 Description of the most recent error.</summary>
        public string LastError { get; set; }
    }
}
