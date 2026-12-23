/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Api
* 项目描述 ：
* 类 名 称 ：ReadTagResponse
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Api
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

namespace IPC.Runtime.Api
{
    
    
    
    
    
    
    
    
    
    /// <summary>单个标签的值、采样时间和质量信息。 Value, timestamp and quality of one tag.</summary>
    public sealed class ReadTagResponse
    {
        /// <summary>创建质量为 Unknown 的空响应。 Creates an empty response with Unknown quality.</summary>
        public ReadTagResponse()
        {
            ChannelId = string.Empty;
            DeviceId = string.Empty;
            GroupId = string.Empty;
            TagId = string.Empty;
            ChannelName = string.Empty;
            DeviceName = string.Empty;
            GroupName = string.Empty;
            TagName = string.Empty;
            RawValue = string.Empty;
            RawValueText = string.Empty;
            Value = string.Empty;
            ValueText = string.Empty;
            Unit = string.Empty;
            DataType = string.Empty;
            CleaningAction = string.Empty;
            CleaningMessage = string.Empty;
            Quality = TagQuality.Unknown.ToString();
            Timestamp = DateTime.MinValue;
            ErrorMessage = string.Empty;
        }

        /// <summary>标签质量为 Good 时为真。 True when the quality is Good.</summary>
        public bool Success { get; set; }
        /// <summary>通道唯一标识。 Channel identifier.</summary>
        public string ChannelId { get; set; }
        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>分组标识，设备直属标签使用空字符串。 Group identifier, empty for a tag attached directly to a device.</summary>
        public string GroupId { get; set; }
        /// <summary>标签标识。 Tag identifier.</summary>
        public string TagId { get; set; }
        /// <summary>通道名称。 Channel name.</summary>
        public string ChannelName { get; set; }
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
        /// <summary>标签配置的 PLC 数据类型。 PLC data type configured for the tag.</summary>
        public string DataType { get; set; }
        /// <summary>本次采样是否执行了清洗操作。 Whether a cleaning rule was applied to this sample.</summary>
        public bool CleaningApplied { get; set; }
        /// <summary>本次清洗所采取的操作。 Cleaning action taken on this sample.</summary>
        public string CleaningAction { get; set; }
        /// <summary>清洗原因或结果的说明。 Explanation of the cleaning decision.</summary>
        public string CleaningMessage { get; set; }
        /// <summary>标签值的质量状态。 Quality of the tag value.</summary>
        public string Quality { get; set; }
        /// <summary>采样时间。 Sample timestamp.</summary>
        public DateTime Timestamp { get; set; }
        /// <summary>操作失败时的错误说明。 Error description if the operation failed.</summary>
        public string ErrorMessage { get; set; }

        /// <summary>将快照转换成读取响应，快照为空时返回 NotFound。 Converts a snapshot into a read response, returning NotFound for a missing snapshot.</summary>
        /// <param name="snapshot">与本次操作相关的标签快照。 Tag snapshot for the operation.</param>
        public static ReadTagResponse FromSnapshot(TagValueSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return new ReadTagResponse
                {
                    Success = false,
                    Quality = TagQuality.NotFound.ToString(),
                    ErrorMessage = "Tag was not found."
                };
            }

            return new ReadTagResponse
            {
                Success = snapshot.Quality == TagQuality.Good,
                ChannelId = snapshot.ChannelId,
                DeviceId = snapshot.DeviceId,
                GroupId = snapshot.GroupId,
                TagId = snapshot.TagId,
                ChannelName = snapshot.ChannelName,
                DeviceName = snapshot.DeviceName,
                GroupName = snapshot.GroupName,
                TagName = snapshot.TagName,
                RawValue = snapshot.RawValue,
                RawValueText = snapshot.RawValueText,
                Value = snapshot.Value,
                ValueText = snapshot.ValueText,
                Unit = snapshot.Unit,
                DataType = snapshot.DataType,
                CleaningApplied = snapshot.CleaningApplied,
                CleaningAction = snapshot.CleaningAction,
                CleaningMessage = snapshot.CleaningMessage,
                Quality = snapshot.Quality.ToString(),
                Timestamp = snapshot.Timestamp,
                ErrorMessage = snapshot.ErrorMessage
            };
        }
    }
}
