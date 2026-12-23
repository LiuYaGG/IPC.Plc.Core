using IPC.Plc.Communication.Core;
using IPC.Runtime.Api;
using IPC.Runtime.Configuration;
using IPC.Runtime.Values;

namespace IPC.Runtime.Engine;

public sealed partial class RuntimeEngine
{
    private sealed record PreparedWrite(WriteTagRequest Request, DeviceRuntimeState State,
        DeviceConfig Device, GroupConfig? Group, TagConfig Tag, PlcBatchWriteRequest Wire);

    private WriteTagResponse? PrepareWrite(WriteTagRequest request, out PreparedWrite? prepared)
    {
        prepared = null;
        DeviceConfig? device;
        GroupConfig? group;
        TagConfig? tag;
        DeviceRuntimeState? writeDeviceState;
        lock (_syncRoot)
        {
            if (!TryFindWritableTag(request, out device, out group, out tag) || device == null || tag == null)
                return CreateWriteErrorResponse(request, "Tag was not found.");
            string? targetError = GetWriteTargetError(device, group, tag);
            if (targetError != null)
                return CreateWriteErrorResponse(request, targetError);
            writeDeviceState = GetDeviceState(device);
            if (writeDeviceState == null)
                return CreateWriteErrorResponse(request, "Device runtime state was not found.");
        }

        PlcDataType requestDataType;
        if (!TryParseDataType(request.DataType, out requestDataType))
            return CreateWriteErrorResponse(request, "DataType is required and must be a valid PlcDataType name.");

        if (requestDataType != tag.DataType)
        {
            return CreateWriteErrorResponse(
                request,
                "DataType does not match tag configuration. Requested: " + requestDataType + ", Configured: " + tag.DataType + ".");
        }

        string valueText;
        try
        {
            if (PlcTemporal.IsTemporal(tag.DataType))
            {
                if (tag.ElementCount != 1) return CreateWriteErrorResponse(request, "日期和时间类型仅支持单个元素。");
                PlcTemporal.EnsureSupported(device.Protocol, tag.DataType, device.Connection);
            }
            valueText = NormalizeWriteInput(tag.DataType, BuildWriteValueText(request, tag));
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException or ArgumentException or OverflowException or InvalidOperationException)
        {
            return CreateWriteErrorResponse(request, ex.Message);
        }
        string validationError;
        if (!TryValidateWriteValue(tag.DataType, valueText, tag.ElementCount, out validationError))
            return CreateWriteErrorResponse(request, validationError);

        // Only the wire request uses the slice. The tag remains intact for authorization,
        // configuration-change checks and full read-back into the acquisition cache.
        int count = tag.ElementCount;
        int offset = Math.Max(0, tag.ElementOffset);
        if (request.ElementOffset.HasValue || request.ElementCount.HasValue)
        {
            if (!PlcDataTypeHelper.IsArray(tag.DataType))
                return CreateWriteErrorResponse(request, "仅数组标签支持指定写入范围。");

            int relative = request.ElementOffset ?? 0;
            int supplied = SplitWriteValues(valueText).Length;
            count = request.ElementCount ?? supplied;
            if (count <= 0 || count != supplied)
                return CreateWriteErrorResponse(request, "写入的数组元素数量必须与指定的 ElementCount 一致且大于零。");
            if (relative < 0 || tag.ElementOffset < 0 || (long)relative + count > tag.ElementCount ||
                (long)offset + relative + count > int.MaxValue)
                return CreateWriteErrorResponse(request, "数组写入范围超出标签配置或地址范围。");
            offset += relative;
        }

        prepared = new PreparedWrite(request, writeDeviceState, device, group, tag,
            new PlcBatchWriteRequest(ResolveTagAddress(device, tag), tag.DataType, valueText, count, offset));
        return null;
    }

