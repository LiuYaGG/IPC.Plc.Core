using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Ads;

// TCP framing and ADS command payloads from the TwinCAT ADS/AMS specification.
internal sealed class AdsDirectConnection : IDisposable
{
    private const int TcpHeaderSize = 6;
    private const int AmsHeaderSize = 32;
    internal const int MaxDataSize = 1024 * 1024;

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly byte[] _remoteNetId;
    private readonly byte[] _localNetId;
    private readonly ushort _remotePort;
    private readonly ushort _localPort;
    private readonly int _timeout;
    private uint _invokeId;
    private int _closed;

    private AdsDirectConnection(TcpClient client, byte[] remoteNetId, byte[] localNetId, ushort remotePort, int timeout)
    {
        _client = client;
        _stream = client.GetStream();
        _remoteNetId = remoteNetId;
        _localNetId = localNetId;
        _remotePort = remotePort;
        // Separate concurrent TCP connections also use distinct AMS source ports.
        int socketPort = ((IPEndPoint)client.Client.LocalEndPoint!).Port;
        _localPort = checked((ushort)(socketPort | 0x8000));
        _timeout = timeout;
    }

    public bool IsOpen => Volatile.Read(ref _closed) == 0;

    public static async Task<AdsDirectConnection> ConnectAsync(string host, int tcpPort, ushort adsPort,
        byte[]? targetId, byte[]? sourceId, int timeout, CancellationToken token)
    {
        var client = new TcpClient { NoDelay = true };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        try
        {
            await client.ConnectAsync(host, tcpPort, deadline.Token).ConfigureAwait(false);
            targetId ??= DefaultNetId((IPEndPoint)client.Client.RemoteEndPoint!, "目标");
            sourceId ??= DefaultNetId((IPEndPoint)client.Client.LocalEndPoint!, "本机");
            return new AdsDirectConnection(client, targetId, sourceId, adsPort, timeout);
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            client.Dispose();
            throw new TimeoutException("ADS TCP 连接超时。", ex);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    internal static byte[]? ParseNetId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string[] parts = value!.Trim().Split('.');
        var bytes = new byte[6];
        if (parts.Length == 6)
        {
            for (int i = 0; i < parts.Length; i++)
                if (!byte.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i]))
                    throw new FormatException("AMS Net ID 应包含六个 0 到 255 的十进制数字，例如 192.168.1.20.1.1。");
            return bytes;
        }
        throw new FormatException("AMS Net ID 应包含六个 0 到 255 的十进制数字，例如 192.168.1.20.1.1。");
    }

    private static byte[] DefaultNetId(IPEndPoint endpoint, string label)
    {
        IPAddress address = endpoint.Address;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException($"使用 IPv6 时需要明确配置{label} AMS Net ID。");
        byte[] ip = address.GetAddressBytes();
        return new[] { ip[0], ip[1], ip[2], ip[3], (byte)1, (byte)1 };
    }

    public async Task ProbeAsync(CancellationToken token)
    {
        byte[] response = await ExchangeAsync(4, Array.Empty<byte>(), 8, token).ConfigureAwait(false);
        CheckResult(response);
        if (response.Length != 8) throw new PlcCommunicationException("ADS Read State 响应长度不正确。");
    }

    public async Task<byte[]> ReadAsync(uint group, uint offset, int count, CancellationToken token)
    {
        byte[] request = new byte[12];
        PutUInt(request, 0, group);
        PutUInt(request, 4, offset);
        PutUInt(request, 8, (uint)count);
        byte[] response = await ExchangeAsync(2, request, count + 8, token).ConfigureAwait(false);
        return ReadData(response, count);
    }

    public async Task WriteAsync(uint group, uint offset, byte[] data, CancellationToken token)
    {
        byte[] request = new byte[12 + data.Length];
        PutUInt(request, 0, group);
        PutUInt(request, 4, offset);
        PutUInt(request, 8, (uint)data.Length);
        data.CopyTo(request, 12);
        byte[] response = await ExchangeAsync(3, request, 4, token, group == 0xF005).ConfigureAwait(false);
        CheckResult(response);
    }

    public async Task<byte[]> ReadWriteAsync(uint group, uint offset, int count, byte[] data, CancellationToken token)
    {
        byte[] request = new byte[16 + data.Length];
        PutUInt(request, 0, group);
        PutUInt(request, 4, offset);
        PutUInt(request, 8, (uint)count);
        PutUInt(request, 12, (uint)data.Length);
        data.CopyTo(request, 16);
        byte[] response = await ExchangeAsync(9, request, count + 8, token, group == 0xF081).ConfigureAwait(false);
        return ReadData(response, count);
    }

    private static byte[] ReadData(byte[] response, int maxLength)
    {
        CheckResult(response);
        if (response.Length < 8 || GetUInt(response, 4) != response.Length - 8 || response.Length - 8 > maxLength)
            throw new PlcCommunicationException("ADS 返回的数据长度不正确。");
        return response.AsSpan(8).ToArray();
    }

    private async Task<byte[]> ExchangeAsync(ushort command, byte[] data, int maxResponseData, CancellationToken token, bool write = false)
    {
        token.ThrowIfCancellationRequested();
        if (maxResponseData < 4 || maxResponseData > MaxDataSize + 8 || data.Length > MaxDataSize + 16)
            throw new ArgumentOutOfRangeException(nameof(data), "ADS 请求超出驱动支持的数据长度。");
        uint invokeId = unchecked(++_invokeId);
        byte[] request = new byte[TcpHeaderSize + AmsHeaderSize + data.Length];
        PutUInt(request, 2, (uint)(AmsHeaderSize + data.Length));
        _remoteNetId.CopyTo(request, TcpHeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(12), _remotePort);
        _localNetId.CopyTo(request, 14);
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(20), _localPort);
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(22), command);
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(24), 4);
        PutUInt(request, 26, (uint)data.Length);
        PutUInt(request, 34, invokeId);
        data.CopyTo(request, TcpHeaderSize + AmsHeaderSize);

        if (write) await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(_timeout);
        byte[] response;
        try
        {
            await _stream.WriteAsync(request, deadline.Token).ConfigureAwait(false);
            if (write) PlcWriteDelivery.Transmitted();
            var prefix = new byte[TcpHeaderSize];
            await _stream.ReadExactlyAsync(prefix, deadline.Token).ConfigureAwait(false);
            uint frameLength = GetUInt(prefix, 2);
            if (prefix[0] != 0 || prefix[1] != 0 || frameLength < AmsHeaderSize || frameLength > AmsHeaderSize + maxResponseData)
                throw new PlcCommunicationException("ADS TCP 帧头或长度不正确。");
            response = new byte[(int)frameLength];
            await _stream.ReadExactlyAsync(response, deadline.Token).ConfigureAwait(false);
            if (!response.AsSpan(0, 6).SequenceEqual(_localNetId) || BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(6)) != _localPort ||
                BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(16)) != command ||
                BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(18)) != 5 ||
                GetUInt(response, 20) != response.Length - AmsHeaderSize || GetUInt(response, 28) != invokeId)
                throw new PlcCommunicationException("ADS 响应没有匹配请求。");
            // Router-generated errors need not come from the addressed ADS runtime.
            if (GetUInt(response, 24) == 0 && (!response.AsSpan(8, 6).SequenceEqual(_remoteNetId) ||
                BinaryPrimitives.ReadUInt16LittleEndian(response.AsSpan(14)) != _remotePort))
                throw new PlcCommunicationException("ADS 响应来自其他 AMS 地址。");
        }
        catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
        {
            Dispose();
            throw new TimeoutException("ADS 响应超时。", ex);
        }
        catch
        {
            Dispose();
            throw;
        }
        uint error = GetUInt(response, 24);
        if (error != 0)
        {
            Dispose();
            throw new PlcCommunicationException($"AMS 路由或设备访问失败（0x{error:X}），请检查 AMS 路由、Net ID 和 ADS 端口。");
        }
        return response.AsSpan(AmsHeaderSize).ToArray();
    }

    private static void CheckResult(byte[] response)
    {
        if (response.Length < 4) throw new PlcCommunicationException("ADS 响应缺少结果代码。");
        uint result = GetUInt(response, 0);
        if (result != 0) throw Error(result);
    }

    internal static PlcProtocolException Error(uint result)
    {
        var scope = result is >= 0x701 and <= 0x706 or 0x70B or 0x70C or 0x710 or 0x711 or 0x714 or 0x721 or 0x722 or 0x723
            ? PlcReadFailureScope.Tag : PlcReadFailureScope.Device;
        return new PlcProtocolException(scope, $"ADS 请求失败（0x{result:X}）。", $"ADS-{result:X}");
    }

    internal static uint GetUInt(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
    internal static void PutUInt(byte[] bytes, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offset), value);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 0) _client.Dispose();
    }
}
