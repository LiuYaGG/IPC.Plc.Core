using System.Buffers.Binary;
using NModbus.IO;

namespace IPC.Plc.Communication.ModbusTcp;

// NModbus reads the MBAP prefix and payload separately. Reassemble only bytes actually
// received from the socket. Ordinary acquisition continues to use its original adapter.
internal sealed class ModbusDiagnosticStream(IStreamResource inner, Action<string, ReadOnlyMemory<byte>> capture) : IStreamResource
{
    private readonly byte[] _response = new byte[260];
    private int _received;
    private int _expected = 6;

    public int InfiniteTimeout => inner.InfiniteTimeout;
    public int ReadTimeout { get => inner.ReadTimeout; set => inner.ReadTimeout = value; }
    public int WriteTimeout { get => inner.WriteTimeout; set => inner.WriteTimeout = value; }
    public void DiscardInBuffer() { FlushReceived(); inner.DiscardInBuffer(); }
    public void Dispose() { FlushReceived(); inner.Dispose(); }

    public void Write(byte[] buffer, int offset, int count)
    {
        inner.Write(buffer, offset, count);
        capture("TX", buffer.AsMemory(offset, count));
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        int read = inner.Read(buffer, offset, count);
        var bytes = buffer.AsSpan(offset, read);
        while (!bytes.IsEmpty)
        {
            int length = Math.Min(bytes.Length, _expected - _received);
            bytes[..length].CopyTo(_response.AsSpan(_received));
            _received += length;
            bytes = bytes[length..];
            if (_received != _expected) continue;
            if (_received == 6)
            {
                int payload = BinaryPrimitives.ReadUInt16BigEndian(_response.AsSpan(4, 2));
                if (payload is > 0 and <= 254) { _expected += payload; continue; }
            }
            FlushReceived();
        }
        return read;
    }

    private void FlushReceived()
    {
        if (_received > 0) capture("RX", _response.AsMemory(0, _received));
        _received = 0;
        _expected = 6;
    }
}

/// <summary>包装 Modbus 数据流，仅在底层写入完成后标记请求已发送。 Wraps a Modbus stream and marks a request as transmitted only after the underlying write completes.</summary>
/// <param name="inner">读写 Modbus 报文的底层数据流。 The underlying stream for Modbus frames.</param>
public sealed class ModbusWriteTrackingStream(IStreamResource inner) : IStreamResource
{
    /// <summary>底层流表示无限等待的超时值。 The underlying stream’s timeout value for an indefinite wait.</summary>
    public int InfiniteTimeout => inner.InfiniteTimeout;
    /// <summary>底层流的读取超时，单位为毫秒。 Read timeout of the underlying stream in milliseconds.</summary>
    public int ReadTimeout { get => inner.ReadTimeout; set => inner.ReadTimeout = value; }
    /// <summary>底层流的写入超时，单位为毫秒。 Write timeout of the underlying stream in milliseconds.</summary>
    public int WriteTimeout { get => inner.WriteTimeout; set => inner.WriteTimeout = value; }
    /// <summary>丢弃底层流接收缓冲区中的数据。 Discards buffered input from the underlying stream.</summary>
    public void DiscardInBuffer() => inner.DiscardInBuffer();
    /// <summary>释放包装的通信流。 Disposes the wrapped communication stream.</summary>
    public void Dispose() => inner.Dispose();
    /// <summary>从底层流读取字节。 Reads bytes from the underlying stream.</summary>
    /// <param name="data">接收数据的缓冲区。 The destination buffer.</param>
    /// <param name="offset">缓冲区中开始写入的字节位置，从 0 开始。 Zero-based byte offset in the destination buffer.</param>
    /// <param name="count">最多读取的字节数。 Maximum number of bytes to read.</param>
    /// <returns>实际读取的字节数。 The number of bytes read.</returns>
    public int Read(byte[] data, int offset, int count) => inner.Read(data, offset, count);
    /// <summary>发送指定字节段，底层写入成功后记录发送状态。 Sends the specified bytes and records transmission after a successful stream write.</summary>
    /// <param name="data">包含报文的缓冲区。 The buffer containing the frame.</param>
    /// <param name="offset">起始字节位置，从 0 开始。 Zero-based offset of the first byte to send.</param>
    /// <param name="count">要写入的字节数。 Number of bytes to write.</param>
    public void Write(byte[] data, int offset, int count)
    {
        inner.Write(data, offset, count);
        IPC.Plc.Communication.Core.PlcWriteDelivery.Transmitted();
    }
}
