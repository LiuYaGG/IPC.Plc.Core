#nullable disable warnings
using System;
using System.Globalization;

namespace IPC.Plc.Communication.Dnp3
{
    /// <summary>指定 DNP3 地址所属的点类型。 Specifies the point group used in a DNP3 address.</summary>
    public enum Dnp3PointType
    {
        /// <summary>单点二进制输入。 Single-bit binary input.</summary>
        Binary,
        /// <summary>双位二进制输入。 Double-bit binary input.</summary>
        DoubleBitBinary,
        /// <summary>模拟量输入。 Analog input.</summary>
        Analog,
        /// <summary>累计计数值。 Accumulated counter value.</summary>
        Counter,
        /// <summary>冻结的计数器快照。 Frozen counter snapshot.</summary>
        FrozenCounter,
        /// <summary>二进制输出。 Binary output.</summary>
        BinaryOutput,
        /// <summary>模拟量输出。 Analog output.</summary>
        AnalogOutput
    }

    /// <summary>由点类型和索引组成的 DNP3 地址。 Identifies a DNP3 point by type and index.</summary>
    public sealed class Dnp3Address
    {
        private Dnp3Address(Dnp3PointType pointType, ushort index)
        {
            PointType = pointType;
            Index = index;
        }

        /// <summary>获取此地址对应的 DNP3 点类型。 Gets the DNP3 point type for this address.</summary>
        public Dnp3PointType PointType { get; }
        /// <summary>获取该点在所属类型中的索引。 Gets the point index within its type.</summary>
        public ushort Index { get; }

        /// <summary>解析由冒号分隔的点类型和索引，例如 Analog:12。 Parses a colon-separated point type and index such as Analog:12.</summary>
        /// <param name="address">采用 PointType:Index 格式的地址。 Address in PointType:Index format.</param>
        public static Dnp3Address Parse(string address)
        {
            string[] parts = (address ?? string.Empty).Trim().Split(':');
            if (parts.Length != 2 || !Enum.TryParse(parts[0], true, out Dnp3PointType pointType) ||
                !ushort.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out ushort index))
                throw new FormatException("DNP3 地址格式应为 PointType:Index，例如 Analog:12。");
            return new Dnp3Address(pointType, index);
        }

        /// <summary>返回 PointType:Index 格式的 DNP3 地址。 Returns the DNP3 address in PointType:Index format.</summary>
        public override string ToString() => PointType + ":" + Index.ToString(CultureInfo.InvariantCulture);
    }
}
