/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcCommunicationException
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
    
    
    
    
    
    
    
    
    
    /// <summary>表示 PLC 通信链路或 I/O 执行失败。 Reports failures in PLC transport or I/O execution.</summary>
    public class PlcCommunicationException : Exception
    {
        /// <summary>用通信失败信息创建异常。 Creates an exception with the communication failure message.</summary>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        public PlcCommunicationException(string message)
            : base(message)
        {
        }

        /// <summary>记录通信失败信息及底层异常。 Records the communication failure message and the underlying exception.</summary>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        /// <param name="innerException">导致此错误的底层异常。 Underlying exception that caused the error.</param>
        public PlcCommunicationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
