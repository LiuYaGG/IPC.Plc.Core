namespace IPC.Runtime.Configuration;

/// <summary>使用指定版本的 ONNX 模型计算虚拟标签的设置。 Configuration for a virtual tag computed by a specific ONNX model version.</summary>
public sealed class VirtualModelTagConfig
{
    /// <summary>用于推理的模型标识。 Identifier of the model used for inference.</summary>
    public string ModelId { get; set; } = string.Empty;
    /// <summary>指定的模型版本。 Selected model version.</summary>
    public int ModelVersion { get; set; }
    /// <summary>单个模型输入的名称。 Name of a single model input.</summary>
    public string InputName { get; set; } = string.Empty;
    /// <summary>多个模型输入的名称配置。 Names configured for multiple model inputs.</summary>
    public string InputNames { get; set; } = string.Empty;
    /// <summary>用作标签值的模型输出名称。 Name of the model output supplying the tag value.</summary>
    public string OutputName { get; set; } = string.Empty;
    /// <summary>选取的模型输出元素索引。 Index of the selected output element.</summary>
    public int OutputIndex { get; set; }
    /// <summary>触发推理的方式，默认在输入变化时执行。 Inference trigger, defaulting to input changes.</summary>
    public string TriggerMode { get; set; } = "OnInputChanged";
    /// <summary>定时推理间隔，单位为毫秒。 Periodic inference interval in milliseconds.</summary>
    public int IntervalMilliseconds { get; set; } = 1000;
    /// <summary>输入变化的防抖时间，单位为毫秒。 Debounce interval for input changes in milliseconds.</summary>
    public int DebounceMilliseconds { get; set; } = 100;
    /// <summary>允许的输入样本最大年龄，单位为毫秒。 Maximum age of an input sample in milliseconds.</summary>
    public int MaxInputAgeMilliseconds { get; set; } = 10000;
    /// <summary>模型推理超时，单位为毫秒。 Inference timeout in milliseconds.</summary>
    public int TimeoutMilliseconds { get; set; } = 1000;
    /// <summary>推理失败时的处理策略，默认保留上次良好值。 Inference failure policy, keeping the last good value by default.</summary>
    public string FailurePolicy { get; set; } = "KeepLastGood";
    /// <summary>回退策略使用的备用值。 Substitute value used by the fallback policy.</summary>
    public string FallbackValue { get; set; } = string.Empty;
    /// <summary>将模型输出转换为布尔值的阈值，默认 0.5。 Threshold for converting the model output to Boolean, defaulting to 0.5.</summary>
    public double BoolThreshold { get; set; } = 0.5D;
    /// <summary>模型特征与标签之间的绑定列表。 Bindings between model features and tags.</summary>
    public List<VirtualModelInputBindingConfig> Inputs { get; set; } = [];
}

/// <summary>将一个模型特征绑定到四段式标签路径。 Binds one model feature to a four-part tag path.</summary>
public sealed class VirtualModelInputBindingConfig
{
    /// <summary>输入特征名称。 Name of the input feature.</summary>
    public string FeatureName { get; set; } = string.Empty;
    /// <summary>输入标签的四段式路径。 Four-part path of the input tag.</summary>
    public string TagPath { get; set; } = string.Empty;
    /// <summary>输入值的换算系数。 Scale factor for the input.</summary>
    public double Multiplier { get; set; } = 1D;
    /// <summary>输入值换算时加上的偏移量。 Offset added when converting the input.</summary>
    public double Offset { get; set; }
}
