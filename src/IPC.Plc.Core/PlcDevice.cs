using IPC.Plc.Communication.Core;
using IPC.Runtime.Configuration;

namespace IPC.Plc.Core;

/// <summary>注册和访问设备或分组的直属点位，操作范围仅限当前集合。 Registers and accesses tags directly under a device or group. Operations are scoped to this collection.</summary>
public abstract class PlcTagCollection
{
    private readonly Dictionary<string, PlcTag> _tags = new(StringComparer.OrdinalIgnoreCase);
    internal PlcManager Manager { get; }
    internal string Id { get; } = Guid.NewGuid().ToString("N");
    /// <summary>当前集合所属的设备名称。 The name of the device that owns this collection.</summary>
    public string DeviceName { get; }
    /// <summary>分组名称。设备直属点位的分组名为空字符串。 The group name, or an empty string for tags directly under a device.</summary>
    public string GroupName { get; }
    /// <summary>目标采集周期，单位为毫秒，范围为 100 至 86400000。设备默认 1000，分组填 0 时继承设备周期。 Target polling interval from 100 to 86400000 ms. The device default is 1000 ms. A group can specify 0 to inherit the device interval.</summary>
    public int ScanRateMs { get; set; }

    internal PlcTagCollection(PlcManager manager, string deviceName, string groupName, int scanRateMs)
    {
        Manager = manager;
        DeviceName = deviceName;
        GroupName = groupName;
        ScanRateMs = scanRateMs;
    }

    /// <summary>按 .NET 类型注册点位，byte 映射为 Byte。 Registers a tag by .NET type. The byte type maps to Byte.</summary>
    /// <typeparam name="T">受支持的标量类型，或布尔、数值的一维数组类型。 A supported scalar type or a one-dimensional Boolean or numeric array type.</typeparam>
    /// <param name="name">点位名称，在当前集合内唯一，忽略大小写。 The tag name, unique within this collection ignoring case.</param>
    /// <param name="address">驱动可识别的点位地址，例如 Modbus 的 HR0。 A tag address accepted by the driver, such as HR0 for Modbus.</param>
    /// <param name="scanRateMs">目标采集周期，单位为毫秒。填 0 时继承分组或设备周期。 The target polling interval in milliseconds. Use 0 to inherit the group or device interval.</param>
    /// <param name="length">标量填 1，数组填元素数，字符串填驱动规定的容量。 Use 1 for a scalar, the element count for an array, or the driver-specific capacity for a string.</param>
    /// <param name="offset">从地址起算的非负元素偏移。字节数组以字节计。 Nonnegative element offset from the address, measured in bytes for byte arrays.</param>
    /// <param name="access">点位读写权限，默认为可读写，仍受驱动限制。 Tag access mode, defaulting to read/write subject to driver restrictions.</param>
    /// <returns>新注册的点位。运行中添加后需调用 ApplyAsync。 The newly registered tag. Call ApplyAsync if added during polling.</returns>
    /// <exception cref="ArgumentException">名称或地址为空，或同级点位名称重复。 The name or address is blank, or a tag with that name already exists at this level.</exception>
    /// <exception cref="ArgumentOutOfRangeException">长度小于 1 或偏移为负。 The length is less than 1 or the offset is negative.</exception>
    /// <exception cref="NotSupportedException">无法将泛型参数映射到 PLC 数据类型。 The type argument has no PLC data type mapping.</exception>
    public PlcTag AddTag<T>(string name, string address, int scanRateMs = 0, int length = 1,
        int offset = 0, TagAccessMode access = TagAccessMode.ReadWrite) =>
        AddTag(name, address, PlcTag.Resolve(typeof(T)), scanRateMs, length, offset, access);

