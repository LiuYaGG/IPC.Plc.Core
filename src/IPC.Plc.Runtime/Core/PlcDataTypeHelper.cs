/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcDataTypeHelper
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
    
    
    
    
    
    
    
    
    
    /// <summary>提供标签类型判断、元素大小查询及强类型数组创建。 Classifies tags, reports element sizes and creates typed arrays.</summary>
    public static class PlcDataTypeHelper
    {
        /// <summary>判断指定标签类型是否表示数组。 Tests whether the tag type represents an array.</summary>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        public static bool IsArray(PlcDataType dataType)
        {
            return dataType == PlcDataType.BoolArray ||
                   dataType == PlcDataType.Int8Array ||
                   dataType == PlcDataType.ByteArray ||
                   dataType == PlcDataType.UInt8Array ||
                   dataType == PlcDataType.Int16Array ||
                   dataType == PlcDataType.UInt16Array ||
                   dataType == PlcDataType.Int32Array ||
                   dataType == PlcDataType.UInt32Array ||
                   dataType == PlcDataType.Int64Array ||
                   dataType == PlcDataType.UInt64Array ||
                   dataType == PlcDataType.FloatArray ||
                   dataType == PlcDataType.DoubleArray ||
                   dataType == PlcDataType.CoilArray ||
                   dataType == PlcDataType.DiscreteInputArray;
        }

        /// <summary>返回单个元素的标称字节数。字符串按 86 字节计算，协议实际布局可能不同。 Returns the nominal byte count per element, using 86 for strings. The wire layout can differ.</summary>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        public static int GetElementSize(PlcDataType dataType)
        {
            switch (dataType)
            {
                case PlcDataType.Bool:
                case PlcDataType.BoolArray:
                case PlcDataType.Int8:
                case PlcDataType.Int8Array:
                case PlcDataType.Byte:
                case PlcDataType.UInt8:
                case PlcDataType.ByteArray:
                case PlcDataType.UInt8Array:
                case PlcDataType.Coil:
                case PlcDataType.CoilArray:
                case PlcDataType.DiscreteInput:
                case PlcDataType.DiscreteInputArray:
                    return 1;
                case PlcDataType.Date:
                case PlcDataType.Int16:
                case PlcDataType.Int16Array:
                case PlcDataType.UInt16:
                case PlcDataType.UInt16Array:
                    return 2;
                case PlcDataType.TimeOfDay:
                case PlcDataType.Time:
                case PlcDataType.Int32:
                case PlcDataType.Int32Array:
                case PlcDataType.UInt32:
                case PlcDataType.UInt32Array:
                case PlcDataType.Float:
                case PlcDataType.FloatArray:
                    return 4;
                case PlcDataType.DateTime:
                case PlcDataType.LongTime:
                case PlcDataType.Int64:
                case PlcDataType.Int64Array:
                case PlcDataType.UInt64:
                case PlcDataType.UInt64Array:
                case PlcDataType.Double:
                case PlcDataType.DoubleArray:
                    return 8;
                case PlcDataType.String:
                    return 86;
                default:
                    throw new ArgumentOutOfRangeException("dataType");
            }
        }

        /// <summary>按数组标签类型创建对应的 CLR 数组，标量类型会被拒绝。 Creates a CLR array for an array tag and rejects scalar types.</summary>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="length">数组中的元素数量。 Number of elements in the array.</param>
        public static Array CreateArray(PlcDataType dataType, int length)
        {
            switch (dataType)
            {
                case PlcDataType.BoolArray:
                    return new bool[length];
                case PlcDataType.Int8Array:
                    return new sbyte[length];
                case PlcDataType.ByteArray:
                case PlcDataType.UInt8Array:
                    return new byte[length];
                case PlcDataType.Int16Array:
                    return new short[length];
                case PlcDataType.UInt16Array:
                    return new ushort[length];
                case PlcDataType.Int32Array:
                    return new int[length];
                case PlcDataType.UInt32Array:
                    return new uint[length];
                case PlcDataType.Int64Array:
                    return new long[length];
                case PlcDataType.UInt64Array:
                    return new ulong[length];
                case PlcDataType.FloatArray:
                    return new float[length];
                case PlcDataType.DoubleArray:
                    return new double[length];
                case PlcDataType.CoilArray:
                case PlcDataType.DiscreteInputArray:
                    return new bool[length];
                default:
                    throw new ArgumentException("只有数组类型可以创建数组。", "dataType");
            }
        }
    }
}
