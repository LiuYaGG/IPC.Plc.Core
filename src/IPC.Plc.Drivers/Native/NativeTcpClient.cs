using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native;

/// <summary>串行处理 TCP 或可选 UDP 请求，管理连接和超时。 Serializes TCP or optional UDP exchanges and manages connections and timeouts.</summary>
public abstract class NativeTcpClient : IPlcClient, IAsyncPlcClient, IHaGuardedWriteClient, IPlcClientCapabilityProvider
{
    private readonly string host;
    private readonly int port;
    private readonly int timeoutMs;
    private readonly SemaphoreSlim gate = new(1);
    private TcpClient? socket;
    private UdpClient? datagramSocket;
    private readonly bool useDatagrams;
    private bool disposed;
    internal PlcClientCapabilities DriverCapabilities { private get; set; } = new();
    /// <summary>返回客户端驱动能力的副本。 Returns a copy of the client's driver capabilities.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public PlcClientCapabilities GetCapabilities() => DriverCapabilities.Clone();
    /// <summary>指示是否允许诊断工具捕获收发帧。 Indicates whether diagnostics may capture transmitted and received frames.</summary>
    public bool AllowsDiagnosticFrameCapture => true;
    /// <summary>获取本地绑定端口，0 表示由系统分配。 Gets the local port to bind. Zero lets the system choose.</summary>
    protected virtual int LocalPort => 0;

    /// <summary>校验主机和端口，并将超时时间限定在 100 至 60000 毫秒之间。 Validates the host and port and clamps the timeout to 100–60000 milliseconds.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="supportsUdp">是否支持 UDP 传输。 Whether UDP transport is supported.</param>
    protected NativeTcpClient(PlcConnectionOptions options, bool supportsUdp = false)
    {
        useDatagrams = supportsUdp && options.Transport == NetworkTransport.Udp;
        if ((!useDatagrams && options.Transport != NetworkTransport.Tcp) || string.IsNullOrWhiteSpace(options.Host) || options.Port is < 1 or > 65535)
            throw new ArgumentException("A supported network transport, host and port between 1 and 65535 are required.");
        host = options.Host.Trim();
        port = options.Port;
        timeoutMs = Math.Clamp(options.TimeoutMilliseconds, 100, 60000);
    }

