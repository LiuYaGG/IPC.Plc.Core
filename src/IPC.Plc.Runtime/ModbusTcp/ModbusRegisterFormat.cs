using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.ModbusTcp;

/// <summary>定义每个数值中 16 位寄存器的排列顺序及寄存器内的字节顺序。 Defines the order of 16-bit registers and of bytes within each register for one numeric value.</summary>
public enum ModbusDataFormat
{
    /// <summary>保持寄存器顺序，每个寄存器高字节在前。 Preserves register order with the high byte first in each register.</summary>
    ABCD,
    /// <summary>保持寄存器顺序，交换每个寄存器内的两个字节。 Preserves register order and swaps the two bytes in each register.</summary>
    BADC,
    /// <summary>反转寄存器顺序，保留每个寄存器内的字节顺序。 Reverses register order while preserving the byte order within each register.</summary>
    CDAB,
    /// <summary>反转寄存器顺序，并交换每个寄存器内的两个字节。 Reverses register order and swaps the two bytes in each register.</summary>
    DCBA
}

/// <summary>按数值元素独立转换 Modbus 字序和字节序，读写使用相同变换。 Converts Modbus register and byte order independently for each numeric element using the same transformation for reads and writes.</summary>
public static class ModbusRegisterFormat
{
    /// <summary>按类型宽度重排各数值内部的字节，保持数组元素顺序。 Reorders bytes within each numeric value using its type width while preserving array element order.</summary>
    /// <param name="data">原始寄存器字节。 Raw register bytes.</param>
    /// <param name="type">要转换的数值或数组类型。 Numeric or array type to transform.</param>
    /// <param name="format">寄存器和字节的排列方式。 The register and byte order.</param>
    /// <returns>重排后的字节。ABCD 或无需转换的类型直接返回输入数组。 The reordered bytes. For ABCD or types requiring no conversion, the original array is returned.</returns>
    public static byte[] Transform(byte[] data, PlcDataType type, ModbusDataFormat format)
    {
        ArgumentNullException.ThrowIfNull(data);
        int width = type switch
        {
            PlcDataType.Int16 or PlcDataType.UInt16 or PlcDataType.Int16Array or PlcDataType.UInt16Array => 2,
            PlcDataType.Int32 or PlcDataType.UInt32 or PlcDataType.Float or PlcDataType.Int32Array or PlcDataType.UInt32Array or PlcDataType.FloatArray => 4,
            PlcDataType.Int64 or PlcDataType.UInt64 or PlcDataType.Double or PlcDataType.Int64Array or PlcDataType.UInt64Array or PlcDataType.DoubleArray => 8,
            _ => 0
        };
        // Strings and physical register/coil bit positions have their own layout.
        if (width == 0 || format == ModbusDataFormat.ABCD) return data;
        if (data.Length % width != 0) throw new ArgumentException("Modbus numeric data length does not match its element size.", nameof(data));
        var result = new byte[data.Length];
        bool swapBytes = format is ModbusDataFormat.BADC or ModbusDataFormat.DCBA;
        bool reverseWords = format is ModbusDataFormat.CDAB or ModbusDataFormat.DCBA;
        for (int offset = 0; offset < data.Length; offset += width)
        {
            for (int word = 0; word < width / 2; word++)
            {
                int source = offset + (reverseWords ? width / 2 - word - 1 : word) * 2;
                result[offset + word * 2] = data[source + (swapBytes ? 1 : 0)];
                result[offset + word * 2 + 1] = data[source + (swapBytes ? 0 : 1)];
            }
        }
        return result;
    }
}
