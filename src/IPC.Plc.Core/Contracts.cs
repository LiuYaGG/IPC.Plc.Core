using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;
using IPC.Runtime.Values;

namespace IPC.Plc.Core;

internal sealed class DeviceDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public PlcConnectionOptions Connection { get; set; } = new();
    public int ScanRateMs { get; set; }
    public int RetryMs { get; set; }
    public int MaxRetryMs { get; set; }
    public bool Enabled { get; set; }
    public ChannelConfig? Channel { get; set; }
    public TagDefinition[] Tags { get; set; } = Array.Empty<TagDefinition>();
}

internal sealed class TagDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string GroupId { get; set; } = "";
    public string GroupName { get; set; } = "";
    public bool GroupEnabled { get; set; }
    public ScalingConfig Scaling { get; set; } = null!;
    public TagAlarmConfig Alarm { get; set; } = null!;
    public int GroupScanRateMs { get; set; }
    public PlcDataType DataType { get; set; }
    public TagAccessMode Access { get; set; }
    public int Count { get; set; }
    public int Offset { get; set; }
    public int ScanRateMs { get; set; }
    public bool Enabled { get; set; }
}

internal sealed class Sample
{
    public string TagId { get; set; } = "";
    public object? Value { get; set; }
    public TagQuality Quality { get; set; }
    public DateTime Timestamp { get; set; }
    public string Error { get; set; } = "";
    public bool IsIsolated { get; set; }
}

/// <summary>设备状态和读取统计的快照。 A snapshot of device status and read statistics.</summary>
public sealed class PlcStatus : EventArgs
{
    /// <summary>注册设备时指定的名称。 The name used to register the device.</summary>
    public string DeviceName { get; set; } = "";
    /// <summary>设备的运行状态，例如 Online、Offline 或 Stopped。 The device state, such as Online, Offline or Stopped.</summary>
    public string Status { get; set; } = "";
    /// <summary>运行时是否将设备标记为已连接。 Whether the runtime considers the device connected.</summary>
    public bool IsConnected { get; set; }
    /// <summary>设备最近的错误说明，无错误时为空字符串。 The latest device error, or an empty string if none is reported.</summary>
    public string LastError { get; set; } = "";
    /// <summary>最近一次通信成功的本地时间。尚未成功时为 DateTime.MinValue。 The local time of the last successful communication, or DateTime.MinValue before the first success.</summary>
    public DateTime LastSuccessTime { get; set; }
    /// <summary>设备的累计点位读取次数，批读按点位计数。 The total number of tag reads, counting each tag in a batch separately.</summary>
    public long TotalReads { get; set; }
    /// <summary>设备累计读取失败的点位次数。 The total number of failed tag reads on this device.</summary>
    public long FailedReads { get; set; }
    /// <summary>设备连续通信失败的次数，通信恢复后清零。 The number of consecutive device communication failures, reset on recovery.</summary>
    public int ConsecutiveFailures { get; set; }

    internal PlcStatus Copy() => (PlcStatus)MemberwiseClone();
}

/// <summary>单项写入的执行状态，独立于写后回读结果。 The outcome of one write, independent of read-back.</summary>
public enum WriteOutcome
{
    /// <summary>写入校验失败或执行时报错。 Validation or execution failed.</summary>
    Failed,
    /// <summary>驱动已接受写入。需要确认实际值时请检查回读结果。 The driver accepted the write. Check the read-back result to verify the actual value.</summary>
    Accepted,
    /// <summary>请求可能已执行。重试前应先核对设备状态。 The request may have taken effect. Verify the device state before retrying.</summary>
    Unknown,
    /// <summary>请求在发送前被取消。 The request was canceled before transmission.</summary>
    Canceled
}

/// <summary>单项写入的状态、错误信息及可用的回读值。 The status, error and available read-back value for one write.</summary>
public sealed class WriteResult
{
    /// <summary>写入结果。若为 Unknown，操作可能已生效，请勿直接重试。 The write outcome. If it is Unknown, verify the device state before retrying because the write may have taken effect.</summary>
    public WriteOutcome Outcome { get; internal set; }
    /// <summary>写入后是否读到有效值。该值仍可能与目标值不同。 Whether a valid value was read back after the write. It may differ from the requested value.</summary>
    public bool ReadBackSucceeded { get; internal set; }
    /// <summary>成功回读的完整点位值，未成功回读时为 null。 The full tag value read back, or null if read-back did not succeed.</summary>
    public object? ReadBackValue { get; internal set; }
    /// <summary>驱动是否已接受写入。回读状态见 <see cref="ReadBackSucceeded"/>。 Whether the driver accepted the write. See <see cref="ReadBackSucceeded"/> for read-back status.</summary>
    public bool Success { get; set; }
    /// <summary>写入或回读的诊断信息，无消息时为空字符串。 Diagnostic text for the write or read-back, or an empty string if none is available.</summary>
    public string Error { get; set; } = "";
}
