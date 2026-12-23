/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcDriverPluginManifest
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
    /// <summary>描述插件入口、版本兼容范围及签名的驱动清单。 Driver manifest specifying the plugin entry point, supported versions and signature.</summary>
    public sealed class PlcDriverPluginManifest
    {
        /// <summary>创建字段初始为空的驱动清单。 Creates a driver manifest with empty fields.</summary>
        public PlcDriverPluginManifest()
        {
            DriverId = string.Empty;
            DisplayName = string.Empty;
            Version = string.Empty;
            MinGatewayVersion = string.Empty;
            MaxGatewayVersion = string.Empty;
            Assembly = string.Empty;
            EntryType = string.Empty;
            AssemblySha256 = string.Empty;
            Signature = string.Empty;
            SignatureAlgorithm = string.Empty;
            Signer = string.Empty;
        }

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
        /// <summary>清单指定的驱动程序集文件。 Driver assembly file specified by the manifest.</summary>
        public string Assembly { get; set; }
        /// <summary>提供插件入口的类型名称。 Name of the type that provides the plugin entry point.</summary>
        public string EntryType { get; set; }
        /// <summary>清单中声明的程序集 SHA-256 摘要。 SHA-256 digest declared for the assembly.</summary>
        public string AssemblySha256 { get; set; }
        /// <summary>用于验证插件来源及完整性的签名。 Signature for verifying plugin origin and integrity.</summary>
        public string Signature { get; set; }
        /// <summary>生成签名时使用的算法名称。 Name of the algorithm used to produce the signature.</summary>
        public string SignatureAlgorithm { get; set; }
        /// <summary>清单中声明的签名者。 Signer identified by the manifest.</summary>
        public string Signer { get; set; }

        /// <summary>将版本文本解析为版本对象，解析失败时返回 0.0.0.0。 Parses the version string and returns 0.0.0.0 if parsing fails.</summary>
        public Version GetVersionOrDefault()
        {
            Version? version;
            return System.Version.TryParse(this.Version, out version) ? version : new Version(0, 0, 0, 0);
        }
    }
}