    // A single write and an unmergeable batch item follow the same authorization and read-back path.
    private async ValueTask<WriteTagResponse> WriteOneAsync(PreparedWrite item, IPlcClient client,
        CancellationToken actorToken, int runtimeGeneration, long writeEpoch, PlcWriteRequestContext requestContext,
        CancellationToken callerCancellation)
    {
        var (request, writeDeviceState, device, group, tag, wire) = item;
        string valueText = wire.ValueText;
        if (!TryResolveCurrentWriteTarget(writeDeviceState, device, group, tag,
            out DeviceConfig currentDevice, out GroupConfig? currentGroup, out TagConfig currentTag, out string targetError))
            return CreateWriteErrorResponse(request, targetError);
        DeviceConfig expectedDevice = currentDevice;
        GroupConfig? expectedGroup = currentGroup;
        TagConfig expectedTag = currentTag;
        bool dispatched = false;
        void CheckTarget()
        {
            actorToken.ThrowIfCancellationRequested();
            if (!IsCurrentGeneration(runtimeGeneration))
                throw new InvalidOperationException("采集配置发生变化，写入已停止。");
            if (!TryResolveCurrentWriteTarget(writeDeviceState, expectedDevice, expectedGroup, expectedTag,
                out _, out _, out _, out string dispatchError))
                throw new InvalidOperationException(dispatchError);
        }
        var delivery = new PlcWriteDelivery { BeforeSend = CheckTarget };
        PlcHaWrite? frame = null;
        WriteTagResponse WithExecution(WriteTagResponse response)
        {
            response.WriteExecution = frame?.Result(response.Success);
            return response;
        }
        try
        {
            using var flight = _writeAuthority?.TrackWrite(writeEpoch);
            frame = _writeAuthority is { RequiresWriteAuthorization: true }
                ? new PlcHaWrite(_writeAuthority, writeEpoch, requestContext, client, currentDevice.Connection,
                    wire.Address, wire.DataType, wire.ElementCount,
                    wire.ElementOffset, valueText, actorToken, CheckTarget, request.Origin, currentDevice.Name)
                : null;
            await WriteTagValueAsync(client, writeDeviceState, currentTag, valueText, wire.ElementOffset, actorToken, delivery, () =>
            {
                CheckTarget();
                dispatched = true;
            }, frame).ConfigureAwait(false);
            frame?.Confirm();
        }
        catch (Exception ex) when (dispatched && ex is not PlcWriteDeniedException && IsCommunicationException(ex) && (frame == null || frame.Result(false).Outcome == "Unknown"))
        {
            // Only a dispatched operation can implicate the connection.
            // Finish cleanup in the same actor turn before the next command.
            if (callerCancellation.IsCancellationRequested)
                ReleaseInterruptedClient(writeDeviceState);
            else
            {
                writeDeviceState.ProtocolCircuitBreaker.RecordFailure(ex.Message);
                await DropDeviceConnectionAsync(writeDeviceState, ex.Message, CancellationToken.None).ConfigureAwait(false);
            }
            if (delivery.MissingReply(ex))
                return WithExecution(UnconfirmedWrite(currentDevice, currentGroup, currentTag, ex));
            var failed = WithExecution(CreateWriteErrorResponse(request, ex.Message));
            failed.OutcomeUnknown = delivery.Sent || ex is PlcProtocolException { ErrorCode: "WRITE_UNKNOWN" };
            if (ex is OperationCanceledException && callerCancellation.IsCancellationRequested && !failed.OutcomeUnknown)
                failed.Canceled = true;
            return failed;
        }
        catch (Exception ex)
        {
            var failure = WithExecution(CreateWriteErrorResponse(request, ex.Message));
            failure.OutcomeUnknown = ex is PlcProtocolException { ErrorCode: "WRITE_UNKNOWN" };
            failure.Canceled = !dispatched && ex is OperationCanceledException && callerCancellation.IsCancellationRequested;
            return failure;
        }
        writeDeviceState.ProtocolCircuitBreaker.RecordSuccess();

        if (!IsCurrentGeneration(runtimeGeneration) ||
            !TryResolveCurrentWriteTarget(writeDeviceState, currentDevice, currentGroup, currentTag,
                out currentDevice, out currentGroup, out currentTag, out _))
            return WithExecution(CreateWriteRefreshWarningResponse(device, group, tag, "Write succeeded, but the tag configuration changed before its current value could be refreshed."));
        if (CanRead(currentTag))
        {
            if (actorToken.IsCancellationRequested)
                return WithExecution(CreateWriteRefreshWarningResponse(currentDevice, currentGroup, currentTag, "写入已确认，回读已取消。"));
            bool keepConnected, readSucceeded;
            try
            {
                (keepConnected, readSucceeded, _) = await ReadTagAsync(client, writeDeviceState, currentGroup, currentTag, runtimeGeneration,
                    actorToken, callerCancellation: callerCancellation).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return WithExecution(CreateWriteRefreshWarningResponse(currentDevice, currentGroup, currentTag,
                    "写入已确认，回读失败。" + ex.Message));
            }
            if (!readSucceeded)
            {
                if (callerCancellation.IsCancellationRequested)
                    return WithExecution(CreateWriteRefreshWarningResponse(currentDevice, currentGroup, currentTag, "写入已确认，回读已取消。"));
                string refreshError = keepConnected
                    ? "Write succeeded, but the current value could not be refreshed."
                    : "Write succeeded, but device communication failed while refreshing the current value.";
                return WithExecution(CreateWriteRefreshWarningResponse(currentDevice, currentGroup, currentTag, refreshError));
            }
        }
        return ConfirmedWrite(currentDevice, currentGroup, currentTag, runtimeGeneration, frame?.Result(true));
    }

