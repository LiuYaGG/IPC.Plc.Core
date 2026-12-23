/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Resilience
* 项目描述 ：
* 类 名 称 ：CircuitBreakerOptions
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

/// <summary>熔断阈值、等待时间和降级策略。 Circuit breaker thresholds, delay and fallback policy.</summary>
public sealed class CircuitBreakerOptions
{
    /// <summary>默认启用熔断，连续失败 5 次后暂停 30 秒。 Enables protection by default with a 30-second break after five consecutive failures.</summary>
    public CircuitBreakerOptions()
    {
        Enabled = true;
        FailureThreshold = 5;
        SuccessThreshold = 2;
        BreakDurationSeconds = 30;
        DegradedMode = "Skip";
    }

    /// <summary>是否启用熔断保护。 Whether circuit breaker protection is enabled.</summary>
    public bool Enabled { get; set; }
    /// <summary>触发熔断所需的连续失败次数。 Consecutive failures required to open the circuit.</summary>
    public int FailureThreshold { get; set; }
    /// <summary>半开时恢复闭合所需的连续成功次数。 Consecutive successes required to close a half-open circuit.</summary>
    public int SuccessThreshold { get; set; }
    /// <summary>熔断后再次尝试前的等待秒数。 Seconds to wait before trying again after a trip.</summary>
    public int BreakDurationSeconds { get; set; }
    /// <summary>熔断期间的降级处理方式。 Fallback behavior while the circuit is open.</summary>
    public string DegradedMode { get; set; }

    /// <summary>复制当前熔断器配置。 Copies the current circuit breaker settings.</summary>
    public CircuitBreakerOptions Clone()
    {
        return new CircuitBreakerOptions
        {
            Enabled = Enabled,
            FailureThreshold = FailureThreshold,
            SuccessThreshold = SuccessThreshold,
            BreakDurationSeconds = BreakDurationSeconds,
            DegradedMode = DegradedMode
        };
    }

    /// <summary>返回校正了阈值和等待时间的配置副本。 Returns a copy with bounded thresholds and break duration.</summary>
    public CircuitBreakerOptions Normalize()
    {
        return new CircuitBreakerOptions
        {
            Enabled = Enabled,
            FailureThreshold = Clamp(FailureThreshold, 1, 100000),
            SuccessThreshold = Clamp(SuccessThreshold, 1, 100000),
            BreakDurationSeconds = Clamp(BreakDurationSeconds, 1, 86400),
            DegradedMode = string.IsNullOrWhiteSpace(DegradedMode) ? "Skip" : DegradedMode.Trim()
        };
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
            return min;
        if (value > max)
            return max;
        return value;
    }
}
