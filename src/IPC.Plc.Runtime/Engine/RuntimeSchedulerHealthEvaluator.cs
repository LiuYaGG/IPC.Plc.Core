/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Engine
* 项目描述 ：
* 类 名 称 ：RuntimeSchedulerHealth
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
using System.Collections.Generic;
using IPC.Runtime.Values;

namespace IPC.Runtime.Engine
{
    /// <summary>调度器的健康等级及原因。 Scheduler health classification and explanation.</summary>
    public sealed class RuntimeSchedulerHealth
    {
        /// <summary>创建健康状态为 Healthy 且无提示消息的结果。 Creates a Healthy result with an empty message.</summary>
        public RuntimeSchedulerHealth()
        {
            Status = RuntimeSchedulerHealthEvaluator.Healthy;
            Message = string.Empty;
        }

        /// <summary>指定健康状态和原因，状态为空时使用 Healthy。 Sets the status and reason, defaulting a blank status to Healthy.</summary>
        /// <param name="status">要评估或记录的调度器状态。 Scheduler status to evaluate or record.</param>
        /// <param name="message">状态或故障的说明。 Status or failure message.</param>
        public RuntimeSchedulerHealth(string status, string message)
        {
            Status = string.IsNullOrWhiteSpace(status) ? RuntimeSchedulerHealthEvaluator.Healthy : status;
            Message = message ?? string.Empty;
        }

        /// <summary>调度器健康等级。 Scheduler health level.</summary>
        public string Status { get; set; }
        /// <summary>健康等级的判定依据。 Reason for the health classification.</summary>
        public string Message { get; set; }
    }

    /// <summary>按队列压力、可用线程和超时记录评估调度器。 Evaluates scheduler health from queue pressure, available workers and timeouts.</summary>
    public static class RuntimeSchedulerHealthEvaluator
    {
        /// <summary>调度器可正常接受轮询任务。 The scheduler can accept polling work normally.</summary>
        public const string Healthy = "Healthy";
        /// <summary>调度器出现资源压力或近期超时。 The scheduler is under pressure or has recent timeouts.</summary>
        public const string Degraded = "Degraded";
        /// <summary>无法获取状态，或队列已满且无空闲线程。 Status is unavailable or the queue is full with no available workers.</summary>
        public const string Unhealthy = "Unhealthy";

        /// <summary>根据调度快照返回健康等级和判定原因。 Returns the health level and its reasons for a scheduler snapshot.</summary>
        /// <param name="status">要评估或记录的调度器状态。 Scheduler status to evaluate or record.</param>
        public static RuntimeSchedulerHealth Evaluate(RuntimeSchedulerStatus status)
        {
            if (status == null)
                return new RuntimeSchedulerHealth(Unhealthy, "Scheduler status is unavailable.");

            RuntimePollingQueueStatus queue = status.Queue ?? new RuntimePollingQueueStatus();
            RuntimeTimeoutStats timeout = status.Timeout ?? new RuntimeTimeoutStats();

            if (IsQueueFull(queue) && queue.AvailableWorkers <= 0)
                return new RuntimeSchedulerHealth(Unhealthy, "Scheduler queue is full and no polling workers are available.");

            List<string> reasons = new List<string>();
            if (queue.BackpressureActive)
                reasons.Add("polling queue backpressure is active (" + queue.PendingCount + "/" + queue.QueueLimit + ")");
            if (IsQueueNearLimit(queue))
                reasons.Add("polling queue is near capacity (" + queue.PendingCount + "/" + queue.QueueLimit + ")");
            if (queue.PendingCount > 0 && queue.AvailableWorkers <= 0)
                reasons.Add("all polling workers are busy with " + queue.PendingCount + " task(s) pending");
            int timeoutWindowSeconds = timeout.TimeoutWindowSeconds <= 0 ? 300 : timeout.TimeoutWindowSeconds;
            string timeoutWindowText = FormatWindow(timeoutWindowSeconds);
            if (timeout.RecentPollTimeoutCount > 0)
                reasons.Add(timeout.RecentPollTimeoutCount + " poll timeout(s) occurred in the last " + timeoutWindowText);
            if (timeout.RecentReadTimeoutCount > 0)
                reasons.Add(timeout.RecentReadTimeoutCount + " tag read timeout(s) occurred in the last " + timeoutWindowText);

            if (reasons.Count > 0)
                return new RuntimeSchedulerHealth(Degraded, string.Join("; ", reasons.ToArray()) + ".");

            return new RuntimeSchedulerHealth(Healthy, "Scheduler is accepting polling work.");
        }

        private static bool IsQueueFull(RuntimePollingQueueStatus queue)
        {
            return queue != null &&
                   queue.QueueLimit > 0 &&
                   queue.PendingCount >= queue.QueueLimit;
        }

        private static bool IsQueueNearLimit(RuntimePollingQueueStatus queue)
        {
            if (queue == null || queue.QueueLimit <= 0 || queue.PendingCount <= 0)
                return false;

            if (queue.HighWatermark > 0)
                return queue.PendingCount >= queue.HighWatermark;

            double utilization = queue.PendingCount * 100D / queue.QueueLimit;
            return utilization >= 80D;
        }

        private static string FormatWindow(int seconds)
        {
            if (seconds > 0 && seconds % 60 == 0)
                return (seconds / 60) + " minute(s)";
            return seconds + " second(s)";
        }
    }
}
