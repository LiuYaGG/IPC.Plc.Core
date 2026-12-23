using System;

namespace IPC.Plc.Communication.Core
{
    /// <summary>表示一次监视项值更新或失败通知。 Represents a value update or failure notification for a monitored item.</summary>
    public sealed class PlcSubscriptionUpdate
    {
        private PlcSubscriptionUpdate(PlcSubscriptionRequest request)
        {
            Request = request ?? throw new ArgumentNullException(nameof(request));
            Key = request.Key ?? string.Empty;
            ErrorMessage = string.Empty;
            FailureScope = PlcReadFailureScope.None;
            TimestampUtc = DateTime.UtcNow;
        }

        /// <summary>用于关联原始监视项的订阅键。 Subscription key identifying the original monitored item.</summary>
        public string Key { get; private set; }
        /// <summary>产生本次更新的监视项请求。 Monitored item request that produced this update.</summary>
        public PlcSubscriptionRequest Request { get; private set; }
        /// <summary>成功通知中的解码结果，失败时为空。 Decoded result on success, or null on failure.</summary>
        public PlcReadResult? Result { get; private set; }
        /// <summary>订阅更新失败的原因，成功时为空。 Reason for an update failure, empty on success.</summary>
        public string ErrorMessage { get; private set; }
        /// <summary>本次更新失败的影响范围。 Scope of the update failure.</summary>
        public PlcReadFailureScope FailureScope { get; private set; }
        /// <summary>本地创建通知时的 UTC 时间。 UTC time when the notification was created locally.</summary>
        public DateTime TimestampUtc { get; private set; }

        /// <summary>数据源报告的 UTC 时间，未提供时为空。 UTC time reported by the source, or null if unavailable.</summary>
        public DateTime? SourceTimestampUtc { get; private set; }

        /// <summary>存在结果且没有错误信息时为真。 True when a result is present without an error message.</summary>
        public bool Success
        {
            get { return Result != null && string.IsNullOrEmpty(ErrorMessage); }
        }

        /// <summary>创建成功通知，并沿用读取结果的源时间戳。 Creates a successful update carrying the source timestamp from the read result.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="result">驱动返回的解码结果。 Decoded result from the driver.</param>
        public static PlcSubscriptionUpdate FromSuccess(PlcSubscriptionRequest request, PlcReadResult result)
        {
            return new PlcSubscriptionUpdate(request)
            {
                SourceTimestampUtc = result?.SourceTimestampUtc,
                Result = result ?? throw new ArgumentNullException(nameof(result)),
                FailureScope = PlcReadFailureScope.None
            };
        }

        /// <summary>创建不带源时间戳的失败通知。 Creates a failure notification without a source timestamp.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="errorMessage">失败原因。 Reason for failure.</param>
        /// <param name="failureScope">故障影响的最小范围。 Smallest scope affected by the failure.</param>
        public static PlcSubscriptionUpdate FromFailure(PlcSubscriptionRequest request, string errorMessage, PlcReadFailureScope failureScope)
        {
            return FromFailure(request, errorMessage, failureScope, null);
        }

        /// <summary>按故障范围和可选的源时间戳创建失败通知。 Creates a failure notification with a scope and optional source timestamp.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="errorMessage">失败原因。 Reason for failure.</param>
        /// <param name="failureScope">故障影响的最小范围。 Smallest scope affected by the failure.</param>
        /// <param name="sourceTimestampUtc">数据源提供的可选 UTC 时间戳。 Optional UTC timestamp from the data source.</param>
        public static PlcSubscriptionUpdate FromFailure(PlcSubscriptionRequest request, string errorMessage, PlcReadFailureScope failureScope, DateTime? sourceTimestampUtc)
        {
            return new PlcSubscriptionUpdate(request)
            {
                SourceTimestampUtc = sourceTimestampUtc,
                ErrorMessage = errorMessage ?? string.Empty,
                FailureScope = failureScope == PlcReadFailureScope.None ? PlcReadFailureScope.Tag : failureScope
            };
        }
    }
}
