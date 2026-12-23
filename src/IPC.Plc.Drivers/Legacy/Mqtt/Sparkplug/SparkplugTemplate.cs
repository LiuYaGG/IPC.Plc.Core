namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>定义 Sparkplug 模板或描述其具体实例。 Defines a Sparkplug template or describes an instance of it.</summary>
public sealed class SparkplugTemplate
{
    /// <summary>获取或设置模板版本。 Gets or sets the template version.</summary>
    public string Version { get; set; } = string.Empty;
    /// <summary>获取或设置模板实例所引用的定义名称。 Gets or sets the definition name referenced by a template instance.</summary>
    public string TemplateReference { get; set; } = string.Empty;
    /// <summary>指示此对象是否声明模板定义。 Indicates whether this object declares a template definition.</summary>
    public bool IsDefinition { get; set; }
    /// <summary>获取组成模板的指标集合。 Gets the metrics that make up the template.</summary>
    public IList<SparkplugMetric> Metrics { get; } = new List<SparkplugMetric>();
    /// <summary>获取模板参数列表。 Gets the list of template parameters.</summary>
    public IList<SparkplugTemplateParameter> Parameters { get; } = new List<SparkplugTemplateParameter>();
}

/// <summary>表示 Sparkplug 模板中的一个命名参数。 Represents a named Sparkplug template parameter.</summary>
public sealed class SparkplugTemplateParameter
{
    /// <summary>获取或设置模板参数名称。 Gets or sets the template parameter name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>获取或设置模板参数的 Sparkplug 类型。 Gets or sets the Sparkplug type of the template parameter.</summary>
    public SparkplugDataType DataType { get; set; }
    /// <summary>获取或设置模板参数值。 Gets or sets the template parameter value.</summary>
    public object? Value { get; set; }
}
