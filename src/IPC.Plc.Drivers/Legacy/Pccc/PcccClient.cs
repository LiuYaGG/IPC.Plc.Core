#nullable disable warnings
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Cip;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Pccc
{
    /// <summary>通过 Rockwell PCCC 读写设备数据。 Reads and writes device data over Rockwell PCCC.</summary>
    public sealed class PcccClient : IHaGuardedWriteClient, IPlcClient, IPlcBatchReadClient, IAsyncPlcClient, IAsyncPlcBatchReadClient
    {
        private const byte ExecutePcccService = 0x4B;
        private const byte TypedReadFunction = 0xA2;
        private const byte TypedWriteFunction = 0xAA;
        private const int MaxPayloadBytes = 220;

        private readonly CipClient _transport;
        private int _transaction;

        /// <summary>使用指定的连接参数初始化 Rockwell PCCC 客户端。 Initializes the Rockwell PCCC client with the supplied connection settings.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        public PcccClient(PlcConnectionOptions options)
        {
            _transport = new CipClient(options ?? throw new ArgumentNullException(nameof(options)));
            _transaction = 1;
        }

        /// <summary>获取客户端记录的当前连接状态。 Gets the connection state currently reported by the client.</summary>
        public bool IsConnected => _transport.IsConnected;
        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol => PlcProtocol.RockwellPccc;

        /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
        public void Connect() => _transport.Connect();
        /// <summary>按当前配置异步开启通信。 Opens communication asynchronously using the current settings.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public ValueTask ConnectAsync(CancellationToken cancellationToken) => _transport.ConnectAsync(cancellationToken);
        /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
        public void Disconnect() => _transport.Disconnect();
        /// <summary>异步断开当前连接并释放会话资源。 Closes the current connection asynchronously and releases session resources.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken) => _transport.DisconnectAsync(cancellationToken);

        /// <summary>读取 PCCC 数据文件并按指定类型解码。 Reads a PCCC data file and decodes the requested type.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
        public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            PcccAddress parsed = PcccAddress.Parse(address).AddElementOffset(elementOffset);
            int byteCount = ValidateByteCount(parsed, dataType, elementCount);
            byte[] data = ReadRaw(parsed, byteCount);
            object value = PcccDataCodec.Decode(parsed, dataType, data, elementCount);
            return new PlcReadResult(parsed.FileTypeCode, parsed.FileTypeName, value);
        }

        /// <summary>异步读取 PCCC 数据文件并按指定类型解码。 Reads a PCCC data file asynchronously and decodes the requested type.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
        public async ValueTask<PlcReadResult> ReadAsync(
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            PcccAddress parsed = PcccAddress.Parse(address).AddElementOffset(elementOffset);
            int byteCount = ValidateByteCount(parsed, dataType, elementCount);
            byte[] data = await ReadRawAsync(parsed, byteCount, cancellationToken).ConfigureAwait(false);
            object value = PcccDataCodec.Decode(parsed, dataType, data, elementCount);
            return new PlcReadResult(parsed.FileTypeCode, parsed.FileTypeName, value);
        }

        /// <summary>向指定 PCCC 数据文件地址写入类型化数据。 Writes typed data to a PCCC data file address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset)
        {
            PcccAddress parsed = PcccAddress.Parse(address).AddElementOffset(elementOffset);
            Exchange(BuildTypedWrite(parsed, dataType, valueText));
        }

        /// <summary>向指定 PCCC 数据文件地址写入类型化数据。 Writes typed data to a PCCC data file address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public async ValueTask WriteAsync(
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            PcccAddress parsed = PcccAddress.Parse(address).AddElementOffset(elementOffset);
            await ExchangeAsync(BuildTypedWrite(parsed, dataType, valueText), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags and returns a value or error for each request in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            return PcccBatchReadExecutor.ReadMany(requests, ReadRaw);
        }

        /// <summary>异步批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags asynchronously and returns per-request values or errors in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            return await PcccBatchReadExecutor.ReadManyAsync(requests, ReadRawAsync, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
        public void Dispose() => _transport.Dispose();

        private byte[] BuildTypedWrite(PcccAddress address, PlcDataType dataType, string valueText)
        {
            if (!address.BitNumber.HasValue)
                return BuildWriteRequest(address, PcccDataCodec.Encode(address, dataType, valueText));
            if (dataType != PlcDataType.Bool)
                throw new ArgumentException("PCCC 位地址必须使用 Bool。", nameof(dataType));

            ushort mask = (ushort)(1 << address.BitNumber.Value);
            using MemoryStream payload = new MemoryStream();
            WriteUInt16(payload, mask);
            WriteUInt16(payload, ParseBool(valueText) ? mask : (ushort)0);
            return BuildExecuteRequest(0xAB, address, 2, payload.ToArray());
        }

        private byte[] BuildReadRequest(PcccAddress address, int byteCount)
        {
            return BuildExecuteRequest(TypedReadFunction, address, byteCount, null);
        }

        private byte[] ReadRaw(PcccAddress address, int byteCount)
        {
            return Exchange(BuildReadRequest(address, byteCount));
        }

        private async ValueTask<byte[]> ReadRawAsync(
            PcccAddress address,
            int byteCount,
            CancellationToken cancellationToken)
        {
            return await ExchangeAsync(BuildReadRequest(address, byteCount), cancellationToken).ConfigureAwait(false);
        }

        private byte[] BuildWriteRequest(PcccAddress address, byte[] data)
        {
            if (data.Length > MaxPayloadBytes)
                throw new ArgumentOutOfRangeException(nameof(data), "PCCC单次写入最多220字节。");
            return BuildExecuteRequest(TypedWriteFunction, address, data.Length, data);
        }

        private byte[] BuildExecuteRequest(byte function, PcccAddress address, int byteCount, byte[] data)
        {
            address.EnsureByteRange(byteCount);
            ushort transaction = unchecked((ushort)Interlocked.Increment(ref _transaction));
            using MemoryStream stream = new MemoryStream();
            stream.WriteByte(ExecutePcccService);
            stream.WriteByte(0x02);
            stream.WriteByte(0x20);
            stream.WriteByte(0x67);
            stream.WriteByte(0x24);
            stream.WriteByte(0x01);
            stream.WriteByte(0x07);
            WriteUInt16(stream, 0x1337);
            WriteUInt32(stream, 0x49504347);
            stream.WriteByte(0x0F);
            stream.WriteByte(0x00);
            WriteUInt16(stream, transaction);
            stream.WriteByte(function);
            stream.WriteByte((byte)byteCount);
            WriteLogicalAddress(stream, address.FileNumber);
            stream.WriteByte(address.FileTypeCode);
            WriteLogicalAddress(stream, address.ElementNumber);
            WriteLogicalAddress(stream, address.SubElement);
            if (data != null)
                stream.Write(data, 0, data.Length);
            return stream.ToArray();
        }

        private byte[] Exchange(byte[] request)
        {
            return ParseResponse(_transport.SendExplicitMessage(request), RequestTransaction(request));
        }

        private async ValueTask<byte[]> ExchangeAsync(byte[] request, CancellationToken cancellationToken)
        {
            byte[] response = await _transport.SendExplicitMessageAsync(request, cancellationToken).ConfigureAwait(false);
            return ParseResponse(response, RequestTransaction(request));
        }

        private static ushort RequestTransaction(byte[] request)
        {
            int requestor = 2 + request[1] * 2;
            return BitConverter.ToUInt16(request, requestor + request[requestor] + 2);
        }

        private static byte[] ParseResponse(byte[] response, ushort transaction)
        {
            if (response == null || response.Length < 4)
                throw new InvalidOperationException("PCCC的CIP响应过短。");
            if (response[0] != (ExecutePcccService | 0x80))
                throw new InvalidOperationException("PCCC的CIP响应服务码不匹配。");
            int offset = 4 + response[3] * 2;
            if (offset > response.Length)
                throw new InvalidOperationException("PCCC的CIP附加状态长度无效。");
            if (response[2] != 0)
                throw new PlcProtocolException(
                    ClassifyCipStatus(response[2]),
                    "PCCC CIP错误: 0x" + response[2].ToString("X2"),
                    "CIP-0x" + response[2].ToString("X2"));
            if (response.Length < offset + 1 || response[offset] < 7 || response.Length < offset + response[offset] + 4)
                throw new IOException("PCCC 回复的 Requestor ID 或响应头不完整。");
            if (BitConverter.ToUInt16(response, offset + 1) != 0x1337 ||
                BitConverter.ToUInt32(response, offset + 3) != 0x49504347)
                throw new IOException("PCCC 回复的 Requestor ID 与请求不匹配。");
            offset += response[offset];
            if (response[offset] != 0x4F || BitConverter.ToUInt16(response, offset + 2) != transaction)
                throw new IOException("PCCC 回复命令或事务号与请求不匹配。");
            byte pcccStatus = response[offset + 1];
            if (pcccStatus != 0)
                throw new PlcProtocolException(
                    pcccStatus == 0x50 ? PlcReadFailureScope.Tag : PlcReadFailureScope.Device,
                    "PCCC命令错误: 0x" + pcccStatus.ToString("X2"),
                    "PCCC-0x" + pcccStatus.ToString("X2"));
            int dataOffset = offset + 4;
            byte[] data = new byte[response.Length - dataOffset];
            Buffer.BlockCopy(response, dataOffset, data, 0, data.Length);
            return data;
        }

        private static PlcReadFailureScope ClassifyCipStatus(byte status)
        {
            switch (status)
            {
                case 0x13:
                case 0x14:
                case 0x15:
                case 0x16:
                    return PlcReadFailureScope.Tag;
                default:
                    return PlcReadFailureScope.Device;
            }
        }

        private static int ValidateByteCount(PcccAddress address, PlcDataType dataType, int elementCount)
        {
            if (elementCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(elementCount));
            int byteCount = PcccDataCodec.GetByteCount(address, dataType, elementCount);
            if (byteCount <= 0 || byteCount > MaxPayloadBytes)
                throw new ArgumentOutOfRangeException(nameof(elementCount), "PCCC单次读取最多220字节，请缩小元素数量。");
            return byteCount;
        }

        private static void WriteLogicalAddress(Stream stream, int value)
        {
            if (value < 0 || value > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (value < byte.MaxValue)
            {
                stream.WriteByte((byte)value);
                return;
            }
            stream.WriteByte(byte.MaxValue);
            WriteUInt16(stream, (ushort)value);
        }

        private static bool IsCommunicationFailure(Exception exception)
        {
            return exception is IOException || exception is SocketException || exception is TimeoutException;
        }

        private static bool ParseBool(string text)
        {
            string value = (text ?? string.Empty).Trim();
            if (value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("on", StringComparison.OrdinalIgnoreCase)) return true;
            if (value == "0" || value.Equals("false", StringComparison.OrdinalIgnoreCase) || value.Equals("off", StringComparison.OrdinalIgnoreCase)) return false;
            return bool.Parse(value);
        }

        private static void WriteUInt16(Stream stream, ushort value)
        {
            stream.WriteByte((byte)value);
            stream.WriteByte((byte)(value >> 8));
        }

        private static void WriteUInt32(Stream stream, uint value)
        {
            WriteUInt16(stream, (ushort)value);
            WriteUInt16(stream, (ushort)(value >> 16));
        }
    }
}
