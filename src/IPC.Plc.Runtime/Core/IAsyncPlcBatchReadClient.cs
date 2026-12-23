using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core
{
    /// <summary>允许驱动在一次异步调用中读取多个标签。 Lets a driver read multiple tags in one asynchronous call.</summary>
    public interface IAsyncPlcBatchReadClient
    {
        /// <summary>异步批读，每个标签单独报告结果。 Reads tags asynchronously in a batch and reports the outcome of each tag.</summary>
        /// <param name="requests">按调用顺序排列的读取请求。 Read requests in caller order.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>与请求一一对应的结果列表，按原顺序排列。 One result per request in the original order.</returns>
        ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken);
    }
}
