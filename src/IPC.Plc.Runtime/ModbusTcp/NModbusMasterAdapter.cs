using IPC.Plc.Communication.Core;
using NModbus;

namespace IPC.Plc.Communication.ModbusTcp;

/// <summary>为 TCP、RTU 和 ASCII 驱动统一 Modbus 请求分段及寄存器字节表示。 Provides consistent request segmentation and register byte representation across NModbus TCP, RTU and ASCII transports.</summary>
public sealed class NModbusMasterAdapter : IModbusMasterAdapter
{
    /// <summary>单次 Modbus 请求最多允许读取的位数，上限为 2000。 Maximum number of bits read per Modbus request, limited to 2000.</summary>
    public const int MaxReadBits = 2000;
    /// <summary>单次 Modbus 请求最多允许写入的线圈数，上限为 1968。 Maximum number of coils written per Modbus request, limited to 1968.</summary>
    public const int MaxWriteBits = 1968;
    /// <summary>单次 Modbus 请求最多允许读取的寄存器数，上限为 125。 Maximum number of registers read per Modbus request, limited to 125.</summary>
    public const int MaxReadRegisters = 125;
    /// <summary>单次 Modbus 请求最多允许写入的寄存器数，上限为 123。 Maximum number of registers written per Modbus request, limited to 123.</summary>
    public const int MaxWriteRegisters = 123;

    private readonly IModbusMaster _master;
    private readonly int _timeoutMilliseconds;
    private readonly byte _unitId;
    private readonly ModbusDriverOptions _options;
    private readonly System.Net.Sockets.TcpClient? _tcp;
    private readonly SemaphoreSlim _operationLock;
    private readonly bool _ownsMaster;
    private readonly bool _ownsOperationLock;
    private bool _disposed;

    /// <summary>创建独占主站的适配器。释放适配器时同时释放主站。 Creates an adapter that owns the master and disposes it when the adapter is disposed.</summary>
    /// <param name="master">执行通信的 NModbus 主站。 The NModbus master handling communication.</param>
    /// <param name="unitId">目标单元标识或从站号。 The target unit ID or slave address.</param>
    /// <param name="timeoutMilliseconds">读写超时，单位为毫秒。非正值使用 3000 毫秒。 Read and write timeout in milliseconds. Nonpositive values select 3000 ms.</param>
    public NModbusMasterAdapter(IModbusMaster master, byte unitId, int timeoutMilliseconds)
        : this(master, unitId, timeoutMilliseconds, new ModbusDriverOptions())
    {
    }

    internal NModbusMasterAdapter(IModbusMaster master, byte unitId, int timeoutMilliseconds, ModbusDriverOptions options,
        System.Net.Sockets.TcpClient? tcp = null)
        : this(master, unitId, timeoutMilliseconds, new SemaphoreSlim(1, 1), true, true, options)
    {
        _tcp = tcp;
    }

    private NModbusMasterAdapter(
        IModbusMaster master,
        byte unitId,
        int timeoutMilliseconds,
        SemaphoreSlim operationLock,
        bool ownsMaster,
        bool ownsOperationLock,
        ModbusDriverOptions options)
    {
        _master = master ?? throw new ArgumentNullException(nameof(master));
        _unitId = unitId;
        _options = options;
        _operationLock = operationLock ?? throw new ArgumentNullException(nameof(operationLock));
        _ownsMaster = ownsMaster;
        _ownsOperationLock = ownsOperationLock;

        _timeoutMilliseconds = timeoutMilliseconds > 0 ? timeoutMilliseconds : 3000;
        // A new shared adapter can be created in the middle of another station's request.
        if (ownsMaster) ConfigureTransport();
    }

    private void ConfigureTransport()
    {
        var transport = _master.Transport;
        if (transport.ReadTimeout != _timeoutMilliseconds) transport.ReadTimeout = _timeoutMilliseconds;
        if (transport.WriteTimeout != _timeoutMilliseconds) transport.WriteTimeout = _timeoutMilliseconds;
        transport.Retries = 0;
    }

