/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Values
* 项目描述 ：
* 类 名 称 ：RuntimeErrorDetail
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

namespace IPC.Runtime.Values
{
    
    
    
    
    
    
    
    
    
    /// <summary>一条运行错误及其关联的设备和标签信息。 One runtime error with its device and tag context.</summary>
    public sealed class RuntimeErrorDetail
    {
        /// <summary>初始化空的运行错误记录。 Initializes an empty runtime error entry.</summary>
        public RuntimeErrorDetail()
        {
            Category = string.Empty;
            ChannelId = string.Empty;
            ChannelName = string.Empty;
            DeviceId = string.Empty;
            DeviceName = string.Empty;
            GroupId = string.Empty;
            GroupName = string.Empty;
            TagId = string.Empty;
            TagName = string.Empty;
            Message = string.Empty;
            Suggestion = string.Empty;
            Source = string.Empty;
            Timestamp = DateTime.MinValue;
        }

        /// <summary>错误的分类。 Category of the error.</summary>
        public string Category { get; set; }
        /// <summary>通道唯一标识。 Channel identifier.</summary>
        public string ChannelId { get; set; }
        /// <summary>通道名称。 Channel name.</summary>
        public string ChannelName { get; set; }
        /// <summary>设备唯一标识。 Device identifier.</summary>
        public string DeviceId { get; set; }
        /// <summary>设备名称。 Device name.</summary>
        public string DeviceName { get; set; }
        /// <summary>分组标识，设备直属标签使用空字符串。 Group identifier, empty for a tag attached directly to a device.</summary>
        public string GroupId { get; set; }
        /// <summary>分组名称，设备直属标签留空。 Group name, empty for an ungrouped tag.</summary>
        public string GroupName { get; set; }
        /// <summary>标签标识。 Tag identifier.</summary>
        public string TagId { get; set; }
        /// <summary>标签名称。 Tag name.</summary>
        public string TagName { get; set; }
        /// <summary>错误原因或异常说明。 Cause of the error or exception details.</summary>
        public string Message { get; set; }
        /// <summary>针对此错误的处理建议。 Suggested action for this error.</summary>
        public string Suggestion { get; set; }
        /// <summary>报告错误的来源。 Source that reported the error.</summary>
        public string Source { get; set; }
        /// <summary>错误发生时间。 Time when the error occurred.</summary>
        public DateTime Timestamp { get; set; }

        /// <summary>返回此错误记录的独立副本。 Returns an independent copy of this error entry.</summary>
        public RuntimeErrorDetail Clone()
        {
            return (RuntimeErrorDetail)MemberwiseClone();
        }
    }
}
