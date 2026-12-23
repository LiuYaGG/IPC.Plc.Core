using System.Globalization;
using System.Text;
using IPC.Plc.Communication.Core;
using IPC.Plc.Drivers.Native;
using static IPC.Plc.Communication.Ads.AdsDirectConnection;

namespace IPC.Plc.Communication.Ads;

/// <summary>单个 AMS/TCP 会话，符号和句柄仅在当前连接内有效。 One AMS/TCP session. Symbols and handles never cross the connection boundary.</summary>
internal sealed class AdsDirectSession
{
    private const uint HandleByName = 0xF003, ValueByHandle = 0xF005, ReleaseHandle = 0xF006,
        InfoByName = 0xF009, SumRead = 0xF080, SumWrite = 0xF081;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, Target> _targets = new(StringComparer.OrdinalIgnoreCase);
    private readonly byte[]? _remoteId, _localId;
    private readonly string _host;
    private readonly int _port, _timeout, _limit;
    private readonly ushort _adsPort;
    private readonly Encoding _encoding;
    private AdsDirectConnection? _connection;
    private bool _noMetadata, _noSumRead;
    private sealed record Target(string Path, uint Handle, AdsSymbol? Symbol);
    private sealed record Read(int Index, Target Target, int Length, int Skip);
    private sealed record Write(int Index, Target Target, byte[] Data);

    public AdsDirectSession(PlcConnectionOptions connection, AdsDriverOptions options)
    {
        if (connection.Transport != NetworkTransport.Tcp || string.IsNullOrWhiteSpace(connection.Host))
            throw new ArgumentException("ADS 直连需要 TCP 和 PLC 主机地址。");
        _host = connection.Host.Trim();
        _port = connection.Port > 0 ? connection.Port : 48898;
        _timeout = connection.TimeoutMilliseconds > 0 ? connection.TimeoutMilliseconds : 3000;
        _limit = options.MaxBatchItems;
        _remoteId = ParseNetId(options.AmsNetId);
        _localId = ParseNetId(options.LocalAmsNetId);
        _adsPort = checked((ushort)options.AdsPort);
        _encoding = PlcStringEncoding.Resolve(connection,
            Encoding.GetEncoding(28591, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback));
    }

    public bool IsConnected => _connection?.IsOpen == true;
    private AdsDirectConnection Connection => _connection is { IsOpen: true } current
        ? current : throw new PlcCommunicationException("ADS 目标尚未连接。");

