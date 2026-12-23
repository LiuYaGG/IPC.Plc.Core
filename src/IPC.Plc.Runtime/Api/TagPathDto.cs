/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Api
* 项目描述 ：
* 类 名 称 ：TagPathDto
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
namespace IPC.Runtime.Api
{
    
    
    
    
    
    
    
    
    
    /// <summary>用通道、设备、分组和标签的标识或名称定位标签。 Identifies a tag by channel, device, group and tag IDs or names.</summary>
    public class TagPathDto
    {
        /// <summary>创建各路径段均为空的标签路径。 Creates a tag path with all segments empty.</summary>
        public TagPathDto()
        {
            ChannelId = string.Empty;
            DeviceId = string.Empty;
            GroupId = string.Empty;
            TagId = string.Empty;
            ChannelName = string.Empty;
            DeviceName = string.Empty;
            GroupName = string.Empty;
            TagName = string.Empty;
        }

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
    }
}
