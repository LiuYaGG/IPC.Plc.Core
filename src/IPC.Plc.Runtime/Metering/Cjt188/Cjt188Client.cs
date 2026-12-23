/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.Metering.Cjt188
* 项目描述 ：
* 类 名 称 ：Cjt188Client
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.Metering.Cjt188
* 机器名称 ：UNKNOWN 
* CLR 版本 ：10.0.0
* 作    者 ：ipc
* 创建时间 ：2026-06-23 17:52:06
* 更新时间 ：2026-06-23 17:52:06
* 版 本 号 ：v1.0.0.0
*******************************************************************
* Copyright @ ipc 2026. All rights reserved.
*******************************************************************
//----------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.Metering;

namespace IPC.Plc.Communication.Metering.Cjt188
{
    
    
    
    
    
    
    
    
    
    /// <summary>通过 TCP 透传读取 CJ/T 188-2004 表计的数据。 Reads data from CJ/T 188-2004 meters over a transparent TCP channel.</summary>
    public sealed class Cjt188Client : IPlcClient, IPlcBatchReadClient, IAsyncPlcClient, IAsyncPlcBatchReadClient
    {
        private readonly PlcConnectionOptions _options;
        private SharedTransparentTcpLease? _channelLease;

        private readonly bool _lowByteFirst;

        /// <summary>配置 CJ/T 188-2004 只读表计客户端。 Configures a read-only client for CJ/T 188-2004 meters.</summary>
        /// <param name="options">透传服务器地址、端口和超时设置。 Transparent TCP server address, port and timeout settings.</param>
        public Cjt188Client(PlcConnectionOptions options) : this(options, false) { }

        internal Cjt188Client(PlcConnectionOptions options, bool lowByteFirst)
        {
            _lowByteFirst = lowByteFirst;
            _options = options ?? throw new ArgumentNullException("options");
        }

        /// <summary>当前客户端使用的共享 TCP 透传通道是否已连接。 Whether the shared TCP channel used by this client is connected.</summary>
        public bool IsConnected
        {
            get { return _channelLease?.IsConnected == true; }
        }

        /// <summary>表计通信协议 CJ/T 188-2004。 The CJ/T 188-2004 meter protocol.</summary>
        public PlcProtocol Protocol
        {
            get { return PlcProtocol.Cjt1882004; }
        }

        /// <summary>获取共享的表计 TCP 透传通道。 Acquires a shared transparent TCP channel for meter communication.</summary>
        public void Connect()
        {
            Disconnect();
            if (string.IsNullOrWhiteSpace(_options.Host))
                throw new InvalidOperationException("CJ/T188-2004 当前内置驱动使用 TCP 透明传输，请配置串口服务器 IP。");

            try
            {
                _channelLease = SharedTransparentTcpChannelRegistry.Acquire(_options);
            }
            catch
            {
                _channelLease?.Dispose();
                _channelLease = null;
                throw;
            }
        }

        /// <summary>获取共享的表计 TCP 透传通道。 Acquires a shared transparent TCP channel for meter communication.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>连接准备就绪时完成的任务。 A task that completes when the connection is ready.</returns>
        public async ValueTask ConnectAsync(CancellationToken cancellationToken)
        {
            Disconnect();
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(_options.Host))
                throw new InvalidOperationException("CJ/T188-2004 TCP host is not configured.");

            try
            {
                _channelLease = await SharedTransparentTcpChannelRegistry.AcquireAsync(_options, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                _channelLease?.Dispose();
                _channelLease = null;
                throw;
            }
        }

        /// <summary>释放当前客户端对共享透传通道的占用。 Releases this client’s lease on the shared transparent channel.</summary>
        public void Disconnect()
        {
            if (_channelLease != null)
            {
                _channelLease.Dispose();
                _channelLease = null;
            }
        }

        /// <summary>释放当前客户端对共享透传通道的占用。 Releases this client’s lease on the shared transparent channel.</summary>
        /// <param name="cancellationToken">接口保留的取消令牌，断开流程不会中断。 Token reserved for interface compatibility. Disconnection runs to completion.</param>
        /// <returns>断开后完成的任务。 A task that completes on disconnection.</returns>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken)
        {
            Disconnect();
            return ValueTask.CompletedTask;
        }

