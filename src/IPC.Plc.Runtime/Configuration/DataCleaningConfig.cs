/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：DataCleaningConfig
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Runtime.Configuration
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
using System.Collections.Generic;

namespace IPC.Runtime.Configuration
{
    /// <summary>采样值的清洗规则与脚本设置。 Cleaning rules and script settings for samples.</summary>
    public sealed class DataCleaningConfig
    {
        /// <summary>创建禁用清洗且过滤时默认保留上次良好值的配置。 Creates settings with cleaning disabled and preservation of the last good value enabled.</summary>
        public DataCleaningConfig()
        {
            EnumMappings = new List<DataCleaningEnumMappingConfig>();
            SourceUnit = string.Empty;
            TargetUnit = string.Empty;
            UnitMultiplier = 1D;
            PreserveLastGoodOnFilter = true;
            ValueScriptId = string.Empty;
            ValueScriptFailurePolicy = "KeepLastGood";
        }

        /// <summary>是否启用标签的数据清洗。 Whether to apply data cleaning to this tag.</summary>
        public bool Enabled { get; set; }
        /// <summary>是否对超出有效范围的值标记质量异常。 Whether to flag values outside the valid range.</summary>
        public bool OutOfRangeEnabled { get; set; }
        /// <summary>有效数值的下界，包含此值。 Inclusive lower bound of the valid range.</summary>
        public double MinValue { get; set; }
        /// <summary>有效数值的上界，包含此值。 Inclusive upper bound of the valid range.</summary>
        public double MaxValue { get; set; }
        /// <summary>是否过滤死区内的微小变化。 Whether to filter changes within the deadband.</summary>
        public bool DeadbandEnabled { get; set; }
        /// <summary>变化量不超过此正数时触发死区过滤。 Positive threshold at or below which changes are filtered.</summary>
        public double Deadband { get; set; }
        /// <summary>是否过滤与上次等效的数值。 Whether to filter values equivalent to the previous sample.</summary>
        public bool DuplicateFilterEnabled { get; set; }
        /// <summary>是否检测时间窗口内的突变。 Whether to detect spikes within the time window.</summary>
        public bool SpikeFilterEnabled { get; set; }
        /// <summary>变化量超过此正数时视为突变。 Positive change threshold above which a sample is considered a spike.</summary>
        public double SpikeThreshold { get; set; }
        /// <summary>突变检测窗口，单位为秒。 Spike detection window in seconds.</summary>
        public int SpikeWindowSeconds { get; set; }
        /// <summary>是否按枚举映射替换采样值。 Whether to substitute values using the mapping table.</summary>
        public bool EnumMappingEnabled { get; set; }
        /// <summary>原始值到目标值的映射表。 Mappings from raw values to target values.</summary>
        public List<DataCleaningEnumMappingConfig> EnumMappings { get; set; }
        /// <summary>是否对采样数值换算单位。 Whether to convert the units of numeric samples.</summary>
        public bool UnitConversionEnabled { get; set; }
        /// <summary>换算前的单位。 Unit before conversion.</summary>
        public string SourceUnit { get; set; }
        /// <summary>换算后的单位。 Unit after conversion.</summary>
        public string TargetUnit { get; set; }
        /// <summary>单位换算的乘数，默认为 1。 Unit conversion multiplier, defaulting to 1.</summary>
        public double UnitMultiplier { get; set; }
        /// <summary>单位换算中乘法之后加上的偏移量。 Offset added after multiplication during unit conversion.</summary>
        public double UnitOffset { get; set; }
        /// <summary>过滤采样时是否保留上次良好值。 Whether to keep the last good value when filtering a sample.</summary>
        public bool PreserveLastGoodOnFilter { get; set; }
        /// <summary>是否在内置清洗后运行值处理脚本。 Whether to run a transformation script after built-in cleaning.</summary>
        public bool ValueScriptEnabled { get; set; }
        /// <summary>要执行的脚本标识。 Identifier of the script to run.</summary>
        public string ValueScriptId { get; set; }
        /// <summary>选择的脚本版本。 Selected version of the script.</summary>
        public int ValueScriptVersion { get; set; }
        /// <summary>脚本执行超时，单位为毫秒，默认 100。 Script execution timeout in milliseconds, defaulting to 100.</summary>
        public int ValueScriptTimeoutMilliseconds { get; set; } = 100;
        /// <summary>脚本失败时的处理策略，默认为 KeepLastGood。 Script failure policy, defaulting to KeepLastGood.</summary>
        public string ValueScriptFailurePolicy { get; set; }

        /// <summary>返回一份新的默认清洗配置。 Returns a fresh set of default cleaning rules.</summary>
        public static DataCleaningConfig Default()
        {
            return new DataCleaningConfig();
        }
    }

    /// <summary>原始文本与清洗结果之间的一条映射。 One mapping from raw text to a cleaned value.</summary>
    public sealed class DataCleaningEnumMappingConfig
    {
        /// <summary>创建原值和目标值均为空的映射。 Creates a mapping with empty source and destination values.</summary>
        public DataCleaningEnumMappingConfig()
        {
            RawValue = string.Empty;
            CleanValue = string.Empty;
            Description = string.Empty;
        }

        /// <summary>要匹配的原始文本。 Raw text to match.</summary>
        public string RawValue { get; set; }
        /// <summary>匹配后替换为的文本。 Replacement text on a match.</summary>
        public string CleanValue { get; set; }
        /// <summary>该映射的用途说明。 Description of this mapping.</summary>
        public string Description { get; set; }
    }
}
