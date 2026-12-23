#nullable disable warnings
using System;
using System.Text.RegularExpressions;

namespace IPC.Plc.Communication.Snmp
{
    /// <summary>校验并规范化 SNMP 数字对象标识符。 Validates and normalizes numeric SNMP object identifiers.</summary>
    public static class SnmpAddress
    {
        private static readonly Regex OidPattern = new Regex(@"^\.?[0-9]+(?:\.[0-9]+)+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>校验数字 OID，并移除可选的前导点。 Validates a numeric OID and removes the optional leading dot.</summary>
        /// <param name="address">点分十进制 OID。 Numeric OID in dotted decimal notation.</param>
        public static string Parse(string address)
        {
            string normalized = (address ?? string.Empty).Trim();
            if (!OidPattern.IsMatch(normalized))
                throw new FormatException("SNMP 标签地址应为数字 OID，例如 1.3.6.1.2.1.1.3.0。");
            return normalized[0] == '.' ? normalized.Substring(1) : normalized;
        }
    }
}
