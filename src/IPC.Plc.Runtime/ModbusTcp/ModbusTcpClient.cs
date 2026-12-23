/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.ModbusTcp
* 项目描述 ：
* 类 名 称 ：ModbusTcpClient
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.ModbusTcp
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
using NModbus;
using IPC.Plc.Communication.ModbusUdp;

namespace IPC.Plc.Communication.ModbusTcp
{
    
    
    
    
    
    
    
    
    
    /// <summary>通过 Modbus TCP 读写位和寄存器，并为 UDP 客户端提供通用编解码。 Reads and writes bits and registers over Modbus TCP and shares encoding and decoding with the UDP client.</summary>
    public class ModbusTcpClient : IHaGuardedWriteClient, IPlcClient, IPlcBatchReadClient, IAsyncPlcClient, IAsyncPlcBatchReadClient, IPlcStringWriter, IAsyncPlcBatchWriteClient
    {
        private const int MaxReadCoils = NModbusMasterAdapter.MaxReadBits;
        private const int MaxWriteCoils = NModbusMasterAdapter.MaxWriteBits;
        private const int MaxReadRegisters = NModbusMasterAdapter.MaxReadRegisters;
        private const int MaxWriteRegisters = NModbusMasterAdapter.MaxWriteRegisters;

        private readonly PlcConnectionOptions _options;
        private readonly ModbusDriverOptions _driverOptions;
        private readonly PlcProtocol _protocol;
        private UdpClient? _udpClient;
        private TcpClient? _tcpClient;
        private NetworkStream? _stream;
        private IModbusMasterAdapter? _adapter;
        private ushort _transactionId;

        /// <summary>创建 Modbus TCP 客户端并解析网络驱动参数。 Creates a Modbus TCP client and parses network driver options.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        public ModbusTcpClient(PlcConnectionOptions options)
            : this(options, PlcProtocol.ModbusTcp)
        {
        }

        /// <summary>按指定的 Modbus 传输协议初始化客户端。 Initializes the client for the specified Modbus transport.</summary>
        /// <param name="options">目标设备的连接和驱动配置。 Connection and driver settings for the target device.</param>
        /// <param name="protocol">Modbus TCP 或 UDP 协议。 The Modbus TCP or UDP protocol.</param>
        protected ModbusTcpClient(PlcConnectionOptions options, PlcProtocol protocol)
        {
            if (options == null)
                throw new ArgumentNullException("options");
            _options = options;
            _protocol = protocol;
            _driverOptions = ModbusDriverOptions.ParseNetwork(options.DriverOptionsJson);
        }

        /// <summary>本地连接是否已建立。UDP 端点就绪后仍需通过响应确认设备可达。 Whether the local connection is ready. A UDP endpoint still requires a response to confirm device reachability.</summary>
        public bool IsConnected
        {
            get { return _adapter != null && (_protocol == PlcProtocol.ModbusUdp ? _udpClient != null : _tcpClient != null && _tcpClient.Connected); }
        }

        /// <summary>客户端使用的 Modbus 网络协议，TCP 或 UDP。 The Modbus network protocol in use, TCP or UDP.</summary>
        public PlcProtocol Protocol
        {
            get { return _protocol; }
        }

        /// <summary>重建 Modbus 网络连接。未指定有效端口时使用 502。 Reopens the Modbus connection, using port 502 when the configured port is nonpositive.</summary>
        public void Connect()
        {
            using CancellationTokenSource timeout = new CancellationTokenSource(
                _options.TimeoutMilliseconds > 0 ? _options.TimeoutMilliseconds : 3000);
            ConnectAsync(timeout.Token).AsTask().GetAwaiter().GetResult();
        }

        /// <summary>重建 Modbus 网络连接。未指定有效端口时使用 502。 Reopens the Modbus connection, using port 502 when the configured port is nonpositive.</summary>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>连接准备就绪时完成的任务。 A task that completes when the connection is ready.</returns>
        public async ValueTask ConnectAsync(CancellationToken cancellationToken)
        {
            Disconnect();
            cancellationToken.ThrowIfCancellationRequested();
            _ = GetUnitId(); // Reject invalid station numbers before contacting the endpoint.

            int port = _options.Port <= 0 ? 502 : _options.Port;
            if (_protocol == PlcProtocol.ModbusUdp)
            {
                var addresses = await System.Net.Dns.GetHostAddressesAsync(_options.Host, cancellationToken).ConfigureAwait(false);
                var udp = new UdpClient(addresses[0].AddressFamily);
                try
                {
                    udp.Connect(new System.Net.IPEndPoint(addresses[0], port));
                    _udpClient = udp;
                    _adapter = new ModbusUdpMasterAdapter(udp, GetUnitId(), _options.TimeoutMilliseconds, _driverOptions);
                }
                catch { udp.Dispose(); _udpClient = null; _adapter = null; throw; }
                return;
            }
            TcpClient client = new TcpClient();
            try
            {
                client.ReceiveTimeout = _options.TimeoutMilliseconds;
                client.SendTimeout = _options.TimeoutMilliseconds;
                await client.ConnectAsync(_options.Host, port, cancellationToken).ConfigureAwait(false);
                NetworkStream stream = client.GetStream();
                stream.ReadTimeout = _options.TimeoutMilliseconds;
                stream.WriteTimeout = _options.TimeoutMilliseconds;
                _tcpClient = client;
                _stream = stream;
                _adapter = CreateAdapter(client);
            }
            catch
            {
                client.Close();
                _tcpClient = null;
                _stream = null;
                _adapter = null;
                throw;
            }
        }

        /// <summary>释放当前 Modbus 适配器及其网络连接。 Releases the current Modbus adapter and network connection.</summary>
        public void Disconnect()
        {
            if (_adapter != null)
            {
                _adapter.Dispose();
                _adapter = null;
            }

            _udpClient?.Dispose();
            _udpClient = null;

            if (_stream != null)
            {
                _stream.Close();
                _stream = null;
            }

            if (_tcpClient != null)
            {
                _tcpClient.Close();
                _tcpClient = null;
            }
        }

