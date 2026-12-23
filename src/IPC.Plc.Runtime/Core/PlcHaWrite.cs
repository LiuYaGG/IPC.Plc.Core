using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace IPC.Plc.Communication.Core;

/// <summary>在高可用环境下检查写入权限并记录每次发送结果。 Checks write authorization and records each transmission outcome in a high-availability deployment.</summary>
public interface IPlcWriteAttemptAuthorizer
{
    /// <summary>当前是否运行于集群模式。 Indicates whether the host runs in cluster mode.</summary>
    bool IsCluster { get; }
    /// <summary>每次写入是否需要授权检查。 Indicates whether each write requires authorization.</summary>
    bool RequiresWriteAuthorization => IsCluster;
    /// <summary>当前节点是否获准执行业务操作。 Indicates whether this node may process application requests.</summary>
    bool CanRunBusiness { get; }
    /// <summary>当前节点的授权任期，用于拒绝过期写入。 Current authorization epoch used to reject stale writes.</summary>
    long Epoch { get; }
    /// <summary>跟踪指定任期内已准入的写入，完成后释放返回的跟踪对象。 Tracks a write admitted in the given epoch. Dispose the returned handle when finished.</summary>
    /// <param name="admittedEpoch">该写入获得准入时的任期。 Epoch in which the write was admitted.</param>
    /// <returns>用于结束本次跟踪的句柄，未启用跟踪时可为空。 Handle to end tracking, or null when no tracking is needed.</returns>
    IDisposable? TrackWrite(long admittedEpoch);
    /// <summary>检查驱动是否已获准执行受保护的写入。 Checks whether the driver is approved for guarded writes.</summary>
    /// <param name="driver">需要审核的驱动客户端。 Driver client to check.</param>
    bool IsWriteDriverApproved(IPlcClient driver);
    /// <summary>以尝试标识记录一次写入的执行结果。 Records the outcome of a write by attempt identifier.</summary>
    /// <param name="attemptId">此次分段发送的唯一标识。 Unique identifier for this segment attempt.</param>
    /// <param name="result">要记录的尝试结果。 Attempt outcome to record.</param>
    void RecordOutcome(string attemptId, string result);
    /// <summary>在发送写入分段前核验任期、命令及本次尝试。 Verifies the epoch, command and attempt before a write segment is sent.</summary>
    /// <param name="epoch">当前授权任期。 Current authorization epoch.</param>
    /// <param name="commandId">逻辑写入命令的标识。 Identifier of the logical write command.</param>
    /// <param name="attemptId">此次分段发送的唯一标识。 Unique identifier for this segment attempt.</param>
    /// <param name="attempt">本次分段操作的摘要及审计信息。 Digest and audit information for this segment.</param>
    /// <param name="cancellationToken">用于请求取消本次操作的令牌。 Token for requesting cancellation of this operation.</param>
    ValueTask AuthorizeAsync(long epoch, string commandId, string attemptId, PlcWriteAttempt attempt, CancellationToken cancellationToken);
}

/// <summary>一次逻辑写入的分段确认情况与最终状态。 Segment acknowledgements and final status for one logical write.</summary>
/// <param name="CommandId">各分段共用的逻辑写入标识。 Logical write identifier shared by all segments.</param>
/// <param name="LastAttemptId">最近一次尝试的标识，尚无尝试时为空。 Identifier of the last attempt, or null before the first attempt.</param>
/// <param name="ConfirmedSegments">已获得确认的分段数量。 Number of acknowledged segments.</param>
/// <param name="Outcome">写入状态，可为 Confirmed、Unknown、Partial 或 NotDispatched。 Write status of Confirmed, Unknown, Partial or NotDispatched.</param>
public sealed record PlcWriteExecution(string CommandId, string? LastAttemptId, int ConfirmedSegments, string Outcome);
/// <summary>对单个写入分段执行授权时使用的摘要及审计信息。 Digests and audit information used to authorize one write segment.</summary>
/// <param name="Digest">标识写入内容和分段序号的摘要。 Digest identifying the write payload and segment number.</param>
/// <param name="TargetDigest">目标协议、主机、端口和地址的摘要。 Digest of the target protocol, host, port and address.</param>
/// <param name="Target">用于审计的写入目标名称。 Target label used for auditing.</param>
/// <param name="Address">用于审计的标签地址。 Tag address used for auditing.</param>
/// <param name="SourceType">发起写入的来源类型。 Type of source that initiated the write.</param>
/// <param name="SegmentIndex">从 1 开始的分段序号。 One-based segment number.</param>
public sealed record PlcWriteAttempt(string Digest, string TargetDigest, string Target, string Address, string SourceType, int SegmentIndex);

