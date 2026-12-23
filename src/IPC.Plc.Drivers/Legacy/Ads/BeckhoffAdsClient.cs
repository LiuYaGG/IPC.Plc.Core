#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;
using TwinCAT.Ads;

namespace IPC.Plc.Communication.Ads
{
    /// <summary>通过 TwinCAT Router 或 AMS/TCP 直连访问 ADS 符号。 Accesses ADS symbols through the TwinCAT Router or a direct AMS/TCP connection.</summary>
    public sealed class BeckhoffAdsClient : IPlcClient, IPlcBatchReadClient, IAsyncPlcClient, IAsyncPlcBatchReadClient, IPlcStringWriter, IPlcAddressCache, IAsyncPlcBatchWriteClient
    {
        private readonly PlcConnectionOptions _connection;
        private readonly AdsDriverOptions _options;
        private readonly Dictionary<string, uint> _handles = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        private readonly SemaphoreSlim _handleLock = new SemaphoreSlim(1, 1);
        private readonly AdsDirectSession? _direct;
        private AdsClient _client;
        private bool _targetReachable;
        private volatile bool _handlesInvalidated;

        /// <summary>使用指定的连接参数初始化 Beckhoff TwinCAT ADS 客户端。 Initializes the Beckhoff TwinCAT ADS client with the supplied connection settings.</summary>
        /// <param name="connection">设备连接参数。 Device connection settings.</param>
        public BeckhoffAdsClient(PlcConnectionOptions connection)
        {
            _connection = connection ?? new PlcConnectionOptions();
            _options = AdsDriverOptions.Parse(_connection);
            if (_options.Direct) _direct = new AdsDirectSession(_connection, _options);
        }

        /// <summary>获取客户端记录的当前连接状态。 Gets the connection state currently reported by the client.</summary>
        public bool IsConnected => _direct?.IsConnected ?? (_targetReachable && _client != null && _client.IsConnected);
        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol => PlcProtocol.BeckhoffAds;

        /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
        public void Connect()
        {
            ConnectAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult();
        }

        /// <summary>按当前配置异步开启通信。 Opens communication asynchronously using the current settings.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public async ValueTask ConnectAsync(CancellationToken cancellationToken)
        {
            if (_direct != null) { await _direct.ConnectAsync(cancellationToken).ConfigureAwait(false); return; }
            if (IsConnected)
                return;
            if (string.IsNullOrWhiteSpace(_options.AmsNetId))
                throw new InvalidOperationException("请配置目标 AMS NetId，例如 192.168.1.20.1.1。");

            ReleaseHandles();
            DisposeClient();
            AdsClient client = new AdsClient { Timeout = Math.Max(100, _connection.TimeoutMilliseconds) };
            try
            {
                await client.ConnectAsync(AmsNetId.Parse(_options.AmsNetId), _options.AdsPort, cancellationToken).ConfigureAwait(false);
                ResultReadDeviceState state = await client.ReadStateAsync(cancellationToken).ConfigureAwait(false);
                if (!state.Succeeded)
                    throw AdsFailureClassifier.Create(state.ErrorCode, "读取 ADS 设备状态");
                client.AdsSymbolVersionChanged += OnAdsSymbolVersionChanged;
                _client = client;
                _targetReachable = true;
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
        public void Disconnect()
        {
            if (_direct != null) { _direct.DisconnectAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult(); return; }
            ReleaseHandles();
            DisposeClient();
        }

        /// <summary>异步断开当前连接并释放会话资源。 Closes the current connection asynchronously and releases session resources.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken)
        {
            if (_direct != null) return _direct.DisconnectAsync(cancellationToken);
            Disconnect();
            return ValueTask.CompletedTask;
        }

        /// <summary>按指定数据类型和元素范围读取标签。 Reads a tag using the requested type and element range.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
        public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            return ReadAsync(address, dataType, elementCount, elementOffset, CancellationToken.None).AsTask().GetAwaiter().GetResult();
        }

        /// <summary>异步读取指定类型和元素范围的标签值。 Reads a tag asynchronously using the requested type and element range.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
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
            if (_direct != null)
                return await _direct.ReadAsync(new PlcBatchReadRequest(address, dataType, elementCount, elementOffset), cancellationToken).ConfigureAwait(false);
            EnsureConnected();
            string instancePath = AdsAddress.WithElementOffset(address, elementOffset);
            uint handle = await GetHandleAsync(instancePath, cancellationToken).ConfigureAwait(false);
            if (dataType == PlcDataType.String)
            {
                if (elementCount <= 0 || elementCount > 4096) throw new ArgumentOutOfRangeException(nameof(elementCount));
                var read = await _client.ReadAsync(handle, checked(elementCount + 1), cancellationToken).ConfigureAwait(false);
                if (!read.Succeeded) throw AdsFailureClassifier.Create(read.ErrorCode, "读取 ADS 字符串 " + instancePath);
                byte[] data = read.Data.ToArray();
                if (data.Length < elementCount + 1) throw new AdsTagException("ADS 字符串读取响应长度不足。");
                return new PlcReadResult(0, dataType.ToString(), PlcStringCodec.DecodeFixed(data, 0, elementCount, System.Text.Encoding.ASCII));
            }
            Type type = AdsDataCodec.GetManagedType(dataType);
            int[] args = AdsDataCodec.GetMarshalArguments(dataType, elementCount, _options.StringLength);
            ResultAnyValue result = await _client.ReadAnyAsync(handle, type, args, cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
                throw AdsFailureClassifier.Create(result.ErrorCode, "读取 ADS 标签 " + instancePath);
            return new PlcReadResult(0, dataType.ToString(), result.Value);
        }

        /// <summary>批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags and returns a value or error for each request in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            return ReadManyAsync(requests, CancellationToken.None).AsTask().GetAwaiter().GetResult();
        }