        /// <summary>释放当前 Modbus 适配器及其网络连接。 Releases the current Modbus adapter and network connection.</summary>
        /// <param name="cancellationToken">接口保留的取消令牌，断开流程不会中断。 Token reserved for interface compatibility. Disconnection runs to completion.</param>
        /// <returns>断开后完成的任务。 A task that completes on disconnection.</returns>
        public ValueTask DisconnectAsync(CancellationToken cancellationToken)
        {
            Disconnect();
            return ValueTask.CompletedTask;
        }

        /// <summary>按地址和数据类型读取 Modbus 位或寄存器。 Reads Modbus bits or registers using the specified address and data type.</summary>
        /// <param name="addressText">当前数据类型对应的 Modbus 地址。 A Modbus address suitable for the specified data type.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">数组元素数或字符串字节容量，标量请填 1。 Array element count or string capacity in bytes. Use 1 for a scalar.</param>
        /// <param name="elementOffset">数组元素偏移，从 0 开始，字节数组按字节计。 Zero-based array element offset, measured in bytes for byte arrays.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public PlcReadResult Read(string addressText, PlcDataType dataType, int elementCount, int elementOffset)
        {
            EnsureConnected();
            if (elementCount <= 0)
                elementCount = 1;

            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            address.ValidateRange(dataType, elementCount, elementOffset);
            if (address.IsBitArea)
            {
                if (!ModbusDataCodec.IsBitType(dataType))
                    throw new NotSupportedException("线圈/离散输入只能按 BOOL、Coil 或 Discrete Input 类型读取。");
                int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                bool[] bits = ReadBits(start.Area, start.Address, count);
                return new PlcReadResult(GetTypeCode(start.Area), GetTypeName(start.Area), ModbusDataCodec.DecodeBits(dataType, bits, count));
            }

            if (ModbusDataCodec.IsBitOnlyType(dataType))
                throw new NotSupportedException("Coil/Discrete Input 类型只能用于 Modbus 位区域地址。");

            if (address.IsBitArea)
                throw new NotSupportedException("线圈/离散输入只能按 BOOL、Coil 或 Discrete Input 类型读取。");

            if (IsRegisterBitAccess(address, dataType))
            {
                int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                int registerCount = (start.BitIndex + count + 15) / 16;
                byte[] registerBytes = ReadRegisters(start.Area, start.Address, registerCount);
                return new PlcReadResult(GetTypeCode(start.Area), GetTypeName(start.Area) + ".BIT", ModbusDataCodec.DecodeRegisterBits(dataType, registerBytes, start.BitIndex, count));
            }

            bool usesCount = PlcDataTypeHelper.IsArray(dataType) || dataType == PlcDataType.String;
            int registerOffset = ModbusDataCodec.GetRegisterOffset(dataType, elementOffset);
            ModbusAddress registerStart = address.OffsetRegisters(registerOffset);
            int registers = ModbusDataCodec.GetRegisterCount(dataType, usesCount ? elementCount : 1, elementOffset);
            byte[] data = ReadRegisters(registerStart.Area, registerStart.Address, registers);
            object value = ModbusDataCodec.DecodeRegisters(dataType, data, usesCount ? elementCount : 1, _driverOptions.ResolveDataFormat(_options.WordOrder), elementOffset, _driverOptions.StringEncoding);
            return new PlcReadResult(GetTypeCode(registerStart.Area), GetTypeName(registerStart.Area), value);
        }

