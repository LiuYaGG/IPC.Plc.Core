using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using IPC.Plc.Drivers.Native.Factory;
using IPC.Plc.Communication.Core;

namespace IPC.Plc.Drivers.Native.Focas;

/// <summary>FANUC CNC FOCAS2 Ethernet (SDK) 协议驱动，提供客户端工厂和标签校验。 Driver for FANUC CNC FOCAS2 Ethernet (SDK) with client creation and tag validation.</summary>
public sealed class FocasDriver() : FactoryTelemetryDriver("native.fanuc-focas2", "FANUC CNC FOCAS2 Ethernet (SDK)", 8193)
{
    internal static readonly string[] Status = ["Mode", "Run", "Motion", "Mstb", "Emergency", "Alarm", "Edit"];
    internal static readonly string[] Coordinates = ["Absolute", "Machine", "Relative", "Distance"];
    /// <summary>按连接配置创建客户端，使用前需建立连接。 Creates a client from the connection settings. Connect it before use.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <returns>使用指定配置的新客户端。 A new client configured with the supplied settings.</returns>
    public override IPlcClient CreateClient(PlcConnectionOptions options) => new FocasClient(this, options);
    /// <summary>返回驱动支持的操作、首选采集方式和并发限制。 Returns supported operations, preferred acquisition mode and concurrency constraints.</summary>
    /// <returns>描述驱动读写及采集能力的对象。 Description of the driver's read, write and acquisition capabilities.</returns>
    public override PlcClientCapabilities GetCapabilities()
    {
        var caps = base.GetCapabilities();
        caps.AsyncKind = PlcClientAsyncKind.DedicatedThread;
        caps.SupportsNativeAsync = false;
        return caps;
    }
    /// <summary>按标签类型返回可用的地址示例。 Returns available sample addresses keyed by tag type.</summary>
    /// <returns>已提供示例的数据类型到地址的映射。 Address map for data types with available examples.</returns>
    public override IReadOnlyDictionary<PlcDataType, string> GetTagAddressExamples() => new Dictionary<PlcDataType, string>
    {
        [PlcDataType.Int16] = "Run", [PlcDataType.Int32] = "Program", [PlcDataType.Double] = "Absolute/1",
        [PlcDataType.UInt32] = "AlarmMask", [PlcDataType.UInt8] = "PMC/R/200", [PlcDataType.Bool] = "PMC/R/200.3"
    };
    internal readonly record struct Field(int Group, int Index, int Parameter, PlcDataType Type);
    internal static Field? Parse(string? address)
    {
        var text = address?.Trim() ?? "";
        int i = Array.FindIndex(Status, name => name.Equals(text, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) return new(0, i, 0, PlcDataType.Int16);
        var split = text.ToUpperInvariant().Split('/');
        if (split.Length == 1)
            return split[0] switch
            {
                "FEED" => new(1,0,0,PlcDataType.Double), "SPINDLE" => new(1,1,0,PlcDataType.Double),
                "PROGRAM" => new(2,0,0,PlcDataType.Int32), "MAINPROGRAM" => new(2,1,0,PlcDataType.Int32),
                "SEQUENCE" => new(3,0,0,PlcDataType.Int32), "ALARMMASK" => new(6,0,0,PlcDataType.UInt32), _ => null
            };
        if (split.Length == 3 && split[0] == "PMC" && split[1].Length == 1)
        {
            int area = "GFYXARTKCD".IndexOf(split[1][0]);
            string[] parts = split[2].Split('.');
            if (area < 0 || parts.Length > 2 || !ushort.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out ushort index)) return null;
            if (parts.Length == 1) return new(16 + area, 0, index, PlcDataType.UInt8);
            if (byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out byte bit) && bit <= 7)
                return new(16 + area, bit, index, PlcDataType.Bool);
            return null;
        }
        if (split.Length != 2 || !int.TryParse(split[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n)) return null;
        if (split[0] == "MACRO" && n is >= 1 and <= 32767) return new(5,0,n,PlcDataType.Double);
        i = Array.FindIndex(Coordinates, name => name.Equals(split[0], StringComparison.OrdinalIgnoreCase));
        return i >= 0 && n is >= 1 and <= 64 ? new(4, i, n, PlcDataType.Double) : null;
    }
    /// <summary>按协议规则检查标签地址、数据类型和元素范围。 Checks the tag address, data type and element range against protocol rules.</summary>
    /// <param name="options">设备连接参数。 Device connection settings.</param>
    /// <param name="address">标签地址，采用目标协议的地址格式。 Tag address in the target protocol's format.</param>
    /// <param name="type">标签的数据类型。 Tag data type.</param>
    /// <param name="count">元素数量，字符串使用配置的容量。 Element count, or configured capacity for a string.</param>
    /// <param name="offset">相对起始地址的元素偏移，从 0 开始。 Zero-based element offset from the starting address.</param>
    /// <returns>通过时返回校验后的地址信息，失败时给出原因。 Validated address information on success, or the reason for rejection.</returns>
    public override PlcTagValidationResult ValidateTag(PlcConnectionOptions options, string address, PlcDataType type, int count, int offset) =>
        Parse(address) is { } f && type == f.Type && count == 1 && offset == 0 ? PlcTagValidationResult.Valid(address.Trim()) :
        PlcTagValidationResult.Invalid(address, "请按 FOCAS2 字段选标量类型，轴号从 1 开始。");
}

