using System.Globalization;
using System.Text;
using System.Text.Json;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Panasonic;

/// <summary>Panasonic FP7 MEWTOCOL7-COM TCP/UDP (read only) 协议驱动，提供客户端工厂和标签校验。 Driver for Panasonic FP7 MEWTOCOL7-COM TCP/UDP (read only) with client creation and tag validation.</summary>
public sealed class Fp7MewtocolDriver() : NativeProtocolDriver("native.panasonic-fp7", "Panasonic FP7 MEWTOCOL7-COM TCP/UDP (read only)", 32769, supportsUdp: true)
{
    /// <summary>为指定设备构造网络客户端。 Creates a network client for the specified device.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    protected override NativeTcpClient CreateTcpClient(PlcConnectionOptions options) => new Fp7MewtocolClient(options);
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() =>
        new Dictionary<PlcDataType, string> { [PlcDataType.String] = "CPU.STATUS" };
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var capabilities = base.GetCapabilities();
        capabilities.SupportsWrite = false;
        return capabilities;
    }
    /// <summary>返回连接参数定义，包括默认值和取值限制。 Returns connection parameter definitions, including defaults and constraints.</summary>
    /// <returns>可用于生成连接配置表单的参数列表。 Parameter list for building a connection settings form.</returns>
    public override IList<PlcConnectionParameterDefinition> GetConnectionParameters()
    {
        var parameters = base.GetConnectionParameters();
        parameters.Add(new() { Key = "driverOptions.fp7Station", Label = "站号", ParameterType = "text", DefaultValue = "EEE" });
        return parameters;
    }
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType dataType, int elementCount, int elementOffset)
    {
        try
        {
            string normalized = Fp7MewtocolClient.Validate(address, dataType, elementCount, elementOffset);
            return PlcTagValidationResult.Valid(normalized, "FP7", 0);
        }
        catch (PlcTagException e) { return PlcTagValidationResult.Invalid(address, e.Message); }
    }
}

internal sealed class Fp7MewtocolClient(PlcConnectionOptions options) : NativeTcpClient(options, supportsUdp: true)
{
    private readonly string station = GetStation(options.DriverOptionsJson);
    private int sequence = -1;

    private static string GetStation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "EEE";
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("fp7Station", out var value)) return "EEE";
        string text = (value.GetString() ?? "").Trim().ToUpperInvariant();
        if (text == "EEE") return text;
        if (text.Length is >= 1 and <= 3 && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0)
            return id.ToString("D3", CultureInfo.InvariantCulture);
        throw new ArgumentException("FP7 单站地址为 EEE 或 001 至 999。");
    }

    internal static string Validate(string address, PlcDataType type, int count, int offset)
    {
        string text = (address ?? "").Trim().ToUpperInvariant();
        if (type != PlcDataType.String || count < 1 || offset != 0)
            throw new PlcTagException("FP7 诊断返回 String，元素偏移为 0。");
        if (text is "CPU.STATUS" or "CPU.SERIES" or "CPU.MODEL") return text;
        if (text.StartsWith("MMRD:", StringComparison.Ordinal) && text.Length is > 5 and <= 4082 &&
            text.AsSpan(5).IndexOfAnyExcept("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789") == -1)
            return text;
        throw new PlcTagException("可读地址为 CPU.STATUS、CPU.SERIES、CPU.MODEL 或 MMRD: 加设备工程提供的单帧读取参数。");
    }

    public override async ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType dataType, int elementCount, int elementOffset, CancellationToken cancellationToken)
    {
        string tag = Validate(address, dataType, elementCount, elementOffset);
        bool status = tag.StartsWith("CPU.", StringComparison.Ordinal);
        string command = status ? "30STRD" : "00MMRD";
        string argument = status ? "00" : tag[5..];
        string prefix = $">@{station}{unchecked((byte)Interlocked.Increment(ref sequence)):X2}";
        string request = prefix + "#" + command + argument;
        byte[] requestBytes = Encoding.ASCII.GetBytes(request + Checksum(Encoding.ASCII.GetBytes(request)).ToString("X4") + "\r");
        byte[] reply = await ExchangeFrameAsync(requestBytes, false, ReadFrame, cancellationToken).ConfigureAwait(false);
        string result = Encoding.ASCII.GetString(reply, 14, reply.Length - 19);
        if (reply[7] == '!')
            throw new PlcProtocolException(PlcReadFailureScope.Tag, $"MEWTOCOL7 {command} error: {result}.", result);
        if (status && (result.Length < 6 || !result.StartsWith("00", StringComparison.Ordinal)))
            throw new PlcProtocolException(PlcReadFailureScope.Tag, "MEWTOCOL7 STRD did not return a readable CPU status.");
        return new PlcReadResult(0, dataType.ToString(), tag switch
        {
            "CPU.SERIES" => result.Substring(2, 2),
            "CPU.MODEL" => result.Substring(4, 2),
            _ => result
        });

        async ValueTask<byte[]> ReadFrame(Stream stream, CancellationToken token)
        {
            var buffer = new byte[4096];
            int size = 0;
            while (size < buffer.Length)
            {
                int n = await stream.ReadAsync(buffer.AsMemory(size), token).ConfigureAwait(false);
                if (n == 0) throw new EndOfStreamException("FP7 closed the connection.");
                int end = Array.IndexOf(buffer, (byte)'\r', size, n);
                size += n;
                if (end < 0) continue;
                if (end != size - 1 || size < 20 || buffer.AsSpan(0, end).ContainsAnyExceptInRange((byte)0x20, (byte)0x7e) ||
                    !buffer.AsSpan(0, 7).SequenceEqual(requestBytes.AsSpan(0, 7)) ||
                    buffer[7] is not ((byte)'$' or (byte)'!') || !buffer.AsSpan(8, 6).SequenceEqual(requestBytes.AsSpan(8, 6)))
                    throw new InvalidDataException("FP7 response header, frame number or command mismatch.");
                if (buffer[end - 1] == '&') throw new InvalidDataException("FP7 返回了分帧响应，请缩小 MMRD 单次读取范围。");
                if (!ushort.TryParse(Encoding.ASCII.GetString(buffer, end - 4, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var crc) ||
                    crc != Checksum(buffer.AsSpan(0, end - 4))) throw new InvalidDataException("FP7 response CRC mismatch.");
                return buffer[..size];
            }
            throw new InvalidDataException("MEWTOCOL7 response exceeds one 4096-character frame.");
        }
    }

    private static ushort Checksum(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (ushort)((crc & 1) == 1 ? (crc >> 1) ^ 0x8408 : crc >> 1);
        }
        return crc;
    }

    public override ValueTask WriteAsync(string address, PlcDataType dataType, string valueText, int elementOffset, CancellationToken cancellationToken) =>
        ValueTask.FromException(new PlcTagException("FP7 MEWTOCOL7-COM 诊断驱动仅支持读取。"));
}
