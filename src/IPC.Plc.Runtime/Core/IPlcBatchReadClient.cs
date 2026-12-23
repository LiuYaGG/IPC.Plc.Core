using System.Collections.Generic;

namespace IPC.Plc.Communication.Core
{
    /// <summary>提供同步多标签读取。 Provides synchronous reads of multiple tags.</summary>
    public interface IPlcBatchReadClient
    {
        /// <summary>按请求顺序返回每个标签的读取结果。 Reads tags in a batch and returns each result in request order.</summary>
        /// <param name="requests">按调用顺序排列的读取请求。 Read requests in caller order.</param>
        /// <returns>与请求一一对应的结果列表，按原顺序排列。 One result per request in the original order.</returns>
        IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests);
    }
}
