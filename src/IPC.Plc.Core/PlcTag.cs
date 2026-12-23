using System.Collections;
using System.Globalization;
using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;
using IPC.Runtime.Values;

namespace IPC.Plc.Core;

/// <summary>不可变的单次采样快照。数组只向调用方返回副本。 An immutable sample snapshot. Arrays are exposed only as copies.</summary>
public sealed class PlcSnapshot
{
    private readonly object? _value;
    /// <summary>质量为 Good 或 Uncertain 时的采样值，其他质量返回 null。 The sample value for Good or Uncertain quality, otherwise null.</summary>
    public object? Value => _value is Array values ? values.Clone() : _value;
    /// <summary>本次采样的数据质量。使用数值前请检查此属性。 The quality of this sample. Check it before using the value.</summary>
    public TagQuality Quality { get; }
    /// <summary>运行时记录的本地采样时间。 The local sample time recorded by the runtime.</summary>
    public DateTime Timestamp { get; }
    /// <summary>本次采样的错误说明，无错误时为空字符串。 The error for this sample, or an empty string if none was reported.</summary>
    public string LastError { get; }
    /// <summary>点位是否因读取异常被单独隔离。 Whether the tag has been isolated after read failures.</summary>
    public bool IsIsolated { get; }

    internal PlcSnapshot(Sample sample)
    {
        _value = sample.Value;
        Quality = sample.Quality;
        Timestamp = sample.Timestamp;
        LastError = sample.Error;
        IsIsolated = sample.IsIsolated;
    }

    internal bool DiffersFrom(PlcSnapshot previous) =>
        Quality != previous.Quality || IsIsolated != previous.IsIsolated ||
        !StructuralComparisons.StructuralEqualityComparer.Equals(_value, previous._value);
}

/// <summary>采样或点位变化通知，包含更新前后的快照。 A sample or tag change notification with snapshots from before and after the update.</summary>
public sealed class PlcSampleEventArgs : EventArgs
{
    internal PlcSampleEventArgs(PlcTag tag, PlcSnapshot previous, PlcSnapshot current)
    {
        Tag = tag;
        Previous = previous;
        Current = current;
    }

    /// <summary>产生本次通知的点位。 The tag that produced this notification.</summary>
    public PlcTag Tag { get; }
    /// <summary>点位所属的设备名称。 The name of the device that owns the tag.</summary>
    public string DeviceName => Tag.DeviceName;
    /// <summary>分组名称。设备直属点位的分组名为空字符串。 The group name, or an empty string for tags directly under a device.</summary>
    public string GroupName => Tag.GroupName;
    /// <summary>产生本次通知的点位名称。 The name of the tag that produced this notification.</summary>
    public string TagName => Tag.Name;
    /// <summary>本次更新前的缓存快照。 The cached snapshot just before this update.</summary>
    public PlcSnapshot Previous { get; }
    /// <summary>触发通知时的采样快照。 The sample snapshot that triggered the notification.</summary>
    public PlcSnapshot Current { get; }
    /// <summary>本次采样值，其质量见 <see cref="Quality"/>。 The current sample value. See <see cref="Quality"/> for its quality.</summary>
    public object? Value => Current.Value;
    /// <summary>上一次采样值，尚无可用值时为 null。 The previous sample value, or null if no value was available.</summary>
    public object? OldValue => Previous.Value;
    /// <summary>触发通知的采样质量。 The quality of the sample that triggered this notification.</summary>
    public TagQuality Quality => Current.Quality;
    /// <summary>本次采样的本地时间。 The local time of the current sample.</summary>
    public DateTime Timestamp => Current.Timestamp;
}

