using System;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.SiemensS7
{
    internal static class S7TemporalCodec
    {
        private static readonly DateTime Epoch = new DateTime(1990, 1, 1);

        public static byte[] Encode(PlcDataType type, string text, PlcConnectionOptions? options)
        {
            byte[] data = new byte[PlcTemporal.GetS7Size(type, options)];
            switch (type)
            {
                case PlcDataType.Date:
                    Write(data, 0, checked((ushort)(PlcTemporal.ParseDate(text) - Epoch).Days), 2);
                    break;
                case PlcDataType.Time:
                    Write(data, 0, unchecked((uint)checked((int)PlcTemporal.ToUnits(type, text, 1000000m))), 4);
                    break;
                case PlcDataType.TimeOfDay:
                    Write(data, 0, checked((uint)PlcTemporal.ToUnits(type, text, 1000000m)), 4);
                    break;
                case PlcDataType.LongTime:
                    Write(data, 0, unchecked((ulong)PlcTemporal.ToUnits(type, text, 1m)), 8);
                    break;
                case PlcDataType.DateTime:
                    uint nanos;
                    DateTime date = PlcTemporal.ParseTimestamp(text, out nanos);
                    if (date.Kind != DateTimeKind.Unspecified)
                        throw new ArgumentException("S7 日期时间没有时区，请输入不带 Z 的 PLC 本地时间。");
                    if (data.Length == 12)
                    {
                        CheckDtlRange(date, nanos);
                        Write(data, 0, (ulong)date.Year, 2);
                        data[2] = (byte)date.Month; data[3] = (byte)date.Day; data[4] = (byte)((int)date.DayOfWeek + 1);
                        data[5] = (byte)date.Hour; data[6] = (byte)date.Minute; data[7] = (byte)date.Second;
                        Write(data, 8, nanos, 4);
                    }
                    else
                    {
                        if (date.Year < 1990 || date.Year > 2089) throw new ArgumentOutOfRangeException("text", "DT 年份范围为 1990 到 2089。");
                        if (nanos % 1000000 != 0) throw new ArgumentException("S7 DT 的精度为毫秒。");
                        data[0] = Bcd(date.Year % 100); data[1] = Bcd(date.Month); data[2] = Bcd(date.Day);
                        data[3] = Bcd(date.Hour); data[4] = Bcd(date.Minute); data[5] = Bcd(date.Second);
                        int ms = (int)(nanos / 1000000);
                        data[6] = Bcd(ms / 10); data[7] = (byte)((ms % 10 << 4) | ((int)date.DayOfWeek + 1));
                    }
                    break;
            }
            return data;
        }

        public static string Decode(PlcDataType type, byte[] data, PlcConnectionOptions? options)
        {
            int size = PlcTemporal.GetS7Size(type, options);
            if (data == null || data.Length < size) throw new ArgumentException("PLC 返回的时间数据长度不足。");
            switch (type)
            {
                case PlcDataType.Date: return Epoch.AddDays(Read(data, 0, 2)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                case PlcDataType.Time: return PlcTemporal.FormatDuration(unchecked((int)Read(data, 0, 4)) * 1000000m);
                case PlcDataType.LongTime: return PlcTemporal.FormatDuration(unchecked((long)Read(data, 0, 8)));
                case PlcDataType.TimeOfDay:
                    uint ms = (uint)Read(data, 0, 4);
                    if (ms >= 86400000) throw new ArgumentException("PLC 当天时间超出 24 小时。");
                    return PlcTemporal.FormatDuration(ms * 1000000m);
                case PlcDataType.DateTime:
                    DateTime date;
                    uint nanos;
                    if (size == 12)
                    {
                        date = new DateTime((int)Read(data, 0, 2), data[2], data[3], data[5], data[6], data[7]);
                        nanos = (uint)Read(data, 8, 4);
                        CheckDtlRange(date, nanos);
                    }
                    else
                    {
                        int year = Unbcd(data[0]);
                        date = new DateTime(year >= 90 ? 1900 + year : 2000 + year,
                            Unbcd(data[1]), Unbcd(data[2]), Unbcd(data[3]), Unbcd(data[4]), Unbcd(data[5]));
                        if ((data[7] >> 4) > 9) throw new ArgumentException("DT 毫秒 BCD 无效。");
                        nanos = (uint)(Unbcd(data[6]) * 10 + (data[7] >> 4)) * 1000000;
                    }
                    return PlcTemporal.FormatTimestamp(date, nanos);
                default: throw new ArgumentOutOfRangeException("type");
            }
        }

        private static void CheckDtlRange(DateTime date, uint nanos)
        {
            DateTime maximum = new DateTime(2262, 4, 11, 23, 47, 16);
            if (date.Year < 1970 || date > maximum || (date == maximum && nanos > 854775807))
                throw new ArgumentOutOfRangeException(nameof(date), "DTL 超出 PLC 有效日期范围。");
        }

        private static byte Bcd(int value) { return (byte)((value / 10 << 4) | value % 10); }
        private static int Unbcd(byte value)
        {
            if ((value >> 4) > 9 || (value & 15) > 9) throw new ArgumentException("PLC 日期时间 BCD 无效。");
            return (value >> 4) * 10 + (value & 15);
        }
        private static ulong Read(byte[] data, int offset, int size)
        {
            ulong value = 0;
            for (int i = 0; i < size; i++) value = (value << 8) | data[offset + i];
            return value;
        }
        private static void Write(byte[] data, int offset, ulong value, int size)
        {
            for (int i = size - 1; i >= 0; i--) { data[offset + i] = (byte)value; value >>= 8; }
        }
    }
}