    public async ValueTask ConnectAsync(CancellationToken token)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (IsConnected) return;
            _targets.Clear();
            _noMetadata = _noSumRead = false;
            var connection = await AdsDirectConnection.ConnectAsync(_host, _port, _adsPort, _remoteId, _localId, _timeout, token).ConfigureAwait(false);
            try
            {
                await connection.ProbeAsync(token).ConfigureAwait(false);
                _connection = connection;
            }
            catch { connection.Dispose(); throw; }
        }
        finally { _gate.Release(); }
    }

    public async ValueTask DisconnectAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(500);
        try
        {
            await RetainAsync(Array.Empty<PlcBatchReadRequest>(), deadline.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException || PlcFailureClassifier.IsConnectionFailure(ex)) { }
        finally { Interlocked.Exchange(ref _connection, null)?.Dispose(); }
    }

    public async ValueTask RetainAsync(IEnumerable<PlcBatchReadRequest> configured, CancellationToken token)
    {
        var paths = new HashSet<string>(configured.Select(tag => tag.Address.Trim()), StringComparer.OrdinalIgnoreCase);
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            foreach (var target in _targets.Values.Where(t => !paths.Contains(t.Path)).ToArray())
            {
                _targets.Remove(target.Path);
                if (IsConnected) await ReleaseAsync(target.Handle, token).ConfigureAwait(false);
            }
        }
        finally { _gate.Release(); }
    }

    private async Task ReleaseAsync(uint handle, CancellationToken token)
    {
        var payload = new byte[4];
        PutUInt(payload, 0, handle);
        try { await Connection.WriteAsync(ReleaseHandle, 0, payload, token).ConfigureAwait(false); }
        catch (PlcProtocolException ex) when (ex.FailureScope == PlcReadFailureScope.Tag) { }
    }

    private async Task<Target> ResolveAsync(string address, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var path = AdsAddress.Parse(address);
        if (_targets.TryGetValue(path, out var cached)) return cached;
        var name = Encoding.ASCII.GetBytes(path + "\0");
        byte[] data = await Connection.ReadWriteAsync(HandleByName, 0, 4, name, token).ConfigureAwait(false);
        if (data.Length != 4) throw new PlcCommunicationException("ADS 句柄响应长度无效。");
        uint handle = GetUInt(data, 0);
        AdsSymbol? symbol = null;
        // Resolve metadata only after acquiring the handle so a PLC program change invalidates the old target.
        try
        {
            if (!_noMetadata)
                symbol = AdsSymbol.ReadEntry(await Connection.ReadWriteAsync(InfoByName, 0, 65535, name, token).ConfigureAwait(false));
        }
        catch (PlcProtocolException ex) when (ex.ErrorCode is "ADS-701" or "ADS-702")
        {
            // A limited ADS endpoint can still check reads by handle. It cannot safely authorize writes.
            _noMetadata = true;
        }
        catch
        {
            if (IsConnected)
            {
                using var cleanup = new CancellationTokenSource(500);
                try { await ReleaseAsync(handle, cleanup.Token).ConfigureAwait(false); }
                catch { _connection?.Dispose(); }
            }
            throw;
        }
        return _targets[path] = new Target(path, handle, symbol);
    }

    private void Invalidate(Target target, Exception error)
    {
        if (error is PlcProtocolException { ErrorCode: "ADS-710" or "ADS-711" or "ADS-714" })
            _targets.Remove(target.Path);
    }

    private async Task<Read> PrepareReadAsync(int index, PlcBatchReadRequest request, CancellationToken token)
    {
        var type = request.DataType;
        int offset = request.ElementOffset, count = request.ElementCount;
        if (offset < 0 || count <= 0) throw new ArgumentOutOfRangeException(nameof(request));
        _ = AdsDataCodec.GetManagedType(type);
        bool indexed = type != PlcDataType.String && !PlcDataTypeHelper.IsArray(type);
        string path = indexed ? AdsAddress.WithElementOffset(request.Address, offset) : request.Address;
        if (indexed) offset = 0;
        var target = await ResolveAsync(path, token).ConfigureAwait(false);
        if (type == PlcDataType.String)
        {
            if (offset != 0 || count >= MaxDataSize) throw new ArgumentOutOfRangeException(nameof(request));
            target.Symbol?.ValidateString();
            return new Read(index, target, Math.Min(count + 1, target.Symbol?.Size ?? MaxDataSize), 0);
        }
        if (!PlcDataTypeHelper.IsArray(type) && (count != 1 || offset != 0))
            throw new PlcTagException("ADS 标量请在符号路径填写单个元素的下标。");
        target.Symbol?.ValidateNumeric(type, count, offset);
        int width = PlcDataTypeHelper.GetElementSize(type);
        if ((long)offset + count > MaxDataSize / width) throw new ArgumentOutOfRangeException(nameof(request));
        // Read a prefix by handle instead of retaining raw addresses across online edits.
        return new Read(index, target, (count + offset) * width, offset * width);
    }

    private PlcReadResult Decode(Read item, PlcBatchReadRequest request, byte[] data, int start)
    {
        if (request.DataType != PlcDataType.String)
            return LittleEndianPlcValue.Decode(request.DataType, request.ElementCount, data.AsSpan(start + item.Skip, item.Length - item.Skip));

        int length = item.Length - 1;
        int end = Array.IndexOf(data, (byte)0, start, length);
        if (end >= 0) length = end - start;
        // A configured byte limit can land in the middle of a multi-byte character.
        var chars = new char[_encoding.GetMaxCharCount(length)];
        int written = _encoding.GetDecoder().GetChars(data, start, length, chars, 0,
            flush: end >= 0 || item.Length == item.Target.Symbol?.Size);
        return new PlcReadResult(0, "String", new string(chars, 0, written));
    }

    public async ValueTask<PlcReadResult> ReadAsync(PlcBatchReadRequest request, CancellationToken token)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var item = await PrepareReadAsync(0, request, token).ConfigureAwait(false);
            return await ReadSingleAsync(item, request, token).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private async Task<PlcReadResult> ReadSingleAsync(Read item, PlcBatchReadRequest request, CancellationToken token)
    {
        try
        {
            var data = await Connection.ReadAsync(ValueByHandle, item.Target.Handle, item.Length, token).ConfigureAwait(false);
            if (data.Length != item.Length) throw new PlcCommunicationException("ADS 读取响应长度不正确。");
            return Decode(item, request, data, 0);
        }
        catch (PlcProtocolException ex) { Invalidate(item.Target, ex); throw; }
    }

    public async ValueTask<IList<PlcBatchReadResult>> ReadManyAsync(IList<PlcBatchReadRequest> requests, CancellationToken token)
    {
        var results = new PlcBatchReadResult[requests.Count];
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var group = new List<Read>();
            int length = 0;
            for (int i = 0; i < requests.Count; i++)
            {
                Read item;
                try { item = await PrepareReadAsync(i, requests[i], token).ConfigureAwait(false); }
                catch (Exception ex) when (!PlcFailureClassifier.IsConnectionFailure(ex))
                {
                    results[i] = PlcBatchReadResult.FromFailure(requests[i], ex.Message, PlcReadFailureScope.Tag);
                    continue;
                }
                if (group.Count == _limit || length + item.Length + 4 > MaxDataSize)
                {
                    await FlushAsync().ConfigureAwait(false);
                    group.Clear();
                    length = 0;
                }
                group.Add(item);
                length += item.Length + 4;
            }
            await FlushAsync().ConfigureAwait(false);

            async Task FlushAsync()
            {
                if (group.Count == 0) return;
                byte[]? data = null;
                if (group.Count > 1 && !_noSumRead)
                {
                    byte[] headers = new byte[12 * group.Count];
                    for (int i = 0; i < group.Count; i++) Header(headers, i, group[i].Target, group[i].Length);
                    try
                    {
                        data = await Connection.ReadWriteAsync(SumRead, (uint)group.Count, length, headers, token).ConfigureAwait(false);
                        if (data.Length != length) throw new PlcCommunicationException("ADS Sum Read 响应长度不正确。");
                    }
                    catch (PlcProtocolException ex) when (ex.ErrorCode is "ADS-701" or "ADS-702") { _noSumRead = true; }
                }
                int pos = group.Count * 4;
                for (int i = 0; i < group.Count; i++)
                {
                    var item = group[i];
                    var request = requests[item.Index];
                    try
                    {
                        uint code = data == null ? 0 : GetUInt(data, i * 4);
                        if (code != 0) throw Error(code);
                        var value = data == null ? await ReadSingleAsync(item, request, token).ConfigureAwait(false) : Decode(item, request, data, pos);
                        results[item.Index] = PlcBatchReadResult.FromSuccess(request, value);
                    }
                    catch (Exception ex) when (!PlcFailureClassifier.IsConnectionFailure(ex))
                    {
                        Invalidate(item.Target, ex);
                        results[item.Index] = PlcBatchReadResult.FromFailure(request, ex.Message, PlcReadFailureScope.Tag);
                    }
                    pos += item.Length;
                }
            }
        }
        catch (Exception ex) when (!token.IsCancellationRequested) { PlcBatchReadResult.FailPending(requests, results, ex); }
        finally { _gate.Release(); }
        return results;
    }

    private static void Header(byte[] buffer, int index, Target target, int length)
    {
        PutUInt(buffer, 12 * index, ValueByHandle);
        PutUInt(buffer, 12 * index + 4, target.Handle);
        PutUInt(buffer, 12 * index + 8, (uint)length);
    }

    private static AdsSymbol Writable(Target target)
    {
        var symbol = target.Symbol ?? throw new PlcTagException("设备不支持 ADS 符号类型和容量校验，直连写入已拒绝。");
        symbol.ValidateWritable();
        return symbol;
    }

    public async ValueTask WriteAsync(PlcBatchWriteRequest request, CancellationToken token)
    {
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            int offset = request.ElementOffset;
            string address = PlcDataTypeHelper.IsArray(request.DataType) || request.DataType == PlcDataType.String
                ? request.Address : AdsAddress.WithElementOffset(request.Address, offset);
            if (request.DataType != PlcDataType.String && !PlcDataTypeHelper.IsArray(request.DataType)) offset = 0;
            var target = await ResolveAsync(address, token).ConfigureAwait(false);
            var symbol = Writable(target);
            byte[] payload;
            if (request.DataType == PlcDataType.String)
            {
                int capacity = request.ElementCount;
                symbol.ValidateString();
                string text = request.ValueText ?? string.Empty;
                if (offset != 0 || capacity < 1 || capacity >= symbol.Size || text.IndexOf('\0') >= 0 || _encoding.GetByteCount(text) > capacity)
                    throw new PlcTagException("ADS 字符串超出配置长度或 PLC 符号容量，或包含无效偏移或空字符。");
                payload = new byte[capacity + 1];
                _encoding.GetBytes(text, 0, text.Length, payload, 0);
            }
            else
            {
                object value = AdsDataCodec.ParseWriteValue(request.DataType, request.ValueText);
                int count = value is Array array ? array.Length : 1;
                int lower = symbol.ValidateNumeric(request.DataType, count, offset);
                payload = AdsDataCodec.EncodeWriteValue(value);
                if (offset != 0)
                {
                    await WriteElementsAsync(address.Trim(), request.DataType, checked(lower + offset), count, payload, token).ConfigureAwait(false);
                    return;
                }
            }
            await WriteSingleAsync(target, payload, token).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    // Resolve each destination within its bounded frame. Writing a whole prefix could clobber live PLC data.
    private async Task WriteElementsAsync(string address, PlcDataType type, int first, int count, byte[] payload, CancellationToken token)
    {
        int width = payload.Length / count;
        int confirmed = 0;
        try
        {
            for (int start = 0; start < count; start += _limit)
            {
                int length = Math.Min(_limit, count - start);
                var items = new List<Write>(length);
                for (int i = 0; i < length; i++)
                {
                    string path = address + "[" + checked(first + start + i).ToString(CultureInfo.InvariantCulture) + "]";
                    var target = await ResolveAsync(path, token).ConfigureAwait(false);
                    Writable(target).ValidateElement(type);
                    items.Add(new Write(i, target, payload.AsSpan((start + i) * width, width).ToArray()));
                }
                var errors = new Exception?[length];
                await SendWritesAsync(items, errors, token).ConfigureAwait(false);
                confirmed += errors.Count(error => error == null);
                foreach (var error in errors) if (error != null) throw error;
            }
        }
        catch (Exception ex) when (confirmed > 0)
        {
            throw new PlcProtocolException(PlcFailureClassifier.Classify(ex, PlcReadFailureScope.Tag),
                $"ADS 数组已确认写入 {confirmed}/{count} 个元素，请核对现场值，勿重复提交。" + ex.Message, "WRITE_UNKNOWN", ex);
        }
    }

    public async ValueTask<IReadOnlyList<Exception?>> WriteManyAsync(IReadOnlyList<PlcBatchWriteRequest> requests, CancellationToken token)
    {
        if (requests.Count < 2 || AdsBatchWriteExecutor.Plan(requests, 0, _limit) != requests.Count)
            throw new ArgumentException("ADS 批写需要同一帧内的有效标量。", nameof(requests));
        var items = new List<Write>();
        var errors = new Exception?[requests.Count];
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            for (int i = 0; i < requests.Count; i++)
            {
                var request = requests[i];
                try
                {
                    var target = await ResolveAsync(AdsAddress.WithElementOffset(request.Address, request.ElementOffset), token).ConfigureAwait(false);
                    Writable(target).ValidateNumeric(request.DataType, 1, 0);
                    items.Add(new Write(i, target, AdsDataCodec.EncodeWriteValue(AdsDataCodec.ParseWriteValue(request.DataType, request.ValueText))));
                }
                catch (Exception ex) when (!PlcFailureClassifier.IsConnectionFailure(ex)) { errors[i] = ex; }
            }
            await SendWritesAsync(items, errors, token).ConfigureAwait(false);
            return errors;
        }
        finally { _gate.Release(); }
    }

    private async Task WriteSingleAsync(Target target, byte[] payload, CancellationToken token)
    {
        try { await Connection.WriteAsync(ValueByHandle, target.Handle, payload, token).ConfigureAwait(false); }
        catch (PlcProtocolException ex) { Invalidate(target, ex); throw; }
    }

    private async Task SendWritesAsync(List<Write> items, Exception?[] errors, CancellationToken token)
    {
        if (items.Count == 0) return;
        if (items.Count == 1)
        {
            var item = items[0];
            try { await WriteSingleAsync(item.Target, item.Data, token).ConfigureAwait(false); }
            catch (Exception ex) when (!PlcFailureClassifier.IsConnectionFailure(ex)) { errors[item.Index] = ex; }
            return;
        }
        int pos = items.Count * 12;
        var payload = new byte[pos + items.Sum(item => item.Data.Length)];
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            Header(payload, i, item.Target, item.Data.Length);
            item.Data.CopyTo(payload, pos);
            pos += item.Data.Length;
        }
        var statuses = await Connection.ReadWriteAsync(SumWrite, (uint)items.Count, items.Count * 4, payload, token).ConfigureAwait(false);
        if (statuses.Length != items.Count * 4)
            throw new PlcProtocolException(PlcReadFailureScope.Transport, "ADS 批写未收到完整确认。", "WRITE_UNKNOWN");
        for (int i = 0; i < items.Count; i++)
        {
            uint code = GetUInt(statuses, 4 * i);
            if (code == 0) continue;
            var error = Error(code);
            Invalidate(items[i].Target, error);
            errors[items[i].Index] = error;
        }
    }
}
