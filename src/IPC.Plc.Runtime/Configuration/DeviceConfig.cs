/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：DeviceConfig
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
using IPC.Plc.Communication.Core;

namespace IPC.Runtime.Configuration
{
    
    
    
    
    
    
    
    
    
    /// <summary>设备连接参数、采集周期、直属标签和分组。 Device connection, scan timing, direct tags and groups.</summary>
    public sealed class DeviceConfig
    {
        /// <summary>创建默认采集周期为一秒的 Modbus TCP 设备。 Creates a Modbus TCP device with a one-second default scan period.</summary>
        public DeviceConfig()
        {
            Id = Guid.NewGuid().ToString("N");
            ChannelId = string.Empty;
            Name = "Device";
            Enabled = true;
            Protocol = PlcProtocol.ModbusTcp;
            Connection = new PlcConnectionOptions();
            DefaultScanRateMs = 1000;
            FailureRetryDelayMs = 1000;
            MaxFailureRetryDelayMs = 30000;
            Tags = new List<TagConfig>();
            Groups = new List<GroupConfig>();
        }

        /// <summary>设备的唯一标识。 Unique device identifier.</summary>
        public string Id { get; set; }
        /// <summary>通道唯一标识。 Channel identifier.</summary>
        public string ChannelId { get; set; }
        /// <summary>设备显示名称。 Device display name.</summary>
        public string Name { get; set; }
        /// <summary>是否启用该设备的采集。 Whether this device is enabled for polling.</summary>
        public bool Enabled { get; set; }
        /// <summary>设备使用的通信协议。 Communication protocol used by the device.</summary>
        public PlcProtocol Protocol { get; set; }
        /// <summary>驱动使用的网络、串口和协议参数。 Network, serial and protocol settings passed to the driver.</summary>
        public PlcConnectionOptions Connection { get; set; }
        /// <summary>设备默认采集周期，单位为毫秒。 Default device scan period in milliseconds.</summary>
        public int DefaultScanRateMs { get; set; }
        /// <summary>设备发生故障后的初始重试间隔，单位为毫秒。 Initial retry delay after device failure in milliseconds.</summary>
        public int FailureRetryDelayMs { get; set; }
        /// <summary>连续故障时的最大重试间隔，单位为毫秒。 Maximum retry delay in milliseconds after repeated failures.</summary>
        public int MaxFailureRetryDelayMs { get; set; }
        /// <summary>直接属于设备的未分组标签。 Ungrouped tags attached directly to the device.</summary>
        public List<TagConfig> Tags { get; set; }
        /// <summary>设备下的标签分组。 Tag groups belonging to the device.</summary>
        public List<GroupConfig> Groups { get; set; }
    }
}
