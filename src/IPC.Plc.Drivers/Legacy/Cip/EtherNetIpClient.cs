#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;
using Sres.Net.EEIP;

namespace IPC.Plc.Communication.Cip
{
    /// <summary>通过独立于 Rockwell 符号标签驱动的通用 EtherNet/IP 客户端访问 CIP 对象，支持显式消息和周期 I/O。 Accesses CIP objects using explicit messages and cyclic I/O independently of the Rockwell symbolic tag driver.</summary>
    public sealed class EtherNetIpClient : IHaGuardedWriteClient, IHaConnectionAdmission, IPlcClient, IPlcBatchReadClient, IAsyncPlcClient, IAsyncPlcBatchReadClient, IPlcStringWriter
    {
        private readonly PlcConnectionOptions _options;
        private readonly EtherNetIpDriverOptions _driverOptions;
        private readonly CipClient _inner;
        private readonly object _ioSync = new object();
        private EEIPClient? _ioClient;
        private bool _implicitConnected;

        /// <summary>使用指定的连接参数初始化 EtherNet/IP 客户端。 Initializes the EtherNet/IP client with the supplied connection settings.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        public EtherNetIpClient(PlcConnectionOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _driverOptions = EtherNetIpDriverOptions.Parse(_options.DriverOptionsJson);
            _inner = new CipClient(_options);
        }

        /// <summary>获取客户端记录的当前连接状态。 Gets the connection state currently reported by the client.</summary>
        public bool IsConnected => _driverOptions.UsesImplicitIo ? _implicitConnected && HasFreshInput(_ioClient) : _inner.IsConnected;
        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol => PlcProtocol.EtherNetIp;

        /// <summary>检查高可用连接准入条件，拒绝自动周期输出的隐式 I/O。 Checks high-availability admission and rejects implicit I/O with autonomous cyclic output.</summary>
        public void CheckHaConnection()
        {
            // Implicit output assemblies are sent periodically inside the vendor SDK.
            if (_driverOptions.UsesImplicitIo) throw new PlcWriteDeniedException("HA_AUTONOMOUS_OUTPUT_UNVERIFIED");
        }

        /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
        public void Connect()
        {
            if (!_driverOptions.UsesImplicitIo)
            {
                _inner.Connect();
                return;
            }

            ConnectImplicit(CancellationToken.None);
        }

        private void ConnectImplicit(CancellationToken cancellationToken)
        {
            lock (_ioSync)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_implicitConnected)
                {
                    if (HasFreshInput(_ioClient)) return;
                    if (_ioClient != null) SafeClose(_ioClient);
                    _implicitConnected = false;
                    _ioClient = null;
                }

                EEIPClient client = new EEIPClient
                {
                    IPAddress = _options.Host,
                    TCPPort = checked((ushort)(_options.Port > 0 ? _options.Port : 44818)),
                    O_T_InstanceID = _driverOptions.OutputAssembly,
                    T_O_InstanceID = _driverOptions.InputAssembly,
                    ConfigurationAssemblyInstanceID = _driverOptions.ConfigurationAssembly,
                    O_T_Length = _driverOptions.OutputLength,
                    T_O_Length = _driverOptions.InputLength,
                    RequestedPacketRate_O_T = checked((uint)_driverOptions.RequestedPacketIntervalMilliseconds * 1000U),
                    RequestedPacketRate_T_O = checked((uint)_driverOptions.RequestedPacketIntervalMilliseconds * 1000U),
                    O_T_RealTimeFormat = ParseRealTimeFormat(_driverOptions.OutputRealTimeFormat, RealTimeFormat.Header32Bit),
                    T_O_RealTimeFormat = ParseRealTimeFormat(_driverOptions.InputRealTimeFormat, RealTimeFormat.Modeless),
                    O_T_ConnectionType = ConnectionType.Point_to_Point,
                    T_O_ConnectionType = ParseConnectionType(_driverOptions.InputConnectionType),
                    O_T_Priority = Priority.Scheduled,
                    T_O_Priority = Priority.Scheduled
                };