    /// <summary>按指定的 PLC 类型注册点位。 Registers a tag with an explicit PLC data type.</summary>
    /// <param name="name">点位名称，在当前集合内唯一，忽略大小写。 The tag name, unique within this collection ignoring case.</param>
    /// <param name="address">驱动可识别的点位地址，例如 Modbus 的 HR0。 A tag address accepted by the driver, such as HR0 for Modbus.</param>
    /// <param name="dataType">驱动支持的 PLC 数据类型。 The PLC data type supported by the driver.</param>
    /// <param name="scanRateMs">目标采集周期，单位为毫秒。填 0 时继承分组或设备周期。 The target polling interval in milliseconds. Use 0 to inherit the group or device interval.</param>
    /// <param name="length">标量填 1，数组填元素数，字符串填驱动规定的容量。 Use 1 for a scalar, the element count for an array, or the driver-specific capacity for a string.</param>
    /// <param name="offset">从地址起算的非负元素偏移。字节数组以字节计。 Nonnegative element offset from the address, measured in bytes for byte arrays.</param>
    /// <param name="access">点位读写权限，默认为可读写，仍受驱动限制。 Tag access mode, defaulting to read/write subject to driver restrictions.</param>
    /// <returns>新注册的点位。运行中添加后需调用 ApplyAsync。 The newly registered tag. Call ApplyAsync if added during polling.</returns>
    /// <exception cref="ArgumentException">名称或地址为空，或同级点位名称重复。 The name or address is blank, or a tag with that name already exists at this level.</exception>
    /// <exception cref="ArgumentOutOfRangeException">长度小于 1 或偏移为负。 The length is less than 1 or the offset is negative.</exception>
    public PlcTag AddTag(string name, string address, PlcDataType dataType, int scanRateMs = 0,
        int length = 1, int offset = 0, TagAccessMode access = TagAccessMode.ReadWrite)
    {
        var tag = new PlcTag(this, CheckedName(name), address, dataType, scanRateMs, length, offset, access);
        lock (Manager.Gate) _tags.Add(tag.Name, tag);
        return tag;
    }

    /// <summary>按名称获取直属点位。 Gets a directly registered tag by name.</summary>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <exception cref="KeyNotFoundException">当前集合中没有该名称的点位。 This collection contains no tag with that name.</exception>
    public PlcTag this[string name]
    {
        get { lock (Manager.Gate) return _tags[name]; }
    }

    /// <summary>当前直属点位列表的快照，列表内的点位仍会更新。 A snapshot of the direct tag list. The tags themselves continue to update.</summary>
    public IReadOnlyList<PlcTag> Tags
    {
        get { lock (Manager.Gate) return _tags.Values.ToArray(); }
    }

    /// <summary>从当前集合移除点位。运行中需调用 ApplyAsync 使更改生效。 Removes a tag from this collection. Call ApplyAsync during polling to apply the change.</summary>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <returns>找到并移除点位时为 true。 True if the tag was found and removed.</returns>
    public bool RemoveTag(string name)
    {
        lock (Manager.Gate) return _tags.Remove(name);
    }

