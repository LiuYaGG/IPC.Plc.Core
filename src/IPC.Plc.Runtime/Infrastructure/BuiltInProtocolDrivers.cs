/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Infrastructure
* 项目描述 ：
* 类 名 称 ：ProtocolDriverBase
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
using System.Collections.Generic;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.Metering.Cjt188;
using IPC.Plc.Communication.Metering.Dlt645;
using IPC.Plc.Communication.ModbusTcp;
using IPC.Plc.Communication.ModbusUdp;
using IPC.Plc.Communication.VirtualPlc;

namespace IPC.Plc.Communication.Infrastructure
{
    /// <summary>为协议驱动提供默认的匹配、参数描述和点位校验逻辑。 Provides default matching, parameter metadata and tag validation for protocol drivers.</summary>
    public abstract class ProtocolDriverBase : IProtocolDriver, IProtocolDriverMetadata, IPlcClientCapabilityProvider, IPlcTagDefinitionValidator
    {
        /// <summary>设置驱动标识、显示名称及所支持的协议。 Sets the driver ID, display name and supported protocol.</summary>
        /// <param name="driverId">驱动的唯一标识。 The unique driver ID.</param>
        /// <param name="displayName">设备配置界面中的驱动名称。 Driver name to display during device configuration.</param>
        /// <param name="protocol">驱动实现的通信协议。 The communication protocol implemented by the driver.</param>
        protected ProtocolDriverBase(string driverId, string displayName, PlcProtocol protocol)
        {
            DriverId = driverId;
            DisplayName = displayName;
            Protocol = protocol;
        }

        /// <summary>配置和查找驱动时使用的标识，忽略大小写。 The case-insensitive identifier used for driver configuration and lookup.</summary>
        public string DriverId { get; private set; }
        /// <summary>供用户选择驱动时显示的名称。 Name shown to users selecting a driver.</summary>
        public string DisplayName { get; private set; }
        /// <summary>此驱动实现的通信协议。 The communication protocol implemented by this driver.</summary>
        public PlcProtocol Protocol { get; private set; }

        /// <summary>优先按驱动标识匹配，未指定时按协议匹配。 Matches by driver ID when supplied, otherwise by protocol.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>配置匹配当前驱动时为 true。 True if the settings match this driver.</returns>
        public virtual bool Supports(PlcConnectionOptions options)
        {
            if (options == null)
                return false;
            if (!string.IsNullOrWhiteSpace(options.DriverId))
                return string.Equals(options.DriverId.Trim(), DriverId, StringComparison.OrdinalIgnoreCase);
            return options.Protocol == Protocol;
        }

        /// <summary>为指定设备创建协议客户端。 Creates a protocol client for the specified device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public abstract IPlcClient CreateClient(PlcConnectionOptions options);

        /// <summary>获取设备连接设置中可配置的参数。 Gets the configurable device connection parameters.</summary>
        /// <returns>当前协议的连接参数定义。 Connection parameter definitions for this protocol.</returns>
        public virtual IList<PlcConnectionParameterDefinition> GetConnectionParameters()
        {
            return PlcConnectionParameterCatalog.ForProtocol(Protocol);
        }

        /// <summary>查询当前协议支持的客户端操作。 Queries the client operations supported by this protocol.</summary>
        /// <returns>该协议声明的客户端能力。 The client capabilities advertised for this protocol.</returns>
        public virtual PlcClientCapabilities GetCapabilities()
        {
            return PlcClientCapabilityCatalog.ForProtocol(Protocol);
        }

