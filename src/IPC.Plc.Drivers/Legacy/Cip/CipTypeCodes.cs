#nullable disable warnings
/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Cip
* 项目描述 ：
* 类 名 称 ：CipTypeCodes
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Cip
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
using IPC.Plc.Communication.Core;





namespace IPC.Plc.Communication.Cip
{
    
    
    
    
    
    
    
    
    
    /// <summary>定义 CIP 类型码及其与 PLC 标签类型的映射。 Defines CIP type codes and their mapping to PLC tag types.</summary>
    public static class CipTypeCodes
    {
        /// <summary>布尔值。 Boolean value.</summary>
        public const ushort Bool = 0x00C1;
        /// <summary>有符号 8 位整数。 Signed 8-bit integer.</summary>
        public const ushort Sint = 0x00C2;
        /// <summary>有符号 16 位整数。 Signed 16-bit integer.</summary>
        public const ushort Int = 0x00C3;
        /// <summary>有符号 32 位整数。 Signed 32-bit integer.</summary>
        public const ushort Dint = 0x00C4;
        /// <summary>有符号 64 位整数。 Signed 64-bit integer.</summary>
        public const ushort Lint = 0x00C5;
        /// <summary>无符号 8 位整数。 Unsigned 8-bit integer.</summary>
        public const ushort Usint = 0x00C6;
        /// <summary>无符号 16 位整数。 Unsigned 16-bit integer.</summary>
        public const ushort Uint = 0x00C7;
        /// <summary>无符号 32 位整数。 Unsigned 32-bit integer.</summary>
        public const ushort Udint = 0x00C8;
        /// <summary>无符号 64 位整数。 Unsigned 64-bit integer.</summary>
        public const ushort Ulint = 0x00C9;
        /// <summary>单精度浮点数。 Single-precision floating-point value.</summary>
        public const ushort Real = 0x00CA;
        /// <summary>双精度浮点数。 Double-precision floating-point value.</summary>
        public const ushort LReal = 0x00CB;
        /// <summary>字符串。 Character string.</summary>
        public const ushort String = 0x00D0;
        /// <summary>8 位位串。 8-bit bit string.</summary>
        public const ushort Byte = 0x00D1;
        /// <summary>32 位位串。 32-bit bit string.</summary>
        public const ushort Dword = 0x00D3;
        /// <summary>带单字节长度前缀的字符串。 String with a one-byte length prefix.</summary>
        public const ushort ShortString = 0x00DA;
        /// <summary>简写结构类型标记。 Abbreviated structure type marker.</summary>
        public const ushort AbbreviatedStructure = 0x02A0;
        /// <summary>Logix STRING 结构的类型句柄。 Type handle for a Logix STRING structure.</summary>
        public const ushort LogixStringHandle = 0x0FCE;

        /// <summary>将 PLC 标量类型或数组元素类型映射为 CIP 类型码。 Maps a PLC scalar or array element type to its CIP type code.</summary>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        public static ushort FromPlcDataType(PlcDataType dataType)
        {
            switch (dataType)
            {
                case PlcDataType.Byte:
                case PlcDataType.ByteArray:
                    return Byte;
                case PlcDataType.Int8:
                case PlcDataType.Int8Array:
                    return Sint;
                case PlcDataType.UInt8:
                case PlcDataType.UInt8Array:
                    return Usint;
                case PlcDataType.Bool:
                case PlcDataType.BoolArray:
                    return Bool;
                case PlcDataType.Int16:
                case PlcDataType.Int16Array:
                    return Int;
                case PlcDataType.UInt16:
                case PlcDataType.UInt16Array:
                    return Uint;
                case PlcDataType.Int32:
                case PlcDataType.Int32Array:
                    return Dint;
                case PlcDataType.UInt32:
                case PlcDataType.UInt32Array:
                    return Udint;
                case PlcDataType.Time:
                case PlcDataType.LongTime:
                case PlcDataType.DateTime:
                case PlcDataType.Int64:
                case PlcDataType.Int64Array:
                    return Lint;
                case PlcDataType.UInt64:
                case PlcDataType.UInt64Array:
                    return Ulint;
                case PlcDataType.Float:
                case PlcDataType.FloatArray:
                    return Real;
                case PlcDataType.Double:
                case PlcDataType.DoubleArray:
                    return LReal;
                case PlcDataType.String:
                    return String;
                default:
                    throw new ArgumentOutOfRangeException("dataType");
            }
        }

        /// <summary>返回类型码的 CIP 名称，未知类型码以十六进制表示。 Returns the CIP type name or the hexadecimal code for unknown types.</summary>
        /// <param name="typeCode">待查询的 CIP 类型码。 CIP type code to look up.</param>
        public static string ToName(ushort typeCode)
        {
            switch (typeCode)
            {
                case Bool:
                    return "BOOL";
                case Sint:
                    return "SINT";
                case Int:
                    return "INT";
                case Dint:
                    return "DINT";
                case Lint:
                    return "LINT";
                case Usint:
                    return "USINT";
                case Uint:
                    return "UINT";
                case Udint:
                    return "UDINT";
                case Ulint:
                    return "ULINT";
                case Real:
                    return "REAL";
                case LReal:
                    return "LREAL";
                case String:
                    return "STRING";
                case Byte:
                    return "BYTE";
                case Dword:
                    return "DWORD";
                case ShortString:
                    return "SHORT_STRING";
                case AbbreviatedStructure:
                    return "ABBREVIATED_STRUCTURE";
                default:
                    return "0x" + typeCode.ToString("X4");
            }
        }
    }
}
