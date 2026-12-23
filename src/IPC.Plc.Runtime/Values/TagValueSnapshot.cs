/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Values
* 项目描述 ：
* 类 名 称 ：TagValueSnapshot
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Values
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
using IPC.Runtime.Configuration;

namespace IPC.Runtime.Values
{
    
    
    
    
    
    
    
    
    
    /// <summary>一次标签采样的原始值、工程值、质量与诊断信息。 Raw value, engineering value, quality and diagnostics for one tag sample.</summary>
    public sealed class TagValueSnapshot
    {
        /// <summary>创建尚无有效采样的标签快照。 Creates a tag snapshot without a valid sample.</summary>
        public TagValueSnapshot()
        {
            ChannelId = string.Empty;
            ChannelName = string.Empty;
            DeviceId = string.Empty;
            DeviceProtocol = string.Empty;
            GroupId = string.Empty;
            TagId = string.Empty;
            DeviceName = string.Empty;
            GroupName = string.Empty;
            TagName = string.Empty;
            RawValue = string.Empty;
            RawValueText = string.Empty;
            Value = string.Empty;
            ValueText = string.Empty;
            Unit = string.Empty;
            PointCode = string.Empty;
            AssetPath = string.Empty;
            BusinessType = string.Empty;
            Source = string.Empty;
            Precision = -1;
            DataType = string.Empty;
            Alarm = TagAlarmConfig.Default();
            CleaningAction = string.Empty;
            CleaningMessage = string.Empty;
            Quality = TagQuality.Unknown;
            Timestamp = DateTime.MinValue;
            ErrorMessage = string.Empty;
            LastReadError = string.Empty;
            TagState = "Unknown";
        }

        /// <summary>通道唯一标识。 Channel identifier.</summary>
        public string ChannelId { get; set; }
        /// <summary>通道名称。 Channel name.</summary>
        public string ChannelName { get; set; }
        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>采集此标签所用的设备协议。 Device protocol used to acquire this tag.</summary>
        public string DeviceProtocol { get; set; }
        /// <summary>分组标识，设备直属标签使用空字符串。 Group identifier, empty for a tag attached directly to a device.</summary>
        public string GroupId { get; set; }
        /// <summary>标签标识。 Tag identifier.</summary>
        public string TagId { get; set; }
        /// <summary>设备名称。 Device name.</summary>
        public string DeviceName { get; set; }
        /// <summary>分组名称，设备直属标签留空。 Group name, empty for an ungrouped tag.</summary>
        public string GroupName { get; set; }
        /// <summary>标签名称。 Tag name.</summary>
        public string TagName { get; set; }
        /// <summary>缩放和清洗前的原始采样值。 Raw sample before scaling and cleaning.</summary>
        public object RawValue { get; set; }
        /// <summary>原始采样值的文本表示。 Text representation of the raw sample.</summary>
        public string RawValueText { get; set; }
        /// <summary>处理后的工程值。 Processed engineering value.</summary>
        public object Value { get; set; }
        /// <summary>工程值的格式化文本。 Formatted engineering value.</summary>
        public string ValueText { get; set; }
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
        /// <summary>标签配置的 PLC 数据类型。 PLC data type configured for the tag.</summary>
        public string DataType { get; set; }
        // DataType can be a driver-specific register area or wire type. History records
        // the logical value type at acquisition, including subsequent value conversions.
        private string? _historyDataType;
        internal string HistoryDataType
        {
            get => _historyDataType ?? DataType;
            set => _historyDataType = value;
        }
        /// <summary>标记此标签是否参与 MQTT 发布。 Indicates whether the tag is selected for MQTT publication.</summary>
        public bool MqttPublishEnabled { get; set; }
        /// <summary>该标签的报警和预警设置。 Alarm and warning settings for the tag.</summary>
        public TagAlarmConfig Alarm { get; set; }
        /// <summary>本次采样是否执行了清洗操作。 Whether a cleaning rule was applied to this sample.</summary>
        public bool CleaningApplied { get; set; }
        /// <summary>本次清洗所采取的操作。 Cleaning action taken on this sample.</summary>
        public string CleaningAction { get; set; }
        /// <summary>清洗原因或结果的说明。 Explanation of the cleaning decision.</summary>
        public string CleaningMessage { get; set; }
        /// <summary>标签值的质量状态。 Quality of the tag value.</summary>
        public TagQuality Quality { get; set; }
        /// <summary>采样时间。 Sample timestamp.</summary>
        public DateTime Timestamp { get; set; }
        /// <summary>操作失败时的错误说明。 Error description if the operation failed.</summary>
        public string ErrorMessage { get; set; }
        /// <summary>最近一次读取错误的说明。 Details of the most recent read error.</summary>
        public string LastReadError { get; set; }
        /// <summary>标签当前的采集状态。 Current acquisition state of the tag.</summary>
        public string TagState { get; set; }
        /// <summary>标签是否因故障而单独隔离。 Whether the tag has been isolated after a fault.</summary>
        public bool IsTagIsolated { get; set; }
        /// <summary>是否存在无需通信即可判定的配置错误。 Whether configuration validation failed before communication.</summary>
        public bool IsStaticValidationError { get; set; }
        /// <summary>此标签连续读取失败的次数。 Consecutive failed reads of this tag.</summary>
        public int TagConsecutiveFailures { get; set; }
        // Local cache commit order, independent of the PLC clock. A restored
        // snapshot receives a new revision when installed in the current runtime.
        /// <summary>本地缓存提交序号，独立于 PLC 时钟，恢复快照时重新分配。 Local cache commit order, independent of the PLC clock and reassigned on restore.</summary>
        [System.Text.Json.Serialization.JsonInclude]
        public long RuntimeRevision { get; internal set; }
        /// <summary>该标签计划下次恢复探测的时间。 Scheduled time of the next tag recovery probe.</summary>
        public DateTime NextTagRecoveryProbeTime { get; set; }

        /// <summary>复制快照并单独复制数组值和报警配置。 Copies the snapshot, including separate copies of array values and alarm settings.</summary>
        public TagValueSnapshot Clone()
        {
            TagValueSnapshot snapshot = (TagValueSnapshot)MemberwiseClone();
            if (RawValue is Array rawArray)
                snapshot.RawValue = rawArray.Clone();
            if (Value is Array valueArray)
                snapshot.Value = ReferenceEquals(RawValue, Value) ? snapshot.RawValue : valueArray.Clone();
            if (Alarm != null)
            {
                snapshot.Alarm = new TagAlarmConfig
                {
                    Enabled = Alarm.Enabled,
                    LowLimit = Alarm.LowLimit,
                    HighLimit = Alarm.HighLimit,
                    LowAlarmMessage = Alarm.LowAlarmMessage,
                    HighAlarmMessage = Alarm.HighAlarmMessage,
                    WarningDeviation = Alarm.WarningDeviation,
                    RequireManualHandling = Alarm.RequireManualHandling,
                    LowWarningMessage = Alarm.LowWarningMessage,
                    HighWarningMessage = Alarm.HighWarningMessage
                };
            }
            return snapshot;
        }
    }
}
