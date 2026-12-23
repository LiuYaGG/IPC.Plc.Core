/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Resilience
* 项目描述 ：
* 类 名 称 ：CircuitBreakerStatus
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Resilience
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

namespace IPC.Runtime.Resilience;

/// <summary>熔断器当前状态和累计计数。 Current circuit breaker state and cumulative counters.</summary>
public sealed class CircuitBreakerStatus
{
    /// <summary>初始化空的熔断器状态快照。 Initializes a circuit breaker status snapshot.</summary>
    public CircuitBreakerStatus()
    {
        Name = string.Empty;
        State = "Closed";
        LastFailureMessage = string.Empty;
        DegradedMode = string.Empty;
    }

    /// <summary>熔断器名称。 Circuit breaker name.</summary>
    public string Name { get; set; }
    /// <summary>是否已启用熔断保护。 Whether protection is enabled.</summary>
    public bool Enabled { get; set; }
    /// <summary>当前为闭合、断开或半开状态。 Current closed, open or half-open state.</summary>
    public string State { get; set; }
    /// <summary>是否处于阻止请求的断开状态。 Whether the open circuit is blocking requests.</summary>
    public bool IsOpen { get; set; }
    /// <summary>是否处于允许试探性请求的半开状态。 Whether the circuit is half-open for trial requests.</summary>
    public bool IsHalfOpen { get; set; }
    /// <summary>连续失败次数。 Number of consecutive failures.</summary>
    public int ConsecutiveFailures { get; set; }
    /// <summary>连续成功次数。 Number of consecutive successes.</summary>
    public int ConsecutiveSuccesses { get; set; }
    /// <summary>已记录的失败总次数。 Total recorded failures.</summary>
    public long TotalFailures { get; set; }
    /// <summary>已记录的成功总次数。 Total recorded successes.</summary>
    public long TotalSuccesses { get; set; }
    /// <summary>触发熔断的累计次数。 Total circuit trips.</summary>
    public long TotalTrips { get; set; }
    /// <summary>拒绝放行的请求总数。 Total requests denied admission.</summary>
    public long TotalRejected { get; set; }
    /// <summary>熔断器断开的本地时间。 Local time when the circuit opened.</summary>
    public DateTime OpenedTime { get; set; }
    /// <summary>下一次允许试探的本地时间。 Local time of the next allowed trial.</summary>
    public DateTime NextRetryTime { get; set; }
    /// <summary>最近一次失败的本地时间。 Local time of the latest failure.</summary>
    public DateTime LastFailureTime { get; set; }
    /// <summary>最近一次失败的原因。 Reason for the latest failure.</summary>
    public string LastFailureMessage { get; set; }
    /// <summary>熔断期间的降级处理方式。 Fallback behavior while the circuit is open.</summary>
    public string DegradedMode { get; set; }
}