    /// <summary>创建共享主站的适配器。调用方负责管理主站和操作锁的生命周期。 Creates an adapter for a shared master. The caller manages the lifetimes of the master and operation lock.</summary>
    /// <param name="master">执行通信的 NModbus 主站。 The NModbus master handling communication.</param>
    /// <param name="unitId">目标单元标识或从站号。 The target unit ID or slave address.</param>
    /// <param name="timeoutMilliseconds">读写超时，单位为毫秒。非正值使用 3000 毫秒。 Read and write timeout in milliseconds. Nonpositive values select 3000 ms.</param>
    /// <param name="operationLock">所有使用该主站的适配器共用的操作锁。 Operation lock shared by all adapters using the same master.</param>
    /// <returns>复用现有主站的适配器。 An adapter that uses the existing master.</returns>
    public static NModbusMasterAdapter CreateShared(
        IModbusMaster master,
        byte unitId,
        int timeoutMilliseconds,
        SemaphoreSlim operationLock)
    {
        return new NModbusMasterAdapter(
            master,
            unitId,
            timeoutMilliseconds,
            operationLock,
            false,
            false,
            new ModbusDriverOptions());
    }

    /// <summary>按地址顺序分段读取线圈或离散输入。 Reads coils or discrete inputs in address order, splitting large requests.</summary>
    /// <param name="discreteInputs">为 true 时读取离散输入，为 false 时读取线圈。 True selects discrete inputs and false selects coils.</param>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="count">要读取的位数。 Number of bits to read.</param>
    /// <returns>按地址排列的位值。 Boolean values in address order.</returns>
    public bool[] ReadBits(bool discreteInputs, int startAddress, int count)
    {
        ValidateRange(startAddress, count);
        ThrowIfDisposed();
        _operationLock.Wait();
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            bool[] result = new bool[count];
            int copied = 0;
            while (copied < count)
            {
                ushort segmentCount = ToUInt16(Math.Min(_options.MaxReadBits, count - copied));
                ushort address = ToUInt16(startAddress + copied);
                bool[] segment = discreteInputs
                    ? _master.ReadInputs(_unitId, address, segmentCount)
                    : _master.ReadCoils(_unitId, address, segmentCount);
                Array.Copy(segment, 0, result, copied, segmentCount);
                copied += segmentCount;
            }
            return result;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>分段读取输入寄存器或保持寄存器。 Reads input or holding registers, splitting large requests.</summary>
    /// <param name="inputRegisters">为 true 时读取输入寄存器，为 false 时读取保持寄存器。 True selects input registers and false selects holding registers.</param>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="count">要读取的 16 位寄存器数。 Number of 16-bit registers to read.</param>
    /// <returns>每个寄存器占两个字节，高字节在前。 Two bytes per register, high byte first.</returns>
    public byte[] ReadRegisters(bool inputRegisters, int startAddress, int count)
    {
        ValidateRange(startAddress, count);
        ThrowIfDisposed();
        _operationLock.Wait();
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            ushort[] result = new ushort[count];
            int copied = 0;
            while (copied < count)
            {
                ushort segmentCount = ToUInt16(Math.Min(_options.MaxReadRegisters, count - copied));
                ushort address = ToUInt16(startAddress + copied);
                ushort[] segment = inputRegisters
                    ? _master.ReadInputRegisters(_unitId, address, segmentCount)
                    : _master.ReadHoldingRegisters(_unitId, address, segmentCount);
                Array.Copy(segment, 0, result, copied, segmentCount);
                copied += segmentCount;
            }
            return ToBigEndianBytes(result);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>按地址顺序写入连续线圈，超过单帧限制时分段发送。 Writes consecutive coils in address order, splitting requests at the frame limit.</summary>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="values">按地址排列的线圈值。 Coil values in address order.</param>
    public void WriteBits(int startAddress, bool[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        ValidateRange(startAddress, values.Length);
        ThrowIfDisposed();
        _operationLock.Wait();
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            int written = 0;
            while (written < values.Length)
            {
                int segmentCount = Math.Min(_options.MaxWriteBits, values.Length - written);
                ushort address = ToUInt16(startAddress + written);
                if (segmentCount == 1)
                {
                    PlcHaWrite.BeforeSegment();
                    _master.WriteSingleCoil(_unitId, address, values[written]);
                }
                else
                {
                    bool[] segment = new bool[segmentCount];
                    Array.Copy(values, written, segment, 0, segmentCount);
                    PlcHaWrite.BeforeSegment();
                    _master.WriteMultipleCoils(_unitId, address, segment);
                }
                written += segmentCount;
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>按高字节在前的顺序写入保持寄存器。字节数为奇数时，末寄存器的低字节补零。 Writes holding registers with the high byte first. An odd byte count sets the low byte of the final register to zero.</summary>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="data">按寄存器地址排列的字节。 Bytes in register address order.</param>
    public void WriteRegisters(int startAddress, byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        ushort[] values = FromBigEndianBytes(data);
        ValidateRange(startAddress, values.Length);
        ThrowIfDisposed();
        _operationLock.Wait();
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            WriteRegisterSegments(startAddress, values);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>按地址顺序分段读取线圈或离散输入。 Reads coils or discrete inputs in address order, splitting large requests.</summary>
    /// <param name="discreteInputs">为 true 时读取离散输入，为 false 时读取线圈。 True selects discrete inputs and false selects coils.</param>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="count">要读取的位数。 Number of bits to read.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
    /// <returns>按地址排列的位值。 Boolean values in address order.</returns>
    public async ValueTask<bool[]> ReadBitsAsync(
        bool discreteInputs,
        int startAddress,
        int count,
        CancellationToken cancellationToken)
    {
        ValidateRange(startAddress, count);
        ThrowIfDisposed();
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            // A read-back can be cancelled after the write has already been acknowledged.
            // NModbus cannot cancel a read itself. Never close a shared serial connection.
            using var cancellation = _tcp is null ? default :
                cancellationToken.Register(static client => ((System.Net.Sockets.TcpClient)client!).Close(), _tcp, false);
            bool[] result = new bool[count];
            int copied = 0;
            while (copied < count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ushort segmentCount = ToUInt16(Math.Min(_options.MaxReadBits, count - copied));
                ushort address = ToUInt16(startAddress + copied);
                bool[] segment = discreteInputs
                    ? await _master.ReadInputsAsync(_unitId, address, segmentCount).ConfigureAwait(false)
                    : await _master.ReadCoilsAsync(_unitId, address, segmentCount).ConfigureAwait(false);
                Array.Copy(segment, 0, result, copied, segmentCount);
                copied += segmentCount;
            }
            return result;
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>分段读取输入寄存器或保持寄存器。 Reads input or holding registers, splitting large requests.</summary>
    /// <param name="inputRegisters">为 true 时读取输入寄存器，为 false 时读取保持寄存器。 True selects input registers and false selects holding registers.</param>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="count">要读取的 16 位寄存器数。 Number of 16-bit registers to read.</param>
    /// <param name="cancellationToken">用于请求取消操作的令牌。 Token for requesting cancellation.</param>
    /// <returns>每个寄存器占两个字节，高字节在前。 Two bytes per register, high byte first.</returns>
    public async ValueTask<byte[]> ReadRegistersAsync(
        bool inputRegisters,
        int startAddress,
        int count,
        CancellationToken cancellationToken)
    {
        ValidateRange(startAddress, count);
        ThrowIfDisposed();
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            using var cancellation = _tcp is null ? default :
                cancellationToken.Register(static client => ((System.Net.Sockets.TcpClient)client!).Close(), _tcp, false);
            ushort[] result = new ushort[count];
            int copied = 0;
            while (copied < count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ushort segmentCount = ToUInt16(Math.Min(_options.MaxReadRegisters, count - copied));
                ushort address = ToUInt16(startAddress + copied);
                ushort[] segment = inputRegisters
                    ? await _master.ReadInputRegistersAsync(_unitId, address, segmentCount).ConfigureAwait(false)
                    : await _master.ReadHoldingRegistersAsync(_unitId, address, segmentCount).ConfigureAwait(false);
                Array.Copy(segment, 0, result, copied, segmentCount);
                copied += segmentCount;
            }
            return ToBigEndianBytes(result);
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>按地址顺序写入连续线圈，超过单帧限制时分段发送。 Writes consecutive coils in address order, splitting requests at the frame limit.</summary>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="values">按地址排列的线圈值。 Coil values in address order.</param>
    /// <param name="cancellationToken">请求取消后续操作。已发送的写入仍可能生效。 Requests cancellation of remaining work. Writes already sent may still take effect.</param>
    /// <returns>所有分段写入结束时完成的任务。 A task that completes when all segments have been written.</returns>
    public async ValueTask WriteBitsAsync(
        int startAddress,
        bool[] values,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(values);
        ValidateRange(startAddress, values.Length);
        ThrowIfDisposed();
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            // NModbus has no cancellation overload. Only this TCP socket is exclusively owned.
            using var cancellation = _tcp is null ? default :
                cancellationToken.Register(static client => ((System.Net.Sockets.TcpClient)client!).Close(), _tcp, false);
            int written = 0;
            while (written < values.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int segmentCount = Math.Min(_options.MaxWriteBits, values.Length - written);
                ushort address = ToUInt16(startAddress + written);
                if (segmentCount == 1)
                {
                    await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
                    await _master.WriteSingleCoilAsync(_unitId, address, values[written]).ConfigureAwait(false);
                }
                else
                {
                    bool[] segment = new bool[segmentCount];
                    Array.Copy(values, written, segment, 0, segmentCount);
                    await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
                    await _master.WriteMultipleCoilsAsync(_unitId, address, segment).ConfigureAwait(false);
                }
                written += segmentCount;
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>按高字节在前的顺序写入保持寄存器。字节数为奇数时，末寄存器的低字节补零。 Writes holding registers with the high byte first. An odd byte count sets the low byte of the final register to zero.</summary>
    /// <param name="startAddress">从 0 开始的 Modbus 起始地址。 The zero-based Modbus start address.</param>
    /// <param name="data">按寄存器地址排列的字节。 Bytes in register address order.</param>
    /// <param name="cancellationToken">请求取消后续操作。已发送的写入仍可能生效。 Requests cancellation of remaining work. Writes already sent may still take effect.</param>
    /// <returns>所有分段写入结束时完成的任务。 A task that completes when all segments have been written.</returns>
    public async ValueTask WriteRegistersAsync(
        int startAddress,
        byte[] data,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);
        ushort[] values = FromBigEndianBytes(data);
        ValidateRange(startAddress, values.Length);
        ThrowIfDisposed();
        await _operationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_ownsMaster) ConfigureTransport();
            using var cancellation = _tcp is null ? default :
                cancellationToken.Register(static client => ((System.Net.Sockets.TcpClient)client!).Close(), _tcp, false);
            int written = 0;
            while (written < values.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int segmentCount = Math.Min(_options.MaxWriteRegisters, values.Length - written);
                ushort address = ToUInt16(startAddress + written);
                if (segmentCount == 1 && !_options.UseMultipleRegisterWrite)
                {
                    await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
                    await _master.WriteSingleRegisterAsync(_unitId, address, values[written]).ConfigureAwait(false);
                }
                else
                {
                    ushort[] segment = new ushort[segmentCount];
                    Array.Copy(values, written, segment, 0, segmentCount);
                    await PlcHaWrite.BeforeSegmentAsync().ConfigureAwait(false);
                    await _master.WriteMultipleRegistersAsync(_unitId, address, segment).ConfigureAwait(false);
                }
                written += segmentCount;
            }
        }
        finally
        {
            _operationLock.Release();
        }
    }

    /// <summary>释放适配器独占的资源，保留共享主站和操作锁。 Releases owned resources and leaves the shared master and lock intact.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_ownsMaster)
            _master.Dispose();
        if (_ownsOperationLock)
            _operationLock.Dispose();
    }

    private void WriteRegisterSegments(int startAddress, ushort[] values)
    {
        int written = 0;
        while (written < values.Length)
        {
            int segmentCount = Math.Min(_options.MaxWriteRegisters, values.Length - written);
            ushort address = ToUInt16(startAddress + written);
            if (segmentCount == 1 && !_options.UseMultipleRegisterWrite)
            {
                PlcHaWrite.BeforeSegment();
                _master.WriteSingleRegister(_unitId, address, values[written]);
            }
            else
            {
                ushort[] segment = new ushort[segmentCount];
                Array.Copy(values, written, segment, 0, segmentCount);
                PlcHaWrite.BeforeSegment();
                _master.WriteMultipleRegisters(_unitId, address, segment);
            }
            written += segmentCount;
        }
    }

    private static ushort[] FromBigEndianBytes(byte[] data)
    {
        int byteCount = data.Length % 2 == 0 ? data.Length : data.Length + 1;
        ushort[] registers = new ushort[byteCount / 2];
        for (int i = 0; i < registers.Length; i++)
        {
            int offset = i * 2;
            byte low = offset + 1 < data.Length ? data[offset + 1] : (byte)0;
            registers[i] = (ushort)((data[offset] << 8) | low);
        }
        return registers;
    }

    private static byte[] ToBigEndianBytes(ushort[] registers)
    {
        byte[] data = new byte[registers.Length * 2];
        for (int i = 0; i < registers.Length; i++)
        {
            data[i * 2] = (byte)(registers[i] >> 8);
            data[i * 2 + 1] = (byte)registers[i];
        }
        return data;
    }

    private static void ValidateRange(int address, int count)
    {
        if (address < 0 || count <= 0 || (long)address + count > 65536)
            throw new ArgumentOutOfRangeException(nameof(address), "Modbus request extends outside the 16-bit address space.");
    }

    private static ushort ToUInt16(int value)
    {
        if (value < 0 || value > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), "Modbus address or count is outside the UInt16 range.");
        return (ushort)value;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
