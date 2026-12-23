using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core
{
    /// <summary>管理活动订阅及监视项，释放此对象即可结束订阅。 Manages a subscription and its monitored items. Dispose it to end the subscription.</summary>
    public interface IPlcSubscription : IDisposable
    {
        /// <summary>订阅当前是否处于活动状态。 Indicates whether the subscription is active.</summary>
        bool IsActive { get; }
        /// <summary>当前监视的标签键集合。 Keys of the tags currently monitored.</summary>
        IReadOnlyCollection<string> MonitoredKeys { get; }
        /// <summary>按新的请求列表和参数更新现有订阅。 Updates the existing subscription with the new list of requests and settings.</summary>
        /// <param name="requests">更新后应保留的全部监视项。 Complete set of items to monitor after the update.</param>
        /// <param name="options">新的发布、采样及队列设置。 Updated publishing, sampling and queue settings.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        ValueTask UpdateAsync(
            IList<PlcSubscriptionRequest> requests,
            PlcSubscriptionOptions options,
            CancellationToken cancellationToken);
    }
}
