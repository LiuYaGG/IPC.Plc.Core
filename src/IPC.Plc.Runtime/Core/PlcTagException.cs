/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcTagException
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Core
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

namespace IPC.Plc.Communication.Core
{
    
    
    
    
    
    
    
    
    
    /// <summary>表示特定标签的访问或数据错误，可单独隔离该点位。 Reports an access or data error that can be isolated to a single tag.</summary>
    public class PlcTagException : Exception
    {
        /// <summary>使用标签错误信息创建异常。 Creates an exception with a tag-specific error message.</summary>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        public PlcTagException(string message)
            : base(message)
        {
        }

        /// <summary>保留标签错误信息及导致失败的内部异常。 Preserves the tag error message and underlying exception.</summary>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        /// <param name="innerException">导致此错误的底层异常。 Underlying exception that caused the error.</param>
        public PlcTagException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