    /// <summary>读取质量为 Good 的缓存值，无需访问设备。 Reads a cached value of Good quality without device I/O.</summary>
    /// <typeparam name="T">缩放后的数值或数组使用 double 或 double[]，需保留纳秒精度的时间值使用 string。 Use double or double[] for scaled numbers or arrays, and string to preserve nanosecond precision for time values.</typeparam>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <returns>指定类型的点位值。数组以副本返回。 The tag value of the requested type. Arrays are returned as copies.</returns>
    /// <exception cref="KeyNotFoundException">当前集合中没有该名称的点位。 This collection contains no tag with that name.</exception>
    /// <exception cref="InvalidOperationException">点位质量非 Good 或无法以指定类型获取值。 Quality is not Good or the value is unavailable in the requested type.</exception>
    public T GetValue<T>(string name) => this[name].GetValue<T>();
    /// <summary>尝试读取质量为 Good 的缓存值，无需访问设备。 Tries to read a cached value of Good quality without device I/O.</summary>
    /// <typeparam name="T">缩放后的数值或数组使用 double 或 double[]，需保留纳秒精度的时间值使用 string。 Use double or double[] for scaled numbers or arrays, and string to preserve nanosecond precision for time values.</typeparam>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <param name="value">成功时为点位值，失败时为该类型的默认值。 The tag value on success, otherwise the default value of the requested type.</param>
    /// <returns>点位存在、质量为 Good 且值可按指定类型获取时为 true。 True if the tag exists, quality is Good and the requested type is available.</returns>
    public bool TryGetValue<T>(string name, out T value)
    {
        PlcTag? tag;
        lock (Manager.Gate) _tags.TryGetValue(name, out tag);
        if (tag != null) return tag.TryGetValue(out value);
        value = default!;
        return false;
    }
    /// <summary>获取点位的最新缓存快照，包含质量和错误信息，无需访问设备。 Gets the latest cached snapshot, including quality and error details, without device I/O.</summary>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <returns>点位当前的采样快照。 The current sample snapshot for the tag.</returns>
    /// <exception cref="KeyNotFoundException">当前集合中没有该名称的点位。 This collection contains no tag with that name.</exception>
    public PlcSnapshot GetSnapshot(string name) => this[name].Snapshot;
    /// <summary>按点位名称提交异步写入。可读点位写入后会尝试回读。 Submits an asynchronous write by tag name. For readable tags the runtime attempts read-back.</summary>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <param name="value">要写入的值。可使用 <see cref="PlcRawValue"/> 跳过反向缩放，或使用 <see cref="PlcArrayRange"/> 局部写入数组。 The value to write. Use <see cref="PlcRawValue"/> to bypass inverse scaling or <see cref="PlcArrayRange"/> to write part of an array.</param>
    /// <returns>写入状态和回读结果。状态为 Unknown 时请先核实设备值再重试。 The write outcome and read-back result. For Unknown, verify the device value before retrying.</returns>
    /// <exception cref="KeyNotFoundException">当前集合中没有该名称的点位。 This collection contains no tag with that name.</exception>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    /// <exception cref="InvalidOperationException">采集未运行或点位不在当前生效的配置中。 Polling is inactive or the tag is absent from the active configuration.</exception>
    public Task<WriteResult> WriteAsync(string name, object value) => this[name].WriteAsync(value);
    /// <summary>按点位名称提交异步写入。可读点位写入后会尝试回读。 Submits an asynchronous write by tag name. For readable tags the runtime attempts read-back.</summary>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <param name="value">要写入的值。可使用 <see cref="PlcRawValue"/> 跳过反向缩放，或使用 <see cref="PlcArrayRange"/> 局部写入数组。 The value to write. Use <see cref="PlcRawValue"/> to bypass inverse scaling or <see cref="PlcArrayRange"/> to write part of an array.</param>
    /// <param name="cancellationToken">控制取消的令牌。请求可能已发送时应检查写入结果。 Requests cancellation. Check the outcome if the request may already have been sent.</param>
    /// <returns>写入状态和回读结果。状态为 Unknown 时请先核实设备值再重试。 The write outcome and read-back result. For Unknown, verify the device value before retrying.</returns>
    /// <exception cref="KeyNotFoundException">当前集合中没有该名称的点位。 This collection contains no tag with that name.</exception>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    /// <exception cref="InvalidOperationException">采集未运行或点位不在当前生效的配置中。 Polling is inactive or the tag is absent from the active configuration.</exception>
    public Task<WriteResult> WriteAsync(string name, object value, CancellationToken cancellationToken) =>
        this[name].WriteAsync(value, cancellationToken);
    /// <summary>写入数组点位的连续子区间，范围必须在点位配置内。 Writes a contiguous range within the configured array tag.</summary>
    /// <param name="name">当前集合内的点位名称，忽略大小写。 The case-insensitive tag name in this collection.</param>
    /// <param name="elementOffset">从点位首元素算起的偏移，0 表示第一个元素。 Zero-based offset from the first element of the tag.</param>
    /// <param name="value">单个元素或一维数组。原始值可用 <see cref="PlcRawValue"/> 包装。 One element or a one-dimensional array. Wrap raw values in <see cref="PlcRawValue"/>.</param>
    /// <param name="elementCount">写入元素数，必须与提供的元素数一致。省略时自动推算。 The number of elements to write. It must match the number supplied and is inferred if omitted.</param>
    /// <param name="cancellationToken">控制取消的令牌。请求可能已发送时应检查写入结果。 Requests cancellation. Check the outcome if the request may already have been sent.</param>
    /// <returns>写入结果。成功回读时包含完整点位值。 The write result, including the full tag value if read-back succeeded.</returns>
    /// <exception cref="KeyNotFoundException">当前集合中没有该名称的点位。 This collection contains no tag with that name.</exception>
    /// <exception cref="ArgumentNullException">写入值为 null。 The value to write is null.</exception>
    /// <exception cref="InvalidOperationException">采集未运行或点位不在当前生效的配置中。 Polling is inactive or the tag is absent from the active configuration.</exception>
    public Task<WriteResult> WriteRangeAsync(string name, int elementOffset, object value, int? elementCount = null,
        CancellationToken cancellationToken = default) =>
        this[name].WriteRangeAsync(elementOffset, value, elementCount, cancellationToken);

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
                GroupEnabled = this is not PlcGroup group || group.Enabled,
                Scaling = ProjectConfigCloner.CloneScaling(tag.Scaling),
                Alarm = ProjectConfigCloner.CloneAlarm(tag.Alarm),
                GroupId = isGroup ? Id : "", GroupScanRateMs = isGroup ? Period(ScanRateMs, true) : 0
            };
        }
    }
}

/// <summary>同一设备中共享采集周期和启用状态的点位分组。 A group of tags on one device sharing a default polling interval and enable setting.</summary>
public sealed class PlcGroup : PlcTagCollection
{
    /// <summary>是否启用分组。禁用时暂停组内所有点位的采集。 Whether the group is enabled. Disabling it pauses polling for all tags in the group.</summary>
    public bool Enabled { get; set; } = true;

