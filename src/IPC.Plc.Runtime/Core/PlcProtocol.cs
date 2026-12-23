/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Core
* 项目描述 ：
* 类 名 称 ：PlcProtocol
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
    /// <summary>设备使用的通信协议或驱动类别。 Communication protocol or driver category used by a device.</summary>
    public enum PlcProtocol
    {
        /// <summary>通过 CIP 访问罗克韦尔 Logix 符号标签。 Accesses Rockwell Logix symbolic tags over CIP.</summary>
        RockwellCip,
        /// <summary>通过 PCCC 访问罗克韦尔数据文件。 Accesses Rockwell data files over PCCC.</summary>
        RockwellPccc,
        /// <summary>西门子 S7 控制器通信。 Communicates with Siemens S7 controllers.</summary>
        SiemensS7,
        /// <summary>三菱 MC 协议的 3E 或 4E 帧。 Uses Mitsubishi MC 3E or 4E frames.</summary>
        MitsubishiMc,
        /// <summary>三菱 MC 协议的 1E 帧。 Uses Mitsubishi MC 1E frames.</summary>
        MitsubishiMc1E,
        /// <summary>三菱 FX 系列串口通信。 Communicates with Mitsubishi FX controllers over serial links.</summary>
        MitsubishiSerial,
        /// <summary>三菱 Q/L 系列串口通信。 Communicates with Mitsubishi Q/L controllers over serial links.</summary>
        MitsubishiQlSerial,
        /// <summary>欧姆龙 FINS 内存区访问。 Accesses Omron memory areas using FINS.</summary>
        OmronFins,
        /// <summary>通过 TCP 传输 Modbus 请求。 Exchanges Modbus requests over TCP.</summary>
        ModbusTcp,
        /// <summary>按 DL/T 645-2007 访问电能表。 Reads electricity meters using DL/T 645-2007.</summary>
        Dlt6452007,
        /// <summary>按 CJ/T 188-2004 访问户用仪表。 Accesses utility meters using CJ/T 188-2004.</summary>
        Cjt1882004,
        /// <summary>使用 Modbus RTU 二进制串口帧。 Uses binary Modbus RTU serial frames.</summary>
        ModbusRtu,
        /// <summary>通过 CANopen 访问设备对象字典。 Accesses device object dictionaries over CANopen.</summary>
        CanOpen,
        /// <summary>通过 IP 网络访问 BACnet 对象。 Accesses BACnet objects over IP.</summary>
        BacnetIp,
        /// <summary>访问 OPC UA 服务器节点。 Accesses nodes on an OPC UA server.</summary>
        OpcUa,
        /// <summary>通过 COM 访问 OPC DA 数据项。 Accesses OPC DA items through COM.</summary>
        OpcDa,
        /// <summary>使用内存中的虚拟 PLC。 Uses an in-memory virtual PLC.</summary>
        VirtualPlc,
        /// <summary>由指定的插件驱动处理通信。 Delegates communication to the selected plugin driver.</summary>
        Plugin,
        /// <summary>使用 Modbus ASCII 串口帧。 Uses Modbus ASCII serial frames.</summary>
        ModbusAscii,
        /// <summary>通过倍福 ADS 访问控制器符号。 Accesses controller symbols through Beckhoff ADS.</summary>
        BeckhoffAds,
        /// <summary>按对象标识符访问 SNMP 管理对象。 Accesses SNMP managed objects by OID.</summary>
        Snmp,
        /// <summary>作为 MQTT 客户端接入消息代理。 Connects to a broker as an MQTT client.</summary>
        MqttClient,
        /// <summary>使用 DNP3 访问远动点位。 Accesses telemetry points over DNP3.</summary>
        Dnp3,
        /// <summary>使用 EtherNet/IP 对象属性或 I/O 组件通信。 Exchanges EtherNet/IP object attributes or assembly I/O.</summary>
        EtherNetIp,
        /// <summary>按 CJ/T 188-2018 访问户用仪表。 Accesses utility meters using CJ/T 188-2018.</summary>
        Cjt1882018,
        // Persisted enum values must remain stable; append new protocols.
        /// <summary>通过 UDP 数据报传输 Modbus 请求。 Exchanges Modbus requests in UDP datagrams.</summary>
        ModbusUdp
    }
}