        #if false
        public async ValueTask<PlcReadResult> ReadAsync(
            string addressText,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            if (elementCount <= 0)
                elementCount = 1;

            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            if (address.IsBitArea)
            {
                if (!ModbusDataCodec.IsBitType(dataType))
                    throw new NotSupportedException("绾垮湀/绂绘暎杈撳叆鍙兘鎸?BOOL銆丆oil 鎴?Discrete Input 绫诲瀷璇诲彇銆?);
                int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                bool[] bits = await ReadBitsAsync(start.Area, start.Address, count, cancellationToken).ConfigureAwait(false);
                return new PlcReadResult(GetTypeCode(start.Area), GetTypeName(start.Area), ModbusDataCodec.DecodeBits(dataType, bits, count));
            }

            if (ModbusDataCodec.IsBitOnlyType(dataType))
                throw new NotSupportedException("Coil/Discrete Input 绫诲瀷鍙兘鐢ㄤ簬 Modbus 浣嶅尯鍩熷湴鍧€銆?);

            if (address.IsBitArea)
                throw new NotSupportedException("绾垮湀/绂绘暎杈撳叆鍙兘鎸?BOOL銆丆oil 鎴?Discrete Input 绫诲瀷璇诲彇銆?);

            if (IsRegisterBitAccess(address, dataType))
            {
                int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                int registerCount = (start.BitIndex + count + 15) / 16;
                byte[] registerBytes = await ReadRegistersAsync(start.Area, start.Address, registerCount, cancellationToken).ConfigureAwait(false);
                return new PlcReadResult(GetTypeCode(start.Area), GetTypeName(start.Area) + ".BIT", ModbusDataCodec.DecodeRegisterBits(dataType, registerBytes, start.BitIndex, count));
            }

            bool usesCount = PlcDataTypeHelper.IsArray(dataType) || dataType == PlcDataType.String;
            int registerOffset = PlcDataTypeHelper.IsArray(dataType) ? ModbusDataCodec.GetRegisterOffset(dataType, elementOffset) : 0;
            ModbusAddress registerStart = address.OffsetRegisters(registerOffset);
            int registers = ModbusDataCodec.GetRegisterCount(dataType, usesCount ? elementCount : 1);
            byte[] data = await ReadRegistersAsync(registerStart.Area, registerStart.Address, registers, cancellationToken).ConfigureAwait(false);
            object value = ModbusDataCodec.DecodeRegisters(dataType, data, usesCount ? elementCount : 1, _driverOptions.ResolveDataFormat(_options.WordOrder), 0, _driverOptions.StringEncoding);
            return new PlcReadResult(GetTypeCode(registerStart.Area), GetTypeName(registerStart.Area), value);
        }

        #endif

        /// <summary>按地址和数据类型读取 Modbus 位或寄存器。 Reads Modbus bits or registers using the specified address and data type.</summary>
        /// <param name="addressText">当前数据类型对应的 Modbus 地址。 A Modbus address suitable for the specified data type.</param>
        /// <param name="dataType">期望的返回数据类型。 The requested result type.</param>
        /// <param name="elementCount">数组元素数或字符串字节容量，标量请填 1。 Array element count or string capacity in bytes. Use 1 for a scalar.</param>
        /// <param name="elementOffset">数组元素偏移，从 0 开始，字节数组按字节计。 Zero-based array element offset, measured in bytes for byte arrays.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>解码后的值及类型信息。 The decoded value and type information.</returns>
        public async ValueTask<PlcReadResult> ReadAsync(
            string addressText,
            PlcDataType dataType,
            int elementCount,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            if (elementCount <= 0)
                elementCount = 1;

            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            address.ValidateRange(dataType, elementCount, elementOffset);
            if (address.IsBitArea)
            {
                if (!ModbusDataCodec.IsBitType(dataType))
                    throw new NotSupportedException("Modbus bit areas can only be read as BOOL, Coil, or Discrete Input types.");
                int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                bool[] bits = await ReadBitsAsync(start.Area, start.Address, count, cancellationToken).ConfigureAwait(false);
                return new PlcReadResult(GetTypeCode(start.Area), GetTypeName(start.Area), ModbusDataCodec.DecodeBits(dataType, bits, count));
            }

            if (ModbusDataCodec.IsBitOnlyType(dataType))
                throw new NotSupportedException("Coil and Discrete Input types can only be used with Modbus bit addresses.");

            if (address.IsBitArea)
                throw new NotSupportedException("Modbus bit areas can only be read as BOOL, Coil, or Discrete Input types.");

            if (IsRegisterBitAccess(address, dataType))
            {
                int count = PlcDataTypeHelper.IsArray(dataType) ? elementCount : 1;
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                int registerCount = (start.BitIndex + count + 15) / 16;
                byte[] registerBytes = await ReadRegistersAsync(start.Area, start.Address, registerCount, cancellationToken).ConfigureAwait(false);
                return new PlcReadResult(GetTypeCode(start.Area), GetTypeName(start.Area) + ".BIT", ModbusDataCodec.DecodeRegisterBits(dataType, registerBytes, start.BitIndex, count));
            }

            bool usesCount = PlcDataTypeHelper.IsArray(dataType) || dataType == PlcDataType.String;
            int registerOffset = ModbusDataCodec.GetRegisterOffset(dataType, elementOffset);
            ModbusAddress registerStart = address.OffsetRegisters(registerOffset);
            int registers = ModbusDataCodec.GetRegisterCount(dataType, usesCount ? elementCount : 1, elementOffset);
            byte[] data = await ReadRegistersAsync(registerStart.Area, registerStart.Address, registers, cancellationToken).ConfigureAwait(false);
            object value = ModbusDataCodec.DecodeRegisters(dataType, data, usesCount ? elementCount : 1, _driverOptions.ResolveDataFormat(_options.WordOrder), elementOffset, _driverOptions.StringEncoding);
            return new PlcReadResult(GetTypeCode(registerStart.Area), GetTypeName(registerStart.Area), value);
        }

        /// <summary>按区域、间距和单帧上限合并批读请求。 Groups reads by address area, permitted gap and frame limits.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            EnsureConnected();
            return ModbusBatchReadExecutor.ReadMany(requests, new ModbusBatchReadContext
            {
                ReadBits = ReadBits,
                ReadRegisters = ReadRegisters,
                GetTypeCode = GetTypeCode,
                GetTypeName = GetTypeName,
                MaxReadBits = _driverOptions.MaxReadBits,
                MaxReadRegisters = _driverOptions.MaxReadRegisters,
                MaxGapPoints = _driverOptions.MaxBatchGapPoints,
                StringEncoding = _driverOptions.StringEncoding,
                DataFormat = _driverOptions.ResolveDataFormat(_options.WordOrder)
            });
        }

        /// <summary>按区域、间距和单帧上限合并批读请求。 Groups reads by address area, permitted gap and frame limits.</summary>
        /// <param name="requests">按所需结果顺序排列的点位读取请求。 Tag read requests in the desired result order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
        /// <returns>与请求顺序对应的逐项读取结果。 An individual result for each read in request order.</returns>
        public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(
            IList<PlcBatchReadRequest> requests,
            CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return await ModbusBatchReadExecutor.ReadManyAsync(requests, new ModbusAsyncBatchReadContext
            {
                ReadBitsAsync = ReadBitsAsync,
                ReadRegistersAsync = ReadRegistersAsync,
                GetTypeCode = GetTypeCode,
                GetTypeName = GetTypeName,
                MaxReadBits = _driverOptions.MaxReadBits,
                MaxReadRegisters = _driverOptions.MaxReadRegisters,
                MaxGapPoints = _driverOptions.MaxBatchGapPoints,
                StringEncoding = _driverOptions.StringEncoding,
                DataFormat = _driverOptions.ResolveDataFormat(_options.WordOrder)
            }, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>计算从指定位置起能合并到单帧中的连续请求数。 Counts consecutive requests that fit in a single frame from the specified position.</summary>
        /// <param name="requests">按执行顺序排列的写入请求。 Write requests in execution order.</param>
        /// <param name="start">首个请求的索引，从 0 开始。 Zero-based index of the first request.</param>
        /// <returns>可合并的请求数，返回 1 时使用单项写入。 The number of requests to combine. A result of 1 selects the single-write path.</returns>
        public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
            => ModbusBatchWrite.GetCount(requests, start, _driverOptions, _options.WordOrder);

        /// <summary>使用一个请求写入连续线圈或保持寄存器，地址间不填补空隙。 Writes consecutive coils or holding registers in one request without filling gaps.</summary>
        /// <param name="requests">至少两项可合并的写入，必须属于同一区域且满足单帧限制。 At least two compatible writes in one area within the frame limit.</param>
        /// <param name="cancellationToken">请求取消后续操作。已发送的写入仍可能生效。 Requests cancellation of remaining work. Writes already sent may still take effect.</param>
        /// <returns>按请求顺序返回结果，成功项为 null。整帧失败时抛出异常。 Results in request order, with null for success. A frame failure raises an exception.</returns>
        /// <exception cref="ArgumentException">请求无法合并成一个合法的批写报文。 The requests cannot form one valid batch write.</exception>
        public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
            IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = ModbusBatchWrite.Prepare(requests, _driverOptions, _options.WordOrder);
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return await batch.SendAsync(GetAdapter(), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>按编码后的字节容量写入保持寄存器并将剩余空间清零。容量为奇数时保留边界外的相邻字节。 Writes a fixed-capacity string to holding registers with zero padding. An odd capacity preserves the neighboring byte outside the field.</summary>
        /// <param name="addressText">首个保持寄存器的地址。 The first holding register address.</param>
        /// <param name="value">按驱动配置编码的字符串。 The text to encode using the configured driver encoding.</param>
        /// <param name="capacity">字符串区域的字节容量。 Capacity of the string field in bytes.</param>
        /// <param name="elementOffset">必须为 0。请通过寄存器地址指定起点。 Must be 0. Specify the start using the register address.</param>
        /// <param name="cancellationToken">请求取消后续操作。已发送的写入仍可能生效。 Requests cancellation of remaining work. Writes already sent may still take effect.</param>
        /// <returns>字符串写入完成时结束的任务。 A task that completes when the string has been written.</returns>
        public async ValueTask WriteStringAsync(string addressText, string value, int capacity, int elementOffset, CancellationToken cancellationToken)
        {
            if (elementOffset != 0) throw new ArgumentException("Modbus 字符串不支持元素偏移，请调整起始地址。", nameof(elementOffset));
            ModbusAddress address = ModbusAddress.Parse(addressText, PlcDataType.String);
            if (address.IsReadOnly || address.IsBitArea || address.HasBitIndex)
                throw new NotSupportedException("Modbus 字符串只能写入完整的保持寄存器。");
            address.ValidateRange(PlcDataType.String, capacity, elementOffset);
            byte[] data = PlcStringEncoding.EncodeRegisterString(value, capacity, _driverOptions.StringEncoding);
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            if ((capacity & 1) != 0)
            {
                byte[] tail = await ReadRegistersAsync(address.Area, address.Address + data.Length / 2 - 1, 1, cancellationToken).ConfigureAwait(false);
                PlcStringCodec.PreserveRegisterTail(data, capacity, tail);
            }
            await WriteRegistersAsync(address.Address, data, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>写入线圈或保持寄存器。字符串请使用 WriteStringAsync 指定容量。 Writes coils or holding registers. For strings, specify the capacity with WriteStringAsync.</summary>
        /// <param name="addressText">当前数据类型对应的 Modbus 地址。 A Modbus address suitable for the specified data type.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">数组元素偏移，从 0 开始，字节数组按字节计。 Zero-based array element offset, measured in bytes for byte arrays.</param>
        public void Write(string addressText, PlcDataType dataType, string valueText, int elementOffset)
        {
            if (dataType == PlcDataType.String) throw new ArgumentException("字符串写入必须提供标签配置的长度，请使用 WriteStringAsync。");
            EnsureConnected();

            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            if (address.IsReadOnly || dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                throw new NotSupportedException("Modbus 离散输入和输入寄存器是只读区域，不能写入。");

            if (address.IsBitArea)
            {
                if (!ModbusDataCodec.IsBitType(dataType))
                    throw new NotSupportedException("线圈只能按 BOOL、Coil 或 Coil[] 类型写入。");
                bool[] values = ModbusDataCodec.EncodeBits(dataType, valueText);
                address.ValidateRange(dataType, values.Length, elementOffset);
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                WriteBits(start.Address, values);
                return;
            }

            if (ModbusDataCodec.IsBitOnlyType(dataType))
                throw new NotSupportedException("Coil/Coil[] 类型只能用于 Modbus 线圈地址。");

            if (address.IsBitArea)
                throw new NotSupportedException("线圈只能按 BOOL、Coil 或 Coil[] 类型写入。");

            if (IsRegisterBitAccess(address, dataType))
            {
                bool[] values = ModbusDataCodec.EncodeBits(dataType, valueText);
                address.ValidateRange(dataType, values.Length, elementOffset);
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                int registerCount = (start.BitIndex + values.Length + 15) / 16;
                byte[] current = ReadRegisters(start.Area, start.Address, registerCount);
                ModbusDataCodec.SetRegisterBits(current, start.BitIndex, values);
                WriteRegisters(start.Address, current);
                return;
            }

            int registerOffset = ModbusDataCodec.GetRegisterOffset(dataType, elementOffset);
            ModbusAddress registerStart = address.OffsetRegisters(registerOffset);
            byte[] data = ModbusDataCodec.EncodeRegisters(dataType, valueText, _driverOptions.ResolveDataFormat(_options.WordOrder));
            int count = PlcDataTypeHelper.IsArray(dataType) ? data.Length / PlcDataTypeHelper.GetElementSize(dataType) : 1;
            address.ValidateRange(dataType, count, elementOffset);
            if (PlcWordBytes.IsByteType(dataType) && PlcWordBytes.NeedsMerge(data.Length, elementOffset))
            {
                int words = PlcWordBytes.WordCount(data.Length, elementOffset);
                byte[] current = ReadRegisters(registerStart.Area, registerStart.Address, words);
                data = PlcWordBytes.Merge(current, data, elementOffset);
            }
            WriteRegisters(registerStart.Address, data);
        }

        #if false
        public async ValueTask WriteAsync(
            string addressText,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            if (dataType == PlcDataType.String) throw new ArgumentException("字符串写入必须提供标签配置的长度，请使用 WriteStringAsync。");
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);

            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            if (address.IsReadOnly || dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                throw new NotSupportedException("Modbus 绂绘暎杈撳叆鍜岃緭鍏ュ瘎瀛樺櫒鏄彧璇诲尯鍩燂紝涓嶈兘鍐欏叆銆?);

            if (address.IsBitArea)
            {
                if (!ModbusDataCodec.IsBitType(dataType))
                    throw new NotSupportedException("绾垮湀鍙兘鎸?BOOL銆丆oil 鎴?Coil[] 绫诲瀷鍐欏叆銆?);
                bool[] values = ModbusDataCodec.EncodeBits(dataType, valueText);
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                await WriteBitsAsync(start.Address, values, cancellationToken).ConfigureAwait(false);
                return;
            }

            if (ModbusDataCodec.IsBitOnlyType(dataType))
                throw new NotSupportedException("Coil/Coil[] 绫诲瀷鍙兘鐢ㄤ簬 Modbus 绾垮湀鍦板潃銆?);

            if (address.IsBitArea)
                throw new NotSupportedException("绾垮湀鍙兘鎸?BOOL銆丆oil 鎴?Coil[] 绫诲瀷鍐欏叆銆?);

            if (IsRegisterBitAccess(address, dataType))
            {
                bool[] values = ModbusDataCodec.EncodeBits(dataType, valueText);
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                int registerCount = (start.BitIndex + values.Length + 15) / 16;
                byte[] current = await ReadRegistersAsync(start.Area, start.Address, registerCount, cancellationToken).ConfigureAwait(false);
                ModbusDataCodec.SetRegisterBits(current, start.BitIndex, values);
                await WriteRegistersAsync(start.Address, current, cancellationToken).ConfigureAwait(false);
                return;
            }

            int registerOffset = PlcDataTypeHelper.IsArray(dataType) ? ModbusDataCodec.GetRegisterOffset(dataType, elementOffset) : 0;
            ModbusAddress registerStart = address.OffsetRegisters(registerOffset);
            byte[] data = ModbusDataCodec.EncodeRegisters(dataType, valueText, _driverOptions.ResolveDataFormat(_options.WordOrder));
            await WriteRegistersAsync(registerStart.Address, data, cancellationToken).ConfigureAwait(false);
        }

        #endif

        /// <summary>写入线圈或保持寄存器。字符串请使用 WriteStringAsync 指定容量。 Writes coils or holding registers. For strings, specify the capacity with WriteStringAsync.</summary>
        /// <param name="addressText">当前数据类型对应的 Modbus 地址。 A Modbus address suitable for the specified data type.</param>
        /// <param name="dataType">写入数据类型。 Type of the value to write.</param>
        /// <param name="valueText">待写入的文本值。 Text representation of the value to write.</param>
        /// <param name="elementOffset">数组元素偏移，从 0 开始，字节数组按字节计。 Zero-based array element offset, measured in bytes for byte arrays.</param>
        /// <param name="cancellationToken">请求取消后续操作。已发送的写入仍可能生效。 Requests cancellation of remaining work. Writes already sent may still take effect.</param>
        /// <returns>写入完成时结束的任务。 A task that completes when the write finishes.</returns>
        public async ValueTask WriteAsync(
            string addressText,
            PlcDataType dataType,
            string valueText,
            int elementOffset,
            CancellationToken cancellationToken)
        {
            if (dataType == PlcDataType.String) throw new ArgumentException("字符串写入必须提供标签配置的长度，请使用 WriteStringAsync。");
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);

            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            if (address.IsReadOnly || dataType == PlcDataType.DiscreteInput || dataType == PlcDataType.DiscreteInputArray)
                throw new NotSupportedException("Modbus discrete inputs and input registers are read-only.");

            if (address.IsBitArea)
            {
                if (!ModbusDataCodec.IsBitType(dataType))
                    throw new NotSupportedException("Modbus coils can only be written as BOOL, Coil, or Coil[] types.");
                bool[] values = ModbusDataCodec.EncodeBits(dataType, valueText);
                address.ValidateRange(dataType, values.Length, elementOffset);
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                await WriteBitsAsync(start.Address, values, cancellationToken).ConfigureAwait(false);
                return;
            }

            if (ModbusDataCodec.IsBitOnlyType(dataType))
                throw new NotSupportedException("Coil and Coil[] types can only be used with Modbus coil addresses.");

            if (address.IsBitArea)
                throw new NotSupportedException("Modbus coils can only be written as BOOL, Coil, or Coil[] types.");

            if (IsRegisterBitAccess(address, dataType))
            {
                bool[] values = ModbusDataCodec.EncodeBits(dataType, valueText);
                address.ValidateRange(dataType, values.Length, elementOffset);
                ModbusAddress start = address.OffsetBits(PlcDataTypeHelper.IsArray(dataType) ? elementOffset : 0);
                int registerCount = (start.BitIndex + values.Length + 15) / 16;
                byte[] current = await ReadRegistersAsync(start.Area, start.Address, registerCount, cancellationToken).ConfigureAwait(false);
                ModbusDataCodec.SetRegisterBits(current, start.BitIndex, values);
                await WriteRegistersAsync(start.Address, current, cancellationToken).ConfigureAwait(false);
                return;
            }

            int registerOffset = ModbusDataCodec.GetRegisterOffset(dataType, elementOffset);
            ModbusAddress registerStart = address.OffsetRegisters(registerOffset);
            byte[] data = ModbusDataCodec.EncodeRegisters(dataType, valueText, _driverOptions.ResolveDataFormat(_options.WordOrder));
            int count = PlcDataTypeHelper.IsArray(dataType) ? data.Length / PlcDataTypeHelper.GetElementSize(dataType) : 1;
            address.ValidateRange(dataType, count, elementOffset);
            if (PlcWordBytes.IsByteType(dataType) && PlcWordBytes.NeedsMerge(data.Length, elementOffset))
            {
                int words = PlcWordBytes.WordCount(data.Length, elementOffset);
                byte[] current = await ReadRegistersAsync(registerStart.Area, registerStart.Address, words, cancellationToken).ConfigureAwait(false);
                data = PlcWordBytes.Merge(current, data, elementOffset);
            }
            await WriteRegistersAsync(registerStart.Address, data, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>关闭当前 Modbus 网络连接并释放通信资源。 Closes the Modbus connection and releases communication resources.</summary>
        public void Dispose()
        {
            Disconnect();
        }

        private bool[] ReadBits(ModbusArea area, int startAddress, int count)
        {
            return GetAdapter().ReadBits(area == ModbusArea.DiscreteInput, startAddress, count);
#if false
            if (area != ModbusArea.Coil && area != ModbusArea.DiscreteInput)
                throw new NotSupportedException("当前地址不是 Modbus 位区域。");

            bool[] result = new bool[count];
            int copied = 0;
            while (copied < count)
            {
                int segmentCount = Math.Min(MaxReadCoils, count - copied);
                byte function = area == ModbusArea.Coil ? (byte)0x01 : (byte)0x02;
                byte[] response = SendRequest(function, BuildAddressCountPdu(function, startAddress + copied, segmentCount));
                if (response.Length < 2)
                    throw new InvalidOperationException("Modbus 位读取响应长度不足。");

                int byteCount = response[1];
                byte[] data = new byte[byteCount];
                Buffer.BlockCopy(response, 2, data, 0, byteCount);
                bool[] segment = ModbusDataCodec.UnpackCoils(data, segmentCount);
                Array.Copy(segment, 0, result, copied, segmentCount);
                copied += segmentCount;
            }
            return result;
#endif
        }

        private async ValueTask<bool[]> ReadBitsAsync(
            ModbusArea area,
            int startAddress,
            int count,
            CancellationToken cancellationToken)
        {
            return await GetAdapter().ReadBitsAsync(
                area == ModbusArea.DiscreteInput,
                startAddress,
                count,
                cancellationToken).ConfigureAwait(false);
#if false
            if (area != ModbusArea.Coil && area != ModbusArea.DiscreteInput)
                throw new NotSupportedException("Current address is not a Modbus bit area.");

            bool[] result = new bool[count];
            int copied = 0;
            while (copied < count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int segmentCount = Math.Min(MaxReadCoils, count - copied);
                byte function = area == ModbusArea.Coil ? (byte)0x01 : (byte)0x02;
                byte[] response = await SendRequestAsync(function, BuildAddressCountPdu(function, startAddress + copied, segmentCount), cancellationToken).ConfigureAwait(false);
                if (response.Length < 2)
                    throw new InvalidOperationException("Modbus bit read response is too short.");

                int byteCount = response[1];
                byte[] data = new byte[byteCount];
                Buffer.BlockCopy(response, 2, data, 0, byteCount);
                bool[] segment = ModbusDataCodec.UnpackCoils(data, segmentCount);
                Array.Copy(segment, 0, result, copied, segmentCount);
                copied += segmentCount;
            }
            return result;
#endif
        }

        private byte[] ReadRegisters(ModbusArea area, int startAddress, int registerCount)
        {
            return GetAdapter().ReadRegisters(area == ModbusArea.InputRegister, startAddress, registerCount);
#if false
            if (area != ModbusArea.HoldingRegister && area != ModbusArea.InputRegister)
                throw new NotSupportedException("当前地址不是 Modbus 寄存器区域。");

            MemoryStream stream = new MemoryStream();
            int copied = 0;
            while (copied < registerCount)
            {
                int segmentCount = Math.Min(MaxReadRegisters, registerCount - copied);
                byte function = area == ModbusArea.HoldingRegister ? (byte)0x03 : (byte)0x04;
                byte[] response = SendRequest(function, BuildAddressCountPdu(function, startAddress + copied, segmentCount));
                if (response.Length < 2)
                    throw new InvalidOperationException("Modbus 寄存器读取响应长度不足。");

                int byteCount = response[1];
                if (byteCount < segmentCount * 2 || response.Length < byteCount + 2)
                    throw new InvalidOperationException("Modbus 寄存器读取响应数据长度不足。");

                stream.Write(response, 2, segmentCount * 2);
                copied += segmentCount;
            }
            return stream.ToArray();
#endif
        }

        private async ValueTask<byte[]> ReadRegistersAsync(
            ModbusArea area,
            int startAddress,
            int registerCount,
            CancellationToken cancellationToken)
        {
            return await GetAdapter().ReadRegistersAsync(
                area == ModbusArea.InputRegister,
                startAddress,
                registerCount,
                cancellationToken).ConfigureAwait(false);
#if false
            if (area != ModbusArea.HoldingRegister && area != ModbusArea.InputRegister)
                throw new NotSupportedException("Current address is not a Modbus register area.");

            MemoryStream stream = new MemoryStream();
            int copied = 0;
            while (copied < registerCount)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int segmentCount = Math.Min(MaxReadRegisters, registerCount - copied);
                byte function = area == ModbusArea.HoldingRegister ? (byte)0x03 : (byte)0x04;
                byte[] response = await SendRequestAsync(function, BuildAddressCountPdu(function, startAddress + copied, segmentCount), cancellationToken).ConfigureAwait(false);
                if (response.Length < 2)
                    throw new InvalidOperationException("Modbus register read response is too short.");

                int byteCount = response[1];
                if (byteCount < segmentCount * 2 || response.Length < byteCount + 2)
                    throw new InvalidOperationException("Modbus register read response data is too short.");

                stream.Write(response, 2, segmentCount * 2);
                copied += segmentCount;
            }
            return stream.ToArray();
#endif
        }

        private void WriteBits(int startAddress, bool[] values)
        {
            GetAdapter().WriteBits(startAddress, values);
            return;
#if false
            int written = 0;
            while (written < values.Length)
            {
                int segmentCount = Math.Min(MaxWriteCoils, values.Length - written);
                bool[] segment = new bool[segmentCount];
                Array.Copy(values, written, segment, 0, segmentCount);

                if (segmentCount == 1)
                {
                    byte[] pdu = new byte[5];
                    pdu[0] = 0x05;
                    WriteUInt16(pdu, 1, startAddress + written);
                    WriteUInt16(pdu, 3, segment[0] ? 0xFF00 : 0x0000);
                    SendRequest(0x05, pdu);
                }
                else
                {
                    byte[] packed = ModbusDataCodec.PackCoils(segment, segmentCount);
                    byte[] pdu = new byte[6 + packed.Length];
                    pdu[0] = 0x0F;
                    WriteUInt16(pdu, 1, startAddress + written);
                    WriteUInt16(pdu, 3, segmentCount);
                    pdu[5] = (byte)packed.Length;
                    Buffer.BlockCopy(packed, 0, pdu, 6, packed.Length);
                    SendRequest(0x0F, pdu);
                }

                written += segmentCount;
            }
#endif
        }

        private async ValueTask WriteBitsAsync(
            int startAddress,
            bool[] values,
            CancellationToken cancellationToken)
        {
            await GetAdapter().WriteBitsAsync(startAddress, values, cancellationToken).ConfigureAwait(false);
            return;
#if false
            int written = 0;
            while (written < values.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int segmentCount = Math.Min(MaxWriteCoils, values.Length - written);
                bool[] segment = new bool[segmentCount];
                Array.Copy(values, written, segment, 0, segmentCount);

                if (segmentCount == 1)
                {
                    byte[] pdu = new byte[5];
                    pdu[0] = 0x05;
                    WriteUInt16(pdu, 1, startAddress + written);
                    WriteUInt16(pdu, 3, segment[0] ? 0xFF00 : 0x0000);
                    await SendRequestAsync(0x05, pdu, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    byte[] packed = ModbusDataCodec.PackCoils(segment, segmentCount);
                    byte[] pdu = new byte[6 + packed.Length];
                    pdu[0] = 0x0F;
                    WriteUInt16(pdu, 1, startAddress + written);
                    WriteUInt16(pdu, 3, segmentCount);
                    pdu[5] = (byte)packed.Length;
                    Buffer.BlockCopy(packed, 0, pdu, 6, packed.Length);
                    await SendRequestAsync(0x0F, pdu, cancellationToken).ConfigureAwait(false);
                }

                written += segmentCount;
            }
#endif
        }

        private void WriteRegisters(int startAddress, byte[] data)
        {
            GetAdapter().WriteRegisters(startAddress, data);
            return;
#if false
            if (data.Length % 2 != 0)
            {
                byte[] padded = new byte[data.Length + 1];
                Buffer.BlockCopy(data, 0, padded, 0, data.Length);
                data = padded;
            }

            int totalRegisters = data.Length / 2;
            int written = 0;
            while (written < totalRegisters)
            {
                int segmentRegisters = Math.Min(MaxWriteRegisters, totalRegisters - written);
                if (segmentRegisters == 1)
                {
                    byte[] pdu = new byte[5];
                    pdu[0] = 0x06;
                    WriteUInt16(pdu, 1, startAddress + written);
                    pdu[3] = data[written * 2];
                    pdu[4] = data[written * 2 + 1];
                    SendRequest(0x06, pdu);
                }
                else
                {
                    byte[] pdu = new byte[6 + segmentRegisters * 2];
                    pdu[0] = 0x10;
                    WriteUInt16(pdu, 1, startAddress + written);
                    WriteUInt16(pdu, 3, segmentRegisters);
                    pdu[5] = (byte)(segmentRegisters * 2);
                    Buffer.BlockCopy(data, written * 2, pdu, 6, segmentRegisters * 2);
                    SendRequest(0x10, pdu);
                }

                written += segmentRegisters;
            }
#endif
        }

        private async ValueTask WriteRegistersAsync(
            int startAddress,
            byte[] data,
            CancellationToken cancellationToken)
        {
            await GetAdapter().WriteRegistersAsync(startAddress, data, cancellationToken).ConfigureAwait(false);
            return;
#if false
            if (data.Length % 2 != 0)
            {
                byte[] padded = new byte[data.Length + 1];
                Buffer.BlockCopy(data, 0, padded, 0, data.Length);
                data = padded;
            }

            int totalRegisters = data.Length / 2;
            int written = 0;
            while (written < totalRegisters)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int segmentRegisters = Math.Min(MaxWriteRegisters, totalRegisters - written);
                if (segmentRegisters == 1)
                {
                    byte[] pdu = new byte[5];
                    pdu[0] = 0x06;
                    WriteUInt16(pdu, 1, startAddress + written);
                    pdu[3] = data[written * 2];
                    pdu[4] = data[written * 2 + 1];
                    await SendRequestAsync(0x06, pdu, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    byte[] pdu = new byte[6 + segmentRegisters * 2];
                    pdu[0] = 0x10;
                    WriteUInt16(pdu, 1, startAddress + written);
                    WriteUInt16(pdu, 3, segmentRegisters);
                    pdu[5] = (byte)(segmentRegisters * 2);
                    Buffer.BlockCopy(data, written * 2, pdu, 6, segmentRegisters * 2);
                    await SendRequestAsync(0x10, pdu, cancellationToken).ConfigureAwait(false);
                }

                written += segmentRegisters;
            }
#endif
        }

        private byte[] SendRequest(byte expectedFunction, byte[] pdu)
        {
            if (pdu == null || pdu.Length == 0)
                throw new ArgumentException("Modbus PDU 不能为空。", "pdu");

            NetworkStream stream = GetConnectedStream();
            ushort transactionId = NextTransactionId();
            byte unitId = GetUnitId();
            byte[] adu = new byte[7 + pdu.Length];
            WriteUInt16(adu, 0, transactionId);
            WriteUInt16(adu, 2, 0);
            WriteUInt16(adu, 4, pdu.Length + 1);
            adu[6] = unitId;
            Buffer.BlockCopy(pdu, 0, adu, 7, pdu.Length);

            stream.Write(adu, 0, adu.Length);

            byte[] header = ReadExact(stream, 7);
            ushort responseTransactionId = ReadUInt16(header, 0);
            ushort protocolId = ReadUInt16(header, 2);
            ushort length = ReadUInt16(header, 4);
            byte responseUnitId = header[6];
            if (responseTransactionId != transactionId)
                throw new InvalidOperationException("Modbus 响应事务 ID 不匹配。");
            if (protocolId != 0)
                throw new InvalidOperationException("Modbus 协议 ID 不正确。");
            if (responseUnitId != unitId)
                throw new InvalidOperationException("Modbus 响应 UnitId 不匹配。");
            if (length == 0)
                throw new InvalidOperationException("Modbus 响应长度为 0。");

            byte[] payload = ReadExact(stream, length - 1);
            if (payload.Length == 0)
                throw new InvalidOperationException("Modbus 响应 PDU 为空。");

            byte function = payload[0];
            if ((function & 0x80) != 0)
            {
                byte exceptionCode = payload.Length > 1 ? payload[1] : (byte)0;
                throw new InvalidOperationException("Modbus异常: 功能码 0x" + function.ToString("X2") + ", 异常码 0x" + exceptionCode.ToString("X2") + " (" + GetExceptionName(exceptionCode) + ")");
            }
            if (function != expectedFunction)
                throw new InvalidOperationException("Modbus 响应功能码不匹配。");

            return payload;
        }

        private async ValueTask<byte[]> SendRequestAsync(
            byte expectedFunction,
            byte[] pdu,
            CancellationToken cancellationToken)
        {
            if (pdu == null || pdu.Length == 0)
                throw new ArgumentException("Modbus PDU cannot be empty.", nameof(pdu));

            NetworkStream stream = await GetConnectedStreamAsync(cancellationToken).ConfigureAwait(false);
            ushort transactionId = NextTransactionId();
            byte unitId = GetUnitId();
            byte[] adu = new byte[7 + pdu.Length];
            WriteUInt16(adu, 0, transactionId);
            WriteUInt16(adu, 2, 0);
            WriteUInt16(adu, 4, pdu.Length + 1);
            adu[6] = unitId;
            Buffer.BlockCopy(pdu, 0, adu, 7, pdu.Length);

            await stream.WriteAsync(adu, 0, adu.Length, cancellationToken).ConfigureAwait(false);

            byte[] header = await ReadExactAsync(stream, 7, cancellationToken).ConfigureAwait(false);
            ushort responseTransactionId = ReadUInt16(header, 0);
            ushort protocolId = ReadUInt16(header, 2);
            ushort length = ReadUInt16(header, 4);
            byte responseUnitId = header[6];
            if (responseTransactionId != transactionId)
                throw new InvalidOperationException("Modbus response transaction id does not match.");
            if (protocolId != 0)
                throw new InvalidOperationException("Modbus protocol id is invalid.");
            if (responseUnitId != unitId)
                throw new InvalidOperationException("Modbus response unit id does not match.");
            if (length == 0)
                throw new InvalidOperationException("Modbus response length is zero.");

            byte[] payload = await ReadExactAsync(stream, length - 1, cancellationToken).ConfigureAwait(false);
            if (payload.Length == 0)
                throw new InvalidOperationException("Modbus response PDU is empty.");

            byte function = payload[0];
            if ((function & 0x80) != 0)
            {
                byte exceptionCode = payload.Length > 1 ? payload[1] : (byte)0;
                throw new InvalidOperationException("Modbus exception: function 0x" + function.ToString("X2") + ", exception 0x" + exceptionCode.ToString("X2") + " (" + GetExceptionName(exceptionCode) + ")");
            }
            if (function != expectedFunction)
                throw new InvalidOperationException("Modbus response function does not match.");

            return payload;
        }

        private static byte[] BuildAddressCountPdu(byte function, int address, int count)
        {
            byte[] pdu = new byte[5];
            pdu[0] = function;
            WriteUInt16(pdu, 1, address);
            WriteUInt16(pdu, 3, count);
            return pdu;
        }

        private byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new IOException("Modbus TCP 连接已断开。");
                offset += read;
            }
            return buffer;
        }

        private static async ValueTask<byte[]> ReadExactAsync(
            NetworkStream stream,
            int count,
            CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = await stream.ReadAsync(buffer, offset, count - offset, cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                    throw new IOException("Modbus TCP connection was closed.");
                offset += read;
            }
            return buffer;
        }

        private void EnsureConnected()
        {
            if (!IsConnected || _adapter == null)
                Connect();
        }

        private async ValueTask EnsureConnectedAsync(CancellationToken cancellationToken)
        {
            if (!IsConnected || _adapter == null)
                await ConnectAsync(cancellationToken).ConfigureAwait(false);
        }

        private NModbusMasterAdapter CreateAdapter(TcpClient client)
        {
            var factory = new ModbusFactory();
            var capture = PlcDiagnosticTrace.Current;
            var stream = new ModbusWriteTrackingStream(new NModbus.IO.TcpClientAdapter(client));
            IModbusMaster master = factory.CreateIpMaster(capture == null ? (NModbus.IO.IStreamResource)stream :
                new ModbusDiagnosticStream(stream, capture));
            return new NModbusMasterAdapter(master, GetUnitId(), _options.TimeoutMilliseconds, _driverOptions, client);
        }

        private IModbusMasterAdapter GetAdapter()
        {
            EnsureConnected();
            return _adapter ?? throw new IOException("Modbus adapter is not connected.");
        }

        private NetworkStream GetConnectedStream()
        {
            EnsureConnected();
            return _stream ?? throw new IOException("Modbus TCP stream is not connected.");
        }

        private async ValueTask<NetworkStream> GetConnectedStreamAsync(CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            return _stream ?? throw new IOException("Modbus TCP stream is not connected.");
        }

        private byte GetUnitId() => _driverOptions.ResolveNetworkUnitId(_options.Rack);

        private ushort NextTransactionId()
        {
            _transactionId++;
            if (_transactionId == 0)
                _transactionId = 1;
            return _transactionId;
        }

        private static bool IsRegisterBitAccess(ModbusAddress address, PlcDataType dataType)
        {
            return (dataType == PlcDataType.Bool && address.HasBitIndex) ||
                   dataType == PlcDataType.BoolArray;
        }

        private static ushort GetTypeCode(ModbusArea area)
        {
            switch (area)
            {
                case ModbusArea.Coil:
                    return 0x0001;
                case ModbusArea.DiscreteInput:
                    return 0x0002;
                case ModbusArea.HoldingRegister:
                    return 0x0003;
                case ModbusArea.InputRegister:
                    return 0x0004;
                default:
                    return 0;
            }
        }

        private static string GetTypeName(ModbusArea area)
        {
            switch (area)
            {
                case ModbusArea.Coil:
                    return "Coil";
                case ModbusArea.DiscreteInput:
                    return "Discrete Input";
                case ModbusArea.HoldingRegister:
                    return "Holding Register";
                case ModbusArea.InputRegister:
                    return "Input Register";
                default:
                    return "Unknown";
            }
        }

        private static string GetExceptionName(byte code)
        {
            switch (code)
            {
                case 0x01:
                    return "Illegal Function";
                case 0x02:
                    return "Illegal Data Address";
                case 0x03:
                    return "Illegal Data Value";
                case 0x04:
                    return "Slave Device Failure";
                case 0x05:
                    return "Acknowledge";
                case 0x06:
                    return "Slave Device Busy";
                case 0x0A:
                    return "Gateway Path Unavailable";
                case 0x0B:
                    return "Gateway Target Device Failed To Respond";
                default:
                    return "Unknown";
            }
        }

        private static ushort ReadUInt16(byte[] data, int offset)
        {
            return (ushort)((data[offset] << 8) | data[offset + 1]);
        }

        private static void WriteUInt16(byte[] data, int offset, int value)
        {
            if (value < 0 || value > 0xFFFF)
                throw new ArgumentOutOfRangeException("value", "Modbus 地址或数量超出 UInt16 范围。");
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)(value & 0xFF);
        }
    }
}
