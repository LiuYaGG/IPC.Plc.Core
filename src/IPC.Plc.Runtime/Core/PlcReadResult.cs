/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcReadResult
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
namespace IPC.Plc.Communication.Core
{
    
    
    
    
    
    
    
    
    
    /// <summary>单次读取返回的值、类型及可选的质量和时间信息。 Value, type and optional quality and timestamp metadata from a single read.</summary>
    public sealed class PlcReadResult
    {
        /// <summary>将驱动类型代码和名称与解码后的值关联。 Associates the driver's type code and name with the decoded value.</summary>
        /// <param name="typeCode">驱动返回的类型代码。 Type code from the driver.</param>
        /// <param name="typeName">驱动返回的类型名称。 Type name from the driver.</param>
        /// <param name="value">解码后的标量或数组。 Decoded scalar or array.</param>
        public PlcReadResult(ushort typeCode, string typeName, object value)
        {
            TypeCode = typeCode;
            TypeName = typeName;
            Value = value;
        }

        /// <summary>数据源是否将该值标记为质量不确定。 Indicates whether the source marked this value as uncertain.</summary>
        public bool IsUncertain { get; init; }
        /// <summary>数据源提供的 UTC 时间戳，未提供时为空。 UTC timestamp supplied by the source, or null if unavailable.</summary>
        public System.DateTime? SourceTimestampUtc { get; init; }

        /// <summary>驱动返回的数值类型代码。 Numeric type code returned by the driver.</summary>
        public ushort TypeCode { get; private set; }
        /// <summary>驱动提供的类型名称。 Type name supplied by the driver.</summary>
        public string TypeName { get; private set; }
        /// <summary>按标签类型解码的标量或数组。 Scalar or array decoded using the tag type.</summary>
        public object Value { get; private set; }
    }
}
