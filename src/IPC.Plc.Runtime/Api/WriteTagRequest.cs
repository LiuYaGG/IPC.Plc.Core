/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Api
* 项目描述 ：
* 类 名 称 ：WriteTagRequest
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Api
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
namespace IPC.Runtime.Api
{
    
    
    
    
    
    
    
    
    
    /// <summary>指定目标标签、数据类型和待写入的值。 Specifies the destination tag, data type and value to write.</summary>
    public sealed class WriteTagRequest : TagPathDto
    {
        /// <summary>创建未设置写入类型和内容的请求。 Creates a request with an empty data type and value.</summary>
        public WriteTagRequest()
        {
            DataType = string.Empty;
            Value = string.Empty;
            ValueText = string.Empty;
        }

        /// <summary>记录写入调用来源，默认为 Runtime，不参与 JSON 序列化。 Identifies the caller for diagnostics. Defaults to Runtime and is excluded from JSON.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public string Origin { get; set; } = "Runtime";
        /// <summary>必填的 PLC 数据类型名称，必须与目标标签一致。 Required PLC type name matching the destination tag.</summary>
        public string DataType { get; set; }
        /// <summary>待写入的工程值，启用缩放时先反算为原始值。 Engineering value to write, converted back to a raw value when scaling is enabled.</summary>
        public object Value { get; set; }
        /// <summary>工程值文本。启用缩放时沿用 1.0.2 的反算规则。 Engineering value as text. Scaling uses the inverse conversion from 1.0.2.</summary>
        public string ValueText { get; set; }
        /// <summary>原始数值或数组文本，跳过缩放反算，与 Value 和 ValueText 互斥。 Raw numeric or array text that bypasses inverse scaling. Do not combine with Value or ValueText.</summary>
        public string? RawValueText { get; set; }

        /// <summary>数组内从零开始的相对偏移，叠加在标签配置的偏移上。 Zero-based array offset relative to the configured tag offset.</summary>
        public int? ElementOffset { get; set; }

        /// <summary>本次写入的元素数，默认从值推断，指定时必须与实际数量一致。 Number of elements to write. Inferred if omitted and otherwise required to match the input.</summary>
        public int? ElementCount { get; set; }
    }
}
