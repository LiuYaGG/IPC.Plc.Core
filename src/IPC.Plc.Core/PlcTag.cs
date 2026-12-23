using System.Collections;
using System.Globalization;
using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;
using IPC.Runtime.Values;

namespace IPC.Plc.Core;

/// <summary>不可变的单次采样。数组只向调用方返回副本。</summary>
public sealed class PlcSnapshot
{
    private readonly object? _value;
    public object? Value => _value is Array values ? values.Clone() : _value;
    public TagQuality Quality { get; }
    public DateTime Timestamp { get; }
    public string LastError { get; }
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

public sealed class PlcSampleEventArgs : EventArgs
{
    internal PlcSampleEventArgs(PlcTag tag, PlcSnapshot previous, PlcSnapshot current)
    {
        Tag = tag;
        Previous = previous;
        Current = current;
    }

    public PlcTag Tag { get; }
    public string DeviceName => Tag.DeviceName;
    public string GroupName => Tag.GroupName;
    public string TagName => Tag.Name;
    public PlcSnapshot Previous { get; }
    public PlcSnapshot Current { get; }
    public object? Value => Current.Value;
    public object? OldValue => Previous.Value;
    public TagQuality Quality => Current.Quality;
    public DateTime Timestamp => Current.Timestamp;
}

/// <summary>单个点位的配置和实时缓存。配置变更通过管理器的 ApplyAsync 生效。</summary>
public sealed class PlcTag
{
    private static readonly PlcSnapshot Empty = new(new Sample());
    private PlcSnapshot _snapshot = Empty;
    private readonly PlcManager _manager;
    internal string Id { get; } = Guid.NewGuid().ToString("N");
    public string DeviceName { get; }
    public string GroupName { get; }
    public string Name { get; }
    public string Address { get; }
    public int Length { get; }
    public int Offset { get; }
    public PlcDataType DataType { get; }
    public TagAccessMode Access { get; }
    public bool Enabled { get; set; } = true;
    public int ScanRateMs { get; set; }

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

    public T GetValue<T>() => TryGetValue<T>(out var value) ? value :
        throw new InvalidOperationException($"点位 {Name} 无可用的 {typeof(T).Name} 值，当前质量为 {Snapshot.Quality}。");

    public Task<WriteResult> WriteAsync(object value) => WriteAsync(value, CancellationToken.None);

    public Task<WriteResult> WriteAsync(object value, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromResult(new WriteResult { Outcome = WriteOutcome.Canceled, Error = "写入已取消，未发送。" });
        if (value == null) throw new ArgumentNullException(nameof(value));
        return _manager.WriteAsync(this, FormatWrite(value), cancellationToken);
    }

    internal string FormatWrite(object value)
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
