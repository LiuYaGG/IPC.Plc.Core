/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcDriverPluginCandidate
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

namespace IPC.Plc.Communication.Core
{
    /// <summary>记录已发现驱动的文件、兼容性和信任检查结果。 Records the files, compatibility and trust checks for a discovered driver.</summary>
    public sealed class PlcDriverPluginCandidate
    {
        /// <summary>创建初始状态为 Discovered 的候选驱动。 Creates a driver candidate with an initial status of Discovered.</summary>
        public PlcDriverPluginCandidate()
        {
            AssemblyPath = string.Empty;
            ManifestPath = string.Empty;
            DriverId = string.Empty;
            DisplayName = string.Empty;
            Version = string.Empty;
            MinGatewayVersion = string.Empty;
            MaxGatewayVersion = string.Empty;
            Status = "Discovered";
            ErrorMessage = string.Empty;
            AssemblySha256 = string.Empty;
            SignatureStatus = string.Empty;
            SignatureError = string.Empty;
            Signer = string.Empty;
        }

        /// <summary>驱动程序集的文件路径。 File path of the driver assembly.</summary>
        public string AssemblyPath { get; set; }
        /// <summary>驱动清单文件的路径。 Path to the driver manifest.</summary>
        public string ManifestPath { get; set; }
        /// <summary>设备配置引用的驱动标识。 Driver identifier used in device configurations.</summary>
        public string DriverId { get; set; }
        /// <summary>用于插件列表的显示名称。 Display name for the plugin list.</summary>
        public string DisplayName { get; set; }
        /// <summary>驱动版本字符串。 Driver version string.</summary>
        public string Version { get; set; }
        /// <summary>插件支持的最低网关版本。 Earliest gateway version supported by the plugin.</summary>
        public string MinGatewayVersion { get; set; }
        /// <summary>插件支持的最高网关版本。 Latest gateway version supported by the plugin.</summary>
        public string MaxGatewayVersion { get; set; }
        /// <summary>驱动程序集的 SHA-256 摘要。 SHA-256 digest of the driver assembly.</summary>
        public string AssemblySha256 { get; set; }
        /// <summary>插件签名验证状态。 Plugin signature verification status.</summary>
        public string SignatureStatus { get; set; }
        /// <summary>签名验证失败时的诊断信息。 Diagnostic message for a signature verification failure.</summary>
        public string SignatureError { get; set; }
        /// <summary>插件清单声明的签名者。 Signer declared by the plugin manifest.</summary>
        public string Signer { get; set; }
        /// <summary>当前宿主是否已加载此驱动。 Indicates whether the current host has loaded this driver.</summary>
        public bool IsLoaded { get; set; }
        /// <summary>当前网关版本是否符合清单要求。 Indicates whether the current gateway version satisfies the manifest requirements.</summary>
        public bool IsVersionCompatible { get; set; }
        /// <summary>签名是否通过宿主的信任检查。 Indicates whether the signature passed the host's trust checks.</summary>
        public bool IsSignatureTrusted { get; set; }
        /// <summary>驱动发现及加载状态，初始值为 Discovered。 Discovery and loading status, initially Discovered.</summary>
        public string Status { get; set; }
        /// <summary>驱动检查或加载失败的原因。 Reason why the driver check or load failed.</summary>
        public string ErrorMessage { get; set; }
    }
}
