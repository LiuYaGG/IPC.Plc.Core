#nullable disable warnings
using System;
using System.Globalization;
using System.IO;

namespace IPC.Plc.Communication.Cip
{
    /// <summary>表示 @Class/Instance/Attribute[/Member] 格式的 CIP 对象地址，各段可用十进制或 0x 十六进制。 Represents a CIP object address in @Class/Instance/Attribute[/Member] format with decimal or 0x hexadecimal segments.</summary>
    public sealed class CipExplicitAddress
    {
        private CipExplicitAddress(uint classId, uint instanceId, uint attributeId, uint? memberId)
        {
            ClassId = classId;
            InstanceId = instanceId;
            AttributeId = attributeId;
            MemberId = memberId;
        }

        /// <summary>获取目标 CIP 对象的类编号。 Gets the target CIP object class identifier.</summary>
        public uint ClassId { get; }
        /// <summary>获取类中的实例编号。 Gets the instance identifier within the class.</summary>
        public uint InstanceId { get; }
        /// <summary>获取要访问的属性编号。 Gets the identifier of the attribute to access.</summary>
        public uint AttributeId { get; }
        /// <summary>获取属性中的成员编号，访问整个属性时为空。 Gets the member identifier within the attribute, or null for the entire attribute.</summary>
        public uint? MemberId { get; }

        /// <summary>检查去除前导空白后的地址是否以 @ 开头。 Checks whether the address starts with @ after leading whitespace is removed.</summary>
        /// <param name="address">以 @ 开头的 CIP 对象地址。 CIP object address starting with @.</param>
        public static bool IsExplicit(string address)
        {
            return !string.IsNullOrWhiteSpace(address) && address.TrimStart().StartsWith("@", StringComparison.Ordinal);
        }

        /// <summary>将 @Class/Instance/Attribute[/Member] 解析为 CIP 对象路径。 Parses @Class/Instance/Attribute[/Member] as a CIP object path.</summary>
        /// <param name="address">以 @ 开头的 CIP 对象地址。 CIP object address starting with @.</param>
        public static CipExplicitAddress Parse(string address)
        {
            string normalized = (address ?? string.Empty).Trim();
            if (!IsExplicit(normalized))
                throw new FormatException("CIP 对象地址必须以 @ 开头。");

            string[] parts = normalized.Substring(1).Split('/');
            if (parts.Length < 3 || parts.Length > 4)
                throw new FormatException("CIP 对象地址格式应为 @Class/Instance/Attribute[/Member]。");

            uint classId = ParseId(parts[0], "Class");
            uint instanceId = ParseId(parts[1], "Instance");
            uint attributeId = ParseId(parts[2], "Attribute");
            uint? memberId = parts.Length == 4 ? ParseId(parts[3], "Member") : null;
            return new CipExplicitAddress(classId, instanceId, attributeId, memberId);
        }

        /// <summary>编码类、实例、属性和可选成员的逻辑路径段，并补齐到字边界。 Encodes the logical class, instance, attribute and optional member segments with word alignment.</summary>
        /// <returns>按逻辑段顺序排列的路径字节。 Path bytes in logical segment order.</returns>
        public byte[] EncodePath()
        {
            using MemoryStream stream = new MemoryStream();
            WriteLogicalSegment(stream, 0x20, 0x21, 0x22, ClassId);
            WriteLogicalSegment(stream, 0x24, 0x25, 0x26, InstanceId);
            WriteLogicalSegment(stream, 0x30, 0x31, 0x32, AttributeId);
            if (MemberId.HasValue)
                WriteLogicalSegment(stream, 0x28, 0x29, 0x2A, MemberId.Value);
            if ((stream.Length & 1) != 0)
                stream.WriteByte(0);
            return stream.ToArray();
        }

        /// <summary>返回以 @ 开头且各段为十进制的对象地址。 Returns the object address with an @ prefix and decimal path segments.</summary>
        public override string ToString()
        {
            string value = "@" + ClassId.ToString(CultureInfo.InvariantCulture) +
                           "/" + InstanceId.ToString(CultureInfo.InvariantCulture) +
                           "/" + AttributeId.ToString(CultureInfo.InvariantCulture);
            return MemberId.HasValue
                ? value + "/" + MemberId.Value.ToString(CultureInfo.InvariantCulture)
                : value;
        }

        private static uint ParseId(string text, string name)
        {
            string normalized = (text ?? string.Empty).Trim();
            NumberStyles style = NumberStyles.None;
            if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(2);
                style = NumberStyles.AllowHexSpecifier;
            }

            if (normalized.Length == 0 ||
                !uint.TryParse(normalized, style, CultureInfo.InvariantCulture, out uint value))
                throw new FormatException("CIP " + name + " 标识无效：" + text);
            return value;
        }

        private static void WriteLogicalSegment(
            Stream stream,
            byte eightBitCode,
            byte sixteenBitCode,
            byte thirtyTwoBitCode,
            uint value)
        {
            if (value <= byte.MaxValue)
            {
                stream.WriteByte(eightBitCode);
                stream.WriteByte((byte)value);
                return;
            }

            if (value <= ushort.MaxValue)
            {
                stream.WriteByte(sixteenBitCode);
                stream.WriteByte(0);
                CipPath.WriteUInt16(stream, (ushort)value);
                return;
            }

            stream.WriteByte(thirtyTwoBitCode);
            stream.WriteByte(0);
            CipPath.WriteUInt32(stream, value);
        }
    }
}