    private WriteTagResponse UnconfirmedWrite(DeviceConfig device, GroupConfig? group, TagConfig tag, Exception error)
    {
        var response = CreateWriteRefreshWarningResponse(device, group, tag,
            "请求已发出但未收到确认，写入结果未知。请核对现场值，勿直接重试。 " + error.Message);
        response.Success = false;
        response.OutcomeUnknown = true;
        response.Quality = TagQuality.Uncertain.ToString();
        return response;
    }

    private WriteTagResponse ConfirmedWrite(DeviceConfig currentDevice, GroupConfig? currentGroup,
        TagConfig currentTag, int runtimeGeneration, PlcWriteExecution? execution = null)
    {
        TagValueSnapshot? snapshot;
        ReadTagResponse? currentValue = null;
        if (TryGetSnapshotById(currentDevice.ChannelId, currentDevice.Id, currentGroup == null ? string.Empty : currentGroup.Id, currentTag.Id, out snapshot) && snapshot != null)
            currentValue = ReadTagResponse.FromSnapshot(snapshot);

        return new WriteTagResponse
        {
            WriteExecution = execution,
            ReadBackSucceeded = CanRead(currentTag) && currentValue?.Success == true && IsCurrentGeneration(runtimeGeneration),
            Success = true,
            ChannelId = currentDevice.ChannelId,
            ChannelName = GetChannelName(currentDevice.ChannelId),
            DeviceId = currentDevice.Id,
            GroupId = currentGroup == null ? string.Empty : currentGroup.Id,
            TagId = currentTag.Id,
            DeviceName = currentDevice.Name,
            GroupName = currentGroup == null ? string.Empty : currentGroup.Name,
            TagName = currentTag.Name,
            DataType = currentTag.DataType.ToString(),
            Quality = currentValue == null ? TagQuality.Good.ToString() : currentValue.Quality,
            Timestamp = DateTime.Now,
            CurrentValue = currentValue ?? new ReadTagResponse()
        };
    }

