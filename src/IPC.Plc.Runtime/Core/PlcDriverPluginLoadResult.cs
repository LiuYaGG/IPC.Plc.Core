/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcDriverPluginLoadResult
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
    /// <summary>记录从程序集加载驱动时的结果。 Reports the outcome of loading drivers from an assembly.</summary>
    public sealed class PlcDriverPluginLoadResult
    {
        /// <summary>创建空的加载结果，已加载驱动列表初始为空。 Creates an empty result with no loaded driver identifiers.</summary>
        public PlcDriverPluginLoadResult()
        {
            AssemblyPath = string.Empty;
            ManifestPath = string.Empty;
            ErrorMessage = string.Empty;
            AssemblySha256 = string.Empty;
            SignatureStatus = string.Empty;
            SignatureError = string.Empty;
            DriverIds = new List<string>();
        }

        /// <summary>驱动是否加载成功。 Indicates whether loading succeeded.</summary>
        public bool Success { get; set; }
        /// <summary>尝试加载的程序集路径。 Path to the assembly submitted for loading.</summary>
        public string AssemblyPath { get; set; }
        /// <summary>用于加载驱动的清单文件路径。 Path to the manifest used for loading.</summary>
        public string ManifestPath { get; set; }
        /// <summary>加载失败原因，成功时通常为空。 Reason for failure, normally empty on success.</summary>
        public string ErrorMessage { get; set; }
        /// <summary>驱动程序集的 SHA-256 摘要。 SHA-256 digest of the driver assembly.</summary>
        public string AssemblySha256 { get; set; }
        /// <summary>插件签名验证状态。 Plugin signature verification status.</summary>
        public string SignatureStatus { get; set; }
        /// <summary>签名验证失败时的诊断信息。 Diagnostic message for a signature verification failure.</summary>
        public string SignatureError { get; set; }
        /// <summary>本次加载的驱动标识列表。 Driver identifiers loaded by this operation.</summary>
        public IList<string> DriverIds { get; set; }
    }
}