        /// <summary>按驱动协议校验点位地址、类型和元素范围，无需连接设备。 Checks the address, type and element range against protocol rules without connecting to the device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="address">待校验的点位地址。 The tag address to validate.</param>
        /// <param name="dataType">配置的 PLC 数据类型。 The configured PLC data type.</param>
        /// <param name="elementCount">点位的元素数量或字符串容量。 The element count or string capacity of the tag.</param>
        /// <param name="elementOffset">相对地址的起始元素偏移，从 0 开始。 The zero-based element offset from the address.</param>
        /// <returns>地址和类型的校验结果，包含错误说明。 The address and type validation result, including any error details.</returns>
        public virtual PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            return PlcProtocolTagValidator.Validate(Protocol, address, dataType, elementCount, elementOffset);
        }
    }

    /// <summary>内置 Modbus TCP 协议驱动。 Built-in protocol driver for Modbus TCP.</summary>
    public sealed class ModbusTcpProtocolDriver : ProtocolDriverBase
    {
        /// <summary>初始化 Modbus TCP 驱动的标识和协议。 Initializes the driver ID and protocol for Modbus TCP.</summary>
        public ModbusTcpProtocolDriver()
            : base("builtin.modbus-tcp", "Built-in Modbus TCP", PlcProtocol.ModbusTcp)
        {
        }

        /// <summary>为目标设备创建 Modbus TCP 客户端。 Creates a Modbus TCP client for the target device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public override IPlcClient CreateClient(PlcConnectionOptions options)
        {
            return new ModbusTcpClient(options);
        }
    }

    /// <summary>内置 Modbus UDP 协议驱动。 Built-in protocol driver for Modbus UDP.</summary>
    public sealed class ModbusUdpProtocolDriver : ProtocolDriverBase
    {
        /// <summary>初始化 Modbus UDP 驱动的标识和协议。 Initializes the driver ID and protocol for Modbus UDP.</summary>
        public ModbusUdpProtocolDriver()
            : base("builtin.modbus-udp", "Built-in Modbus UDP", PlcProtocol.ModbusUdp) { }

        /// <summary>为目标设备创建 Modbus UDP 客户端。 Creates a Modbus UDP client for the target device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public override IPlcClient CreateClient(PlcConnectionOptions options) => new ModbusUdpClient(options);
    }

    /// <summary>内置 DL/T 645-2007 协议驱动。 Built-in protocol driver for DL/T 645-2007.</summary>
    public sealed class Dlt645ProtocolDriver : ProtocolDriverBase
    {
        /// <summary>初始化 DL/T 645-2007 驱动的标识和协议。 Initializes the driver ID and protocol for DL/T 645-2007.</summary>
        public Dlt645ProtocolDriver()
            : base("builtin.dlt645-2007", "Built-in DL/T 645-2007", PlcProtocol.Dlt6452007)
        {
        }

        /// <summary>为目标设备创建 DL/T 645-2007 客户端。 Creates a DL/T 645-2007 client for the target device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public override IPlcClient CreateClient(PlcConnectionOptions options)
        {
            return new Dlt645Client(options);
        }
    }

    /// <summary>内置 CJ/T 188-2004 协议驱动。 Built-in protocol driver for CJ/T 188-2004.</summary>
    public sealed class Cjt188ProtocolDriver : ProtocolDriverBase
    {
        /// <summary>初始化 CJ/T 188-2004 驱动的标识和协议。 Initializes the driver ID and protocol for CJ/T 188-2004.</summary>
        public Cjt188ProtocolDriver()
            : base("builtin.cjt188-2004", "Built-in CJ/T 188-2004", PlcProtocol.Cjt1882004)
        {
        }

        /// <summary>为目标设备创建 CJ/T 188-2004 客户端。 Creates a CJ/T 188-2004 client for the target device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public override IPlcClient CreateClient(PlcConnectionOptions options)
        {
            return new Cjt188Client(options);
        }
    }

    /// <summary>内置 CJ/T 188-2018 协议驱动。 Built-in protocol driver for CJ/T 188-2018.</summary>
    public sealed class Cjt1882018ProtocolDriver : ProtocolDriverBase
    {
        /// <summary>初始化 CJ/T 188-2018 驱动的标识和协议。 Initializes the driver ID and protocol for CJ/T 188-2018.</summary>
        public Cjt1882018ProtocolDriver()
            : base("builtin.cjt188-2018", "Built-in CJ/T 188-2018", PlcProtocol.Cjt1882018)
        {
        }

        /// <summary>为目标设备创建 CJ/T 188-2018 客户端。 Creates a CJ/T 188-2018 client for the target device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public override IPlcClient CreateClient(PlcConnectionOptions options)
        {
            return new Cjt1882018Client(options);
        }

        /// <summary>将 CJ188-2018 地址前缀规范化后校验表计点位。 Normalizes the CJ188-2018 address prefix before validating the meter tag.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="address">待校验的点位地址。 The tag address to validate.</param>
        /// <param name="dataType">配置的 PLC 数据类型。 The configured PLC data type.</param>
        /// <param name="elementCount">点位的元素数量或字符串容量。 The element count or string capacity of the tag.</param>
        /// <param name="elementOffset">相对地址的起始元素偏移，从 0 开始。 The zero-based element offset from the address.</param>
        /// <returns>地址和类型的校验结果，包含错误说明。 The address and type validation result, including any error details.</returns>
        public override PlcTagValidationResult ValidateTag(
            PlcConnectionOptions options,
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            return PlcProtocolTagValidator.Validate(
                PlcProtocol.Cjt1882018,
                Cjt1882018Client.NormalizeAddress(address),
                dataType,
                elementCount,
                elementOffset);
        }
    }

    /// <summary>内置 虚拟 PLC 协议驱动。 Built-in protocol driver for Virtual PLC.</summary>
    public sealed class VirtualPlcProtocolDriver : ProtocolDriverBase
    {
        /// <summary>初始化 虚拟 PLC 驱动的标识和协议。 Initializes the driver ID and protocol for Virtual PLC.</summary>
        public VirtualPlcProtocolDriver()
            : base("builtin.virtual-plc", "Built-in Virtual PLC", PlcProtocol.VirtualPlc)
        {
        }

        /// <summary>为目标设备创建 虚拟 PLC 客户端。 Creates a Virtual PLC client for the target device.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <returns>由调用方连接并释放的新客户端。 A new client that the caller must connect and dispose.</returns>
        public override IPlcClient CreateClient(PlcConnectionOptions options)
        {
            return new VirtualPlcClient(options);
        }
    }
}
