#nullable disable warnings
/*----------------------------------------------------------------
* 项目名称 ：IPC.Plc.Communication.ModbusRtu
* 项目描述 ：
* 类 名 称 ：ModbusRtuClient
* 类 描 述 ：
* 所在的域 ：
* 命名空间 ：IPC.Plc.Communication.ModbusRtu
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
using System.IO.Ports;
using IPC.Plc.Communication.Core;
using IPC.Plc.Communication.ModbusTcp;
using NModbus;
using NModbus.Serial;

namespace IPC.Plc.Communication.ModbusRtu
{
    
    
    
    
    
    
    
    
    
    /// <summary>通过 Modbus RTU 读写设备数据。 Reads and writes device data over Modbus RTU.</summary>
    public class ModbusRtuClient : IHaGuardedWriteClient, IPlcClient, IPlcBatchReadClient, IAsyncPlcBatchWriteClient
    {
        private const int MaxReadCoils = NModbusMasterAdapter.MaxReadBits;
        private const int MaxWriteCoils = NModbusMasterAdapter.MaxWriteBits;
        private const int MaxReadRegisters = NModbusMasterAdapter.MaxReadRegisters;
        private const int MaxWriteRegisters = NModbusMasterAdapter.MaxWriteRegisters;

        private readonly PlcConnectionOptions _options;
        private readonly PlcProtocol _protocol;
        private readonly ModbusDriverOptions _driverOptions;
        private SharedModbusSerialChannelLease _channelLease;
        private NModbusMasterAdapter _adapter;

        /// <summary>使用指定的连接参数初始化 Modbus RTU 客户端。 Initializes the Modbus RTU client with the supplied connection settings.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        public ModbusRtuClient(PlcConnectionOptions options)
            : this(options, PlcProtocol.ModbusRtu)
        {
        }

        /// <summary>为所选 Modbus 串行协议初始化客户端。 Initializes the client for the selected Modbus serial protocol.</summary>
        /// <param name="options">设备连接参数。 Device connection settings.</param>
        /// <param name="protocol">驱动对应的通信协议。 Communication protocol handled by this driver.</param>
        protected ModbusRtuClient(PlcConnectionOptions options, PlcProtocol protocol)
        {
            if (options == null)
                throw new ArgumentNullException("options");
            if (protocol != PlcProtocol.ModbusRtu && protocol != PlcProtocol.ModbusAscii)
                throw new ArgumentOutOfRangeException("protocol");
            _options = options;
            _protocol = protocol;
            _driverOptions = ModbusDriverOptions.Parse(options.DriverOptionsJson);
        }

        /// <summary>获取客户端记录的当前连接状态。 Gets the connection state currently reported by the client.</summary>
        public bool IsConnected
        {
            get { return _channelLease != null && _channelLease.IsOpen && _adapter != null; }
        }

        /// <summary>获取通信使用的协议标识。 Gets the protocol identifier used for communication.</summary>
        public PlcProtocol Protocol
        {
            get { return _protocol; }
        }

        /// <summary>按当前配置开启通信。 Opens communication using the current settings.</summary>
        public void Connect()
        {
            Disconnect();

            try
            {
                byte station = GetSlaveId();
                _channelLease = SharedModbusSerialChannelRegistry.Acquire(_options, _protocol);
                _adapter = _channelLease.CreateAdapter(station, _options.TimeoutMilliseconds);
            }
            catch
            {
                Disconnect();
                throw;
            }
        }

        /// <summary>断开当前连接并释放会话资源。 Closes the current connection and releases session resources.</summary>
        public void Disconnect()
        {
            if (_adapter != null)
            {
                _adapter.Dispose();
                _adapter = null;
            }

            if (_channelLease != null)
            {
                SharedModbusSerialChannelLease channelLease = _channelLease;
                _channelLease = null;
                channelLease.Dispose();
            }
        }

        /// <summary>按指定数据类型和元素范围读取标签。 Reads a tag using the requested type and element range.</summary>
        /// <param name="addressText">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        /// <returns>包含解码值和类型信息的读取结果。 Read result with the decoded value and type information.</returns>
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

        /// <summary>批量读取标签，按请求顺序返回每项的值或错误。 Reads multiple tags and returns a value or error for each request in order.</summary>
        /// <param name="requests">按期望顺序排列的读取请求。 Read requests in the desired order.</param>
        /// <returns>与请求逐项对应的读取结果。 One read result per request in the original order.</returns>
        public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
        {
            EnsureConnected();
            return ModbusBatchReadExecutor.ReadMany(requests, new ModbusBatchReadContext
            {
                ReadBits = ReadBits,
                ReadRegisters = ReadRegisters,
                GetTypeCode = GetTypeCode,
                GetTypeName = GetTypeName,
                MaxReadBits = MaxReadCoils,
                MaxReadRegisters = MaxReadRegisters,
                MaxGapPoints = _driverOptions.MaxBatchGapPoints,
                StringEncoding = _driverOptions.StringEncoding,
                DataFormat = _driverOptions.ResolveDataFormat(_options.WordOrder)
            });
        }

        /// <summary>从指定索引开始计算可按原顺序合并到同一批次的写请求数。 Counts consecutive write requests that can share a batch starting at the given index.</summary>
        /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
        /// <param name="start">本次批次中首个请求的索引，从 0 开始。 Zero-based index of the first request in this batch.</param>
        /// <returns>可作为一批处理的连续请求数量。 Number of consecutive requests that can be processed together.</returns>
        public int GetBatchWriteCount(IReadOnlyList<PlcBatchWriteRequest> requests, int start)
            => ModbusBatchWrite.GetCount(requests, start, _driverOptions, _options.WordOrder);

        /// <summary>异步执行一批写请求，按原顺序报告每项错误。 Executes a batch of writes asynchronously and reports errors in request order.</summary>
        /// <param name="requests">按写入顺序排列的请求列表。 Requests in the intended write order.</param>
        /// <param name="cancellationToken">用于请求取消操作的令牌。 Token used to request cancellation.</param>
        /// <returns>与请求顺序一致的异常列表，成功项为 null。 Exceptions in request order, with null for each successful item.</returns>
        public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(
            IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = ModbusBatchWrite.Prepare(requests, _driverOptions, _options.WordOrder);
            return await batch.SendAsync(GetAdapter(), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>按指定类型解析文本并写入目标地址。 Parses the text as the requested type and writes it to the target address.</summary>
        /// <param name="addressText">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementCount">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string addressText, PlcDataType dataType, string valueText, int elementCount, int elementOffset)
        {
            if (dataType != PlcDataType.String) { Write(addressText, dataType, valueText, elementOffset); return; }
            if (elementOffset != 0) throw new ArgumentException("Modbus 字符串不支持元素偏移，请调整起始地址。", nameof(elementOffset));
            ModbusAddress address = ModbusAddress.Parse(addressText, dataType);
            if (address.IsReadOnly || address.IsBitArea || address.HasBitIndex)
                throw new NotSupportedException("Modbus 字符串只能写入完整的保持寄存器。");
            address.ValidateRange(dataType, elementCount, elementOffset);
            byte[] data = PlcStringEncoding.EncodeRegisterString(valueText, elementCount, _driverOptions.StringEncoding);
            EnsureConnected();
            if ((elementCount & 1) != 0)
                PlcStringCodec.PreserveRegisterTail(data, elementCount, ReadRegisters(address.Area, address.Address + data.Length / 2 - 1, 1));
            WriteRegisters(address.Address, data);
        }

        /// <summary>写入非字符串值。字符串需使用带容量的重载。 Writes a non-string value. Use the overload with a capacity for strings.</summary>
        /// <param name="addressText">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
        /// <param name="dataType">标签的数据类型。 Tag data type.</param>
        /// <param name="valueText">待写入值的文本表示。 Text representation of the value to write.</param>
        /// <param name="elementOffset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
        public void Write(string addressText, PlcDataType dataType, string valueText, int elementOffset)
        {
            if (dataType == PlcDataType.String) throw new ArgumentException("字符串写入必须提供标签配置的长度。");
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

        /// <summary>关闭连接并释放客户端占用的资源。 Closes the connection and releases resources held by the client.</summary>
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
                    throw new InvalidOperationException("Modbus RTU 位读取响应长度不足。");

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
                    throw new InvalidOperationException("Modbus RTU 寄存器读取响应长度不足。");

                int byteCount = response[1];
                if (byteCount < segmentCount * 2 || response.Length < byteCount + 2)
                    throw new InvalidOperationException("Modbus RTU 寄存器读取响应数据长度不足。");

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

#if false
        private byte[] SendRequest(byte expectedFunction, byte[] pdu)
        {
            if (pdu == null || pdu.Length == 0)
                throw new ArgumentException("Modbus RTU PDU 不能为空。", "pdu");

            byte slaveId = GetSlaveId();
            byte[] request = new byte[1 + pdu.Length + 2];
            request[0] = slaveId;
            Buffer.BlockCopy(pdu, 0, request, 1, pdu.Length);
            WriteCrc(request, 0, request.Length - 2);

            _serialPort.DiscardInBuffer();
            _serialPort.Write(request, 0, request.Length);

            byte responseSlave = ReadByte();
            byte function = ReadByte();
            if (responseSlave != slaveId)
                throw new InvalidOperationException("Modbus RTU 响应站号不匹配。");

            byte[] frame;
            if ((function & 0x80) != 0)
            {
                byte exceptionCode = ReadByte();
                byte crcLo = ReadByte();
                byte crcHi = ReadByte();
                frame = new[] { responseSlave, function, exceptionCode, crcLo, crcHi };
                ValidateCrc(frame);
                throw new InvalidOperationException("Modbus异常: 功能码 0x" + function.ToString("X2") + ", 异常码 0x" + exceptionCode.ToString("X2") + " (" + GetExceptionName(exceptionCode) + ")");
            }

            if (function != expectedFunction)
                throw new InvalidOperationException("Modbus RTU 响应功能码不匹配。");

            if (function == 0x01 || function == 0x02 || function == 0x03 || function == 0x04)
            {
                byte byteCount = ReadByte();
                byte[] dataAndCrc = ReadExact(byteCount + 2);
                frame = new byte[3 + dataAndCrc.Length];
                frame[0] = responseSlave;
                frame[1] = function;
                frame[2] = byteCount;
                Buffer.BlockCopy(dataAndCrc, 0, frame, 3, dataAndCrc.Length);
            }
            else
            {
                byte[] rest = ReadExact(6);
                frame = new byte[2 + rest.Length];
                frame[0] = responseSlave;
                frame[1] = function;
                Buffer.BlockCopy(rest, 0, frame, 2, rest.Length);
            }

            ValidateCrc(frame);
            byte[] responsePdu = new byte[frame.Length - 3];
            Buffer.BlockCopy(frame, 1, responsePdu, 0, responsePdu.Length);
            return responsePdu;
        }

        private byte[] ReadExact(int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = _serialPort.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new IOException("Modbus RTU 串口连接已断开。");
                offset += read;
            }
            return buffer;
        }

        private byte ReadByte()
        {
            int value = _serialPort.ReadByte();
            if (value < 0)
                throw new IOException("Modbus RTU 串口连接已断开。");
            return (byte)value;
        }
#endif

        private void EnsureConnected()
        {
            if (!IsConnected)
                Connect();
        }

        private NModbusMasterAdapter GetAdapter()
        {
            EnsureConnected();
            if (_adapter == null)
                throw new IOException("Modbus RTU adapter is not connected.");
            return _adapter;
        }

        private byte GetSlaveId() => ModbusDriverOptions.ValidateSlaveId(_options.Rack);

        private static byte[] BuildAddressCountPdu(byte function, int address, int count)
        {
            byte[] pdu = new byte[5];
            pdu[0] = function;
            WriteUInt16(pdu, 1, address);
            WriteUInt16(pdu, 3, count);
            return pdu;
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

        private static void WriteUInt16(byte[] data, int offset, int value)
        {
            if (value < 0 || value > 0xFFFF)
                throw new ArgumentOutOfRangeException("value", "Modbus 地址或数量超出 UInt16 范围。");
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)(value & 0xFF);
        }

        private static void WriteCrc(byte[] frame, int offset, int count)
        {
            ushort crc = ComputeCrc(frame, offset, count);
            frame[offset + count] = (byte)(crc & 0xFF);
            frame[offset + count + 1] = (byte)(crc >> 8);
        }

        private static void ValidateCrc(byte[] frame)
        {
            if (frame == null || frame.Length < 4)
                throw new InvalidOperationException("Modbus RTU 响应长度不足。");

            ushort expected = ComputeCrc(frame, 0, frame.Length - 2);
            ushort actual = (ushort)(frame[frame.Length - 2] | (frame[frame.Length - 1] << 8));
            if (expected != actual)
                throw new InvalidOperationException("Modbus RTU CRC 校验失败。");
        }

        private static ushort ComputeCrc(byte[] data, int offset, int count)
        {
            ushort crc = 0xFFFF;
            for (int i = 0; i < count; i++)
            {
                crc ^= data[offset + i];
                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 0x0001) != 0)
                        crc = (ushort)((crc >> 1) ^ 0xA001);
                    else
                        crc >>= 1;
                }
            }
            return crc;
        }
    }
}
