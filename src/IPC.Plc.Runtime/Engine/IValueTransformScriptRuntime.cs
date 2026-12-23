namespace IPC.Runtime.Processing;

/// <summary>为采集清洗和规则引擎提供脚本处理接口。 Provides script execution for acquisition cleaning and rule processing.</summary>
public interface IValueTransformScriptRuntime
{
    /// <summary>在采集前准备工程引用的脚本，无脚本模块时无需加载。 Prepares scripts referenced by the project before polling. No loading is needed without a script module.</summary>
    /// <param name="project">要准备脚本的工程配置。 Project whose scripts should be prepared.</param>
    /// <param name="cancellationToken">用于请求取消的令牌。 Token used to request cancellation.</param>
    Task PrepareProjectAsync(IPC.Runtime.Configuration.ProjectConfig project, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <summary>使用指定的已发布脚本处理一个输入值。 Processes one input value using the selected published script.</summary>
    /// <param name="request">脚本输入及其执行上下文。 Script input and execution context.</param>
    ValueTransformExecutionResult Execute(ValueTransformExecutionRequest request);
}

/// <summary>单次值处理脚本调用的输入及标签上下文。 Input and tag context for one transformation script call.</summary>
public sealed class ValueTransformExecutionRequest
{
    /// <summary>要运行的脚本标识。 Identifier of the script to execute.</summary>
    public string ScriptId { get; set; } = string.Empty;
    /// <summary>要运行的脚本版本。 Version of the script to execute.</summary>
    public int ScriptVersion { get; set; }
    /// <summary>传给脚本的输入值。 Input value passed to the script.</summary>
    public object? Value { get; set; }
    /// <summary>输入值的文本表示。 Text representation of the input value.</summary>
    public string ValueText { get; set; } = string.Empty;
    /// <summary>脚本输入的数据类型。 Type of the script input.</summary>
    public string DataType { get; set; } = string.Empty;
    /// <summary>通道唯一标识。 Channel identifier.</summary>
    public string ChannelId { get; set; } = string.Empty;
    /// <summary>通道名称。 Channel name.</summary>
    public string ChannelName { get; set; } = string.Empty;
    /// <summary>设备唯一标识。 Device identifier.</summary>
    public string DeviceId { get; set; } = string.Empty;
    /// <summary>设备名称。 Device name.</summary>
    public string DeviceName { get; set; } = string.Empty;
    /// <summary>分组标识，设备直属标签使用空字符串。 Group identifier, empty for a tag attached directly to a device.</summary>
    public string GroupId { get; set; } = string.Empty;
    /// <summary>分组名称，设备直属标签留空。 Group name, empty for an ungrouped tag.</summary>
    public string GroupName { get; set; } = string.Empty;
    /// <summary>标签标识。 Tag identifier.</summary>
    public string TagId { get; set; } = string.Empty;
    /// <summary>标签名称。 Tag name.</summary>
    public string TagName { get; set; } = string.Empty;
    /// <summary>业务系统使用的测点编码。 Point code used by the application.</summary>
    public string PointCode { get; set; } = string.Empty;
    /// <summary>标签值的质量状态。 Quality of the tag value.</summary>
    public string Quality { get; set; } = string.Empty;
    /// <summary>采样时间。 Sample timestamp.</summary>
    public DateTimeOffset Timestamp { get; set; }
    /// <summary>调用方期望的输出类型。 Output type expected by the caller.</summary>
    public string ExpectedOutputDataType { get; set; } = string.Empty;
    /// <summary>触发脚本的业务场景。 Context in which the script was invoked.</summary>
    public string Usage { get; set; } = string.Empty;
    /// <summary>脚本执行超时，单位为毫秒。 Script execution timeout in milliseconds.</summary>
    public int TimeoutMilliseconds { get; set; } = 100;
    /// <summary>调用脚本的附加参数。 Additional arguments for this invocation.</summary>
    public IReadOnlyDictionary<string, object?> Parameters { get; set; } =
        new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>脚本处理结果或受控失败信息。 Script output or details of a controlled failure.</summary>
public sealed class ValueTransformExecutionResult
{
    /// <summary>脚本是否成功执行。 Whether script execution succeeded.</summary>
    public bool Success { get; set; }
    /// <summary>脚本返回的处理结果。 Value returned by the script.</summary>
    public object? Value { get; set; }
    /// <summary>处理结果的文本表示。 Text representation of the transformed value.</summary>
    public string ValueText { get; set; } = string.Empty;
    /// <summary>脚本输出的数据类型。 Type of the script output.</summary>
    public string OutputDataType { get; set; } = string.Empty;
    /// <summary>操作失败时的错误说明。 Error description if the operation failed.</summary>
    public string ErrorMessage { get; set; } = string.Empty;
    /// <summary>本次执行耗时，单位为毫秒。 Execution duration in milliseconds.</summary>
    public long DurationMilliseconds { get; set; }
}

/// <summary>为采集清洗和规则引擎提供脚本处理接口。 Provides script execution for acquisition cleaning and rule processing.</summary>
public sealed class NoopValueTransformScriptRuntime : IValueTransformScriptRuntime
{
    /// <summary>无脚本模块时共用的默认执行器。 Shared fallback runtime used when scripting is unavailable.</summary>
    public static NoopValueTransformScriptRuntime Instance { get; } = new();

    /// <summary>返回脚本运行时不可用的失败结果。 Returns a failure indicating that the script runtime is unavailable.</summary>
    /// <param name="request">脚本输入及其执行上下文。 Script input and execution context.</param>
    public ValueTransformExecutionResult Execute(ValueTransformExecutionRequest request)
    {
        return new ValueTransformExecutionResult
        {
            Success = false,
            ErrorMessage = "值处理脚本运行时未启用。"
        };
    }
}