        /// <summary>读取 CJ/T 188-2004 表计的数据项并按指定类型解码。 Reads a CJ/T 188-2004 meter item and decodes it as the requested type.</summary>
        /// <param name="addressText">表计地址和数据标识，例如 CJ188:12345678901234:901F。 Meter address and data identifier, such as CJ188:12345678901234:901F.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">保留的数量参数。单个数据项填 1。 Reserved count. Use 1 for one meter item.</param>
        /// <param name="elementOffset">保留的元素偏移，表计读取使用 0。 Reserved offset. Use 0 for meter reads.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public PlcReadResult Read(string addressText, PlcDataType dataType, int elementCount, int elementOffset)
        {
            EnsureConnected();
            Cjt188Address address = Cjt188Address.Parse(addressText);
            byte[] data = ReadRawData(address);
            object value = DecodeValue(address, data, dataType);
            return new PlcReadResult(0x1884, "CJ/T188-2004", value);
        }

        /// <summary>读取 CJ/T 188-2004 表计的数据项并按指定类型解码。 Reads a CJ/T 188-2004 meter item and decodes it as the requested type.</summary>
        /// <param name="addressText">表计地址和数据标识，例如 CJ188:12345678901234:901F。 Meter address and data identifier, such as CJ188:12345678901234:901F.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">保留的数量参数。单个数据项填 1。 Reserved count. Use 1 for one meter item.</param>
        /// <param name="elementOffset">保留的元素偏移，表计读取使用 0。 Reserved offset. Use 0 for meter reads.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public async ValueTask<PlcReadResult> ReadAsync(
            string addressText,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            EnsureConnected();
            Cjt188Address address = Cjt188Address.Parse(addressText);
            byte[] data = await ReadRawDataAsync(address, cancellationToken).ConfigureAwait(false);
            object value = DecodeValue(address, data, dataType);
            return new PlcReadResult(0x1884, "CJ/T188-2004", value);
        }

