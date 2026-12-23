/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Drivers.Mqtt.Sparkplug
* 项目描述 ：
* 类 名 称 ：SparkplugMetric
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Drivers.Mqtt.Sparkplug
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using System.Globalization;

namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>带有名称或别名、时间戳、类型和值的 Sparkplug B 指标。 Represents a Sparkplug B metric with a name or alias, timestamp, type and value.</summary>
public sealed class SparkplugMetric
{
    /// <summary>创建带有当前 UTC 时间戳的字符串指标。 Creates a string metric timestamped with the current UTC time.</summary>
    public SparkplugMetric()
    {
        Name = string.Empty;
        DataType = SparkplugDataType.String;
        Timestamp = DateTimeOffset.UtcNow;
        Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        TypedProperties = new SparkplugPropertySet();
    }

    /// <summary>获取或设置指标名称。 Gets or sets the metric name.</summary>
    public string Name { get; set; }
    /// <summary>获取或设置用于代替指标名称的数字别名。 Gets or sets the numeric alias used in place of the metric name.</summary>
    public ulong? Alias { get; set; }
    /// <summary>获取或设置指标的采样时间。 Gets or sets the sample time of the metric.</summary>
    public DateTimeOffset Timestamp { get; set; }
    /// <summary>获取或设置指标值的 Sparkplug 类型。 Gets or sets the Sparkplug type of the metric value.</summary>
    public SparkplugDataType DataType { get; set; }
    /// <summary>指示此指标是否为历史样本。 Indicates whether the metric represents a historical sample.</summary>
    public bool IsHistorical { get; set; }
    /// <summary>指示指标是否标记为瞬时数据。 Indicates whether the metric is marked as transient.</summary>
    public bool IsTransient { get; set; }
    /// <summary>指示此值在消息中是否显式标记为空。 Indicates whether the value is explicitly marked as null in the message.</summary>
    public bool IsNull { get; set; }
    /// <summary>获取或设置指标值，其类型由 DataType 指定。 Gets or sets the metric value described by DataType.</summary>
    public object? Value { get; set; }
    /// <summary>获取或设置随指标传输的可选元数据。 Gets or sets optional metadata sent with the metric.</summary>
    public SparkplugMetaData? MetaData { get; set; }
    /// <summary>获取或设置数据集类型指标的表格内容。 Gets or sets the tabular content of a data set metric.</summary>
    public SparkplugDataSet? DataSetValue { get; set; }
    /// <summary>获取或设置模板类型指标的定义或实例。 Gets or sets the definition or instance of a template metric.</summary>
    public SparkplugTemplate? TemplateValue { get; set; }
    /// <summary>获取不区分大小写的字符串属性字典。 Gets the case-insensitive dictionary of string properties.</summary>
    public IDictionary<string, string> Properties { get; }
    /// <summary>获取保留 Sparkplug 类型信息的指标属性集。 Gets the metric properties with their Sparkplug type information.</summary>
    public SparkplugPropertySet TypedProperties { get; }

    /// <summary>创建字符串指标，空引用按空字符串处理。 Creates a string metric, treating a null value as an empty string.</summary>
    /// <param name="name">指标名称。 Metric name.</param>
    /// <param name="value">指标值。 Metric value.</param>
    public static SparkplugMetric String(string name, string value)
    {
        return new SparkplugMetric
        {
            Name = name ?? string.Empty,
            DataType = SparkplugDataType.String,
            Value = value ?? string.Empty
        };
    }

    /// <summary>创建指定名称的布尔指标。 Creates a Boolean metric with the supplied name.</summary>
    /// <param name="name">指标名称。 Metric name.</param>
    /// <param name="value">指标值。 Metric value.</param>
    public static SparkplugMetric Boolean(string name, bool value)
    {
        return new SparkplugMetric
        {
            Name = name ?? string.Empty,
            DataType = SparkplugDataType.Boolean,
            Value = value
        };
    }

    /// <summary>创建有符号 64 位整数指标。 Creates a signed 64-bit integer metric.</summary>
    /// <param name="name">指标名称。 Metric name.</param>
    /// <param name="value">指标值。 Metric value.</param>
    public static SparkplugMetric Int64(string name, long value)
    {
        return new SparkplugMetric
        {
            Name = name ?? string.Empty,
            DataType = SparkplugDataType.Int64,
            Value = value
        };
    }

    /// <summary>创建无符号 64 位整数指标。 Creates an unsigned 64-bit integer metric.</summary>
    /// <param name="name">指标名称。 Metric name.</param>
    /// <param name="value">指标值。 Metric value.</param>
    public static SparkplugMetric UInt64(string name, ulong value)
    {
        return new SparkplugMetric
        {
            Name = name ?? string.Empty,
            DataType = SparkplugDataType.UInt64,
            Value = value
        };
    }

    /// <summary>根据类型名称解析指标文本。无法识别的类型保留为字符串，无效数字转换为零。 Parses metric text by type name. Unknown types remain strings and invalid numbers become zero.</summary>
    /// <param name="name">指标名称。 Metric name.</param>
    /// <param name="dataType">表示指标类型的名称。 Name of the metric type.</param>
    /// <param name="valueText">要按指标类型解析的文本。 Text to parse as the metric type.</param>
    public static SparkplugMetric FromText(string name, string dataType, string valueText)
    {
        string type = string.IsNullOrWhiteSpace(dataType) ? string.Empty : dataType.Trim();
        string value = valueText ?? string.Empty;
        SparkplugMetric metric = new SparkplugMetric { Name = name ?? string.Empty };

        if (type.Equals("Bool", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("Boolean", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("Coil", StringComparison.OrdinalIgnoreCase) ||
            type.Equals("DiscreteInput", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.Boolean;
            metric.Value = value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                           value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                           value.Equals("on", StringComparison.OrdinalIgnoreCase);
            return metric;
        }

        if (type.Equals("Float", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.Float;
            metric.Value = ParseSingle(value);
            return metric;
        }

        if (type.Equals("Double", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.Double;
            metric.Value = ParseDouble(value);
            return metric;
        }

        if (type.Equals("Int16", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.Int16;
            metric.Value = ParseInt32(value);
            return metric;
        }

        if (type.Equals("UInt16", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.UInt16;
            metric.Value = ParseUInt32(value);
            return metric;
        }

        if (type.Equals("Int32", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.Int32;
            metric.Value = ParseInt32(value);
            return metric;
        }

        if (type.Equals("UInt32", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.UInt32;
            metric.Value = ParseUInt32(value);
            return metric;
        }

        if (type.Equals("Int64", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.Int64;
            metric.Value = ParseInt64(value);
            return metric;
        }

        if (type.Equals("UInt64", StringComparison.OrdinalIgnoreCase))
        {
            metric.DataType = SparkplugDataType.UInt64;
            metric.Value = ParseUInt64(value);
            return metric;
        }

        metric.DataType = SparkplugDataType.String;
        metric.Value = value;
        return metric;
    }

    private static int ParseInt32(string value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : 0;
    }

    private static uint ParseUInt32(string value)
    {
        return uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint parsed)
            ? parsed
            : 0U;
    }

    private static long ParseInt64(string value)
    {
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed)
            ? parsed
            : 0L;
    }

    private static ulong ParseUInt64(string value)
    {
        return ulong.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong parsed)
            ? parsed
            : 0UL;
    }

    private static float ParseSingle(string value)
    {
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
            ? parsed
            : 0F;
    }

    private static double ParseDouble(string value)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
            ? parsed
            : 0D;
    }
}