        /// <summary>异步批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags asynchronously and returns per-request values or errors in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            if (requests == null || requests.Count == 0)
                return new List<PlcBatchReadResult>();
            EnsureConnected();
            if (_direct != null) return await _direct.ReadManyAsync(requests, cancellationToken).ConfigureAwait(false);
            return await AdsBatchReadExecutor.ReadManyAsync(
                requests,
                _client,
                GetHandleForRequestAsync,
                ReadRequestAsync,
                _options.MaxBatchItems,
                cancellationToken).ConfigureAwait(false);
        }

        /// <summary>写入固定容量的 ADS 字符串，并为结尾空字符预留一个字节。 Writes a fixed-capacity ADS string with an extra byte for the null terminator.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
        /// <param name="value">要写入的字符串。 String to write.</param>
        /// <param name="capacity">标签配置的字符串容量，单位为字节。 Configured string capacity in bytes.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public async ValueTask WriteStringAsync(string address, string value, int capacity, int elementOffset, CancellationToken cancellationToken)
        {
            if (_direct != null)
            {
                await _direct.WriteAsync(new PlcBatchWriteRequest(address, PlcDataType.String, value, capacity, elementOffset), cancellationToken).ConfigureAwait(false);
                return;
            }
            if (capacity <= 0 || capacity > 4096) throw new ArgumentOutOfRangeException(nameof(capacity));
            byte[] text = PlcStringCodec.EncodeFixed(value, capacity, System.Text.Encoding.ASCII);
            // ADS STRING(n) reserves n character bytes plus its terminating zero.
            byte[] data = new byte[checked(capacity + 1)];
            Buffer.BlockCopy(text, 0, data, 0, text.Length);
            EnsureConnected();
            string instancePath = AdsAddress.WithElementOffset(address, elementOffset);
            uint handle = await GetHandleAsync(instancePath, cancellationToken).ConfigureAwait(false);
            ResultWrite result = await _client.WriteAsync(handle, data.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded) throw AdsFailureClassifier.Create(result.ErrorCode, "写入 ADS 字符串 " + instancePath);
        }

        /// <summary>写入非字符串值。字符串请调用 WriteStringAsync。 Writes a non-string value. Use WriteStringAsync for strings.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset)
        {
            WriteAsync(address, dataType, valueText, elementOffset, CancellationToken.None).AsTask().GetAwaiter().GetResult();
        }

        /// <summary>写入非字符串值。字符串请调用 WriteStringAsync。 Writes a non-string value. Use WriteStringAsync for strings.</summary>
        /// <param name="address">TwinCAT 符号路径，例如 MAIN.Values[0]。 TwinCAT symbol path such as MAIN.Values[0].</param>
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
            if (dataType == PlcDataType.String) throw new ArgumentException("字符串写入必须提供标签配置的长度，请使用 WriteStringAsync。");
            if (_direct != null)
            {
                await _direct.WriteAsync(new PlcBatchWriteRequest(address, dataType, valueText, 1, elementOffset), cancellationToken).ConfigureAwait(false);
                return;
            }
            EnsureConnected();
            string instancePath = AdsAddress.WithElementOffset(address, elementOffset);
            uint handle = await GetHandleAsync(instancePath, cancellationToken).ConfigureAwait(false);
            object value = AdsDataCodec.ParseWriteValue(dataType, valueText);
            byte[] data = AdsDataCodec.EncodeWriteValue(value);
            ResultWrite result = await _client.WriteAsync(handle, data.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
                throw AdsFailureClassifier.Create(result.ErrorCode, "写入 ADS 标签 " + instancePath);
        }

