using System.Globalization;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.ModbusTcp;

// Explicit prefixes preserve the meaning of an existing unqualified Modbus D0 or R0.
internal static class ModbusNativeAddress
{
    public static ModbusAddress Parse(string address, PlcDataType type)
    {
        int start = address.IndexOf(':') + 1;
        if (start <= 1 || start + 1 >= address.Length) throw Invalid();
        string model = address.Substring(0, start - 1);
        char area = address[start];
        string number = address.Substring(start + 1);
        int dot = number.IndexOf('.');
        int bit = -1;
        if (dot >= 0)
        {
            if (area is not ('D' or 'R') || type is not (PlcDataType.Bool or PlcDataType.BoolArray) ||
                !int.TryParse(number.Substring(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out bit) ||
                bit > 15) throw Invalid();
            number = number.Substring(0, dot);
        }
        if (number.Length == 0) throw Invalid();
        int radix = area is 'X' or 'Y' ? 8 : 10;
        int index = 0;
        foreach (var digit in number)
        {
            if (digit < '0' || digit - '0' >= radix) throw Invalid();
            index = index * radix + (digit - '0');
            if (index > ushort.MaxValue) throw Invalid();
        }

        // DVP, H5U and XD/XL have discontinuous mappings. A range must stay in one segment.
        (ModbusArea kind, int offset, int limit) = (model, area) switch
        {
            ("DVP", 'D') when index <= 4095 => (ModbusArea.HoldingRegister, 0x1000 + index, 0x1FFF),
            ("DVP", 'D') when index <= 11999 => (ModbusArea.HoldingRegister, 0x9000 + (index - 4096), 0xAEDF),
            ("DVP", 'M') when index <= 1535 => (ModbusArea.Coil, 0x0800 + index, 0x0DFF),
            ("DVP", 'M') when index <= 4095 => (ModbusArea.Coil, 0xB000 + (index - 1536), 0xB9FF),
            ("DVP", 'X') when index <= 255 => (ModbusArea.DiscreteInput, 0x0400 + index, 0x04FF),
            ("DVP", 'Y') when index <= 255 => (ModbusArea.Coil, 0x0500 + index, 0x05FF),
            ("DVP", 'S') when index <= 1023 => (ModbusArea.Coil, index, 0x03FF),
            ("H5U", 'D') when index <= 7999 => (ModbusArea.HoldingRegister, index, 0x1F3F),
            ("H5U", 'R') when index <= 32767 => (ModbusArea.HoldingRegister, 0x3000 + index, 0xAFFF),
            ("H5U", 'M') when index <= 7999 => (ModbusArea.Coil, index, 0x1F3F),
            ("H5U", 'B') when index <= 32767 => (ModbusArea.Coil, 0x3000 + index, 0xAFFF),
            ("H5U", 'S') when index <= 4095 => (ModbusArea.Coil, 0xE000 + index, 0xEFFF),
            ("H5U", 'X') when index <= 1023 => (ModbusArea.DiscreteInput, 0xF800 + index, 0xFBFF),
            ("H5U", 'Y') when index <= 1023 => (ModbusArea.Coil, 0xFC00 + index, 0xFFFF),
            ("XINJE", 'D') when index <= 7999 => (ModbusArea.HoldingRegister, index, 0x1F3F),
            ("XINJE", 'M') when index <= 7999 => (ModbusArea.Coil, index, 0x1F3F),
            ("XINJE", 'Y') when index <= 63 => (ModbusArea.Coil, 0x6000 + index, 0x603F),
            ("XINJE", 'S') when index <= 1023 => (ModbusArea.Coil, 0x7000 + index, 0x73FF),
            _ => throw Invalid()
        };
        return new ModbusAddress(kind, offset, bit, limit);

        FormatException Invalid() => new FormatException("无效的 Modbus 厂商地址 " + address);
    }
}
