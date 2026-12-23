namespace IPC.Plc.Communication.Core
{
    /// <summary>驱动首选的数据采集方式。 Preferred data acquisition mode for a driver.</summary>
    public enum PlcPreferredReadMode
    {
        /// <summary>逐个请求读取标签。 Reads one tag per request.</summary>
        Single = 0,
        /// <summary>合并多个标签进行批读。 Reads several tags in a batch.</summary>
        Batch = 1,
        /// <summary>通过订阅接收数据更新。 Receives data updates by subscription.</summary>
        Subscription = 2
    }
}
