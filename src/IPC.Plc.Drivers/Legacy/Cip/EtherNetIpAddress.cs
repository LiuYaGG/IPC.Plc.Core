#nullable disable warnings
using System;
using System.Globalization;

namespace IPC.Plc.Communication.Cip
{
    /// <summary>支持 EtherNet/IP 标准对象路径 @Class/Instance/Attribute[/Member]，以及指向类 0x04、属性 3 的简写 Assembly:Instance[:Member]。 Supports standard EtherNet/IP paths @Class/Instance/Attribute[/Member] and the Assembly:Instance[:Member] shorthand for class 0x04, attribute 3.</summary>
    public static class EtherNetIpAddress
    {
        /// <summary>将显式路径或 Assembly 简写转换为十进制 CIP 对象地址。 Converts an explicit path or Assembly shorthand to a decimal CIP object address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        public static string Normalize(string address)
        {
            string normalized = (address ?? string.Empty).Trim();
            if (CipExplicitAddress.IsExplicit(normalized))
                return CipExplicitAddress.Parse(normalized).ToString();

            string[] parts = normalized.Split(':', StringSplitOptions.TrimEntries);
            if (parts.Length is 2 or 3 &&
                (parts[0].Equals("Assembly", StringComparison.OrdinalIgnoreCase) ||
                 parts[0].Equals("InputAssembly", StringComparison.OrdinalIgnoreCase) ||
                 parts[0].Equals("OutputAssembly", StringComparison.OrdinalIgnoreCase) ||
                 parts[0].Equals("ConfigAssembly", StringComparison.OrdinalIgnoreCase)))
            {
                uint instance = ParseId(parts[1], "Assembly Instance");
                string result = "@4/" + instance.ToString(CultureInfo.InvariantCulture) + "/3";
                if (parts.Length == 3)
                    result += "/" + ParseId(parts[2], "Assembly Member").ToString(CultureInfo.InvariantCulture);
                return result;
            }

            throw new FormatException(
                "EtherNet/IP 地址应为 @Class/Instance/Attribute[/Member] 或 Assembly:Instance[:Member]。");
        }

        private static uint ParseId(string text, string name)
        {
            string token = (text ?? string.Empty).Trim();
            NumberStyles style = NumberStyles.None;
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                token = token.Substring(2);
                style = NumberStyles.AllowHexSpecifier;
            }

            if (token.Length == 0 || !uint.TryParse(token, style, CultureInfo.InvariantCulture, out uint value))
                throw new FormatException(name + " 无效：" + text);
            return value;
        }
    }
}
