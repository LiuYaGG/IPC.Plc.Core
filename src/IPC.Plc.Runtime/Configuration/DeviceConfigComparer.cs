using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Runtime.Configuration;

/// <summary>比较设备配置以决定更新时能否沿用运行状态。 Compares device configurations to determine whether runtime state can be reused.</summary>
public static class DeviceConfigComparer
{
    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        WriteIndented = false
    };

    /// <summary>比较两个配置的设备更新指纹。 Compares the device update fingerprints of two configurations.</summary>
    /// <param name="current">当前设备配置。 Current device configuration.</param>
    /// <param name="input">待比较的设备配置。 Device configuration to compare.</param>
    public static bool IsSameDeviceUpdate(DeviceConfig? current, DeviceConfig? input)
    {
        if (current == null || input == null)
            return false;

        string currentFingerprint = CreateDeviceUpdateFingerprint(current.Protocol, current);
        string inputFingerprint = CreateDeviceUpdateFingerprint(input.Protocol, input);
        return string.Equals(currentFingerprint, inputFingerprint, StringComparison.Ordinal);
    }

    /// <summary>检查设备标识及影响运行状态的设置是否一致，包括启用状态。 Checks the device ID and runtime settings, including the enabled flag, for compatibility.</summary>
    /// <param name="previous">前一份配置或快照。 Previous configuration or snapshot.</param>
    /// <param name="current">当前设备配置。 Current device configuration.</param>
    public static bool CanReuseRuntimeState(DeviceConfig? previous, DeviceConfig? current)
    {
        if (previous == null || current == null)
            return false;

        if (!HasSameDeviceId(previous, current))
            return false;

        return string.Equals(
            CreateRuntimeReuseFingerprint(previous, includeEnabled: true),
            CreateRuntimeReuseFingerprint(current, includeEnabled: true),
            StringComparison.Ordinal);
    }

    /// <summary>检查启用状态切换后其余运行设置是否仍允许复用。 Checks whether runtime state can be reused after toggling the enabled flag.</summary>
    /// <param name="previous">前一份配置或快照。 Previous configuration or snapshot.</param>
    /// <param name="current">当前设备配置。 Current device configuration.</param>
    public static bool CanReuseRuntimeStateForEnabledChange(DeviceConfig? previous, DeviceConfig? current)
    {
        if (previous == null || current == null)
            return false;

        if (!HasSameDeviceId(previous, current) || previous.Enabled == current.Enabled)
            return false;

        return string.Equals(
            CreateRuntimeReuseFingerprint(previous, includeEnabled: false),
            CreateRuntimeReuseFingerprint(current, includeEnabled: false),
            StringComparison.Ordinal);
    }

    private static bool HasSameDeviceId(DeviceConfig previous, DeviceConfig current)
    {
        return !string.IsNullOrWhiteSpace(previous.Id) &&
               !string.IsNullOrWhiteSpace(current.Id) &&
               string.Equals(previous.Id, current.Id, StringComparison.OrdinalIgnoreCase);
    }

    private static string CreateRuntimeReuseFingerprint(DeviceConfig device, bool includeEnabled)
    {
        DeviceRuntimeReuseProjection projection = new DeviceRuntimeReuseProjection
        {
            Id = device.Id ?? string.Empty,
            ChannelId = device.ChannelId ?? string.Empty,
            Protocol = device.Protocol,
            Enabled = includeEnabled ? device.Enabled : null,
            // Scheduling is updated in place; only a changed endpoint/driver
            // requires replacing the actor, connection and quarantine state.
            Connection = NormalizeConnection(device.Protocol, device.Connection)
        };

        return JsonSerializer.Serialize(projection, JsonOptions);
    }

    private static string CreateDeviceUpdateFingerprint(PlcProtocol protocol, DeviceConfig device)
    {
        PlcConnectionOptions connection = NormalizeConnection(protocol, device.Connection);
        int failureRetryDelayMs = NormalizePositive(device.FailureRetryDelayMs, 1000);
        int maxFailureRetryDelayMs = NormalizePositive(device.MaxFailureRetryDelayMs, 30000);
        if (maxFailureRetryDelayMs < failureRetryDelayMs)
            maxFailureRetryDelayMs = failureRetryDelayMs;

        DeviceUpdateProjection projection = new DeviceUpdateProjection
        {
            ChannelId = device.ChannelId ?? string.Empty,
            Name = device.Name ?? string.Empty,
            Enabled = device.Enabled,
            Protocol = protocol,
            Connection = connection,
            DefaultScanRateMs = NormalizePositive(device.DefaultScanRateMs, 1000),
            FailureRetryDelayMs = failureRetryDelayMs,
            MaxFailureRetryDelayMs = maxFailureRetryDelayMs
        };

        return JsonSerializer.Serialize(projection, JsonOptions);
    }

    private static PlcConnectionOptions NormalizeConnection(PlcProtocol protocol, PlcConnectionOptions? source)
    {
        PlcConnectionOptions connection = source == null ? new PlcConnectionOptions() : new PlcConnectionOptions
        {
            Protocol = source.Protocol,
            Host = source.Host ?? string.Empty,
            Port = source.Port,
            Rack = source.Rack,
            Slot = source.Slot,
            TimeoutMilliseconds = source.TimeoutMilliseconds,
            WordOrder = source.WordOrder,
            Transport = source.Transport,
            DataBits = source.DataBits,
            SerialParity = source.SerialParity,
            SerialStopBits = source.SerialStopBits,
            Username = source.Username ?? string.Empty,
            Password = source.Password ?? string.Empty,
            OpcUaSecurityPolicy = source.OpcUaSecurityPolicy ?? "None",
            OpcUaMessageSecurityMode = source.OpcUaMessageSecurityMode ?? "None",
            OpcUaAutoTrustServerCertificate = source.OpcUaAutoTrustServerCertificate,
            OpcUaScalarStrings = source.OpcUaScalarStrings,
            OpcUaDesktopCertificateStore = source.OpcUaDesktopCertificateStore ?? string.Empty,
            OpcUaQueueSize = source.OpcUaQueueSize,
            OpcDaServerProgId = source.OpcDaServerProgId ?? string.Empty,
            OpcDaGroupName = source.OpcDaGroupName ?? string.Empty,
            DriverId = source.DriverId ?? string.Empty,
            DriverOptionsJson = source.DriverOptionsJson ?? string.Empty
        };

        connection.Protocol = protocol;
        return connection;
    }

    private static int NormalizePositive(int value, int fallback)
    {
        return value <= 0 ? fallback : value;
    }

    private sealed class DeviceUpdateProjection
    {
        public string ChannelId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public PlcProtocol Protocol { get; set; }
        public PlcConnectionOptions Connection { get; set; } = new PlcConnectionOptions();
        public int DefaultScanRateMs { get; set; }
        public int FailureRetryDelayMs { get; set; }
        public int MaxFailureRetryDelayMs { get; set; }
    }

    private sealed class DeviceRuntimeReuseProjection
    {
        public string Id { get; set; } = string.Empty;
        public string ChannelId { get; set; } = string.Empty;
        public PlcProtocol Protocol { get; set; }
        public bool? Enabled { get; set; }
        public PlcConnectionOptions Connection { get; set; } = new PlcConnectionOptions();
    }
}
