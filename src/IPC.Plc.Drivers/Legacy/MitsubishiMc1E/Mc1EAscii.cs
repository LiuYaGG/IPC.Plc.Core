using System.Globalization;
using System.Text;
using IPC.Plc.Communication.MitsubishiMc;

namespace IPC.Plc.Communication.MitsubishiMc1E;

// ASCII 1E uses hexadecimal fields, including the device number. Bit values are
// sent in pairs of characters, with a trailing '0' when the count is odd.
internal static class Mc1EAscii
{
    public static byte[] BuildRequest(byte command, Mc1EAddress address, int points, byte[]? data)
    {
        // D, X, M etc. use their letter followed by a space. TN and CN are two letters.
        var name = address.DeviceName;
        var frame = new StringBuilder(24 + points * 4);
        frame.Append(command.ToString("X2", CultureInfo.InvariantCulture)).Append("FF000A")
             .Append(((int)name[0]).ToString("X2", CultureInfo.InvariantCulture))
             .Append(((int)(name.Length == 1 ? ' ' : name[1])).ToString("X2", CultureInfo.InvariantCulture))
             .Append(address.DeviceNumber.ToString("X8", CultureInfo.InvariantCulture))
             .Append(points.ToString("X2", CultureInfo.InvariantCulture)).Append("00");
        if (data != null)
        {
            if (command == 0x02)
            {
                foreach (byte bits in data)
                    frame.Append((bits & 0x10) != 0 ? '1' : '0').Append((bits & 1) != 0 ? '1' : '0');
            }
            else
            {
                for (int i = 0; i < data.Length; i += 2)
                    frame.Append((data[i] | data[i + 1] << 8).ToString("X4", CultureInfo.InvariantCulture));
            }
        }
        return Encoding.ASCII.GetBytes(frame.ToString());
    }

    public static byte ReadHexByte(byte[] frame, int offset) =>
        (byte)((Nibble(frame[offset]) << 4) | Nibble(frame[offset + 1]));

    private static int Nibble(byte value)
    {
        if (value >= '0' && value <= '9') return value - '0';
        if (value >= 'A' && value <= 'F') return value - 'A' + 10;
        if (value >= 'a' && value <= 'f') return value - 'a' + 10;
        throw McProtocolErrors.Frame("Invalid hexadecimal digit in MC 1E ASCII response.");
    }

    public static byte[] Decode(byte[] payload, bool bits)
    {
        var data = new byte[payload.Length / 2];
        if (bits)
        {
            for (int i = 0; i < payload.Length; i++)
            {
                if (payload[i] == '1') data[i / 2] |= (byte)((i & 1) == 0 ? 0x10 : 1);
                else if (payload[i] != '0') throw McProtocolErrors.Frame("Invalid MC 1E ASCII bit value.");
            }
        }
        else
        {
            // The wire has the high byte first in each word. McDataCodec uses low byte first.
            for (int i = 0; i < payload.Length; i += 4)
            {
                data[i / 2] = ReadHexByte(payload, i + 2);
                data[i / 2 + 1] = ReadHexByte(payload, i);
            }
        }
        return data;
    }
}
