using System.Collections.Generic;

namespace IPC.Plc.Communication.Core
{
    /// <summary>向配置界面提供驱动所需的参数及标签地址示例。 Supplies the configuration editor with driver parameters and sample tag addresses.</summary>
    public interface IProtocolDriverMetadata
    {
        /// <summary>获取驱动的连接字段、默认值和输入约束。 Gets connection fields, defaults and input constraints for this driver.</summary>
        IList<PlcConnectionParameterDefinition> GetConnectionParameters();
        // Keys declare the supported tag types; values are example addresses for the editor.
        // Older plugins can omit this optional contract.
        /// <summary>按支持的数据类型提供标签地址示例，未提供示例时返回空字典。 Maps supported data types to example tag addresses. An empty map indicates no examples were supplied.</summary>
        IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>();
    }
}
