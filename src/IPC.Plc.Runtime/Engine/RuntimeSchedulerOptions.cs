/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Engine
* 项目描述 ：
* 类 名 称 ：RuntimeSchedulerOptions
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Engine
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
using IPC.Runtime.Resilience;

namespace IPC.Runtime.Engine
{
    /// <summary>设备调度、故障恢复和队列流量控制参数。 Device scheduling, recovery and queue flow control settings.</summary>
    public sealed class RuntimeSchedulerOptions
    {
        /// <summary>创建默认调度配置，调度间隔为 50 毫秒。 Creates default scheduling options with a 50 ms scheduler interval.</summary>
        public RuntimeSchedulerOptions()
        {
            IsolationStrategy = "SemaphoreLimitedPerDeviceQueue";
            MaxConcurrentDevicePolls = Math.Max(16, Math.Min(64, Environment.ProcessorCount * 8));
            SchedulerIntervalMs = 50;
            RecoveryProbeIntervalMs = 1000;
            RecoveryProbeTimeoutMs = 1000;
            MaxConcurrentRecoveryProbes = 4;
            DevicePollQueueLimit = 1024;
            BackpressureEnabled = true;
            QueueHighWatermarkPercent = 80;
            QueueLowWatermarkPercent = 50;
            BackpressureDelayMs = 500;
            MaxDevicePollsQueuedPerSchedulerTick = 0;
            ProtocolDriverCircuitBreaker = new CircuitBreakerOptions
            {
                FailureThreshold = 3,
                SuccessThreshold = 1,
                BreakDurationSeconds = 30,
                DegradedMode = "SkipDevicePoll"
            };
            SlowPollThresholdMs = 5000;
            PollTimeoutMs = 10000;
            DeviceStatusFailureDebounceCount = 3;
            DeviceStatusFailureDebounceMs = 2000;
            DeviceStatusRecoveryDebounceCount = 1;
            DeviceStatusRecoveryDebounceMs = 0;
            TagValueChangedQueueLimit = 100000;
            MaxReadItemsPerTurn = 128;
            InitialReadItemsPerTurn = 16;
            SingleReadsPerTurn = 4;
            ReadTurnBudgetMs = 50;
            TagRecoveryProbeIntervalMs = 1000;
        }

        /// <summary>设备轮询隔离策略名称。 Name of the device polling isolation strategy.</summary>
        public string IsolationStrategy { get; set; }
        /// <summary>全局设备轮询并发上限，规范化范围为 1 到 256。 Global device poll concurrency limit, normalized to the range 1 to 256.</summary>
        public int MaxConcurrentDevicePolls { get; set; }
        /// <summary>调度器检查待执行任务的间隔，单位为毫秒。 Interval between scheduler checks in milliseconds.</summary>
        public int SchedulerIntervalMs { get; set; }
        /// <summary>隔离设备的恢复探测间隔，单位为毫秒。 Interval between recovery probes for isolated devices in milliseconds.</summary>
        public int RecoveryProbeIntervalMs { get; set; }
        /// <summary>恢复探测的超时时间，单位为毫秒。 Timeout for a recovery probe in milliseconds.</summary>
        public int RecoveryProbeTimeoutMs { get; set; }
        /// <summary>可并发执行的设备恢复探测数上限。 Maximum number of concurrent device recovery probes.</summary>
        public int MaxConcurrentRecoveryProbes { get; set; }
        /// <summary>待执行设备轮询的队列容量。 Queue capacity for pending device polls.</summary>
        public int DevicePollQueueLimit { get; set; }
        /// <summary>是否在队列压力过高时限制新任务。 Whether to throttle new work under queue pressure.</summary>
        public bool BackpressureEnabled { get; set; }
        /// <summary>启动背压的队列占用百分比，默认 80。 Queue utilization percentage that activates backpressure, defaulting to 80.</summary>
        public int QueueHighWatermarkPercent { get; set; }
        /// <summary>解除背压的队列占用百分比，默认 50。 Queue utilization percentage that clears backpressure, defaulting to 50.</summary>
        public int QueueLowWatermarkPercent { get; set; }
        /// <summary>触发背压时延后调度的毫秒数。 Scheduling delay under backpressure in milliseconds.</summary>
        public int BackpressureDelayMs { get; set; }
        /// <summary>每轮最多入队的设备轮询数，非正值按并发上限的两倍计算。 Maximum admissions per tick. A nonpositive value selects twice the concurrency limit.</summary>
        public int MaxDevicePollsQueuedPerSchedulerTick { get; set; }
        /// <summary>协议驱动的熔断与恢复规则。 Circuit breaker and recovery rules for protocol drivers.</summary>
        public CircuitBreakerOptions ProtocolDriverCircuitBreaker { get; set; }
        /// <summary>判定轮询过慢的耗时阈值，单位为毫秒。 Duration threshold for a slow poll in milliseconds.</summary>
        public int SlowPollThresholdMs { get; set; }
        /// <summary>单次轮询的超时设置，单位为毫秒。 Timeout for a single poll in milliseconds.</summary>
        public int PollTimeoutMs { get; set; }
        /// <summary>确认设备故障使用的连续失败次数阈值。 Consecutive failures used to confirm a device fault.</summary>
        public int DeviceStatusFailureDebounceCount { get; set; }
        /// <summary>确认设备故障的防抖时间，单位为毫秒。 Debounce period for device faults in milliseconds.</summary>
        public int DeviceStatusFailureDebounceMs { get; set; }
        /// <summary>确认设备恢复使用的连续成功次数阈值。 Consecutive successes used to confirm device recovery.</summary>
        public int DeviceStatusRecoveryDebounceCount { get; set; }
        /// <summary>确认设备恢复的防抖时间，单位为毫秒。 Debounce period for device recovery in milliseconds.</summary>
        public int DeviceStatusRecoveryDebounceMs { get; set; }
        /// <summary>标签变更通知在内存中排队的容量上限。 In-memory queue capacity for tag change notifications.</summary>
        public int TagValueChangedQueueLimit { get; set; }
        /// <summary>每轮读取的标签数上限。 Maximum number of read items per turn.</summary>
        public int MaxReadItemsPerTurn { get; set; }
        /// <summary>初始读取轮次的标签数设置。 Read item count for initial polling turns.</summary>
        public int InitialReadItemsPerTurn { get; set; }
        /// <summary>每轮允许执行的单点读取次数。 Number of individual reads allowed per turn.</summary>
        public int SingleReadsPerTurn { get; set; }
        /// <summary>单轮读取可用的时间预算，单位为毫秒。 Time budget for one read turn in milliseconds.</summary>
        public int ReadTurnBudgetMs { get; set; }
        /// <summary>隔离标签的恢复探测间隔，单位为毫秒。 Interval between recovery probes for isolated tags in milliseconds.</summary>
        public int TagRecoveryProbeIntervalMs { get; set; }