/// <summary>标识在传输边界逐次检查可独立生效写入的驱动。 Identifies drivers that check every independently effective write at the transport boundary.</summary>
public interface IHaGuardedWriteClient { }
/// <summary>在高可用模式下检查连接是否可以建立。 Checks connection admission in high-availability mode.</summary>
public interface IHaConnectionAdmission
{
    /// <summary>在连接前检查驱动模式是否符合高可用要求，不符合时抛出异常。 Checks the driver mode before connecting and throws if it does not meet high-availability requirements.</summary>
    void CheckHaConnection();
}


/// <summary>驱动未获授权或任期已失效时拒绝写入。 Signals a denied write when the driver is unauthorized or its epoch is stale.</summary>
/// <param name="code">拒绝写入的原因代码。 Reason code for the denied write.</param>
public sealed class PlcWriteDeniedException(string code) : InvalidOperationException(code)
{
    /// <summary>调用方可识别的拒绝原因代码。 Machine-readable reason for denying the write.</summary>
    public string Code { get; } = code;
}

/// <summary>在异步调用间传递写命令标识和预期任期。 Carries the write command identifier and expected epoch across asynchronous calls.</summary>
/// <param name="CommandId">各分段共用的逻辑写入标识。 Logical write identifier shared by all segments.</param>
/// <param name="ExpectedEpoch">调用方要求的授权任期，为空时不指定。 Authorization epoch required by the caller, or null if unspecified.</param>
public sealed record PlcWriteRequestContext(string CommandId, long? ExpectedEpoch)
{
    private static readonly AsyncLocal<PlcWriteRequestContext?> Current = new();
    /// <summary>捕获当前写入上下文，缺少命令标识时生成新标识。 Captures the current write context and generates a command identifier when missing.</summary>
    public static PlcWriteRequestContext Capture() => Current.Value is { CommandId.Length: > 0 } request
        ? request : new(Guid.NewGuid().ToString("N"), Current.Value?.ExpectedEpoch);
    /// <summary>为子写入继承预期任期，同时允许每个子命令使用独立标识。 Inherits the expected epoch while allowing each child write its own command identifier.</summary>
    /// <param name="epoch">当前授权任期。 Current authorization epoch.</param>
    /// <returns>释放后恢复父命令上下文的句柄。 Handle that restores the parent command context on disposal.</returns>
    public static IDisposable BindChildWrites(long epoch)
    {
        var old = Current.Value;
        Current.Value = new("", old?.ExpectedEpoch ?? epoch);
        return new Restore(() => Current.Value = old);
    }
    /// <summary>临时设置当前异步调用中的写入上下文，释放后恢复原值。 Installs a temporary write context for this asynchronous flow and restores the previous one on disposal.</summary>
    /// <param name="commandId">命令标识，留空时自动生成。 Command identifier, generated when omitted.</param>
    /// <param name="expectedEpoch">本次命令的可选预期任期。 Optional expected epoch for this command.</param>
    public static IDisposable Push(string? commandId, long? expectedEpoch)
    {
        var old = Current.Value;
        Current.Value = new(string.IsNullOrWhiteSpace(commandId) ? Guid.NewGuid().ToString("N") : commandId, expectedEpoch);
        return new Restore(() => Current.Value = old);
    }
    internal sealed class Restore(Action restore) : IDisposable { public void Dispose() => restore(); }
}

/// <summary>跟踪一次逻辑写入，驱动按顺序为每个分段分配独立的尝试标识。 Tracks one logical write as the driver assigns each segment an ordered attempt identifier.</summary>
public sealed class PlcHaWrite
{
    private static readonly AsyncLocal<PlcHaWrite?> Active = new();
    private readonly IPlcWriteAttemptAuthorizer _authority;
    private readonly long _epoch;
    private readonly string _commandId;
    private readonly string _targetDigest, _payloadDigest, _address, _source, _target;
    private readonly CancellationToken _token;
    private readonly Action? _beforeSend;
    private int _segment;
    private string? _unconfirmed, _lastAttempt;
    private int _confirmed;
    /// <summary>根据未确认分段、已确认数量及调用结果计算当前写入状态。 Computes the write status from pending acknowledgements, confirmed segments and call success.</summary>
    /// <param name="success">上层调用是否成功。 Whether the enclosing call succeeded.</param>
    public PlcWriteExecution Result(bool success) => new(_commandId, _lastAttempt, _confirmed,
        _unconfirmed != null ? "Unknown" : success ? "Confirmed" : _confirmed > 0 ? "Partial" : "NotDispatched");
    /// <summary>记录当前分段的确认并递增计数，未等待确认时无操作。 Records the pending segment as confirmed and increments the count. Does nothing if none is pending.</summary>
    public void Confirm()
    {
        if (_unconfirmed is { } attempt)
        {
            _authority.RecordOutcome(attempt, "Confirmed");
            _confirmed++;
            _unconfirmed = null;
        }
    }

