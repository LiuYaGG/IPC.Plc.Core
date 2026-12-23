/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Resilience
* 项目描述 ：
* 类 名 称 ：CircuitBreaker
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

/// <summary>按连续失败和成功次数控制请求放行和恢复。 Gates requests and recovery using consecutive failures and successes.</summary>
public sealed class CircuitBreaker
{
    private readonly object _syncRoot = new object();
    private readonly string _name;
    private readonly CircuitBreakerOptions _options;
    private string _state;
    private int _consecutiveFailures;
    private int _consecutiveSuccesses;
    private long _totalFailures;
    private long _totalSuccesses;
    private long _totalTrips;
    private long _totalRejected;
    private DateTime _openedUtc;
    private DateTime _nextRetryUtc;
    private DateTime _lastFailureUtc;
    private string _lastFailureMessage;

    /// <summary>使用名称和保护参数创建熔断器。 Creates a named circuit breaker with the specified protection settings.</summary>
    /// <param name="name">熔断器名称。 Circuit breaker name.</param>
    /// <param name="options">熔断与恢复阈值。 Trip and recovery thresholds.</param>
    public CircuitBreaker(string name, CircuitBreakerOptions options)
    {
        _name = string.IsNullOrWhiteSpace(name) ? "CircuitBreaker" : name.Trim();
        _options = (options ?? new CircuitBreakerOptions()).Normalize();
        _state = "Closed";
        _lastFailureMessage = string.Empty;
    }

    /// <summary>使用当前时间检查是否允许请求，等待期满后进入半开状态。 Checks admission at the current time and enters half-open state when the delay expires.</summary>
    public bool CanExecute()
    {
        return CanExecute(DateTime.UtcNow);
    }

    /// <summary>按指定 UTC 时间判断能否执行并在到期后切换至半开。 Checks admission at the specified UTC time and switches to half-open when due.</summary>
    /// <param name="nowUtc">判断请求是否允许时使用的 UTC 时间。 Current UTC time for the admission check.</param>
    public bool CanExecute(DateTime nowUtc)
    {
        if (!_options.Enabled)
            return true;

        lock (_syncRoot)
        {
            if (_state == "Open")
            {
                if (nowUtc >= _nextRetryUtc)
                {
                    _state = "HalfOpen";
                    _consecutiveSuccesses = 0;
                    return true;
                }

                _totalRejected++;
                return false;
            }

            return true;
        }
    }

    /// <summary>记录成功，半开时连续成功达到阈值则恢复正常。 Records a success and closes a half-open circuit after the required successes.</summary>
    public void RecordSuccess()
    {
        if (!_options.Enabled)
            return;

        lock (_syncRoot)
        {
            _totalSuccesses++;
            _consecutiveFailures = 0;
            _consecutiveSuccesses++;

            if (_state == "HalfOpen" && _consecutiveSuccesses >= _options.SuccessThreshold)
            {
                _state = "Closed";
                _consecutiveSuccesses = 0;
            }
        }
    }

    /// <summary>记录失败原因，半开失败或连续失败达到阈值时触发熔断。 Records a failure and trips on a half-open failure or when the failure threshold is reached.</summary>
    /// <param name="message">状态或故障的说明。 Status or failure message.</param>
    public void RecordFailure(string message)
    {
        if (!_options.Enabled)
            return;

        lock (_syncRoot)
        {
            _totalFailures++;
            _consecutiveFailures++;
            _consecutiveSuccesses = 0;
            _lastFailureUtc = DateTime.UtcNow;
            _lastFailureMessage = message ?? string.Empty;

            if (_state == "HalfOpen" || _consecutiveFailures >= _options.FailureThreshold)
                TripNoLock();
        }
    }

    /// <summary>恢复闭合状态并清除连续计数，保留累计计数。 Closes the circuit and resets consecutive counters while retaining totals.</summary>
    public void Reset()
    {
        lock (_syncRoot)
        {
            _state = "Closed";
            _consecutiveFailures = 0;
            _consecutiveSuccesses = 0;
            _openedUtc = DateTime.MinValue;
            _nextRetryUtc = DateTime.MinValue;
            _lastFailureUtc = DateTime.MinValue;
            _lastFailureMessage = string.Empty;
        }
    }

    /// <summary>返回当前状态、计数和最近故障的快照。 Returns current state, counters and the latest failure details.</summary>
    public CircuitBreakerStatus Snapshot()
    {
        lock (_syncRoot)
        {
            return new CircuitBreakerStatus
            {
                Name = _name,
                Enabled = _options.Enabled,
                State = _state,
                IsOpen = _state == "Open",
                IsHalfOpen = _state == "HalfOpen",
                ConsecutiveFailures = _consecutiveFailures,
                ConsecutiveSuccesses = _consecutiveSuccesses,
                TotalFailures = _totalFailures,
                TotalSuccesses = _totalSuccesses,
                TotalTrips = _totalTrips,
                TotalRejected = _totalRejected,
                OpenedTime = ToLocal(_openedUtc),
                NextRetryTime = ToLocal(_nextRetryUtc),
                LastFailureTime = ToLocal(_lastFailureUtc),
                LastFailureMessage = _lastFailureMessage,
                DegradedMode = _options.DegradedMode
            };
        }
    }

    private void TripNoLock()
    {
        _state = "Open";
        _openedUtc = DateTime.UtcNow;
        _nextRetryUtc = _openedUtc.AddSeconds(_options.BreakDurationSeconds);
        _totalTrips++;
    }

    private static DateTime ToLocal(DateTime value)
    {
        if (value == DateTime.MinValue)
            return DateTime.MinValue;
        return value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
    }
}
