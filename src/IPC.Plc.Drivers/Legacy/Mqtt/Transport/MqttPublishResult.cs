/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Drivers.Mqtt.Transport
* 项目描述 ：
* 类 名 称 ：MqttPublishResult
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Drivers.Mqtt.Transport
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
namespace IPC.Plc.Drivers.Mqtt.Transport
{
    
    
    
    
    
    
    
    
    
    /// <summary>描述一次 MQTT 发布的状态、报文标识和错误信息。 Reports MQTT publication status, packet identifier and error details.</summary>
    public sealed class MqttPublishResult
    {
        /// <summary>初始化发布结果，将错误说明设为空字符串。 Initializes a publication result with an empty error description.</summary>
        public MqttPublishResult()
        {
            ErrorMessage = string.Empty;
        }

        /// <summary>指示 MQTT 发布操作是否成功。 Indicates whether the MQTT publish operation succeeded.</summary>
        public bool Success { get; set; }
        /// <summary>获取或设置发布报文标识符。 Gets or sets the publish packet identifier.</summary>
        public ushort PacketId { get; set; }
        /// <summary>获取或设置发布失败的说明。 Gets or sets the reason the publication failed.</summary>
        public string ErrorMessage { get; set; }

        /// <summary>创建包含报文标识符的发布成功结果。 Creates a successful publication result with the packet identifier.</summary>
        /// <param name="packetId">MQTT 发布报文标识符。 MQTT publish packet identifier.</param>
        public static MqttPublishResult Ok(ushort packetId)
        {
            return new MqttPublishResult { Success = true, PacketId = packetId, ErrorMessage = string.Empty };
        }

        /// <summary>创建包含错误说明且报文标识为 0 的失败结果。 Creates a failure result with an error description and a packet identifier of zero.</summary>
        /// <param name="message">错误说明。 Error description.</param>
        public static MqttPublishResult Fail(string message)
        {
            return new MqttPublishResult { Success = false, PacketId = 0, ErrorMessage = message ?? string.Empty };
        }
    }
}