    /// <summary>保持请求顺序并逐项返回结果，只合并同一设备上驱动支持的相邻项，已发出的写入不会自动重试。 Preserves order and per-item outcomes. Only compatible adjacent writes on one device are grouped. Sent writes are never retried automatically.</summary>
    /// <param name="requests">按执行顺序排列的写入请求。 Write requests in execution order.</param>
    /// <param name="cancellationToken">用于请求取消的令牌。 Token used to request cancellation.</param>
    public async Task<WriteTagResponse[]> WriteTagsAsync(
        IReadOnlyList<WriteTagRequest> requests, CancellationToken cancellationToken = default)
    {
        if (requests == null) throw new ArgumentNullException(nameof(requests));
        if (requests.Count == 0) return Array.Empty<WriteTagResponse>();
        var result = new WriteTagResponse[requests.Count];
        if (!TryBeginOperation(out var stopping))
        {
            for (int i = 0; i < result.Length; i++)
                result[i] = CreateWriteErrorResponse(requests[i], "PLC runtime is stopped.");
            return result;
        }

        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, cancellationToken);
            var token = linked.Token;
            int generation = GetCurrentRuntimeGeneration();
            long epoch = _writeAuthority?.Epoch ?? 0;
            using var childCommands = result.Length > 1 && _writeAuthority != null
                ? PlcWriteRequestContext.BindChildWrites(epoch) : null;
            // Resolve and snapshot input before yielding. Invalid requests also delimit wire batches.
            var prepared = new PreparedWrite?[result.Length];
            for (int i = 0; i < result.Length; i++)
            {
                var request = requests[i];
                if (token.IsCancellationRequested) result[i] = CanceledWrite(request);
                else if (request == null) result[i] = CreateWriteErrorResponse(request!, "Write request is missing.");
                else if (_writeAuthority is { CanRunBusiness: false }) result[i] = CreateWriteErrorResponse(request, "HA_NOT_ACTIVE");
                else if (PrepareWrite(request, out prepared[i]) is { } error) result[i] = error;
            }
            for (int start = 0; start < prepared.Length;)
            {
                if (prepared[start] is not { } first) { start++; continue; }
                int end = start + 1;
                while (end < prepared.Length && prepared[end]?.State == first.State) end++;
                var wire = new PlcBatchWriteRequest[end - start];
                for (int i = 0; i < wire.Length; i++) wire[i] = prepared[start + i]!.Wire;
                for (int offset = 0; offset < wire.Length;)
                {
                    int index = start + offset;
                    var item = prepared[index]!;
                    if (token.IsCancellationRequested)
                    {
                        result[index] = CanceledWrite(item.Request);
                        offset++;
                        continue;
                    }
                    if (!IsCurrentGeneration(generation))
                    {
                        result[index] = CreateWriteErrorResponse(item.Request, "采集已停止或配置已变更，未执行该项。");
                        offset++;
                        continue;
                    }
                    offset += await WriteNextAsync(prepared, wire, offset, index, result,
                        generation, epoch, token).ConfigureAwait(false);
                }
                start = end;
            }
            return result;
        }
        finally { EndOperation(); }
    }

    private static WriteTagResponse CanceledWrite(WriteTagRequest request)
    {
        var response = CreateWriteErrorResponse(request, "写入已取消，未发送。");
        response.Canceled = true;
        return response;
    }

    // Admit a single protocol frame per turn to preserve device and channel fairness.
    private async Task<int> WriteNextAsync(PreparedWrite?[] items, PlcBatchWriteRequest[] wire,
        int offset, int index, WriteTagResponse[] results, int generation, long epoch, CancellationToken token)
    {
        var first = items[index]!;
        var state = first.State;
        var context = PlcWriteRequestContext.Capture();
        int count = 1;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(GetPlcOperationTimeoutMs(first.Device, PlcOperationTimeoutKind.Device));
        ConfiguredChannelLease? lease = null;
        try
        {
            lease = await _configuredChannelScheduler.AcquireWriteAsync(first.Device, timeout.Token).ConfigureAwait(false);
            await state.Actor.ExecuteAsync(async actorToken =>
            {
                CheckCurrent(first, generation, actorToken);
                var (connected, client) = await TryEnsureClientAsync(state, actorToken, token).ConfigureAwait(false);
                CheckCurrent(first, generation, actorToken);
                if (!connected || client == null) throw new InvalidOperationException("Device is not connected.");

                // A write authorizer needs one audit/approval boundary per original command.
                if (_writeAuthority == null && client is IAsyncPlcBatchWriteClient batch && offset + 1 < wire.Length)
                {
                    int length = batch.GetBatchWriteCount(wire, offset);
                    if (length > 1 && length <= wire.Length - offset)
                    {
                        count = length;
                        var group = new PreparedWrite[length];
                        for (int i = 0; i < length; i++) group[i] = items[index + i]!;
                        await WriteFrameAsync(group, client, batch, results, index, generation, actorToken, token).ConfigureAwait(false);
                        return;
                    }
                }
                results[index] = await WriteOneAsync(first, client, actorToken, generation, epoch, context, token).ConfigureAwait(false);
            }, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            for (int i = index; i < index + count; i++)
            {
                var request = items[i]!.Request;
                results[i] ??= token.IsCancellationRequested && ex is OperationCanceledException
                    ? CanceledWrite(request) : CreateWriteErrorResponse(request, ex.Message);
            }
        }
        finally
        {
            lease?.Dispose();
            TryStartQueuedDevicePolls(GetCurrentRuntimeGeneration());
        }
        return count;
    }

    // An interrupted receive can leave a late reply in the socket. Retire it without
    // charging the device's fault budget or marking unrelated samples as bad.
    private void ReleaseInterruptedClient(DeviceRuntimeState state)
    {
        InvalidateSubscriptionDispatcher(state);
        state.DisposeSubscription();
        var client = state.Client;
        state.Client = null;
        ScheduleClientDisposal(client);
    }

    private void CheckCurrent(PreparedWrite item, int generation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!IsCurrentGeneration(generation)) throw new InvalidOperationException("采集配置发生变化，写入已停止。");
        if (!TryResolveCurrentWriteTarget(item.State, item.Device, item.Group, item.Tag,
                out _, out _, out _, out string error))
            throw new InvalidOperationException(error);
    }

    private async ValueTask WriteFrameAsync(PreparedWrite[] group, IPlcClient client, IAsyncPlcBatchWriteClient batch,
        WriteTagResponse[] results, int index, int generation, CancellationToken token, CancellationToken callerCancellation)
    {
        var state = group[0].State;
        var wire = group.Select(item => item.Wire).ToArray();
        var delivery = new PlcWriteDelivery
        {
            BeforeSend = () =>
            {
                foreach (var item in group) CheckCurrent(item, generation, token);
            }
        };
        bool dispatched = false;
        IReadOnlyList<Exception?> errors;
        try
        {
            errors = await ExecutePlcOperationAsync(state, ct =>
            {
                foreach (var item in group) CheckCurrent(item, generation, ct);
                using var observed = delivery.Enter();
                dispatched = true;
                return batch.WriteManyAsync(wire, ct);
            }, token).ConfigureAwait(false);
            if (errors == null || errors.Count != group.Length)
                throw new PlcProtocolException(PlcReadFailureScope.Transport, "批写未返回完整的逐项结果。", "WRITE_UNKNOWN");
        }
        catch (Exception ex)
        {
            // Never re-submit any part of this frame: delivery may already have taken place.
            for (int i = 0; i < group.Length; i++)
            {
                var item = group[i];
                if (delivery.MissingReply(ex))
                {
                    results[index + i] = UnconfirmedWrite(item.Device, item.Group, item.Tag, ex);
                }
                else
                {
                    var failure = CreateWriteErrorResponse(item.Request, ex.Message);
                    failure.OutcomeUnknown = (delivery.Sent && IsCommunicationException(ex)) ||
                        ex is PlcProtocolException { ErrorCode: "WRITE_UNKNOWN" };
                    failure.Canceled = !failure.OutcomeUnknown && ex is OperationCanceledException && callerCancellation.IsCancellationRequested;
                    results[index + i] = failure;
                }
            }
            if (dispatched && IsCommunicationException(ex) && ex is not PlcWriteDeniedException)
            {
                if (callerCancellation.IsCancellationRequested)
                    ReleaseInterruptedClient(state);
                else
                {
                    state.ProtocolCircuitBreaker.RecordFailure(ex.Message);
                    await DropDeviceConnectionAsync(state, ex.Message, CancellationToken.None).ConfigureAwait(false);
                }
            }
            return;
        }

        state.ProtocolCircuitBreaker.RecordSuccess();
        var pending = new List<PendingTagRead>();
        var positions = new List<int>();
        for (int i = 0; i < group.Length; i++)
        {
            var item = group[i];
            if (errors[i] is { } error)
            {
                var failure = CreateWriteErrorResponse(item.Request, error.Message);
                failure.OutcomeUnknown = error is PlcProtocolException { ErrorCode: "WRITE_UNKNOWN" };
                results[index + i] = failure;
                continue;
            }
            // A cancelled or failed read-back must not turn an acknowledged write into a failed write.
            results[index + i] = CanRead(item.Tag)
                ? CreateWriteRefreshWarningResponse(item.Device, item.Group, item.Tag, "写入已确认，未取得有效回读值。")
                : ConfirmedWrite(item.Device, item.Group, item.Tag, generation);
            if (!CanRead(item.Tag) || token.IsCancellationRequested || !IsCurrentGeneration(generation)) continue;
            var entry = state.ReadPlan.Get(item.Tag);
            if (!entry.IsStaticallyValid) continue;
            positions.Add(i);
            pending.Add(new PendingTagRead(entry));
        }
        if (pending.Count == 0 || token.IsCancellationRequested || !IsCurrentGeneration(generation)) return;
        await ReadBatchTagsAsync(client, state, pending, DateTime.UtcNow, generation,
            CanUseSubscription(client, state.Config), token, callerCancellation: callerCancellation).ConfigureAwait(false);
        if (!IsCurrentGeneration(generation)) return;
        for (int i = 0; i < pending.Count; i++)
        {
            if (!pending[i].SampleApplied) continue;
            var item = group[positions[i]];
            results[index + positions[i]] = ConfirmedWrite(item.Device, item.Group, item.Tag, generation);
        }
    }
}
