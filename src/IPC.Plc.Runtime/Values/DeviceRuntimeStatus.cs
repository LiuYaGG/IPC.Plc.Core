/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Values
* 项目描述 ：
* 类 名 称 ：DeviceRuntimeStatus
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
using IPC.Runtime.Resilience;

namespace IPC.Runtime.Values
{
    
    
    
    
    
    
    
    
    
    /// <summary>设备的稳定连接状态、传输状态及采集统计。 Stable device status, transport connectivity and polling counters.</summary>
    public sealed class DeviceRuntimeStatus
    {
        /// <summary>创建尚无轮询记录的设备状态。 Creates a device status with no polling history.</summary>
        public DeviceRuntimeStatus()
        {
            ChannelId = string.Empty;
            ChannelName = string.Empty;
            DeviceId = string.Empty;
            DeviceName = string.Empty;
            Protocol = string.Empty;
            Status = "Unknown";
            LastTaskStatus = string.Empty;
            LastError = string.Empty;
            DeviceState = "Unknown";
            ChannelKey = string.Empty;
            ChannelStatus = "Unknown";
            ChannelLastError = string.Empty;
            RecoveryState = "Idle";
            ProtocolCircuitBreaker = new CircuitBreakerStatus { Name = "ProtocolDriver", Enabled = true };
        }

        /// <summary>通道唯一标识。 Channel identifier.</summary>
        public string ChannelId { get; set; }
        /// <summary>通道名称。 Channel name.</summary>
        public string ChannelName { get; set; }
        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>设备名称。 Device name.</summary>
        public string DeviceName { get; set; }
        /// <summary>设备使用的通信协议。 Communication protocol used by the device.</summary>
        public string Protocol { get; set; }
        /// <summary>设备配置是否已启用。 Whether the device is enabled in configuration.</summary>
        public bool Enabled { get; set; }
        /// <summary>按稳定设备状态判定的在线标志，底层连接见 TransportConnected。 Online flag derived from stable device status. See TransportConnected for the underlying connection.</summary>
        public bool IsConnected { get; set; }
        /// <summary>设备当前是否正在执行轮询。 Whether a poll is in progress for this device.</summary>
        public bool IsPolling { get; set; }
        /// <summary>是否已有待执行的轮询任务。 Whether a poll is waiting in the queue.</summary>
        public bool IsQueued { get; set; }
        /// <summary>经防抖处理的设备状态。 Debounced device status.</summary>
        public string Status { get; set; }
        /// <summary>连续失败次数。 Number of consecutive failures.</summary>
        public int ConsecutiveFailures { get; set; }
        /// <summary>设备累计读取次数。 Total device reads.</summary>
        public long TotalReads { get; set; }
        /// <summary>成功读取次数。 Successful device reads.</summary>
        public long SuccessfulReads { get; set; }
        /// <summary>失败读取次数。 Failed device reads.</summary>
        public long FailedReads { get; set; }
        /// <summary>成功读取占全部读取的百分比，保留两位小数。 Successful reads as a percentage of total reads, rounded to two decimals.</summary>
        public double SuccessRate { get; set; }
        /// <summary>最近一次轮询时间。 Time of the last poll.</summary>
        public DateTime LastPollTime { get; set; }
        /// <summary>最近一次成功读取的时间。 Time of the last successful read.</summary>
        public DateTime LastSuccessTime { get; set; }
        /// <summary>最近一次读取失败的时间。 Time of the last failed read.</summary>
        public DateTime LastFailureTime { get; set; }
        /// <summary>计划下次重连的本地时间。 Local time scheduled for the next reconnect.</summary>
        public DateTime NextReconnectTime { get; set; }
        /// <summary>上一次重连的退避延迟，单位为毫秒。 Most recent reconnect backoff in milliseconds.</summary>
        public int LastReconnectDelayMs { get; set; }
        /// <summary>计划下次轮询的本地时间。 Local time scheduled for the next poll.</summary>
        public DateTime NextPollTime { get; set; }
        /// <summary>当前轮询任务标识。 Identifier of the current poll task.</summary>
        public long CurrentTaskId { get; set; }
        /// <summary>最近一次轮询任务的状态。 Status of the latest polling task.</summary>
        public string LastTaskStatus { get; set; }
        /// <summary>最近一次轮询任务的耗时，单位为毫秒。 Duration of the latest poll task in milliseconds.</summary>
        public long LastTaskDurationMs { get; set; }
        /// <summary>超过慢轮询阈值的次数。 Number of polls exceeding the slow threshold.</summary>
        public long SlowPollCount { get; set; }
        /// <summary>轮询超时次数。 Number of poll timeouts.</summary>
        public long TimeoutCount { get; set; }
        /// <summary>最近一次错误的说明。 Description of the most recent error.</summary>
        public string LastError { get; set; }
        /// <summary>当前设备使用的协议熔断器快照。 Protocol circuit breaker snapshot for this device.</summary>
        public CircuitBreakerStatus ProtocolCircuitBreaker { get; set; }
        /// <summary>设备内部的运行状态。 Internal runtime state of the device.</summary>
        public string DeviceState { get; set; }
        /// <summary>驱动客户端直接报告的连接状态。 Connection state reported directly by the driver client.</summary>
        public bool TransportConnected { get; set; }
        /// <summary>故障设备是否已被隔离。 Whether the failing device has been isolated.</summary>
        public bool IsIsolated { get; set; }
        /// <summary>设备故障恢复的当前阶段。 Current phase of device recovery.</summary>
        public string RecoveryState { get; set; }
        /// <summary>设备开始隔离的本地时间。 Local time when device isolation began.</summary>
        public DateTime IsolatedSinceTime { get; set; }
        /// <summary>下次设备恢复探测的本地时间。 Local time of the next device recovery probe.</summary>
        public DateTime NextRecoveryProbeTime { get; set; }
        /// <summary>物理通信通道的标识键。 Key identifying the physical communication channel.</summary>
        public string ChannelKey { get; set; }
        /// <summary>物理通信通道状态。 Physical channel status.</summary>
        public string ChannelStatus { get; set; }
        /// <summary>物理通道连续通信失败次数。 Consecutive communication failures on the physical channel.</summary>
        public int ChannelConsecutiveFailures { get; set; }
        /// <summary>物理通道最近通信成功的本地时间。 Local time of the last successful channel operation.</summary>
        public DateTime ChannelLastSuccessTime { get; set; }
        /// <summary>物理通道最近通信失败的本地时间。 Local time of the last failed channel operation.</summary>
        public DateTime ChannelLastFailureTime { get; set; }
        /// <summary>物理通道最近一次通信错误。 Most recent communication error on the physical channel.</summary>
        public string ChannelLastError { get; set; }
    }
}
