/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcDriverPluginInfo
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
using System.Collections.Generic;

namespace IPC.Plc.Communication.Core
{
    
    
    
    
    
    
    
    
    
    /// <summary>描述已注册驱动的来源、版本、连接字段和通信能力。 Describes a registered driver's origin, version, connection fields and communication capabilities.</summary>
    public sealed class PlcDriverPluginInfo
    {
        /// <summary>创建带有空连接字段列表和默认能力的驱动信息。 Creates driver information with an empty connection field list and default capabilities.</summary>
        public PlcDriverPluginInfo()
        {
            DriverId = string.Empty;
            DisplayName = string.Empty;
            AssemblyPath = string.Empty;
            Protocol = string.Empty;
            Version = string.Empty;
            MinGatewayVersion = string.Empty;
            MaxGatewayVersion = string.Empty;
            LoadContextId = string.Empty;
            AssemblySha256 = string.Empty;
            SignatureStatus = string.Empty;
            SignatureError = string.Empty;
            Signer = string.Empty;
            ConnectionParameters = new List<PlcConnectionParameterDefinition>();
            Capabilities = new PlcClientCapabilities();
        }

        /// <summary>设备配置引用的驱动标识。 Driver identifier used in device configurations.</summary>
        public string DriverId { get; set; }
        /// <summary>用于插件列表的显示名称。 Display name for the plugin list.</summary>
        public string DisplayName { get; set; }
        /// <summary>此驱动实现的协议名称。 Name of the protocol implemented by this driver.</summary>
        public string Protocol { get; set; }
        /// <summary>驱动版本字符串。 Driver version string.</summary>
        public string Version { get; set; }
        /// <summary>插件支持的最低网关版本。 Earliest gateway version supported by the plugin.</summary>
        public string MinGatewayVersion { get; set; }
        /// <summary>插件支持的最高网关版本。 Latest gateway version supported by the plugin.</summary>
        public string MaxGatewayVersion { get; set; }
        /// <summary>驱动程序集的文件路径。 File path of the driver assembly.</summary>
        public string AssemblyPath { get; set; }
        /// <summary>驱动程序集的 SHA-256 摘要。 SHA-256 digest of the driver assembly.</summary>
        public string AssemblySha256 { get; set; }
        /// <summary>插件签名验证状态。 Plugin signature verification status.</summary>
        public string SignatureStatus { get; set; }
        /// <summary>签名验证失败时的诊断信息。 Diagnostic message for a signature verification failure.</summary>
        public string SignatureError { get; set; }
        /// <summary>插件清单声明的签名者。 Signer declared by the plugin manifest.</summary>
        public string Signer { get; set; }
        /// <summary>加载此程序集所用的上下文标识。 Identifier of the context that loaded this assembly.</summary>
        public string LoadContextId { get; set; }
        /// <summary>是否为随宿主提供的内置驱动。 Indicates whether the driver is built into the host.</summary>
        public bool BuiltIn { get; set; }
        /// <summary>配置此驱动所需的连接参数定义。 Connection parameter definitions for configuring the driver.</summary>
        public IList<PlcConnectionParameterDefinition> ConnectionParameters { get; set; }
        /// <summary>按标签数据类型索引的示例地址。 Example addresses indexed by tag data type.</summary>
        public IReadOnlyDictionary<PlcDataType, string> TagAddressExamples { get; set; } = new Dictionary<PlcDataType, string>();
        /// <summary>驱动声明的读写和采集能力。 Read, write and acquisition capabilities declared by the driver.</summary>
        public PlcClientCapabilities Capabilities { get; set; }
    }
}