    /// <summary>检查驱动和预期任期，并为本次逻辑写入准备授权与审计信息。 Checks the driver and expected epoch and prepares authorization and audit data for this write.</summary>
    /// <param name="authority">负责分段授权与结果记录的服务。 Service authorizing segments and recording outcomes.</param>
    /// <param name="epoch">当前授权任期。 Current authorization epoch.</param>
    /// <param name="request">逻辑命令标识和可选预期任期。 Logical command identifier and optional expected epoch.</param>
    /// <param name="client">执行通信的 PLC 客户端。 PLC client that handles communication.</param>
    /// <param name="connection">写入目标的连接配置。 Connection settings of the write target.</param>
    /// <param name="address">标签地址或符号名。 Tag address or symbol name.</param>
    /// <param name="type">标签数据类型。 Tag data type.</param>
    /// <param name="count">本次写入的元素数或字符串容量。 Element count or string capacity for this write.</param>
    /// <param name="offset">写入起始元素的零基偏移。 Zero-based offset of the first element to write.</param>
    /// <param name="value">本次写入值的文本表示。 Text representation of the value to write.</param>
    /// <param name="token">用于取消发送前授权的令牌。 Cancellation token for pre-send authorization.</param>
    /// <param name="beforeSend">获得授权后、发送前调用的可选操作。 Optional action after authorization and before transmission.</param>
    /// <param name="source">审计使用的写入来源，默认为 Runtime。 Source label for auditing, defaulting to Runtime.</param>
    /// <param name="target">审计使用的目标名称，默认使用协议名。 Target label for auditing, defaulting to the protocol name.</param>
    /// <exception cref="PlcWriteDeniedException">驱动未获批准或预期任期与当前任期不符。 The driver is not approved or the expected epoch differs from the current epoch.</exception>
    public PlcHaWrite(IPlcWriteAttemptAuthorizer authority, long epoch, PlcWriteRequestContext request, IPlcClient client,
        PlcConnectionOptions connection, string address, PlcDataType type, int count, int offset, string value,
        CancellationToken token, Action? beforeSend = null, string source = "Runtime", string? target = null)
    {
        if (client is not IHaGuardedWriteClient || !authority.IsWriteDriverApproved(client))
            throw new PlcWriteDeniedException("HA_DRIVER_WRITE_UNVERIFIED");
        if (request.ExpectedEpoch.HasValue && request.ExpectedEpoch != epoch) throw new PlcWriteDeniedException("HA_STALE_EPOCH");
        _authority = authority;
        _epoch = epoch;
        _commandId = request.CommandId;
        _target = AuditLabel(target ?? connection.Protocol.ToString());
        _address = AuditLabel(address);
        _source = source;
        _targetDigest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { connection.Protocol, connection.Host, connection.Port, address })));
        _payloadDigest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { connection, address, type, count, offset, value })));
        _token = token;
        _beforeSend = beforeSend;
    }

    private static string AuditLabel(string value) =>
        value.Length > 256 || value.Any(char.IsControl) || value.Contains("://", StringComparison.Ordinal) ||
        value.IndexOfAny(['?', '@']) >= 0 ? "[redacted]" : value;

    /// <summary>在当前异步调用中启用此写入作用域，释放后恢复上一个作用域。 Activates this write scope in the current asynchronous flow until the returned handle is disposed.</summary>
    /// <returns>释放后恢复上一个写入上下文的句柄。 Handle that restores the previous write context on disposal.</returns>
    public IDisposable Enter()
    {
        var old = Active.Value;
        Active.Value = this;
        return new PlcWriteRequestContext.Restore(() => Active.Value = old);
    }

    /// <summary>开始新的写入分段，存在活动授权作用域时在发送前异步核验权限。 Begins a write segment and checks authorization asynchronously before sending when a scope is active.</summary>
    public static ValueTask BeforeSegmentAsync()
    {
        PlcWriteDelivery.BeginSegment();
        return Active.Value is { } frame ? frame.AuthorizeSegmentAsync() : ValueTask.CompletedTask;
    }
    [ThreadStatic] private static CancellationToken _synchronousWriteToken;

    // The bounded I/O executor owns long-lived threads. Carry only the current
    // write's scopes, not the device actor or another caller's execution context.
    internal static Action BindSynchronousWrite(Action operation, CancellationToken token)
    {
        var authority = Active.Value;
        var delivery = PlcWriteDelivery.Capture();
        var trace = PlcDiagnosticTrace.Current;
        return () =>
        {
            var previousAuthority = Active.Value;
            var previousToken = _synchronousWriteToken;
            using var observed = PlcWriteDelivery.Push(delivery);
            using var diagnostic = trace == null ? null : PlcDiagnosticTrace.Begin(trace);
            try
            {
                Active.Value = authority;
                _synchronousWriteToken = token;
                token.ThrowIfCancellationRequested();
                operation();
            }
            finally
            {
                _synchronousWriteToken = previousToken;
                Active.Value = previousAuthority;
            }
        };
    }

    /// <summary>同步执行发送前的分段授权，并在检查前后响应取消请求。 Performs synchronous pre-send authorization and checks for cancellation before and after it.</summary>
    public static void BeforeSegment()
    {
        _synchronousWriteToken.ThrowIfCancellationRequested();
        BeforeSegmentAsync().AsTask().GetAwaiter().GetResult();
        _synchronousWriteToken.ThrowIfCancellationRequested();
    }

    private async ValueTask AuthorizeSegmentAsync()
    {
        Confirm(); // Reaching another segment implies that the previous call returned to the driver.
        _token.ThrowIfCancellationRequested();
        if (!_authority.CanRunBusiness || _authority.Epoch != _epoch) throw new PlcWriteDeniedException("HA_NOT_ACTIVE");
        var segment = Interlocked.Increment(ref _segment);
        string attemptId = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { _commandId, segment })));
        _lastAttempt = attemptId;
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_payloadDigest + "/" + segment.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        await _authority.AuthorizeAsync(_epoch, _commandId, attemptId, new PlcWriteAttempt(digest, _targetDigest, _target, _address, _source, segment), _token).ConfigureAwait(false);
        try
        {
            _token.ThrowIfCancellationRequested();
            _beforeSend?.Invoke();
            if (!_authority.CanRunBusiness || _authority.Epoch != _epoch) throw new PlcWriteDeniedException("HA_NOT_ACTIVE");
            _unconfirmed = attemptId;
        }
        catch
        {
            _authority.RecordOutcome(attemptId, "NotDispatched");
            throw;
        }
    }
}

