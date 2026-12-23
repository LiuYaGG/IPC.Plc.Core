#nullable disable warnings
/*----------------------------------------------------------------
* 椤圭洰鍚嶇О 锛欼PC.Plc.Communication.MitsubishiSerial
* 椤圭洰鎻忚堪 锛?* 绫?鍚?绉?锛歁itsubishiSerialClient
* 绫?鎻?杩?锛?* 鎵€鍦ㄧ殑鍩?锛?* 鍛藉悕绌洪棿 锛欼PC.Plc.Communication.MitsubishiSerial
* 鏈哄櫒鍚嶇О 锛歎NKNOWN 
* CLR 鐗堟湰 锛?0.0.0
* 浣?   鑰?锛歩pc
* 鍒涘缓鏃堕棿 锛?026-06-23 17:52:06
* 鏇存柊鏃堕棿 锛?026-06-23 17:52:06
* 鐗?鏈?鍙?锛歷1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Drivers.Legacy.Mitsubishi;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.MitsubishiMc;

namespace IPC.Plc.Communication.MitsubishiSerial
{
    
    
    
    
    
    
    
    
    
    /// <summary>通过 Mitsubishi FX Serial 读写设备数据。 Reads and writes device data over Mitsubishi FX Serial.</summary>
    public sealed class MitsubishiSerialClient : IPlcClient, IPlcBatchReadClient, IAsyncPlcBatchWriteClient
    {
        private const byte Stx = 0x02;
        private const byte Etx = 0x03;
        private const byte Ack = 0x06;
        private const byte Nak = 0x15;
        private const int MaxWordPoints = 64;
        private const int MaxBitPoints = 255;

        private readonly PlcConnectionOptions _options;
        private readonly Encoding _stringEncoding;
        private IPC.Plc.Drivers.Legacy.SharedSerialPortLease _channelLease;
        private SerialPort _serialPort;

        /// <summary>使用指定的连接参数初始化 Mitsubishi FX Serial 客户端。 Initializes the Mitsubishi FX Serial client with the supplied connection settings.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        public MitsubishiSerialClient(PlcConnectionOptions options)
        {
            if (options == null)
                throw new ArgumentNullException("options");
            _options = options;
            _stringEncoding = PlcStringEncoding.Resolve(options, Encoding.ASCII);
        }

        /// <summary>获取客户端记录的当前连接状态。 Gets the connection state currently reported by the client.</summary>
        public bool IsConnected
        {
            get { return _channelLease != null && _channelLease.IsOpen; }
        }

        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol
        {
            get { return PlcProtocol.MitsubishiSerial; }
        }

        /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
        public void Connect()
        {
            Disconnect();

            _channelLease = IPC.Plc.Drivers.Legacy.SharedSerialPortRegistry.Acquire(
                _options,
                PlcProtocol.MitsubishiSerial,
                7);
            _serialPort = _channelLease.Port;
        }

        /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
        public void Disconnect()
        {
            if (_channelLease != null)
            {
                _channelLease.Dispose();
                _channelLease = null;
                _serialPort = null;
            }
        }

        /// <summary>按指定数据类型和元素范围读取标签。 Reads a tag using the requested type and element range.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
        public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            EnsureConnected();
            if (elementCount <= 0)
                throw new ArgumentOutOfRangeException("elementCount");
            if (elementOffset < 0)
                throw new ArgumentOutOfRangeException("elementOffset");

            MitsubishiSerialAddress serialAddress = BuildAddress(address, dataType, elementOffset);
            if (dataType == PlcDataType.Bool)
                return ReadBool(serialAddress);
            if (dataType == PlcDataType.BoolArray)
                return ReadBoolArray(serialAddress, elementCount);

            int wordCount = McDataCodec.GetWordCount(dataType, elementCount, elementOffset);
            byte[] data = ReadWordsSegmented(serialAddress, wordCount);
            object value = McDataCodec.Decode(dataType, data, elementCount, elementOffset, _stringEncoding);
            return new PlcReadResult(0, GetTypeName(dataType), value);
        }

        /// <summary>批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags and returns a value or error for each request in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            EnsureConnected();
            return MitsubishiBatchReadExecutor.ReadMany(requests, new MitsubishiBatchReadContext<MitsubishiSerialAddress>
            {
                BuildAddress = BuildAddress,
                StringEncoding = _stringEncoding,
                GetAreaKey = delegate(MitsubishiSerialAddress address)
                {
                    return address.DeviceName + "|" + address.DeviceCode + "|" + address.IsBitDevice;
                },
                GetDeviceNumber = delegate(MitsubishiSerialAddress address) { return address.DeviceNumber; },
                GetBitOffset = delegate(MitsubishiSerialAddress address) { return address.BitOffset; },
                IsBitDevice = delegate(MitsubishiSerialAddress address) { return address.IsBitDevice; },
                AddDeviceOffset = delegate(MitsubishiSerialAddress address, int offset) { return address.AddDeviceOffset(offset); },
                ReadWords = ReadWordsSegmented,
                ReadBits = ReadBitsSegmented,
                MaxWordPoints = MaxWordPoints,
                MaxBitPoints = MaxBitPoints,
                GetTypeName = GetTypeName
            });
        }

        /// <summary>写入标签。此重载的字符串容量默认为 82 字节，其他容量请显式指定。 Writes a tag. This overload defaults to 82 bytes for strings. Supply an explicit capacity for other sizes.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset)
        {
            int defaultElementCount = McDataCodec.DefaultWriteCapacity(dataType);
            Write(address, dataType, valueText, defaultElementCount, elementOffset);
        }

        /// <summary>按指定类型解析文本并写入目标地址。 Parses the text as the requested type and writes it to the target address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementCount, int elementOffset)
        {
            EnsureConnected();
            if (elementOffset < 0)
                throw new ArgumentOutOfRangeException("elementOffset");

            int writeElementCount = McDataCodec.GetElementCount(dataType, valueText, elementCount);
            MitsubishiSerialAddress serialAddress = BuildAddress(address, dataType, elementOffset);
            byte[] data = McDataCodec.Encode(dataType, valueText, writeElementCount, _stringEncoding);

            if (dataType == PlcDataType.Bool)
            {
                WriteBool(serialAddress, data[0] != 0);
                return;
            }

            if (dataType == PlcDataType.BoolArray)
            {
                WriteBoolArray(serialAddress, data, writeElementCount);
                return;
            }

            int wordCount = McDataCodec.GetWordCount(dataType, writeElementCount, elementOffset);
            if (McDataCodec.NeedsMerge(dataType, writeElementCount, elementOffset))
            {
                byte[] current = ReadWordsSegmented(serialAddress, wordCount);
                data = McDataCodec.Merge(dataType, current, data, elementOffset);
            }
            WriteWordsSegmented(serialAddress, data, wordCount);
        }

        /// <summary>从指定索引开始计算可按原顺序合并到同一批次的写请求数。 Counts consecutive write requests that can share a batch starting at the given index.</summary>
        /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
        /// <param name="start">本次批次中首个请求的索引，从 0 开始。 Zero-based index of the first request in this batch.</param>
        /// <returns>可作为一批处理的连续请求数量。 Number of consecutive requests that can be processed together.</returns>
        public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
            => MitsubishiBatchWrite.Count<MitsubishiSerialAddress>(requests, start, BuildAddress, MaxWordPoints, MaxBitPoints, _stringEncoding);

        /// <summary>异步执行一批写请求，按原顺序报告每项错误。 Executes a batch of writes asynchronously and reports errors in request order.</summary>
        /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>与请求顺序一致的异常列表，成功项为 null。 Exceptions in request order, with null for each successful item.</returns>
        public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
            IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
        {
            var batch = MitsubishiBatchWrite.Build<MitsubishiSerialAddress>(requests, BuildAddress, MaxWordPoints, MaxBitPoints, _stringEncoding, cancellationToken);
            await PlcClientInvoker.InvokeSynchronousWriteAsync(() =>
            {
                EnsureConnected();
                if (batch.Address.IsBitDevice)
                    WriteBits(batch.Address, Array.ConvertAll(batch.Data, b => b != 0), batch.Points);
                else
                    WriteWords(batch.Address, batch.Data, batch.Points);
            }, cancellationToken).ConfigureAwait(false);
            return new Exception?[requests.Count];
        }

        /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
        public void Dispose()
        {
            Disconnect();
        }

        private MitsubishiSerialAddress BuildAddress(string address, PlcDataType dataType, int elementOffset)
        {
            PlcTemporal.EnsureSupported(Protocol, dataType, _options);
            return MitsubishiSerialAddress.Parse(address).ResolveOffset(dataType, elementOffset);
        }

        private PlcReadResult ReadBool(MitsubishiSerialAddress address)
        {
            bool value;
            if (address.IsBitDevice)
            {
                bool[] values = ReadBits(address, 1);
                value = values[0];
            }
            else
            {
                byte[] word = ReadWordsSegmented(address, 1);
                value = (BitConverter.ToUInt16(word, 0) & (1 << address.BitOffset)) != 0;
            }
            return new PlcReadResult(0, "BOOL", value);
        }

        private PlcReadResult ReadBoolArray(MitsubishiSerialAddress address, int count)
        {
            bool[] values;
            if (address.IsBitDevice)
            {
                values = ReadBitsSegmented(address, count);
            }
            else
            {
                int wordCount = (address.BitOffset + count + 15) / 16;
                byte[] words = ReadWordsSegmented(address, wordCount);
                values = new bool[count];
                for (int i = 0; i < count; i++)
                {
                    int absoluteBit = address.BitOffset + i;
                    int wordIndex = absoluteBit / 16;
                    int bitIndex = absoluteBit % 16;
                    values[i] = (BitConverter.ToUInt16(words, wordIndex * 2) & (1 << bitIndex)) != 0;
                }
            }
            return new PlcReadResult(0, "BOOL", values);
        }

        private void WriteBool(MitsubishiSerialAddress address, bool value)
        {
            if (address.IsBitDevice)
            {
                WriteBits(address, new[] { value }, 1);
                return;
            }

            byte[] word = ReadWordsSegmented(address, 1);
            McDataCodec.SetWordBit(word, address.BitOffset, value);
            WriteWordsSegmented(address, word, 1);
        }

        private void WriteBoolArray(MitsubishiSerialAddress address, byte[] values, int count)
        {
            if (address.IsBitDevice)
            {
                bool[] boolValues = new bool[count];
                for (int i = 0; i < count; i++)
                    boolValues[i] = values[i] != 0;
                WriteBitsSegmented(address, boolValues, count);
                return;
            }

            int wordCount = (address.BitOffset + count + 15) / 16;
            byte[] words = ReadWordsSegmented(address, wordCount);
            for (int i = 0; i < count; i++)
            {
                int absoluteBit = address.BitOffset + i;
                int wordIndex = absoluteBit / 16;
                int bitIndex = absoluteBit % 16;
                byte[] word = new byte[2];
                Buffer.BlockCopy(words, wordIndex * 2, word, 0, 2);
                McDataCodec.SetWordBit(word, bitIndex, values[i] != 0);
                Buffer.BlockCopy(word, 0, words, wordIndex * 2, 2);
            }
            WriteWordsSegmented(address, words, wordCount);
        }

        private byte[] ReadWordsSegmented(MitsubishiSerialAddress address, int wordCount)
        {
            address.EnsureTransferRange(wordCount, bitAccess: false);
            MemoryStream result = new MemoryStream();
            int offset = 0;
            while (offset < wordCount)
            {
                int chunk = Math.Min(MaxWordPoints, wordCount - offset);
                byte[] data = ReadWords(address.AddWordOffset(offset), chunk);
                result.Write(data, 0, data.Length);
                offset += chunk;
            }
            return result.ToArray();
        }

        private void WriteWordsSegmented(MitsubishiSerialAddress address, byte[] data, int wordCount)
        {
            address.EnsureTransferRange(wordCount, bitAccess: false);
            int offset = 0;
            while (offset < wordCount)
            {
                int chunk = Math.Min(MaxWordPoints, wordCount - offset);
                byte[] chunkData = new byte[chunk * 2];
                Buffer.BlockCopy(data, offset * 2, chunkData, 0, chunkData.Length);
                WriteWords(address.AddWordOffset(offset), chunkData, chunk);
                offset += chunk;
            }
        }

        private bool[] ReadBitsSegmented(MitsubishiSerialAddress address, int count)
        {
            address.EnsureTransferRange(count, bitAccess: true);
            bool[] result = new bool[count];
            int offset = 0;
            while (offset < count)
            {
                int chunk = Math.Min(MaxBitPoints, count - offset);
                bool[] values = ReadBits(address.AddDeviceOffset(offset), chunk);
                Array.Copy(values, 0, result, offset, chunk);
                offset += chunk;
            }
            return result;
        }

        private void WriteBitsSegmented(MitsubishiSerialAddress address, bool[] values, int count)
        {
            address.EnsureTransferRange(count, bitAccess: true);
            int offset = 0;
            while (offset < count)
            {
                int chunk = Math.Min(MaxBitPoints, count - offset);
                bool[] chunkValues = new bool[chunk];
                Array.Copy(values, offset, chunkValues, 0, chunk);
                WriteBits(address.AddDeviceOffset(offset), chunkValues, chunk);
                offset += chunk;
            }
        }

        private byte[] ReadWords(MitsubishiSerialAddress address, int points)
        {
            string response = SendAscii("RR", address, points, null);
            return DecodeWordData(response, points);
        }

        private void WriteWords(MitsubishiSerialAddress address, byte[] data, int points)
        {
            SendAscii("WR", address, points, EncodeWordData(data, points));
        }

        private bool[] ReadBits(MitsubishiSerialAddress address, int points)
        {
            string response = SendAscii("RS", address, points, null);
            return DecodeBitData(response, points);
        }

        private void WriteBits(MitsubishiSerialAddress address, bool[] values, int points)
        {
            SendAscii("WS", address, points, EncodeBitData(values, points));
        }

        private string SendAscii(string command, MitsubishiSerialAddress address, int points, string data)
        {
            lock (_channelLease.SyncRoot)
            {
                _channelLease.ApplyTimeout();
            string body = command + address.DeviceCode + address.DeviceNumber.ToString("X4", CultureInfo.InvariantCulture) + points.ToString("X2", CultureInfo.InvariantCulture) + (data ?? string.Empty);
            byte[] frame = BuildFrame(body);
            _serialPort.DiscardInBuffer();
            if (command == "WR" || command == "WS") PlcHaWrite.BeforeSegment();
            _serialPort.Write(frame, 0, frame.Length);
            PlcDiagnosticTrace.Record("TX", frame);

            int first = _serialPort.ReadByte();
            if (first == Ack)
                return string.Empty;
            if (first == Nak)
                throw new InvalidOperationException("Mitsubishi 系列 PLC 返回 NAK");
            if (first != Stx)
                throw new InvalidOperationException("Mitsubishi 系列响应帧类型错误 0x" + first.ToString("X2", CultureInfo.InvariantCulture));

            MemoryStream content = new MemoryStream();
            while (true)
            {
                int value = _serialPort.ReadByte();
                if (value < 0)
                    throw new IOException("Mitsubishi 系列连接已断开");
                if (value == Etx)
                    break;
                content.WriteByte((byte)value);
            }

            byte[] bccBytes = ReadExact(2);
            byte expected = ComputeBcc(content.ToArray(), Etx);
            byte actual = byte.Parse(Encoding.ASCII.GetString(bccBytes), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (expected != actual)
                throw new InvalidOperationException("Mitsubishi 系列 BCC 校验失败");

            return Encoding.ASCII.GetString(content.ToArray());
            }
        }

        private static byte[] BuildFrame(string body)
        {
            byte[] bodyBytes = Encoding.ASCII.GetBytes(body);
            byte bcc = ComputeBcc(bodyBytes, Etx);
            string bccText = bcc.ToString("X2", CultureInfo.InvariantCulture);
            byte[] frame = new byte[1 + bodyBytes.Length + 1 + 2];
            frame[0] = Stx;
            Buffer.BlockCopy(bodyBytes, 0, frame, 1, bodyBytes.Length);
            frame[1 + bodyBytes.Length] = Etx;
            byte[] bccBytes = Encoding.ASCII.GetBytes(bccText);
            Buffer.BlockCopy(bccBytes, 0, frame, frame.Length - 2, 2);
            return frame;
        }

        private static byte ComputeBcc(byte[] content, byte terminator)
        {
            byte bcc = 0;
            for (int i = 0; i < content.Length; i++)
                bcc ^= content[i];
            bcc ^= terminator;
            return bcc;
        }

        private byte[] ReadExact(int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = _serialPort.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new IOException("Mitsubishi 系列连接已断开");
                offset += read;
            }
            return buffer;
        }

        private static byte[] DecodeWordData(string text, int points)
        {
            int expectedLength = points * 4;
            if (text == null || text.Length < expectedLength)
                throw new InvalidOperationException("Mitsubishi 系列字读取响应长度不足");
            if (text.Length > expectedLength)
                text = text.Substring(text.Length - expectedLength);

            byte[] data = new byte[points * 2];
            for (int i = 0; i < points; i++)
            {
                ushort value = ushort.Parse(text.Substring(i * 4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte[] bytes = BitConverter.GetBytes(value);
                data[i * 2] = bytes[0];
                data[i * 2 + 1] = bytes[1];
            }
            return data;
        }

        private static string EncodeWordData(byte[] data, int points)
        {
            StringBuilder builder = new StringBuilder(points * 4);
            for (int i = 0; i < points; i++)
            {
                ushort value = BitConverter.ToUInt16(data, i * 2);
                builder.Append(value.ToString("X4", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        private static bool[] DecodeBitData(string text, int points)
        {
            if (text == null || text.Length < points)
                throw new InvalidOperationException("Mitsubishi 系列位读取响应长度不足");
            if (text.Length > points)
                text = text.Substring(text.Length - points);

            bool[] values = new bool[points];
            for (int i = 0; i < points; i++)
                values[i] = text[i] == '1';
            return values;
        }

        private static string EncodeBitData(bool[] values, int points)
        {
            StringBuilder builder = new StringBuilder(points);
            for (int i = 0; i < points; i++)
                builder.Append(values[i] ? '1' : '0');
            return builder.ToString();
        }

        private void EnsureConnected()
        {
            if (!IsConnected)
                Connect();
        }

        private static string GetTypeName(PlcDataType dataType)
        {
            switch (dataType)
            {
                case PlcDataType.Byte:
                case PlcDataType.ByteArray:
                    return "BYTE";
                case PlcDataType.Bool:
                case PlcDataType.BoolArray:
                    return "BOOL";
                case PlcDataType.Int16:
                case PlcDataType.Int16Array:
                    return "INT";
                case PlcDataType.UInt16:
                case PlcDataType.UInt16Array:
                    return "UINT";
                case PlcDataType.Int32:
                case PlcDataType.Int32Array:
                    return "DINT";
                case PlcDataType.UInt32:
                case PlcDataType.UInt32Array:
                    return "UDINT";
                case PlcDataType.Int64:
                case PlcDataType.Int64Array:
                    return "LINT";
                case PlcDataType.UInt64:
                case PlcDataType.UInt64Array:
                    return "ULINT";
                case PlcDataType.String:
                    return "STRING";
                case PlcDataType.Float:
                case PlcDataType.FloatArray:
                    return "REAL";
                case PlcDataType.Double:
                case PlcDataType.DoubleArray:
                    return "LREAL";
                default:
                    return dataType.ToString();
            }
        }
    }
}
