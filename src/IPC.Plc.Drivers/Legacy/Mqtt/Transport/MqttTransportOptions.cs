namespace IPC.Plc.Drivers.Mqtt.Transport;

internal sealed class MqttTransportOptions
{
    public required string Host { get; init; }
    public required int Port { get; init; }
    public string ClientId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public bool UseTls { get; init; }
    public bool AllowUntrustedCertificates { get; init; }
    public string ClientCertificatePath { get; init; } = string.Empty;
    public string ClientCertificatePassword { get; init; } = string.Empty;
    public string ServerCertificateThumbprint { get; init; } = string.Empty;
    public string CaCertificatePath { get; init; } = string.Empty;
    public int KeepAliveSeconds { get; init; } = 30;

    public static int ClampPort(int port) => port < 1 ? 1883 : Math.Min(port, 65535);
    public static int ClampKeepAliveSeconds(int seconds) => seconds < 5 ? 30 : Math.Min(seconds, 3600);
    public static int ClampQos(int qos) => Math.Clamp(qos, 0, 2);
}
