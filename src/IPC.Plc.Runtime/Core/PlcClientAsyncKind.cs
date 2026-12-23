namespace IPC.Plc.Communication.Core
{
    /// <summary>客户端完成异步操作的方式。 Describes how a client completes asynchronous operations.</summary>
    public enum PlcClientAsyncKind
    {
        /// <summary>仅提供同步接口。 Exposes synchronous operations only.</summary>
        SyncOnly = 0,
        /// <summary>无需等待外部 I/O 即可同步完成异步调用。 Completes asynchronous calls inline without waiting for external I/O.</summary>
        SynchronousCompletion = 1,
        /// <summary>在专用线程上执行阻塞式通信。 Runs blocking communication on a dedicated thread.</summary>
        DedicatedThread = 2,
        /// <summary>使用原生异步 I/O。 Uses native asynchronous I/O.</summary>
        NativeIo = 3
    }
}
