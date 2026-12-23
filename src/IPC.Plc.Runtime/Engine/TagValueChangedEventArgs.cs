/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Engine
* 项目描述 ：
* 类 名 称 ：TagValueChangedEventArgs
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
using IPC.Runtime.Values;

namespace IPC.Runtime.Engine
{
    
    
    
    
    
    
    
    
    
    /// <summary>包含本次通知对应的标签快照。 Carries the tag snapshot for this notification.</summary>
    public sealed class TagValueChangedEventArgs : EventArgs
    {
        /// <summary>使用指定快照创建标签事件参数。 Creates tag event arguments for the supplied snapshot.</summary>
        /// <param name="snapshot">与本次操作相关的标签快照。 Tag snapshot for the operation.</param>
        public TagValueChangedEventArgs(TagValueSnapshot snapshot)
        {
            Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        }

        /// <summary>本次事件携带的采样快照。 Sample snapshot carried by this event.</summary>
        public TagValueSnapshot Snapshot { get; private set; }
    }
}
