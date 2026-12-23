using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace IPC.Plc.Communication.Core
{
    /// <summary>在固定数量的后台线程上执行同步 PLC 通信，队列满时拒绝新请求。 Runs synchronous PLC I/O on a fixed set of background threads and rejects new work when the queue is full.</summary>
    public sealed class BoundedSynchronousIoExecutor : IDisposable
    {
        private readonly object _syncRoot = new object();
        private readonly LinkedList<WorkItem> _queue = new LinkedList<WorkItem>();
        private readonly List<Thread> _workers;
        private readonly int _capacity;
        private bool _disposed;

        /// <summary>创建指定线程数和排队容量的执行器。 Creates an executor with the specified worker count and queue capacity.</summary>
        /// <param name="workerCount">正整数，指定后台工作线程数。 Positive number of background worker threads.</param>
        /// <param name="capacity">等待队列的最大长度，必须大于零。 Maximum number of waiting operations, greater than zero.</param>
        public BoundedSynchronousIoExecutor(int workerCount, int capacity)
            : this(workerCount, capacity, "PLC synchronous I/O", false) { }

        /// <summary>创建具名工作线程，可为 Windows COM 调用启用单线程单元。 Creates named workers with optional single-threaded apartments for Windows COM calls.</summary>
        /// <param name="workerCount">正整数，指定后台工作线程数。 Positive number of background worker threads.</param>
        /// <param name="capacity">等待队列的最大长度，必须大于零。 Maximum number of waiting operations, greater than zero.</param>
        /// <param name="workerName">工作线程名称前缀。 Prefix for worker thread names.</param>
        /// <param name="singleThreadedApartment">是否在 Windows 上为工作线程启用 STA。 Whether to use STA worker threads on Windows.</param>
        public BoundedSynchronousIoExecutor(int workerCount, int capacity, string workerName, bool singleThreadedApartment)
        {
            if (workerCount <= 0) throw new ArgumentOutOfRangeException(nameof(workerCount));
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity;
            _workers = new List<Thread>(workerCount);
            for (int index = 0; index < workerCount; index++)
            {
                var worker = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = (string.IsNullOrWhiteSpace(workerName) ? "PLC synchronous I/O" : workerName) + " " + (index + 1)
                };
                if (singleThreadedApartment && OperatingSystem.IsWindows()) worker.SetApartmentState(ApartmentState.STA);
                _workers.Add(worker);
                worker.Start();
            }
        }

        /// <summary>可同时排队等待的最大操作数，不含正在执行的操作。 Maximum number of waiting operations, excluding work in progress.</summary>
        public int Capacity => _capacity;
        /// <summary>当前等待工作线程的操作数。 Number of operations currently waiting for a worker.</summary>
        public int PendingCount { get { lock (_syncRoot) return _queue.Count; } }

        /// <summary>将同步操作排队，取消只能移除尚未开始的任务。 Queues a synchronous operation. Cancellation can remove work only before it starts.</summary>
        /// <param name="operation">要在工作线程执行的同步操作。 Synchronous operation to run on a worker thread.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>表示同步操作结束的任务。 A task that completes when the operation finishes.</returns>
        /// <exception cref="PlcCommunicationException">等待队列已满。 The waiting queue is full.</exception>
        public ValueTask InvokeAsync(Action operation, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(operation);
            var item = new ActionWorkItem(operation, cancellationToken);
            Enqueue(item);
            return new ValueTask(item.Task);
        }

        /// <summary>将有返回值的同步操作排队，执行期间取消仍会等待实际操作结束。 Queues a function and waits for it to finish even if cancellation occurs after it starts.</summary>
        /// <typeparam name="T">同步函数返回的结果类型。 Result type returned by the synchronous function.</typeparam>
        /// <param name="operation">要在工作线程执行的同步操作。 Synchronous operation to run on a worker thread.</param>
        /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
        /// <returns>同步函数执行完成后返回的值。 The result produced by the synchronous function.</returns>
        /// <exception cref="PlcCommunicationException">等待队列已满。 The waiting queue is full.</exception>
        public ValueTask<T> InvokeAsync<T>(Func<T> operation, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(operation);
            var item = new FuncWorkItem<T>(operation, cancellationToken);
            Enqueue(item);
            return new ValueTask<T>(item.ResultTask);
        }

        private void Enqueue(WorkItem item)
        {
            item.Token.ThrowIfCancellationRequested();
            lock (_syncRoot)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_queue.Count >= _capacity)
                    throw new PlcCommunicationException("The bounded synchronous PLC I/O queue is full (capacity " + Capacity + ").");
                item.Node = _queue.AddLast(item);
                Monitor.Pulse(_syncRoot);
            }
            if (!item.Token.CanBeCanceled) return;
            CancellationTokenRegistration registration = item.Token.UnsafeRegister(state => CancelQueued((WorkItem)state!), item);
            bool keep;
            lock (_syncRoot)
            {
                keep = item.Node != null;
                if (keep) item.Registration = registration;
            }
            if (!keep) registration.Unregister();
        }

        private void CancelQueued(WorkItem item)
        {
            bool removed = false;
            lock (_syncRoot)
            {
                if (item.Node != null)
                {
                    _queue.Remove(item.Node);
                    item.Node = null;
                    removed = true;
                }
            }
            if (removed)
            {
                item.Cancel();
                item.Registration.Unregister();
            }
        }

        private void WorkerLoop()
        {
            while (true)
            {
                WorkItem item;
                lock (_syncRoot)
                {
                    while (_queue.First == null && !_disposed) Monitor.Wait(_syncRoot);
                    if (_queue.First == null) return;
                    item = _queue.First.Value;
                    _queue.RemoveFirst();
                    item.Node = null;
                }
                item.Registration.Unregister();
                // Cancellation can remove waiting work immediately, but may not complete
                // an active synchronous operation early and release its physical lease.
                item.Execute();
            }
        }

        /// <summary>停止接收请求并拒绝待执行任务，已开始的操作继续运行。 Stops accepting work and rejects queued tasks. Running operations continue.</summary>
        public void Dispose()
        {
            List<WorkItem> abandoned;
            lock (_syncRoot)
            {
                if (_disposed) return;
                _disposed = true;
                abandoned = new List<WorkItem>(_queue);
                _queue.Clear();
                foreach (WorkItem item in abandoned) item.Node = null;
                Monitor.PulseAll(_syncRoot);
            }
            foreach (WorkItem item in abandoned)
            {
                item.Registration.Unregister();
                item.Reject(new ObjectDisposedException(nameof(BoundedSynchronousIoExecutor)));
            }
        }

        private abstract class WorkItem(CancellationToken token)
        {
            public CancellationToken Token { get; } = token;
            public LinkedListNode<WorkItem>? Node;
            public CancellationTokenRegistration Registration;
            public abstract Task Task { get; }
            public abstract void Execute();
            public abstract void Cancel();
            public abstract void Reject(Exception exception);
        }

        private sealed class ActionWorkItem(Action operation, CancellationToken token) : WorkItem(token)
        {
            private readonly TaskCompletionSource _completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            public override Task Task => _completion.Task;
            public override void Cancel() => _completion.TrySetCanceled(Token);
            public override void Reject(Exception exception) => _completion.TrySetException(exception);
            public override void Execute()
            {
                if (Token.IsCancellationRequested) { Cancel(); return; }
                try { operation(); _completion.TrySetResult(); }
                catch (Exception ex) { _completion.TrySetException(ex); }
            }
        }

        private sealed class FuncWorkItem<T>(Func<T> operation, CancellationToken token) : WorkItem(token)
        {
            private readonly TaskCompletionSource<T> _completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            public Task<T> ResultTask => _completion.Task;
            public override Task Task => _completion.Task;
            public override void Cancel() => _completion.TrySetCanceled(Token);
            public override void Reject(Exception exception) => _completion.TrySetException(exception);
            public override void Execute()
            {
                if (Token.IsCancellationRequested) { Cancel(); return; }
                try { _completion.TrySetResult(operation()); }
                catch (Exception ex) { _completion.TrySetException(ex); }
            }
        }
    }
}
