/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：TagConfig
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
using IPC.Plc.Communication.Core;

namespace IPC.Runtime.Configuration
{
    
    
    
    
    
    
    
    
    
    /// <summary>标签的地址、数据类型、采集和数据处理设置。 Address, type, acquisition and processing settings for a tag.</summary>
    public sealed class TagConfig
    {
        /// <summary>创建启用的 Int16 标签，默认可读写一个元素。 Creates an enabled, readable and writable Int16 tag with one element.</summary>
        public TagConfig()
        {
            Id = Guid.NewGuid().ToString("N");
            DeviceId = string.Empty;
            GroupId = string.Empty;
            Name = "Tag";
            Address = string.Empty;
            MeterAddress = string.Empty;
            MeterDataIdentifier = string.Empty;
            MeterType = string.Empty;
            DataType = PlcDataType.Int16;
            ElementCount = 1;
            ElementOffset = 0;
            Enabled = true;
            MqttPublishEnabled = false;
            AccessMode = TagAccessMode.ReadWrite;
            FailureRetryDelayMs = 0;
            Unit = string.Empty;
            PointCode = string.Empty;
            AssetPath = string.Empty;
            BusinessType = string.Empty;
            Source = string.Empty;
            Precision = -1;
            Scaling = ScalingConfig.Default();
            Cleaning = DataCleaningConfig.Default();
            Alarm = TagAlarmConfig.Default();
            Description = string.Empty;
            VirtualModel = new VirtualModelTagConfig();
        }

        /// <summary>标签的唯一标识。 Unique identifier of the tag.</summary>
        public string Id { get; set; }
        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>分组标识，设备直属标签使用空字符串。 Group identifier, empty for a tag attached directly to a device.</summary>
        public string GroupId { get; set; }
        /// <summary>标签显示名称。 Tag display name.</summary>
        public string Name { get; set; }
        /// <summary>由所选协议驱动解析的设备地址或符号名。 Device address or symbol name interpreted by the selected driver.</summary>
        public string Address { get; set; }
        /// <summary>抄表协议中的表地址。 Meter address for metering protocols.</summary>
        public string MeterAddress { get; set; }
        /// <summary>抄表协议中标识数据项的编码。 Data item identifier for metering protocols.</summary>
        public string MeterDataIdentifier { get; set; }
        /// <summary>仪表类型编码。 Meter type code.</summary>
        public string MeterType { get; set; }
        /// <summary>标签配置的 PLC 数据类型。 PLC data type configured for the tag.</summary>
        public PlcDataType DataType { get; set; }
        /// <summary>数组元素数或字符串容量，标量通常为 1。 Array length or string capacity. Scalars normally use 1.</summary>
        public int ElementCount { get; set; }
        /// <summary>相对起始地址的数组元素偏移，从零开始。 Zero-based array element offset from the starting address.</summary>
        public int ElementOffset { get; set; }
        /// <summary>是否启用标签采集。 Whether polling is enabled for the tag.</summary>
        public bool Enabled { get; set; }
        /// <summary>标记此标签是否参与 MQTT 发布。 Indicates whether the tag is selected for MQTT publication.</summary>
        public bool MqttPublishEnabled { get; set; }
        /// <summary>该标签允许的读写操作。 Read and write operations permitted for this tag.</summary>
        public TagAccessMode AccessMode { get; set; }
        /// <summary>标签采集周期，单位为毫秒，0 表示继承分组或设备周期。 Tag scan period in milliseconds. Zero inherits the group or device period.</summary>
        public int ScanRateMs { get; set; }
        /// <summary>标签读取失败后的重试延迟，单位为毫秒。 Delay before retrying a failed tag read in milliseconds.</summary>
        public int FailureRetryDelayMs { get; set; }
        /// <summary>工程值的计量单位。 Unit of the engineering value.</summary>
        public string Unit { get; set; }
        /// <summary>业务系统使用的测点编码。 Point code used by the application.</summary>
        public string PointCode { get; set; }
        /// <summary>标签对应的资产路径。 Asset path associated with the tag.</summary>
        public string AssetPath { get; set; }
        /// <summary>标签的业务分类。 Business category of the tag.</summary>
        public string BusinessType { get; set; }
        /// <summary>数据来源标识。 Identifier of the data source.</summary>
        public string Source { get; set; }
        /// <summary>标签的精度元数据，默认值为 -1。 Precision metadata for the tag, defaulting to -1.</summary>
        public int Precision { get; set; }
        /// <summary>原始值与工程值之间的换算设置。 Conversion settings between raw and engineering values.</summary>
        public ScalingConfig Scaling { get; set; }
        /// <summary>采样值的过滤、映射和脚本处理规则。 Filtering, mapping and script rules for samples.</summary>
        public DataCleaningConfig Cleaning { get; set; }
        /// <summary>该标签的报警和预警设置。 Alarm and warning settings for the tag.</summary>
        public TagAlarmConfig Alarm { get; set; }
        /// <summary>标签用途说明。 Description of the purpose of the tag.</summary>
        public string Description { get; set; }
        /// <summary>是否由虚拟数据源提供数值。 Whether the tag value comes from a virtual source.</summary>
        public bool IsVirtual { get; set; }
        /// <summary>虚拟标签使用的模型及输入绑定。 Model and input bindings for a virtual tag.</summary>
        public VirtualModelTagConfig VirtualModel { get; set; }
    }
}
