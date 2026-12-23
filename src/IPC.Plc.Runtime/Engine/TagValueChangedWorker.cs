using System;
using System.Collections.Generic;
using System.Threading;
using IPC.Runtime.Values;

namespace IPC.Runtime.Engine
{
    /// <summary>在后台按队列顺序分发标签快照。 Dispatches queued tag snapshots in order on a background thread.</summary>
    public sealed class TagValueChangedWorker : IDisposable
    {
        private readonly object _syncRoot = new object();
        private readonly OverflowQueue<TagValueSnapshot> _queue;
        private readonly string _threadName;
        private readonly int _queueLimit;
        private readonly Action<TagValueSnapshot> _handler;
        private readonly Action<Exception>? _errorHandler;
        private Thread? _thread;
        private bool _stopping;
        private int _activeDispatches;
        private long _droppedCount = 0;
        private int _maxObservedPendingCount;
        private bool _disposed;

        /// <summary>初始化通知线程名称、内存队列上限和处理回调。 Sets the worker name, memory queue limit and dispatch callbacks.</summary>
        /// <param name="threadName">通知线程的名称。 Name of the dispatch thread.</param>
        /// <param name="queueLimit">内存队列的容量。 In-memory queue capacity.</param>
        /// <param name="handler">收到快照时的处理回调。 Callback for each snapshot.</param>
        /// <param name="errorHandler">可选的异常处理回调。 Optional exception callback.</param>
        public TagValueChangedWorker(string threadName, int queueLimit, Action<TagValueSnapshot> handler, Action<Exception>? errorHandler = null)
        {
            _threadName = string.IsNullOrWhiteSpace(threadName) ? "IPC Tag Value Worker" : threadName.Trim();
            _queueLimit = Math.Max(1, queueLimit);
            _queue = new OverflowQueue<TagValueSnapshot>(_queueLimit);
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
            _errorHandler = errorHandler;
        }

        /// <summary>尚未分发的通知数。 Number of notifications awaiting dispatch.</summary>
        public int PendingCount
        {
            get
            {
                lock (_syncRoot)
                    return _queue.Count;
            }
        }

        /// <summary>已丢弃的通知总数。 Total discarded notifications.</summary>
        public long DroppedCount
        {
            get
            {
                lock (_syncRoot)
                    return _droppedCount;
            }
        }

        /// <summary>观测到的最大通知积压数。 Highest observed notification backlog.</summary>
        public int MaxObservedPendingCount
        {
            get
            {
                lock (_syncRoot)
                    return _maxObservedPendingCount;
            }
        }

        /// <summary>启动后台通知分发线程。 Starts the background dispatch thread.</summary>
        public void Start()
        {
            lock (_syncRoot)
            {
                if (_thread != null && _thread.IsAlive)
                    return;

                _stopping = false;
                _thread = new Thread(ProcessQueue);
                _thread.IsBackground = true;
                _thread.Name = _threadName;
                _thread.Start();
            }
        }

        /// <summary>将快照副本加入通知队列。 Queues a snapshot copy for dispatch.</summary>
        /// <param name="snapshot">与本次操作相关的标签快照。 Tag snapshot for the operation.</param>
        public void Enqueue(TagValueSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            TagValueSnapshot clone = snapshot.Clone();
            lock (_syncRoot)
            {
                if (_stopping)
                    return;

                _queue.Enqueue(clone);
                if (_queue.Count > _maxObservedPendingCount)
                    _maxObservedPendingCount = _queue.Count;
                Monitor.Pulse(_syncRoot);
            }
        }

        /// <summary>等待队列清空且回调结束，超时时返回假。 Waits for queued work and active callbacks to finish, returning false on timeout.</summary>
        /// <param name="timeout">最长等待时间。 Maximum wait time.</param>
        public bool Drain(TimeSpan timeout)
        {
            DateTime deadlineUtc = DateTime.UtcNow.Add(timeout);
            lock (_syncRoot)
            {
                while (_queue.Count > 0 || _activeDispatches > 0)
                {
                    TimeSpan remaining = deadlineUtc - DateTime.UtcNow;
                    if (remaining <= TimeSpan.Zero)
                        return false;

                    Monitor.Wait(_syncRoot, remaining);
                }

                return true;
            }
        }

        /// <summary>请求分发线程停止并在指定时限内等待退出。 Requests shutdown and waits up to the supplied timeout for the worker to exit.</summary>
        /// <param name="timeout">最长等待时间。 Maximum wait time.</param>
        public void Stop(TimeSpan timeout)
        {
            Thread? thread;
            lock (_syncRoot)
            {
                _stopping = true;
                _queue.Clear();
                Monitor.PulseAll(_syncRoot);
                thread = _thread;
            }

            if (thread != null && thread.IsAlive)
                thread.Join(timeout);

            lock (_syncRoot)
            {
                if (ReferenceEquals(_thread, thread) && (thread == null || !thread.IsAlive))
                {
                    _thread = null;
                    _activeDispatches = 0;
                }
            }
        }

        /// <summary>停止分发并释放工作线程资源。 Stops dispatch and releases worker resources.</summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Stop(TimeSpan.FromSeconds(2));
        }

        private void ProcessQueue()
        {
            while (true)
            {
                TagValueSnapshot? snapshot;
                lock (_syncRoot)
                {
                    while (!_stopping && _queue.Count == 0)
                        Monitor.Wait(_syncRoot);

                    if (_stopping)
                        return;

                    snapshot = _queue.Dequeue();
                    _activeDispatches++;
                }

                try
                {
                    _handler(snapshot);
                }
                catch (Exception ex)
                {
                    _errorHandler?.Invoke(ex);
                }
                finally
                {
                    lock (_syncRoot)
                    {
                        _activeDispatches--;
                        if (_queue.Count == 0 && _activeDispatches == 0)
                            Monitor.PulseAll(_syncRoot);
                    }
                }
            }
        }
    }
}
