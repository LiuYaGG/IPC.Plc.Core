using System;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Cip
{
    // Logix TIME/DT use microseconds; LTIME uses nanoseconds.
    internal static class CipTemporalCodec
    {
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static long Encode(PlcDataType type, string text)
        {
            if (type == PlcDataType.Time) return PlcTemporal.ToUnits(type, text, 1000m);
            if (type == PlcDataType.LongTime) return PlcTemporal.ToUnits(type, text, 1m);
            if (type == PlcDataType.DateTime)
            {
                uint nanos;
                DateTime seconds = PlcTemporal.ParseTimestamp(text, out nanos);
                if (nanos % 1000 != 0) throw new ArgumentException("Logix DT 精度为微秒。");
                // Input without a zone is UTC, never the PC's local time zone.
                return checked((seconds.Ticks - Epoch.Ticks) / 10 + nanos / 1000);
            }
            throw new ArgumentOutOfRangeException("type");
        }
        public static string Decode(PlcDataType type, long value)
        {
            if (type == PlcDataType.Time) return PlcTemporal.FormatDuration(value * 1000m);
            if (type == PlcDataType.LongTime) return PlcTemporal.FormatDuration(value);
            if (type == PlcDataType.DateTime)
            {
                DateTime date = Epoch.AddTicks(checked(value * 10));
                return PlcTemporal.FormatTimestamp(date, (uint)(date.Ticks % TimeSpan.TicksPerSecond * 100));
            }
            throw new ArgumentOutOfRangeException("type");
        }
    }
}
