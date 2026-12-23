/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：NetworkTransport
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
    /// <summary>网络驱动传输报文的方式。 Transport used by the network driver to exchange frames.</summary>
    public enum NetworkTransport
    {
        /// <summary>通过 TCP 连接传输字节流。 Exchanges a byte stream over a TCP connection.</summary>
        Tcp,
        /// <summary>通过 UDP 发送和接收数据报。 Sends and receives UDP datagrams.</summary>
        Udp
    }
}
