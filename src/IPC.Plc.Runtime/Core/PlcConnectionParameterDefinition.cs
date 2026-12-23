using System.Collections.Generic;

namespace IPC.Plc.Communication.Core
{
    /// <summary>描述一个连接配置字段及其显示和校验规则。 Describes one connection setting and its display and validation rules.</summary>
    public sealed class PlcConnectionParameterDefinition
    {
        /// <summary>创建默认文本字段，选项列表初始为空。 Creates a text field with an initially empty option list.</summary>
        public PlcConnectionParameterDefinition()
        {
            Key = string.Empty;
            Label = string.Empty;
            ParameterType = "text";
            Group = string.Empty;
            DefaultValue = string.Empty;
            Placeholder = string.Empty;
            HelpText = string.Empty;
            Unit = string.Empty;
            Options = new List<string>();
        }

        /// <summary>配置字段的键，驱动专用参数可使用 driverOptions 前缀。 Configuration key. Driver-specific fields can use the driverOptions prefix.</summary>
        public string Key { get; set; }
        /// <summary>界面显示的字段名称。 Field label shown in the editor.</summary>
        public string Label { get; set; }
        /// <summary>编辑器类型，如 text、number 或 select。 Editor type such as text, number or select.</summary>
        public string ParameterType { get; set; }
        /// <summary>该字段所属的界面分组。 Group containing this field in the editor.</summary>
        public string Group { get; set; }
        /// <summary>以文本表示的建议默认值。 Suggested default value represented as text.</summary>
        public string DefaultValue { get; set; }
        /// <summary>输入为空时显示的示例或提示。 Example or hint shown when the input is empty.</summary>
        public string Placeholder { get; set; }
        /// <summary>说明参数用途及取值限制的帮助文本。 Help text explaining the setting and its constraints.</summary>
        public string HelpText { get; set; }
        /// <summary>字段值的计量单位，例如毫秒。 Unit of the field value, such as milliseconds.</summary>
        public string Unit { get; set; }
        /// <summary>是否必须填写此字段。 Indicates whether a value is required.</summary>
        public bool Required { get; set; }
        /// <summary>字段是否包含应隐藏的敏感信息。 Indicates whether the field contains sensitive data that should be masked.</summary>
        public bool Secret { get; set; }
        /// <summary>是否将此字段归入高级设置。 Indicates whether this field belongs in advanced settings.</summary>
        public bool Advanced { get; set; }
        /// <summary>是否禁止用户在编辑器中修改此字段。 Indicates whether editing this field is disabled.</summary>
        public bool ReadOnly { get; set; }
        /// <summary>允许的最小数值，空值表示未指定下限。 Minimum permitted value, or null when no lower bound is specified.</summary>
        public double? Min { get; set; }
        /// <summary>允许的最大数值，空值表示未指定上限。 Maximum permitted value, or null when no upper bound is specified.</summary>
        public double? Max { get; set; }
        /// <summary>切换到 UDP 传输时建议使用的端口，未指定时为空。 Suggested port when switching to UDP, or null if unspecified.</summary>
        public int? UdpDefaultPort { get; set; }
        /// <summary>选择型字段允许使用的选项列表。 Allowed values for a selection field.</summary>
        public IList<string> Options { get; set; }
    }
}