    internal PlcGroup(PlcDevice device, string name, int period)
        : base(device.Manager, device.DeviceName, name, period) { }
}

/// <summary>设备的连接和采集配置，包含直属点位及分组。 Connection and polling settings for a device, including its direct tags and groups.</summary>
public sealed class PlcDevice : PlcTagCollection
{
    private readonly Dictionary<string, PlcGroup> _groups = new(StringComparer.OrdinalIgnoreCase);
    private PlcStatus _status;
    /// <summary>本设备使用的连接参数副本。运行中修改后需调用 ApplyAsync。 The device’s own copy of its connection settings. Call ApplyAsync after changes during polling.</summary>
    public PlcConnectionOptions Connection { get; }
    /// <summary>设备的调度通道，null 表示独立通道。共享通道的设备须使用相同的通道标识、协议、驱动和调度配置。 The scheduling channel, or null for a dedicated channel. Devices sharing a channel must use the same channel ID, protocol, driver and scheduling settings.</summary>
    public ChannelConfig? Channel { get; set; }
    /// <summary>是否启用设备。禁用时暂停设备及其分组的采集。 Whether the device is enabled. Disabling it pauses polling for the device and its groups.</summary>
    public bool Enabled { get; set; } = true;
    /// <summary>通信失败后的初始重试延迟，单位为毫秒，最小为 100，默认为 1000。 The initial retry delay after a communication failure, in milliseconds. Minimum 100, default 1000.</summary>
    public int FailureRetryDelayMs { get; set; } = 1000;
    /// <summary>最大重试延迟，单位为毫秒，默认为 30000，不能小于初始重试延迟。 The maximum retry delay in milliseconds, defaulting to 30000. It must be at least the initial delay.</summary>
    public int MaxFailureRetryDelayMs { get; set; } = 30000;
    /// <summary>设备最新状态的副本，修改副本不会影响采集。 A copy of the latest device status. Editing the copy has no effect on polling.</summary>
    public PlcStatus Status => Volatile.Read(ref _status).Copy();

    internal PlcDevice(PlcManager manager, string name, PlcConnectionOptions connection)
        : base(manager, name, "", 1000)
    {
        _status = new PlcStatus { DeviceName = name, Status = "Stopped" };
        Connection = connection.Copy();
    }

    /// <summary>在设备下注册分组。运行中添加后需调用 ApplyAsync。 Registers a group on this device. Call ApplyAsync if added during polling.</summary>
    /// <param name="name">当前设备内的分组名称，忽略大小写。 The case-insensitive name of the group on this device.</param>
    /// <param name="scanRateMs">分组的目标采集周期，单位为毫秒。填 0 时继承设备周期。 The group polling interval in milliseconds. Use 0 to inherit the device interval.</param>
    /// <returns>供添加点位的新分组。 The new group to which tags can be added.</returns>
    /// <exception cref="ArgumentException">分组名称为空或在该设备内已存在。 The group name is blank or already exists on this device.</exception>
    public PlcGroup AddGroup(string name, int scanRateMs = 0)
    {
        var group = new PlcGroup(this, CheckedName(name), scanRateMs);
        lock (Manager.Gate) _groups.Add(group.GroupName, group);
        return group;
    }

    /// <summary>按名称获取设备下的分组。 Gets a group on this device by name.</summary>
    /// <param name="name">当前设备内的分组名称，忽略大小写。 The case-insensitive name of the group on this device.</param>
    /// <returns>指定名称的分组。 The group with the specified name.</returns>
    /// <exception cref="KeyNotFoundException">该设备下没有此分组。 No such group exists on the device.</exception>
    public PlcGroup GetGroup(string name)
    {
        lock (Manager.Gate) return _groups[name];
    }

    /// <summary>移除分组及其所有点位。运行中需调用 ApplyAsync 使更改生效。 Removes a group and all its tags. Call ApplyAsync during polling to apply the change.</summary>
    /// <param name="name">当前设备内的分组名称，忽略大小写。 The case-insensitive name of the group on this device.</param>
    /// <returns>找到并移除分组时为 true。 True if the group was found and removed.</returns>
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
            Channel = ProjectConfigCloner.CloneChannel(Channel),
            Connection = Connection.Copy(), RetryMs = FailureRetryDelayMs, MaxRetryMs = MaxFailureRetryDelayMs,
            Tags = tags.ToArray()
        };
    }
}
