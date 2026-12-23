/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcWordOrder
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
namespace IPC.Plc.Communication.Core
{
    /// <summary>定义多寄存器数值的排列方式，A 表示 32 位数的最高有效字节。 Defines multi-register value ordering, with A denoting the most significant byte of a 32-bit value.</summary>
    public enum PlcWordOrder
    {
        /// <summary>高字在前，字内高字节在前，32 位顺序为 ABCD。 High word first with high byte first in each word, giving ABCD for 32-bit values.</summary>
        HighWordFirst,
        /// <summary>低字在前，字内高字节在前，32 位顺序为 CDAB。 Low word first with high byte first in each word, giving CDAB for 32-bit values.</summary>
        LowWordFirst,
        /// <summary>低字在前，字内低字节在前，32 位顺序为 DCBA。 Low word first with low byte first in each word, giving DCBA for 32-bit values.</summary>
        DCBA,
        /// <summary>高字在前，字内低字节在前，32 位顺序为 BADC。 High word first with low byte first in each word, giving BADC for 32-bit values.</summary>
        BADC,
        /// <summary>高字在前的别名，32 位字节顺序为 ABCD。 Alias for HighWordFirst, with 32-bit byte order ABCD.</summary>
        ABCD = HighWordFirst,
        /// <summary>低字在前的别名，32 位字节顺序为 CDAB。 Alias for LowWordFirst, with 32-bit byte order CDAB.</summary>
        CDAB = LowWordFirst
    }
}
