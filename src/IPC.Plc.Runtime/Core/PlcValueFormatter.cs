/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcValueFormatter
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Core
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
using System;
using System.Collections.Generic;
using System.Globalization;

namespace IPC.Plc.Communication.Core
{
    
    
    
    
    
    
    
    
    
    /// <summary>提供不受区域设置影响的 PLC 值文本格式。 Formats PLC values using the invariant culture.</summary>
    public static class PlcValueFormatter
    {
        /// <summary>将标量或数组转换成文本，数组元素用逗号和空格分隔，空值转为空字符串。 Formats scalars or arrays, separating elements with a comma and space and returning an empty string for null.</summary>
        /// <param name="value">待格式化的标量或数组。 Scalar or array to format.</param>
        public static string Format(object? value)
        {
            if (value == null)
                return string.Empty;

            if (value is not Array array)
                return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

            List<string> values = new List<string>();
            foreach (object? item in array)
                values.Add(Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty);
            return string.Join(", ", values.ToArray());
        }
    }
}
