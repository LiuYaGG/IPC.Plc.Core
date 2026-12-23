/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Indexing
* 项目描述 ：
* 类 名 称 ：TagPath
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Indexing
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

namespace IPC.Runtime.Indexing
{
    
    
    
    
    
    
    
    
    
    /// <summary>生成和校验标签的四段式路径。 Builds and validates four-part tag paths.</summary>
    public static class TagPath
    {
        /// <summary>规范化四段标识后用斜杠拼接成索引键。 Normalizes and joins the four identifiers with slashes to build an index key.</summary>
        /// <param name="channelId">通道标识。 Channel ID.</param>
        /// <param name="deviceId">设备标识。 Device ID.</param>
        /// <param name="groupId">分组标识，直属标签传空字符串。 Group ID, empty for direct tags.</param>
        /// <param name="tagId">标签标识。 Tag ID.</param>
        public static string BuildIdentity(string channelId, string deviceId, string groupId, string tagId)
        {
            return Normalize(channelId) + "/" + Normalize(deviceId) + "/" + Normalize(groupId) + "/" + Normalize(tagId);
        }

        /// <summary>去除首尾空白并按固定区域规则转为大写，空引用转为空字符串。 Trims and converts to invariant uppercase, mapping null to an empty string.</summary>
        /// <param name="value">要处理的值。 Value to process.</param>
        public static string Normalize(string value)
        {
            if (value == null)
                return string.Empty;
            return value.Trim().ToUpperInvariant();
        }

        /// <summary>校验路径名称，空白名称或包含斜杠时抛出参数异常。 Rejects blank names and names containing a slash with an argument exception.</summary>
        /// <param name="value">要处理的值。 Value to process.</param>
        /// <param name="fieldName">标识无效输入的字段名。 Field name used to identify invalid input.</param>
        public static void ValidateName(string value, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException(fieldName + " cannot be empty.", fieldName);
            if (value.IndexOf('/') >= 0)
                throw new ArgumentException(fieldName + " cannot contain '/'.", fieldName);
        }
    }
}