    /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    /// <summary>指示 TCP 套接字是否已连接或 UDP 套接字是否已创建。 Indicates whether TCP is connected or a UDP socket has been created.</summary>
    public bool IsConnected => Volatile.Read(ref socket)?.Connected == true || Volatile.Read(ref datagramSocket) != null;
    /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
    public void Connect() => ConnectAsync(default).AsTask().GetAwaiter().GetResult();
    /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
    public void Disconnect() => DisconnectAsync(default).AsTask().GetAwaiter().GetResult();
    /// <summary>按指定数据类型和元素范围读取标签。 Reads a tag using the requested type and element range.</summary>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
    public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset) =>
        ReadAsync(address, dataType, elementCount, elementOffset, default).AsTask().GetAwaiter().GetResult();
    /// <summary>按指定类型解析文本并写入目标地址。 Parses the text as the requested type and writes it to the target address.</summary>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    public void Write(string address, PlcDataType dataType, string valueText, int elementOffset) =>
        WriteAsync(address, dataType, valueText, elementOffset, default).AsTask().GetAwaiter().GetResult();
    /// <summary>异步读取指定类型和元素范围的标签值。 Reads a tag asynchronously using the requested type and element range.</summary>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
    public abstract ValueTask<PlcReadResult> ReadAsync(string address, PlcDataType dataType, int elementCount, int elementOffset, CancellationToken cancellationToken);
    /// <summary>按指定类型解析文本并异步写入目标地址。 Parses the text as the requested type and writes it asynchronously to the target address.</summary>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="dataType">标签的数据类型。 Tag data type.</param>
    /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
    /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    public abstract ValueTask WriteAsync(string address, PlcDataType dataType, string valueText, int elementOffset, CancellationToken cancellationToken);

    /// <summary>按当前配置异步开启通信。 Opens communication asynchronously using the current settings.</summary>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    public async ValueTask ConnectAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (IsConnected) return;
            Close();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeoutMs);
            if (useDatagrams)
            {
                var candidateUdp = LocalPort == 0 ? new UdpClient() : new UdpClient(LocalPort);
                try
                {
                    await candidateUdp.Client.ConnectAsync(host, port, deadline.Token).ConfigureAwait(false);
                    datagramSocket = candidateUdp;
                    return;
                }
                catch { candidateUdp.Dispose(); throw; }
            }
            var candidate = LocalPort == 0 ? new TcpClient() : new TcpClient(new IPEndPoint(IPAddress.Any, LocalPort));
            candidate.NoDelay = true;
            try
            {
                await candidate.ConnectAsync(host, port, deadline.Token).ConfigureAwait(false);
                await InitializeSessionAsync(candidate.GetStream(), deadline.Token).ConfigureAwait(false);
                socket = candidate;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                candidate.Dispose();
                throw new TimeoutException("PLC connection timed out.");
            }
            catch (InvalidDataException error)
            {
                candidate.Dispose();
                throw new PlcProtocolException(PlcReadFailureScope.Session, error.Message, innerException: error);
            }
            catch { candidate.Dispose(); throw; }
        }
        finally { gate.Release(); }
    }

    /// <summary>异步断开当前连接并释放会话资源。 Closes the current connection asynchronously and releases session resources.</summary>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    public async ValueTask DisconnectAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { Close(); }
        finally { gate.Release(); }
    }

    /// <summary>建立 TCP 连接后执行协议握手，默认无需握手。 Performs the protocol handshake after TCP connection. The default performs no handshake.</summary>
    /// <param name="stream">已连接的 TCP 网络流。 Connected TCP network stream.</param>
    /// <param name="token">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    protected virtual ValueTask InitializeSessionAsync(NetworkStream stream, CancellationToken token) => ValueTask.CompletedTask;

    /// <summary>发送请求并读取以指定字节结尾的响应帧。 Sends a request and reads a reply up to and including the terminator byte.</summary>
    /// <param name="request">编码后的请求帧。 Encoded request frame.</param>
    /// <param name="terminator">标识响应帧结束的字节。 Byte that terminates the reply frame.</param>
    /// <param name="writing">请求是否执行写入，以便发送前进行写权限检查。 Whether the request writes data and requires a pre-send write check.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>从设备接收的响应帧。 Reply frame received from the device.</returns>
    protected ValueTask<byte[]> ExchangeAsync(byte[] request, byte terminator, bool writing, CancellationToken cancellationToken) =>
        ExchangeFrameAsync(request, writing, (stream, token) => ReadDelimitedAsync(stream, terminator, token), cancellationToken);

    // FA-M3 binary frames have a four-byte header and a big-endian payload length.
    /// <summary>按 FA-M3 四字节帧头中的大端长度读取响应。 Reads the reply using the big-endian length in the four-byte FA-M3 header.</summary>
    /// <param name="request">编码后的请求帧。 Encoded request frame.</param>
    /// <param name="writing">请求是否执行写入，以便发送前进行写权限检查。 Whether the request writes data and requires a pre-send write check.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>从设备接收的响应帧。 Reply frame received from the device.</returns>
    protected ValueTask<byte[]> ExchangeLengthPrefixedAsync(byte[] request, bool writing, CancellationToken cancellationToken) =>
        ExchangeFrameAsync(request, writing, ReadLengthPrefixedAsync, cancellationToken);

    /// <summary>发送 TCP 请求并调用自定义网络流读取器接收响应。 Sends a TCP request and reads the reply with a custom network stream reader.</summary>
    /// <param name="request">编码后的请求帧。 Encoded request frame.</param>
    /// <param name="writing">请求是否执行写入，以便发送前进行写权限检查。 Whether the request writes data and requires a pre-send write check.</param>
    /// <param name="readFrame">从响应流中读取一个完整帧的异步函数。 Asynchronous function that reads one complete frame from the response stream.</param>
    /// <param name="token">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>从设备接收的响应帧。 Reply frame received from the device.</returns>
    protected ValueTask<byte[]> ExchangeCustomAsync(byte[] request, bool writing,
        Func<NetworkStream, CancellationToken, ValueTask<byte[]>> readFrame, CancellationToken token) =>
        ExchangeFrameAsync(request, writing, (stream, ct) => readFrame((NetworkStream)stream, ct), token);

    /// <summary>串行收发一帧，使用指定读取器解析 TCP 流或单个 UDP 数据报。 Serializes a frame exchange using the supplied reader for a TCP stream or one UDP datagram.</summary>
    /// <param name="request">编码后的请求帧。 Encoded request frame.</param>
    /// <param name="writing">请求是否执行写入，以便发送前进行写权限检查。 Whether the request writes data and requires a pre-send write check.</param>
    /// <param name="readFrame">从响应流中读取一个完整帧的异步函数。 Asynchronous function that reads one complete frame from the response stream.</param>
    /// <param name="token">用于请求取消操作的令牌。 Token used to request cancellation.</param>
    /// <returns>从设备接收的响应帧。 Reply frame received from the device.</returns>
    protected async ValueTask<byte[]> ExchangeFrameAsync(byte[] request, bool writing,
        Func<Stream, CancellationToken, ValueTask<byte[]>> readFrame, CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var stream = socket?.GetStream();
            if (stream == null && datagramSocket == null) throw new IOException("PLC is not connected.");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(timeoutMs);
            if (writing) await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
            try
            {
                if (datagramSocket != null)
                {
                    await datagramSocket.SendAsync(request, deadline.Token).ConfigureAwait(false);
                    PlcDiagnosticTrace.Record("TX", request);
                    var packet = await datagramSocket.ReceiveAsync(deadline.Token).ConfigureAwait(false);
                    PlcDiagnosticTrace.Record("RX", packet.Buffer);
                    using var data = new MemoryStream(packet.Buffer, false);
                    var decoded = await readFrame(data, deadline.Token).ConfigureAwait(false);
                    if (data.Position != data.Length) throw new InvalidDataException("Unexpected trailing bytes after UDP reply.");
                    return decoded;
                }
                await stream!.WriteAsync(request, deadline.Token).ConfigureAwait(false);
                PlcDiagnosticTrace.Record("TX", request);
                byte[] reply = await readFrame(stream, deadline.Token).ConfigureAwait(false);
                PlcDiagnosticTrace.Record("RX", reply);
                return reply;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                Close();
                throw new TimeoutException("PLC response timed out.");
            }
            catch (InvalidDataException error)
            {
                Close();
                throw new PlcProtocolException(PlcReadFailureScope.Session, error.Message, innerException: error);
            }
            catch { Close(); throw; } // An incomplete exchange can leave an old reply on the stream.
        }
        finally { gate.Release(); }
    }

    private static async ValueTask<byte[]> ReadDelimitedAsync(Stream stream, byte terminator, CancellationToken token)
    {
        using var frame = new MemoryStream();
        byte[] buffer = new byte[512];
        while (frame.Length < 65536)
        {
            int count = await stream.ReadAsync(buffer, token).ConfigureAwait(false);
            if (count == 0) throw new EndOfStreamException("PLC closed the connection during a frame.");
            if (frame.Length + count > 65536) throw new InvalidDataException("PLC response exceeds the frame limit.");
            int end = Array.IndexOf(buffer, terminator, 0, count);
            if (end >= 0 && end != count - 1) throw new InvalidDataException("Unexpected bytes after the PLC response.");
            frame.Write(buffer, 0, count);
            if (end >= 0) return frame.ToArray();
        }
        throw new InvalidDataException("PLC response exceeds the frame limit.");
    }

    private static async ValueTask<byte[]> ReadLengthPrefixedAsync(Stream stream, CancellationToken token)
    {
        byte[] header = new byte[4];
        await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
        int size = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(2));
        if (size > 512) throw new InvalidDataException("FA-M3 response exceeds maximum payload length.");
        byte[] frame = new byte[4 + size];
        header.CopyTo(frame, 0);
        await stream.ReadExactlyAsync(frame.AsMemory(4), token).ConfigureAwait(false);
        return frame;
    }

    private void Close()
    {
        datagramSocket?.Dispose();
        datagramSocket = null;
        socket?.Dispose();
        socket = null;
    }

    /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
    public void Dispose()
    {
        gate.Wait();
        try { disposed = true; Close(); }
        finally { gate.Release(); }
        GC.SuppressFinalize(this);
    }
}
