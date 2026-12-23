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
    public TagDefinition[] Tags { get; set; } = Array.Empty<TagDefinition>();
}

internal sealed class TagDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string GroupId { get; set; } = "";
    public string GroupName { get; set; } = "";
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

public sealed class PlcStatus : EventArgs
{
    public string DeviceName { get; set; } = "";
    public string Status { get; set; } = "";
    public bool IsConnected { get; set; }
    public string LastError { get; set; } = "";
    public DateTime LastSuccessTime { get; set; }
    public long TotalReads { get; set; }
    public long FailedReads { get; set; }
    public int ConsecutiveFailures { get; set; }

    internal PlcStatus Copy() => (PlcStatus)MemberwiseClone();
}

public enum WriteOutcome
{
    Failed,
    Accepted,
    Unknown,
    Canceled
}

public sealed class WriteResult
{
    /// <summary>Unknown 表示写入可能已执行，不应盲目重试。</summary>
    public WriteOutcome Outcome { get; internal set; }
    /// <summary>仅表示写入后读到了有效值，不代表该值一定与目标相等。</summary>
    public bool ReadBackSucceeded { get; internal set; }
    public object? ReadBackValue { get; internal set; }
    public bool Success { get; set; }
    public string Error { get; set; } = "";
}