/// <summary>作为 WriteAsync 或 WriteManyAsync 的值，指定数组中要写入的连续元素。 Pass this value to WriteAsync or WriteManyAsync to write a contiguous range of array elements.</summary>
public readonly struct PlcArrayRange
{
    /// <summary>从点位首元素算起的偏移，0 表示第一个元素。 Zero-based offset from the first element of the tag.</summary>
    public int ElementOffset { get; }
    /// <summary>要写入的元素数。值为 null 时按所提供的元素数计算。 The number of elements to write, or null to infer it from the supplied values.</summary>
    public int? ElementCount { get; }
    /// <summary>单个元素或一维数组。原始值可用 <see cref="PlcRawValue"/> 包装。 One element or a one-dimensional array. Wrap raw values in <see cref="PlcRawValue"/>.</summary>
    public object Value { get; }

    /// <summary>指定相对于点位起始位置的写入区间。提交写入时校验边界。 Specifies a write range relative to the start of the tag. Bounds are checked when the write is submitted.</summary>
    /// <param name="elementOffset">从点位首元素算起的偏移，0 表示第一个元素。 Zero-based offset from the first element of the tag.</param>
    /// <param name="value">单个元素或一维数组。原始值可用 <see cref="PlcRawValue"/> 包装。 One element or a one-dimensional array. Wrap raw values in <see cref="PlcRawValue"/>.</param>
    /// <param name="elementCount">写入元素数，必须与提供的元素数一致。省略时自动推算。 The number of elements to write. It must match the number supplied and is inferred if omitted.</param>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    public PlcArrayRange(int elementOffset, object value, int? elementCount = null)
    {
        ElementOffset = elementOffset;
        Value = value ?? throw new ArgumentNullException(nameof(value));
        ElementCount = elementCount;
    }
}

/// <summary>包装 PLC 原始数值或数组，写入时跳过工程量反算。可用作 <see cref="PlcArrayRange.Value"/>。 Wraps raw PLC numbers or arrays to bypass inverse scaling on write. Can be used as <see cref="PlcArrayRange.Value"/>.</summary>
public readonly struct PlcRawValue
{
    /// <summary>按 PLC 原始量表示的数值或数值数组。 A number or numeric array in raw PLC units.</summary>
    public object Value { get; }
    /// <summary>将原始值标记为直接写入，仍需满足点位类型及范围限制。 Marks a raw value for direct writing. Tag type and range limits still apply.</summary>
    /// <param name="value">按 PLC 原始量表示的数值或数值数组。 A number or numeric array in raw PLC units.</param>
    /// <exception cref="ArgumentNullException">原始值为 null。 The raw value is null.</exception>
    public PlcRawValue(object value) => Value = value ?? throw new ArgumentNullException(nameof(value));
}

internal readonly record struct FormattedWrite(string Text, int? ElementOffset = null, int? ElementCount = null,
    bool IsRaw = false);

