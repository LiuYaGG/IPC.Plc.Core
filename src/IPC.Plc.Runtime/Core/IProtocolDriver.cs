/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：IProtocolDriver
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
    /// <summary>匹配连接配置并创建协议对应的客户端。 Matches connection settings and creates clients for a protocol.</summary>
    public interface IProtocolDriver
    {
        /// <summary>设备配置使用的唯一驱动标识。 Unique driver identifier used by device configurations.</summary>
        string DriverId { get; }
        /// <summary>驱动选择列表中的显示名称。 Name shown in the driver selection list.</summary>
        string DisplayName { get; }
        /// <summary>此驱动实现的通信协议。 Communication protocol implemented by the driver.</summary>
        PlcProtocol Protocol { get; }
        /// <summary>检查当前驱动是否适用于给定连接配置。 Checks whether this driver can handle the supplied connection settings.</summary>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
        bool Supports(PlcConnectionOptions options);
        /// <summary>使用给定参数创建协议客户端，由调用方负责释放。 Creates a protocol client with the given settings. The caller owns its lifetime.</summary>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
        /// <returns>由此驱动创建的客户端实例。 Client instance created by the driver.</returns>
        IPlcClient CreateClient(PlcConnectionOptions options);
    }
}
