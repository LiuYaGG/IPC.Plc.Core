/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Infrastructure
* 项目描述 ：
* 类 名 称 ：PlcClientFactory
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Infrastructure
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
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Infrastructure
{
    /// <summary>通过已注册的协议驱动创建客户端。 Creates clients through registered protocol drivers.</summary>
    public static class PlcClientFactory
    {
        /// <summary>选择匹配连接参数的驱动并创建客户端。 Selects a driver matching the connection settings and creates a client.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        /// <exception cref="NotSupportedException">没有已注册的驱动支持指定的配置。 No registered driver supports the specified settings.</exception>
        public static IPlcClient Create(PlcConnectionOptions options)
        {
            if (options == null)
                throw new ArgumentNullException("options");

            IPlcClient? client;
            if (PlcDriverPluginRegistry.TryCreateClient(options, out client) && client != null)
                return client;

            if (!string.IsNullOrWhiteSpace(options.DriverId))
                throw new NotSupportedException("PLC protocol driver was not found: " + options.DriverId);

            throw new NotSupportedException("PLC protocol is not supported by a registered driver: " + options.Protocol);
        }
    }
}
