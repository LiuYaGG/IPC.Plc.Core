/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：ProjectConfig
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
    
    
    
    
    
    
    
    
    
    /// <summary>采集工程的通道和设备配置。 Channel and device definitions for an acquisition project.</summary>
    public sealed class ProjectConfig
    {
        /// <summary>生成工程标识并初始化空的通道和设备列表。 Generates a project ID and initializes empty channel and device lists.</summary>
        public ProjectConfig()
        {
            ProjectId = Guid.NewGuid().ToString("N");
            Name = "IPC Project";
            Channels = new List<ChannelConfig>();
            Devices = new List<DeviceConfig>();
        }

        /// <summary>工程的唯一标识。 Unique project identifier.</summary>
        public string ProjectId { get; set; }
        /// <summary>工程显示名称。 Project display name.</summary>
        public string Name { get; set; }
        /// <summary>工程定义的采集通道。 Acquisition channels defined in the project.</summary>
        public List<ChannelConfig> Channels { get; set; }
        /// <summary>工程内的全部设备，通过 ChannelId 关联通道。 All devices in the project, linked to channels by ChannelId.</summary>
        public List<DeviceConfig> Devices { get; set; }
    }
}
