/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Drivers.Mqtt.Sparkplug
* 项目描述 ：
* 类 名 称 ：SparkplugPayload
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Drivers.Mqtt.Sparkplug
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
namespace IPC.Plc.Drivers.Mqtt.Sparkplug;

/// <summary>包含时间戳、序列号和指标的 Sparkplug B 消息体。 Represents a Sparkplug B payload with a timestamp, sequence number and metrics.</summary>
public sealed class SparkplugPayload
{
    /// <summary>创建指标列表为空、时间戳为当前 UTC 时间的消息体。 Creates a payload with no metrics and the current UTC timestamp.</summary>
    public SparkplugPayload()
    {
        Timestamp = DateTimeOffset.UtcNow;
        Metrics = new List<SparkplugMetric>();
    }

    /// <summary>获取或设置整个消息体的时间戳。 Gets or sets the timestamp for the entire payload.</summary>
    public DateTimeOffset Timestamp { get; set; }
    /// <summary>获取或设置 Sparkplug 消息序列号。 Gets or sets the Sparkplug message sequence number.</summary>
    public uint Sequence { get; set; }
    /// <summary>获取或设置消息的唯一标识符。 Gets or sets the unique message identifier.</summary>
    public string Uuid { get; set; } = string.Empty;
    /// <summary>获取或设置消息携带的自定义二进制内容。 Gets or sets custom binary content carried by the payload.</summary>
    public byte[] Body { get; set; } = Array.Empty<byte>();
    /// <summary>获取消息中的指标集合。 Gets the metrics included in the payload.</summary>
    public IList<SparkplugMetric> Metrics { get; }
}