// One logical call, shared with the driver's continuations and the synchronous I/O
// worker. A queue admission or a preceding read-modify-write read is not a write.
internal sealed class PlcWriteDelivery
{
    private static readonly AsyncLocal<PlcWriteDelivery?> Current = new();
    private volatile bool armed;
    internal volatile bool Sent;
    internal Action? BeforeSend { get; init; }
    internal static PlcWriteDelivery? Capture() => Current.Value;
    internal IDisposable Enter() => Push(this);
    internal static IDisposable Push(PlcWriteDelivery? delivery)
    {
        var old = Current.Value;
        Current.Value = delivery;
        return new PlcWriteRequestContext.Restore(() => Current.Value = old);
    }

    internal static void BeginSegment()
    {
        if (Current.Value is not { } state) return;
        state.Sent = false;
        state.armed = false;
        state.BeforeSend?.Invoke();
        state.armed = true;
    }

    internal static void Transmitted()
    {
        if (Current.Value is { armed: true } state) state.Sent = true;
    }

    internal bool MissingReply(Exception error)
    {
        if (error is PlcProtocolException protocol) return protocol.ErrorCode == "WRITE_NO_REPLY";
        if (!Sent) return false;
        for (Exception? cause = error; cause != null; cause = cause.InnerException)
        {
            if (cause is TimeoutException or OperationCanceledException or EndOfStreamException) return true;
            if (cause is System.Net.Sockets.SocketException socket &&
                socket.SocketErrorCode is System.Net.Sockets.SocketError.TimedOut or
                    System.Net.Sockets.SocketError.ConnectionReset or System.Net.Sockets.SocketError.ConnectionAborted)
                return true;
        }
        return false;
    }
}
