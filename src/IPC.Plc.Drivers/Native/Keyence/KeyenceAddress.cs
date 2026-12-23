using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Keyence;

internal sealed record KeyenceAddress(string Area, int Position, string Format, int Width, int EndPosition,
    RegisterSpan? Registers = null)
{
    public int MaxElementsPerCommand => 256 / Width;
    public int FieldCount => (EndPosition - Position) / Width;
    private static bool IsHex(string area) => area is "B" or "VB" or "W";
    public string WireAddress(int position)
    {
        // R100 follows R15. Relay addresses are channel + two decimal bit digits.
        int number = Area is "R" or "MR" or "LR" or "CR" ? position / 16 * 100 + position % 16 : position;
        return Area + number.ToString(IsHex(Area) ? "X" : "0", CultureInfo.InvariantCulture) + Format;
    }

    public static KeyenceAddress Parse(string address, PlcDataType type, int count, int offset, bool rawNumbers = false)
    {
        string text = (address ?? string.Empty).Trim().ToUpperInvariant();
        int? bit = RegisterSpan.SplitBit(ref text);
        // Hexadecimal addresses can start with a letter, e.g. VBFF or WA0.
        int index = text.StartsWith("VB", StringComparison.Ordinal) ? 2 :
            text.Length > 0 && text[0] is 'B' or 'W' ? 1 : 0;
        if (index == 0)
            while (index < text.Length && text[index] is >= 'A' and <= 'Z') index++;
        string area = text[..index];
        int max = area switch
        {
            "R" => 1999 * 16 + 15,
            "MR" => 3999 * 16 + 15,
            "LR" => 999 * 16 + 15,
            "CR" => 89 * 16 + 15,
            "B" or "W" => 0x7fff,
            "VB" => 0xf9ff,
            "DM" or "EM" => 65534,
            "FM" => 32767,
            "ZF" => 524287,
            "TM" => 511,
            "CM" => 8999,
            "VM" => 589823,
            _ => throw new ArgumentException("不支持的 KV 地址区域。")
        };
        var style = IsHex(area) ? NumberStyles.AllowHexSpecifier : NumberStyles.None;
        if (!int.TryParse(text.Substring(index), style, CultureInfo.InvariantCulture, out int number) || number < 0)
            throw new ArgumentException("无效的 KV 地址编号。");
        if (count < 1 || offset < 0 || (!PlcDataTypeHelper.IsArray(type) &&
            (offset != 0 || type != PlcDataType.String && count != 1)))
            throw new ArgumentException("KV 元素数量或偏移无效。");

        bool channel = area is "R" or "MR" or "LR" or "CR";
        bool relay = channel || area is "B" or "VB";
        if (relay && (bit.HasValue || type is not (PlcDataType.Bool or PlcDataType.BoolArray)))
            throw new ArgumentException("KV 继电器地址仅支持布尔类型，不能附加位号。");
        if (channel && number % 100 > 15) throw new ArgumentException("KV 继电器地址的末两位应为 00～15。");
        RegisterSpan? registers = relay ? null : RegisterSpan.Parse(type, count, offset, bit, rawNumbers);
        string format = registers.HasValue ? ".U" : type switch
        {
            PlcDataType.Bool or PlcDataType.BoolArray => "",
            PlcDataType.Int16 or PlcDataType.Int16Array => ".S",
            PlcDataType.UInt16 or PlcDataType.UInt16Array => ".U",
            PlcDataType.Int32 or PlcDataType.Int32Array => ".L",
            PlcDataType.UInt32 or PlcDataType.UInt32Array or PlcDataType.Float or PlcDataType.FloatArray => ".D",
            _ => throw new ArgumentException("不支持的 KV 数据类型。")
        };
        int width = format is ".D" or ".L" ? 2 : 1;
        long origin = channel ? number / 100 * 16 + number % 100 : number;
        long start = origin + (registers?.Offset ?? (long)offset * width);
        long end = start + (registers?.Words ?? (long)count * width);
        if (end > max + 1) throw new ArgumentException("KV 地址、偏移或读取范围超过该设备区间。");
        return new KeyenceAddress(area, (int)start, format, width, (int)end, registers);
    }
}
