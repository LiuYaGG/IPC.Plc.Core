/*----------------------------------------------------------------
* 项目名称 ：IPC.Runtime.Configuration
* 项目描述 ：
* 类 名 称 ：ScalingConfig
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
    
    
    
    
    
    
    
    
    
    /// <summary>原始值与工程值之间的线性换算和显示设置。 Linear conversion and display settings for raw and engineering values.</summary>
    public sealed class ScalingConfig
    {
        /// <summary>是否启用线性换算。 Whether linear scaling is enabled.</summary>
        public bool Enabled { get; set; }
        /// <summary>原始值的乘数，写入反算时不能为零。 Factor applied to the raw value. Must be nonzero for inverse scaling.</summary>
        public double Multiplier { get; set; }
        /// <summary>乘法后加到工程值上的偏移量。 Offset added after multiplying the raw value.</summary>
        public double Offset { get; set; }
        /// <summary>是否将换算结果限制在上下界内。 Whether to clamp scaled values to the configured bounds.</summary>
        public bool ClampEnabled { get; set; }
        /// <summary>启用限幅时允许的最小工程值。 Lowest engineering value when clamping is enabled.</summary>
        public double MinValue { get; set; }
        /// <summary>启用限幅时允许的最大工程值。 Highest engineering value when clamping is enabled.</summary>
        public double MaxValue { get; set; }
        /// <summary>换算结果舍入和格式化保留的小数位数。 Decimal places used for rounding and formatting scaled values.</summary>
        public int DecimalPlaces { get; set; }
        

        /// <summary>返回默认关闭、乘数为 1、偏移为 0 且保留两位小数的配置。 Returns disabled scaling with a factor of 1, offset of 0 and two decimal places.</summary>
        public static ScalingConfig Default()
        {
            return new ScalingConfig
            {
                Enabled = false,
                Multiplier = 1D,
                Offset = 0D,
                ClampEnabled = false,
                MinValue = 0D,
                MaxValue = 0D,
                DecimalPlaces = 2
            };
        }
    }
}
