/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：TagAlarmConfig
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
namespace IPC.Runtime.Configuration
{
    
    
    
    
    
    
    
    
    
    /// <summary>标签的报警限值、预警及消息设置。 Alarm limits, warnings and messages for a tag.</summary>
    public sealed class TagAlarmConfig
    {
        /// <summary>创建默认关闭报警和预警的配置。 Creates settings with alarms and warnings disabled by default.</summary>
        public TagAlarmConfig()
        {
            Enabled = false;
            LowLimit = 0D;
            HighLimit = 0D;
            LowAlarmMessage = string.Empty;
            HighAlarmMessage = string.Empty;
            WarningDeviation = 0D;
            LowWarningMessage = string.Empty;
            HighWarningMessage = string.Empty;
        }

        /// <summary>是否启用标签限值报警。 Whether limit alarms are enabled for the tag.</summary>
        public bool Enabled { get; set; }
        /// <summary>低报警限值。 Lower alarm limit.</summary>
        public double LowLimit { get; set; }
        /// <summary>高报警限值。 Upper alarm limit.</summary>
        public double HighLimit { get; set; }
        /// <summary>触发低报警时的提示。 Message for a low alarm.</summary>
        public string LowAlarmMessage { get; set; }
        /// <summary>触发高报警时的提示。 Message for a high alarm.</summary>
        public string HighAlarmMessage { get; set; }
        /// <summary>是否要求人工处理报警。 Whether an alarm requires operator intervention.</summary>
        public bool RequireManualHandling { get; set; }
        /// <summary>预警阈值相对报警限值的偏差。 Distance between warning and alarm thresholds.</summary>
        public double WarningDeviation { get; set; }
        /// <summary>接近低报警限值时的预警提示。 Warning message near the lower alarm limit.</summary>
        public string LowWarningMessage { get; set; }
        /// <summary>接近高报警限值时的预警提示。 Warning message near the upper alarm limit.</summary>
        public string HighWarningMessage { get; set; }

        /// <summary>返回新的默认报警配置。 Returns fresh default alarm settings.</summary>
        public static TagAlarmConfig Default()
        {
            return new TagAlarmConfig();
        }
    }
}
