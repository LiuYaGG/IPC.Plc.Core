using System;
using System.Collections.Generic;

namespace IPC.Plc.Communication.Core
{
    /// <summary>标识读取故障影响的范围，供运行时选择隔离或恢复方式。 Identifies the scope of a read failure so the runtime can choose an isolation or recovery strategy.</summary>
    public enum PlcReadFailureScope
    {
        /// <summary>未报告故障。 No failure was reported.</summary>
        None = 0,
        /// <summary>故障限于单个标签。 Failure is confined to one tag.</summary>
        Tag = 1,
        /// <summary>当前请求组合失败，可进一步拆分定位。 The batch failed and may be split to isolate the cause.</summary>
        Batch = 2,
        /// <summary>故障影响整个设备。 The failure affects the device as a whole.</summary>
        Device = 3,
        /// <summary>当前协议会话出现故障。 The current protocol session has failed.</summary>
        Session = 4,
        /// <summary>传输链路故障或通信超时。 Transport failure or communication timeout.</summary>
        Transport = 5
    }

    /// <summary>批读中一项请求的值、错误或延后状态。 Value, error or deferral status of one request in a batch read.</summary>
    public sealed class PlcBatchReadResult
    {
        private PlcBatchReadResult(PlcBatchReadRequest request)
        {
            Request = request ?? throw new ArgumentNullException("request");
            ErrorMessage = string.Empty;
            FailureScope = PlcReadFailureScope.None;
            WasAttempted = true;
        }

        /// <summary>产生此结果的原始标签请求。 Original tag request associated with this outcome.</summary>
        public PlcBatchReadRequest Request { get; private set; }
        /// <summary>读取成功时的解码值与元数据，失败或延后时为空。 Decoded value and metadata on success, otherwise null.</summary>
        public PlcReadResult? Result { get; private set; }
        /// <summary>失败或延后原因，成功时为空字符串。 Reason for failure or deferral, empty on success.</summary>
        public string ErrorMessage { get; private set; }
        /// <summary>故障范围是否为设备、会话或传输链路。 Indicates whether the failure affects the device, session or transport.</summary>
        public bool IsCommunicationError { get; private set; }
        /// <summary>本项读取失败影响的范围。 Scope of the failure for this read.</summary>
        public PlcReadFailureScope FailureScope { get; private set; }
        /// <summary>本项是否已尝试读取，延后时为假。 Indicates whether this read was attempted. False for deferred items.</summary>
        public bool WasAttempted { get; private set; }
        /// <summary>本项是否尚未尝试并已延后。 Indicates whether this read was deferred without an attempt.</summary>
        public bool IsDeferred { get { return !WasAttempted; } }

        /// <summary>存在读取结果且没有错误信息时为真。 True when a value was returned without an error message.</summary>
        public bool Success
        {
            get { return Result != null && string.IsNullOrEmpty(ErrorMessage); }
        }

        /// <summary>将读取值与原请求关联，生成成功结果。 Associates the decoded value with its request to report success.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="result">驱动返回的解码结果。 Decoded result from the driver.</param>
        public static PlcBatchReadResult FromSuccess(PlcBatchReadRequest request, PlcReadResult result)
        {
            return new PlcBatchReadResult(request)
            {
                Result = result ?? throw new ArgumentNullException("result")
            };
        }

        /// <summary>将通信故障归为传输错误，其余故障归为标签错误。 Maps communication errors to transport failures and other errors to tag failures.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="errorMessage">失败原因。 Reason for failure.</param>
        /// <param name="isCommunicationError">是否为通信故障。 Whether communication failed.</param>
        public static PlcBatchReadResult FromFailure(PlcBatchReadRequest request, string errorMessage, bool isCommunicationError)
        {
            return FromFailure(request, errorMessage, isCommunicationError ? PlcReadFailureScope.Transport : PlcReadFailureScope.Tag);
        }

        /// <summary>按指定范围记录读取失败，未指定范围时按标签故障处理。 Records the failure scope and treats an unspecified scope as a tag failure.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="errorMessage">失败原因。 Reason for failure.</param>
        /// <param name="failureScope">故障影响的最小范围。 Smallest scope affected by the failure.</param>
        public static PlcBatchReadResult FromFailure(PlcBatchReadRequest request, string errorMessage, PlcReadFailureScope failureScope)
        {
            return new PlcBatchReadResult(request)
            {
                ErrorMessage = errorMessage ?? string.Empty,
                FailureScope = NormalizeFailureScope(failureScope),
                IsCommunicationError = IsConnectionFailureScope(failureScope)
            };
        }

        /// <summary>判断故障是否影响设备、协议会话或传输链路。 Tests whether a fault affects the device, protocol session or transport.</summary>
        /// <param name="failureScope">故障影响的最小范围。 Smallest scope affected by the failure.</param>
        public static bool IsConnectionFailureScope(PlcReadFailureScope failureScope)
        {
            return failureScope == PlcReadFailureScope.Device ||
                   failureScope == PlcReadFailureScope.Session ||
                   failureScope == PlcReadFailureScope.Transport;
        }

        /// <summary>生成尚未尝试的延后结果，并保存延后原因。 Creates a deferred result for an unattempted read and records the reason.</summary>
        /// <param name="request">产生本项结果的原始请求。 Original request associated with the result.</param>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        public static PlcBatchReadResult FromDeferred(PlcBatchReadRequest request, string message)
        {
            return new PlcBatchReadResult(request)
            {
                WasAttempted = false,
                FailureScope = PlcReadFailureScope.Batch,
                ErrorMessage = message ?? string.Empty
            };
        }

        /// <summary>仅将结果数组中的空位填为延后，保留已完成的读取。 Marks only empty result slots as deferred, preserving completed reads.</summary>
        /// <param name="requests">按调用顺序排列的读取请求。 Read requests in caller order.</param>
        /// <param name="results">与原始请求对应的结果数组。 Result array indexed by original request.</param>
        /// <param name="message">失败或延后的原因。 Reason for failure or deferral.</param>
        public static void DeferPending(IList<PlcBatchReadRequest> requests, PlcBatchReadResult[] results, string message)
        {
            for (int i = 0; i < results.Length; i++)
                results[i] ??= FromDeferred(requests[i], message);
        }

        // Preserve completed reads when a later wire request fails or times out.
        /// <summary>根据异常填充尚无结果的项，取消或超时按传输故障处理。 Fills pending results from an exception and classifies cancellation or timeout as a transport failure.</summary>
        /// <param name="requests">按调用顺序排列的读取请求。 Read requests in caller order.</param>
        /// <param name="results">与原始请求对应的结果数组。 Result array indexed by original request.</param>
        /// <param name="error">导致批次中断的异常。 Exception that interrupted the batch.</param>
        public static void FailPending(IList<PlcBatchReadRequest> requests, PlcBatchReadResult[] results, Exception error)
        {
            PlcReadFailureScope scope = error is OperationCanceledException
                ? PlcReadFailureScope.Transport
                : PlcFailureClassifier.Classify(error, PlcReadFailureScope.Batch);
            string message = error is OperationCanceledException ? "PLC batch operation timed out or was cancelled." : error.Message;
            for (int i = 0; i < results.Length; i++)
                results[i] ??= FromFailure(requests[i], message, scope);
        }

        private static PlcReadFailureScope NormalizeFailureScope(PlcReadFailureScope failureScope)
        {
            return failureScope == PlcReadFailureScope.None ? PlcReadFailureScope.Tag : failureScope;
        }
    }
}
