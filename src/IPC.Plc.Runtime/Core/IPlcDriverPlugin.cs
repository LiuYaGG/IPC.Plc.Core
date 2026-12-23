/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：IPlcDriverPlugin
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
    
    
    
    
    
    
    
    
    
    
    /// <summary>向宿主提供驱动标识和客户端工厂的插件入口。 Plugin entry point that supplies a driver identity and client factory to the host.</summary>
    public interface IPlcDriverPlugin
    {
        /// <summary>设备配置引用此驱动的稳定标识。 Stable driver identifier referenced by device configurations.</summary>
        string DriverId { get; }
        /// <summary>供用户选择驱动时显示的名称。 Driver name displayed during selection.</summary>
        string DisplayName { get; }
        /// <summary>根据连接参数创建客户端，由调用方负责释放。 Creates a client for the supplied connection settings. The caller owns its lifetime.</summary>
        /// <param name="options">与目标设备对应的连接配置。 Connection settings for the target device.</param>
        /// <returns>由此驱动创建的客户端实例。 Client instance created by the driver.</returns>
        IPlcClient CreateClient(PlcConnectionOptions options);
    }
}
