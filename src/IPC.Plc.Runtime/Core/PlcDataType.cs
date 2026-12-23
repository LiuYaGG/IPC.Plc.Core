/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcDataType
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
    /// <summary>标签的逻辑数据类型，具体支持范围由协议和控制器决定。 Logical tag type. Availability depends on the protocol and controller.</summary>
    public enum PlcDataType
    {
        /// <summary>单个布尔值。 A single Boolean value.</summary>
        Bool,
        /// <summary>16 位有符号整数。 Signed 16-bit integer.</summary>
        Int16,
        /// <summary>16 位无符号整数。 Unsigned 16-bit integer.</summary>
        UInt16,
        /// <summary>32 位有符号整数。 Signed 32-bit integer.</summary>
        Int32,
        /// <summary>32 位无符号整数。 Unsigned 32-bit integer.</summary>
        UInt32,
        /// <summary>64 位有符号整数。 Signed 64-bit integer.</summary>
        Int64,
        /// <summary>64 位无符号整数。 Unsigned 64-bit integer.</summary>
        UInt64,
        /// <summary>字符串，容量与编码由标签和驱动配置决定。 String with capacity and encoding determined by tag and driver settings.</summary>
        String,
        /// <summary>32 位单精度浮点数。 Single-precision 32-bit floating-point value.</summary>
        Float,
        /// <summary>64 位双精度浮点数。 Double-precision 64-bit floating-point value.</summary>
        Double,
        /// <summary>布尔值数组。 Array of Boolean values.</summary>
        BoolArray,
        /// <summary>16 位有符号整数数组。 Array of signed 16-bit integers.</summary>
        Int16Array,
        /// <summary>16 位无符号整数数组。 Array of unsigned 16-bit integers.</summary>
        UInt16Array,
        /// <summary>32 位有符号整数数组。 Array of signed 32-bit integers.</summary>
        Int32Array,
        /// <summary>32 位无符号整数数组。 Array of unsigned 32-bit integers.</summary>
        UInt32Array,
        /// <summary>64 位有符号整数数组。 Array of signed 64-bit integers.</summary>
        Int64Array,
        /// <summary>64 位无符号整数数组。 Array of unsigned 64-bit integers.</summary>
        UInt64Array,
        /// <summary>单精度浮点数数组。 Array of single-precision floating-point values.</summary>
        FloatArray,
        /// <summary>双精度浮点数数组。 Array of double-precision floating-point values.</summary>
        DoubleArray,
        /// <summary>可读写的 Modbus 线圈位。 Readable and writable Modbus coil.</summary>
        Coil,
        /// <summary>连续的 Modbus 线圈位。 Consecutive Modbus coils.</summary>
        CoilArray,
        /// <summary>只读的 Modbus 离散输入位。 Read-only Modbus discrete input.</summary>
        DiscreteInput,
        /// <summary>连续的只读 Modbus 离散输入位。 Consecutive read-only Modbus discrete inputs.</summary>
        DiscreteInputArray,
        /// <summary>8 位有符号整数。 Signed 8-bit integer.</summary>
        Int8,
        /// <summary>8 位无符号整数。 Unsigned 8-bit integer.</summary>
        UInt8,
        /// <summary>8 位有符号整数数组。 Array of signed 8-bit integers.</summary>
        Int8Array,
        /// <summary>8 位无符号整数数组。 Array of unsigned 8-bit integers.</summary>
        UInt8Array,
        // Append new values so existing numeric configurations remain compatible.
        /// <summary>单个原始字节，取值范围为 0 至 255。 A raw byte ranging from 0 to 255.</summary>
        Byte,
        /// <summary>按协议负载顺序排列的原始字节数组。 Array of raw bytes in protocol payload order.</summary>
        ByteArray,
        /// <summary>只包含年月日的日期。 Calendar date without a time component.</summary>
        Date,
        /// <summary>从午夜起算且不足一天的当天时间。 Time since midnight within the current day.</summary>
        TimeOfDay,
        /// <summary>包含日期与时刻的时间戳。 Timestamp containing a date and time.</summary>
        DateTime,
        /// <summary>长时长，数值输入以纳秒为单位。 Long duration with numeric input in nanoseconds.</summary>
        LongTime,
        /// <summary>时长，数值输入以毫秒为单位。 Duration with numeric input in milliseconds.</summary>
        Time
    }
}
