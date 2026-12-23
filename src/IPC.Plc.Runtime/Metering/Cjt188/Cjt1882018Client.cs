#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Communication.Metering.Cjt188
{
    /// <summary>通过 TCP 透传读取 CJ/T 188-2018 表计的普通明文数据。 Reads plain-text data from CJ/T 188-2018 meters over a transparent TCP channel.</summary>
    public sealed class Cjt1882018Client : IPlcClient, IPlcBatchReadClient, IAsyncPlcClient, IAsyncPlcBatchReadClient
    {
        private readonly Cjt188Client _inner;

        /// <summary>配置 CJ/T 188-2018 只读表计客户端。 Configures a read-only client for CJ/T 188-2018 meters.</summary>
        /// <param name="options">透传服务器地址、端口和超时设置。 Transparent TCP server address, port and timeout settings.</param>
        public Cjt1882018Client(PlcConnectionOptions options)
        {
            _inner = new Cjt188Client(options, lowByteFirst: true);
        }

        /// <summary>当前客户端使用的共享 TCP 透传通道是否已连接。 Whether the shared TCP channel used by this client is connected.</summary>
        public bool IsConnected => _inner.IsConnected;
        /// <summary>表计通信协议 CJ/T 188-2018。 The CJ/T 188-2018 meter protocol.</summary>
        public PlcProtocol Protocol => PlcProtocol.Cjt1882018;
        /// <summary>获取共享的表计 TCP 透传通道。 Acquires a shared transparent TCP channel for meter communication.</summary>
        public void Connect() => _inner.Connect();
        /// <summary>获取共享的表计 TCP 透传通道。 Acquires a shared transparent TCP channel for meter communication.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>连接准备就绪时完成的任务。 A task that completes when the connection is ready.</returns>
        public ValueTask ConnectAsync(CancellationToken cancellationToken) => _inner.ConnectAsync(cancellationToken);
        /// <summary>释放当前客户端对共享透传通道的占用。 Releases this client’s lease on the shared transparent channel.</summary>
        public void Disconnect() => _inner.Disconnect();
        /// <summary>释放当前客户端对共享透传通道的占用。 Releases this client’s lease on the shared transparent channel.</summary>
        /// <param name="cancellationToken">接口保留的取消令牌，断开流程不会中断。 Token reserved for interface compatibility. Disconnection runs to completion.</param>
        /// <returns>断开后完成的任务。 A task that completes on disconnection.</returns>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken) => _inner.DisconnectAsync(cancellationToken);

        /// <summary>读取 CJ/T 188-2018 表计的数据项并按指定类型解码。 Reads a CJ/T 188-2018 meter item and decodes it as the requested type.</summary>
        /// <param name="address">表计地址和数据标识，例如 CJ188-2018:12345678901234:901F。 Meter address and data identifier, such as CJ188-2018:12345678901234:901F.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">保留的数量参数。单个数据项填 1。 Reserved count. Use 1 for one meter item.</param>
        /// <param name="elementOffset">保留的元素偏移，表计读取使用 0。 Reserved offset. Use 0 for meter reads.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public PlcReadResult Read(string address, PlcDataType dataType, int elementCount, int elementOffset)
        {
            PlcReadResult result = _inner.Read(NormalizeAddress(address), dataType, elementCount, elementOffset);
            return ConvertResult(result);
        }

        /// <summary>读取 CJ/T 188-2018 表计的数据项并按指定类型解码。 Reads a CJ/T 188-2018 meter item and decodes it as the requested type.</summary>
        /// <param name="address">表计地址和数据标识，例如 CJ188-2018:12345678901234:901F。 Meter address and data identifier, such as CJ188-2018:12345678901234:901F.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">保留的数量参数。单个数据项填 1。 Reserved count. Use 1 for one meter item.</param>
        /// <param name="elementOffset">保留的元素偏移，表计读取使用 0。 Reserved offset. Use 0 for meter reads.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public async ValueTask<PlcReadResult> ReadAsync(
            string address,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            PlcReadResult result = await _inner.ReadAsync(
                NormalizeAddress(address), dataType, elementCount, elementOffset, cancellationToken).ConfigureAwait(false);
            return ConvertResult(result);
        }

        /// <summary>批量读取表计数据。相同表计和数据项的请求共用原始响应。 Reads multiple meter items. Requests for the same meter and item share the raw response.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            IList<PlcBatchReadRequest> normalized = NormalizeRequests(requests);
            return RemapResults(requests, _inner.ReadMany(normalized));
        }

        /// <summary>批量读取表计数据。相同表计和数据项的请求共用原始响应。 Reads multiple meter items. Requests for the same meter and item share the raw response.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            IList<PlcBatchReadRequest> normalized = NormalizeRequests(requests);
            IList<PlcBatchReadResult> results = await _inner.ReadManyAsync(normalized, cancellationToken).ConfigureAwait(false);
            return RemapResults(requests, results);
        }

        /// <summary>此 CJ/T 188-2018 客户端仅支持读表，写入会失败。 This CJ/T 188-2018 client is read-only. Write requests fail.</summary>
        /// <param name="address">表计地址和数据标识，例如 CJ188-2018:12345678901234:901F。 Meter address and data identifier, such as CJ188-2018:12345678901234:901F.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">接口保留的元素偏移。 Element offset reserved for interface compatibility.</param>
        /// <exception cref="NotSupportedException">此表计驱动仅允许读取。 This meter driver only supports reads.</exception>
        public void Write(string address, PlcDataType dataType, string valueText, int elementOffset) =>
            throw new NotSupportedException("CJ/T188-2018 当前按表计安全策略仅开放读数据；参数设置和控制操作未开放。");

        /// <summary>此 CJ/T 188-2018 客户端仅支持读表，写入会失败。 This CJ/T 188-2018 client is read-only. Write requests fail.</summary>
        /// <param name="address">表计地址和数据标识，例如 CJ188-2018:12345678901234:901F。 Meter address and data identifier, such as CJ188-2018:12345678901234:901F.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">接口保留的元素偏移。 Element offset reserved for interface compatibility.</param>
        /// <param name="cancellationToken">接口保留的取消令牌。 Cancellation token reserved for interface compatibility.</param>
        /// <returns>表示不支持写入的失败任务。 A faulted task indicating that writes are unsupported.</returns>
        /// <exception cref="NotSupportedException">此表计驱动仅允许读取。 This meter driver only supports reads.</exception>
        public ValueTask WriteAsync(
            string address,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken) =>
            ValueTask.FromException(new NotSupportedException("CJ/T188-2018 当前按表计安全策略仅开放读数据。"));

        /// <summary>释放当前表计客户端的通道资源。 Releases the channel resources held by this meter client.</summary>
        public void Dispose() => _inner.Dispose();

        private static PlcReadResult ConvertResult(PlcReadResult result) =>
            new PlcReadResult(0x1888, "CJ/T188-2018", result.Value);

        internal static string NormalizeAddress(string address)
        {
            string normalized = (address ?? string.Empty).Trim();
            const string versionPrefix = "CJ188-2018:";
            return normalized.StartsWith(versionPrefix, StringComparison.OrdinalIgnoreCase)
                ? "CJ188:" + normalized.Substring(versionPrefix.Length)
                : normalized;
        }

        private static IList<PlcBatchReadRequest> NormalizeRequests(IList<PlcBatchReadRequest> requests)
        {
            if (requests == null)
                throw new ArgumentNullException(nameof(requests));
            List<PlcBatchReadRequest> result = new List<PlcBatchReadRequest>(requests.Count);
            foreach (PlcBatchReadRequest request in requests)
            {
                result.Add(new PlcBatchReadRequest(
                    NormalizeAddress(request.Address),
                    request.DataType,
                    request.ElementCount,
                    request.ElementOffset));
            }
            return result;
        }

        private static IList<PlcBatchReadResult> RemapResults(
            IList<PlcBatchReadRequest> requests,
            IList<PlcBatchReadResult> results)
        {
            List<PlcBatchReadResult> remapped = new List<PlcBatchReadResult>(results.Count);
            for (int i = 0; i < results.Count; i++)
            {
                PlcBatchReadResult result = results[i];
                remapped.Add(result.Success
                    ? PlcBatchReadResult.FromSuccess(requests[i], ConvertResult(result.Result!))
                    : result.IsDeferred ? PlcBatchReadResult.FromDeferred(requests[i], result.ErrorMessage)
                    : PlcBatchReadResult.FromFailure(requests[i], result.ErrorMessage, result.FailureScope));
            }
            return remapped;
        }
    }
}
