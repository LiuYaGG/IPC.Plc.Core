/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：GroupConfig
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Configuration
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

namespace IPC.Runtime.Configuration
{
    
    
    
    
    
    
    
    
    
    /// <summary>同一设备下共享采集周期的标签分组。 A group of tags sharing a scan period on one device.</summary>
    public sealed class GroupConfig
    {
        /// <summary>创建启用的空分组，默认每秒采集一次。 Creates an enabled empty group with a one-second scan period.</summary>
        public GroupConfig()
        {
            Id = Guid.NewGuid().ToString("N");
            DeviceId = string.Empty;
            Name = "Group";
            Enabled = true;
            ScanRateMs = 1000;
            Tags = new List<TagConfig>();
        }

        /// <summary>分组的唯一标识。 Unique group identifier.</summary>
        public string Id { get; set; }
        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>分组显示名称。 Group display name.</summary>
        public string Name { get; set; }
        /// <summary>是否采集本分组中的标签。 Whether to poll tags in this group.</summary>
        public bool Enabled { get; set; }
        /// <summary>分组采集周期，单位为毫秒，标签可单独覆盖。 Group scan period in milliseconds, overridable per tag.</summary>
        public int ScanRateMs { get; set; }
        /// <summary>属于此分组的标签。 Tags belonging to the group.</summary>
        public List<TagConfig> Tags { get; set; }
    }
}
