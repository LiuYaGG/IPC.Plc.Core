using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;

namespace IPC.Plc.Core;

/// <summary>设备直属点位与分组点位共用的注册和读写接口。</summary>
public abstract class PlcTagCollection
{
    private readonly Dictionary<string, PlcTag> _tags = new(StringComparer.OrdinalIgnoreCase);
    internal PlcManager Manager { get; }
    internal string Id { get; } = Guid.NewGuid().ToString("N");
    public string DeviceName { get; }
    public string GroupName { get; }
    public int ScanRateMs { get; set; }

    internal PlcTagCollection(PlcManager manager, string deviceName, string groupName, int scanRateMs)
    {
        Manager = manager;
        DeviceName = deviceName;
        GroupName = groupName;
        ScanRateMs = scanRateMs;
    }

    public PlcTag AddTag<T>(string name, string address, int scanRateMs = 0, int length = 1,
        int offset = 0, TagAccessMode access = TagAccessMode.ReadWrite) =>
        AddTag(name, address, PlcTag.Resolve(typeof(T)), scanRateMs, length, offset, access);

    public PlcTag AddTag(string name, string address, PlcDataType dataType, int scanRateMs = 0,
        int length = 1, int offset = 0, TagAccessMode access = TagAccessMode.ReadWrite)
    {
        var tag = new PlcTag(this, CheckedName(name), address, dataType, scanRateMs, length, offset, access);
        lock (Manager.Gate) _tags.Add(tag.Name, tag);
        return tag;
    }

    public PlcTag this[string name]
    {
        get { lock (Manager.Gate) return _tags[name]; }
    }

    public IReadOnlyList<PlcTag> Tags
    {
        get { lock (Manager.Gate) return _tags.Values.ToArray(); }
    }

    public bool RemoveTag(string name)
    {
        lock (Manager.Gate) return _tags.Remove(name);
    }

    public T GetValue<T>(string name) => this[name].GetValue<T>();
    public bool TryGetValue<T>(string name, out T value)
    {
        PlcTag? tag;
        lock (Manager.Gate) _tags.TryGetValue(name, out tag);
        if (tag != null) return tag.TryGetValue(out value);
        value = default!;
        return false;
    }
    public PlcSnapshot GetSnapshot(string name) => this[name].Snapshot;
    public Task<WriteResult> WriteAsync(string name, object value) => this[name].WriteAsync(value);
    public Task<WriteResult> WriteAsync(string name, object value, CancellationToken cancellationToken) =>
        this[name].WriteAsync(value, cancellationToken);

    internal static string CheckedName(string name) => string.IsNullOrWhiteSpace(name)
        ? throw new ArgumentException("名称不能为空。", nameof(name)) : name.Trim();

    private protected static int Period(int milliseconds, bool inherit)
    {
        if (inherit && milliseconds == 0) return 0;
        if (milliseconds < 100 || milliseconds > 86400000)
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "采集周期应在 100 至 86400000 毫秒之间。分组和点位可用 0 表示继承。");
        return milliseconds;
    }

    internal IEnumerable<TagDefinition> ExportTags(Dictionary<string, PlcTag> lookup, CancellationToken cancellationToken)
    {
        bool isGroup = this is PlcGroup;
        foreach (var tag in _tags.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lookup.Add(tag.Id, tag);
            yield return new TagDefinition
            {
                Id = tag.Id, Name = tag.Name, Address = tag.Address, DataType = tag.DataType,
                Count = tag.Length, Offset = tag.Offset, Enabled = tag.Enabled, Access = tag.Access,
                ScanRateMs = Period(tag.ScanRateMs, true), GroupName = GroupName,
                GroupId = isGroup ? Id : "", GroupScanRateMs = isGroup ? Period(ScanRateMs, true) : 0
            };
        }
    }
}

public sealed class PlcGroup : PlcTagCollection
{
    internal PlcGroup(PlcDevice device, string name, int period)
        : base(device.Manager, device.DeviceName, name, period) { }
}

public sealed class PlcDevice : PlcTagCollection
{
    private readonly Dictionary<string, PlcGroup> _groups = new(StringComparer.OrdinalIgnoreCase);
    private PlcStatus _status;
    public PlcConnectionOptions Connection { get; }
    public bool Enabled { get; set; } = true;
    public int FailureRetryDelayMs { get; set; } = 1000;
    public int MaxFailureRetryDelayMs { get; set; } = 30000;
    public PlcStatus Status => Volatile.Read(ref _status).Copy();

    internal PlcDevice(PlcManager manager, string name, PlcConnectionOptions connection)
        : base(manager, name, "", 1000)
    {
        _status = new PlcStatus { DeviceName = name, Status = "Stopped" };
        Connection = connection.Copy();
    }

    public PlcGroup AddGroup(string name, int scanRateMs = 0)
    {
        var group = new PlcGroup(this, CheckedName(name), scanRateMs);
        lock (Manager.Gate) _groups.Add(group.GroupName, group);
        return group;
    }

    public PlcGroup GetGroup(string name)
    {
        lock (Manager.Gate) return _groups[name];
    }

    public bool RemoveGroup(string name)
    {
        lock (Manager.Gate) return _groups.Remove(name);
    }

    internal PlcStatus Update(PlcStatus status) => Interlocked.Exchange(ref _status, status);

    internal DeviceDefinition Export(Dictionary<string, PlcTag> lookup, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailureRetryDelayMs < 100 || MaxFailureRetryDelayMs < FailureRetryDelayMs)
            throw new ArgumentException($"设备 {DeviceName} 的重试时间无效。");
        if (Connection.TimeoutMilliseconds <= 0)
            throw new ArgumentException($"设备 {DeviceName} 的通信超时须大于零。");
        var tags = ExportTags(lookup, cancellationToken).Concat(_groups.Values.SelectMany(g => g.ExportTags(lookup, cancellationToken)));
        return new DeviceDefinition
        {
            Id = Id, Name = DeviceName, Enabled = Enabled, ScanRateMs = Period(ScanRateMs, false),
            Connection = Connection.Copy(), RetryMs = FailureRetryDelayMs, MaxRetryMs = MaxFailureRetryDelayMs,
            Tags = tags.ToArray()
        };
    }
}