                try
                {
                    client.RegisterSession();
                    cancellationToken.ThrowIfCancellationRequested();
                    if (client.O_T_Length == 0)
                        client.O_T_Length = client.Detect_O_T_Length();
                    if (client.T_O_Length == 0)
                        client.T_O_Length = client.Detect_T_O_Length();
                    cancellationToken.ThrowIfCancellationRequested();
                    client.ForwardOpen(client.O_T_Length > 511 || client.T_O_Length > 511);
                    // ForwardOpen only confirms connection setup. Wait for the first
                    // target-to-originator packet before serving the output image.
                    long deadline = Environment.TickCount64 + (_options.TimeoutMilliseconds > 0 ? _options.TimeoutMilliseconds : 3000);
                    while (!HasFreshInput(client))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (Environment.TickCount64 >= deadline)
                            throw new TimeoutException("EtherNet/IP 等待首个周期数据包超时。");
                        Thread.Sleep(5);
                    }
                    _ioClient = client;
                    _implicitConnected = true;
                }
                catch
                {
                    SafeClose(client);
                    throw;
                }
            }
        }

        /// <summary>按当前配置异步开启通信。 Opens communication asynchronously using the current settings.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public async ValueTask ConnectAsync(CancellationToken cancellationToken)
        {
            if (!_driverOptions.UsesImplicitIo)
            {
                await _inner.ConnectAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            await PlcClientInvoker.InvokeSynchronousAsync(() => ConnectImplicit(cancellationToken), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
        public void Disconnect()
        {
            _inner.Disconnect();
            lock (_ioSync)
            {
                EEIPClient? client = _ioClient;
                _ioClient = null;
                _implicitConnected = false;
                if (client != null)
                    SafeClose(client);
            }
        }

        /// <summary>异步断开当前连接并释放会话资源。 Closes the current connection asynchronously and releases session resources.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken)
        {
            Disconnect();
            return ValueTask.CompletedTask;
        }

        /// <summary>按指定数据类型和元素范围读取标签。 Reads a tag using the requested type and element range.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
        public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            if (EtherNetIpIoAddress.IsIoAddress(address))
                return ReadIo(EtherNetIpIoAddress.Parse(address), dataType, elementCount, elementOffset);
            EnsureExplicitConnected();
            return _inner.Read(EtherNetIpAddress.Normalize(address), dataType, elementCount, elementOffset);
        }

        /// <summary>异步读取指定类型和元素范围的标签值。 Reads a tag asynchronously using the requested type and element range.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
        public ValueTask<PlcReadResult> ReadAsync(
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken) =>
            ReadAsyncCore(address, dataType, elementCount, elementOffset, cancellationToken);

        /// <summary>批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags and returns a value or error for each request in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            if (ContainsIoAddress(requests))
                return ReadManyWithIo(requests);
            EnsureExplicitConnected();
            IList<PlcBatchReadRequest> normalized = NormalizeRequests(requests);
            return RemapResults(requests, _inner.ReadMany(normalized));
        }

        /// <summary>异步批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags asynchronously and returns per-request values or errors in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            if (ContainsIoAddress(requests))
                return await ReadManyWithIoAsync(requests, cancellationToken).ConfigureAwait(false);
            await EnsureExplicitConnectedAsync(cancellationToken).ConfigureAwait(false);
            IList<PlcBatchReadRequest> normalized = NormalizeRequests(requests);
            IList<PlcBatchReadResult> results = await _inner.ReadManyAsync(normalized, cancellationToken).ConfigureAwait(false);
            return RemapResults(requests, results);
        }

        /// <summary>按指定类型解析文本并写入目标地址。 Parses the text as the requested type and writes it to the target address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset)
        {
            if (EtherNetIpIoAddress.IsIoAddress(address))
            {
                if (dataType == PlcDataType.String) throw new ArgumentException("周期 I/O 字符串写入必须提供标签配置的长度。");
                WriteIo(EtherNetIpIoAddress.Parse(address), dataType, valueText, elementOffset);
                return;
            }
            EnsureExplicitConnected();
            _inner.Write(EtherNetIpAddress.Normalize(address), dataType, valueText, elementOffset);
        }

        /// <summary>按指定类型解析文本并异步写入目标地址。 Parses the text as the requested type and writes it asynchronously to the target address.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public ValueTask WriteAsync(
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken) =>
            WriteAsyncCore(address, dataType, valueText, elementOffset, cancellationToken);

        /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
        public void Dispose()
        {
            Disconnect();
            _inner.Dispose();
        }

        private async ValueTask<PlcReadResult> ReadAsyncCore(
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (EtherNetIpIoAddress.IsIoAddress(address))
                return ReadIo(EtherNetIpIoAddress.Parse(address), dataType, elementCount, elementOffset);
            await EnsureExplicitConnectedAsync(cancellationToken).ConfigureAwait(false);
            return await _inner.ReadAsync(
                EtherNetIpAddress.Normalize(address),
                dataType,
                elementCount,
                elementOffset,
                cancellationToken).ConfigureAwait(false);
        }

        /// <summary>为周期 I/O 按容量写入字符串，显式属性使用其原生格式。 Writes a capacity-limited string for cyclic I/O or uses the native format of an explicit attribute.</summary>
        /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="value">要写入的字符串。 String to write.</param>
        /// <param name="capacity">标签配置的字符串容量，单位为字节。 Configured string capacity in bytes.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public async ValueTask WriteStringAsync(string address, string value, int capacity, int elementOffset, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!EtherNetIpIoAddress.IsIoAddress(address))
            {
                // Typed CIP attributes retain their native format; raw I/O capacity rules do not apply.
                await WriteAsyncCore(address, PlcDataType.String, value, elementOffset, cancellationToken).ConfigureAwait(false);
                return;
            }
            EtherNetIpIoAddress ioAddress = EtherNetIpIoAddress.Parse(address);
            if (ioAddress.Direction != EtherNetIpIoDirection.Output || ioAddress.BitOffset.HasValue)
                throw new NotSupportedException("字符串只能写入按字节寻址的 Output 周期数据。");
            if (elementOffset < 0) throw new ArgumentOutOfRangeException(nameof(elementOffset));
            byte[] encoded = PlcStringCodec.EncodeFixed(value, capacity, System.Text.Encoding.UTF8);
            EnsureImplicitConnected();
            lock (_ioSync)
            {
                byte[] target = _ioClient!.O_T_IOData ?? Array.Empty<byte>();
                int start = checked(_driverOptions.OutputDataOffset + ioAddress.ByteOffset + elementOffset);
                EnsureRange(target, start, encoded.Length);
                Buffer.BlockCopy(encoded, 0, target, start, encoded.Length);
                _ioClient.O_T_IOData = target;
            }
        }

        private async ValueTask WriteAsyncCore(
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (EtherNetIpIoAddress.IsIoAddress(address))
            {
                WriteIo(EtherNetIpIoAddress.Parse(address), dataType, valueText, elementOffset);
                return;
            }
            await EnsureExplicitConnectedAsync(cancellationToken).ConfigureAwait(false);
            await _inner.WriteAsync(
                EtherNetIpAddress.Normalize(address),
                dataType,
                valueText,
                elementOffset,
                cancellationToken).ConfigureAwait(false);
        }

        private PlcReadResult ReadIo(
            EtherNetIpIoAddress address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            EnsureImplicitConnected();
            EEIPClient client = _ioClient!;

            byte[] source = address.Direction == EtherNetIpIoDirection.Input
                ? client.T_O_IOData ?? Array.Empty<byte>()
                : client.O_T_IOData ?? Array.Empty<byte>();
            byte[] snapshot = new byte[source.Length];
            Buffer.BlockCopy(source, 0, snapshot, 0, source.Length);

            int baseOffset = address.Direction == EtherNetIpIoDirection.Input
                ? _driverOptions.InputDataOffset
                : _driverOptions.OutputDataOffset;
            object value = DecodeIoValue(snapshot, baseOffset, address, dataType, elementCount, elementOffset);
            ushort typeCode = CipTypeCodes.FromPlcDataType(dataType);
            return new PlcReadResult(typeCode, CipTypeCodes.ToName(typeCode), value);
        }

        private void WriteIo(EtherNetIpIoAddress address, PlcDataType dataType, string valueText, int elementOffset)
        {
            if (dataType == PlcDataType.String)
                throw new ArgumentException("周期 I/O 字符串写入必须提供标签配置的长度，请使用 WriteStringAsync。");
            if (address.Direction != EtherNetIpIoDirection.Output)
                throw new NotSupportedException("EtherNet/IP Input 周期数据为只读；写入请使用 Output 地址。");

            EnsureImplicitConnected();
            lock (_ioSync)
            {
                byte[] target = _ioClient!.O_T_IOData ?? Array.Empty<byte>();
                int baseOffset = checked(_driverOptions.OutputDataOffset + address.ByteOffset);
                if (address.BitOffset.HasValue)
                {
                    if (dataType != PlcDataType.Bool && dataType != PlcDataType.BoolArray)
                        throw new NotSupportedException("带位偏移的周期 I/O 写入只支持 Bool 或 BoolArray。");
                    bool[] values = dataType == PlcDataType.Bool
                        ? new[] { CipDataCodec.ParseBool(valueText) }
                        : ParseBooleanArray(valueText);
                    int first = checked(address.BitOffset.Value + elementOffset);
                    if (elementOffset < 0 || (long)baseOffset * 8 + first + values.Length > (long)target.Length * 8)
                        throw new ArgumentOutOfRangeException(nameof(elementOffset), "周期 I/O 位写入超过已配置的输出范围。");
                    // Commit the entire validated bit range to the shared output buffer at once.
                    target = (byte[])target.Clone();
                    for (int i = 0; i < values.Length; i++)
                    {
                        int bitIndex = checked(first + i);
                        int byteIndex = checked(baseOffset + bitIndex / 8);
                        EnsureRange(target, byteIndex, 1);
                        byte mask = (byte)(1 << (bitIndex % 8));
                        target[byteIndex] = values[i]
                            ? (byte)(target[byteIndex] | mask)
                            : (byte)(target[byteIndex] & ~mask);
                    }
                    _ioClient.O_T_IOData = target;
                    return;
                }

                byte[] encoded = EncodeIoValue(dataType, valueText);
                int elementSize = GetIoElementSize(dataType);
                int byteIndexWithOffset = checked(baseOffset + elementOffset * elementSize);
                EnsureRange(target, byteIndexWithOffset, encoded.Length);
                Buffer.BlockCopy(encoded, 0, target, byteIndexWithOffset, encoded.Length);
                _ioClient.O_T_IOData = target;
            }
        }

        private object DecodeIoValue(
            byte[] source,
            int baseOffset,
            EtherNetIpIoAddress address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset)
        {
            int start = checked(baseOffset + address.ByteOffset);
            if (address.BitOffset.HasValue)
            {
                if (dataType != PlcDataType.Bool && dataType != PlcDataType.BoolArray)
                    throw new NotSupportedException("带位偏移的周期 I/O 地址只支持 Bool 或 BoolArray。");
                int bitCount = dataType == PlcDataType.BoolArray ? Math.Max(1, elementCount) : 1;
                bool[] values = new bool[bitCount];
                for (int i = 0; i < bitCount; i++)
                {
                    int bitIndex = checked(address.BitOffset.Value + elementOffset + i);
                    int byteIndex = checked(start + bitIndex / 8);
                    EnsureRange(source, byteIndex, 1);
                    values[i] = (source[byteIndex] & (1 << (bitIndex % 8))) != 0;
                }
                return dataType == PlcDataType.Bool ? values[0] : values;
            }

            if (dataType == PlcDataType.String)
            {
                int length = Math.Max(1, elementCount);
                int stringStart = checked(start + elementOffset);
                EnsureRange(source, stringStart, length);
                return PlcStringCodec.DecodeFixed(source, stringStart, length, System.Text.Encoding.UTF8);
            }

            int count = PlcDataTypeHelper.IsArray(dataType) ? Math.Max(1, elementCount) : 1;
            int elementSize = GetIoElementSize(dataType);
            int dataStart = checked(start + elementOffset * elementSize);
            int byteCount = checked(count * elementSize);
            EnsureRange(source, dataStart, byteCount);
            byte[] selected = new byte[byteCount];
            Buffer.BlockCopy(source, dataStart, selected, 0, byteCount);
            return CipDataCodec.Decode(dataType, CipTypeCodes.FromPlcDataType(dataType), selected, count);
        }

        private static byte[] EncodeIoValue(PlcDataType dataType, string valueText)
        {
            if (dataType == PlcDataType.String)
                return System.Text.Encoding.UTF8.GetBytes(valueText ?? string.Empty);
            return CipDataCodec.Encode(dataType, valueText ?? string.Empty);
        }

        private static int GetIoElementSize(PlcDataType dataType)
        {
            if (dataType == PlcDataType.Bool || dataType == PlcDataType.BoolArray ||
                dataType == PlcDataType.Int8 || dataType == PlcDataType.Int8Array ||
                dataType == PlcDataType.UInt8 || dataType == PlcDataType.UInt8Array || dataType == PlcDataType.String)
                return 1;
            return PlcDataTypeHelper.GetElementSize(dataType);
        }

        private static void EnsureRange(byte[] buffer, int offset, int count)
        {
            if (offset < 0 || count < 0 || offset > buffer.Length || buffer.Length - offset < count)
                throw new InvalidOperationException("周期 I/O 数据长度不足，请检查 Assembly 长度和数据偏移配置。");
        }

        private static bool[] ParseBooleanArray(string value)
        {
            string[] items = CipDataCodec.SplitValues(value);
            if (items.Length == 0)
                throw new FormatException("EtherNet/IP 布尔数组不能为空。");
            return Array.ConvertAll(items, CipDataCodec.ParseBool);
        }

        private void EnsureImplicitConnected()
        {
            if (!_driverOptions.UsesImplicitIo)
                throw new InvalidOperationException("Input/Output 周期地址需要把 EtherNet/IP I/O 模式设置为 Implicit。");
            if (!_implicitConnected)
                Connect();
            EnsureInputFresh(_ioClient!);
        }

        private void EnsureExplicitConnected()
        {
            if (!_inner.IsConnected)
                _inner.Connect();
        }

        private async ValueTask EnsureExplicitConnectedAsync(CancellationToken cancellationToken)
        {
            if (!_inner.IsConnected)
                await _inner.ConnectAsync(cancellationToken).ConfigureAwait(false);
        }

        private bool HasFreshInput(EEIPClient? client)
        {
            DateTime received = client?.LastReceivedImplicitMessage ?? default;
            return received != default && DateTime.UtcNow - received.ToUniversalTime() <=
                TimeSpan.FromMilliseconds(_driverOptions.IoStaleTimeoutMilliseconds);
        }

        private void EnsureInputFresh(EEIPClient client)
        {
            if (!HasFreshInput(client))
                throw new TimeoutException("EtherNet/IP 周期连接尚未收到有效数据或已超时。");
        }

        private static RealTimeFormat ParseRealTimeFormat(string value, RealTimeFormat fallback)
        {
            return Enum.TryParse(value, true, out RealTimeFormat result) ? result : fallback;
        }

        private static ConnectionType ParseConnectionType(string value)
        {
            string normalized = (value ?? string.Empty).Replace("_", string.Empty).Replace("-", string.Empty);
            return normalized.Equals("Multicast", StringComparison.OrdinalIgnoreCase)
                ? ConnectionType.Multicast
                : ConnectionType.Point_to_Point;
        }

        private static void SafeClose(EEIPClient client)
        {
            try { client.ForwardClose(); } catch { }
            try { client.UnRegisterSession(); } catch { }
        }

        private static bool ContainsIoAddress(IList<PlcBatchReadRequest> requests)
        {
            if (requests == null)
                return false;
            foreach (PlcBatchReadRequest request in requests)
            {
                if (request != null && EtherNetIpIoAddress.IsIoAddress(request.Address))
                    return true;
            }
            return false;
        }

        private IList<PlcBatchReadResult> ReadManyWithIo(IList<PlcBatchReadRequest> requests)
        {
            if (requests == null)
                throw new ArgumentNullException(nameof(requests));
            List<PlcBatchReadResult> results = new List<PlcBatchReadResult>(requests.Count);
            for (int i = 0; i < requests.Count; i++)
            {
                PlcBatchReadRequest request = requests[i];
                try
                {
                    results.Add(PlcBatchReadResult.FromSuccess(
                        request,
                        Read(request.Address, request.DataType, request.ElementCount, request.ElementOffset)));
                }
                catch (Exception ex)
                {
                    PlcReadFailureScope scope = ex is OperationCanceledException ? PlcReadFailureScope.Transport : PlcFailureClassifier.Classify(ex, PlcReadFailureScope.Tag);
                    results.Add(PlcBatchReadResult.FromFailure(request, ex.Message, scope));
                    if (PlcBatchReadResult.IsConnectionFailureScope(scope))
                    {
                        DeferRemaining(requests, i + 1, results, ex.Message);
                        break;
                    }
                }
            }
            return results;
        }

        private async ValueTask<IList<PlcBatchReadResult>> ReadManyWithIoAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            if (requests == null)
                throw new ArgumentNullException(nameof(requests));
            List<PlcBatchReadResult> results = new List<PlcBatchReadResult>(requests.Count);
            for (int i = 0; i < requests.Count; i++)
            {
                PlcBatchReadRequest request = requests[i];
                if (cancellationToken.IsCancellationRequested)
                {
                    DeferRemaining(requests, i, results, "EtherNet/IP read cancelled before dispatch.");
                    break;
                }
                try
                {
                    PlcReadResult result = await ReadAsync(
                        request.Address,
                        request.DataType,
                        request.ElementCount,
                        request.ElementOffset,
                        cancellationToken).ConfigureAwait(false);
                    results.Add(PlcBatchReadResult.FromSuccess(request, result));
                }
                catch (Exception ex)
                {
                    PlcReadFailureScope scope = ex is OperationCanceledException ? PlcReadFailureScope.Transport : PlcFailureClassifier.Classify(ex, PlcReadFailureScope.Tag);
                    results.Add(PlcBatchReadResult.FromFailure(request, ex.Message, scope));
                    if (PlcBatchReadResult.IsConnectionFailureScope(scope))
                    {
                        DeferRemaining(requests, i + 1, results, ex.Message);
                        break;
                    }
                }
            }
            return results;
        }

        private static void DeferRemaining(IList<PlcBatchReadRequest> requests, int start,
            List<PlcBatchReadResult> results, string message)
        {
            for (int i = start; i < requests.Count; i++)
                results.Add(PlcBatchReadResult.FromDeferred(requests[i], message));
        }

        private static IList<PlcBatchReadRequest> NormalizeRequests(IList<PlcBatchReadRequest> requests)
        {
            if (requests == null)
                throw new ArgumentNullException(nameof(requests));
            List<PlcBatchReadRequest> normalized = new List<PlcBatchReadRequest>(requests.Count);
            foreach (PlcBatchReadRequest request in requests)
            {
                PlcBatchReadRequest item = request ?? new PlcBatchReadRequest(string.Empty, PlcDataType.Int16, 1, 0);
                normalized.Add(new PlcBatchReadRequest(
                    EtherNetIpAddress.Normalize(item.Address),
                    item.DataType,
                    item.ElementCount,
                    item.ElementOffset));
            }
            return normalized;
        }

        private static IList<PlcBatchReadResult> RemapResults(
            IList<PlcBatchReadRequest> requests,
            IList<PlcBatchReadResult> results)
        {
            List<PlcBatchReadResult> remapped = new List<PlcBatchReadResult>(results.Count);
            for (int i = 0; i < results.Count; i++)
            {
                PlcBatchReadRequest original = requests[i];
                PlcBatchReadResult result = results[i];
                remapped.Add(result.Success
                    ? PlcBatchReadResult.FromSuccess(original, result.Result!)
                    : result.IsDeferred ? PlcBatchReadResult.FromDeferred(original, result.ErrorMessage)
                    : PlcBatchReadResult.FromFailure(original, result.ErrorMessage, result.FailureScope));
            }
            return remapped;
        }
    }
}
