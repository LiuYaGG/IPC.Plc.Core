using System;
using IPC.Plc.Communication.Core;

namespace IPC.Runtime.Configuration
{
    /// <summary>使用同一协议驱动的设备及其轮询策略，连接地址由各设备配置。 Groups devices using the same driver and defines their polling policy. Each device owns its endpoint.</summary>
    public sealed class ChannelConfig
    {
        /// <summary>创建启用的 Modbus TCP 通道，默认并发上限为 64。 Creates an enabled Modbus TCP channel with a default concurrency limit of 64.</summary>
        public ChannelConfig()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "通道";
            Enabled = true;
            Protocol = PlcProtocol.ModbusTcp;
            DriverId = string.Empty;
            MaxConcurrentDevicePolls = 64;
            SchedulingWeight = 1;
        }

        /// <summary>通道的唯一标识，设备通过 ChannelId 引用它。 Unique channel identifier referenced by DeviceConfig.ChannelId.</summary>
        public string Id { get; set; }
        /// <summary>通道的显示名称。 Display name of the channel.</summary>
        public string Name { get; set; }
        /// <summary>是否启用此通道及其设备的采集。 Whether polling is enabled for this channel and its devices.</summary>
        public bool Enabled { get; set; }
        /// <summary>通道中各设备共用的协议。 Protocol shared by devices on this channel.</summary>
        public PlcProtocol Protocol { get; set; }
        /// <summary>协议驱动标识，留空时使用默认驱动。 Protocol driver ID, empty to select the default driver.</summary>
        public string DriverId { get; set; }
        /// <summary>本通道允许同时轮询的设备数上限。 Maximum number of devices polled concurrently on this channel.</summary>
        public int MaxConcurrentDevicePolls { get; set; }
        /// <summary>通道参与调度的相对权重，默认为 1。 Relative scheduling weight of this channel, defaulting to 1.</summary>
        public int SchedulingWeight { get; set; }
    }
}
