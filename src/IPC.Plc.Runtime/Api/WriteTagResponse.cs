/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Api
* 项目描述 ：
* 类 名 称 ：WriteTagResponse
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
    
    
    
    
    
    
    
    
    
    /// <summary>标签写入的执行状态和回读结果。 Execution status and readback for a tag write.</summary>
    public sealed class WriteTagResponse
    {
        /// <summary>创建尚无写入确认或回读值的响应。 Creates a response without a write confirmation or readback.</summary>
        public WriteTagResponse()
        {
            ChannelId = string.Empty;
            DeviceId = string.Empty;
            GroupId = string.Empty;
            TagId = string.Empty;
            ChannelName = string.Empty;
            DeviceName = string.Empty;
            GroupName = string.Empty;
            TagName = string.Empty;
            DataType = string.Empty;
            Quality = TagQuality.Unknown.ToString();
            Timestamp = DateTime.MinValue;
            ErrorMessage = string.Empty;
            CurrentValue = new ReadTagResponse();
        }

        /// <summary>写命令的尝试记录和分段确认信息。 Attempt and segment confirmation details for the write command.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IPC.Plc.Communication.Core.PlcWriteExecution? WriteExecution { get; set; }
        /// <summary>写入是否已确认，回读状态另见 ReadBackSucceeded。 Whether the write was acknowledged. Check ReadBackSucceeded separately.</summary>
        public bool Success { get; set; }
        /// <summary>命令可能已执行但未确认，请先核实设备状态再决定是否重试。 The write may have executed without confirmation. Check device state before retrying.</summary>
        public bool OutcomeUnknown { get; set; }
        /// <summary>写入操作是否被取消。 Whether the write operation was canceled.</summary>
        public bool Canceled { get; set; }
        /// <summary>写入后是否取得了质量良好的回读值。 Whether a good-quality value was read back after the write.</summary>
        public bool ReadBackSucceeded { get; set; }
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
        /// <summary>标签配置的 PLC 数据类型。 PLC data type configured for the tag.</summary>
        public string DataType { get; set; }
        /// <summary>标签值的质量状态。 Quality of the tag value.</summary>
        public string Quality { get; set; }
        /// <summary>响应记录的时间。 Timestamp recorded in the response.</summary>
        public DateTime Timestamp { get; set; }
        /// <summary>操作失败时的错误说明。 Error description if the operation failed.</summary>
        public string ErrorMessage { get; set; }
        /// <summary>当前标签读取结果，需结合 ReadBackSucceeded 判断是否为有效回读。 Current tag result. Check ReadBackSucceeded before treating it as a verified readback.</summary>
        public ReadTagResponse CurrentValue { get; set; }
    }
}