/// <summary>单个点位的配置和实时缓存。运行时的配置变更通过管理器的 ApplyAsync 生效。 Configuration and live cache for a single tag. Call ApplyAsync on the manager to apply configuration changes during polling.</summary>
public sealed class PlcTag
{
    private static readonly PlcSnapshot Empty = new(new Sample());
    private PlcSnapshot _snapshot = Empty;
    private readonly PlcManager _manager;
    internal string Id { get; } = Guid.NewGuid().ToString("N");
    /// <summary>点位所属的设备名称。 The name of the device that owns the tag.</summary>
    public string DeviceName { get; }
    /// <summary>分组名称。设备直属点位的分组名为空字符串。 The group name, or an empty string for tags directly under a device.</summary>
    public string GroupName { get; }
    /// <summary>点位在所属设备或分组内的注册名称。 The tag name registered in its device or group.</summary>
    public string Name { get; }
    /// <summary>点位配置的驱动地址，元素偏移另见 <see cref="Offset"/>。 The configured driver address. See <see cref="Offset"/> for the separate element offset.</summary>
    public string Address { get; }
    /// <summary>配置的元素数量或字符串容量。字符串长度单位取决于驱动。 The configured element count or string capacity. String length units depend on the driver.</summary>
    public int Length { get; }
    /// <summary>相对于点位地址的起始元素偏移，从 0 开始，字节数组以字节计。 Zero-based starting element offset from the tag address, measured in bytes for byte arrays.</summary>
    public int Offset { get; }
    /// <summary>点位配置的 PLC 数据类型。启用缩放时，缓存值类型可能不同。 The configured PLC data type. The cached value may have a different type when scaling is enabled.</summary>
    public PlcDataType DataType { get; }
    /// <summary>点位配置的访问权限，实际读写还受设备和驱动限制。 Configured tag access. Actual operations also depend on device and driver support.</summary>
    public TagAccessMode Access { get; }
    /// <summary>是否启用点位。采集还要求所属设备及分组已启用。 Whether the tag is enabled. Polling also requires the parent device and any group to be enabled.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>原始值与工程值之间的缩放配置。写入原始值可用 <see cref="PlcRawValue"/>。 Scaling between raw and engineering values. Use <see cref="PlcRawValue"/> to write raw values.</summary>
    public ScalingConfig Scaling { get; set; } = ScalingConfig.Default();
    /// <summary>此点位的报警配置，运行中修改后需调用 ApplyAsync。 Alarm settings for this tag. Call ApplyAsync after changes during polling.</summary>
    public TagAlarmConfig Alarm { get; set; } = TagAlarmConfig.Default();
    /// <summary>目标采集周期，单位为毫秒。填 0 时继承分组或设备周期。 The target polling interval in milliseconds. Use 0 to inherit the group or device interval.</summary>
    public int ScanRateMs { get; set; }

    /// <summary>最近的缓存快照。尚未采样时质量为 Unknown。 The latest cached snapshot. Quality is Unknown before the first sample.</summary>
    public PlcSnapshot Snapshot => Volatile.Read(ref _snapshot);
    internal PlcSnapshot Update(PlcSnapshot sample) => Interlocked.Exchange(ref _snapshot, sample);
    internal void Reset() => Update(Empty);

    internal PlcTag(PlcTagCollection parent, string name, string address, PlcDataType type,
        int scanRateMs, int length, int offset, TagAccessMode access)
    {
        if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("点位地址不能为空。", nameof(address));
        if (length < 1) throw new ArgumentOutOfRangeException(nameof(length));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        _manager = parent.Manager;
        Name = name;
        DeviceName = parent.DeviceName;
        GroupName = parent.GroupName;
        Address = address.Trim();
        DataType = type;
        ScanRateMs = scanRateMs;
        Length = length;
        Offset = offset;
        Access = access;
    }

