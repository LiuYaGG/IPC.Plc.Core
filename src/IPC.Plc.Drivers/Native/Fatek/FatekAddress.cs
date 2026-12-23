using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Fatek;

internal readonly record struct FatekAddress(string Area, int Base, bool IsBit, int Words, int DigitCount,
    RegisterSpan? Registers = null)
{
    public int Width => IsBit ? 1 : Words * 4;
    public int MaxElementsPerFrame => IsBit ? 256 : 64 / Words;
    public string At(int offset) => (Words == 2 ? "D" : "") + Area +
        (Base + offset * Words).ToString(DigitCount == 4 ? "D4" : "D5", CultureInfo.InvariantCulture);

    public static FatekAddress Parse(string text, PlcDataType type, int count, int offset, bool rawNumbers = false)
    {
        if (count < 1 || offset < 0 || (type != PlcDataType.String && !PlcDataTypeHelper.IsArray(type) && count != 1))
            throw new FormatException("永宏标签的元素数量或偏移无效。");

        var raw = (text ?? "").Trim().ToUpperInvariant();
        int? bitIndex = RegisterSpan.SplitBit(ref raw);
        int firstDigit = 0;
        while (firstDigit < raw.Length && char.IsAsciiLetter(raw[firstDigit])) firstDigit++;
        var area = raw[..firstDigit];
        bool bit = area is "X" or "Y" or "M" or "S" or "T" or "C";
        bool explicitDouble = area is "DR" or "DD" or "DF" or "DRT" or "DRC";
        if (explicitDouble) area = area[1..];
        if (!bit && area is not ("R" or "D" or "F" or "RT" or "RC"))
            throw new FormatException("永宏地址应使用 X、Y、M、S、T、C 触点或 R、D、F、RT、RC 寄存器。");
        if (bitIndex.HasValue && (bit || explicitDouble)) throw new FormatException("仅普通字寄存器地址可指定附加位号。");
        RegisterSpan? registers = bit || explicitDouble ? null : RegisterSpan.Parse(type, count, offset, bitIndex, rawNumbers);
        int words = registers.HasValue ? 1 : type switch
        {
            PlcDataType.Bool or PlcDataType.BoolArray when bit => 1,
            PlcDataType.Int16 or PlcDataType.UInt16 or PlcDataType.Int16Array or PlcDataType.UInt16Array when !bit && !explicitDouble => 1,
            PlcDataType.Int32 or PlcDataType.UInt32 or PlcDataType.Float or
                PlcDataType.Int32Array or PlcDataType.UInt32Array or PlcDataType.FloatArray when !bit => 2,
            _ => throw new FormatException("永宏触点或寄存器不支持该数据类型。")
        };
        int digits = bit || area is "RT" or "RC" ? 4 : 5;
        ReadOnlySpan<char> number = raw.AsSpan(firstDigit);
        if (number.Length > digits || !int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int start) ||
            start + (registers is { } span ? (long)span.Offset + span.Words : ((long)offset + count) * words) >
                (digits == 4 ? 10000 : 65536))
            throw new FormatException("永宏地址或元素范围超出协议允许的范围。");
        return new FatekAddress(area, start, bit, words, digits, registers);
    }
}
