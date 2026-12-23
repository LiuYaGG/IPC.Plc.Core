/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Drivers.Mqtt.Sparkplug
* 项目描述 ：
* 类 名 称 ：SparkplugDataType
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Drivers.Mqtt.Sparkplug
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
namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>标识 Sparkplug B 消息中的数据类型。 Identifies a data type in a Sparkplug B message.</summary>
public enum SparkplugDataType : uint
{
    /// <summary>未指定类型。 Unspecified data type.</summary>
    Unknown = 0,
    /// <summary>有符号 8 位整数。 Signed 8-bit integer.</summary>
    Int8 = 1,
    /// <summary>有符号 16 位整数。 Signed 16-bit integer.</summary>
    Int16 = 2,
    /// <summary>有符号 32 位整数。 Signed 32-bit integer.</summary>
    Int32 = 3,
    /// <summary>有符号 64 位整数。 Signed 64-bit integer.</summary>
    Int64 = 4,
    /// <summary>无符号 8 位整数。 Unsigned 8-bit integer.</summary>
    UInt8 = 5,
    /// <summary>无符号 16 位整数。 Unsigned 16-bit integer.</summary>
    UInt16 = 6,
    /// <summary>无符号 32 位整数。 Unsigned 32-bit integer.</summary>
    UInt32 = 7,
    /// <summary>无符号 64 位整数。 Unsigned 64-bit integer.</summary>
    UInt64 = 8,
    /// <summary>单精度浮点数。 Single-precision floating-point value.</summary>
    Float = 9,
    /// <summary>双精度浮点数。 Double-precision floating-point value.</summary>
    Double = 10,
    /// <summary>布尔值。 Boolean value.</summary>
    Boolean = 11,
    /// <summary>字符串。 Character string.</summary>
    String = 12,
    /// <summary>自 Unix 纪元起的毫秒时间戳。 Timestamp in milliseconds since the Unix epoch.</summary>
    DateTime = 13,
    /// <summary>文本数据。 Text value.</summary>
    Text = 14,
    /// <summary>通用唯一标识符。 Universally unique identifier.</summary>
    Uuid = 15,
    /// <summary>带有列定义和数据行的数据集。 Data set with column definitions and rows.</summary>
    DataSet = 16,
    /// <summary>原始字节序列。 Raw byte sequence.</summary>
    Bytes = 17,
    /// <summary>文件内容。 File content.</summary>
    File = 18,
    /// <summary>模板定义或实例。 Template definition or instance.</summary>
    Template = 19,
    /// <summary>带类型的属性集。 Set of typed properties.</summary>
    PropertySet = 20,
    /// <summary>属性集列表。 List of property sets.</summary>
    PropertySetList = 21,
    /// <summary>有符号 8 位整数数组。 Array of signed 8-bit integers.</summary>
    Int8Array = 22,
    /// <summary>有符号 16 位整数数组。 Array of signed 16-bit integers.</summary>
    Int16Array = 23,
    /// <summary>有符号 32 位整数数组。 Array of signed 32-bit integers.</summary>
    Int32Array = 24,
    /// <summary>有符号 64 位整数数组。 Array of signed 64-bit integers.</summary>
    Int64Array = 25,
    /// <summary>无符号 8 位整数数组。 Array of unsigned 8-bit integers.</summary>
    UInt8Array = 26,
    /// <summary>无符号 16 位整数数组。 Array of unsigned 16-bit integers.</summary>
    UInt16Array = 27,
    /// <summary>无符号 32 位整数数组。 Array of unsigned 32-bit integers.</summary>
    UInt32Array = 28,
    /// <summary>无符号 64 位整数数组。 Array of unsigned 64-bit integers.</summary>
    UInt64Array = 29,
    /// <summary>单精度浮点数数组。 Array of single-precision floating-point values.</summary>
    FloatArray = 30,
    /// <summary>双精度浮点数数组。 Array of double-precision floating-point values.</summary>
    DoubleArray = 31,
    /// <summary>布尔值数组。 Array of Boolean values.</summary>
    BooleanArray = 32,
    /// <summary>字符串数组。 Array of character strings.</summary>
    StringArray = 33,
    /// <summary>自 Unix 纪元起的毫秒时间戳数组。 Array of timestamps in milliseconds since the Unix epoch.</summary>
    DateTimeArray = 34
}
