using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core
{
    /// <summary>提供由设备或服务器推送更新的订阅接口。 Supports subscriptions that deliver updates from a device or server.</summary>
    public interface IAsyncPlcSubscriptionClient
    {
        /// <summary>订阅指定标签，通过回调逐项接收数据或错误。 Subscribes to the requested tags and delivers individual values or errors to the callback.</summary>
        /// <param name="requests">要监视的标签及其对应键。 Tags to monitor and their corresponding keys.</param>
        /// <param name="options">发布间隔、采样间隔和通知队列设置。 Publishing, sampling and queue settings.</param>
        /// <param name="onUpdate">接收单个监视项更新的异步回调。 Asynchronous callback for each monitored item update.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>由调用方在结束监视时释放的订阅句柄。 Subscription handle to dispose when monitoring ends.</returns>
        ValueTask<IPlcSubscription> SubscribeAsync(
            IList<PlcSubscriptionRequest> requests,
            PlcSubscriptionOptions options,
            Func<PlcSubscriptionUpdate, ValueTask> onUpdate,
            CancellationToken cancellationToken);
    }
}
