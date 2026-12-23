namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>带有类型和空值标记的 Sparkplug 属性值。 Represents a Sparkplug property value with its type and null flag.</summary>
public sealed class SparkplugPropertyValue
{
    /// <summary>获取或设置属性值的 Sparkplug 类型。 Gets or sets the Sparkplug type of the property value.</summary>
    public SparkplugDataType DataType { get; set; } = SparkplugDataType.String;
    /// <summary>指示此值在消息中是否显式标记为空。 Indicates whether the value is explicitly marked as null in the message.</summary>
    public bool IsNull { get; set; }
    /// <summary>获取或设置属性的实际值。 Gets or sets the underlying property value.</summary>
    public object? Value { get; set; }

    /// <summary>创建字符串属性，传入空引用时设置空值标记。 Creates a string property and sets the null flag for a null reference.</summary>
    /// <param name="value">属性文本，允许为空引用。 Property text, which may be null.</param>
    public static SparkplugPropertyValue String(string? value) => new()
    {
        DataType = SparkplugDataType.String,
        IsNull = value == null,
        Value = value
    };
}

/// <summary>按名称组织带类型的 Sparkplug 属性。 Groups typed Sparkplug properties by name.</summary>
public sealed class SparkplugPropertySet
{
    /// <summary>按不区分大小写的属性名获取带类型的属性值。 Gets typed values keyed by case-insensitive property names.</summary>
    public IDictionary<string, SparkplugPropertyValue> Values { get; } =
        new Dictionary<string, SparkplugPropertyValue>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>按顺序保存多个 Sparkplug 属性集。 Holds an ordered collection of Sparkplug property sets.</summary>
public sealed class SparkplugPropertySetList
{
    /// <summary>获取列表中按顺序存放的属性集。 Gets the property sets in list order.</summary>
    public IList<SparkplugPropertySet> Values { get; } = new List<SparkplugPropertySet>();
}