internal sealed class FocasClient(FocasDriver driver, PlcConnectionOptions options) : IPlcClient, IPlcBatchReadClient, IPlcClientCapabilityProvider
{
    // FOCAS handles belong to the OS thread that allocated them.
    private readonly object sync = new();
    private BlockingCollection<Action>? jobs;
    private Thread? thread;
    private ushort handle;
    private volatile bool connected;
    private bool disposed;
    public bool IsConnected => connected;
    public PlcProtocol Protocol => PlcProtocol.Plugin;
    public PlcClientCapabilities GetCapabilities() => driver.GetCapabilities();
    public void Connect()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (connected) return;
            if (thread == null)
            {
                var queue = jobs = new();
                thread = new Thread(() => { foreach (var work in queue.GetConsumingEnumerable()) work(); })
                    { IsBackground = true, Name = "IPC FOCAS2" };
                thread.Start();
            }
            Invoke(() =>
            {
                try
                {
                    int code = FocasNative.Open(options.Host, checked((ushort)options.Port),
                        Math.Clamp((options.TimeoutMilliseconds + 999) / 1000, 1, 60), out handle);
                    if (code != 0) throw new PlcProtocolException(PlcReadFailureScope.Session, $"FOCAS2 连接失败 ({code})。");
                    connected = true;
                }
                catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
                {
                    throw new IOException("未能加载 IPC FOCAS 适配库或厂商 FOCAS2 运行库，请核对安装位置、SDK 版本和进程位数。", e);
                }
                return true;
            });
        }
    }
    private T Invoke<T>(Func<T> operation)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        jobs!.Add(() => { try { tcs.SetResult(operation()); } catch (Exception ex) { tcs.SetException(ex); } });
        return tcs.Task.GetAwaiter().GetResult();
    }
    public void Disconnect()
    {
        lock (sync)
        {
            if (jobs == null) return;
            try
            {
                if (connected) Invoke(() => FocasNative.Close(handle));
            }
            finally
            {
                connected = false;
                jobs.CompleteAdding();
                thread!.Join();
                jobs.Dispose();
                jobs = null;
                thread = null;
            }
        }
    }
    public void Dispose() { lock (sync) { disposed = true; Disconnect(); } }
    public PlcReadResult Read(string address, PlcDataType type, int count, int offset)
    {
        var item = ReadMany([new(address,type,count,offset)])[0];
        return item.Result ?? throw new PlcProtocolException(item.FailureScope, item.ErrorMessage);
    }
    public IList<PlcBatchReadResult> ReadMany(IList<PlcBatchReadRequest> requests)
    {
        lock (sync)
        {
            if (!connected) throw new IOException("FOCAS2 会话未连接。");
            return Invoke(() => ReadOnOwnerThread(requests));
        }
    }
    private IList<PlcBatchReadResult> ReadOnOwnerThread(IList<PlcBatchReadRequest> requests)
    {
        Dictionary<(int, int), (double[] Output, int Code)> groups = [];
        var results = new List<PlcBatchReadResult>(requests.Count);
        foreach (var r in requests)
        {
            if (!connected) { results.Add(PlcBatchReadResult.FromDeferred(r, "FOCAS2 会话已中断。")); continue; }
            if (FocasDriver.Parse(r.Address) is not { } f || f.Type != r.DataType || r.ElementCount != 1 || r.ElementOffset != 0)
            { results.Add(PlcBatchReadResult.FromFailure(r, "FOCAS2 字段或数据类型无效。", PlcReadFailureScope.Tag)); continue; }
            if (!groups.TryGetValue((f.Group, f.Parameter), out var block))
            {
                var values = new double[8];
                block = (values, FocasNative.Read(handle, f.Group, f.Parameter, values));
                groups.Add((f.Group, f.Parameter), block);
            }
            if (block.Code != 0)
            {
                bool lost = block.Code is -16 or -8 or -15 or -17;
                if (lost) { FocasNative.Close(handle); connected = false; }
                results.Add(PlcBatchReadResult.FromFailure(r, $"FOCAS2 {r.Address} 返回 {block.Code}。", lost ? PlcReadFailureScope.Session : PlcReadFailureScope.Tag));
                continue;
            }
            double number = block.Output[f.Group >= 16 ? 0 : f.Index];
            object value = f.Type switch
            {
                PlcDataType.Int16 => checked((short)number), PlcDataType.Int32 => checked((int)number),
                PlcDataType.UInt32 => checked((uint)number), PlcDataType.UInt8 => checked((byte)number),
                PlcDataType.Bool => (checked((byte)number) & (1 << f.Index)) != 0, _ => number
            };
            results.Add(PlcBatchReadResult.FromSuccess(r, new(0, f.Type.ToString(), value)));
        }
        return results;
    }
    public void Write(string address, PlcDataType type, string value, int offset) => throw new PlcTagException("FOCAS2 机床采集只读。");
}

internal static class FocasNative
{
    private const string Library = "ipc_focas";
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories | DllImportSearchPath.AssemblyDirectory)]
    [DllImport(Library, EntryPoint = "ipc_focas_open", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string host, ushort port, int timeout, out ushort handle);
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories | DllImportSearchPath.AssemblyDirectory)]
    [DllImport(Library, EntryPoint = "ipc_focas_close", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Close(ushort handle);
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories | DllImportSearchPath.AssemblyDirectory)]
    [DllImport(Library, EntryPoint = "ipc_focas_read", CallingConvention = CallingConvention.Cdecl)]
    internal static extern int Read(ushort handle, int group, int parameter, [Out, MarshalAs(UnmanagedType.LPArray, SizeConst = 8)] double[] destination);
}
