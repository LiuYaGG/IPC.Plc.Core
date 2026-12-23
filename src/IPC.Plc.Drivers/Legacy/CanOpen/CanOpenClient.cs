#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.CanOpen
{
    /// <summary>通过 CANopen 读写设备数据。 Reads and writes device data over CANopen.</summary>
    public sealed class CanOpenClient : IPlcClient, IPlcBatchReadClient
    {
        private readonly PlcConnectionOptions _options;
        private readonly CanOpenDriverOptions _driverOptions;
        private SharedCanOpenChannelLease _channelLease;

        /// <summary>使用指定的连接参数初始化 CANopen 客户端。 Initializes the CANopen client with the supplied connection settings.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        public CanOpenClient(PlcConnectionOptions options)
        {
            _options = options ?? throw new ArgumentNullException("options");
            _driverOptions = CanOpenDriverOptions.Parse(_options.DriverOptionsJson);
            if (string.IsNullOrWhiteSpace(_options.Host))
                _options.Host = "COM1";
            if (_options.Port <= 0)
                _options.Port = 115200;
            if (_options.DataBits <= 0)
                _options.DataBits = 8;
        }

        /// <summary>获取客户端记录的当前连接状态。 Gets the connection state currently reported by the client.</summary>
        public bool IsConnected
        {
            get { return _channelLease != null && _channelLease.IsOpen; }
        }

        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol
        {
            get { return PlcProtocol.CanOpen; }
        }

        /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
        public void Connect()
        {
            if (IsConnected)
                return;

            _channelLease = SharedCanOpenChannelRegistry.Acquire(_options, _driverOptions.CanBitRate);
            _channelLease.ConfigureSync(_driverOptions.SyncIntervalMilliseconds);
            if (_driverOptions.ResetCommunicationOnConnect)
                _channelLease.SendNmt(0x82, _driverOptions.DefaultNodeId);
            if (_driverOptions.StartNodeOnConnect)
                _channelLease.SendNmt(0x01, _driverOptions.DefaultNodeId);
            if (_driverOptions.ProbeNodeOnConnect)
                _channelLease.ProbeNode(_driverOptions.DefaultNodeId);
        }

        /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
        public void Disconnect()
        {
            SharedCanOpenChannelLease channelLease = _channelLease;
            _channelLease = null;
            if (channelLease != null)
                channelLease.Dispose();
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
            CanOpenServiceAddress service = CanOpenServiceAddress.Parse(address, _driverOptions.DefaultNodeId);
            object value;
            if (service.Kind == CanOpenServiceKind.Sdo)
            {
                CanOpenObjectAddress objectAddress = service.ObjectAddress!.AddSubIndexOffset(elementOffset);
                value = ReadValue(objectAddress, dataType, elementCount);
            }
            else if (service.Kind == CanOpenServiceKind.Tpdo)
            {
                CanOpenPdoValue pdo = _channelLease.ReadTpdo(
                    service.PdoNumber,
                    service.NodeId,
                    _driverOptions.PdoMaxAgeMilliseconds);
                value = DecodePdo(pdo.Data, service, dataType, elementCount, elementOffset);
            }
            else if (service.Kind == CanOpenServiceKind.Heartbeat)
            {
                CanOpenHeartbeatState heartbeat = _channelLease.ReadHeartbeat(service.NodeId, _driverOptions.HeartbeatTimeoutMilliseconds);
                value = dataType == PlcDataType.String
                    ? heartbeat.State.ToString()
                    : CanOpenDataCodec.Decode(dataType, new[] { heartbeat.RawState });
            }
            else if (service.Kind == CanOpenServiceKind.Emergency)
            {
                value = ReadEmergency(service.NodeId, dataType);
            }
            else
            {
                throw new NotSupportedException("CANopen " + service.Kind + " 地址不支持读取。");
            }
            return new PlcReadResult(0, CanOpenDataCodec.GetTypeName(dataType), value);
        }

        /// <summary>批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags and returns a value or error for each request in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            PlcBatchReadResult[] results = new PlcBatchReadResult[requests?.Count ?? 0];
            if (requests == null || requests.Count == 0)
                return results;

            if (!IsConnected)
                Connect();

            int maxBatchItems = Math.Max(1, _driverOptions.MaxBatchItems);
            for (int i = 0; i < requests.Count; i++)
            {
                PlcBatchReadRequest request = requests[i] ?? new PlcBatchReadRequest(string.Empty, PlcDataType.Int16, 1, 0);
                try
                {
                    if ((i % maxBatchItems) == 0 && !IsConnected)
                        Connect();

                    PlcReadResult readResult = Read(request.Address, request.DataType, request.ElementCount, request.ElementOffset);
                    results[i] = PlcBatchReadResult.FromSuccess(request, readResult);
                }
                catch (Exception ex)
                {
                    PlcReadFailureScope failureScope = PlcFailureClassifier.Classify(
                        ex,
                        IsCommunicationException(ex) ? PlcReadFailureScope.Transport : PlcReadFailureScope.Tag);
                    results[i] = PlcBatchReadResult.FromFailure(request, ex.Message, failureScope);
                    if (PlcBatchReadResult.IsConnectionFailureScope(failureScope))
                    {
                        PlcBatchReadResult.DeferPending(requests, results, ex.Message);
                        break;
                    }
                }
            }

            return results;
        }

        /// <summary>按指定类型解析文本并写入目标地址。 Parses the text as the requested type and writes it to the target address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementCount, int elementOffset)
        {
            if (dataType != PlcDataType.String) { Write(address, dataType, valueText, elementOffset); return; }
            if (elementOffset < 0) throw new ArgumentOutOfRangeException(nameof(elementOffset));
            byte[] data = PlcStringCodec.EncodeFixed(valueText, elementCount, System.Text.Encoding.ASCII);
            CanOpenServiceAddress service = CanOpenServiceAddress.Parse(address, _driverOptions.DefaultNodeId);
            if (service.Kind == CanOpenServiceKind.Sdo)
            {
                EnsureConnected();
                _channelLease.Download(service.ObjectAddress!.AddSubIndexOffset(elementOffset), data);
                return;
            }
            if (service.Kind != CanOpenServiceKind.Rpdo || service.BitOffset.HasValue)
                throw new NotSupportedException("字符串写入仅支持 SDO 或按字节寻址的 RPDO。");
            int start = checked(service.ByteOffset + elementOffset);
            if (start < 0 || start > 8 || data.Length > 8 - start)
                throw new ArgumentOutOfRangeException(nameof(elementCount), "RPDO 数据不能超过 8 字节。");
            EnsureConnected();
            _channelLease.WriteRpdo(service.PdoNumber, service.NodeId, start * 8, data.Length * 8, data);
        }

        /// <summary>写入非字符串值。字符串需使用带容量的重载。 Writes a non-string value. Use the overload with a capacity for strings.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset)
        {
            if (dataType == PlcDataType.String) throw new ArgumentException("字符串写入必须提供标签配置的长度。");
            if (elementOffset < 0) throw new ArgumentOutOfRangeException(nameof(elementOffset));
            EnsureConnected();
            CanOpenServiceAddress service = CanOpenServiceAddress.Parse(address, _driverOptions.DefaultNodeId);
            if (service.Kind == CanOpenServiceKind.Sdo)
            {
                CanOpenObjectAddress objectAddress = service.ObjectAddress!.AddSubIndexOffset(elementOffset);
                _channelLease.Download(objectAddress, CanOpenDataCodec.Encode(dataType, valueText));
                return;
            }
            if (service.Kind == CanOpenServiceKind.Rpdo)
            {
                byte[] data = CanOpenDataCodec.EncodeRpdo(dataType, valueText, service.BitOffset.HasValue, out int width);
                int start = service.BitOffset.HasValue
                    ? checked(service.ByteOffset * 8 + service.BitOffset.Value + elementOffset)
                    : checked((service.ByteOffset + elementOffset * CanOpenDataCodec.GetScalarByteCount(dataType)) * 8);
                _channelLease.WriteRpdo(service.PdoNumber, service.NodeId, start, width, data);
                return;
            }
            if (service.Kind == CanOpenServiceKind.Nmt)
            {
                _channelLease.SendNmt(ParseNmtCommand(valueText), service.NodeId);
                return;
            }
            if (service.Kind == CanOpenServiceKind.Sync)
            {
                _channelLease.SendSync();
                return;
            }
            if (service.Kind == CanOpenServiceKind.Time)
            {
                DateTime utc = DateTime.TryParse(valueText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTime parsed)
                    ? parsed.ToUniversalTime()
                    : DateTime.UtcNow;
                _channelLease.SendTime(utc);
                return;
            }
            throw new NotSupportedException("CANopen " + service.Kind + " 地址为只读。");
        }

        /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
        public void Dispose()
        {
            Disconnect();
        }

        private object ReadValue(CanOpenObjectAddress address, PlcDataType dataType, int elementCount)
        {
            if (PlcDataTypeHelper.IsArray(dataType))
            {
                int count = Math.Max(1, elementCount);
                Array values = CanOpenDataCodec.CreateArray(dataType, count);
                for (int i = 0; i < count; i++)
                {
                    byte[] raw = _channelLease.Upload(address.AddSubIndexOffset(i));
                    values.SetValue(CanOpenDataCodec.Decode(dataType, raw), i);
                }
                return values;
            }

            byte[] data = _channelLease.Upload(address);
            if (dataType == PlcDataType.String)
                return data.Length == 0 ? string.Empty : PlcStringCodec.DecodeFixed(data, 0, Math.Min(elementCount, data.Length), System.Text.Encoding.ASCII);
            return CanOpenDataCodec.Decode(dataType, data);
        }

        private static object DecodePdo(
            byte[] data,
            CanOpenServiceAddress address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            data ??= Array.Empty<byte>();
            if (address.BitOffset.HasValue)
            {
                if (dataType != PlcDataType.Bool && dataType != PlcDataType.BoolArray)
                    throw new NotSupportedException("带位偏移的 PDO 地址只支持 Bool 或 BoolArray。");
                int count = dataType == PlcDataType.BoolArray ? Math.Max(1, elementCount) : 1;
                bool[] values = new bool[count];
                for (int i = 0; i < count; i++)
                {
                    int bit = checked(address.BitOffset.Value + elementOffset + i);
                    int byteIndex = address.ByteOffset + bit / 8;
                    EnsurePdoRange(data, byteIndex, 1);
                    values[i] = (data[byteIndex] & (1 << (bit % 8))) != 0;
                }
                return dataType == PlcDataType.Bool ? values[0] : values;
            }

            if (dataType == PlcDataType.String)
            {
                int length = Math.Max(1, elementCount);
                int offset = checked(address.ByteOffset + elementOffset);
                EnsurePdoRange(data, offset, length);
                return PlcStringCodec.DecodeFixed(data, offset, length, System.Text.Encoding.ASCII);
            }

            int scalarSize = CanOpenDataCodec.GetScalarByteCount(dataType);
            int countValues = PlcDataTypeHelper.IsArray(dataType) ? Math.Max(1, elementCount) : 1;
            int start = checked(address.ByteOffset + elementOffset * scalarSize);
            EnsurePdoRange(data, start, checked(countValues * scalarSize));
            if (!PlcDataTypeHelper.IsArray(dataType))
            {
                byte[] raw = new byte[scalarSize];
                Buffer.BlockCopy(data, start, raw, 0, raw.Length);
                return CanOpenDataCodec.Decode(dataType, raw);
            }

            Array valuesArray = CanOpenDataCodec.CreateArray(dataType, countValues);
            for (int i = 0; i < countValues; i++)
            {
                byte[] raw = new byte[scalarSize];
                Buffer.BlockCopy(data, start + i * scalarSize, raw, 0, raw.Length);
                valuesArray.SetValue(CanOpenDataCodec.Decode(dataType, raw), i);
            }
            return valuesArray;
        }

        private object ReadEmergency(int nodeId, PlcDataType dataType)
        {
            if (!_channelLease.TryReadEmergency(nodeId, out CanOpenEmergencyState emergency) || emergency == null)
                return dataType == PlcDataType.String ? "No EMCY received" : CanOpenDataCodec.Decode(dataType, new byte[] { 0, 0 });
            if (dataType == PlcDataType.String)
            {
                return "0x" + emergency.ErrorCode.ToString("X4", CultureInfo.InvariantCulture) +
                       ", register=0x" + emergency.ErrorRegister.ToString("X2", CultureInfo.InvariantCulture) +
                       (emergency.ManufacturerData.Length == 0 ? string.Empty : ", manufacturer=" + Convert.ToHexString(emergency.ManufacturerData));
            }
            return CanOpenDataCodec.Decode(dataType, BitConverter.GetBytes(emergency.ErrorCode));
        }

        private static byte ParseNmtCommand(string value)
        {
            string command = (value ?? string.Empty).Trim();
            if (byte.TryParse(command, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte numeric))
                return numeric;
            return command.ToLowerInvariant() switch
            {
                "start" or "operational" => 0x01,
                "stop" or "stopped" => 0x02,
                "preoperational" or "pre-operational" => 0x80,
                "resetnode" or "reset-node" => 0x81,
                "resetcommunication" or "reset-communication" => 0x82,
                _ => throw new FormatException("NMT 命令应为 Start、Stop、PreOperational、ResetNode 或 ResetCommunication。")
            };
        }

        private static void EnsurePdoRange(byte[] data, int offset, int count)
        {
            if (offset < 0 || count < 0 || offset > data.Length || data.Length - offset < count)
                throw new InvalidOperationException("PDO 数据长度不足，请检查 PDO 映射和标签偏移。");
        }

        private void EnsureConnected()
        {
            if (!IsConnected)
                Connect();
            if (_channelLease == null)
                throw new InvalidOperationException("CANopen client is not connected.");
        }

        private static bool IsCommunicationException(Exception exception)
        {
            Exception current = exception;
            while (current != null)
            {
                if (current is TimeoutException ||
                    current is IOException ||
                    current is ObjectDisposedException ||
                    current is InvalidOperationException && (current.Message ?? string.Empty).IndexOf("SLCAN", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

                string text = (current.Message ?? string.Empty).ToLowerInvariant();
                if (text.IndexOf("timeout", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("timed out", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("closed", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("not connected", StringComparison.Ordinal) >= 0)
                    return true;

                current = current.InnerException;
            }

            return false;
        }
    }
}
