#nullable disable warnings
using System;
using System.IO;
using System.Text;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Cip
{
    /// <summary>编解码 CIP 显式消息中的对象属性值。 Encodes and decodes CIP object attributes in explicit messages.</summary>
    public static class CipExplicitDataCodec
    {
        /// <summary>从 CIP 属性响应中解码指定范围的元素。 Decodes the requested element range from a CIP attribute response.</summary>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="data">要解码的原始数据。 Raw data to decode.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public static PlcReadResult Decode(
            PlcDataType dataType,
            byte[] data,
            int elementCount,
            int elementOffset)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (elementCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(elementCount));
            if (elementOffset < 0)
                throw new ArgumentOutOfRangeException(nameof(elementOffset));
            PlcTemporal.EnsureSupported(PlcProtocol.EtherNetIp, dataType, null);

            if (dataType == PlcDataType.String)
            {
                if (elementOffset != 0)
                    throw new ArgumentException("CIP 字符串属性不支持元素偏移。", nameof(elementOffset));
                return DecodeString(data);
            }

            ushort typeCode = CipTypeCodes.FromPlcDataType(dataType);
            int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
            int elementSize = PlcDataTypeHelper.GetElementSize(dataType);
            int byteOffset = checked(elementOffset * elementSize);
            int byteCount = checked(count * elementSize);
            if (byteOffset > data.Length || data.Length - byteOffset < byteCount)
                throw new InvalidOperationException("CIP 属性返回的数据长度不足，无法按配置的数据类型解码。");

            byte[] selected = new byte[byteCount];
            Buffer.BlockCopy(data, byteOffset, selected, 0, byteCount);
            object value = CipDataCodec.Decode(dataType, typeCode, selected, count);
            return new PlcReadResult(typeCode, CipTypeCodes.ToName(typeCode), value);
        }

        /// <summary>为 Set_Attribute_Single 编码完整属性，偏移量必须为零。 Encodes an entire attribute for Set_Attribute_Single. The offset must be zero.</summary>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">完整属性写入必须传 0。 Must be zero for a full attribute write.</param>
        public static byte[] Encode(PlcDataType dataType, string valueText, int elementOffset)
        {
            PlcTemporal.EnsureSupported(PlcProtocol.EtherNetIp, dataType, null);
            if (elementOffset != 0)
                throw new ArgumentException("Set_Attribute_Single 只能写入完整属性，元素偏移必须为 0。", nameof(elementOffset));

            if (dataType != PlcDataType.String)
                return CipDataCodec.Encode(dataType, valueText);

            byte[] text = Encoding.UTF8.GetBytes(valueText ?? string.Empty);
            if (text.Length > ushort.MaxValue)
                throw new ArgumentException("CIP STRING 长度不能超过 65535 字节。", nameof(valueText));

            using MemoryStream stream = new MemoryStream();
            CipPath.WriteUInt16(stream, (ushort)text.Length);
            stream.Write(text, 0, text.Length);
            return stream.ToArray();
        }

        private static PlcReadResult DecodeString(byte[] data)
        {
            if (data.Length == 0)
                return new PlcReadResult(CipTypeCodes.String, "STRING", string.Empty);

            int length;
            int offset;
            ushort typeCode;
            if (data.Length >= 2)
            {
                int longLength = data[0] | (data[1] << 8);
                if (longLength <= data.Length - 2)
                {
                    length = longLength;
                    offset = 2;
                    typeCode = CipTypeCodes.String;
                }
                else
                {
                    length = data[0];
                    offset = 1;
                    typeCode = CipTypeCodes.ShortString;
                }
            }
            else
            {
                length = data[0];
                offset = 1;
                typeCode = CipTypeCodes.ShortString;
            }

            if (length > data.Length - offset)
                throw new InvalidOperationException("CIP 字符串属性的长度字段无效。");
            string value = Encoding.UTF8.GetString(data, offset, length).TrimEnd('\0');
            return new PlcReadResult(typeCode, CipTypeCodes.ToName(typeCode), value);
        }
    }
}
