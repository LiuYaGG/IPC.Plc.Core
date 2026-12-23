/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Engine
* 项目描述 ：
* 类 名 称 ：RuntimeErrorTimeline
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Engine
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using IPC.Runtime.Values;

namespace IPC.Runtime.Engine;

/// <summary>按时间保留有限数量的运行错误。 Keeps a bounded history of runtime errors by timestamp.</summary>
public sealed class RuntimeErrorTimeline
{
    private readonly object _syncRoot = new object();
    private readonly List<RuntimeErrorDetail> _events = new List<RuntimeErrorDetail>();
    private readonly int _capacity;

    /// <summary>创建具有指定保留容量的错误记录表。 Creates an error history with the specified retention capacity.</summary>
    /// <param name="capacity">可保留的错误记录数。 Number of error entries to retain.</param>
    public RuntimeErrorTimeline(int capacity)
    {
        _capacity = capacity <= 0 ? 100 : capacity;
    }

    /// <summary>保存错误副本，容量不足时保留时间最近的记录。 Stores a copy of the error and retains the newest entries when full.</summary>
    /// <param name="detail">要保存的错误信息。 Error entry to store.</param>
    public void Add(RuntimeErrorDetail detail)
    {
        if (detail == null || string.IsNullOrWhiteSpace(detail.Message))
            return;

        RuntimeErrorDetail copy = detail.Clone();
        if (copy.Timestamp == DateTime.MinValue)
            copy.Timestamp = DateTime.Now;

        lock (_syncRoot)
        {
            _events.Add(copy);
            TrimNoLock();
        }
    }

    /// <summary>按时间倒序返回错误副本，数量非正时返回全部保留记录。 Returns copies newest first. A nonpositive count requests the entire retained history.</summary>
    /// <param name="maxCount">最多返回的记录数。 Maximum number of records to return.</param>
    public IList<RuntimeErrorDetail> GetRecent(int maxCount)
    {
        int take = maxCount <= 0 ? _capacity : maxCount;
        lock (_syncRoot)
        {
            return _events
                .OrderByDescending(item => item.Timestamp)
                .Take(take)
                .Select(item => item.Clone())
                .ToList();
        }
    }

    /// <summary>清空已保存的运行错误。 Clears the stored runtime errors.</summary>
    public void Clear()
    {
        lock (_syncRoot)
            _events.Clear();
    }

    private void TrimNoLock()
    {
        if (_events.Count <= _capacity)
            return;

        List<RuntimeErrorDetail> keep = _events
            .OrderByDescending(item => item.Timestamp)
            .Take(_capacity)
            .ToList();

        _events.Clear();
        _events.AddRange(keep);
    }
}
