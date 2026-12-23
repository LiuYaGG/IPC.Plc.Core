using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IPC.Plc.Communication.Core
{
    /// <summary>Lossless text conversion for PLC dates and durations. LongTime uses nanoseconds.</summary>
    public static class PlcTemporal
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private const decimal NsPerSecond = 1000000000m;
        private const decimal NsPerDay = 86400m * NsPerSecond;

        public static bool IsTemporal(PlcDataType type)
        {
            return type == PlcDataType.Date || type == PlcDataType.TimeOfDay ||
                type == PlcDataType.DateTime || type == PlcDataType.Time || type == PlcDataType.LongTime;
        }

        // Copies of the connection share their immutable JSON string. Parse it just once
        // across a batch, and let obsolete configurations be collected when reconfigured.
        private static readonly ConditionalWeakTable<string, Settings> SettingsCache = new();

        private sealed class Settings
        {
            public readonly string Cpu;
            public readonly string TimestampFormat = "";
            public readonly bool LogixTime;

            public Settings(string json)
            {
                string cpu = "", profile = "", family = "", plcType = "";
                int firmware = 0;
                if (!string.IsNullOrWhiteSpace(json))
                {
                    using JsonDocument document = JsonDocument.Parse(json);
                    foreach (var property in document.RootElement.EnumerateObject())
                    {
                        switch (property.Name.ToUpperInvariant())
                        {
                            case "CPUTYPE": cpu = property.Value.ToString().Trim(); break;
                            case "CONTROLLERPROFILE": profile = property.Value.ToString().Trim(); break;
                            case "PLCTYPE": plcType = property.Value.ToString().Trim(); break;
                            case "DATETIMEFORMAT": TimestampFormat = property.Value.ToString().Trim().ToUpperInvariant(); break;
                            case "CONTROLLERFAMILY": family = property.Value.ToString().Trim(); break;
                            case "FIRMWAREMAJOR": int.TryParse(property.Value.ToString(), out firmware); break;
                        }
                    }
                }
                Cpu = (cpu.Length == 0 ? profile : cpu).Replace("-", "").Replace(" ", "").ToUpperInvariant();
                // The default CIP profile is Logix. A stale family/firmware pair must
                // not enable Logix timestamps on Micro800 or generic CIP devices.
                LogixTime = (profile.Length == 0 || profile.Equals("Logix", StringComparison.OrdinalIgnoreCase)) &&
                    (plcType.Length == 0 || plcType.Equals("ControlLogix", StringComparison.OrdinalIgnoreCase) ||
                     plcType.Equals("CompactLogix", StringComparison.OrdinalIgnoreCase)) &&
                    firmware is >= 34 and <= 255 && family is "5580" or "5380" or "5480" or "5590";
            }
        }

        private static Settings GetSettings(PlcConnectionOptions? options) =>
            SettingsCache.GetValue(options?.DriverOptionsJson ?? "", static json => new Settings(json));

        /// <summary>Reports whether a temporal scalar is available for the selected controller.</summary>
        public static bool Supports(PlcProtocol protocol, PlcDataType type, PlcConnectionOptions? options)
        {
            if (!IsTemporal(type)) return false;
            if (protocol == PlcProtocol.VirtualPlc) return true;
            if (protocol == PlcProtocol.SiemensS7)
            {
                Settings settings = GetSettings(options);
                string cpu = settings.Cpu;
                if (cpu is not ("" or "AUTO" or "S7300" or "S7400" or "S71200" or "S71500")) return false;
                if (type == PlcDataType.LongTime) return cpu == "S71500";
                if (type != PlcDataType.DateTime) return true;
                return settings.TimestampFormat switch
                {
                    "" or "AUTO" or "DT" => true,
                    "DTL" => cpu is "S71200" or "S71500",
                    _ => false
                };
            }
            if (protocol == PlcProtocol.RockwellCip)
            {
                return GetSettings(options).LogixTime &&
                    type is PlcDataType.Time or PlcDataType.LongTime or PlcDataType.DateTime;
            }
            if (protocol == PlcProtocol.MitsubishiMc) return type == PlcDataType.Time;
            if (protocol == PlcProtocol.OpcUa || protocol == PlcProtocol.OpcDa) return type == PlcDataType.DateTime;
            return false;
        }

        public static void EnsureSupported(PlcProtocol protocol, PlcDataType type, PlcConnectionOptions? options)
        {
            if (IsTemporal(type) && !Supports(protocol, type, options))
                throw new ArgumentException("当前 PLC 型号或驱动不支持 " + type + "，请检查设备型号、时间格式及固件配置。");
        }

        /// <summary>Returns the actual S7 scalar size, including the selected DT or DTL layout.</summary>
        public static int GetS7Size(PlcDataType type, PlcConnectionOptions? options)
        {
            EnsureSupported(PlcProtocol.SiemensS7, type, options);
            if (!IsTemporal(type)) throw new ArgumentOutOfRangeException(nameof(type));
            if (type != PlcDataType.DateTime) return PlcDataTypeHelper.GetElementSize(type);
            Settings settings = GetSettings(options);
            if (settings.TimestampFormat == "DT") return 8;
            if (settings.TimestampFormat == "DTL") return 12;
            return settings.Cpu is "S71200" or "S71500" ? 12 : 8;
        }

        public static string FormatInput(PlcDataType type, object value)
        {
            if (value is DateTime date)
            {
                if (type == PlcDataType.Date) return date.ToString("yyyy-MM-dd", Invariant);
                if (type == PlcDataType.TimeOfDay) return FormatDuration(date.TimeOfDay.Ticks * 100m);
                if (type == PlcDataType.DateTime)
                    return FormatTimestamp(date, (uint)(date.Ticks % TimeSpan.TicksPerSecond * 100));
            }
            if (value is TimeSpan duration && type is PlcDataType.Time or PlcDataType.LongTime or PlcDataType.TimeOfDay)
                return FormatDuration(duration.Ticks * 100m);
#if NET8_0_OR_GREATER
            if (value is DateOnly day && type == PlcDataType.Date) return day.ToString("yyyy-MM-dd", Invariant);
            if (value is TimeOnly time && type == PlcDataType.TimeOfDay) return FormatDuration(time.Ticks * 100m);
#endif
            return Convert.ToString(value, Invariant) ?? string.Empty;
        }

        public static string Normalize(PlcDataType type, string text)
        {
            if (type == PlcDataType.Date) return ParseDate(text).ToString("yyyy-MM-dd", Invariant);
            if (type == PlcDataType.DateTime)
            {
                uint nanos;
                DateTime seconds = ParseTimestamp(text, out nanos);
                return FormatTimestamp(seconds, nanos);
            }
            if (!IsTemporal(type)) throw new ArgumentOutOfRangeException(nameof(type));
            decimal value = ParseDuration(type, text);
            if (type == PlcDataType.LongTime && (value < long.MinValue || value > long.MaxValue))
                throw new ArgumentOutOfRangeException("text", "LongTime 超出 64 位纳秒范围。");
            if (type == PlcDataType.TimeOfDay && (value < 0 || value >= NsPerDay))
                throw new ArgumentOutOfRangeException("text", "当天时间必须在 00:00:00 到 24:00:00 之间。");
            return FormatDuration(value);
        }

        public static DateTime ParseDate(string text)
        {
            return DateTime.ParseExact((text ?? string.Empty).Trim(), "yyyy-MM-dd", Invariant, DateTimeStyles.None);
        }

        public static DateTime ParseTimestamp(string text, out uint nanos)
        {
            Match match = Regex.Match((text ?? string.Empty).Trim(),
                @"^(\d{4}-\d{2}-\d{2})[ T](\d{2}:\d{2}:\d{2})(?:\.(\d{1,9}))?(Z)?$", RegexOptions.IgnoreCase);
            if (!match.Success) throw new FormatException("日期时间格式为 yyyy-MM-dd HH:mm:ss[.fffffffff]，UTC 时间可使用 Z 后缀。");
            DateTime seconds = DateTime.ParseExact(match.Groups[1].Value + " " + match.Groups[2].Value,
                "yyyy-MM-dd HH:mm:ss", Invariant, DateTimeStyles.None);
            nanos = uint.Parse(match.Groups[3].Value.PadRight(9, '0'), Invariant);
            return DateTime.SpecifyKind(seconds, match.Groups[4].Success ? DateTimeKind.Utc : DateTimeKind.Unspecified);
        }

        public static string FormatTimestamp(DateTime seconds, uint nanos)
        {
            if (nanos >= 1000000000) throw new ArgumentOutOfRangeException("nanos");
            return seconds.ToString("yyyy-MM-dd HH:mm:ss", Invariant) + "." + nanos.ToString("D9", Invariant) +
                (seconds.Kind == DateTimeKind.Utc ? "Z" : string.Empty);
        }

        public static DateTime ToOpcDateTime(string text)
        {
            uint nanos;
            DateTime seconds = ParseTimestamp(text, out nanos);
            if (nanos % 100 != 0) throw new ArgumentException("OPC 日期时间精度不能小于 100 纳秒。");
            return seconds.AddTicks(nanos / 100);
        }

        public static string FromOpcDateTime(object value)
        {
            if (!(value is DateTime)) throw new ArgumentException("OPC 节点返回值不是 DateTime 类型。");
            DateTime date = (DateTime)value;
            return FormatTimestamp(date, (uint)(date.Ticks % TimeSpan.TicksPerSecond * 100));
        }

        // Numeric Time/TOD input is milliseconds; numeric LongTime input is nanoseconds.
        public static decimal ParseDuration(PlcDataType type, string text)
        {
            string input = (text ?? string.Empty).Trim();
            decimal number;
            if (decimal.TryParse(input, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, Invariant, out number))
                return IntegralNanoseconds(type == PlcDataType.LongTime ? number : number * 1000000m);
            Match match = Regex.Match(input, @"^(-)?(?:(\d+)\.)?(\d{2}):(\d{2}):(\d{2})(?:\.(\d{1,9}))?$");
            if (!match.Success) throw new FormatException("时长格式为 [-][天.]HH:mm:ss[.fffffffff]；Time 数字单位为毫秒，LongTime 为纳秒。");
            int hours = int.Parse(match.Groups[3].Value, Invariant);
            int minutes = int.Parse(match.Groups[4].Value, Invariant);
            int seconds = int.Parse(match.Groups[5].Value, Invariant);
            if (hours > 23 || minutes > 59 || seconds > 59) throw new FormatException("时分秒超出有效范围。");
            decimal days = match.Groups[2].Success ? decimal.Parse(match.Groups[2].Value, Invariant) : 0;
            decimal result = days * NsPerDay + (hours * 3600m + minutes * 60m + seconds) * NsPerSecond +
                decimal.Parse(match.Groups[6].Value.PadRight(9, '0'), Invariant);
            return match.Groups[1].Success ? -result : result;
        }

        private static decimal IntegralNanoseconds(decimal value)
        {
            if (value != decimal.Truncate(value)) throw new ArgumentException("时间精度不能小于 1 纳秒。");
            return value;
        }

        public static long ToUnits(PlcDataType type, string text, decimal nsPerUnit)
        {
            decimal value = ParseDuration(type, text);
            if (type == PlcDataType.TimeOfDay && (value < 0 || value >= NsPerDay))
                throw new ArgumentOutOfRangeException("text", "当天时间超出有效范围。");
            if (value % nsPerUnit != 0) throw new ArgumentException("输入时间精度超过目标 PLC 类型精度。");
            return checked((long)(value / nsPerUnit));
        }

        public static string FormatDuration(decimal nanoseconds)
        {
            string sign = nanoseconds < 0 ? "-" : string.Empty;
            decimal value = Math.Abs(IntegralNanoseconds(nanoseconds));
            decimal days = decimal.Floor(value / NsPerDay);
            long remainder = (long)(value % NsPerDay);
            long seconds = remainder / 1000000000L;
            return sign + (days == 0 ? string.Empty : days.ToString(Invariant) + ".") +
                (seconds / 3600).ToString("D2", Invariant) + ":" + (seconds / 60 % 60).ToString("D2", Invariant) + ":" +
                (seconds % 60).ToString("D2", Invariant) + "." + (remainder % 1000000000L).ToString("D9", Invariant);
        }

        public static string DefaultText(PlcDataType type)
        {
            if (type == PlcDataType.Date) return "1990-01-01";
            if (type == PlcDataType.DateTime) return "1990-01-01 00:00:00.000000000";
            return "00:00:00.000000000";
        }
    }
}