        /// <summary>从指定索引开始计算可按原顺序合并到同一批次的写请求数。 Counts consecutive write requests that can share a batch starting at the given index.</summary>
        /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
        /// <param name="start">本次批次中首个请求的索引，从 0 开始。 Zero-based index of the first request in this batch.</param>
        /// <returns>可作为一批处理的连续请求数量。 Number of consecutive requests that can be processed together.</returns>
        public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start) =>
            AdsBatchWriteExecutor.Plan(requests, start, _options.MaxBatchItems);

        /// <summary>异步执行一批写请求，按原顺序报告每项错误。 Executes a batch of writes asynchronously and reports errors in request order.</summary>
        /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>与请求顺序一致的异常列表，成功项为 null。 Exceptions in request order, with null for each successful item.</returns>
        public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
            IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureConnected();
            if (_direct != null) return await _direct.WriteManyAsync(requests, cancellationToken).ConfigureAwait(false);
            var client = _client;
            await _handleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RefreshHandles();
                return await AdsBatchWriteExecutor.WriteAsync(requests, _options.MaxBatchItems, client,
                    GetHandleLockedAsync, () => _handlesInvalidated || client != _client, cancellationToken).ConfigureAwait(false);
            }
            finally { _handleLock.Release(); }
        }

        /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
        public void Dispose()
        {
            Disconnect();
            _handleLock.Dispose();
        }

        private async ValueTask<uint> GetHandleAsync(string instancePath, CancellationToken cancellationToken)
        {
            await _handleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RefreshHandles();
                return await GetHandleLockedAsync(instancePath, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _handleLock.Release();
            }
        }

        private void RefreshHandles()
        {
            if (!_handlesInvalidated) return;
            _handlesInvalidated = false;
            _handles.Clear();
        }

        private async ValueTask<uint> GetHandleLockedAsync(string instancePath, CancellationToken cancellationToken)
        {
            if (_handles.TryGetValue(instancePath, out uint existing)) return existing;
            ResultHandle result = await _client.CreateVariableHandleAsync(instancePath, cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
                throw AdsFailureClassifier.Create(result.ErrorCode, "解析 ADS 标签 " + instancePath);
            _handles[instancePath] = result.Handle;
            return result.Handle;
        }

        private ValueTask<uint> GetHandleForRequestAsync(PlcBatchReadRequest request, CancellationToken cancellationToken)
        {
            return GetHandleAsync(AdsAddress.WithElementOffset(request.Address, request.ElementOffset), cancellationToken);
        }

        private ValueTask<PlcReadResult> ReadRequestAsync(PlcBatchReadRequest request, CancellationToken cancellationToken)
        {
            return ReadAsync(request.Address, request.DataType, request.ElementCount, request.ElementOffset, cancellationToken);
        }

        /// <summary>释放当前标签配置不再使用的 ADS 符号句柄。 Releases ADS symbol handles no longer used by the current tag configuration.</summary>
        /// <param name="configured">重新配置后仍需使用的标签集合。 Tags still in use after reconfiguration.</param>
        /// <param name="token">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        public async ValueTask RetainConfiguredAddressesAsync(IEnumerable<PlcBatchReadRequest> configured, CancellationToken token)
        {
            if (_direct != null) { await _direct.RetainAsync(configured, token).ConfigureAwait(false); return; }
            var retained = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var request in configured)
            {
                try { retained.Add(AdsAddress.WithElementOffset(request.Address, request.ElementOffset)); }
                catch (Exception ex) when (ex is FormatException or NotSupportedException or OverflowException) { }
            }
            await _handleLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                foreach (var path in _handles.Keys.Where(path => !retained.Contains(path)).ToArray())
                {
                    token.ThrowIfCancellationRequested();
                    var deleted = await _client.DeleteVariableHandleAsync(_handles[path], token).ConfigureAwait(false);
                    if (deleted.Succeeded || deleted.ErrorCode == AdsErrorCode.DeviceNotFound)
                        _handles.Remove(path);
                }
            }
            finally { _handleLock.Release(); }
        }

        private void ReleaseHandles()
        {
            if (_client != null)
            {
                foreach (uint handle in _handles.Values)
                {
                    try { _client.TryDeleteVariableHandle(handle); }
                    catch { }
                }
            }
            _handles.Clear();
            _handlesInvalidated = false;
        }

        private void EnsureConnected()
        {
            if (!IsConnected)
                throw new PlcCommunicationException("ADS 目标尚未连接或设备状态探测失败。");
        }

        private void DisposeClient()
        {
            _targetReachable = false;
            if (_client == null)
                return;
            _client.AdsSymbolVersionChanged -= OnAdsSymbolVersionChanged;
            try { _client.Disconnect(); }
            catch { }
            _client.Dispose();
            _client = null;
        }

        private void OnAdsSymbolVersionChanged(object sender, AdsSymbolVersionChangedEventArgs args)
        {
            _handlesInvalidated = true;
        }
    }
}
