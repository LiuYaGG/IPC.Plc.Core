/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：IPlcClient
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
    
    
    
    
    
    
    
    
    
    
    /// <summary>管理单个 PLC 的连接并提供同步读写，使用完毕后应释放客户端。 Manages a PLC connection and provides synchronous I/O. Dispose the client after use.</summary>
    public interface IPlcClient : IDisposable
    {
        /// <summary>客户端记录的当前连接状态。 Current connection state as reported by the client.</summary>
        bool IsConnected { get; }
        /// <summary>客户端使用的通信协议。 Communication protocol used by the client.</summary>
        PlcProtocol Protocol { get; }
        /// <summary>使用已配置的地址和参数连接设备。 Connects to the device using the configured address and settings.</summary>
        void Connect();
        /// <summary>关闭当前设备连接。 Closes the current device connection.</summary>
        void Disconnect();
        /// <summary>从指定地址读取标量或元素范围并解码。 Reads and decodes a scalar or range of elements at the given address.</summary>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置容量。 Element count or configured capacity for a string.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        /// <returns>解码值及驱动返回的类型和质量信息。 Decoded value with type and quality metadata from the driver.</returns>
        PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset);
        /// <summary>将文本按指定类型转换后写入目标位置。 Converts text to the requested type and writes it at the target position.</summary>
        /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
        /// <param name="dataType">标签的逻辑数据类型。 Logical tag data type.</param>
        /// <param name="valueText">驱动按指定类型解析的待写文本。 Text the driver parses as the requested type.</param>
        /// <param name="elementOffset">从标签地址起算的零基元素偏移。 Zero-based element offset from the tag address.</param>
        void Write(string address, PlcDataType dataType, string valueText, int elementOffset);
    }
}