        /// <summary>批量读取表计数据。相同表计和数据项的请求共用原始响应。 Reads multiple meter items. Requests for the same meter and item share the raw response.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            EnsureConnected();
            return MeterBatchReadExecutor.ReadMany(requests, new MeterBatchReadContext<Cjt188Address>
            {
                ParseAddress = Cjt188Address.Parse,
                GetAddressKey = GetAddressKey,
                GetMeterKey = address => address.MeterType.ToString("X2") + ":" + address.MeterAddress,
                ReadRawData = ReadRawData,
                DecodeValue = DecodeValue,
                TypeCode = 0x1884,
                TypeName = "CJ/T188-2004"
            });
        }

        /// <summary>批量读取表计数据。相同表计和数据项的请求共用原始响应。 Reads multiple meter items. Requests for the same meter and item share the raw response.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            EnsureConnected();
            return await MeterBatchReadExecutor.ReadManyAsync(requests, new MeterAsyncBatchReadContext<Cjt188Address>
            {
                ParseAddress = Cjt188Address.Parse,
                GetAddressKey = GetAddressKey,
                GetMeterKey = address => address.MeterType.ToString("X2") + ":" + address.MeterAddress,
                ReadRawDataAsync = ReadRawDataAsync,
                DecodeValue = DecodeValue,
                TypeCode = 0x1884,
                TypeName = "CJ/T188-2004"
            }, cancellationToken).ConfigureAwait(false);
        }

        private byte[] ReadRawData(Cjt188Address address) =>
            ReadRawDataAsync(address, CancellationToken.None).AsTask().GetAwaiter().GetResult();

        private async ValueTask<byte[]> ReadRawDataAsync(Cjt188Address address, CancellationToken cancellationToken)
        {
            var lease = _channelLease ?? throw new IOException("表计透传连接已关闭。");
            using IDisposable operation = await lease.EnterAsync(cancellationToken).ConfigureAwait(false);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_options.TimeoutMilliseconds > 0 ? _options.TimeoutMilliseconds : 3000);
            byte sequence = lease.NextSequence();
            byte[] request = Cjt188Frame.BuildReadRequest(address, sequence, _lowByteFirst);
            NetworkStream stream = lease.Stream;
            try
            {
                await stream.WriteAsync(request, timeout.Token).ConfigureAwait(false);
                while (true)
                {
                    byte[] response = await ReadResponseAsync(lease, timeout.Token).ConfigureAwait(false);
                    if (Cjt188Frame.MatchesRequest(response, address, sequence, _lowByteFirst))
                        return Cjt188Frame.ExtractReadData(response, address, sequence, _lowByteFirst);
                }
            }
            catch (IOException)
            {
                lease.MarkTransportFailure();
                throw;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Cjt188 等待对应表计的回复超时。");
            }
        }

        private static object DecodeValue(Cjt188Address address, byte[] data, PlcDataType dataType)
        {
            return Cjt188DataCodec.Decode(data, address, dataType);
        }

        private static string GetAddressKey(Cjt188Address address)
        {
            return address.MeterType.ToString("X2") + ":" + address.MeterAddress + ":" + address.DataIdentifier;
        }

        /// <summary>此 CJ/T 188-2004 客户端仅支持读表，写入会失败。 This CJ/T 188-2004 client is read-only. Write requests fail.</summary>
        /// <param name="addressText">表计地址和数据标识，例如 CJ188:12345678901234:901F。 Meter address and data identifier, such as CJ188:12345678901234:901F.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">接口保留的元素偏移。 Element offset reserved for interface compatibility.</param>
        /// <exception cref="NotSupportedException">此表计驱动仅允许读取。 This meter driver only supports reads.</exception>
        public void Write(string addressText, PlcDataType dataType, string valueText, int elementOffset)
        {
            throw new NotSupportedException("CJ/T188-2004 内置驱动当前只支持读表。");
        }

        /// <summary>此 CJ/T 188-2004 客户端仅支持读表，写入会失败。 This CJ/T 188-2004 client is read-only. Write requests fail.</summary>
        /// <param name="addressText">表计地址和数据标识，例如 CJ188:12345678901234:901F。 Meter address and data identifier, such as CJ188:12345678901234:901F.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">接口保留的元素偏移。 Element offset reserved for interface compatibility.</param>
        /// <param name="cancellationToken">接口保留的取消令牌。 Cancellation token reserved for interface compatibility.</param>
        /// <returns>此只读实现直接抛出异常，无法返回任务。 This read-only implementation throws before returning a task.</returns>
        /// <exception cref="NotSupportedException">此表计驱动仅允许读取。 This meter driver only supports reads.</exception>
        public ValueTask WriteAsync(
            string addressText,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException("CJ/T188-2004 built-in driver is read-only.");
        }

        /// <summary>释放当前表计客户端的通道资源。 Releases the channel resources held by this meter client.</summary>
        public void Dispose()
        {
            Disconnect();
        }

        private async ValueTask<byte[]> ReadResponseAsync(
            SharedTransparentTcpLease lease,
            CancellationToken cancellationToken)
        {
            byte[] one = new byte[1];
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(_options.TimeoutMilliseconds <= 0 ? 3000 : _options.TimeoutMilliseconds);
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (DateTime.UtcNow > deadline)
                    throw new TimeoutException("CJ/T188-2004 read timed out while waiting for frame start.");
                await lease.ReadExactAsync(one, 0, 1, cancellationToken).ConfigureAwait(false);
            }
            while (one[0] != 0x68);

            byte[] header = new byte[11];
            header[0] = 0x68;
            await lease.ReadExactAsync(header, 1, 10, cancellationToken).ConfigureAwait(false);
            byte[] frame = new byte[13 + header[10]];
            Buffer.BlockCopy(header, 0, frame, 0, header.Length);
            await lease.ReadExactAsync(frame, header.Length, frame.Length - header.Length, cancellationToken).ConfigureAwait(false);
            return frame;
        }

        private void EnsureConnected()
        {
            if (!IsConnected)
                throw new PlcCommunicationException("CJ/T188 客户端未连接。");
        }
    }
}