    /// <summary>尝试读取质量为 Good 的缓存值，无需访问设备。 Tries to read a cached value of Good quality without device I/O.</summary>
    /// <typeparam name="T">缩放后的数值或数组使用 double 或 double[]，需保留纳秒精度的时间值使用 string。 Use double or double[] for scaled numbers or arrays, and string to preserve nanosecond precision for time values.</typeparam>
    /// <param name="value">成功时为点位值，失败时为该类型的默认值。 The tag value on success, otherwise the default value of the requested type.</param>
    /// <returns>质量为 Good 且值可按指定类型获取时为 true。 True if quality is Good and the requested type is available.</returns>
    public bool TryGetValue<T>(out T value)
    {
        var sample = Snapshot;
        if (sample.Quality == TagQuality.Good && sample.Value is T typed &&
            (!typeof(T).IsArray || typed.GetType() == typeof(T)))
        {
            value = typed;
            return true;
        }
        if (sample.Quality == TagQuality.Good && sample.Value is string text && PlcTemporal.IsTemporal(DataType))
        {
            try
            {
                object? converted = null;
                if (typeof(T) == typeof(DateTime) && DataType == PlcDataType.DateTime)
                    converted = PlcTemporal.ToOpcDateTime(text);
                if (typeof(T) == typeof(DateTime) && DataType == PlcDataType.Date)
                    converted = PlcTemporal.ParseDate(text);
                if (typeof(T) == typeof(TimeSpan) && DataType is PlcDataType.Time or PlcDataType.LongTime or PlcDataType.TimeOfDay)
                    converted = TimeSpan.FromTicks(PlcTemporal.ToUnits(DataType, text, 100m));
#if NET8_0_OR_GREATER
                if (typeof(T) == typeof(DateOnly) && DataType == PlcDataType.Date)
                    converted = DateOnly.FromDateTime(PlcTemporal.ParseDate(text));
                if (typeof(T) == typeof(TimeOnly) && DataType == PlcDataType.TimeOfDay)
                    converted = new TimeOnly(PlcTemporal.ToUnits(DataType, text, 100m));
#endif
                if (converted is T exact) { value = exact; return true; }
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
            {
                // Nanosecond values that cannot be represented exactly remain available as text.
            }
        }
        value = default!;
        return false;
    }

    /// <summary>读取质量为 Good 的缓存值，无需访问设备。 Reads a cached value of Good quality without device I/O.</summary>
    /// <typeparam name="T">缩放后的数值或数组使用 double 或 double[]，需保留纳秒精度的时间值使用 string。 Use double or double[] for scaled numbers or arrays, and string to preserve nanosecond precision for time values.</typeparam>
    /// <returns>指定类型的点位值。数组以副本返回。 The tag value of the requested type. Arrays are returned as copies.</returns>
    /// <exception cref="InvalidOperationException">点位质量非 Good 或无法以指定类型获取值。 Quality is not Good or the value is unavailable in the requested type.</exception>
    public T GetValue<T>() => TryGetValue<T>(out var value) ? value :
        throw new InvalidOperationException($"点位 {Name} 无可用的 {typeof(T).Name} 值，当前质量为 {Snapshot.Quality}。");

    /// <summary>异步写入当前点位。可读点位写入后会尝试回读。 Writes to this tag asynchronously. For readable tags the runtime attempts read-back.</summary>
    /// <param name="value">要写入的值。可使用 <see cref="PlcRawValue"/> 跳过反向缩放，或使用 <see cref="PlcArrayRange"/> 局部写入数组。 The value to write. Use <see cref="PlcRawValue"/> to bypass inverse scaling or <see cref="PlcArrayRange"/> to write part of an array.</param>
    /// <returns>写入状态和回读结果。状态为 Unknown 时请先核实设备值再重试。 The write outcome and read-back result. For Unknown, verify the device value before retrying.</returns>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    /// <exception cref="InvalidOperationException">采集未运行或点位不在当前生效的配置中。 Polling is inactive or the tag is absent from the active configuration.</exception>
    public Task<WriteResult> WriteAsync(object value) => WriteAsync(value, CancellationToken.None);

    /// <summary>异步写入当前点位。可读点位写入后会尝试回读。 Writes to this tag asynchronously. For readable tags the runtime attempts read-back.</summary>
    /// <param name="value">要写入的值。可使用 <see cref="PlcRawValue"/> 跳过反向缩放，或使用 <see cref="PlcArrayRange"/> 局部写入数组。 The value to write. Use <see cref="PlcRawValue"/> to bypass inverse scaling or <see cref="PlcArrayRange"/> to write part of an array.</param>
    /// <param name="cancellationToken">控制取消的令牌。请求可能已发送时应检查写入结果。 Requests cancellation. Check the outcome if the request may already have been sent.</param>
    /// <returns>写入状态和回读结果。状态为 Unknown 时请先核实设备值再重试。 The write outcome and read-back result. For Unknown, verify the device value before retrying.</returns>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    /// <exception cref="InvalidOperationException">采集未运行或点位不在当前生效的配置中。 Polling is inactive or the tag is absent from the active configuration.</exception>
    public Task<WriteResult> WriteAsync(object value, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromResult(new WriteResult { Outcome = WriteOutcome.Canceled, Error = "写入已取消，未发送。" });
        if (value == null) throw new ArgumentNullException(nameof(value));
        return _manager.WriteAsync(this, FormatWrite(value), cancellationToken);
    }

    /// <summary>写入数组点位的连续子区间，范围必须在点位配置内。 Writes a contiguous range within the configured array tag.</summary>
    /// <param name="elementOffset">从点位首元素算起的偏移，0 表示第一个元素。 Zero-based offset from the first element of the tag.</param>
    /// <param name="value">单个元素或一维数组。原始值可用 <see cref="PlcRawValue"/> 包装。 One element or a one-dimensional array. Wrap raw values in <see cref="PlcRawValue"/>.</param>
    /// <param name="elementCount">写入元素数，必须与提供的元素数一致。省略时自动推算。 The number of elements to write. It must match the number supplied and is inferred if omitted.</param>
    /// <param name="cancellationToken">控制取消的令牌。请求可能已发送时应检查写入结果。 Requests cancellation. Check the outcome if the request may already have been sent.</param>
    /// <returns>写入结果。成功回读时包含完整点位值。 The write result, including the full tag value if read-back succeeded.</returns>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    /// <exception cref="InvalidOperationException">采集未运行或点位不在当前生效的配置中。 Polling is inactive or the tag is absent from the active configuration.</exception>
    public Task<WriteResult> WriteRangeAsync(int elementOffset, object value, int? elementCount = null,
        CancellationToken cancellationToken = default) =>
        WriteAsync(new PlcArrayRange(elementOffset, value, elementCount), cancellationToken);

    internal FormattedWrite FormatWrite(object value)
    {
        int? offset = null, count = null;
        if (value is PlcArrayRange range)
        {
            offset = range.ElementOffset;
            count = range.ElementCount;
            value = range.Value;
        }
        return value is PlcRawValue raw
            ? new FormattedWrite(FormatValue(raw.Value), offset, count, true)
            : new FormattedWrite(FormatValue(value), offset, count);
    }

    private string FormatValue(object value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        if (PlcTemporal.IsTemporal(DataType)) return PlcTemporal.FormatInput(DataType, value);
        if (value is Array { Rank: not 1 }) throw new ArgumentException("仅支持一维数组。", nameof(value));
        return value is Array array
            ? string.Join(",", array.Cast<object>().Select(Format))
            : Format(value);
    }

    private static string Format(object value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

    internal static PlcDataType Resolve(Type type)
    {
        if (type == typeof(string)) return PlcDataType.String;
        if (type == typeof(DateTime)) return PlcDataType.DateTime;
        if (type == typeof(TimeSpan)) return PlcDataType.Time;
#if NET8_0_OR_GREATER
        if (type == typeof(DateOnly)) return PlcDataType.Date;
        if (type == typeof(TimeOnly)) return PlcDataType.TimeOfDay;
#endif
        bool array = type.IsArray && type.GetArrayRank() == 1;
        var element = array ? type.GetElementType()! : type;
        if (element == typeof(bool)) return array ? PlcDataType.BoolArray : PlcDataType.Bool;
        if (element == typeof(byte)) return array ? PlcDataType.ByteArray : PlcDataType.Byte;
        if (element == typeof(sbyte)) return array ? PlcDataType.Int8Array : PlcDataType.Int8;
        if (element == typeof(short)) return array ? PlcDataType.Int16Array : PlcDataType.Int16;
        if (element == typeof(ushort)) return array ? PlcDataType.UInt16Array : PlcDataType.UInt16;
        if (element == typeof(int)) return array ? PlcDataType.Int32Array : PlcDataType.Int32;
        if (element == typeof(uint)) return array ? PlcDataType.UInt32Array : PlcDataType.UInt32;
        if (element == typeof(long)) return array ? PlcDataType.Int64Array : PlcDataType.Int64;
        if (element == typeof(ulong)) return array ? PlcDataType.UInt64Array : PlcDataType.UInt64;
        if (element == typeof(float)) return array ? PlcDataType.FloatArray : PlcDataType.Float;
        if (element == typeof(double)) return array ? PlcDataType.DoubleArray : PlcDataType.Double;
        throw new NotSupportedException("不支持的点位类型 " + type.FullName);
    }
}
