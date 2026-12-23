using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core
{
    /// <summary>统一调用同步和异步客户端，同步通信由有界工作队列执行。 Invokes synchronous and asynchronous clients through a common API, using bounded worker queues for blocking I/O.</summary>
    public static class PlcClientInvoker
    {
        private static readonly BoundedSynchronousIoExecutor SynchronousExecutor =
            CreateExecutor(
                Math.Clamp(Environment.ProcessorCount, 4, 16),
                1024);
        private static readonly BoundedSynchronousIoExecutor RecoveryExecutor =
            CreateExecutor(4, 256, "PLC recovery I/O");
        private static readonly AsyncLocal<bool> RecoveryIo = new AsyncLocal<bool>();

        // Long-lived workers must not inherit the first caller's write scopes.
        private static BoundedSynchronousIoExecutor CreateExecutor(int workers, int capacity, string name = "PLC synchronous I/O")
        {
            if (ExecutionContext.IsFlowSuppressed())
                return new BoundedSynchronousIoExecutor(workers, capacity, name, false);
            using (ExecutionContext.SuppressFlow())
                return new BoundedSynchronousIoExecutor(workers, capacity, name, false);
        }

        internal static IDisposable BeginRecoveryProbe() => new RecoveryScope();

        private sealed class RecoveryScope : IDisposable
        {
            private readonly bool _previous = RecoveryIo.Value;
            public RecoveryScope() => RecoveryIo.Value = true;
            public void Dispose() => RecoveryIo.Value = _previous;
        }

        /// <summary>将驱动能力声明与客户端实际实现的接口核对，返回有效能力。 Resolves effective capabilities by checking driver declarations against implemented interfaces.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        public static PlcClientCapabilities GetCapabilities(IPlcClient client)
        {
            ArgumentNullException.ThrowIfNull(client);

            PlcClientCapabilities capabilities = client is IPlcClientCapabilityProvider provider
                ? PlcClientCapabilityCatalog.Normalize(provider.GetCapabilities(), client.Protocol)
                : PlcClientCapabilityCatalog.ForProtocol(client.Protocol);

            bool supportsAsync = client is IAsyncPlcClient;
            bool supportsBatch = client is IPlcBatchReadClient || client is IAsyncPlcBatchReadClient;
            bool supportsSubscription = client is IAsyncPlcSubscriptionClient;
            bool declaredSubscription = capabilities.SupportsSubscription;

            capabilities.SupportsNativeAsync = supportsAsync && capabilities.AsyncKind == PlcClientAsyncKind.NativeIo;
            if (!supportsAsync && capabilities.AsyncKind == PlcClientAsyncKind.NativeIo)
                capabilities.AsyncKind = PlcClientAsyncKind.DedicatedThread;

            capabilities.SupportsBatchRead = supportsBatch;
            capabilities.SupportsSubscription = supportsSubscription;
            if (!supportsBatch)
                capabilities.MaxBatchItems = 0;
            else if (capabilities.MaxBatchItems <= 0)
                capabilities.MaxBatchItems = 128;
            if (!supportsSubscription)
                capabilities.MaxSubscriptionItems = 0;
            else if (capabilities.MaxSubscriptionItems <= 0)
                capabilities.MaxSubscriptionItems = 1000;

            if (supportsSubscription && !declaredSubscription)
                capabilities.PreferredReadMode = PlcPreferredReadMode.Subscription;

            if (capabilities.PreferredReadMode == PlcPreferredReadMode.Subscription && !supportsSubscription)
                capabilities.PreferredReadMode = supportsBatch ? PlcPreferredReadMode.Batch : PlcPreferredReadMode.Single;
            if (capabilities.PreferredReadMode == PlcPreferredReadMode.Batch && !supportsBatch)
                capabilities.PreferredReadMode = PlcPreferredReadMode.Single;

            return capabilities;
        }

        /// <summary>检查客户端是否实现异步连接和单项读写接口。 Checks whether the client implements asynchronous connection and single-item I/O.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        public static bool SupportsAsyncClient(IPlcClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client is IAsyncPlcClient;
        }

        /// <summary>检查客户端是否实现异步批读接口。 Checks whether the client implements asynchronous batch reads.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        public static bool SupportsAsyncBatchRead(IPlcClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client is IAsyncPlcBatchReadClient;
        }

        /// <summary>检查客户端是否实现同步或异步批读接口。 Checks whether the client implements synchronous or asynchronous batch reads.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        public static bool SupportsBatchRead(IPlcClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client is IPlcBatchReadClient || client is IAsyncPlcBatchReadClient;
        }

        /// <summary>检查客户端是否实现异步订阅接口。 Checks whether the client implements asynchronous subscriptions.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        public static bool SupportsSubscription(IPlcClient client)
        {
            ArgumentNullException.ThrowIfNull(client);
            return client is IAsyncPlcSubscriptionClient;
        }

        /// <summary>异步连接设备，仅支持同步调用时使用工作队列。 Opens the connection asynchronously and queues the call for synchronous clients.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        public static ValueTask ConnectAsync(IPlcClient client, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            cancellationToken.ThrowIfCancellationRequested();

            if (client is IAsyncPlcClient asyncClient)
                return asyncClient.ConnectAsync(cancellationToken);

            return InvokeSynchronousAsync(client.Connect, cancellationToken);
        }

        /// <summary>异步断开连接，仅支持同步调用时使用工作队列。 Closes the connection asynchronously and queues the call for synchronous clients.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        public static ValueTask DisconnectAsync(IPlcClient client, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            cancellationToken.ThrowIfCancellationRequested();

            if (client is IAsyncPlcClient asyncClient)
                return asyncClient.DisconnectAsync(cancellationToken);

            return InvokeSynchronousAsync(client.Disconnect, cancellationToken);
        }

        /// <summary>优先使用驱动异步接口读取标签，必要时排队执行同步读取。 Reads a tag through the asynchronous driver API when available, otherwise queues a synchronous read.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>解码值及驱动返回的类型和质量信息。 Decoded value with type and quality metadata from the driver.</returns>
        public static ValueTask<PlcReadResult> ReadAsync(
            IPlcClient client,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            cancellationToken.ThrowIfCancellationRequested();

            if (client is IAsyncPlcClient asyncClient)
                return asyncClient.ReadAsync(address, dataType, elementCount, elementOffset, cancellationToken);

            return InvokeSynchronousAsync(
                () => client.Read(address, dataType, elementCount, elementOffset),
                cancellationToken);
        }

        /// <summary>调用异步写入接口或排队执行同步写入，保留写入授权上下文。 Uses asynchronous writes when available or queues a synchronous write with its authorization context.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="valueText">驱动按指定类型解析的待写文本。 Text the driver parses as the requested type.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        public static ValueTask WriteAsync(
            IPlcClient client,
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            cancellationToken.ThrowIfCancellationRequested();

            if (client is IAsyncPlcClient asyncClient)
                return asyncClient.WriteAsync(address, dataType, valueText, elementOffset, cancellationToken);

            return InvokeSynchronousWriteAsync(
                () => client.Write(address, dataType, valueText, elementOffset),
                cancellationToken);
        }

        /// <summary>优先使用异步批读，其次使用同步批读，均不支持时抛出异常。 Prefers asynchronous batch reads, falls back to synchronous batching and throws if neither is available.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        /// <param name="requests">按调用顺序排列的读取请求。 Read requests in caller order.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>与请求一一对应的结果列表，按原顺序排列。 One result per request in the original order.</returns>
        /// <exception cref="NotSupportedException">客户端没有实现所需的通信接口。 The client does not implement the required interface.</exception>
        public static ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IPlcClient client,
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(requests);
            cancellationToken.ThrowIfCancellationRequested();

            if (client is IAsyncPlcBatchReadClient asyncBatchClient)
                return asyncBatchClient.ReadManyAsync(requests, cancellationToken);

            if (client is IPlcBatchReadClient batchClient)
                return InvokeSynchronousAsync(() => batchClient.ReadMany(requests), cancellationToken);

            throw new NotSupportedException($"PLC client '{client.Protocol}' does not support batch read.");
        }

        /// <summary>同步写入在排队和发送前可取消，收到确认后保留执行结果并释放通道。 Allows cancellation in the queue and before transmission. Once acknowledged, the write keeps its outcome and releases the channel.</summary>
        /// <param name="operation">要在工作线程执行的同步操作。 Synchronous operation to run on a worker thread.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        public static ValueTask InvokeSynchronousWriteAsync(Action operation, CancellationToken cancellationToken = default)
        {
            if (operation is null) throw new ArgumentNullException(nameof(operation));
            cancellationToken.ThrowIfCancellationRequested();
            var executor = RecoveryIo.Value ? RecoveryExecutor : SynchronousExecutor;
            return executor.InvokeAsync(PlcHaWrite.BindSynchronousWrite(operation, cancellationToken), cancellationToken);
        }

        /// <summary>排队执行同步操作，已开始的操作结束后再检查取消状态。 Queues a synchronous operation and rechecks cancellation once active work finishes.</summary>
        /// <param name="operation">要在工作线程执行的同步操作。 Synchronous operation to run on a worker thread.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        public static async ValueTask InvokeSynchronousAsync(
            Action operation,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(operation);
            cancellationToken.ThrowIfCancellationRequested();
            bool recovery = RecoveryIo.Value;
            Task operationTask = (recovery ? RecoveryExecutor : SynchronousExecutor).InvokeAsync(operation, cancellationToken).AsTask();
            // A synchronous driver cannot be interrupted safely. Keep the device
            // actor and physical-channel lease until its actual I/O has finished.
            await operationTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        /// <summary>排队执行同步函数，即使随后取消也保留已完成的逐项批读结果。 Queues a function and preserves completed per-item batch results even if cancellation follows.</summary>
        /// <typeparam name="T">同步函数返回的结果类型。 Result type returned by the synchronous function.</typeparam>
        /// <param name="operation">要在工作线程执行的同步操作。 Synchronous operation to run on a worker thread.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>操作完成后取得的结果。 Result of the completed operation.</returns>
        public static async ValueTask<T> InvokeSynchronousAsync<T>(
            Func<T> operation,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(operation);
            cancellationToken.ThrowIfCancellationRequested();
            bool recovery = RecoveryIo.Value;
            Task<T> operationTask = (recovery ? RecoveryExecutor : SynchronousExecutor).InvokeAsync(operation, cancellationToken).AsTask();
            T result = await operationTask.ConfigureAwait(false);
            // A completed batch owns per-item results, including any transport failure.
            // Throwing here would discard successful items merely because its deadline elapsed.
            if (result is not IList<PlcBatchReadResult>)
                cancellationToken.ThrowIfCancellationRequested();
            return result;
        }

        /// <summary>在支持订阅的客户端上创建订阅并指定更新回调。 Creates a subscription and sets its update callback on a subscription-capable client.</summary>
        /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
        /// <param name="requests">要监视的标签及其对应键。 Tags to monitor and their corresponding keys.</param>
        /// <param name="options">发布间隔、采样间隔和通知队列设置。 Publishing, sampling and queue settings.</param>
        /// <param name="onUpdate">接收单个监视项更新的异步回调。 Asynchronous callback for each monitored item update.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>由调用方在结束监视时释放的订阅句柄。 Subscription handle to dispose when monitoring ends.</returns>
        /// <exception cref="NotSupportedException">客户端没有实现所需的通信接口。 The client does not implement the required interface.</exception>
        public static ValueTask<IPlcSubscription> SubscribeAsync(
            IPlcClient client,
            IList<PlcSubscriptionRequest> requests,
            PlcSubscriptionOptions options,
            Func<PlcSubscriptionUpdate, ValueTask> onUpdate,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(requests);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(onUpdate);
            cancellationToken.ThrowIfCancellationRequested();

            if (client is IAsyncPlcSubscriptionClient subscriptionClient)
                return subscriptionClient.SubscribeAsync(requests, options, onUpdate, cancellationToken);

            throw new NotSupportedException($"PLC client '{client.Protocol}' does not support subscriptions.");
        }
    }
}