        /// <summary>返回限制在有效范围内的配置副本并校正队列高低水位。 Returns a bounded copy of the settings with corrected queue watermarks.</summary>
        public RuntimeSchedulerOptions Normalize()
        {
            int maxConcurrentDevicePolls = Clamp(MaxConcurrentDevicePolls, 1, 256);
            int highWatermarkPercent = Clamp(QueueHighWatermarkPercent, 1, 100);
            int lowWatermarkPercent = Clamp(QueueLowWatermarkPercent, 0, 99);
            if (lowWatermarkPercent >= highWatermarkPercent)
                lowWatermarkPercent = Math.Max(0, highWatermarkPercent - 20);

            int maxQueuedPerTick = MaxDevicePollsQueuedPerSchedulerTick <= 0
                ? Math.Max(1, maxConcurrentDevicePolls * 2)
                : Clamp(MaxDevicePollsQueuedPerSchedulerTick, 1, 100000);

            return new RuntimeSchedulerOptions
            {
                IsolationStrategy = string.IsNullOrWhiteSpace(IsolationStrategy)
                    ? "SemaphoreLimitedPerDeviceQueue"
                    : IsolationStrategy.Trim(),
                MaxConcurrentDevicePolls = maxConcurrentDevicePolls,
                SchedulerIntervalMs = Clamp(SchedulerIntervalMs, 20, 60000),
                RecoveryProbeIntervalMs = Clamp(RecoveryProbeIntervalMs, 100, 60000),
                RecoveryProbeTimeoutMs = Clamp(RecoveryProbeTimeoutMs, 100, 60000),
                MaxConcurrentRecoveryProbes = Clamp(MaxConcurrentRecoveryProbes, 1, 64),
                DevicePollQueueLimit = Clamp(DevicePollQueueLimit, 1, 100000),
                BackpressureEnabled = BackpressureEnabled,
                QueueHighWatermarkPercent = highWatermarkPercent,
                QueueLowWatermarkPercent = lowWatermarkPercent,
                BackpressureDelayMs = Clamp(BackpressureDelayMs, 20, 600000),
                MaxDevicePollsQueuedPerSchedulerTick = maxQueuedPerTick,
                ProtocolDriverCircuitBreaker = (ProtocolDriverCircuitBreaker ?? new CircuitBreakerOptions()).Normalize(),
                SlowPollThresholdMs = Clamp(SlowPollThresholdMs, 100, 86400000),
                PollTimeoutMs = Clamp(PollTimeoutMs, 100, 86400000),
                DeviceStatusFailureDebounceCount = Clamp(DeviceStatusFailureDebounceCount, 1, 100),
                DeviceStatusFailureDebounceMs = Clamp(DeviceStatusFailureDebounceMs, 0, 600000),
                DeviceStatusRecoveryDebounceCount = Clamp(DeviceStatusRecoveryDebounceCount, 1, 100),
                DeviceStatusRecoveryDebounceMs = Clamp(DeviceStatusRecoveryDebounceMs, 0, 600000),
                TagValueChangedQueueLimit = Clamp(TagValueChangedQueueLimit, 1, 1000000),
                MaxReadItemsPerTurn = Clamp(MaxReadItemsPerTurn, 1, 1024),
                InitialReadItemsPerTurn = Clamp(InitialReadItemsPerTurn, 1, 128),
                SingleReadsPerTurn = Clamp(SingleReadsPerTurn, 1, 32),
                ReadTurnBudgetMs = Clamp(ReadTurnBudgetMs, 10, 1000),
                TagRecoveryProbeIntervalMs = Clamp(TagRecoveryProbeIntervalMs, 100, 60000)
            };
        }

        private static int Clamp(int value, int minValue, int maxValue)
        {
            if (value < minValue)
                return minValue;
            if (value > maxValue)
                return maxValue;
            return value;
        }
    }
}
