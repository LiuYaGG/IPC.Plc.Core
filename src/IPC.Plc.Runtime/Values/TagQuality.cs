/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Values
* 项目描述 ：
* 类 名 称 ：TagQuality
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
namespace IPC.Runtime.Values
{
    /// <summary>标签的采样质量和可用性。 Sample quality and availability of a tag.</summary>
    public enum TagQuality
    {
        /// <summary>尚未获得确定的采样质量。 Sample quality has not yet been established.</summary>
        Unknown = 0,
        /// <summary>成功获取有效值。 A valid value was obtained.</summary>
        Good = 1,
        /// <summary>数值无效或采集失败。 The value is invalid or acquisition failed.</summary>
        Bad = 2,
        /// <summary>采集已禁用。 Polling is disabled.</summary>
        Disabled = 3,
        /// <summary>设备未建立连接。 The device is disconnected.</summary>
        NotConnected = 4,
        /// <summary>读取标签时发生错误。 An error occurred while reading the tag.</summary>
        ReadError = 5,
        /// <summary>找不到目标标签。 The requested tag was not found.</summary>
        NotFound = 6,
        /// <summary>当前操作没有访问权限。 Access was denied for the requested operation.</summary>
        AccessDenied = 7,
        /// <summary>数值超出配置的有效范围。 The value is outside the configured range.</summary>
        OutOfRange = 8,
        /// <summary>采样值已被清洗规则过滤。 The sample was filtered by a cleaning rule.</summary>
        Filtered = 9,
        /// <summary>检测到采样值突变。 A spike was detected.</summary>
        Spike = 10,
        /// <summary>已取得数值但质量存疑。 A value is available but its quality is uncertain.</summary>
        Uncertain = 11
    }
}
