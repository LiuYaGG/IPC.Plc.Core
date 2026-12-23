using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace IPC.Plc.Communication.Core
{
    /// <summary>在 PLC 日期、时长与文本之间进行无损转换，LongTime 采用纳秒。 Converts PLC dates and durations to and from text without loss. LongTime uses nanoseconds.</summary>
    public static class PlcTemporal
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private const decimal NsPerSecond = 1000000000m;
        private const decimal NsPerDay = 86400m * NsPerSecond;

        /// <summary>判断类型是否为日期、当天时间、日期时间、长时长或时长。 Checks for Date, TimeOfDay, DateTime, LongTime or Time.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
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

        /// <summary>按协议、控制器型号及格式配置判断是否支持指定时间标量。 Checks temporal scalar support for the selected protocol, controller model and format.</summary>
        /// <param name="protocol">目标设备的通信协议。 Communication protocol of the target device.</param>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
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

        /// <summary>遇到当前配置不支持的时间类型时抛出异常，其他类型不受影响。 Throws for unsupported temporal types and leaves other types unchanged.</summary>
        /// <param name="protocol">目标设备的通信协议。 Communication protocol of the target device.</param>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
        public static void EnsureSupported(PlcProtocol protocol, PlcDataType type, PlcConnectionOptions? options)
        {
            if (IsTemporal(type) && !Supports(protocol, type, options))
                throw new ArgumentException("当前 PLC 型号或驱动不支持 " + type + "，请检查设备型号、时间格式及固件配置。");
        }

        /// <summary>返回 S7 时间标量的实际字节数，日期时间按 DT 取 8 字节或按 DTL 取 12 字节。 Returns the S7 temporal scalar size in bytes, using 8 for DT timestamps and 12 for DTL.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
        /// <returns>实际占用的字节数。 Number of bytes occupied on the device.</returns>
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

        /// <summary>按目标类型把日期或时长对象转换为区域设置无关的输入文本。 Formats date or duration objects as culture-independent input for the target type.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="value">要转换的日期、时间或时长。 Date, time or duration to convert.</param>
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

        /// <summary>校验并规范化时间文本，限制当天时间在一天内，LongTime 在有符号 64 位纳秒范围内。 Validates and normalizes temporal text, limiting TimeOfDay to one day and LongTime to signed 64-bit nanoseconds.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="text">要解析的时间文本。 Temporal text to parse.</param>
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

        /// <summary>按 yyyy-MM-dd 格式解析日期。 Parses a calendar date in yyyy-MM-dd format.</summary>
        /// <param name="text">要解析的时间文本。 Temporal text to parse.</param>
        public static DateTime ParseDate(string text)
        {
            return DateTime.ParseExact((text ?? string.Empty).Trim(), "yyyy-MM-dd", Invariant, DateTimeStyles.None);
        }

        /// <summary>解析时间戳并单独返回秒内纳秒数。带 Z 后缀时标记为 UTC。 Parses a timestamp and separates the fractional nanoseconds. A trailing Z marks UTC.</summary>
        /// <param name="text">格式为 yyyy-MM-dd HH:mm:ss[.fffffffff] 的时间戳，可附加 Z。 Timestamp in yyyy-MM-dd HH:mm:ss[.fffffffff] format with an optional trailing Z.</param>
        /// <param name="nanos">返回秒内的纳秒数，范围为 0 至 999999999。 Receives the fractional second in nanoseconds from 0 through 999999999.</param>
        /// <returns>仅含整秒的时间戳，小数部分通过 nanos 返回。 Whole-second timestamp with the fractional part returned in nanos.</returns>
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

        /// <summary>按九位小数格式化时间戳，UTC 值附加 Z 后缀。 Formats a timestamp with nine fractional digits and appends Z for UTC values.</summary>
        /// <param name="seconds">提供日期和整秒部分的时间戳。 Timestamp supplying the date and whole seconds.</param>
        /// <param name="nanos">秒内纳秒数，范围为 0 至 999999999。 Fractional second in nanoseconds from 0 through 999999999.</param>
        public static string FormatTimestamp(DateTime seconds, uint nanos)
        {
            if (nanos >= 1000000000) throw new ArgumentOutOfRangeException("nanos");
            return seconds.ToString("yyyy-MM-dd HH:mm:ss", Invariant) + "." + nanos.ToString("D9", Invariant) +
                (seconds.Kind == DateTimeKind.Utc ? "Z" : string.Empty);
        }

        /// <summary>转换为 OPC 时间戳，无法精确表示为 100 纳秒整数倍时拒绝转换。 Converts to an OPC timestamp and rejects values that cannot be represented exactly in 100 ns ticks.</summary>
        /// <param name="text">要解析的时间文本。 Temporal text to parse.</param>
        public static DateTime ToOpcDateTime(string text)
        {
            uint nanos;
            DateTime seconds = ParseTimestamp(text, out nanos);
            if (nanos % 100 != 0) throw new ArgumentException("OPC 日期时间精度不能小于 100 纳秒。");
            return seconds.AddTicks(nanos / 100);
        }

        /// <summary>将 OPC 返回的 DateTime 转换为九位小数的时间戳文本。 Formats an OPC DateTime as a timestamp with nine fractional digits.</summary>
        /// <param name="value">OPC 节点返回的 DateTime 实例。 DateTime instance from the OPC node.</param>
        public static string FromOpcDateTime(object value)
        {
            if (!(value is DateTime)) throw new ArgumentException("OPC 节点返回值不是 DateTime 类型。");
            DateTime date = (DateTime)value;
            return FormatTimestamp(date, (uint)(date.Ticks % TimeSpan.TicksPerSecond * 100));
        }

        // Numeric Time/TOD input is milliseconds; numeric LongTime input is nanoseconds.
        /// <summary>将时长解析为整数纳秒，数字形式的 LongTime 使用纳秒，Time 和 TimeOfDay 使用毫秒。 Parses whole nanoseconds. Numeric LongTime input is in nanoseconds, while Time and TimeOfDay use milliseconds.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="text">数值或 [-][天.]HH:mm:ss[.fffffffff] 格式的时长。 Numeric value or duration in [-][days.]HH:mm:ss[.fffffffff] format.</param>
        /// <returns>以整数纳秒表示的时长。 Duration in whole nanoseconds.</returns>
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

        /// <summary>将时长精确换算为指定的 PLC 时间单位，不能整除时拒绝转换。 Converts a duration to whole PLC units and rejects inexact conversions.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        /// <param name="text">要解析的时间文本。 Temporal text to parse.</param>
        /// <param name="nsPerUnit">每个目标时间单位对应的纳秒数。 Nanoseconds per target time unit.</param>
        /// <returns>目标单位的有符号整数计数。 Signed whole count of target units.</returns>
        public static long ToUnits(PlcDataType type, string text, decimal nsPerUnit)
        {
            decimal value = ParseDuration(type, text);
            if (type == PlcDataType.TimeOfDay && (value < 0 || value >= NsPerDay))
                throw new ArgumentOutOfRangeException("text", "当天时间超出有效范围。");
            if (value % nsPerUnit != 0) throw new ArgumentException("输入时间精度超过目标 PLC 类型精度。");
            return checked((long)(value / nsPerUnit));
        }

        /// <summary>将整数纳秒格式化为带九位小数的时长，按需包含负号和天数。 Formats whole nanoseconds as a duration with nine fractional digits, an optional minus sign and optional days.</summary>
        /// <param name="nanoseconds">以整数纳秒表示的时长，可为负数。 Signed duration in whole nanoseconds.</param>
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

        /// <summary>日期默认为 1990-01-01，时间和时长默认为零。 Uses 1990-01-01 as the default date and zero for time and duration components.</summary>
        /// <param name="type">标签数据类型。 Tag data type.</param>
        public static string DefaultText(PlcDataType type)
        {
            if (type == PlcDataType.Date) return "1990-01-01";
            if (type == PlcDataType.DateTime) return "1990-01-01 00:00:00.000000000";
            return "00:00:00.000000000";
        }
    }
}
