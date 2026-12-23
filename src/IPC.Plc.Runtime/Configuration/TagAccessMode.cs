/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：TagAccessMode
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
namespace IPC.Runtime.Configuration
{
    /// <summary>允许对标签执行的读写操作。 Read and write permissions for a tag.</summary>
    public enum TagAccessMode
    {
        /// <summary>允许读取和写入。 Allows both reads and writes.</summary>
        ReadWrite = 0,
        /// <summary>只允许读取。 Allows reads only.</summary>
        ReadOnly = 1,
        /// <summary>只允许写入，不进行周期采集。 Allows writes only and skips periodic polling.</summary>
        WriteOnly = 2
    }
}
