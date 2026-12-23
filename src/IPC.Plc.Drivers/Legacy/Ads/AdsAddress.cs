#nullable disable warnings
using System;
using System.Text.RegularExpressions;

namespace IPC.Plc.Communication.Ads
{
    /// <summary>校验 TwinCAT 符号路径并处理数组下标。 Validates TwinCAT symbol paths and adjusts array indices.</summary>
    public static class AdsAddress
    {
        private static readonly Regex SymbolPattern = new Regex(
            @"^\.?[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*|\[-?[0-9]+(?:,-?[0-9]+)*\])*$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>校验 TwinCAT 符号路径并去除首尾空白。 Validates a TwinCAT symbol path and trims surrounding whitespace.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
        public static string Parse(string address)
        {
            string normalized = (address ?? string.Empty).Trim();
            if (normalized.Length > 1024 || !SymbolPattern.IsMatch(normalized))
                throw new FormatException("ADS 标签地址应为 TwinCAT 符号路径，例如 MAIN.Counter 或 MAIN.Values[0]。");
            return normalized;
        }

        /// <summary>将偏移量加到末尾的一维下标，没有下标时追加非零偏移。 Adds the offset to a trailing one-dimensional index or appends a nonzero index if absent.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>已规范化并应用偏移量的符号地址。 Normalized symbol path with the offset applied.</returns>
        public static string WithElementOffset(string address, int elementOffset)
        {
            string normalized = Parse(address);
            if (elementOffset < 0) throw new ArgumentOutOfRangeException(nameof(elementOffset));
            if (elementOffset == 0)
                return normalized;
            Match indexed = Regex.Match(normalized, @"\[(-?[0-9]+)\]$");
            if (indexed.Success)
            {
                int start = int.Parse(indexed.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                int absolute = checked(start + elementOffset);
                return normalized.Substring(0, indexed.Index) + "[" + absolute + "]";
            }
            if (normalized.EndsWith("]", StringComparison.Ordinal))
                throw new NotSupportedException("多维 ADS 数组地址不能再叠加元素偏移，请填写完整下标。");
            return normalized + "[" + elementOffset + "]";
        }
    }
}
