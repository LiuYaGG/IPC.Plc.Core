#nullable disable warnings
using System;
using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Ads
{
    /// <summary>在 PLC 数据类型、托管值和 ADS 字节序列之间转换。 Converts between PLC data types, managed values and ADS bytes.</summary>
    public static class AdsDataCodec
    {
        /// <summary>返回用于 ADS 读写的 .NET 类型。 Returns the .NET type used for ADS access.</summary>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <returns>与指定 PLC 类型对应的 CLR 类型。 CLR type corresponding to the requested PLC type.</returns>
        public static Type GetManagedType(PlcDataType dataType)
        {
            switch (dataType)
            {
                case PlcDataType.Bool: return typeof(bool);
                case PlcDataType.Int8: return typeof(sbyte);
                case PlcDataType.Byte:
                case PlcDataType.UInt8: return typeof(byte);
                case PlcDataType.Int16: return typeof(short);
                case PlcDataType.UInt16: return typeof(ushort);
                case PlcDataType.Int32: return typeof(int);
                case PlcDataType.UInt32: return typeof(uint);
                case PlcDataType.Int64: return typeof(long);
                case PlcDataType.UInt64: return typeof(ulong);
                case PlcDataType.Float: return typeof(float);
                case PlcDataType.Double: return typeof(double);
                case PlcDataType.String: return typeof(string);
                case PlcDataType.BoolArray: return typeof(bool[]);
                case PlcDataType.Int8Array: return typeof(sbyte[]);
                case PlcDataType.ByteArray:
                case PlcDataType.UInt8Array: return typeof(byte[]);
                case PlcDataType.Int16Array: return typeof(short[]);
                case PlcDataType.UInt16Array: return typeof(ushort[]);
                case PlcDataType.Int32Array: return typeof(int[]);
                case PlcDataType.UInt32Array: return typeof(uint[]);
                case PlcDataType.Int64Array: return typeof(long[]);
                case PlcDataType.UInt64Array: return typeof(ulong[]);
                case PlcDataType.FloatArray: return typeof(float[]);
                case PlcDataType.DoubleArray: return typeof(double[]);
                default:
                    throw new NotSupportedException("ADS 不支持数据类型 " + dataType + "。");
            }
        }

        /// <summary>根据字符串长度或数组元素数生成 ADS 封送参数。 Builds ADS marshaling arguments from a string length or array count.</summary>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="stringLength">配置的 ADS 字符串长度。 Configured ADS string length.</param>
        /// <returns>字符串或数组返回长度参数，其他类型返回空数组。 Length argument for a string or array, or an empty array for other types.</returns>
        public static int[] GetMarshalArguments(PlcDataType dataType, int elementCount, int stringLength)
        {
            if (dataType == PlcDataType.String)
                return new[] { Math.Max(1, stringLength) };
            if (PlcDataTypeHelper.IsArray(dataType))
                return new[] { Math.Max(1, elementCount) };
            return Array.Empty<int>();
        }

        /// <summary>将布尔值、数值或其数组编码为 ADS 写入字节。 Encodes a Boolean, number or array of these values as ADS write bytes.</summary>
        /// <param name="value">待写入的数值、布尔值或其数组。 Number, Boolean or array to write.</param>
        public static byte[] EncodeWriteValue(object value)
        {
            if (value == null) throw new NotSupportedException("ADS 不支持写入 null 值。");
            using (var stream = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(stream))
            {
                if (value is Array array)
                {
                    foreach (object element in array)
                        WriteValue(writer, element);
                }
                else
                {
                    WriteValue(writer, value);
                }
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static void WriteValue(System.IO.BinaryWriter writer, object value)
        {
            switch (Type.GetTypeCode(value.GetType()))
            {
                case TypeCode.Boolean: writer.Write((bool)value ? (byte)1 : (byte)0); break;
                case TypeCode.SByte: writer.Write((sbyte)value); break;
                case TypeCode.Byte: writer.Write((byte)value); break;
                case TypeCode.Int16: writer.Write((short)value); break;
                case TypeCode.UInt16: writer.Write((ushort)value); break;
                case TypeCode.Int32: writer.Write((int)value); break;
                case TypeCode.UInt32: writer.Write((uint)value); break;
                case TypeCode.Int64: writer.Write((long)value); break;
                case TypeCode.UInt64: writer.Write((ulong)value); break;
                case TypeCode.Single: writer.Write((float)value); break;
                case TypeCode.Double: writer.Write((double)value); break;
                default: throw new NotSupportedException("ADS 不支持写入类型 " + value.GetType().Name + "。");
            }
        }

        /// <summary>按标签类型将写入文本转换为 ADS 托管值。 Parses write text into an ADS managed value of the specified tag type.</summary>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        public static object ParseWriteValue(PlcDataType dataType, string valueText)
        {
            string text = valueText ?? string.Empty;
            if (PlcDataTypeHelper.IsArray(dataType))
            {
                string[] parts = text.Split(new[] { ',', ';', '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) throw new FormatException("ADS 数组至少需要一个元素。");
                Array values = PlcDataTypeHelper.CreateArray(dataType, parts.Length);
                Type elementType = GetManagedType(dataType).GetElementType();
                for (int i = 0; i < parts.Length; i++)
                    values.SetValue(elementType == typeof(bool) ? ParseBoolean(parts[i])
                        : Convert.ChangeType(parts[i], elementType, CultureInfo.InvariantCulture), i);
                return values;
            }
            switch (dataType)
            {
                case PlcDataType.Bool: return ParseBoolean(text);
                case PlcDataType.Int8: return sbyte.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.Byte:
                case PlcDataType.UInt8: return byte.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.Int16: return short.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.UInt16: return ushort.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.Int32: return int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.UInt32: return uint.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.Int64: return long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.UInt64: return ulong.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                case PlcDataType.Float: return float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                case PlcDataType.Double: return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                case PlcDataType.String: return text;
                default:
                    throw new NotSupportedException("ADS 不支持写入该数据类型。");
            }
        }

        private static bool ParseBoolean(string text)
        {
            if (bool.TryParse(text, out bool value))
                return value;
            if (text == "1") return true;
            if (text == "0") return false;
            throw new FormatException("布尔值应为 true、false、1 或 0。");
        }
    }
}
