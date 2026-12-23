/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Engine
* 项目描述 ：
* 类 名 称 ：IRuntimeService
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
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IPC.Runtime.Api;
using IPC.Runtime.Configuration;
using IPC.Runtime.Values;

namespace IPC.Runtime.Engine
{
    
    
    
    
    
    
    
    
    
    
    /// <summary>管理采集生命周期、缓存查询、状态通知与标签写入。 Manages polling, cached queries, status notifications and tag writes.</summary>
    public interface IRuntimeService : IDisposable
    {
        /// <summary>标签值或质量等关键状态发生变化时触发。 Raised when the value, quality or another tracked tag state changes.</summary>
        event EventHandler<TagValueChangedEventArgs>? TagValueChanged;
        // Every committed sample, including samples whose value and quality did not change.
        /// <summary>发布采样快照时触发，即使数值未变化也可收到。 Raised on a published sample even when the value is unchanged.</summary>
        event EventHandler<TagValueChangedEventArgs>? TagValueSampled { add { } remove { } }
        // Diagnostics-only changes do not represent process value or quality transitions.
        /// <summary>标签诊断状态或恢复探测计划变化时触发。 Raised when tag diagnostics or the recovery probe schedule changes.</summary>
        event EventHandler<TagValueChangedEventArgs>? TagDiagnosticsChanged { add { } remove { } }

        /// <summary>采集服务是否正在运行。 Whether the acquisition service is running.</summary>
        bool IsRunning { get; }
        /// <summary>全局可同时轮询的设备数量上限。 Global limit on simultaneous device polls.</summary>
        int MaxConcurrentDevicePolls { get; }

        /// <summary>使用指定工程配置启动采集。 Starts polling with the supplied project configuration.</summary>
        /// <param name="config">要使用的工程配置。 Project configuration to use.</param>
        void Start(ProjectConfig config);
        /// <summary>停止采集并等待正在执行的工作结束。 Stops polling and waits for outstanding work to finish.</summary>
        void Stop();

        /// <summary>使用四段标识查找缓存，命中时输出快照并返回真。 Looks up a cached snapshot by its four IDs and returns true on a match.</summary>
        /// <param name="channelId">通道标识。 Channel ID.</param>
        /// <param name="deviceId">设备标识。 Device ID.</param>
        /// <param name="groupId">分组标识，直属标签传空字符串。 Group ID, empty for direct tags.</param>
        /// <param name="tagId">标签标识。 Tag ID.</param>
        /// <param name="snapshot">与本次操作相关的标签快照。 Tag snapshot for the operation.</param>
        bool TryGetSnapshotById(string channelId, string deviceId, string groupId, string tagId, out TagValueSnapshot? snapshot)
        {
            snapshot = null;
            return false;
        }
        /// <summary>获取当前缓存中的标签快照列表。 Returns the current cached tag snapshots.</summary>
        IList<TagValueSnapshot> GetSnapshots();
        /// <summary>为尚未收到新数据的标签恢复持久化快照，不覆盖已更新的状态。 Restores persisted snapshots for unsampled tags without replacing newer runtime state.</summary>
        /// <param name="snapshots">要恢复的持久化快照。 Persisted snapshots to restore.</param>
        void RestoreSnapshots(IList<TagValueSnapshot> snapshots);
        /// <summary>将虚拟标签的计算结果发布到快照缓存并通知订阅者。 Publishes a computed virtual value to the snapshot cache and notifies subscribers.</summary>
        /// <param name="snapshot">与本次操作相关的标签快照。 Tag snapshot for the operation.</param>
        void PublishVirtualSnapshot(TagValueSnapshot snapshot) { }
        /// <summary>获取设备连接、轮询、故障隔离及重连状态。 Returns device connection, polling, isolation and reconnection status.</summary>
        IList<DeviceRuntimeStatus> GetDeviceStatuses();
        /// <summary>获取调度队列、超时、延迟及健康状态的快照。 Returns a snapshot of queue, timeout, latency and scheduler health metrics.</summary>
        RuntimeSchedulerStatus GetSchedulerStatus();
        /// <summary>获取最近的运行错误，按时间倒序排列。 Returns recent runtime errors, newest first.</summary>
        /// <param name="maxCount">最多返回的记录数。 Maximum number of records to return.</param>
        IList<RuntimeErrorDetail> GetRecentErrors(int maxCount);
        /// <summary>按标识或名称读取单标签缓存，不触发设备通信。 Reads one cached tag by ID or name without device I/O.</summary>
        /// <param name="request">目标标签及相关请求参数。 Target tag and request settings.</param>
        ReadTagResponse ReadCached(ReadTagRequest request);
        /// <summary>按请求顺序批量查询缓存并保留逐项错误。 Queries cached paths in request order and preserves individual errors.</summary>
        /// <param name="request">目标标签及相关请求参数。 Target tag and request settings.</param>
        ReadTagsResponse ReadCached(ReadTagsRequest request);
        /// <summary>根据路径从缓存查询直属标签、分组或组内标签。 Queries a direct tag, a group or a grouped tag from the cache by path.</summary>
        /// <param name="request">目标标签及相关请求参数。 Target tag and request settings.</param>
        ReadTagsResponse QueryCached(ReadTagRequest request);
        /// <summary>在设备直属标签中按标识查询缓存。 Looks up a cached ungrouped tag directly under a device.</summary>
        /// <param name="channelId">通道标识。 Channel ID.</param>
        /// <param name="deviceId">设备标识。 Device ID.</param>
        /// <param name="tagId">标签标识。 Tag ID.</param>
        ReadTagsResponse ReadTagByDeviceCached(string channelId, string deviceId, string tagId);
        /// <summary>返回指定分组下的标签缓存结果。 Returns cached results for tags belonging to the specified group.</summary>
        /// <param name="channelId">通道标识。 Channel ID.</param>
        /// <param name="deviceId">设备标识。 Device ID.</param>
        /// <param name="groupId">分组标识，直属标签传空字符串。 Group ID, empty for direct tags.</param>
        ReadTagsResponse ReadGroupCached(string channelId, string deviceId, string groupId);
        /// <summary>同步执行单点写入，写入确认与回读结果分别报告。 Writes one tag synchronously and reports acknowledgment separately from readback.</summary>
        /// <param name="request">目标标签及相关请求参数。 Target tag and request settings.</param>
        WriteTagResponse WriteTag(WriteTagRequest request);
        /// <summary>异步写入单个标签，返回执行状态和回读结果。 Writes one tag asynchronously and returns its execution and readback status.</summary>
        /// <param name="request">目标标签及相关请求参数。 Target tag and request settings.</param>
        Task<WriteTagResponse> WriteTagAsync(WriteTagRequest request) => Task.FromResult(WriteTag(request));
    }
}
